using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;

namespace ModSettings;

[BepInPlugin(Guid, Name, Version)]
public sealed class Plugin : BasePlugin
{
    public const string Guid = "community.stagetour.modsettings";
    public const string Name = "Mod Settings";
    public const string Version = "0.3.0";

    internal static ManualLogSource Logger;
    internal static ConfigEntry<bool> ShowAdvanced;
    internal static ConfigEntry<bool> ShowExamples;
    internal static ConfigEntry<bool> DumpMenus;

    public override void Load()
    {
        Logger = Log;
        ShowAdvanced = Config.Bind("General", "ShowAdvanced", false,
            "Also list advanced and debug settings (such as each mod's [Debug] section).");
        ShowExamples = Config.Bind("General", "ShowExamples", false,
            "Also list an example of each kind of setting mods can have. They don't change anything.");
        DumpMenus = Config.Bind("Debug", "DumpMenus", false,
            "Log the layout of each game menu the first time it opens. For development.");

        new Harmony(Guid).PatchAll(typeof(Patches));
        Log.LogInfo($"{Name} {Version} loaded");
    }

    // Step-by-step logging, so a crash shows the last step reached.
    private static int _traceLeft = 200;
    internal static void Trace(string step)
    {
        if (_traceLeft <= 0) return;
        _traceLeft--;
        Logger.LogInfo($"[trace] {step}");
    }
}
