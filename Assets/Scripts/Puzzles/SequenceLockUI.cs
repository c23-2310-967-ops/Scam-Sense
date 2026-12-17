using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ordering puzzle panel (put emails in the order they were sent, switches in the right order...). Cards start
/// shuffled; the arrows move a card up or down and CHECK ORDER tries it. Builds itself with UIKit, holds the
/// InteractionGate while open, Esc or CANCEL leaves. Wrong orders never lock the player out.
/// </summary>
public class SequenceLockUI : MonoBehaviour
{
    const int SortingOrder = 39;
    const int MaxCards = 8;
    static SequenceLockUI instance;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    RectTransform root, list;
    TMP_Text titleText, instructionText, feedbackText;
    Button checkButton;
    readonly List<string> order = new List<string>();
    readonly List<RectTransform> rows = new List<RectTransform>();
    Func<IList<string>, (bool ok, string message)> submit;
    Action onSolved;
    bool solved;
    LevelAudio levelAudio;
    LevelHUD hud;
    PopupAnimator panelAnimator;

    /// <summary>Opens with the cards shuffled (never already in the right order).</summary>
    public static bool Open(string title, string instruction, string[] correctOrder,
                            Func<IList<string>, (bool ok, string message)> submit, Action onSolved)
    {
        if (correctOrder == null || correctOrder.Length < 2 || submit == null || InteractionGate.UIOpen || PauseMenu.IsPaused) return false;
        if (instance == null) instance = new GameObject("SequenceLockUI").AddComponent<SequenceLockUI>();
        instance.Show(title, instruction, correctOrder, submit, onSolved);
        return true;
    }

    /// <summary>A shuffle that is never the identity (so the puzzle never starts solved).</summary>
    public static List<string> Shuffled(string[] cards, System.Random rng)
    {
        var l = new List<string>(cards);
        for (int attempt = 0; attempt < 10; attempt++)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (l[i], l[j]) = (l[j], l[i]); }
            bool same = true;
            for (int i = 0; i < l.Count; i++) if (l[i] != cards[i]) { same = false; break; }
            if (!same) return l;
        }
        l.Reverse();
        return l;
    }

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
        InteractionGate.Release(this);
        InteractionGate.RemoveEscapeHandler(this);
    }

    void Show(string title, string instruction, string[] correct, Func<IList<string>, (bool, string)> submitFn, Action solvedFn)
    {
        submit = submitFn;
        onSolved = solvedFn;
        solved = false;
        titleText.text = title ?? "";
        instructionText.text = string.IsNullOrEmpty(instruction) ? "Put these in the right order." : instruction;
        feedbackText.text = "";
        order.Clear();
        order.AddRange(Shuffled(correct, new System.Random()));
        if (order.Count > MaxCards) order.RemoveRange(MaxCards, order.Count - MaxCards);
        UIKit.SetInteractable(checkButton, true);
        Refresh();
        root.gameObject.SetActive(true);
        if (panelAnimator != null) panelAnimator.Open();
        InteractionGate.Acquire(this);
        InteractionGate.PushEscapeHandler(this, () => { if (!solved) Close(); return true; });
        if (levelAudio == null) levelAudio = FindFirstObjectByType<LevelAudio>();
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);
        if (levelAudio != null) levelAudio.PlayClick();
    }

    void Close()
    {
        if (!IsOpen) return;
        root.gameObject.SetActive(false);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
        if (hud != null) hud.SetVisible(true);
    }

    void Move(int index, int delta)
    {
        int j = index + delta;
        if (solved || j < 0 || j >= order.Count) return;
        (order[index], order[j]) = (order[j], order[index]);
        feedbackText.text = "";
        if (levelAudio != null) levelAudio.PlayClick();
        Refresh();
    }

    void Check()
    {
        if (solved || submit == null) return;
        var (ok, message) = submit(order);
        if (ok)
        {
            solved = true;
            UIKit.SetInteractable(checkButton, false);
            feedbackText.text = $"<color={UIKit.HexSafe}><b>{(string.IsNullOrEmpty(message) ? "Correct!" : message)}</b></color>";
            if (levelAudio != null) levelAudio.PlayAnswer(true);
            StartCoroutine(CloseSolved());
            return;
        }
        feedbackText.text = $"<color={UIKit.HexDanger}>{message}</color>";
        if (levelAudio != null) levelAudio.PlayWarning();
    }

    IEnumerator CloseSolved()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        var done = onSolved;
        Close();
        done?.Invoke();
    }

    void Refresh()
    {
        for (int i = 0; i < rows.Count; i++)
        {
            bool used = i < order.Count;
            rows[i].gameObject.SetActive(used);
            if (!used) continue;
            rows[i].GetComponentInChildren<TMP_Text>().text = $"<color={UIKit.HexAccent}><b>{i + 1}.</b></color>  <noparse>{order[i]}</noparse>";
        }
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "SequenceLock Canvas", SortingOrder);
        UIKit.Dimmer(root, 0.8f);

        var panel = UIKit.Rect("Panel", root);
        panelAnimator = panel.gameObject.AddComponent<PopupAnimator>();
        UIKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1080, 860));
        UIKit.PanelImage(panel);
        UIKit.AccentStrip(panel, null, 8f);

        var kind = UIKit.Text(panel, "Kind", "PUT IN ORDER", 20, UIKit.Accent, TextAlignmentOptions.TopLeft, bold: true);
        kind.characterSpacing = 4f;
        UIKit.Place(kind.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -34), new Vector2(900, 28));
        titleText = UIKit.Text(panel, "Title", "", 40, UIKit.TextPrimary, TextAlignmentOptions.TopLeft, bold: true);
        UIKit.Place(titleText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -64), new Vector2(970, 56));
        instructionText = UIKit.Text(panel, "Instruction", "", UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.TopLeft);
        UIKit.Place(instructionText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -124), new Vector2(970, 60));

        list = UIKit.Rect("Cards", panel);
        UIKit.Place(list, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -196), new Vector2(970, MaxCards * 66));
        for (int i = 0; i < MaxCards; i++)
        {
            int index = i;
            var row = UIKit.Rect("Card " + i, list);
            UIKit.Place(row, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 66), new Vector2(970, 58));
            UIKit.AddImage(row, UIKit.PanelRaised, rounded: true);
            var label = UIKit.Text(row, "Label", "", 22, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft);
            UIKit.Place(label.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(790, 54));
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            var up = UIKit.HudButton(row, "UP", () => Move(index, -1), UIKit.HudVariant.Secondary, 18);
            UIKit.Place((RectTransform)up.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-82, 0), new Vector2(72, 48));
            var down = UIKit.HudButton(row, "DOWN", () => Move(index, 1), UIKit.HudVariant.Secondary, 18);
            UIKit.Place((RectTransform)down.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-4, 0), new Vector2(72, 48));
            rows.Add(row);
        }

        feedbackText = UIKit.Text(panel, "Feedback", "", UIKit.SizeSmall, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        UIKit.Place(feedbackText.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 116), new Vector2(970, 40));

        var cancel = UIKit.HudButton(panel, TouchMode.Pick("CANCEL   Esc", "CANCEL"), () => { if (!solved) Close(); }, UIKit.HudVariant.Secondary, 22);
        UIKit.Place((RectTransform)cancel.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 40), new Vector2(260, 64));
        checkButton = UIKit.HudButton(panel, "CHECK ORDER", Check, UIKit.HudVariant.Primary, 24);
        UIKit.Place((RectTransform)checkButton.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-56, 40), new Vector2(300, 64));
    }
}
