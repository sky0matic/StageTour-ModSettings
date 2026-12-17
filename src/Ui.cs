using System;
using System.Collections.Generic;
using System.Linq;
using Gilzoide.FlexUi;
using Gilzoide.FlexUi.Yoga;
using RebirthClient.Common.Localization;
using RebirthClient.Common.Menu;
using RebirthClient.Common.Menu.PlayerPanels;
using RebirthClient.Common.Players;
using RebirthClient.Gameplay.Menu;
using RebirthClient.Menu.MainMenu;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ModSettings;

/// <summary>
/// The Mods screen, built from the game's own player-panel menus: a cloned button in the player's
/// settings panel and in the pause menu, and the game's generic list menu (PanelMenuManager's
/// custom menu prefab filled with its option prefab) for the pages. No injected classes.
/// </summary>
internal static class Ui
{
    /// <summary>Objects we create are named this plus an action id; see <see cref="Submit"/>.</summary>
    private const string NamePrefix = "ModSettings#";
    private const string ButtonText = "Mods";

    // ---------- Buttons ----------

    /// <summary>
    /// Adds "Mods" to a player menu (player settings or pause), next to <paramref name="template"/> or
    /// before the menu's last plain button. Only if some mod offers settings in that menu.
    /// </summary>
    public static void AddPanelButton(PanelMenu menu, GameObject template, bool after, ShowIn place)
    {
        Plugin.Trace($"AddPanelButton: {menu.GetIl2CppType().Name} ({place})");
        if (HasOurs(menu.transform)) return;
        bool adv = Plugin.ShowAdvanced.Value;
        if (!Catalog.Build().Any(p => p.Visible(adv, place).Any()))
        {
            Plugin.Trace($"no mod offers settings in {place}: no button");
            return;
        }
        if (template == null) template = LastPlainButton(menu);
        if (template == null) { Plugin.Logger.LogWarning($"No button to copy in {menu.name}"); return; }

        PanelMenu owner = menu;
        int index = template.transform.GetSiblingIndex();
        if (CloneButton(template, after ? index + 1 : index, _ => OpenModList(owner, place)) != null)
            Plugin.Logger.LogInfo($"Mods button added to {menu.GetIl2CppType().Name}");
    }

    /// <summary>Adds "Mods" to the main menu, just before its last button (Quit Game).</summary>
    public static void AddMainMenuButton(MainMenu mainMenu)
    {
        CanvasGroup sub = mainMenu._mainSubMenu;
        if (sub == null) { Plugin.Logger.LogWarning("Main menu buttons not found"); return; }
        Dump.Once("MainMenu main sub menu", sub.gameObject);
        if (HasOurs(sub.transform)) return;

        // The buttons in order; the last one is Quit Game, the one before it is copied (Settings).
        var buttons = sub.GetComponentsInChildren<Navigatable>(false).Where(n => n.GetComponent<SubmittableNavigatable>() != null).ToList();
        if (buttons.Count < 2) { Plugin.Logger.LogWarning($"Main menu: {buttons.Count} buttons"); return; }
        GameObject quit = buttons[^1].gameObject, template = buttons[^2].gameObject;
        if (quit.transform.parent != template.transform.parent) { Plugin.Logger.LogWarning("Main menu layout not as expected"); return; }
        Plugin.Trace($"main menu: copying '{template.name}' ({buttons[^2].GetIl2CppType().Name}), before '{quit.name}'");

        var settings = template.GetComponent<AsyncButtonNavigatable>();
        if (settings != null)
            Plugin.Logger.LogInfo($"Settings button wiring: submit {Dump.Persistent(settings._onSubmitAsync)} | selected {Dump.Persistent(settings._onSelected)}");
        try
        {
            var previews = mainMenu._allPreviews;
            if (previews != null)
                Plugin.Logger.LogInfo("Main menu previews: " + string.Join(", ", Enumerable.Range(0, previews.Length).Select(i => previews[i] != null ? previews[i].name : "null")));
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"Previews: {e.Message}"); }

        // Keeps the Settings button's wiring (PushPage, ShowPreview); both get pointed at Mods versions.
        GameObject clone = CloneButton(template, quit.transform.GetSiblingIndex(), OpenFromMainMenu, keepEvents: true);
        if (clone == null) return;
        Plugin.Logger.LogInfo("Mods button added to the main menu");
        var mods = clone.GetComponent<AsyncButtonNavigatable>();
        try { SetModsPreview(mods); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Mods preview: {e}"); }

        bool built = false;
        try { built = mods != null && ModsPage.Build(mods); }
        catch (Exception e) { Plugin.Logger.LogError($"Mods page: {e}"); }
        if (built) clone.name = "ModSettingsMods"; // the game's own PushPage wiring opens it
        else
        {
            // Fallback: the Mods list in the player's panel (our OnSubmit prefix handles the name).
            if (mods != null) mods._onSubmitAsync = new UnityEvent<AsyncButtonNavigatable.Context>();
            Plugin.Logger.LogWarning("Mods page not built: the Mods button opens the player panel list instead");
        }
        try { Compact(sub.GetComponent<FlexLayout>(), buttons.Count); }
        catch (Exception e) { Plugin.Logger.LogWarning($"Main menu layout: {e.Message}"); }
    }

    private static readonly string ModsDescription = "Change the settings of your installed mods.";

    /// <summary>
    /// The copied Settings button still shows the Settings preview when selected (its prefab wiring
    /// calls MainMenu.ShowPreview with the Settings panel). Point that call at a copy of the panel
    /// that talks about Mods instead. The game makes the call itself: no callbacks of ours.
    /// </summary>
    private static void SetModsPreview(AsyncButtonNavigatable button)
    {
        var calls = button?._onSelected?.m_PersistentCalls?.m_Calls;
        if (calls == null) return;
        for (int i = 0; i < calls.Count; i++)
        {
            var arg = calls[i].m_Arguments;
            var group = arg?.m_ObjectArgument?.TryCast<CanvasGroup>();
            if (group == null) continue;

            GameObject copy = Object.Instantiate(group.gameObject, group.transform.parent);
            copy.name = NamePrefix + "Preview";
            var cg = copy.GetComponent<CanvasGroup>();
            cg.alpha = 0f;
            Dump.Once("Settings preview", group.gameObject);

            // Title is the first text, description the last.
            var texts = copy.GetComponentsInChildren<TMP_Text>(true);
            if (texts.Length > 0) SetText(texts[0], ButtonText);
            if (texts.Length > 1) SetText(texts[texts.Length - 1], ModsDescription);

            arg.m_ObjectArgument = cg;
            button._onSelected.DirtyPersistentCalls();
            Plugin.Logger.LogInfo($"Mods preview made from '{group.name}' ({texts.Length} texts)");
            return;
        }
        Plugin.Logger.LogWarning("Mods preview: Settings button has no preview call");
    }

    internal static void SetText(TMP_Text text, string value)
    {
        if (text == null) return;
        var lt = text.GetComponent<LocalizeText>();
        if (lt != null) lt.SetTextDirectly(value);
        text.text = value;
    }

    /// <summary>
    /// Makes room for one more button in a column of <paramref name="before"/> buttons with a fixed
    /// height: halves the gap and shrinks every button evenly, so the column keeps its total height.
    /// </summary>
    private static void Compact(FlexLayout column, int before)
    {
        if (column == null) { Plugin.Logger.LogWarning("Main menu column has no FlexLayout"); return; }
        var items = new List<FlexLayout>();
        for (int i = 0; i < column.transform.childCount; i++)
        {
            var child = column.transform.GetChild(i);
            if (!child.gameObject.activeSelf) continue;
            var f = child.GetComponent<FlexLayout>();
            if (f != null) items.Add(f);
        }
        float gap = column.GapRow;
        YGValue h = items.Count > 0 ? items[0].Height : default;
        Plugin.Logger.LogInfo($"Main menu column: gap {gap}, padding {column.PaddingTop.Value}/{column.PaddingBottom.Value}, height {column.Height.Value} {column.Height.Unit}, " +
            $"{items.Count} items, item height {h.Value} {h.Unit}, min {(items.Count > 0 ? items[0].MinHeight.Value : 0)}");
        if (h.Unit != Unit.Point || items.Count != before + 1) { Plugin.Logger.LogWarning("Main menu column: not resizing (layout not as expected)"); return; }

        float newGap = gap * 0.5f;
        float newH = (before * h.Value + (before - 1) * gap - before * newGap) / (before + 1);
        column.GapRow = newGap;
        foreach (var f in items)
        {
            f.Height = new YGValue { Value = newH, Unit = Unit.Point };
            if (f.MinHeight.Unit == Unit.Point && f.MinHeight.Value > newH) f.MinHeight = new YGValue { Value = newH, Unit = Unit.Point };
        }
        column.RefreshRootLayout();
        Plugin.Logger.LogInfo($"Main menu column: buttons {h.Value:0.#} → {newH:0.#}, gap {gap:0.#} → {newGap:0.#}");
    }

    private static bool HasOurs(Transform root)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("ModSettings")) return true;
        return false;
    }

    /// <summary>Copies a game button, strips what it did, labels it "Mods" and puts it at <paramref name="siblingIndex"/>.</summary>
    private static GameObject CloneButton(GameObject template, int siblingIndex, System.Action<Player> onPress, bool keepEvents = false)
    {
        Plugin.Trace($"clone '{template.name}' under '{template.transform.parent?.name}'");
        GameObject clone = Object.Instantiate(template, template.transform.parent);
        clone.transform.SetSiblingIndex(siblingIndex);
        clone.SetActive(true);

        var button = clone.GetComponent<ButtonNavigatable>();
        var async = clone.GetComponent<AsyncButtonNavigatable>();
        if (button != null) { if (!keepEvents) ResetEvents(button); }
        else if (async != null)
        {
            if (!keepEvents)
            {
                async._onSubmitAsync = new UnityEvent<AsyncButtonNavigatable.Context>();
                async._onSelected = new UnityEvent();
            }
        }
        else { Plugin.Logger.LogWarning($"'{template.name}' isn't a button"); Object.Destroy(clone); return null; }
        Plugin.Trace("events reset");

        SetLabel(clone, ButtonText);
        clone.name = Register(onPress);
        Navigatable nav = (Navigatable)button ?? async;
        nav.SetLocked(false);

        NavGroup group = nav._NavGroup_k__BackingField ?? clone.transform.parent.GetComponentInParent<NavGroup>();
        if (group != null)
        {
            if (nav._NavGroup_k__BackingField == null) { group.AddNavigatable(nav); Plugin.Trace("added to navgroup"); }
            group.NotifyNavigatablesUpdated();
        }
        Plugin.Trace($"{clone.name} ready");
        return clone;
    }

    /// <summary>The last active button whose type is exactly ButtonNavigatable (no special behaviour attached).</summary>
    private static GameObject LastPlainButton(PanelMenu menu)
    {
        GameObject found = null;
        foreach (var b in menu.GetComponentsInChildren<ButtonNavigatable>(false))
            if (b.GetIl2CppType().FullName == "RebirthClient.Common.Menu.ButtonNavigatable" && !b.name.StartsWith(NamePrefix)) found = b.gameObject;
        return found;
    }

    /// <summary>Replaces the copied button's events, so it doesn't also do what the original did.</summary>
    internal static void ResetEvents(ButtonNavigatable b)
    {
        b._onSubmit = new Button.ButtonClickedEvent();
        b._onPlayerSubmit = new UnityEvent<Player>();
        b._onHoldSubmit = new UnityEvent<Player>();
        b._onSelected = new UnityEvent();
    }

    // ---------- Main menu → the pressing player's panel ----------

    /// <summary>Managers where our Mods list was opened from the main menu, with the depth of that list.</summary>
    private static readonly Dictionary<IntPtr, (PanelMenuManager manager, int depth)> OpenedFromMainMenu = new();
    private static readonly List<System.Action> NextFrame = new();

    /// <summary>Opens the player's panel (as Start on the player bar does) and shows the Mods list in it.</summary>
    private static void OpenFromMainMenu(Player player)
    {
        Plugin.Logger.LogInfo("Mods selected (main menu)");
        var container = Object.FindObjectOfType<PlayerPanelContainer>();
        if (container == null) { Plugin.Logger.LogWarning("No player panels"); return; }
        PlayerPanel panel = null;
        foreach (var p in container._playerPanels)
        {
            if (p == null) continue;
            Player who = p._Player_k__BackingField;
            if (who == null) continue;
            if (player != null && who.Pointer == player.Pointer) { panel = p; break; }
            panel ??= p;
        }
        PanelMenuManager manager = panel?._Menu_k__BackingField;
        if (manager == null) { Plugin.Logger.LogWarning("No player panel to open"); return; }

        Plugin.Trace($"panel {panel.name}: open {manager._IsLogicallyOpen_k__BackingField}, depth {Depth(manager)}");
        int depth;
        if (manager._IsLogicallyOpen_k__BackingField && manager._currentMenu != null)
            depth = PushList(manager._currentMenu, ModListPage(ShowIn.MainMenu));
        else
        {
            // Closed panel: OpenMenu alone shows an empty frame, so push our list as its first menu.
            depth = PushList(manager, null, ModListPage(ShowIn.MainMenu));
            if (!manager._IsLogicallyOpen_k__BackingField) { manager.OpenMenu(); Plugin.Trace("OpenMenu"); }
            Plugin.Trace($"after open: depth {Depth(manager)}, open {manager._IsLogicallyOpen_k__BackingField}, current {(manager._currentMenu != null ? manager._currentMenu.name : "null")}");
            if (manager._currentMenu == null)
            {
                Plugin.Logger.LogWarning("Mods: the panel didn't open a menu, closing it");
                manager.ForceCloseMenu();
                return;
            }
        }
        if (depth > 0) OpenedFromMainMenu[manager.Pointer] = (manager, depth);
    }

    /// <summary>Runs once a frame (from PlayerPanel.Update): deferred actions, and forgets closed panels.</summary>
    public static void Tick()
    {
        ModsPage.Tick();
        Rows.TickCapture();
        for (int i = PanelRows.Count - 1; i >= 0; i--)
        {
            var b = PanelRows[i];
            if (b.Row == null) { PanelRows.RemoveAt(i); continue; } // menu closed: row destroyed
            if (b.Row.activeInHierarchy) Rows.Sync(b);
        }
        if (NextFrame.Count > 0)
        {
            var run = NextFrame.ToArray();
            NextFrame.Clear();
            foreach (var a in run)
            {
                try { a(); }
                catch (Exception e) { Plugin.Logger.LogError($"Deferred: {e}"); }
            }
        }
        if (OpenedFromMainMenu.Count > 0)
            foreach (var k in OpenedFromMainMenu.Keys.ToList())
            {
                var m = OpenedFromMainMenu[k].manager;
                if (m == null || !m._IsLogicallyOpen_k__BackingField) OpenedFromMainMenu.Remove(k);
            }
    }

    /// <summary>Sets a cloned option's text, keeping the game's own localizer from putting its key back.</summary>
    private static void SetLabel(GameObject go, string text)
    {
        var option = go.GetComponent<PanelOptionConfigurator>();
        if (option != null) { option.SetText(text); }
        foreach (var lt in go.GetComponentsInChildren<LocalizeText>(true)) lt.SetTextDirectly(text);
        var tmp = go.GetComponentInChildren<TMP_Text>(true);
        if (tmp != null) tmp.text = text;
    }

    // ---------- Pages ----------
    //
    // The game keeps a stack of menus per player and rebuilds a menu from its prefab whenever it comes
    // back on screen (after Back). Our pages are the game's empty list menu, so we remember what each
    // one shows, keyed by player and stack depth, and fill it again every time it's rebuilt.

    private static void OpenModList(PanelMenu from, ShowIn place)
    {
        Plugin.Logger.LogInfo($"Mods selected ({place})");
        PushList(from, ModListPage(place));
    }

    private static Page ModListPage(ShowIn place) =>
        new Page("Mods", menu =>
        {
            var pages = Catalog.Build();
            LogCatalog(pages);
            bool adv = Plugin.ShowAdvanced.Value;
            var rows = pages
                .Where(p => p.Visible(adv, place).Any())
                .Select(p => new Row(p.Name, true, () => OpenModPage(menu, p, place)))
                .ToList();
            if (rows.Count == 0) rows.Add(new Row("No mod settings", false, null));
            return rows;
        });

    private static void OpenModPage(PanelMenu from, ModPage page, ShowIn place)
    {
        Plugin.Logger.LogInfo($"Mod page: {page.Name}");
        PushList(from, new Page(page.Name, menu =>
        {
            bool adv = Plugin.ShowAdvanced.Value;
            var rows = new List<Row>();
            foreach (string cat in page.Categories(adv, place))
            {
                rows.Add(new Row($"<b>{Catalog.Pretty(cat)}</b>", false, null, header: true));
                foreach (var item in page.Visible(adv, place).Where(i => i.Category == cat))
                {
                    // Pressing steps the value (flip, next choice, one step up, record a key).
                    var b = new Bound { Item = item, ModName = page.Name };
                    rows.Add(new Row(item.Name, false, () => Rows.Press(b)) { Bind = b });
                }
            }
            return rows;
        }));
    }

    private sealed record Row(string Text, bool Arrow, System.Action OnSubmit, bool header = false)
    {
        public Bound Bind { get; init; }
    }

    /// <summary>Setting rows in the player and pause menus, kept in sync while on screen.</summary>
    private static readonly List<Bound> PanelRows = new();

    /// <summary>A page: its title and how to build its rows (again each time it's shown, for fresh values).</summary>
    private sealed record Page(string Title, Func<PanelMenu, List<Row>> Rows);

    private static readonly Dictionary<(IntPtr manager, int depth), Page> Open = new();
    private static Page _pending;

    /// <summary>Pushes the game's generic list menu; it's filled when it initializes.</summary>
    private static int PushList(PanelMenu from, Page page) => PushList(from._Manager_k__BackingField, from, page);

    /// <summary>Pushes from a menu, or straight onto the manager when <paramref name="from"/> is null.</summary>
    private static int PushList(PanelMenuManager manager, PanelMenu from, Page page)
    {
        try
        {
            if (manager == null) { Plugin.Logger.LogWarning("No panel menu manager"); return -1; }
            PanelMenu prefab = manager._customPanelMenuPrefab;
            Plugin.Trace($"PushList '{page.Title}' at depth {Depth(manager)}");
            if (prefab == null || manager._optionPrefab == null) { Plugin.Logger.LogWarning("Game list menu not found"); return -1; }

            _pending = page;
            if (from != null) from.PushMenu(prefab);
            else manager.PushMenu(prefab, (Il2CppSystem.Action<PanelMenu>)null);
            int depth = Depth(manager);
            Plugin.Trace($"pushed, depth now {depth}");
            // In case the menu was built during the push without going through PanelMenu.OnInitialize.
            PanelMenu current = manager._currentMenu;
            if (_pending != null && current != null && (from == null || current.Pointer != from.Pointer))
            {
                Plugin.Trace("filling after push");
                OnMenuInitialized(current);
            }
            // Key by the depth once the push is complete: that's what a rebuild after Back will see.
            Open[(manager.Pointer, depth)] = page;
            return depth;
        }
        catch (Exception e) { Plugin.Logger.LogError($"Open '{page.Title}': {e}"); return -1; }
    }

    /// <summary>How many menus are on this player's stack, or -1 if it can't be read.</summary>
    private static int Depth(PanelMenuManager manager)
    {
        try { return manager._menus?.Count ?? -1; }
        catch (Exception e) { Plugin.Logger.LogWarning($"Menu depth: {e.Message}"); return -1; }
    }

    private static bool IsListMenu(PanelMenu menu) =>
        menu.name.StartsWith("CustomPanelMenu") && menu.GetIl2CppType().Name == "PanelMenu";

    /// <summary>Called for every menu that initializes: fills our list menus, forgets pages that were closed.</summary>
    public static void OnMenuInitialized(PanelMenu menu)
    {
        try
        {
            PanelMenuManager manager = menu._Manager_k__BackingField;
            if (manager == null) return;
            IntPtr key = manager.Pointer;
            int depth = Depth(manager);
            Page page = _pending;
            bool fresh = page != null;
            _pending = null;

            if (!IsListMenu(menu))
            {
                // One of the game's menus is showing at this depth: our pages at this depth or deeper are gone.
                foreach (var k in Open.Keys.Where(k => k.manager == key && k.depth >= depth).ToList()) Open.Remove(k);
                // Back out of a Mods list opened from the main menu: close the panel instead of showing
                // the player menu underneath (next frame, not from inside the game's menu building).
                if (OpenedFromMainMenu.TryGetValue(key, out var opened) && depth < opened.depth)
                {
                    OpenedFromMainMenu.Remove(key);
                    Plugin.Trace("back from main-menu Mods: closing panel");
                    NextFrame.Add(() => { if (manager != null) manager.ForceCloseMenu(); });
                }
                return;
            }
            if (page == null)
            {
                // A rebuild after Back, or one of the game's own list menus (which it fills itself).
                if (menu.transform.childCount > 0 || !Open.TryGetValue((key, depth), out page)) return;
                Plugin.Trace($"rebuilding '{page.Title}' at depth {depth}");
            }
            Fill(menu, page, manager._optionPrefab, fresh);
        }
        catch (Exception e) { Plugin.Logger.LogError($"Menu initialized: {e}"); }
    }

    private static void Fill(PanelMenu menu, Page page, PanelOptionConfigurator optionPrefab, bool fresh)
    {
        Navigatable first = null;
        List<Row> rows = page.Rows(menu);
        Plugin.Trace($"Fill '{page.Title}' ({rows.Count} rows)");
        menu._MenuLocalizationKey_k__BackingField = page.Title;

        NavGroup group = menu._NavGroup_k__BackingField ?? menu.GetComponent<NavGroup>() ?? menu.GetComponentInChildren<NavGroup>(true);
        Transform container = group != null ? group.transform : menu.transform;
        int rowsLogged = 0;

        FindPanelTemplates();
        foreach (var row in rows)
        {
            if (row.Bind != null && TryFieldRow(row.Bind, container, group)) { first ??= row.Bind.Nav; continue; }
            PanelOptionConfigurator opt = Object.Instantiate(optionPrefab, container);
            var r = row;
            opt.gameObject.name = Register(r.OnSubmit);
            SetLabel(opt.gameObject, r.Text);
            if (opt._arrow != null) opt._arrow.SetActive(r.Arrow);
            if (r.header) opt.SetContentAlpha(0.6f);
            var nav = opt.GetComponent<ButtonNavigatable>();
            if (nav != null && r.header)
            {
                // Section headers are labels: no button, so navigation skips them.
                Object.DestroyImmediate(nav);
                nav = null;
            }
            if (nav != null) ResetEvents(nav);
            if (nav != null && first == null) first = nav;
            if (nav != null && nav._NavGroup_k__BackingField == null && group != null) group.AddNavigatable(nav);
            if (r.Bind != null)
            {
                r.Bind.Row = opt.gameObject;
                r.Bind.Nav = nav;
                r.Bind.Label = opt._text;
                if (r.Bind.Label != null) r.Bind.Label.richText = true;
                Rows.Show(r.Bind);
                PanelRows.Add(r.Bind);
            }
            if (rowsLogged++ < 2) Plugin.Trace($"row '{r.Text}' added");
        }
        group?.NotifyNavigatablesUpdated();
        // A newly opened list starts on its first setting (section names can't be selected). After
        // Back, the game puts the cursor back where it was.
        if (fresh && group != null && first != null) group.SelectNavigatable(first);
        Plugin.Trace("filled");
    }

    // ---------- Real slider and toggle rows in the player and pause menus ----------

    private static GameObject _panelSlider, _panelToggle, _panelHolder;

    /// <summary>
    /// The game's own panel rows to copy: the player menu's Track Speed slider and Lefty Flip toggle
    /// (or the microphone menu's slider). In a song those menus aren't loaded, so copies are kept
    /// from the main menu in a hidden holder that survives scene changes.
    /// </summary>
    public static void FindPanelTemplates()
    {
        if (_panelSlider != null && _panelToggle != null) return;
        try
        {
            GameObject slider = null, toggle = null;
            foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<ProfileSettingsPanelMenu>()))
            {
                var m = o?.TryCast<ProfileSettingsPanelMenu>();
                if (m == null) continue;
                if (slider == null && m._trackSpeedSlider != null) slider = m._trackSpeedSlider.gameObject;
                if (toggle == null && m._leftyFlipToggle != null) toggle = m._leftyFlipToggle.gameObject;
            }
            if (slider == null)
                foreach (var o in Resources.FindObjectsOfTypeAll(Il2CppInterop.Runtime.Il2CppType.Of<MicrophoneSettingsPanelMenu>()))
                {
                    var m = o?.TryCast<MicrophoneSettingsPanelMenu>();
                    if (m?._microphoneVolumeSlider != null) { slider = m._microphoneVolumeSlider.gameObject; break; }
                }
            if (_panelHolder == null && (slider != null || toggle != null))
            {
                _panelHolder = new GameObject("ModSettingsPanelTemplates");
                _panelHolder.SetActive(false);
                Object.DontDestroyOnLoad(_panelHolder);
            }
            if (_panelSlider == null && slider != null) { _panelSlider = Object.Instantiate(slider, _panelHolder.transform); _panelSlider.name = "Slider"; }
            if (_panelToggle == null && toggle != null) { _panelToggle = Object.Instantiate(toggle, _panelHolder.transform); _panelToggle.name = "Toggle"; }
            Plugin.Trace($"panel templates: slider {(_panelSlider != null ? _panelSlider.name : "none")}, toggle {(_panelToggle != null ? _panelToggle.name : "none")}");
        }
        catch (Exception e) { Plugin.Logger.LogWarning($"Panel templates: {e.Message}"); }
    }

    /// <summary>A copy of the game's panel slider or toggle for this setting; false to use a plain row.</summary>
    private static bool TryFieldRow(Bound b, Transform container, NavGroup group)
    {
        SettingKind kind = b.Item.Kind;
        GameObject tpl = kind == SettingKind.Toggle ? _panelToggle
            : kind is SettingKind.Slider or SettingKind.Stepper ? _panelSlider : null;
        if (tpl == null) return false;
        GameObject row = null;
        try
        {
            row = Object.Instantiate(tpl, container);
            row.name = "ModSettingsField";
            row.SetActive(true);
            b.Row = row;
            if (kind == SettingKind.Toggle)
            {
                b.Toggle = row.GetComponent<ToggleField>();
                b.Toggle._onValueChanged = new UnityEvent<bool>();
                b.Toggle._onSelectedChange = new UnityEvent<bool>();
                b.Nav = b.Toggle;
            }
            else
            {
                b.Slider = row.GetComponent<SliderField>();
                b.Slider._onValueChanged = new UnityEvent<double>();
                b.Nav = b.Slider;
                Rows.SetupSlider(b);
            }
            // Label: the row's first text ("Track Speed"); the slider's value text is its own.
            foreach (var lt in row.GetComponentsInChildren<LocalizeText>(true))
            {
                var t = lt.GetComponent<TMP_Text>();
                if (b.Slider != null && b.Slider._valueText != null && t != null && t.Pointer == b.Slider._valueText.Pointer) continue;
                Ui.SetText(t, b.Item.Name);
                break;
            }
            if (b.Nav._NavGroup_k__BackingField == null && group != null) group.AddNavigatable(b.Nav);
            Rows.Show(b);
            PanelRows.Add(b);
            return true;
        }
        catch (Exception e)
        {
            Plugin.Logger.LogWarning($"{b.Item.Name}: plain row instead ({e.Message})");
            if (row != null) Object.DestroyImmediate(row);
            b.Row = null; b.Toggle = null; b.Slider = null; b.Nav = null;
            return false;
        }
    }

    // C# delegates can't be handed to the game: Il2CppInterop's delegate conversion injects a class,
    // which crashes STAGE TOUR. Instead each object we create is named with an id, and a prefix on
    // ButtonNavigatable.OnSubmit runs the matching action.
    private static readonly Dictionary<int, System.Action<Player>> Actions = new();
    private static int _nextId;

    private static string Register(System.Action action) => Register(action == null ? null : _ => action());

    internal static string Register(System.Action<Player> action)
    {
        int id = ++_nextId;
        Actions[id] = action;
        return NamePrefix + id;
    }

    /// <summary>True if this is one of ours (then the game's own submit is skipped).</summary>
    public static bool Submit(Component button, Player player)
    {
        string name = button.gameObject.name;
        if (!name.StartsWith(NamePrefix)) return false;
        Plugin.Trace($"submit {name}");
        if (int.TryParse(name.AsSpan(NamePrefix.Length), out int id) && Actions.TryGetValue(id, out var a))
        {
            try { a?.Invoke(player); }
            catch (Exception e) { Plugin.Logger.LogError($"Menu action: {e}"); }
        }
        return true;
    }

    private static bool _catalogLogged;
    private static void LogCatalog(List<ModPage> pages)
    {
        if (_catalogLogged) return;
        _catalogLogged = true;
        foreach (var p in pages)
        {
            Plugin.Logger.LogInfo($"[catalog] {p.Name} {p.Version} ({p.Guid}): {p.Items.Count} settings");
            foreach (var i in p.Items)
                Plugin.Logger.LogInfo($"[catalog]   [{i.Category}] {i.Name}: {i.Kind}{(i.Kind == SettingKind.Slider ? $" {i.Min}..{i.Max} step {i.Step}" : "")}{(i.Advanced ? " (advanced)" : "")}{(i.ShowIn != ShowIn.MainMenu ? $" ({i.ShowIn})" : "")} = {i.ValueText()}");
        }
    }
}
