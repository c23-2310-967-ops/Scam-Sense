using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The keypad (digit codes) and password login panel used by every code lock in every room. Builds itself on first
/// use with UIKit. Type on the keyboard (or click the keypad), Enter to try, Esc or CANCEL to leave.
/// The right-hand column shows the Investigation Notebook, so the player never has to walk back to re-read a clue.
/// While open it holds the InteractionGate (player frozen, cursor free). Wrong tries never lock the player out.
/// </summary>
public class CodeLockUI : MonoBehaviour
{
    public class Request
    {
        public string title = "Lock", subtitle = "";
        /// <summary>Password field (any text) instead of the digit keypad.</summary>
        public bool password;
        public int maxLength = 4;
        /// <summary>Notebook lines shown beside the lock (rich text).</summary>
        public List<string> notebook = new List<string>();
        /// <summary>Checks a try: (true, "UNLOCKED") closes the panel, (false, message) shows the message.</summary>
        public Func<string, (bool ok, string message)> submit;
        /// <summary>Called after the panel has closed following a correct entry.</summary>
        public Action onSolved;
    }

    const int SortingOrder = 39;
    static CodeLockUI instance;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    RectTransform root, keypad, letters;
    TMP_Text titleText, subtitleText, displayText, feedbackText, notebookText, typeHint;
    Button enterButton;
    readonly StringBuilder entry = new StringBuilder();
    Request request;
    bool solved;
    int openedFrame;
    LevelAudio levelAudio;
    LevelHUD hud;
    PopupAnimator panelAnimator;

    public static bool Open(Request r)
    {
        if (r == null || r.submit == null || InteractionGate.UIOpen || PauseMenu.IsPaused) return false;
        if (instance == null) instance = new GameObject("CodeLockUI").AddComponent<CodeLockUI>();
        instance.Show(r);
        return true;
    }

    /// <summary>The current entry (tests and tools).</summary>
    public static string Entry => instance != null ? instance.entry.ToString() : "";

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
        root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        Unhook();
        InteractionGate.Release(this);
        InteractionGate.RemoveEscapeHandler(this);
    }

    void Show(Request r)
    {
        request = r;
        solved = false;
        entry.Clear();
        openedFrame = Time.frameCount;
        titleText.text = r.title ?? "Lock";
        subtitleText.text = r.subtitle ?? "";
        feedbackText.text = "";
        keypad.gameObject.SetActive(!r.password);
        typeHint.gameObject.SetActive(r.password && !TouchMode.On);
        if (letters != null) letters.gameObject.SetActive(r.password);
        notebookText.text = r.notebook != null && r.notebook.Count > 0
            ? string.Join("\n\n", r.notebook)
            : $"<color={UIKit.HexSecondary}>Nothing written yet. Clues you find in the room appear here.</color>";
        UIKit.SetInteractable(enterButton, true);
        Refresh();
        root.gameObject.SetActive(true);
        if (panelAnimator != null) panelAnimator.Open();
        InteractionGate.Acquire(this);
        InteractionGate.PushEscapeHandler(this, () => { Cancel(); return true; });
        if (Keyboard.current != null) Keyboard.current.onTextInput += OnText;
        if (levelAudio == null) levelAudio = FindFirstObjectByType<LevelAudio>();
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);
        if (levelAudio != null) levelAudio.PlayClick();
    }

    void Unhook()
    {
        if (Keyboard.current != null) Keyboard.current.onTextInput -= OnText;
    }

    void Close()
    {
        if (!IsOpen) return;
        Unhook();
        root.gameObject.SetActive(false);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
        if (hud != null) hud.SetVisible(true);
    }

    void Cancel()
    {
        if (solved) return;   // closing on its own
        Close();
    }

    // ---------- Input ----------

    void OnText(char c)
    {
        if (!IsOpen || solved || Time.frameCount == openedFrame || char.IsControl(c)) return;
        Type(c);
    }

    void Type(char c)
    {
        if (request == null || solved) return;
        if (!request.password && !char.IsDigit(c)) return;
        if (entry.Length >= Mathf.Max(1, request.maxLength)) return;
        entry.Append(c);
        feedbackText.text = "";
        Refresh();
    }

    void Backspace()
    {
        if (solved || entry.Length == 0) return;
        entry.Length--;
        Refresh();
    }

    void Clear()
    {
        if (solved) return;
        entry.Clear();
        Refresh();
    }

    void Update()
    {
        if (!IsOpen || PauseMenu.IsPaused || solved) return;
        var kb = Keyboard.current;
        if (kb == null || Time.frameCount == openedFrame) return;
        if (kb.backspaceKey.wasPressedThisFrame) Backspace();
        if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit();
    }

    void Submit()
    {
        if (solved || request == null) return;
        if (entry.Length == 0) { feedbackText.text = $"<color={UIKit.HexWarning}>Type the {(request.password ? "password" : "code")} first.</color>"; return; }
        var (ok, message) = request.submit(entry.ToString());
        if (ok)
        {
            solved = true;
            UIKit.SetInteractable(enterButton, false);
            feedbackText.text = $"<color={UIKit.HexSafe}><b>{(string.IsNullOrEmpty(message) ? "UNLOCKED" : message)}</b></color>";
            displayText.color = UIKit.Safe;
            if (levelAudio != null) levelAudio.PlayAnswer(true);
            StartCoroutine(CloseSolved());
            return;
        }
        feedbackText.text = $"<color={UIKit.HexDanger}>{message}</color>";
        if (levelAudio != null) levelAudio.PlayWarning();
        entry.Clear();
        Refresh();
        StartCoroutine(Shake(displayText.rectTransform));
    }

    IEnumerator CloseSolved()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        displayText.color = UIKit.TextPrimary;
        var done = request != null ? request.onSolved : null;
        Close();
        done?.Invoke();
    }

    static IEnumerator Shake(RectTransform r)
    {
        Vector2 start = r.anchoredPosition;
        for (float t = 0f; t < 0.3f; t += Time.unscaledDeltaTime)
        {
            r.anchoredPosition = start + new Vector2(Mathf.Sin(t * 60f) * 8f, 0f);
            yield return null;
        }
        r.anchoredPosition = start;
    }

    void Refresh()
    {
        if (request == null) return;
        if (request.password)
        {
            displayText.text = entry.Length > 0 ? "<noparse>" + entry.ToString().Replace("</noparse>", "") + "</noparse><color=#38BDF8>|</color>" : $"<color={UIKit.HexSecondary}>type here...</color>";
            return;
        }
        var sb = new StringBuilder();
        for (int i = 0; i < request.maxLength; i++)
        {
            if (i > 0) sb.Append("  ");
            sb.Append(i < entry.Length ? entry[i].ToString() : $"<color={UIKit.HexSecondary}>_</color>");
        }
        displayText.text = sb.ToString();
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "CodeLock Canvas", SortingOrder);
        UIKit.Dimmer(root, 0.8f);

        var panel = UIKit.Rect("Panel", root);
        panelAnimator = panel.gameObject.AddComponent<PopupAnimator>();
        UIKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 760));
        UIKit.PanelImage(panel);
        UIKit.AccentStrip(panel, null, 8f);

        var kind = UIKit.Text(panel, "Kind", "LOCKED", 20, UIKit.Accent, TextAlignmentOptions.TopLeft, bold: true);
        kind.characterSpacing = 4f;
        UIKit.Place(kind.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -34), new Vector2(560, 28));
        titleText = UIKit.Text(panel, "Title", "", 40, UIKit.TextPrimary, TextAlignmentOptions.TopLeft, bold: true);
        UIKit.Place(titleText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -64), new Vector2(600, 56));
        subtitleText = UIKit.Text(panel, "Subtitle", "", UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.TopLeft);
        UIKit.Place(subtitleText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -124), new Vector2(600, 34));

        // Display
        var box = UIKit.Rect("Display", panel);
        UIKit.Place(box, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -172), new Vector2(600, 96));
        UIKit.AddImage(box, UIKit.Background, rounded: true);
        displayText = UIKit.Text(box, "Value", "", 52, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        UIKit.Stretch(displayText.rectTransform, 8f);
        displayText.textWrappingMode = TextWrappingModes.NoWrap;
        displayText.overflowMode = TextOverflowModes.Ellipsis;

        feedbackText = UIKit.Text(panel, "Feedback", "", UIKit.SizeSmall, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        UIKit.Place(feedbackText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -280), new Vector2(600, 64));

        // Keypad (digit codes)
        keypad = UIKit.Rect("Keypad", panel);
        UIKit.Place(keypad, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -350), new Vector2(600, 300));
        string[] keys = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "CLR", "0", "DEL" };
        for (int i = 0; i < keys.Length; i++)
        {
            string k = keys[i];
            UnityEngine.Events.UnityAction act = k == "CLR" ? Clear : k == "DEL" ? Backspace : (UnityEngine.Events.UnityAction)(() => Type(k[0]));
            var b = UIKit.HudButton(keypad, k, act, UIKit.HudVariant.Secondary, 26);
            int col = i % 3, row = i / 3;
            UIKit.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(col * 200, -row * 74), new Vector2(188, 64));
        }
        typeHint = UIKit.Text(panel, "TypeHint", $"Type on your keyboard, then press {UIKit.Key("Enter")}.\nLetter case doesn't matter unless the clue says so.",
            UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.TopLeft);
        UIKit.Place(typeHint.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -360), new Vector2(600, 90));

        if (TouchMode.On) BuildLetters(panel);

        // Notebook column
        var nb = UIKit.Rect("Notebook", panel);
        UIKit.Place(nb, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-56, -34), new Vector2(420, 600));
        UIKit.AddImage(nb, UIKit.PanelRaised, rounded: true);
        var nbHead = UIKit.Text(nb, "Head", "NOTEBOOK", 20, UIKit.Accent, TextAlignmentOptions.TopLeft, bold: true);
        nbHead.characterSpacing = 4f;
        UIKit.Place(nbHead.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -20), new Vector2(370, 28));
        notebookText = UIKit.Text(nb, "Lines", "", 22, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        UIKit.Place(notebookText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -60), new Vector2(370, 520));
        notebookText.overflowMode = TextOverflowModes.Ellipsis;

        // Footer
        var cancel = UIKit.HudButton(panel, TouchMode.Pick("CANCEL   Esc", "CANCEL"), Cancel, UIKit.HudVariant.Secondary, 22);
        UIKit.Place((RectTransform)cancel.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 40), new Vector2(260, 64));
        enterButton = UIKit.HudButton(panel, "ENTER", Submit, UIKit.HudVariant.Primary, 24);
        UIKit.Place((RectTransform)enterButton.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(396, 40), new Vector2(260, 64));
    }

    /// <summary>On-screen letters and numbers for passwords (phones have no keyboard to type on). Case never matters, so it is lower case only.</summary>
    void BuildLetters(RectTransform panel)
    {
        letters = UIKit.Rect("Letters", panel);
        UIKit.Place(letters, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -344), new Vector2(640, 300));
        string[] rows = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm<" };
        const float w = 64f, h = 76f;
        for (int r = 0; r < rows.Length; r++)
        {
            string keys = rows[r];
            float x = (640f - keys.Length * w) * 0.5f;
            for (int i = 0; i < keys.Length; i++)
            {
                char c = keys[i];
                var b = c == '<' ? UIKit.Button(letters, "DEL", Backspace, UIKit.Primary, 20) : UIKit.Button(letters, c.ToString(), () => Type(c), UIKit.Secondary, 30);
                var accent = b.transform.Find("Accent");
                if (accent != null) accent.gameObject.SetActive(false);
                b.GetComponentInChildren<TMP_Text>().margin = Vector4.zero;
                UIKit.Place((RectTransform)b.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x + i * w, -r * h), new Vector2(w - 6f, h - 8f));
            }
        }
        letters.gameObject.SetActive(false);
    }
}
