using System;
using System.Collections.Generic;
using System.Linq;
using Gilzoide.FlexUi;
using RebirthClient.Common.Localization;
using RebirthClient.Common.Menu;
using RebirthClient.Common.Menu.Pages;
using RebirthClient.Common.Menu.Settings;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ModSettings;

/// <summary>
/// The main menu's Mods screen: a copy of the game's Settings page under its own PageConfig, with its
/// settings logic removed and one sidebar tab per mod. Rows are copies of the Settings page's own
/// rows (toggle, slider, selector, button). Values are synced both ways every frame from
/// <see cref="Tick"/> (no callbacks into the game, which would need class injection).
/// </summary>
internal static class ModsPage
{
    private const string PageName = "ModSettingsMenu";

    private sealed class Section
    {
        public GameObject Header;
        public readonly List<Bound> Rows = new();
    }

    private sealed class Tab
    {
        public readonly List<Section> Sections = new();
        public ModPage Mod;
        public ButtonNavigatable SideButton;
        public GameObject Panel;
        public NavGroup Content;
        public TMP_Text Subtitle;
        public TMP_Text Description;
        public readonly List<Bound> Rows = new();
    }

    private static readonly List<Tab> Tabs = new();
    private static GameObject _page;
    private static Tab _shown;
    private static Bound _described;
    private static bool _describedCapture;

    /// <summary>
    /// Builds the page and points the copied Settings button (<paramref name="modsButton"/>, wired to
    /// Page.PushPage(Settings config)) at it. False if anything is not as expected.
    /// </summary>
    public static bool Build(AsyncButtonNavigatable modsButton)
    {
        Tabs.Clear();
        _page = null;
        _shown = null;
        _described = null;

        // 1. What the button opens, and the page manager.
        var calls = modsButton._onSubmitAsync?.m_PersistentCalls?.m_Calls;
        if (calls == null || calls.Count == 0) { Plugin.Logger.LogWarning("Mods page: button has no wiring"); return false; }
        var call = calls[0];
        PageConfig settingsConfig = call.m_Arguments?.m_ObjectArgument?.TryCast<PageConfig>();
        Page caller = call.m_Target?.TryCast<Page>();
        PageManager pm = caller?._pageManager;
        if (settingsConfig == null || pm == null || call.m_MethodName != "PushPage")
        {
            Plugin.Logger.LogWarning($"Mods page: unexpected wiring {Dump.Persistent(modsButton._onSubmitAsync)}");
            return false;
        }
        Page settingsPage = pm.GetPageByConfig(settingsConfig);
        if (settingsPage == null) { Plugin.Logger.LogWarning("Mods page: Settings page not found"); return false; }
        Plugin.Trace($"Mods page: copying '{settingsPage.name}' (active {settingsPage.gameObject.activeSelf})");

        // 2. Copy it inside an inactive holder, so nothing on the copy runs before it's stripped.
        Transform pagesParent = settingsPage.transform.parent;
        var holder = new GameObject("ModSettingsTemplates");
        holder.SetActive(false);
        holder.transform.SetParent(pagesParent, false);
        GameObject page = Object.Instantiate(settingsPage.gameObject, holder.transform);
        page.name = PageName;
        Plugin.Trace("copied");

        int stripped = 0;
        foreach (var c in page.GetComponentsInChildren<Component>(true))
        {
            if (c == null) continue;
            string n = c.GetIl2CppType().Name;
            if (n == "SettingsMenu" || n == "AccountSettingsMenu" || n == "SettingFieldLocalizer" || n == "PlatformFilter" || n.EndsWith("SettingField"))
            {
                Object.DestroyImmediate(c);
                stripped++;
            }
        }
        Plugin.Trace($"stripped {stripped} components");

        // 3. Templates.
        Transform safe = page.transform.Find("SafeZone");
        Transform sidebar = safe?.Find("Sidebar");
        Transform panels = safe?.Find("SettingsMenusPanel");
        Transform general = panels?.Find("GeneralSettings");
        Transform generalContent = general?.Find("Viewport/Content");
        Transform audioContent = panels?.Find("AudioSettings/Viewport/Content");
        GameObject sideTpl = sidebar?.Find("General")?.gameObject;
        GameObject headerTpl = generalContent?.Find("System Header")?.gameObject;
        GameObject carouselTpl = generalContent?.Find("Language")?.gameObject;
        GameObject buttonTpl = generalContent?.Find("CalibrateButton")?.gameObject;
        GameObject toggleTpl = generalContent?.Find("Disable Venues")?.gameObject;
        GameObject sliderTpl = audioContent?.Find("Volume")?.gameObject;
        if (sideTpl == null || general == null || headerTpl == null || carouselTpl == null || buttonTpl == null || toggleTpl == null || sliderTpl == null)
        {
            Plugin.Logger.LogWarning($"Mods page: Settings layout not as expected (sidebar {sideTpl != null}, panel {general != null}, header {headerTpl != null}, " +
                $"selector {carouselTpl != null}, button {buttonTpl != null}, toggle {toggleTpl != null}, slider {sliderTpl != null})");
            Object.Destroy(holder);
            return false;
        }
        foreach (var t in new[] { sideTpl, headerTpl, carouselTpl, buttonTpl, toggleTpl, sliderTpl, general.gameObject })
            t.transform.SetParent(holder.transform, false);
        Clear(sidebar);
        Clear(panels);
        Clear(generalContent);
        try { AddDescriptionBox(general); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Mods page description box: {e.Message}"); }
        Plugin.Trace("templates ready");

        // 4. One tab per mod. Advanced rows and examples are built too, and shown or hidden live.
        _listedFor = null;
        var mods = Catalog.Build().Where(m => m.Visible(ShowIn.MainMenu, includeUnlisted: true).Any()).ToList();
        foreach (var mod in mods)
        {
            int sideBefore = sidebar.childCount, panelsBefore = panels.childCount;
            try { Tabs.Add(BuildTab(mod, sidebar, panels, sideTpl, general.gameObject, headerTpl, toggleTpl, sliderTpl, carouselTpl, buttonTpl)); }
            catch (Exception e)
            {
                Plugin.Logger.LogError($"Mods page, {mod.Name}: {e}");
                for (int i = sidebar.childCount - 1; i >= sideBefore; i--) Object.DestroyImmediate(sidebar.GetChild(i).gameObject);
                for (int i = panels.childCount - 1; i >= panelsBefore; i--) Object.DestroyImmediate(panels.GetChild(i).gameObject);
            }
        }
        if (Tabs.Count == 0) Plugin.Logger.LogWarning("Mods page: no mod has settings");
        for (int i = 0; i < Tabs.Count; i++) Tabs[i].Panel.SetActive(i == 0);
        _shown = Tabs.FirstOrDefault();
        Plugin.Trace($"{Tabs.Count} tabs built");

        // 5. Register as a page of its own, next to Settings.
        PageConfig config = Object.Instantiate(settingsConfig);
        config.name = PageName;
        var pageComp = page.GetComponent<Page>();
        pageComp._PageConfig_k__BackingField = config;
        page.SetActive(settingsPage.gameObject.activeSelf);
        page.transform.SetParent(pagesParent, false);
        page.transform.SetSiblingIndex(settingsPage.transform.GetSiblingIndex() + 1);
        pm._pages.Add(config, pageComp);
        pageComp.Initialize(pm);
        Plugin.Trace("page registered");

        sidebar.GetComponent<NavGroup>()?.NotifyNavigatablesUpdated();

        // 6. The Mods button now opens this page through the game's own wiring.
        call.m_Arguments.m_ObjectArgument = config;
        modsButton._onSubmitAsync.DirtyPersistentCalls();
        _page = page;
        Plugin.Logger.LogInfo($"Mods page ready: {Tabs.Count} mods, {Tabs.Sum(t => t.Rows.Count)} settings");
        return true;
    }

    private const float DescriptionHeight = 150f;

    /// <summary>
    /// Makes room at the bottom of a panel (shorter list) for the highlighted setting's description,
    /// under a line like the one below the title. Text is the subtitle's style, sized to fit.
    /// </summary>
    private static void AddDescriptionBox(Transform panel)
    {
        var viewport = panel.Find("Viewport")?.GetComponent<RectTransform>();
        var scrollbar = panel.Find("Scrollbar")?.GetComponent<RectTransform>();
        var subtitle = panel.Find("TitleSection/Subtitle")?.GetComponent<TMP_Text>();
        var line = panel.Find("TitleSection/Horizontal Line")?.gameObject;
        if (viewport == null || subtitle == null) return;
        Plugin.Trace($"viewport anchors {viewport.anchorMin}-{viewport.anchorMax} offsets {viewport.offsetMin}/{viewport.offsetMax}; " +
            $"scrollbar {(scrollbar != null ? $"{scrollbar.anchorMin}-{scrollbar.anchorMax} {scrollbar.offsetMin}/{scrollbar.offsetMax}" : "none")}");

        Shrink(viewport);
        var vf = viewport.GetComponent<FlexLayout>();
        if (vf != null && vf.Height.Unit == Gilzoide.FlexUi.Yoga.Unit.Point)
            vf.Height = new Gilzoide.FlexUi.Yoga.YGValue { Value = vf.Height.Value - DescriptionHeight, Unit = Gilzoide.FlexUi.Yoga.Unit.Point };
        if (scrollbar != null) Shrink(scrollbar);

        if (line != null)
        {
            var l = Object.Instantiate(line, panel).GetComponent<RectTransform>();
            l.name = "ModSettingsDescriptionLine";
            l.anchorMin = new Vector2(0, 0);
            l.anchorMax = new Vector2(1, 0);
            l.pivot = new Vector2(0.5f, 0.5f);
            l.offsetMin = new Vector2(0, DescriptionHeight);
            l.offsetMax = new Vector2(0, DescriptionHeight + 1);
        }

        var go = Object.Instantiate(subtitle.gameObject, panel);
        go.name = "ModSettingsDescription";
        foreach (var lt in go.GetComponents<LocalizeText>()) Object.DestroyImmediate(lt);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0, 0);
        rt.anchorMax = new Vector2(1, 0);
        rt.pivot = new Vector2(0.5f, 0);
        rt.offsetMin = new Vector2(30, 15);
        rt.offsetMax = new Vector2(-30, DescriptionHeight - 15);
        var text = go.GetComponent<TMP_Text>();
        text.text = "";
        text.enableWordWrapping = true;
        text.overflowMode = TextOverflowModes.Ellipsis;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.enableAutoSizing = true;
        text.fontSizeMax = subtitle.fontSize;
        text.fontSizeMin = Math.Max(14f, subtitle.fontSize * 0.6f);
        text.color = Color.white;
    }

    /// <summary>Raises a rect's bottom edge by the description height, whatever its anchors.</summary>
    private static void Shrink(RectTransform r)
    {
        if (Mathf.Approximately(r.anchorMin.y, r.anchorMax.y))
        {
            // Fixed height: keep the top where it is.
            float top = r.anchoredPosition.y + (1 - r.pivot.y) * r.sizeDelta.y;
            r.sizeDelta = new Vector2(r.sizeDelta.x, r.sizeDelta.y - DescriptionHeight);
            r.anchoredPosition = new Vector2(r.anchoredPosition.x, top - (1 - r.pivot.y) * r.sizeDelta.y);
        }
        else r.offsetMin = new Vector2(r.offsetMin.x, r.offsetMin.y + DescriptionHeight);
    }

    private static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);
    }

    private static Tab BuildTab(ModPage mod, Transform sidebar, Transform panels, GameObject sideTpl, GameObject panelTpl,
        GameObject headerTpl, GameObject toggleTpl, GameObject sliderTpl, GameObject carouselTpl, GameObject buttonTpl)
    {
        var tab = new Tab { Mod = mod };

        // Sidebar button: selecting it shows the panel, pressing it moves into the panel.
        GameObject side = Object.Instantiate(sideTpl, sidebar);
        tab.SideButton = side.GetComponent<ButtonNavigatable>();
        Ui.ResetEvents(tab.SideButton);
        Ui.SetText(side.GetComponentInChildren<TMP_Text>(true), mod.Name);
        side.name = Ui.Register(_ => EnterTab(tab));

        tab.Panel = Object.Instantiate(panelTpl, panels);
        tab.Panel.name = "Mod " + mod.Name;
        var title = tab.Panel.transform.Find("TitleSection/Title")?.GetComponent<TMP_Text>();
        tab.Subtitle = tab.Panel.transform.Find("TitleSection/Subtitle")?.GetComponent<TMP_Text>();
        if (title != null) Ui.SetText(title, mod.Name);
        if (tab.Subtitle != null) Ui.SetText(tab.Subtitle, string.IsNullOrEmpty(mod.Version) ? "" : $"Version {mod.Version}");
        tab.Description = tab.Panel.transform.Find("ModSettingsDescription")?.GetComponent<TMP_Text>();
        if (tab.Description != null) Ui.SetText(tab.Description, "");
        Transform content = tab.Panel.transform.Find("Viewport/Content");
        tab.Content = content.GetComponent<NavGroup>();

        foreach (string cat in mod.Categories(ShowIn.MainMenu, includeUnlisted: true))
        {
            GameObject header = Object.Instantiate(headerTpl, content);
            Ui.SetText(header.GetComponent<TMP_Text>(), Catalog.Pretty(cat));
            var section = new Section { Header = header };
            tab.Sections.Add(section);
            foreach (var item in mod.Visible(ShowIn.MainMenu, includeUnlisted: true).Where(i => i.Category == cat))
            {
                // One bad row is skipped, not the whole tab.
                int before = content.childCount;
                try
                {
                    Bound b = BuildRow(item, mod.Name, content, toggleTpl, sliderTpl, carouselTpl, buttonTpl);
                    if (b != null) { tab.Rows.Add(b); section.Rows.Add(b); }
                }
                catch (Exception e)
                {
                    Plugin.Logger.LogError($"Mods page, {mod.Name} / {item.Name}: {e.Message}");
                    for (int i = content.childCount - 1; i >= before; i--) Object.DestroyImmediate(content.GetChild(i).gameObject);
                }
            }
        }
        tab.Content?.NotifyNavigatablesUpdated();
        return tab;
    }

    private static Bound BuildRow(SettingItem item, string modName, Transform content, GameObject toggleTpl, GameObject sliderTpl, GameObject carouselTpl, GameObject buttonTpl)
    {
        var b = new Bound { Item = item, ModName = modName };
        switch (item.Kind)
        {
            case SettingKind.Toggle:
                b.Row = Object.Instantiate(toggleTpl, content);
                b.Toggle = b.Row.GetComponent<ToggleField>();
                b.Nav = b.Toggle;
                break;
            case SettingKind.Slider:
            case SettingKind.Stepper:
                b.Row = Object.Instantiate(sliderTpl, content);
                b.Slider = b.Row.GetComponent<SliderField>();
                b.Nav = b.Slider;
                Rows.SetupSlider(b);
                break;
            case SettingKind.Choice:
                b.Row = Object.Instantiate(carouselTpl, content);
                b.Carousel = b.Row.GetComponent<CarouselField>();
                b.Nav = b.Carousel;
                var keys = new Il2CppSystem.Collections.Generic.List<string>();
                foreach (string c in item.Choices) keys.Add(c);
                // Values first: the game's setters re-apply the current index, which must be in range.
                b.Carousel._disableLocalization = true;
                b.Carousel._localizationPrefix = null;
                b.Carousel._value = 0;
                b.Carousel.SetValueKeysWithoutNotify(keys.Cast<Il2CppSystem.Collections.Generic.IReadOnlyList<string>>());
                break;
            default: // Button, Key, ReadOnly: a plain button row showing "Name  value"
                b.Row = Object.Instantiate(buttonTpl, content);
                var button = b.Row.GetComponent<ButtonNavigatable>();
                Ui.ResetEvents(button);
                b.Nav = button;
                b.Row.name = Ui.Register(_ => Rows.Press(b));
                b.Label = b.Row.transform.Find("Text")?.GetComponent<TMP_Text>();
                if (b.Label != null) b.Label.richText = true;
                break;
        }
        var label = b.Row.transform.Find("Text")?.GetComponent<TMP_Text>();
        if (b.Label == null && label != null) Ui.SetText(label, item.Name);
        Rows.Show(b);
        return b;
    }

    private static bool _wasOpen;
    private static int _tickErrors;

    /// <summary>Every frame while the page is open: rows ↔ config entries, tab switching, help text.</summary>
    public static void Tick()
    {
        try { TickInner(); }
        catch (Exception e) { if (_tickErrors++ < 5) Plugin.Logger.LogError($"Mods page: {e}"); }
    }

    private static void TickInner()
    {
        bool open = _page != null && _page.activeInHierarchy;
        if (!open)
        {
            if (_wasOpen) { _wasOpen = false; ModSettingsApi.RaiseScreenToggled(false); }
            return;
        }
        if (!_wasOpen)
        {
            // Just opened: the rows' own setup (Awake) may have run since they were built, so set up
            // the sliders and show the values again.
            _wasOpen = true;
            Plugin.Trace("Mods page opened");
            ModSettingsApi.RaiseScreenToggled(true);
            foreach (var t in Tabs)
                foreach (var r in t.Rows)
                {
                    if (r.Slider != null) Rows.SetupSlider(r);
                    Rows.Show(r);
                }
        }
        ApplyListed();

        // The highlighted sidebar entry picks the panel, as in Settings.
        foreach (var tab in Tabs)
            if (tab.SideButton != null && tab.SideButton._Selected_k__BackingField && tab != _shown) ShowTab(tab);

        if (_shown == null) return;
        foreach (var b in _shown.Rows) Rows.Sync(b);

        // Help text: the highlighted row's description, in the box under the list.
        Bound sel = _shown.Rows.FirstOrDefault(r => r.Nav != null && r.Nav._Selected_k__BackingField);
        if (sel == null && _shown.Content != null && _shown.Content._Focused_k__BackingField)
        {
            Navigatable current = _shown.Content.SelectedNavigatable;
            if (current != null) sel = _shown.Rows.FirstOrDefault(r => r.Nav != null && r.Nav.Pointer == current.Pointer);
        }
        bool capturing = Rows.IsCapturing(sel);
        if (sel != _described || capturing != _describedCapture)
        {
            _described = sel;
            _describedCapture = capturing;
            if (_shown.Description != null) Ui.SetText(_shown.Description, capturing ? Rows.CaptureHint : sel?.Item.Description ?? "");
        }
    }

    /// <summary>The Show Advanced and Show Examples values the rows on screen match.</summary>
    private static (bool advanced, bool examples)? _listedFor;

    /// <summary>Shows or hides advanced rows and examples (and sections and tabs left empty) when their setting changes.</summary>
    private static void ApplyListed()
    {
        var now = (advanced: Plugin.ShowAdvanced.Value, examples: Plugin.ShowExamples.Value);
        if (_listedFor == now) return;
        _listedFor = now;
        NavGroup sidebar = null;
        foreach (var tab in Tabs)
        {
            bool any = false;
            foreach (var sec in tab.Sections)
            {
                bool secAny = false;
                foreach (var b in sec.Rows)
                {
                    bool show = b.Item.Listed;
                    if (b.Row != null) b.Row.SetActive(show);
                    secAny |= show;
                }
                if (sec.Header != null) sec.Header.SetActive(secAny);
                any |= secAny;
            }
            tab.Content?.NotifyNavigatablesUpdated();
            if (tab.SideButton != null)
            {
                tab.SideButton.gameObject.SetActive(any);
                sidebar ??= tab.SideButton.GetComponentInParent<NavGroup>();
            }
        }
        sidebar?.NotifyNavigatablesUpdated();
        Plugin.Trace($"advanced settings {(now.advanced ? "shown" : "hidden")}, examples {(now.examples ? "shown" : "hidden")}");
    }

    private static void ShowTab(Tab tab)
    {
        foreach (var t in Tabs) if (t.Panel != null) t.Panel.SetActive(t == tab);
        _shown = tab;
        _described = null;
        foreach (var b in tab.Rows) Rows.Show(b);
        Plugin.Trace($"tab {tab.Mod.Name}");
    }

    /// <summary>Pressing a sidebar entry: show its panel and move into its first setting.</summary>
    private static void EnterTab(Tab tab)
    {
        if (tab != _shown) ShowTab(tab);
        if (tab.Content == null) return;
        tab.Content.SelectElement(0);
        Plugin.Trace($"entered {tab.Mod.Name}");
    }
}
