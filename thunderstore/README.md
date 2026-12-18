# Mod Settings

Change your mods' settings in game instead of editing config files.

- **Main menu → Mods** (between Settings and Quit Game): a screen like the game's Settings, with a tab for each installed mod and all its settings. Changes apply and save immediately.
- **Pause menu → Mods** and **player menu → Mods**: the settings mods choose to offer mid-song. Only shown when a mod offers something there.

Uses the game's own sliders, checkboxes and selectors, so controller, guitar and keyboard all work. The box under the list explains the highlighted setting. Hotkey settings are set by pressing the key.

Works with any BepInEx mod's config, no changes needed: on/off settings become checkboxes, choices become selectors, numbers become sliders, and text gets a text box. Advanced and debug settings are hidden unless you turn on **Show Advanced** under Mod Settings.

## Install

With r2modman or the Thunderstore app: install, then launch the game through the mod manager.

Manually: install BepInEx 6 IL2CPP (bleeding edge), then put `StageTour.ModSettings.dll` in `BepInEx/plugins/ModSettings/`.

**Platforms:** tested on the native Linux build and on the Windows build through Proton. Native Windows should behave the same; reports are welcome on [GitHub](https://github.com/sky0matic/StageTour-ModSettings/issues).

## For mod authors

Turn on **Show Examples** under Mod Settings to see every kind of setting in game.

Your mod doesn't need to reference this one. Optional plain-text tags in a `ConfigDescription` choose where a setting shows (`"ModSettings.PauseMenu"`, `"ModSettings.PlayerMenu"`), mark a hotkey (`"ModSettings.Key"`) set a slider step (`"ModSettings.Step=0.5"`), or list the variables a text setting accepts (`"ModSettings.Variable={title}|Song Title|Example"`). `ConfigurationManagerAttributes` (display name, order, advanced, category) are read too. There's also an optional API for buttons and more. See the [README on GitHub](https://github.com/sky0matic/StageTour-ModSettings#for-mod-authors).

## Notes

- Built from the game's own menus, so a game update that changes them may break the screen until the mod is updated.
- Play offline with mods.
- Source, documentation and issues: [GitHub](https://github.com/sky0matic/StageTour-ModSettings). MIT license.

## Built with AI

This mod was built with AI assistance (Claude, through Claude Code): a human developer directed the work and tested every build in game; the AI wrote the code and documentation. It has been tested in play on one Linux PC (native build), not reviewed line by line by an experienced modder, and is provided as is. Details: [AI-DISCLAIMER.md](https://github.com/sky0matic/StageTour-ModSettings/blob/main/AI-DISCLAIMER.md).
