using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace ModSettings;

/// <summary>
/// One setting of every supported kind, on this mod's own page while Show Examples is on. They do
/// nothing and are never written to disk, so they're back to their defaults at each launch.
/// </summary>
internal static class Examples
{
    private enum Difficulty { Easy, Medium, Hard, Expert }

    /// <summary>The same class mods copy from ConfigurationManager: it's matched by name.</summary>
    private sealed class ConfigurationManagerAttributes
    {
        public bool? IsAdvanced, ReadOnly, ShowRangeAsPercent;
        public string DispName;
    }

    private static List<SettingItem> _items;

    public static void AddTo(ModPage page) => page.Items.AddRange(_items ??= Create());

    private static List<SettingItem> Create()
    {
        // Never saved: only holds the values while the game runs.
        var config = new ConfigFile(Path.Combine(Paths.ConfigPath, Plugin.Guid + ".examples.cfg"), false) { SaveOnConfigSet = false };
        // Built with the same calls other mods use, but not registered: only shown with Show Examples.
        var page = new PageBuilder(Plugin.Guid);
        var entries = new List<ConfigEntryBase>();

        void Add<T>(string section, string key, T value, string description, AcceptableValueBase accepts = null, params object[] tags)
        {
            var entry = config.Bind(section, key, value, new ConfigDescription(description, accepts, tags));
            entries.Add(entry);
            page.AddEntry(entry);
        }

        const string basics = "Example: Basics", numbers = "Example: Numbers", choices = "Example: Choices",
            text = "Example: Text and Hotkeys", menus = "Example: Other Menus", extras = "Example: Extras";

        Add(basics, "Toggle", true, "An on/off setting (bool).");

        Add(numbers, "Slider", 5f, "A decimal number with a range. The step is picked from the range.",
            new AcceptableValueRange<float>(0f, 10f));
        Add(numbers, "WholeNumberSlider", 50, "A whole number with a range.",
            new AcceptableValueRange<int>(0, 100));
        Add(numbers, "CustomStepSlider", 1f, "A slider that moves by 0.25, set with the \"ModSettings.Step=0.25\" tag.",
            new AcceptableValueRange<float>(0f, 4f), "ModSettings.Step=0.25");
        Add(numbers, "PercentSlider", 0.5f, "A number from 0 to 1 shown as a percentage (ShowRangeAsPercent).",
            new AcceptableValueRange<float>(0f, 1f), new ConfigurationManagerAttributes { ShowRangeAsPercent = true });
        Add(numbers, "NumberWithoutRange", 10, "A number without a range: the limits are picked from its default value.");

        Add(choices, "EnumChoice", Difficulty.Medium, "One of the values of an enum.");
        Add(choices, "TextChoice", "Red", "Text limited to a list (AcceptableValueList).",
            new AcceptableValueList<string>("Red", "Green", "Blue"));
        Add(choices, "NumberChoice", 60, "A number limited to a list (AcceptableValueList).",
            new AcceptableValueList<int>(30, 60, 120, 240));

        Add(text, "Hotkey", "F5", "Select it, then press a key. Text with the \"ModSettings.Key\" tag.",
            null, "ModSettings.Key");
        Add(text, "FreeText", "Hello", "Text without a list: select it and type.");
        Add(text, "TextWithVariables", "{title} - {artist}", "Text with values the mod fills in, one \"ModSettings.Variable={title}|Song Title|Wonderful Night\" tag for each.",
            null, "ModSettings.Variable={title}|Song Title|Wonderful Night", "ModSettings.Variable={artist}|Artist|The Examples", "ModSettings.Variable={score}|Score|123,456");
        Add(text, "ReadOnlyNumber", 42, "Any setting can be shown without being editable (ReadOnly).",
            null, new ConfigurationManagerAttributes { ReadOnly = true });

        Add(menus, "InPlayerMenu", true, "Also in the player menu, under Mods (\"ModSettings.PlayerMenu\" tag).",
            null, "ModSettings.PlayerMenu");
        Add(menus, "InPauseMenu", 5, "Also in the pause menu during a song, under Mods (\"ModSettings.PauseMenu\" tag).",
            new AcceptableValueRange<int>(0, 10), "ModSettings.PauseMenu");

        Add(extras, "Renamed", true, "Shown under another name than in the config file (DispName).",
            null, new ConfigurationManagerAttributes { DispName = "Custom Display Name" });
        Add(extras, "AdvancedSetting", true, "Only listed while Show Advanced is on (IsAdvanced).",
            null, new ConfigurationManagerAttributes { IsAdvanced = true });
        page.AddButton(extras, "Reset Examples", () =>
        {
            foreach (var e in entries) e.BoxedValue = e.DefaultValue;
        }, "A button that runs an action (added with the optional API). This one puts the examples back to their defaults.");

        foreach (var item in page.Extra) item.Example = true;
        return page.Extra;
    }
}
