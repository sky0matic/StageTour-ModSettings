using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx.Configuration;
using RebirthClient.Common.Menu;
using RebirthClient.Common.Menu.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ModSettings;

/// <summary>A row on screen bound to one setting.</summary>
internal sealed class Bound
{
    public SettingItem Item;
    public string ModName;
    public GameObject Row;
    public Navigatable Nav;
    public ToggleField Toggle;
    public SliderField Slider;
    public CarouselField Carousel;
    /// <summary>Plain button rows (choices, keys, read-only in player menus) show "Name  value" here.</summary>
    public TMP_Text Label;
    /// <summary>Entry value and row value when last shown or written.</summary>
    public object Last, LastRow;
}

/// <summary>
/// Keeps rows and config entries in step, both ways, polled every frame (the game can't call us
/// back without class injection). Writing ConfigEntry.BoxedValue saves the file and raises
/// SettingChanged, so mods apply changes live.
/// </summary>
internal static class Rows
{
    /// <summary>Where the value starts on a plain row: "Name" on the left, value from here.</summary>
    private const string ValueAt = "<pos=62%>";

    public static string LabelFor(Bound b)
    {
        SettingItem it = b.Item;
        if (b == _capturing) return $"{it.Name}{ValueAt}<i>Press a key…</i>";
        bool plain = b.Toggle == null && b.Slider == null && b.Carousel == null;
        if (!plain || it.Kind == SettingKind.Button) return it.Name;
        string v = it.ValueText();
        return $"{it.Name}{ValueAt}{v}";
    }

    public static void SetupSlider(Bound b)
    {
        SettingItem it = b.Item;
        double min = it.Min, max = it.Max, step = it.Step;
        if (it.Kind == SettingKind.Stepper)
        {
            // No range given: allow from 0 (or 4x a negative default) to 4x the default.
            double d = Convert.ToDouble(it.Entry.DefaultValue, CultureInfo.InvariantCulture);
            double v = Current(b);
            min = Math.Min(0, Math.Min(d * 4, v));
            max = Math.Max(d == 0 ? 100 : Math.Max(0, d * 4), v);
            if (min == max) max = min + 1;
        }
        b.Slider._min = min;
        b.Slider._max = max;
        b.Slider._stepSize = step > 0 ? step : 1;
        // The game's sliders move by step x jump count per press (5 on its volume sliders).
        b.Slider._jumpStepCount = 1;
        b.Slider._decimalPlaces = it.Decimals;
        b.Slider._usePercentFormat = it.Percent;
        b.Slider._allowZeroBelowMin = false;
        b.Slider._zeroLocalizationKey = null;
    }

    private static double Current(Bound b) =>
        Convert.ToDouble(b.Item.Entry.BoxedValue, CultureInfo.InvariantCulture);

    /// <summary>Puts the entry's current value on the row.</summary>
    public static void Show(Bound b)
    {
        ConfigEntryBase e = b.Item.Entry;
        if (b.Label != null) Ui.SetText(b.Label, LabelFor(b));
        if (e == null) { b.Last = null; return; }
        object v = e.BoxedValue;
        if (b.Toggle != null) b.Toggle.SetValueWithoutNotify((bool)v);
        else if (b.Slider != null) b.Slider.SetValueWithoutNotify(Convert.ToDouble(v, CultureInfo.InvariantCulture));
        else if (b.Carousel != null) b.Carousel.SetValueWithoutNotify(Math.Max(0, Array.IndexOf(b.Item.Choices, Convert.ToString(v, CultureInfo.InvariantCulture))));
        b.Last = v;
        // What the row shows may differ slightly (snapped to the slider's step): that's not an edit.
        try { b.LastRow = FromRow(b); } catch { b.LastRow = null; }
    }

    /// <summary>The value the row shows now, as the entry's type; null for rows that don't edit.</summary>
    private static object FromRow(Bound b)
    {
        Type t = b.Item.Entry.SettingType;
        if (b.Toggle != null) return b.Toggle._value;
        if (b.Slider != null)
        {
            // Decimals is what's displayed: "50%" has none, but is stored as 0.5.
            double v = Math.Round(b.Slider._value, b.Item.Percent ? 4 : Math.Max(0, b.Item.Decimals));
            return t.IsEnum ? null : Convert.ChangeType(v, t, CultureInfo.InvariantCulture);
        }
        if (b.Carousel != null)
        {
            int i = b.Carousel._value;
            if (i < 0 || i >= b.Item.Choices.Length) return null;
            return Parse(b.Item, b.Item.Choices[i]);
        }
        return null;
    }

    private static object Parse(SettingItem it, string s)
    {
        Type t = it.Entry.SettingType;
        return t.IsEnum ? Enum.Parse(t, s) : Convert.ChangeType(s, t, CultureInfo.InvariantCulture);
    }

    private static int _syncErrors;

    /// <summary>One frame of syncing: writes an on-screen change, or shows a change made elsewhere.</summary>
    public static void Sync(Bound b)
    {
        if (b.Item.Entry == null || b == _capturing) return;
        try
        {
            object entryValue = b.Item.Entry.BoxedValue;
            object rowValue = FromRow(b);
            if (rowValue != null && !Equals(rowValue, b.LastRow)) Write(b, rowValue);
            else if (!Equals(entryValue, b.Last)) Show(b); // changed elsewhere (file, hotkey)
        }
        catch (Exception e)
        {
            if (_syncErrors++ < 5) Plugin.Logger.LogWarning($"{b.Item.Name}: {e.Message}");
        }
    }

    private static void Write(Bound b, object value)
    {
        // BepInEx saves the file and raises SettingChanged.
        b.Item.Entry.BoxedValue = value;
        b.Last = b.Item.Entry.BoxedValue;
        b.LastRow = FromRow(b) ?? value;
        Plugin.Logger.LogInfo($"{b.ModName} / {b.Item.Name} = {b.Item.ValueText()}");
        if (!Equals(b.Last, value) || b.Label != null) Show(b); // clamped by the mod's own range, or a text row
    }

    /// <summary>
    /// Pressing a plain row: buttons run their action, keys start recording, other settings step to
    /// their next value (used in the player and pause menus, where rows are plain options).
    /// </summary>
    public static void Press(Bound b)
    {
        SettingItem it = b.Item;
        switch (it.Kind)
        {
            case SettingKind.Button: it.OnPress?.Invoke(); return;
            case SettingKind.Key: StartCapture(b); return;
            case SettingKind.ReadOnly:
                Plugin.Logger.LogInfo($"{it.Name} = {it.ValueText()} (read-only here; edit the config file)");
                return;
        }
        if (it.Entry == null) return;
        object v = it.Entry.BoxedValue;
        object next = it.Kind switch
        {
            SettingKind.Toggle => !(bool)v,
            SettingKind.Choice => Parse(it, it.Choices[(Array.IndexOf(it.Choices, Convert.ToString(v, CultureInfo.InvariantCulture)) + 1) % it.Choices.Length]),
            // Up one step, back to the bottom after the top.
            SettingKind.Slider or SettingKind.Stepper => StepUp(it, Convert.ToDouble(v, CultureInfo.InvariantCulture)),
            _ => null,
        };
        if (next != null) Write(b, next);
    }

    private static object StepUp(SettingItem it, double v)
    {
        double max = it.Kind == SettingKind.Slider ? it.Max : double.MaxValue;
        double n = Math.Round(v + it.Step, Math.Max(0, it.Decimals) + 2);
        if (n > max + 1e-9) n = it.Min;
        return Convert.ChangeType(n, it.Entry.SettingType, CultureInfo.InvariantCulture);
    }

    // ---------- Recording a key ----------

    private static Bound _capturing;
    public const string CaptureHint = "Press the key to use. Backspace: cancel. Delete: no key.";
    public static bool IsCapturing(Bound b) => b != null && b == _capturing;
    private static int _captureFrame;
    private static float _captureUntil;
    private static List<Key> _keys;

    public static void StartCapture(Bound b)
    {
        if (_capturing != null && _capturing != b) EndCapture(null);
        _capturing = b;
        _captureFrame = Time.frameCount;
        _captureUntil = Time.unscaledTime + 8f;
        Show(b);
        Plugin.Trace($"recording a key for {b.Item.Name}");
    }

    /// <summary>Every frame: while recording, the first key pressed becomes the setting.</summary>
    public static void TickCapture()
    {
        Bound b = _capturing;
        if (b == null) return;
        if (b.Row == null || !b.Row.activeInHierarchy || Time.unscaledTime > _captureUntil) { EndCapture(null); return; }
        if (Time.frameCount <= _captureFrame + 1) return; // not the press that started it

        Keyboard kb;
        try { kb = Keyboard.current; }
        catch { return; } // the game can re-register devices: skip this frame
        if (kb == null) return;
        try
        {
            // Not Esc: it's the game's menu key, which would also open the player menu.
            if (kb.backspaceKey.wasPressedThisFrame) { EndCapture(null); return; }
            if (kb.deleteKey.wasPressedThisFrame) { EndCapture(""); return; }
            foreach (Key k in AllKeys())
            {
                if (!kb[k].wasPressedThisFrame) continue;
                EndCapture(k.ToString());
                return;
            }
        }
        catch (Exception e) { Plugin.Trace($"key read failed, retrying: {e.Message}"); }
    }

    private static void EndCapture(string key)
    {
        Bound b = _capturing;
        _capturing = null;
        if (b == null) return;
        if (key != null && b.Item.Entry != null) Write(b, key);
        else if (b.Row != null) Show(b);
    }

    /// <summary>Every key the keyboard has, except modifier-only and odd ones.</summary>
    private static List<Key> AllKeys()
    {
        if (_keys != null) return _keys;
        _keys = new List<Key>();
        Keyboard kb = Keyboard.current;
        foreach (Key k in Enum.GetValues(typeof(Key)))
        {
            if (k == Key.None || k == Key.Escape || k == Key.Backspace || k == Key.Delete || k == Key.IMESelected) continue;
            try { if (kb != null && kb[k] != null) _keys.Add(k); }
            catch { /* not on this keyboard */ }
        }
        return _keys;
    }
}
