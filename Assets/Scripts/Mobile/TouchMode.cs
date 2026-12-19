using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// Decides whether the game is played by touch (Android), and turns on-screen buttons into the same key presses the
/// PC version uses, so every puzzle, computer and menu keeps its original code. On a PC everything here is inactive
/// and the game behaves exactly as before; start it with -touch to try the phone controls with the mouse.
/// </summary>
public static class TouchMode
{
    static bool? on;

    /// <summary>True on a phone or tablet (or a PC started with -touch).</summary>
    public static bool On
    {
        get
        {
            if (!on.HasValue) on = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-touch") >= 0;
            return on.Value;
        }
    }

    /// <summary>Tests and tools: pretend to be a phone (null = find out again).</summary>
    public static void Force(bool? value) => on = value;

    /// <summary>The PC wording, or the phone wording.</summary>
    public static string Pick(string pc, string touch) => On ? touch : pc;

    // ---------- Screen size ----------

    /// <summary>
    /// Phone canvases are laid out on 1920 x 920 instead of 1920 x 1080, so text and buttons are about 17% larger on
    /// a long phone screen. The layout always fits whole ("Expand"), and the tallest panel (860) still fits.
    /// </summary>
    public static readonly Vector2 Reference = new Vector2(1920f, 920f);

    /// <summary>Height of a screen canvas in layout units (1080 on a PC).</summary>
    public static float CanvasHeight =>
        !On || Screen.width <= 0 || Screen.height <= 0 ? 1080f
        : Screen.height / Mathf.Min(Screen.width / Reference.x, Screen.height / Reference.y);

    // ---------- Keys ----------

    static Keyboard keyboard;
    static readonly HashSet<Key> held = new HashSet<Key>();
    static readonly List<KeyValuePair<Key, int>> taps = new List<KeyValuePair<Key, int>>();   // key, frame to let go

    /// <summary>Presses a key for a moment, as if it had been tapped on a keyboard.</summary>
    public static void Tap(Key key)
    {
        taps.RemoveAll(t => t.Key == key);
        taps.Add(new KeyValuePair<Key, int>(key, Time.frameCount + 2));
        held.Add(key);
        Send();
    }

    /// <summary>Lets go of tapped keys (called every frame by MobileRuntime).</summary>
    public static void Tick()
    {
        bool changed = false;
        for (int i = taps.Count - 1; i >= 0; i--)
        {
            if (Time.frameCount < taps[i].Value) continue;
            held.Remove(taps[i].Key);
            taps.RemoveAt(i);
            changed = true;
        }
        if (changed) Send();
    }

    /// <summary>Adds the on-screen keyboard device. Without one, scripts that check for a keyboard would switch themselves off.</summary>
    public static void EnsureKeyboard()
    {
        if (keyboard == null || !keyboard.added) keyboard = InputSystem.AddDevice<Keyboard>("ScamSenseTouchKeys");
        if (Keyboard.current == null) keyboard.MakeCurrent();
    }

    static void Send()
    {
        EnsureKeyboard();
        var keys = new Key[held.Count];
        held.CopyTo(keys);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
    }

    // ---------- Pointer (finger or mouse) ----------

    public static bool PointerHeld =>
        (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
        (On && Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed);

    public static bool PointerPressedThisFrame =>
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (On && Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame);

    // ---------- Wording ----------

    /// <summary>What a key is called on the touch screen.</summary>
    public static string KeyLabel(string key)
    {
        switch (key)
        {
            case "E": return "TAP";
            case "H": return "HINT";
            case "N": return "NOTEBOOK";
            case "Tab": return "Task list";
            case "Esc": return "MENU";
            case "Space": return "STAND";
            case "Enter": return "NEXT";
            case "W A S D": return "Left stick";
            case "Mouse": return "Drag the screen";
            default: return key;
        }
    }

    static readonly Dictionary<string, string> wordCache = new Dictionary<string, string>();

    /// <summary>Instructions written for a keyboard and mouse, in phone words. Only for control instructions, never for question text.</summary>
    public static string Words(string s)
    {
        if (!On || string.IsNullOrEmpty(s)) return s;
        if (wordCache.TryGetValue(s, out var done)) return done;
        string t = Regex.Replace(s, @"\bPress \[?E\]?(?![\w'])", "Tap the prompt");
        t = Regex.Replace(t, @"\bpress \[?E\]?(?![\w'])", "tap the prompt");
        t = t.Replace("Space: stand up", "STAND button: stand up").Replace("Click or tap", "Tap").Replace("NEXT  (Enter)", "NEXT");
        t = t.Replace("(E)", "(tap the prompt)").Replace("N opens your Notebook.", "Tap NOTEBOOK to read your notes.").Replace("this PC", "this device");
        t = Regex.Replace(t, @"\bCLICK\b", "TAP");
        t = Regex.Replace(t, @"\bClick\b", "Tap");
        t = Regex.Replace(t, @"\bclick\b", "tap");
        if (wordCache.Count > 400) wordCache.Clear();
        return wordCache[s] = t;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        on = null;
        keyboard = null;
        held.Clear();
        taps.Clear();
        wordCache.Clear();
    }
}
