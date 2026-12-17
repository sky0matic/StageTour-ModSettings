using System;
using System.Collections.Generic;
using BepInEx.Configuration;

namespace ModSettings;

/// <summary>
/// Optional API for mods that want more than their config file shows: extra buttons, settings from
/// another ConfigFile, or settings hidden from the file. Every mod already gets a page without this.
/// Use it as a soft dependency (see README): put calls in a class that only runs when
/// <c>IL2CPPChainloader.Instance.Plugins.ContainsKey(ModSettingsApi.Guid)</c>.
/// </summary>
public static class ModSettingsApi
{
    public const string Guid = Plugin.Guid;

    /// <summary>
    /// Adds rows to the page of the mod with this GUID (creating it if that mod has no config).
    /// Returns a builder to add buttons and extra config entries.
    /// </summary>
    public static PageBuilder RegisterPage(string modGuid, string displayName = null)
    {
        if (string.IsNullOrEmpty(modGuid)) throw new ArgumentNullException(nameof(modGuid));
        lock (Registry.Lock)
        {
            if (!Registry.Pages.TryGetValue(modGuid, out var b))
                Registry.Pages[modGuid] = b = new PageBuilder(modGuid);
            if (displayName != null) b.DisplayName = displayName;
            return b;
        }
    }

    /// <summary>Raised on the main thread when the main menu's Mods screen opens (true) or closes (false).</summary>
    public static event Action<bool> ScreenToggled;

    internal static void RaiseScreenToggled(bool open)
    {
        try { ScreenToggled?.Invoke(open); }
        catch (Exception e) { Plugin.Logger.LogWarning($"ScreenToggled handler: {e}"); }
    }
}

/// <summary>Extra rows for one mod's page.</summary>
public sealed class PageBuilder
{
    internal readonly string Guid;
    internal string DisplayName;
    internal readonly List<SettingItem> Extra = new();
    internal readonly HashSet<ConfigEntryBase> Hidden = new();
    internal readonly Dictionary<ConfigEntryBase, ShowIn> Where = new();

    internal PageBuilder(string guid) { Guid = guid; }

    /// <summary>A button that runs <paramref name="onPress"/> on the main thread.</summary>
    public PageBuilder AddButton(string category, string name, Action onPress, string description = null, int order = 0, ShowIn showIn = ShowIn.MainMenu)
    {
        lock (Registry.Lock)
            Extra.Add(new SettingItem
            {
                Kind = SettingKind.Button, Category = category ?? "General", Name = name,
                Description = description ?? "", Order = order, OnPress = onPress, ShowIn = ShowIn.MainMenu | showIn,
            });
        return this;
    }

    /// <summary>Shows a config entry from any ConfigFile on this page (for example a second .cfg file).</summary>
    public PageBuilder AddEntry(ConfigEntryBase entry, ShowIn? showIn = null)
    {
        SettingItem item = Catalog.FromEntry(entry);
        if (item == null) return this;
        if (showIn.HasValue) item.ShowIn = ShowIn.MainMenu | showIn.Value;
        lock (Registry.Lock) Extra.Add(item);
        return this;
    }

    /// <summary>Also offers one of the mod's own entries in the player menu and/or pause menu.</summary>
    public PageBuilder SetShowIn(ConfigEntryBase entry, ShowIn showIn)
    {
        lock (Registry.Lock) Where[entry] = showIn;
        return this;
    }

    /// <summary>Hides one of the mod's own config entries from the page.</summary>
    public PageBuilder Hide(ConfigEntryBase entry)
    {
        lock (Registry.Lock) Hidden.Add(entry);
        return this;
    }
}

internal static class Registry
{
    internal static readonly object Lock = new();
    internal static readonly Dictionary<string, PageBuilder> Pages = new();

    /// <summary>Applies what a mod registered to its auto-discovered page.</summary>
    internal static void AddTo(ModPage page)
    {
        lock (Lock)
        {
            if (!Pages.TryGetValue(page.Guid, out var b)) return;
            if (b.DisplayName != null) page.Name = b.DisplayName;
            page.Items.RemoveAll(i => i.Entry != null && b.Hidden.Contains(i.Entry));
            foreach (var i in page.Items)
                if (i.Entry != null && b.Where.TryGetValue(i.Entry, out var w)) i.ShowIn = ShowIn.MainMenu | w;
            page.Items.AddRange(b.Extra);
        }
    }
}
