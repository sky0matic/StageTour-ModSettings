using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

namespace ModSettings;

/// <summary>Logs a menu's object tree once per menu type, to learn the game's prefab layout.</summary>
internal static class Dump
{
    private static readonly HashSet<string> Done = new();
    private static int MaxLines = 160, MaxDepth = 7;

    public static void Once(string label, GameObject root)
    {
        if (!Plugin.DumpMenus.Value || root == null || !Done.Add(label)) return;
        var sb = new StringBuilder();
        int lines = 0;
        Walk(root.transform, 0, sb, ref lines);
        Plugin.Logger.LogInfo($"[dump] {label}:\n{sb}");
    }

    /// <summary>A big tree, written to BepInEx/ModSettings-&lt;label&gt;.txt instead of the log.</summary>
    public static void ToFile(string label, GameObject root, string extra = null)
    {
        if (!Plugin.DumpMenus.Value || root == null || !Done.Add("file " + label)) return;
        var sb = new StringBuilder();
        if (extra != null) sb.AppendLine(extra);
        int lines = 0;
        (MaxLines, MaxDepth) = (3000, 16);
        try { Walk(root.transform, 0, sb, ref lines); }
        finally { (MaxLines, MaxDepth) = (160, 7); }
        string path = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, $"ModSettings-{label}.txt");
        System.IO.File.WriteAllText(path, sb.ToString());
        Plugin.Logger.LogInfo($"[dump] {label}: {lines} lines written to {path}");
    }

    /// <summary>What a UnityEvent calls, as set up in the game's prefab.</summary>
    public static string Persistent(UnityEngine.Events.UnityEventBase ev)
    {
        if (ev == null) return "null";
        var sb = new StringBuilder();
        var calls = ev.m_PersistentCalls?.m_Calls;
        int n = calls?.Count ?? 0;
        for (int i = 0; i < n; i++)
        {
            var c = calls[i];
            var arg = c.m_Arguments;
            sb.Append($"[{i}] {(c.m_Target != null ? c.m_Target.GetIl2CppType().Name + " '" + c.m_Target.name + "'" : "null")}.{c.m_MethodName} mode {(int)c.m_Mode}");
            if (arg != null)
                sb.Append($" obj {(arg.m_ObjectArgument != null ? arg.m_ObjectArgument.GetIl2CppType().Name + " '" + arg.m_ObjectArgument.name + "'" : "null")} int {arg.m_IntArgument} str '{arg.m_StringArgument}'");
            sb.Append("; ");
        }
        return n == 0 ? "none" : sb.ToString();
    }

    private static void Walk(Transform t, int depth, StringBuilder sb, ref int lines)
    {
        if (lines >= MaxLines) { if (lines++ == MaxLines) sb.AppendLine("  ..."); return; }
        lines++;
        var rt = t.TryCast<RectTransform>();
        sb.Append(' ', depth * 2).Append(t.gameObject.activeSelf ? "" : "(off) ").Append(t.name).Append(" [");
        var comps = t.GetComponents<Component>();
        for (int i = 0; i < comps.Length; i++)
        {
            if (comps[i] == null) continue;
            string n = comps[i].GetIl2CppType().Name;
            if (n == "Transform" || n == "RectTransform" || n == "CanvasRenderer") continue;
            sb.Append(n).Append(' ');
        }
        sb.Append(']');
        if (MaxLines > 160 && rt != null) sb.Append($" {rt.rect.width:0}x{rt.rect.height:0}");
        var text = t.GetComponent<TMP_Text>();
        if (text != null && !string.IsNullOrEmpty(text.text)) sb.Append(" \"").Append(text.text.Replace("\n", " ")).Append('"');
        sb.AppendLine();
        if (depth >= MaxDepth) return;
        for (int i = 0; i < t.childCount; i++) Walk(t.GetChild(i), depth + 1, sb, ref lines);
    }
}
