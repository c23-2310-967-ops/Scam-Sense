using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The Case Report at the end of a room (see <see cref="CaseReport"/>): one panel, a few short steps, the evidence the
/// player found listed on the right. Each step is checked with CHECK, explained (right or wrong), then NEXT. Wrong
/// answers never block. Builds itself with UIKit; mouse, keyboard (Enter = CHECK / NEXT) and touch.
/// GameManager opens it after the run is saved and before the Case Closed film; it never changes the score.
/// </summary>
public class CaseReportUI : MonoBehaviour
{
    const int SortingOrder = 39;   // above the HUD and the document reader, below results and the pause menu

    static CaseReportUI instance;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    RectTransform root, optionsContent;
    TMP_Text kindText, titleText, promptText, feedbackText, evidenceText;
    ScrollRect optionsScroll;
    Button primaryButton, clearButton;

    RoomPuzzleSet set;
    List<CaseReportStep> steps;
    Action<CaseReportOutcome> onDone;
    CaseReportOutcome outcome;
    int stepIndex;
    bool checkedStep, finished;
    int openedFrame;
    LevelHUD hud;
    LevelAudio levelAudio;
    readonly System.Random rng = new System.Random();

    // Current step's answer.
    readonly HashSet<int> chosen = new HashSet<int>();
    readonly HashSet<string> chosenKeys = new HashSet<string>();
    readonly List<int> sequence = new List<int>();
    List<int> displayOrder = new List<int>();
    int[] matchAnswers = new int[0];
    List<string> roomEvidence = new List<string>();

    /// <summary>
    /// Opens the report for <paramref name="set"/>. <paramref name="askedQuestionIds"/> = this attempt's questions
    /// (a Match step shows only their rows). Returns false (and calls nothing) when the room has no report.
    /// </summary>
    public static bool Open(RoomPuzzleSet set, ICollection<string> askedQuestionIds, Action<CaseReportOutcome> done)
    {
        if (set == null || set.caseReport == null) return false;
        var steps = CaseReportGrader.StepsFor(set.caseReport, askedQuestionIds);
        if (steps.Count == 0) return false;
        if (instance == null) instance = new GameObject("CaseReportUI").AddComponent<CaseReportUI>();
        instance.Show(set, steps, done);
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
    }

    void Show(RoomPuzzleSet roomSet, List<CaseReportStep> reportSteps, Action<CaseReportOutcome> done)
    {
        set = roomSet;
        steps = reportSteps;
        onDone = done;
        outcome = new CaseReportOutcome { incident = set.caseReport.incident, total = steps.Count };
        finished = false;
        openedFrame = Time.frameCount;
        roomEvidence = RoomEvidenceKeys(set);
        root.gameObject.SetActive(true);
        InteractionGate.Acquire(this);
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);
        if (levelAudio == null) levelAudio = FindFirstObjectByType<LevelAudio>();
        if (Camera.main != null) FurnitureSounds.Play(FurnitureSounds.Kind.PaperRustle, Camera.main.transform.position, 0.5f);
        titleText.text = set.caseReport.incident;
        evidenceText.text = EvidenceList();
        ShowStep(0);
    }

    // ---------- Steps ----------

    CaseReportStep Step => steps[stepIndex];

    void ShowStep(int index)
    {
        stepIndex = index;
        checkedStep = false;
        chosen.Clear(); chosenKeys.Clear(); sequence.Clear();
        var s = Step;
        displayOrder = s.kind == CaseReportStepKind.Order ? CaseReportGrader.Shuffled(s.order.Count, rng)
                     : s.kind == CaseReportStepKind.Choice ? CaseReportGrader.Shuffled(s.options.Count, rng)
                     : new List<int>();
        matchAnswers = new int[s.kind == CaseReportStepKind.Match ? s.rows.Count : 0];
        for (int i = 0; i < matchAnswers.Length; i++) matchAnswers[i] = -1;

        string fmt = string.IsNullOrEmpty(set.caseReport.format) ? "" : $"   ·   {set.caseReport.format.ToUpperInvariant()}";
        kindText.text = $"CASE REPORT   ·   STEP {index + 1} OF {steps.Count}{fmt}";
        string brief = index == 0 && !string.IsNullOrEmpty(set.caseReport.brief)
            ? $"<color={UIKit.HexSecondary}>{set.caseReport.brief}</color>\n\n" : "";
        promptText.text = brief + $"<b>{s.prompt}</b>" + Instruction(s);
        feedbackText.text = "";
        Render();
        optionsScroll.verticalNormalizedPosition = 1f;
        if (stepFade != null) StopCoroutine(stepFade);
        stepFade = StartCoroutine(FadeStepIn());
    }

    static string Instruction(CaseReportStep s)
    {
        string tap = TouchMode.Pick("Click", "Tap");
        string line = s.kind switch
        {
            CaseReportStepKind.Choice => s.Multi ? $"{tap} every answer that fits." : $"{tap} one answer.",
            CaseReportStepKind.Evidence => $"{tap} the evidence that proves it (only what you found can be picked).",
            CaseReportStepKind.Order => $"{tap} the items in order: first, then second...",
            CaseReportStepKind.Match => "Give every row an answer.",
            _ => "",
        };
        return $"\n<size=80%><color={UIKit.HexSecondary}>{line}</color></size>";
    }

    bool Answered()
    {
        var s = Step;
        switch (s.kind)
        {
            case CaseReportStepKind.Choice: return chosen.Count > 0;
            case CaseReportStepKind.Evidence: return chosenKeys.Count > 0 || !roomEvidence.Exists(EvidenceCitations.HasFound);   // nothing found: CHECK shows the answer
            case CaseReportStepKind.Order: return sequence.Count == s.order.Count;
            case CaseReportStepKind.Match: return Array.TrueForAll(matchAnswers, a => a >= 0);
        }
        return false;
    }

    bool IsRight()
    {
        var s = Step;
        switch (s.kind)
        {
            case CaseReportStepKind.Choice: return CaseReportGrader.CheckChoice(s, chosen);
            case CaseReportStepKind.Evidence: return CaseReportGrader.CheckEvidence(s, chosenKeys);
            case CaseReportStepKind.Order: return CaseReportGrader.CheckOrder(s, sequence);
            case CaseReportStepKind.Match: return CaseReportGrader.CheckMatch(s.rows, matchAnswers);
        }
        return false;
    }

    void OnPrimary()
    {
        if (finished) { Close(); return; }
        if (!checkedStep)
        {
            if (!Answered()) return;
            checkedStep = true;
            bool right = IsRight();
            if (right) outcome.right++;
            feedbackText.text = (right ? $"<color={UIKit.HexSafe}><b>✓ RIGHT</b></color>   " : $"<color={UIKit.HexWarning}><b>NOT QUITE</b></color>   ") +
                                Step.why + (right ? "" : $"\n<color={UIKit.HexSecondary}>Correct answer: </color>{CorrectAnswer(Step)}");
            if (levelAudio != null) levelAudio.PlayClick();
            Render();
            return;
        }
        if (stepIndex < steps.Count - 1) ShowStep(stepIndex + 1);
        else ShowSummary();
    }

    string CorrectAnswer(CaseReportStep s)
    {
        switch (s.kind)
        {
            case CaseReportStepKind.Choice:
                var right = new List<string>();
                foreach (var o in s.options) if (o.correct) right.Add(o.text);
                return string.Join("; ", right);
            case CaseReportStepKind.Evidence:
                var titles = new List<string>();
                foreach (var k in s.evidenceKeys) titles.Add(EvidenceCitations.Title(k));
                return string.Join(", ", titles);
            case CaseReportStepKind.Order:
                var sb = new StringBuilder();
                for (int i = 0; i < s.order.Count; i++) sb.Append(i > 0 ? "  →  " : "").Append(s.order[i]);
                return sb.ToString();
            case CaseReportStepKind.Match:
                return "see each row.";
        }
        return "";
    }

    void ShowSummary()
    {
        finished = true;
        kindText.text = "CASE REPORT   ·   FILED";
        promptText.text = outcome.Solved
            ? $"<size=140%><color={UIKit.HexSafe}><b>SOLVED</b></color></size>\nEvery step of your report is right. The case file is stamped and closed."
            : $"<size=140%><color={UIKit.HexWarning}><b>REPORT FILED</b></color></size>\nYou got <b>{outcome.right} of {outcome.total}</b> steps right. Check the evidence again before your next case: every answer is in it.";
        feedbackText.text = $"<color={UIKit.HexSecondary}>Your report earns career XP. It doesn't change your score or stars.</color>";
        Clear(optionsContent);
        UIKit.SetLabel(primaryButton, TouchMode.Pick("CONTINUE   [Enter]", "CONTINUE"));
        clearButton.gameObject.SetActive(false);
    }

    void Close()
    {
        if (!IsOpen) return;
        root.gameObject.SetActive(false);
        InteractionGate.Release(this);
        if (hud != null) hud.SetVisible(true);
        var done = onDone;
        onDone = null;
        done?.Invoke(outcome);
    }

    [Tooltip("Seconds a new step takes to fade in.")]
    [SerializeField] float stepFadeSeconds = 0.16f;
    Coroutine stepFade;
    CanvasGroup stepGroup;

    /// <summary>A new step fades in (prompt and answers) instead of swapping in a single frame.</summary>
    System.Collections.IEnumerator FadeStepIn()
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.01f, stepFadeSeconds))
        {
            float a = Mathf.SmoothStep(0f, 1f, t);
            stepGroup.alpha = a;
            promptText.alpha = a;
            yield return null;
        }
        stepGroup.alpha = 1f;
        promptText.alpha = 1f;
        stepFade = null;
    }

    void Update()
    {
        if (!IsOpen || PauseMenu.IsPaused || Time.frameCount == openedFrame) return;
        var kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) OnPrimary();
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Development checks (TouchTour): where the report is, e.g. "step2", "step2_checked" or "filed".</summary>
    public static string DevState => !IsOpen ? "" : instance.finished ? "filed" : $"step{instance.stepIndex + 1}{(instance.checkedStep ? "_checked" : "")}";

    /// <summary>Development checks: fills in this step's answer (right, or a wrong one) without tapping.</summary>
    public static void DevAnswer(bool right)
    {
        if (!IsOpen || instance.finished || instance.checkedStep) return;
        var ui = instance;
        var s = ui.Step;
        ui.chosen.Clear(); ui.chosenKeys.Clear(); ui.sequence.Clear();
        switch (s.kind)
        {
            case CaseReportStepKind.Choice:
                for (int i = 0; i < s.options.Count; i++) if (s.options[i].correct == right) { ui.chosen.Add(i); if (!right) break; }
                break;
            case CaseReportStepKind.Evidence:
                if (right) foreach (var k in s.evidenceKeys) ui.chosenKeys.Add(k);
                else foreach (var k in ui.roomEvidence) if (!s.evidenceKeys.Contains(k)) { ui.chosenKeys.Add(k); break; }
                break;
            case CaseReportStepKind.Order:
                for (int i = 0; i < s.order.Count; i++) ui.sequence.Add(right ? i : s.order.Count - 1 - i);
                break;
            case CaseReportStepKind.Match:
                for (int i = 0; i < ui.matchAnswers.Length; i++) ui.matchAnswers[i] = right ? s.rows[i].answer : (s.rows[i].answer + 1) % s.labels.Count;
                break;
        }
        ui.Render();
    }
#endif

    // ---------- Options ----------

    void Render()
    {
        Clear(optionsContent);
        var s = Step;
        switch (s.kind)
        {
            case CaseReportStepKind.Choice:
                foreach (int i in displayOrder)
                {
                    int idx = i;
                    bool on = chosen.Contains(idx);
                    Row(s.options[idx].text, on, checkedStep ? (s.options[idx].correct ? 1 : on ? -1 : 0) : 0, () =>
                    {
                        if (s.Multi) { if (!chosen.Remove(idx)) chosen.Add(idx); }
                        else { chosen.Clear(); chosen.Add(idx); }
                        Render();
                    }, on ? "✓" : "");
                }
                break;
            case CaseReportStepKind.Evidence:
                foreach (var key in roomEvidence)
                {
                    string k = key;
                    bool found = EvidenceCitations.HasFound(k), on = chosenKeys.Contains(k);
                    bool needed = s.evidenceKeys.Contains(k);
                    string label = EvidenceCitations.Title(k) + (found ? "" : $"   <color={UIKit.HexSecondary}><size=80%>(not found)</size></color>");
                    var b = Row(label, on, checkedStep ? (needed ? 1 : on ? -1 : 0) : 0, () =>
                    {
                        if (!chosenKeys.Remove(k)) chosenKeys.Add(k);
                        Render();
                    }, on ? "✓" : "");
                    if (!found && !checkedStep) UIKit.SetInteractable(b, false);
                }
                break;
            case CaseReportStepKind.Order:
                foreach (int i in displayOrder)
                {
                    int idx = i;
                    int pos = sequence.IndexOf(idx);
                    Row(s.order[idx], pos >= 0, checkedStep ? (pos == idx ? 1 : -1) : 0, () =>
                    {
                        int at = sequence.IndexOf(idx);
                        if (at >= 0) sequence.RemoveRange(at, sequence.Count - at);   // untap: this and everything after it
                        else sequence.Add(idx);
                        Render();
                    }, pos >= 0 ? (pos + 1).ToString() : "");
                }
                break;
            case CaseReportStepKind.Match:
                for (int r = 0; r < s.rows.Count; r++) MatchRow(s, r);
                break;
        }
        clearButton.gameObject.SetActive(!checkedStep && s.kind == CaseReportStepKind.Order && sequence.Count > 0);
        UIKit.SetLabel(primaryButton, !checkedStep ? TouchMode.Pick("CHECK   [Enter]", "CHECK")
                                    : stepIndex < steps.Count - 1 ? TouchMode.Pick("NEXT   [Enter]", "NEXT") : TouchMode.Pick("FILE REPORT   [Enter]", "FILE REPORT"));
        UIKit.SetInteractable(primaryButton, checkedStep || Answered());
        LayoutRebuilder.ForceRebuildLayoutImmediate(optionsContent);
    }

    /// <summary>One tappable answer. <paramref name="verdict"/>: 1 = right, -1 = wrong pick, 0 = not judged.</summary>
    Button Row(string text, bool selected, int verdict, Action onTap, string mark)
    {
        var r = UIKit.Rect("Option", optionsContent);
        var img = r.gameObject.AddComponent<Image>();
        img.color = verdict > 0 ? new Color(UIKit.SafeButton.r, UIKit.SafeButton.g, UIKit.SafeButton.b, 0.55f)
                  : verdict < 0 ? new Color(UIKit.DangerButton.r, UIKit.DangerButton.g, UIKit.DangerButton.b, 0.55f)
                  : selected ? new Color(UIKit.AccentDark.r, UIKit.AccentDark.g, UIKit.AccentDark.b, 0.95f)
                  : new Color(UIKit.PanelRaised.r, UIKit.PanelRaised.g, UIKit.PanelRaised.b, 0.95f);
        var btn = r.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = !checkedStep;
        if (!checkedStep) btn.onClick.AddListener(() => { if (levelAudio != null) levelAudio.PlayClick(); onTap(); });
        var v = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        v.padding = new RectOffset(18, 18, 14, 14); v.spacing = 16;
        v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandWidth = false; v.childForceExpandHeight = false;
        v.childAlignment = TextAnchor.MiddleLeft;
        var markText = UIKit.Text(r, "Mark", mark, 26, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        UIKit.Size(markText, 36, 36);
        var t = UIKit.Text(r, "Text", text, 24, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft);
        t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        return btn;
    }

    void MatchRow(CaseReportStep s, int row)
    {
        var r = UIKit.Rect("MatchRow", optionsContent);
        int judged = checkedStep ? (matchAnswers[row] == s.rows[row].answer ? 1 : -1) : 0;
        UIKit.AddImage(r, judged > 0 ? new Color(UIKit.SafeButton.r, UIKit.SafeButton.g, UIKit.SafeButton.b, 0.35f)
                        : judged < 0 ? new Color(UIKit.DangerButton.r, UIKit.DangerButton.g, UIKit.DangerButton.b, 0.35f)
                        : new Color(UIKit.PanelRaised.r, UIKit.PanelRaised.g, UIKit.PanelRaised.b, 0.95f));
        var h = r.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(18, 14, 12, 12); h.spacing = 12;
        h.childControlHeight = true; h.childControlWidth = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
        h.childAlignment = TextAnchor.MiddleLeft;
        string text = s.rows[row].text + (checkedStep && !string.IsNullOrEmpty(s.rows[row].why)
            ? $"\n<size=80%><color={UIKit.HexSecondary}>{s.labels[s.rows[row].answer]}: {s.rows[row].why}</color></size>" : "");
        var t = UIKit.Text(r, "Text", text, 23, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft);
        t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        for (int l = 0; l < s.labels.Count; l++)
        {
            int label = l;
            bool on = matchAnswers[row] == label;
            var b = UIKit.HudButton(r, s.labels[label], () =>
            {
                if (levelAudio != null) levelAudio.PlayClick();
                matchAnswers[row] = label;
                Render();
            }, on ? UIKit.HudVariant.Primary : UIKit.HudVariant.Secondary, 20);
            UIKit.Size(b, 160, 58);
            var bl = b.GetComponentInChildren<TMP_Text>(true);
            if (bl != null) bl.margin = new Vector4(34, 4, 12, 4);   // room for the label beside the tick marks
            if (checkedStep) b.interactable = false;
        }
    }

    // ---------- Evidence ----------

    static List<string> RoomEvidenceKeys(RoomPuzzleSet s)
    {
        var keys = new List<string>();
        foreach (var e in s.elements)
            if (e != null)
                foreach (var r in e.rewards)
                    if (r != null && r.type == PuzzleRewardType.AddEvidence && !string.IsNullOrEmpty(r.Key) && !keys.Contains(r.Key)) keys.Add(r.Key);
        return keys;
    }

    static string EvidenceList()
    {
        var found = EvidenceCitations.Found();
        if (found.Count == 0) return $"<color={UIKit.HexSecondary}>You didn't collect any evidence in this room. Answer from what you remember.</color>";
        var engine = PuzzleDirector.Current != null ? PuzzleDirector.Current.Engine : null;
        var sb = new StringBuilder();
        foreach (var e in found)
        {
            string body = engine != null ? engine.Text(e.body) : e.body;
            sb.Append($"<color={UIKit.HexAccent}><b>{e.title}</b></color>\n{body}\n\n");
        }
        // 2026-12-17 (plan C3): what trusting a scam caused in this room. Listed for reflection only, never scored.
        var st = PuzzleDirector.Current != null ? PuzzleDirector.Current.State : null;
        if (st != null)
            foreach (var e in st.Evidence)
                if (e != null && RoomConsequences.IsConsequence(e.key))
                    sb.Append($"<color={UIKit.HexDanger}><b>{e.title}</b></color>\n{e.body}\n\n");
        return sb.ToString().TrimEnd();
    }

    static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        t.DetachChildren();
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "CaseReport Canvas", SortingOrder);
        UIKit.Dimmer(root, 0.85f);

        var panel = UIKit.Rect("Panel", root);
        panel.gameObject.AddComponent<PopupAnimator>();
        UIKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1680, 860));
        UIKit.PanelImage(panel);
        UIKit.AccentStrip(panel, null, 8f);

        kindText = UIKit.Text(panel, "Kind", "", 20, UIKit.Accent, TextAlignmentOptions.TopLeft, bold: true);
        kindText.characterSpacing = 3f;
        UIKit.Place(kindText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -30), new Vector2(1000, 28));
        titleText = UIKit.Text(panel, "Title", "", 38, UIKit.TextPrimary, TextAlignmentOptions.TopLeft, bold: true);
        UIKit.Place(titleText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -60), new Vector2(1000, 50));
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.overflowMode = TextOverflowModes.Ellipsis;
        promptText = UIKit.Text(panel, "Prompt", "", 25, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        UIKit.Place(promptText.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -120), new Vector2(1000, 150));

        // Answers (scroll: a long match list fits at any length).
        var viewport = UIKit.Rect("Options", panel);
        UIKit.Place(viewport, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -278), new Vector2(1000, 340));
        viewport.gameObject.AddComponent<RectMask2D>();
        UIKit.AddImage(viewport, new Color(0, 0, 0, 0));
        optionsContent = UIKit.Rect("Content", viewport);
        optionsContent.anchorMin = new Vector2(0, 1); optionsContent.anchorMax = new Vector2(1, 1); optionsContent.pivot = new Vector2(0.5f, 1);
        optionsContent.anchoredPosition = Vector2.zero; optionsContent.sizeDelta = Vector2.zero;
        var v = optionsContent.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 10; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.padding = new RectOffset(0, 12, 0, 6);
        optionsContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        stepGroup = viewport.gameObject.AddComponent<CanvasGroup>();
        optionsScroll = viewport.gameObject.AddComponent<ScrollRect>();
        optionsScroll.viewport = viewport; optionsScroll.content = optionsContent; optionsScroll.horizontal = false;
        optionsScroll.movementType = ScrollRect.MovementType.Clamped; optionsScroll.scrollSensitivity = 40f;

        feedbackText = UIKit.Text(panel, "Feedback", "", 22, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        UIKit.Place(feedbackText.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(48, 118), new Vector2(1000, 112));

        clearButton = UIKit.HudButton(panel, "START OVER", () => { sequence.Clear(); Render(); }, UIKit.HudVariant.Secondary, 22);
        UIKit.Place((RectTransform)clearButton.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(48, 36), new Vector2(240, 66));
        primaryButton = UIKit.HudButton(panel, "CHECK", OnPrimary, UIKit.HudVariant.Primary, 22);
        UIKit.Place((RectTransform)primaryButton.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(728, 36), new Vector2(320, 66));

        // Right: the evidence the player found, to reread while answering.
        var side = UIKit.Rect("Evidence", panel);
        UIKit.Place(side, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -30), new Vector2(560, 800));
        UIKit.AddImage(side, new Color(UIKit.Background.r, UIKit.Background.g, UIKit.Background.b, 0.7f));
        var head = UIKit.Header(side, "Your evidence");
        UIKit.Place(head.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(500, 30));
        var ev = UIKit.Rect("Viewport", side);
        UIKit.Place(ev, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -58), new Vector2(516, 724));
        ev.gameObject.AddComponent<RectMask2D>();
        UIKit.AddImage(ev, new Color(0, 0, 0, 0));
        var evContent = UIKit.Rect("Content", ev);
        evContent.anchorMin = new Vector2(0, 1); evContent.anchorMax = new Vector2(1, 1); evContent.pivot = new Vector2(0.5f, 1);
        evContent.anchoredPosition = Vector2.zero; evContent.sizeDelta = Vector2.zero;
        var ev2 = evContent.gameObject.AddComponent<VerticalLayoutGroup>();
        ev2.childControlHeight = true; ev2.childControlWidth = true; ev2.childForceExpandHeight = false; ev2.padding = new RectOffset(0, 12, 0, 12);
        evContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        evidenceText = UIKit.Text(evContent, "Body", "", 20, UIKit.TextPrimary, TextAlignmentOptions.TopLeft);
        evidenceText.lineSpacing = 4f;
        var evScroll = ev.gameObject.AddComponent<ScrollRect>();
        evScroll.viewport = ev; evScroll.content = evContent; evScroll.horizontal = false;
        evScroll.movementType = ScrollRect.MovementType.Clamped; evScroll.scrollSensitivity = 40f;
    }
}
