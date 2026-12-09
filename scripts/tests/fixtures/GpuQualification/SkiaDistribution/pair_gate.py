from pathlib import Path
import hashlib
import json
import sys
import zipfile

action, subject_arg, manifest_arg, rid = sys.argv[1:]
subject=Path(subject_arg)
manifest=json.loads(Path(manifest_arg).read_bytes())
if rid not in {"win-x64","android-arm64"}:
    raise SystemExit(f"Unsupported qualification RID {rid}.")
candidate={entry["id"].lower():entry for entry in manifest}
managed="SkiaSharp.dll"
shaping="SkiaSharp.HarfBuzz.dll"
native="libSkiaSharp.dll" if rid=="win-x64" else "libSkiaSharp.so"
def digest(data):
    return hashlib.sha256(data).hexdigest()
expected={}
for entry in manifest:
    for asset, sha in entry["files"].items():
        if Path(asset).name in (managed,shaping) or (f"/{rid}/" in asset and Path(asset).name==native):
            expected[Path(asset).name.lower()]=(entry["id"].lower(),sha)

if action=="restore":
    assets=json.loads(subject.read_bytes())
    folders=[Path(path) for path in assets["packageFolders"]]
    if len(folders)!=1:
        raise SystemExit("Qualification requires one isolated package cache.")
    target,=([target for name,target in assets["targets"].items() if name.endswith("/"+rid)])
    sources={name:set() for name in expected}
    for key,library in target.items():
        name,version=key.rsplit("/",1)
        identifier=name.lower()
        definition=assets["libraries"][key]
        package_root=folders[0]/definition["path"]
        if identifier in candidate:
            pin=candidate[identifier]
            package=package_root/f"{identifier}.{version}.nupkg"
            if version!=pin["version"] or digest(package.read_bytes())!=pin["sha256"]:
                raise SystemExit(f"Candidate package content mismatch for {key}.")
        elif identifier=="skiasharp" or identifier.startswith("skiasharp."):
            raise SystemExit(f"Unexpected official Skia package in the candidate profile: {key}.")
        for group in ("compile","runtime","runtimeTargets","native"):
            for path,metadata in library.get(group,{}).items():
                if group=="runtimeTargets" and metadata.get("rid")!=rid: continue
                filename=Path(path).name.lower()
                if filename not in expected: continue
                package_id,checksum=expected[filename]
                if identifier!=package_id or digest((package_root/path).read_bytes())!=checksum:
                    raise SystemExit(f"Wrong source or content for {filename}: {key}/{path}.")
                sources[filename].add((identifier,path))
    if any(len(entries)!=1 for entries in sources.values()):
        raise SystemExit(f"Missing or duplicate selected Skia assets: {sources}.")
elif action=="deploy":
    expected_native=expected[native.lower()][1]
    matches=[p for p in subject.rglob("*") if p.is_file() and p.name.lower()==native.lower()]
    if len(matches)!=1 or digest(matches[0].read_bytes())!=expected_native:
        raise SystemExit(f"Wrong or duplicate deployed Skia library in {subject}.")
elif action=="apk":
    with zipfile.ZipFile(subject) as apk:
        matches=[entry for entry in apk.infolist() if Path(entry.filename).name.lower()==native.lower()]
        if [entry.filename for entry in matches]!=["lib/arm64-v8a/libSkiaSharp.so"] or digest(apk.read(matches[0]))!=expected[native.lower()][1]:
            raise SystemExit(f"Wrong or duplicate deployed Android Skia asset in {subject}.")
else:
    raise SystemExit(f"Unknown check {action}.")
print(f"Verified the pinned {rid} Skia pair at {action}.")
