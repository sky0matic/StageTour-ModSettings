using System;
using HarmonyLib;
using RebirthClient.Common.Menu;
using RebirthClient.Common.Menu.PlayerPanels;
using RebirthClient.Common.Players;
using RebirthClient.Gameplay.Menu;
using RebirthClient.Menu.MainMenu;

namespace ModSettings;

/// <summary>
/// Postfixes on parameterless PanelMenu.OnInitialize overrides only (patches on methods with struct
/// parameters crash this game). Every patch catches its own exceptions: one escaping into native
/// code would crash the game.
/// </summary>
internal static class Patches
{
    // The player's settings panel (Start on the player bar in menus): Track speed, Lefty flip, Microphone...
    [HarmonyPatch(typeof(ProfileSettingsPanelMenu), nameof(ProfileSettingsPanelMenu.OnInitialize))]
    [HarmonyPostfix]
    private static void ProfileSettings_Postfix(ProfileSettingsPanelMenu __instance)
    {
        try
        {
            Plugin.Trace("ProfileSettingsPanelMenu.OnInitialize");
            Dump.Once("ProfileSettingsPanelMenu", __instance.gameObject);
            Ui.FindPanelTemplates();
            Ui.AddPanelButton(__instance, __instance._microphoneBtn, after: true, ShowIn.PlayerMenu);
            Ui.OnMenuInitialized(__instance);
        }
        catch (Exception e) { Plugin.Logger.LogError($"ProfileSettings: {e}"); }
    }

    // The in-song pause menu (Start during a song).
    [HarmonyPatch(typeof(PausePanelMenu), nameof(PausePanelMenu.OnInitialize))]
    [HarmonyPostfix]
    private static void Pause_Postfix(PausePanelMenu __instance)
    {
        try
        {
            Plugin.Trace("PausePanelMenu.OnInitialize");
            Dump.Once("PausePanelMenu", __instance.gameObject);
            Ui.AddPanelButton(__instance, null, after: false, ShowIn.PauseMenu);
            Ui.OnMenuInitialized(__instance);
        }
        catch (Exception e) { Plugin.Logger.LogError($"Pause: {e}"); }
    }

    // Every panel menu, after its OnInitialize (generic list menus, controller settings...).
    // Not PanelMenu.OnInitialize itself: on the Windows build that empty method shares its code
    // with 1,600+ other empty methods (identical code folding), so patching it patches them all
    // and crashes the game at boot. Initialize has its own code on both builds.
    [HarmonyPatch(typeof(PanelMenu), nameof(PanelMenu.Initialize))]
    [HarmonyPostfix]
    private static void PanelMenu_Postfix(PanelMenu __instance)
    {
        try
        {
            // These two are handled by their own patches above.
            if (__instance.TryCast<ProfileSettingsPanelMenu>() != null || __instance.TryCast<PausePanelMenu>() != null) return;
            Dump.Once(__instance.GetIl2CppType().Name + " " + __instance.name, __instance.gameObject);
            Ui.OnMenuInitialized(__instance);
        }
        catch (Exception e) { Plugin.Logger.LogError($"PanelMenu: {e}"); }
    }

    // Presses on our own buttons and rows. Player is a class and the return a bool, so this is
    // safe to patch. Returning false skips the game's handler for our objects only.
    [HarmonyPatch(typeof(ButtonNavigatable), nameof(ButtonNavigatable.OnSubmit))]
    [HarmonyPrefix]
    private static bool OnSubmit_Prefix(ButtonNavigatable __instance, Player player, ref bool __result)
    {
        try
        {
            if (!Ui.Submit(__instance, player)) return true;
            __result = true;
            return false;
        }
        catch (Exception e) { Plugin.Logger.LogError($"OnSubmit: {e}"); return true; }
    }

    // Main menu buttons are AsyncButtonNavigatables, with their own OnSubmit(Player).
    [HarmonyPatch(typeof(AsyncButtonNavigatable), nameof(AsyncButtonNavigatable.OnSubmit))]
    [HarmonyPrefix]
    private static bool AsyncOnSubmit_Prefix(AsyncButtonNavigatable __instance, Player player, ref bool __result)
    {
        try
        {
            if (!Ui.Submit(__instance, player)) return true;
            __result = true;
            return false;
        }
        catch (Exception e) { Plugin.Logger.LogError($"OnSubmit (async): {e}"); return true; }
    }

    // The main menu's buttons, once its scene is up.
    [HarmonyPatch(typeof(MainMenu), nameof(MainMenu.Start))]
    [HarmonyPostfix]
    private static void MainMenu_Start_Postfix(MainMenu __instance)
    {
        try
        {
            Plugin.Trace("MainMenu.Start");
            Ui.AddMainMenuButton(__instance);
            Ui.FindPanelTemplates(); // kept for the pause menu, where these menus aren't loaded
        }
        catch (Exception e) { Plugin.Logger.LogError($"MainMenu: {e}"); }
    }

    // The full Settings page (main menu → Settings): log its layout and how pages are registered,
    // as the model for the Mods page.
    [HarmonyPatch(typeof(RebirthClient.Menu.SettingsMenu.SettingsMenu), nameof(RebirthClient.Menu.SettingsMenu.SettingsMenu.OnEnable))]
    [HarmonyPostfix]
    private static void SettingsMenu_OnEnable_Postfix(RebirthClient.Menu.SettingsMenu.SettingsMenu __instance)
    {
        try
        {
            Plugin.Trace("SettingsMenu.OnEnable");
            var page = __instance.GetComponentInParent<RebirthClient.Common.Menu.Pages.Page>(true);
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"SettingsMenu on '{__instance.name}', page '{(page != null ? page.name : "none")}', config '{(page?._PageConfig_k__BackingField != null ? page._PageConfig_k__BackingField.name : "none")}'");
            sb.AppendLine($"page parent: '{page?.transform.parent?.name}', active {page?.gameObject.activeSelf}");
            var pm = page?._pageManager;
            if (pm != null)
                foreach (var kv in pm._pages)
                    sb.AppendLine($"page config '{kv.Key?.name}' -> '{kv.Value?.name}'");
            Dump.ToFile("SettingsPage", page != null ? page.gameObject : __instance.gameObject, sb.ToString());
        }
        catch (Exception e) { Plugin.Logger.LogError($"SettingsMenu: {e}"); }
    }

    // A per-frame tick on the main thread, from existing Updates (no injected MonoBehaviour).
    // NavManager runs on every page, ours included; PlayerPanel covers the player panels.
    private static int _lastTickFrame = -1;
    [HarmonyPatch(typeof(NavManager), nameof(NavManager.Update))]
    [HarmonyPostfix]
    private static void NavManager_Update_Postfix() => PlayerPanel_Update_Postfix();

    [HarmonyPatch(typeof(PlayerPanel), nameof(PlayerPanel.Update))]
    [HarmonyPostfix]
    private static void PlayerPanel_Update_Postfix()
    {
        try
        {
            int frame = UnityEngine.Time.frameCount;
            if (frame == _lastTickFrame) return;
            _lastTickFrame = frame;
            Ui.Tick();
        }
        catch (Exception e) { Plugin.Logger.LogError($"Tick: {e}"); }
    }

    [HarmonyPatch(typeof(MicrophoneSettingsPanelMenu), nameof(MicrophoneSettingsPanelMenu.OnInitialize))]
    [HarmonyPostfix]
    private static void Microphone_Postfix(MicrophoneSettingsPanelMenu __instance)
    {
        try { Dump.Once("MicrophoneSettingsPanelMenu", __instance.gameObject); }
        catch (Exception e) { Plugin.Logger.LogError($"Microphone: {e}"); }
    }
}
