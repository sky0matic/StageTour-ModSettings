#!/usr/bin/env bash
# Builds the plugin and packs a Thunderstore zip into dist/ (manifest, icon, README, CHANGELOG at
# the zip root; the DLL under BepInEx/plugins/ModSettings/). Also writes this version's CHANGELOG
# section next to it, as the GitHub release note:
#   gh release create vX.Y.Z dist/ModSettings-X.Y.Z.zip --title "ModSettings X.Y.Z" --notes-file dist/ModSettings-X.Y.Z.md
set -euo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
GAME="${STAGE_TOUR_DIR:-$HOME/.local/share/Steam/steamapps/common/STAGE TOUR}"
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

python3 -I - "$HERE" <<'PY'
import json, pathlib, re, sys
here = pathlib.Path(sys.argv[1])
m = json.loads((here / "thunderstore/manifest.json").read_text())
v = m["version_number"]
for f, text in (("src/Plugin.cs", f'Version = "{v}"'), ("src/ModSettings.csproj", f"<Version>{v}</Version>")):
    if text not in (here / f).read_text(): sys.exit(f"{f}: version is not {v} as in manifest.json")
notes = re.search(rf"^## {re.escape(v)}\n(.*?)(?=^## |\Z)", (here / "thunderstore/CHANGELOG.md").read_text(), re.M | re.S)
if not notes or not notes[1].strip(): sys.exit(f"CHANGELOG.md: no notes for {v}")
out = here / "dist" / f"{m['name']}-{v}.md"
out.parent.mkdir(exist_ok=True)
out.write_text(notes[1].strip() + "\n")
print("Release note:", out)
PY
dotnet build "$HERE/src/ModSettings.csproj" -c Release -p:GameDir="$GAME" -v quiet -nologo
python3 -I - "$HERE" <<'PY'
import json, sys, zipfile, pathlib
here = pathlib.Path(sys.argv[1]); ts = here / "thunderstore"
m = json.loads((ts / "manifest.json").read_text())
out = here / "dist" / f"{m['name']}-{m['version_number']}.zip"
out.parent.mkdir(exist_ok=True)
with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as z:
    for f in ("manifest.json", "icon.png", "README.md", "CHANGELOG.md"):
        z.write(ts / f, f)
    for f in sorted((here / "src/bin/Release/net6.0").glob("StageTour.*")):
        if f.suffix in (".dll", ".xml"):
            z.write(f, f"BepInEx/plugins/ModSettings/{f.name}")
print("Packed:", out)
for i in zipfile.ZipFile(out).infolist(): print(f"  {i.file_size:>8}  {i.filename}")
PY
