using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Unity.IL2CPP;

namespace ModSettings;

/// <summary>How a setting is shown and edited.</summary>
public enum SettingKind
{
    /// <summary>On/off.</summary>
    Toggle,
    /// <summary>One of a fixed list (enum, or string with AcceptableValueList).</summary>
    Choice,
    /// <summary>Number with a known range.</summary>
    Slider,
    /// <summary>Number without a range: steps up and down.</summary>
    Stepper,
    /// <summary>Shown but not editable in game.</summary>
    ReadOnly,
    /// <summary>A button that runs an action (optional API only).</summary>
    Button,
    /// <summary>A keyboard key, recorded by pressing it. Stored as an Input System key name ("F5", "Space").</summary>
    Key,
    /// <summary>Free text, typed in the game's own text box (Mods screen only).</summary>
    Text,
}

/// <summary>Something a mod replaces inside a text setting, such as "{title}", offered in the menu to insert.</summary>
public sealed class TextVariable
{
    /// <summary>What's inserted in the text.</summary>
    public string Text;
    /// <summary>Name in the menu.</summary>
    public string Name;
    /// <summary>Sample value for the preview; null if the mod gave none.</summary>
    public string Example;
}

/// <summary>
/// Where a setting is offered. Every setting is in the main menu's Mods screen; a mod opts in to the
/// per-player menus by adding places.
/// </summary>
[Flags]
public enum ShowIn
{
    /// <summary>Main menu → Mods (every setting is there).</summary>
    MainMenu = 1,
    /// <summary>Also in the player's own menu (Start on the player bar) → Mods.</summary>
    PlayerMenu = 2,
    /// <summary>Also in the in-song pause menu → Mods.</summary>
    PauseMenu = 4,
}

/// <summary>One row on a settings page.</summary>
public sealed class SettingItem
{
    public string Name;
    public string Description;
    public string Category;
    public int Order;
    public bool Advanced;
    /// <summary>One of this mod's own examples, listed only while Show Examples is on.</summary>
    internal bool Example;
    public ShowIn ShowIn;
    public SettingKind Kind;
    public bool Percent;
    public double Min, Max, Step;
    public int Decimals;
    public string[] Choices;
    /// <summary>For text settings: what can be inserted. Empty if the mod declares none.</summary>
    public TextVariable[] Variables = Array.Empty<TextVariable>();
    /// <summary>The config entry behind this row, if any.</summary>
    public ConfigEntryBase Entry;
    /// <summary>For buttons registered through the API.</summary>
    public Action OnPress;

    /// <summary>Whether the Show Advanced and Show Examples settings let this row be listed now.</summary>
    internal bool Listed => (Plugin.ShowAdvanced.Value || !Advanced) && (Plugin.ShowExamples.Value || !Example);

    /// <summary>Current value as text, as shown in the menu.</summary>
    public string ValueText()
    {
        if (Entry == null) return "";
        object v = Entry.BoxedValue;
        return v switch
        {
            bool b => b ? "On" : "Off",
            float f => Percent ? $"{f * 100:0}%" : f.ToString("0.##", CultureInfo.InvariantCulture),
            double d => Percent ? $"{d * 100:0}%" : d.ToString("0.##", CultureInfo.InvariantCulture),
            null => "",
            _ => Convert.ToString(v, CultureInfo.InvariantCulture),
        };
    }
}

/// <summary>All settings of one mod.</summary>
public sealed class ModPage
{
    public string Guid;
    public string Name;
    public string Version;
    public ConfigFile Config;
    public readonly List<SettingItem> Items = new();

    /// <summary>Categories in display order: as first seen, advanced-only categories last.</summary>
    public IEnumerable<string> Categories(ShowIn place, bool includeUnlisted = false) =>
        Visible(place, includeUnlisted).Select(i => i.Category).Distinct();

    /// <summary>The rows offered in a menu; <paramref name="includeUnlisted"/> adds advanced rows and examples that are switched off.</summary>
    public IEnumerable<SettingItem> Visible(ShowIn place, bool includeUnlisted = false) =>
        Items.Where(i => (includeUnlisted || i.Listed) && (place == ShowIn.MainMenu || (i.ShowIn & place) != 0));
}

/// <summary>
/// Finds every loaded BepInEx plugin's settings, the same way BepInEx.ConfigurationManager does:
/// one page per plugin, grouped by config section, typed by the entry's value type and range.
/// </summary>
internal static class Catalog
{
    public static List<ModPage> Build()
    {
        var pages = new List<ModPage>();
        foreach (var kv in IL2CPPChainloader.Instance.Plugins.OrderBy(p => p.Value.Metadata.Name, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                PluginInfo info = kv.Value;
                ConfigFile config = (info.Instance as BasePlugin)?.Config;
                var page = new ModPage
                {
                    Guid = info.Metadata.GUID,
                    Name = DisplayName(info.Metadata.Name),
                    Version = info.Metadata.Version?.ToString(),
                    Config = config,
                };
                if (config != null)
                    foreach (var e in config)
                    {
                        SettingItem item = FromEntry(e.Value);
                        if (item != null) page.Items.Add(item);
                    }
                Registry.AddTo(page);
                if (page.Guid == Plugin.Guid) Examples.AddTo(page);
                // Stable sort: Order first, then the order the mod bound them in (file order).
                var sorted = page.Items.Select((it, i) => (it, i))
                    .OrderBy(x => x.it.Advanced).ThenBy(x => -x.it.Order).ThenBy(x => x.i).Select(x => x.it).ToList();
                page.Items.Clear();
                page.Items.AddRange(GroupByCategory(sorted));
                pages.Add(page);
            }
            catch (Exception e) { Plugin.Logger.LogWarning($"Reading settings of {kv.Key}: {e.Message}"); }
        }
        return pages;
    }

    /// <summary>Keeps each category together, categories in order of first appearance.</summary>
    private static IEnumerable<SettingItem> GroupByCategory(List<SettingItem> items) =>
        items.GroupBy(i => i.Category).SelectMany(g => g);

    internal static SettingItem FromEntry(ConfigEntryBase entry)
    {
        var tags = Tags.Read(entry.Description?.Tags);
        if (tags.Browsable == false) return null;

        Type t = entry.SettingType;
        var item = new SettingItem
        {
            Entry = entry,
            Name = tags.DispName ?? Pretty(entry.Definition.Key),
            Description = entry.Description?.Description ?? "",
            Category = tags.Category ?? entry.Definition.Section,
            Order = tags.Order ?? 0,
            // Sections named Debug or Advanced count as advanced unless the mod says otherwise.
            Advanced = tags.IsAdvanced ?? IsAdvancedSection(entry.Definition.Section),
            Percent = tags.ShowRangeAsPercent ?? false,
            ShowIn = ShowIn.MainMenu | tags.ShowIn,
            Decimals = IsInteger(t) ? 0 : 2,
        };
        if (tags.ReadOnly == true) { item.Kind = SettingKind.ReadOnly; return item; }

        AcceptableValueBase acc = entry.Description?.AcceptableValues;
        if (t == typeof(bool)) item.Kind = SettingKind.Toggle;
        else if (t.IsEnum)
        {
            item.Kind = SettingKind.Choice;
            item.Choices = Enum.GetNames(t);
        }
        else if (IsNumber(t))
        {
            if (acc != null && TryRange(acc, out double min, out double max))
            {
                item.Kind = SettingKind.Slider;
                item.Min = min;
                item.Max = max;
                item.Step = tags.Step ?? StepFor(t, max - min, item.Percent);
                item.Decimals = item.Percent ? 0 : DecimalsFor(item.Step);
            }
            else if (acc != null && TryList(acc, out string[] values))
            {
                item.Kind = SettingKind.Choice;
                item.Choices = values;
            }
            else
            {
                item.Kind = SettingKind.Stepper;
                item.Step = tags.Step ?? StepFor(t, Math.Abs(Convert.ToDouble(entry.DefaultValue, CultureInfo.InvariantCulture)) * 2, false);
                item.Decimals = IsInteger(t) ? 0 : DecimalsFor(item.Step);
            }
        }
        else if (t == typeof(string) && (tags.IsKey || LooksLikeKey(entry))) item.Kind = SettingKind.Key;
        else if (t == typeof(string) && acc != null && TryList(acc, out string[] strings))
        {
            item.Kind = SettingKind.Choice;
            item.Choices = strings;
        }
        else if (t == typeof(string))
        {
            item.Kind = SettingKind.Text;
            item.Variables = tags.Variables ?? Array.Empty<TextVariable>();
        }
        else if (t.IsPrimitive) item.Kind = SettingKind.ReadOnly;
        else return null; // Colors, vectors, keyboard shortcuts: not editable with a controller.
        return item;
    }

    /// <summary>
    /// "Stage Tour Mic Passthrough" → "Mic Passthrough": every mod here is a Stage Tour mod, so the
    /// prefix only takes room in the menus.
    /// </summary>
    internal static string DisplayName(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        foreach (string prefix in new[] { "Stage Tour", "StageTour", "STAGE TOUR" })
            if (name.Length > prefix.Length + 1 && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                string rest = name.Substring(prefix.Length).TrimStart(' ', '-', ':', '_', '.');
                if (rest.Length > 0) return rest;
            }
        return name;
    }

    /// <summary>A text setting in a hotkey section (or named like one) whose value is a key name.</summary>
    private static bool LooksLikeKey(ConfigEntryBase entry)
    {
        string where = (entry.Definition.Section + " " + entry.Definition.Key).ToLowerInvariant();
        if (!(where.Contains("key") || where.Contains("shortcut") || where.Contains("bind"))) return false;
        string v = entry.BoxedValue as string;
        return !string.IsNullOrEmpty(v) && Enum.TryParse(v, true, out UnityEngine.InputSystem.Key k) && k != UnityEngine.InputSystem.Key.None
            && !int.TryParse(v, out _);
    }

    private static bool IsAdvancedSection(string section) =>
        string.Equals(section, "Debug", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(section, "Advanced", StringComparison.OrdinalIgnoreCase);

    private static bool IsInteger(Type t) =>
        t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte) || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte);

    private static bool IsNumber(Type t) => IsInteger(t) || t == typeof(float) || t == typeof(double) || t == typeof(decimal);

    /// <summary>A round step that gives roughly 20-100 steps over the range.</summary>
    private static double StepFor(Type t, double span, bool percent)
    {
        if (percent) return 0.01;
        if (span <= 0) span = 1;
        double step = Math.Pow(10, Math.Floor(Math.Log10(span / 20)));
        if (span / step > 100) step *= 5;
        if (IsInteger(t)) step = Math.Max(1, Math.Round(step));
        return step;
    }

    /// <summary>Decimals needed to write a step exactly: 0.1 → 1, 0.25 → 2.</summary>
    private static int DecimalsFor(double step)
    {
        int d = 0;
        while (d < 6 && Math.Abs(Math.Round(step, d) - step) > 1e-9) d++;
        return d;
    }

    private static bool TryRange(AcceptableValueBase acc, out double min, out double max)
    {
        min = max = 0;
        Type at = acc.GetType();
        if (!at.IsGenericType || at.GetGenericTypeDefinition() != typeof(AcceptableValueRange<>)) return false;
        min = Convert.ToDouble(at.GetProperty("MinValue")!.GetValue(acc), CultureInfo.InvariantCulture);
        max = Convert.ToDouble(at.GetProperty("MaxValue")!.GetValue(acc), CultureInfo.InvariantCulture);
        return max > min;
    }

    private static bool TryList(AcceptableValueBase acc, out string[] values)
    {
        values = null;
        Type at = acc.GetType();
        if (!at.IsGenericType || at.GetGenericTypeDefinition() != typeof(AcceptableValueList<>)) return false;
        var arr = at.GetProperty("AcceptableValues")!.GetValue(acc) as Array;
        if (arr == null || arr.Length == 0) return false;
        values = arr.Cast<object>().Select(o => Convert.ToString(o, CultureInfo.InvariantCulture)).ToArray();
        return true;
    }

    /// <summary>"LatencyMs" → "Latency Ms", "EchoWetDb" → "Echo Wet Db"; keeps acronyms like "FPS" together.</summary>
    internal static string Pretty(string key)
    {
        if (string.IsNullOrEmpty(key)) return key;
        var sb = new System.Text.StringBuilder(key.Length + 8);
        for (int i = 0; i < key.Length; i++)
        {
            char c = key[i];
            if (c == '_') { sb.Append(' '); continue; }
            bool split = i > 0 && char.IsUpper(c) &&
                (char.IsLower(key[i - 1]) || (i + 1 < key.Length && char.IsLower(key[i + 1]) && char.IsUpper(key[i - 1])));
            if (split && sb.Length > 0 && sb[^1] != ' ') sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString();
    }
}

/// <summary>
/// Reads a ConfigurationManagerAttributes-style object from ConfigDescription.Tags by reflection,
/// matched by type name, so mods don't need to reference this library to use it.
/// </summary>
internal readonly struct Tags
{
    public readonly bool? Browsable, IsAdvanced, ShowRangeAsPercent, ReadOnly;
    public readonly int? Order;
    /// <summary>A "ModSettings.Key" string tag: a text setting holding a key name, edited by pressing the key.</summary>
    public readonly bool IsKey;
    /// <summary>"ModSettings.Variable=text|name|example" string tags, one per variable of a text setting; null if none.</summary>
    public readonly TextVariable[] Variables;
    /// <summary>Slider/stepper increment: an "Increment" field, or a "ModSettings.Step=0.05" string tag.</summary>
    public readonly double? Step;
    public readonly string DispName, Category;
    public readonly ShowIn ShowIn;

    private Tags(object o, ShowIn fromStrings, double? step)
    {
        Step = Get<double?>(o, "Increment") ?? step;
        string where = Get<string>(o, "ShowIn");
        ShowIn = fromStrings | (where != null && Enum.TryParse(where, true, out ShowIn w) ? w : 0);
        Browsable = Get<bool?>(o, "Browsable");
        IsAdvanced = Get<bool?>(o, "IsAdvanced");
        ShowRangeAsPercent = Get<bool?>(o, "ShowRangeAsPercent");
        ReadOnly = Get<bool?>(o, "ReadOnly");
        Order = Get<int?>(o, "Order");
        DispName = Get<string>(o, "DispName");
        Category = Get<string>(o, "Category");
    }

    /// <summary>Plain string tags a mod can add without any attributes class.</summary>
    public const string PlayerMenuTag = "ModSettings.PlayerMenu", PauseMenuTag = "ModSettings.PauseMenu";

    public static Tags Read(object[] tags)
    {
        if (tags == null) return default;
        ShowIn where = 0;
        double? step = null;
        bool isKey = false;
        List<TextVariable> variables = null;
        object attrs = null;
        foreach (object o in tags)
        {
            if (o is string str)
            {
                if (string.Equals(str, PlayerMenuTag, StringComparison.OrdinalIgnoreCase)) where |= ShowIn.PlayerMenu;
                else if (string.Equals(str, PauseMenuTag, StringComparison.OrdinalIgnoreCase)) where |= ShowIn.PauseMenu;
                else if (string.Equals(str, KeyTag, StringComparison.OrdinalIgnoreCase)) isKey = true;
                else if (str.StartsWith(StepTag, StringComparison.OrdinalIgnoreCase) &&
                         double.TryParse(str.AsSpan(StepTag.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out double st) && st > 0)
                    step = st;
                else if (str.StartsWith(VariableTag, StringComparison.OrdinalIgnoreCase))
                {
                    string[] part = str.Substring(VariableTag.Length).Split('|', 3);
                    if (part[0].Length == 0) continue;
                    (variables ??= new List<TextVariable>()).Add(new TextVariable
                    {
                        Text = part[0],
                        Name = part.Length > 1 && part[1].Length > 0 ? part[1] : part[0],
                        Example = part.Length > 2 ? part[2] : null,
                    });
                }
            }
            else if (o != null && o.GetType().Name == "ConfigurationManagerAttributes") attrs = o;
        }
        var result = attrs != null ? new Tags(attrs, where, step) : new Tags(where, step);
        return new Tags(result, isKey, variables?.ToArray());
    }

    public const string StepTag = "ModSettings.Step=", KeyTag = "ModSettings.Key", VariableTag = "ModSettings.Variable=";

    private Tags(ShowIn where, double? step) : this() { ShowIn = where; Step = step; }

    private Tags(Tags t, bool isKey, TextVariable[] variables) : this()
    {
        this = t;
        IsKey = isKey;
        Variables = variables;
    }

    private static T Get<T>(object o, string name)
    {
        const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        try
        {
            Type t = o.GetType();
            object v = t.GetField(name, flags)?.GetValue(o) ?? t.GetProperty(name, flags)?.GetValue(o);
            if (v == null) return default;
            Type target = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            return (T)Convert.ChangeType(v, target, CultureInfo.InvariantCulture);
        }
        catch { return default; }
    }
}
