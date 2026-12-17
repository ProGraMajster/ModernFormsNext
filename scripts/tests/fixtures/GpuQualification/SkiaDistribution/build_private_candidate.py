"""Assemble and verify an unsigned private candidate from pinned Skia inputs."""

import argparse
import base64
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

MODES = ("dependent", "self-contained", "trimmed", "single-file", "native-aot")
PREFIX = "modernformsnext.experimental."
REQUIRED = {
    PREFIX + "skiasharp", PREFIX + "skiasharp.harfbuzz",
    PREFIX + "skiasharp.nativeassets.win32", PREFIX + "richtextkit",
}


def digest(path, algorithm="sha256"):
    return hashlib.new(algorithm, path.read_bytes()).hexdigest()


def read_json(path):
    return json.loads(path.read_bytes())


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2, sort_keys=True) + "\n", encoding="utf-8")


def pack(args, destination):
    script = Path(__file__).with_name("prepare_profiles.py")
    subprocess.run([sys.executable, str(script), "--pair", str(args.pair),
                    "--reference", str(args.reference), "--skiasharp-license", str(args.skiasharp_license),
                    "--skia-license", str(args.skia_license), "--output", str(destination)], check=True)
    return read_json(destination / "rewritten/pair.json")


def graph(lock):
    targets = lock["dependencies"]
    result = {}
    for framework, entries in targets.items():
        if framework.lower() in ("net10.0", "net10.0/win-x64", "net10.0-windows7.0", "net10.0-windows7.0/win-x64"):
            for name, info in entries.items():
                key = name.lower()
                if key in result and (result[key]["resolved"], result[key]["contentHash"]) != (
                        info["resolved"], info["contentHash"]):
                    raise ValueError(f"{name} resolved to conflicting payloads in this Windows profile.")
                result[key] = info
    if not REQUIRED.issubset(result):
        raise ValueError("The qualified Windows graph lost an experimental candidate package.")
    if any(key == "skiasharp" or key.startswith("skiasharp.") for key in result):
        raise ValueError("The rewritten restore graph includes an official SkiaSharp package.")
    return result


def windows_receipts(qualified, packed, candidate):
    pinned = {entry["id"].lower(): entry for entry in candidate}
    native = pinned[PREFIX + "skiasharp.nativeassets.win32"]["files"]["runtimes/win-x64/native/libSkiaSharp.dll"]
    managed_commit = pinned[PREFIX + "skiasharp"]["provenance"]["skiasharpCommit"]
    profiles = {}
    for mode in MODES:
        folder = qualified / mode
        lock_path = folder / "packages.lock.json"
        runtime_path = folder / "runtime.json"
        lock = graph(read_json(lock_path))
        for name in REQUIRED:
            entry = pinned[name]
            package = packed / f"{name}.{entry['version']}.nupkg"
            content_hash = base64.b64decode(lock[name]["contentHash"], validate=True).hex()
            if lock[name]["resolved"] != entry["version"] or digest(package, "sha512") != content_hash:
                raise ValueError(f"{mode} has a different package payload for {name}.")
        runtime = read_json(runtime_path)
        if runtime["Hash"].lower() != native or runtime["Native"] != "159.0":
            raise ValueError(f"{mode} loaded an unexpected native Skia library.")
        if (not runtime["Skia"].lower().endswith("publickeytoken=0738eb9f132ed756")
                or not runtime["Source"].endswith("+" + managed_commit)):
            raise ValueError(f"{mode} loaded an unexpected managed Skia identity.")
        if not all(runtime.get(name) for name in ("SkiaHarfBuzz", "HarfBuzz", "RichText")):
            raise ValueError(f"{mode} has incomplete text companion evidence.")
        profiles[mode] = {"lockSha256": digest(lock_path), "runtimeSha256": digest(runtime_path), "graph": lock}
    return profiles


def sbom(candidate, profiles):
    candidates = {entry["id"].lower(): entry for entry in candidate}
    components = {}
    edges = {}
    for profile in profiles.values():
        native_graph = profile["graph"]
        for name, package in native_graph.items():
            ref = f"pkg:nuget/{name}@{package['resolved']}"
            component = {
                "type": "library", "name": name, "version": package["resolved"], "bom-ref": ref, "purl": ref,
                "hashes": [{"alg": "SHA-512", "content": base64.b64decode(package["contentHash"], validate=True).hex()}],
            }
            if name in candidates:
                component["hashes"].append({"alg": "SHA-256", "content": candidates[name]["sha256"]})
                component["licenses"] = [{"license": {"id": "Apache-2.0" if name.endswith(".richtextkit") else "MIT"}}]
                component["properties"] = [{"name": "modernformsnext:asset-sha256:" + asset, "value": checksum}
                                           for asset, checksum in sorted(candidates[name]["files"].items())]
            if ref in components and components[ref] != component:
                raise ValueError(f"{ref} has different package receipts across Windows profiles.")
            components[ref] = component
            deps = edges.setdefault(ref, set())
            for key in package.get("dependencies", {}):
                dependency = key.lower()
                if dependency not in native_graph:
                    raise ValueError(f"The restore lock contains an unresolved edge to {dependency}.")
                deps.add(f"pkg:nuget/{dependency}@{native_graph[dependency]['resolved']}")
    return {"bomFormat": "CycloneDX", "specVersion": "1.5", "version": 1,
            "metadata": {"properties": [
                {"name": "modernformsnext:rid", "value": "win-x64"},
                {"name": "modernformsnext:scope", "value": "Windows consumer NuGet graph and hashes, native component inventory pending"},
            ]},
            "components": [components[key] for key in sorted(components)],
            "dependencies": [{"ref": key, "dependsOn": sorted(edges[key])} for key in sorted(edges)]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pair", type=Path, required=True)
    parser.add_argument("--reference", type=Path, required=True)
    parser.add_argument("--skiasharp-license", type=Path, required=True)
    parser.add_argument("--skia-license", type=Path, required=True)
    parser.add_argument("--qualified-windows", type=Path, required=True, help="Five prior locked restore and runtime receipts")
    parser.add_argument("--output", type=Path, required=True, help="New owner-local output directory")
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=False)
    with tempfile.TemporaryDirectory(prefix="mfn-package-", dir=args.output) as work:
        staging = Path(work)
        candidate = pack(args, staging / "first")
        repeated = pack(args, staging / "second")
        if candidate != repeated:
            raise ValueError("The two package assemblies disagreed.")
        feed = staging / "first/rewritten/candidate"
        receipts = windows_receipts(args.qualified_windows, feed, candidate)
        windows_sbom = sbom(candidate, receipts)
        for directory in (feed, staging / "second/rewritten/candidate"):
            for entry in candidate:
                package = directory / f"{entry['id'].lower()}.{entry['version']}.nupkg"
                if digest(package) != entry["sha256"]:
                    raise ValueError(f"Package digest verification failed for {package.name}.")
        target = args.output / "candidate"
        shutil.copytree(feed, target)
        write_json(args.output / "windows-sbom.cdx.json", windows_sbom)
        write_json(args.output / "manifest.json", {
            "scope": "owner-local package assembly from pinned inputs",
            "signing": "unsigned", "assembliesCompared": 2, "packages": candidate,
            "windowsModes": {key: {k: v for k, v in record.items() if k != "graph"} for key, record in receipts.items()},
            "windowsSbomSha256": digest(args.output / "windows-sbom.cdx.json"),
            "python": sys.version.split()[0],
        })
    print(f"Verified {len(candidate)} unsigned packages and {len(receipts)} Windows publish profiles.")


if __name__ == "__main__":
    main()
