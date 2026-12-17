#!/usr/bin/env bash
# Builds the plugin and copies it into the game's BepInEx/plugins folder.
set -euo pipefail

HERE="$(cd "$(dirname "$0")/.." && pwd)"
GAME="${STAGE_TOUR_DIR:-$HOME/.local/share/Steam/steamapps/common/STAGE TOUR}"
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="${DOTNET_ROOT:-$HOME/.dotnet}" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

[ -d "$GAME/BepInEx/interop" ] || { echo "BepInEx interop missing in $GAME: run scripts/install-bepinex.sh and launch the game once" >&2; exit 1; }

dotnet build "$HERE/src/ModSettings.csproj" -c Release -p:GameDir="$GAME" -v quiet -nologo
mkdir -p "$GAME/BepInEx/plugins/ModSettings"
cp "$HERE/src/bin/Release/net6.0/StageTour.ModSettings.dll" "$GAME/BepInEx/plugins/ModSettings/"
echo "Installed to: $GAME/BepInEx/plugins/ModSettings/"
