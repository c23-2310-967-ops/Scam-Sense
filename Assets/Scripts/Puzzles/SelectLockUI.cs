using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A computer investigation screen (2026-12-17 gameplay pass, plan A3): a list of records (sign-ins, file properties,
/// log lines) where the player flags the ones that don't fit and presses CHECK. Exactly the suspicious rows must be
/// flagged; feedback says how close the flags are, never which rows are wrong, and wrong tries never lock anyone out.
/// After a correct check each flagged row shows why it matters, then the screen closes and the evidence is presented.
/// Builds itself with UIKit, holds the InteractionGate while open, Esc or CLOSE leaves.
/// </summary>
public class SelectLockUI : MonoBehaviour
{
    const int SortingOrder = 39;
    const int MaxRows = 8;
    static SelectLockUI instance;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    RectTransform root;
    TMP_Text appText, titleText, instructionText, feedbackText;
    Button checkButton;
    readonly List<Button> rowButtons = new List<Button>();
    readonly List<TMP_Text> rowLabels = new List<TMP_Text>();
    readonly HashSet<string> chosen = new HashSet<string>();
    List<SelectRow> rows = new List<SelectRow>();
    Func<IList<string>, (bool ok, string message)> submit;
    Action onSolved;
    bool solved;
    LevelAudio levelAudio;
    LevelHUD hud;
    PopupAnimator panelAnimator;

    public static bool Open(string app, string title, string instruction, List<SelectRow> rows,
                            Func<IList<string>, (bool ok, string message)> submit, Action onSolved)
    {
        if (rows == null || rows.Count == 0 || submit == null || InteractionGate.UIOpen || PauseMenu.IsPaused) return false;
        if (instance == null) instance = new GameObject("SelectLockUI").AddComponent<SelectLockUI>();
        instance.Show(app, title, instruction, rows, submit, onSolved);
        return true;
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

    void Show(string app, string title, string instruction, List<SelectRow> list, Func<IList<string>, (bool, string)> submitFn, Action solvedFn)
    {
        submit = submitFn;
        onSolved = solvedFn;
        solved = false;
        rows = list.GetRange(0, Mathf.Min(MaxRows, list.Count));
        chosen.Clear();
        appText.text = string.IsNullOrEmpty(app) ? "INVESTIGATE" : app.ToUpperInvariant();
        titleText.text = title ?? "";
        instructionText.text = string.IsNullOrEmpty(instruction) ? "Flag every record that doesn't fit, then press CHECK." : instruction;
        feedbackText.text = "";
        UIKit.SetInteractable(checkButton, true);
        Refresh();
        root.gameObject.SetActive(true);
        if (panelAnimator != null) panelAnimator.Open();
        InteractionGate.Acquire(this);
        InteractionGate.PushEscapeHandler(this, () => { if (!solved) Close(); return true; });
        if (levelAudio == null) levelAudio = FindFirstObjectByType<LevelAudio>();
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);
        FurnitureSounds.Play2D(FurnitureSounds.Kind.PowerOn, 0.5f);
    }

    void Close()
    {
        if (!IsOpen) return;
        root.gameObject.SetActive(false);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
        if (hud != null) hud.SetVisible(true);
    }

    void Toggle(int i)
    {
        if (solved || i >= rows.Count) return;
        string id = rows[i].id;
        if (!chosen.Remove(id)) chosen.Add(id);
        feedbackText.text = "";
        FurnitureSounds.Play2D(FurnitureSounds.Kind.Pin, 0.5f);
        Refresh();
    }

    void Check()
    {
        if (solved || submit == null) return;
        var (ok, message) = submit(new List<string>(chosen));
        if (ok)
        {
            solved = true;
            UIKit.SetInteractable(checkButton, false);
            feedbackText.text = $"<color={UIKit.HexSafe}><b>{(string.IsNullOrEmpty(message) ? "That's it." : message)}</b></color>";
            FurnitureSounds.Play2D(FurnitureSounds.Kind.Match, 0.8f);
            Refresh();
            StartCoroutine(CloseSolved());
            return;
        }
        feedbackText.text = $"<color={UIKit.HexWarning}>{message}</color>";
        FurnitureSounds.Play2D(FurnitureSounds.Kind.Mismatch, 0.7f);
    }

    IEnumerator CloseSolved()
    {
        // Time to read why the flagged rows matter.
        bool anyWhy = rows.Exists(r => r.flag && !string.IsNullOrEmpty(r.why));
        yield return new WaitForSecondsRealtime(anyWhy ? 3.2f : 1f);
        var done = onSolved;
        Close();
        done?.Invoke();
    }

    void Refresh()
    {
        for (int i = 0; i < rowButtons.Count; i++)
        {
            bool used = i < rows.Count;
            rowButtons[i].gameObject.SetActive(used);
            if (!used) continue;
            var r = rows[i];
            bool on = chosen.Contains(r.id);
            string flag = on ? $"<color={UIKit.HexDanger}><b>⚑ FLAGGED</b></color>" : $"<color={UIKit.HexSecondary}>⚐ flag</color>";
            string second = solved && on && !string.IsNullOrEmpty(r.why) ? $"<color={UIKit.HexSafe}>{r.why}</color>"
                          : !string.IsNullOrEmpty(r.detail) ? $"<color={UIKit.HexSecondary}>{r.detail}</color>" : "";
            rowLabels[i].text = $"{flag}    <noparse>{r.text}</noparse>" + (second.Length > 0 ? $"\n<size=80%>{second}</size>" : "");
            rowButtons[i].GetComponent<Image>().color = on ? new Color(0.36f, 0.12f, 0.14f, 1f) : UIKit.PanelRaised;
            rowButtons[i].interactable = !solved;
        }
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "SelectLock Canvas", SortingOrder);
        UIKit.Dimmer(root, 0.8f);

        var panel = UIKit.Rect("Panel", root);
        panelAnimator = panel.gameObject.AddComponent<PopupAnimator>();
        UIKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1180, 900));
        UIKit.PanelImage(panel);
        UIKit.AccentStrip(panel, null, 8f);

        appText = UIKit.Text(panel, "App", "", 20, UIKit.Accent, TextAlignmentOptions.TopLeft, bold: true);
        appText.characterSpacing = 4f;
        UIKit.Place(appText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -34), new Vector2(1000, 28));
        titleText = UIKit.Text(panel, "Title", "", 38, UIKit.TextPrimary, TextAlignmentOptions.TopLeft, bold: true);
        UIKit.Place(titleText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -64), new Vector2(1070, 54));
        instructionText = UIKit.Text(panel, "Instruction", "", UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.TopLeft);
        UIKit.Place(instructionText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -122), new Vector2(1070, 60));

        var list = UIKit.Rect("Rows", panel);
        UIKit.Place(list, new Vector2(0, 1), new Vector2(0, 1), new Vector2(56, -192), new Vector2(1070, MaxRows * 74));
        for (int i = 0; i < MaxRows; i++)
        {
            int index = i;
            var row = UIKit.Rect("Row " + i, list);
            UIKit.Place(row, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, -i * 74), new Vector2(1070, 66));
            UIKit.AddImage(row, UIKit.PanelRaised, rounded: true);
            var b = row.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => Toggle(index));
            var label = UIKit.Text(row, "Label", "", 21, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft);
            UIKit.Place(label.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(1030, 64));
            label.overflowMode = TextOverflowModes.Ellipsis;
            label.raycastTarget = false;
            rowButtons.Add(b);
            rowLabels.Add(label);
        }

        feedbackText = UIKit.Text(panel, "Feedback", "", UIKit.SizeSmall, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        UIKit.Place(feedbackText.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 116), new Vector2(1070, 40));

        var cancel = UIKit.HudButton(panel, TouchMode.Pick("CLOSE   Esc", "CLOSE"), () => { if (!solved) Close(); }, UIKit.HudVariant.Secondary, 22);
        UIKit.Place((RectTransform)cancel.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(56, 40), new Vector2(260, 64));
        checkButton = UIKit.HudButton(panel, "CHECK", Check, UIKit.HudVariant.Primary, 24);
        UIKit.Place((RectTransform)checkButton.transform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-56, 40), new Vector2(300, 64));
    }
}
