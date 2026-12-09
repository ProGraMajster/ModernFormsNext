"""Create local, unsigned qualification packages from the reviewed SkiaSharp pair."""

import argparse
import hashlib
import json
from pathlib import Path
import xml.etree.ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

VERSION = "4.159.0-mfn.wsi.2"
HARFBUZZ_VERSION = "15.0.0.1"
PINS = {
    "SkiaSharp.dll": "efb2b1956a41f4588d74adcc40705083e4530725aeed8e69793729802a6d72f1",
    "SkiaSharp.HarfBuzz.dll": "b0becaa4779204ec3bd45f19240e26eef5261f0cb82f95440226bea824ec7232",
    "libSkiaSharp.dll": "e70758f087da790b60cd8ad5778acfcc082df492d48517375d2d2bad544bede9",
    "libSkiaSharp.so": "62696b86782cd1f577817c85668f82fbe25c96cf488eda452b56051a82d300d1",
    "Topten.RichTextKit.dll": "ffad57ed349051f81294db35721cd35b2b5c20f492bd97420117e2cd7ddc6631",
}


def digest(data):
    return hashlib.sha256(data).hexdigest()


def pack(feed, name, files, dependencies, licenses, provenance):
    package = ET.Element("package", xmlns="http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd")
    metadata = ET.SubElement(package, "metadata")
    for tag, value in (
        ("id", name), ("version", VERSION), ("authors", "ModernFormsNext qualification"),
        ("description", "Unsigned package for isolated local qualification."),
    ):
        ET.SubElement(metadata, tag).text = value
    if name.endswith(".RichTextKit"):
        ET.SubElement(metadata, "license", type="expression").text = "Apache-2.0"
    else:
        ET.SubElement(metadata, "license", type="file").text = "licenses/SkiaSharp.txt"
    group = ET.SubElement(ET.SubElement(metadata, "dependencies"), "group", targetFramework="net10.0")
    for package_id, version in dependencies:
        ET.SubElement(group, "dependency", id=package_id, version=f"[{version}]")

    payload = {f"{name}.nuspec": ET.tostring(package, encoding="utf-8"), **licenses, **files}
    path = feed / f"{name.lower()}.{VERSION}.nupkg"
    with ZipFile(path, "w", compression=ZIP_DEFLATED, compresslevel=6) as archive:
        for entry, data in sorted(payload.items()):
            info = ZipInfo(entry, (2026, 1, 1, 0, 0, 0))
            info.external_attr = 0o100644 << 16
            archive.writestr(info, data, compress_type=ZIP_DEFLATED, compresslevel=6)
    return {
        "id": name, "version": VERSION, "sha256": digest(path.read_bytes()),
        "files": {key: digest(value) for key, value in files.items()}, "provenance": provenance,
    }


def write_mapping(path, feed, reference, package_ids):
    config = ET.Element("configuration")
    sources = ET.SubElement(config, "packageSources")
    ET.SubElement(sources, "clear")
    ET.SubElement(sources, "add", key="candidate", value=str(feed))
    ET.SubElement(sources, "add", key="reference", value=str(reference))
    mapping = ET.SubElement(config, "packageSourceMapping")
    exact = ET.SubElement(mapping, "packageSource", key="candidate")
    for name in package_ids:
        ET.SubElement(exact, "package", pattern=name)
    ET.SubElement(ET.SubElement(mapping, "packageSource", key="reference"), "package", pattern="*")
    ET.ElementTree(config).write(path, encoding="utf-8", xml_declaration=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pair", type=Path, required=True)
    parser.add_argument("--reference", type=Path, required=True, help="Local feed with official companions and SDK packages")
    parser.add_argument("--skiasharp-license", type=Path, required=True)
    parser.add_argument("--skia-license", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    pair = {name: (args.pair / name).read_bytes() for name in PINS}
    for name, content in pair.items():
        if digest(content) != PINS[name]:
            raise SystemExit(f"Unexpected qualification input: {name}")
    licenses = {
        "licenses/SkiaSharp.txt": args.skiasharp_license.read_bytes(),
        "licenses/Skia.txt": args.skia_license.read_bytes(),
    }
    reference = args.reference.resolve()
    rich_package = reference / "topten.richtextkit.0.6.175.nupkg"
    with ZipFile(rich_package) as archive:
        rich_asset = archive.read("lib/net8.0/Topten.RichTextKit.dll")
        notices = {
            f"upstream/{entry}": archive.read(entry)
            for entry in archive.namelist()
            if "license" in entry.lower() or "readme" in entry.lower() or entry.endswith(".nuspec")
        }
    if digest(rich_asset) != PINS["Topten.RichTextKit.dll"]:
        raise SystemExit("The RichTextKit package does not match the reviewed assembly.")

    provenance = {
        "skiasharpCommit": "cfa4c32a895edc253a6c5864a9fefcfc79b40934",
        "skiaCommit": "9528003892307e6234e05b8c38ba99dc0e7bb39d",
    }
    for profile, prefix in [("mapped", ""), ("rewritten", "ModernFormsNext.Experimental.")]:
        target = args.output.resolve() / profile
        feed = target / "candidate"
        feed.mkdir(parents=True, exist_ok=True)
        core = prefix + "SkiaSharp"
        shaping = prefix + "SkiaSharp.HarfBuzz"

        def add(name, files, dependencies):
            return pack(feed, name, files, dependencies, licenses, provenance)

        manifest = [
            add(core, {"lib/net10.0/SkiaSharp.dll": pair["SkiaSharp.dll"]}, []),
            add(shaping, {"lib/net10.0/SkiaSharp.HarfBuzz.dll": pair["SkiaSharp.HarfBuzz.dll"]},
                [(core, VERSION), ("HarfBuzzSharp", HARFBUZZ_VERSION)]),
            add(prefix + "SkiaSharp.NativeAssets.Win32",
                {"runtimes/win-x64/native/libSkiaSharp.dll": pair["libSkiaSharp.dll"]}, [(core, VERSION)]),
            add(prefix + "SkiaSharp.NativeAssets.Android",
                {"runtimes/android-arm64/native/libSkiaSharp.so": pair["libSkiaSharp.so"]}, [(core, VERSION)]),
        ]
        if profile == "mapped":
            # The signed RichTextKit package requires this ID for an off-RID dependency.
            manifest.append(add("SkiaSharp.NativeAssets.Linux", {}, [(core, VERSION)]))
        else:
            manifest.append(pack(feed, prefix + "RichTextKit", {"lib/net10.0/Topten.RichTextKit.dll": rich_asset},
                [(shaping, VERSION)], notices, {"upstreamNupkgSha256": digest(rich_package.read_bytes())}))
        write_mapping(target / "NuGet.Config", feed, reference, (entry["id"] for entry in manifest))
        (target / "pair.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
