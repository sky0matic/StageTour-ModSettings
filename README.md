# Stage Tour Mod Settings

A BepInEx mod for **STAGE TOUR** (RedOctane, 2026) that adds a **Mods** screen to the game's menus, listing every installed mod and its settings. Other mods get a page automatically, without depending on this one.

Status: v0.3.0 ([changelog](thunderstore/CHANGELOG.md)). The Mods screen, pause/player menu lists, live editing and key recording work in game (native Linux build, and the Windows build through Proton).

## Built with AI

This mod was built with AI assistance (Claude, through Claude Code): a human developer directed the work and tested every build in game; the AI wrote the code and documentation. It has been tested in play on one Linux PC, not reviewed line by line by an experienced modder, and is provided as is. See [AI-DISCLAIMER.md](AI-DISCLAIMER.md) for details.

## Layout

| Path | What |
|---|---|
| `src/` | Plugin source (C#, BepInEx 6 IL2CPP) |
| `scripts/deploy.sh` | Builds the plugin and copies it into `BepInEx/plugins/ModSettings/`, or into an r2modman profile with `--r2modman [profile]` |
| `scripts/package.sh` | Builds the Thunderstore zip into `dist/`, and the GitHub release note from the changelog |
| `thunderstore/` | Thunderstore manifest, icon, player README and changelog |
| `docs/` | Research notes |
| `AI-DISCLAIMER.md` | How this mod was built with AI, and what that means for you |

## Install (players)

From [Thunderstore](https://thunderstore.io/c/stage-tour/) with r2modman or the Thunderstore app, or manually: put `StageTour.ModSettings.dll` in `BepInEx/plugins/ModSettings/`. Needs BepInEx 6 IL2CPP (bleeding edge).

## Build and install (development)

Needs BepInEx 6 be.793 in the game folder and the .NET 8 SDK (see [Stage Tour Mic Passthrough's README](https://github.com/sky0matic/StageTour-MicPassthrough#setup-native-linux-build-for-development) for both). Then `scripts/deploy.sh`, or `scripts/deploy.sh --r2modman` if you start the game from r2modman (add a profile name if it isn't `Default`).

## Where to find it

- **Main menu → Mods** (between Settings and Quit Game): a full screen like Settings, with a tab for each installed mod and all its settings.
- **Player menu** (Start on your player bar) **→ Mods**, under Microphone Settings: only settings mods chose to offer there.
- **Pause menu** (Start during a song) **→ Mods**: only settings mods chose to offer mid-song. Numbers use the game's panel slider (left/right, like Track Speed) and on/off its toggle; pressing a choice goes to the next one; a hotkey waits for a key.

On the Mods screen, the box under the list describes the highlighted setting.

The player and pause menus only show **Mods** when at least one installed mod offers something there.

## For mod authors

Nothing to do: every `ConfigEntry` of every loaded plugin is listed, grouped by section.

| Type | Shown as |
|---|---|
| `bool` | toggle |
| enum, or any value with `AcceptableValueList` | selector |
| number with `AcceptableValueRange` | slider |
| other numbers | stepper |
| `string` without a list | text box (Mods screen only; tag it `ReadOnly` to prevent editing) |

Sections named `Debug` or `Advanced` (or entries tagged `IsAdvanced`) are hidden unless **Show Advanced** is on (on the Mods screen, under Stage Tour Mod Settings; applies immediately).

To see each kind in game, turn on **Show Examples** in the same place: sample settings appear on Mod Settings' own page (and in the player and pause menus). They do nothing and aren't saved. Their code is in [src/Examples.cs](src/Examples.cs).

### Optional tags (no reference needed)

Add a `ConfigurationManagerAttributes` object to `ConfigDescription.Tags` (the [ConfigurationManager convention](https://github.com/BepInEx/BepInEx.ConfigurationManager#overriding-default-configuration-manager-behavior); matched by type name, so copy the class into your mod). Read: `Order` (higher first), `Browsable`, `DispName`, `Category`, `IsAdvanced`, `ShowRangeAsPercent`, `ReadOnly`, and `ShowIn` (see below).

Every setting is in the main menu's Mods screen. To also offer one in the player menu or mid-song, add a plain string tag (no class needed):

- `"ModSettings.PlayerMenu"`: also in the player menu
- `"ModSettings.PauseMenu"`: also in the pause menu, to change it during a song

```csharp
Config.Bind("General", "Volume", 1.8f,
    new ConfigDescription("Passthrough volume.", new AcceptableValueRange<float>(0f, 4f), "ModSettings.PauseMenu"));
```

Slider and stepper increments are picked from the range (about 20 to 100 steps). To choose one, add `"ModSettings.Step=0.05"`, or an `Increment` field on `ConfigurationManagerAttributes`.

A text setting with an `AcceptableValueList<string>` becomes a selector. Without a list it's a text box: select it, type, and press Enter. The value is saved when typing ends. In the player and pause menus text is only shown, not edited.

**Text with variables:** if your mod replaces parts of a text, such as `{title}`, add one `"ModSettings.Variable=text|name|example"` tag for each. The setting then gets an **Insert a Variable** list, so players don't have to guess (or type, on a controller), and a live preview made from the examples. Variables are inserted at the cursor, which can be moved from the same list and never sits inside a variable.

```csharp
Config.Bind("General", "Format", "{title} - {artist}",
    new ConfigDescription("Text to show.", null,
        "ModSettings.Variable={title}|Song Title|Wonderful Night",
        "ModSettings.Variable={artist}|Artist|The Examples"));
```

The text is inserted exactly as given, so any syntax works (`{title}`, `%title%`, `$title`), except that it can't contain `|`. The name and example are optional. Your mod still does the replacing; unknown text is up to you.

**Hotkeys:** a text setting tagged `"ModSettings.Key"` is set by pressing the key (Backspace cancels, Delete sets no key; not Esc, which is the game's menu key). It stores the Unity Input System key name (`F5`, `Space`, `Numpad1`), so read it with `Enum.TryParse<UnityEngine.InputSystem.Key>(value, out var k)` and `Keyboard.current[k].wasPressedThisFrame`. Text settings in a section or with a name containing "key", "shortcut" or "bind" whose value is already a key name are detected without the tag.

Mod names are shown without a leading "Stage Tour" ("Stage Tour Mic Passthrough" → "Mic Passthrough").

With a `ConfigurationManagerAttributes` object, the places are a `ShowIn` field: `"PlayerMenu"`, `"PauseMenu"` or `"PlayerMenu, PauseMenu"`.

### Optional API (soft dependency)

Only needed for things a config file can't express: buttons that run an action, entries from another `ConfigFile`, hiding entries, or choosing where an entry shows from code. Your mod must still load without Mod Settings:

1. Reference `StageTour.ModSettings.dll` with `Private="false"` (don't ship it).
2. Declare a soft dependency, so BepInEx loads Mod Settings first when it's there and loads you anyway when it isn't:

```csharp
[BepInPlugin(Guid, Name, Version)]
[BepInDependency("community.stagetour.modsettings", BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BasePlugin
{
    public override void Load()
    {
        // ...bind your config as usual...
        if (IL2CPPChainloader.Instance.Plugins.ContainsKey("community.stagetour.modsettings"))
            ModSettingsHook.Register(this); // only touches Mod Settings types when it's installed
    }
}

// In its own class: .NET resolves ModSettings types when this method is compiled, which only
// happens if it's called.
internal static class ModSettingsHook
{
    public static void Register(Plugin plugin)
    {
        ModSettings.ModSettingsApi.RegisterPage(Plugin.Guid)
            .AddButton("General", "Reset to defaults", () => ResetAll(plugin), "Puts every setting back to its default.")
            .SetShowIn(plugin.SomeEntry, ModSettings.ShowIn.PauseMenu);
    }
}
```

| Call | Does |
|---|---|
| `RegisterPage(guid, displayName = null)` | Your page (it exists anyway); optional display name |
| `.AddButton(category, name, onPress, description, order, showIn)` | A button row; `onPress` runs on the main thread |
| `.AddEntry(entry, showIn)` | Shows an entry from any `ConfigFile` |
| `.Hide(entry)` | Leaves one of your entries off the screen |
| `.SetShowIn(entry, ShowIn.PlayerMenu \| ShowIn.PauseMenu)` | Same as the string tags, from code |
| `ModSettingsApi.ScreenToggled` | Event: the main menu's Mods screen opened (`true`) or closed (`false`) |

Changes made on the Mods screen are written to your `ConfigEntry`, which saves your config file and raises `SettingChanged` (and `ConfigFile.SettingChanged`). Subscribe to those to apply changes live.

## Settings

`BepInEx/config/community.stagetour.modsettings.cfg`:

- `ShowAdvanced` (default off): also list `[Debug]`/advanced settings
- `ShowExamples` (default off): also list an example of each kind of setting
- `[Debug] DumpMenus` (default off): logs the game's menu layouts, for development

## Notes

- Patch targets are checked against the Windows build, where identical functions are merged (see `docs/research.md`).

- Built only from the game's own menu prefabs and stock Unity components (no injected classes).
- Play offline with mods.

## License

MIT, see [LICENSE](LICENSE).
