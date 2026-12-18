#!/usr/bin/env bash
# Builds the plugin and copies it into the game's BepInEx/plugins folder, or with --r2modman into
# an r2modman profile (which loads its own copy of each mod, not the game folder's).
#   scripts/deploy.sh [--r2modman [PROFILE]]    PROFILE defaults to "Default"
# Folders can be changed with STAGE_TOUR_DIR and R2MODMAN_DIR.
set -euo pipefail

usage() { echo "Usage: $0 [--r2modman [PROFILE]]" >&2; exit 2; }
PROFILE=""
case "${1:-}" in
  "") [ $# -eq 0 ] || usage ;;
  --r2modman) [ $# -le 2 ] || usage; PROFILE="${2:-Default}" ;;
  *) usage ;;
esac

HERE="$(cd "$(dirname "$0")/.." && pwd)"
GAME="${STAGE_TOUR_DIR:-$HOME/.local/share/Steam/steamapps/common/STAGE TOUR}"
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

[ -d "$GAME/BepInEx/interop" ] || { echo "BepInEx interop missing in $GAME: run scripts/install-bepinex.sh and launch the game once" >&2; exit 1; }

DEST="$GAME/BepInEx/plugins/ModSettings"
if [ -n "$PROFILE" ]; then
  PLUGINS="${R2MODMAN_DIR:-$HOME/.config/r2modmanPlus-local}/StageTour/profiles/$PROFILE/BepInEx/plugins"
  [ -d "$PLUGINS" ] || { echo "r2modman profile '$PROFILE' not found, or it has no BepInEx: $PLUGINS" >&2; exit 1; }
  # Replace the copy r2modman installed, so the mod isn't there twice.
  OLD="$(find "$PLUGINS" -name StageTour.ModSettings.dll -print -quit)"
  if [ -n "$OLD" ]; then DEST="$(dirname "$OLD")"; else DEST="$PLUGINS/ModSettings"; fi
fi

dotnet build "$HERE/src/ModSettings.csproj" -c Release -p:GameDir="$GAME" -v quiet -nologo
mkdir -p "$DEST"
cp "$HERE/src/bin/Release/net6.0/StageTour.ModSettings.dll" "$DEST/"
echo "Installed to: $DEST/"
