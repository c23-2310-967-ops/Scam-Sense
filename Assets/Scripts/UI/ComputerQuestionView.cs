using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A case question answered on a computer's own screen: the scene (<see cref="QuestionSceneView"/>), what is asked and
/// the details checked on the left; the choices, then the feedback, on the right. ComputerTerminal owns and drives it.
/// </summary>
public class ComputerQuestionView : MonoBehaviour
{
    const int MaxChoices = 4;
    const float RevealTime = 0.8f;
    static readonly float[] TextSizes = { 25f, 23f, 21f, 19f, 17f }, ChoiceSizes = { 22f, 20f, 18f, 16f };

    /// <summary>The picked choice, by its original (unshuffled) index.</summary>
    public event Action<int> ChoiceChosen;
    /// <summary>The button under the feedback.</summary>
    public event Action Closed;

    public bool IsOpen => gameObject.activeSelf;
    public bool Revealing => reveal != null;
    public RectTransform FeedbackBox => feedbackBox;
    /// <summary>The case itself: the scene and what is asked.</summary>
    public RectTransform Evidence => left;

    RectTransform left, right, decision, feedbackBox, findingBox;
    QuestionSceneView scene;
    TMP_Text question, finding, timerText, worthText, verdict, points, answer, why, score;
    HintControl hint;
    EvidenceCiteRow citeRow;
    Button closeButton;
    readonly Button[] buttons = new Button[MaxChoices];
    readonly TMP_Text[] labels = new TMP_Text[MaxChoices];
    int[] order = new int[0];
    ScamMessage message;
    Coroutine reveal;
    bool hintWasOpen;

    // ---------- Showing ----------

    /// <summary>Opens the question for answering. <paramref name="choiceOrder"/> = original indices in screen order.</summary>
    public void Open(ScamMessage m, IReadOnlyList<int> choiceOrder)
    {
        Fill(m, choiceOrder);
        decision.gameObject.SetActive(true);
        feedbackBox.gameObject.SetActive(false);
        hint.Show(m);
        citeRow.Show(m);
        for (int i = 0; i < MaxChoices; i++)
        {
            buttons[i].gameObject.SetActive(i < order.Length);
            if (i >= order.Length) continue;
            labels[i].text = $"<b>{MessagePopupUI.ChoiceLetter(i)}.</b>  {m.ChoiceText(order[i])}";
            UIKit.SetInteractable(buttons[i], true);
        }
        Fit();
        if (QualitySettings.GetQualityLevel() > 0 && isActiveAndEnabled) reveal = StartCoroutine(Reveal());
    }

    /// <summary>The result of the open question, or (<paramref name="progress"/> empty) of one answered earlier.</summary>
    public void ShowResult(ScoringSystem.AnswerResult r, IReadOnlyList<int> choiceOrder, string progress, string closeLabel)
    {
        if (!IsOpen || message != r.message) Fill(r.message, choiceOrder);
        StopReveal();
        decision.gameObject.SetActive(false);
        findingBox.gameObject.SetActive(false);
        feedbackBox.gameObject.SetActive(true);

        var m = r.message;
        string Shown(int original) => $"{Letter(original)}. {m.ChoiceText(original)}";
        verdict.text = r.isCorrect ? $"<color={UIKit.HexSafe}>✓  CORRECT</color>" : $"<color={UIKit.HexDanger}>×  INCORRECT</color>";
        points.text = progress.Length > 0 ? $"{ScoringSystem.PointsSummary(r)}   ·   answered in {ScoringSystem.Clock(r.seconds)}" : "Answered earlier";
        answer.text = r.isCorrect
            ? $"Your answer: <color={UIKit.HexSafe}><b>{Shown(m.correctChoice)}</b></color>"
            : $"You chose <b>{Shown(r.chosenChoice)}</b>.\nThe best answer is <color={UIKit.HexSafe}><b>{Shown(m.correctChoice)}</b></color>";
        why.text = MessagePopupUI.ShownLetters(r.Takeaway, Letter) + MessageInvestigation.FeedbackFor(m)
                   + (progress.Length > 0 ? EvidenceCitations.Resolve(m) : "");
        score.text = progress;
        UIKit.SetLabel(closeButton, closeLabel);
        UIKit.SetInteractable(closeButton, true);
        Fit();
    }

    public void Close()
    {
        StopReveal();
        message = null;
        gameObject.SetActive(false);
    }

    public void SetTimer(string timer, string worth)
    {
        timerText.text = timer;
        worthText.text = worth;
    }

    /// <summary>A clicked detail is explained under the question instead of on a floating card.</summary>
    public bool ShowFinding(ScamMessage m, MessageInspectable part, MessageEvidence clue, InvestigationSession.InspectOutcome outcome)
    {
        if (!IsOpen || m != message || part == null) return false;
        if (feedbackBox.gameObject.activeSelf) return true;   // answered: the feedback lists the clues
        bool key = clue != null && outcome != InvestigationSession.InspectOutcome.NoClue;
        findingBox.gameObject.SetActive(true);
        finding.text = (key ? $"<color={UIKit.HexSafe}><b>★ KEY CLUE</b></color>  " : $"<color={UIKit.HexSecondary}><b>✓ CHECKED</b></color>  ")
                       + $"<b>{part.label}</b>\n{part.finding}"
                       + (part.IsLink && !string.IsNullOrEmpty(part.linkAddress) ? $"\n<color={UIKit.HexSecondary}>Simulated link, not opened: {part.linkAddress}</color>" : "");
        Fit();
        return true;
    }

    char Letter(int original) => MessagePopupUI.ChoiceLetter(Array.IndexOf(order, original));

    void Fill(ScamMessage m, IReadOnlyList<int> choiceOrder)
    {
        StopReveal();
        gameObject.SetActive(true);
        message = m;
        order = new int[Mathf.Min(MaxChoices, choiceOrder.Count)];
        for (int i = 0; i < order.Length; i++) order[i] = choiceOrder[i];
        findingBox.gameObject.SetActive(false);

        var s = QuestionScenes.For(m);
        QuestionScenes.TrySplit(m.body, s.quote, out var parts);
        scene.Show(m, s.Kind, parts);
        MessageInvestigation.Bind(question, () => MessageInvestigation.MarkRich(m, InspectField.Body, parts.question));
    }

    void Choose(int position)
    {
        if (position >= order.Length || !buttons[position].interactable) return;
        foreach (var b in buttons) UIKit.SetInteractable(b, false);   // one answer only
        ChoiceChosen?.Invoke(order[position]);
    }

    IEnumerator Reveal()
    {
        for (float t = 0f; t < RevealTime; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            scene.SetReveal(t / RevealTime);
            yield return null;
        }
        scene.SetReveal(1f);
        reveal = null;
    }

    void StopReveal()
    {
        if (reveal == null) return;
        StopCoroutine(reveal);
        reveal = null;
        scene.SetReveal(1f);
    }

    void OnDisable() => StopReveal();

    void Update()
    {
        if (hintWasOpen == hint.Box.gameObject.activeSelf) return;   // the hint takes room: fit the choices again
        hintWasOpen = !hintWasOpen;
        Fit();
    }

    // ---------- Fitting ----------

    /// <summary>Steps the text down until both columns fit the monitor.</summary>
    void Fit()
    {
        foreach (float size in TextSizes)
        {
            scene.SetTextSize(size);
            question.fontSize = size;
            finding.fontSize = Mathf.Max(16f, size - 4f);
            if (Fits(left)) break;
        }
        if (!decision.gameObject.activeSelf) return;
        foreach (float size in ChoiceSizes)
        {
            for (int i = 0; i < order.Length; i++)
            {
                labels[i].fontSize = size;
                UIKit.Size(buttons[i], -1, Mathf.Max(54f, labels[i].GetPreferredValues(labels[i].text, right.rect.width - 100f, 0f).y + 20f));
            }
            if (Fits(decision)) break;
        }
    }

    bool Fits(RectTransform column)
    {
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(column);
        return LayoutUtility.GetPreferredHeight(column) <= ((RectTransform)transform).rect.height;
    }

    // ---------- Build ----------

    /// <summary>Creates the closed view inside <paramref name="parent"/>, inset by the given offsets.</summary>
    public static ComputerQuestionView Build(RectTransform parent, Vector2 offsetMin, Vector2 offsetMax, Func<ScoringSystem> scoring)
    {
        var root = UIKit.Rect("QuestionView", parent);
        UIKit.Stretch(root);
        root.offsetMin = offsetMin;
        root.offsetMax = offsetMax;
        UIKit.AddImage(root, new Color(UIKit.Panel.r, UIKit.Panel.g, UIKit.Panel.b, 1f));   // solid: covers the list behind it
        var v = root.gameObject.AddComponent<ComputerQuestionView>();

        v.left = Column("Left", root, 0f, 0.53f);
        UIKit.Vertical(v.left, 4, 14).childForceExpandHeight = false;
        v.scene = QuestionSceneView.Build(v.left);
        v.question = UIKit.Text(v.left, "Question", "", 25, UIKit.TextPrimary);
        v.question.margin = new Vector4(8, 0, 8, 0);
        v.findingBox = UIKit.Rect("Finding", v.left);
        UIKit.Callout(v.findingBox, UIKit.PopupTone.Info);
        UIKit.Vertical(v.findingBox, 12, 4).padding.left = 18;
        v.finding = UIKit.Text(v.findingBox, "Text", "", 20, UIKit.TextPrimary);

        v.right = Column("Right", root, 0.54f, 1f);
        UIKit.AddImage(v.right, UIKit.PanelRaised, rounded: true);
        v.decision = UIKit.Rect("Decision", v.right);
        UIKit.Stretch(v.decision);
        UIKit.Vertical(v.decision, 18, 10).childForceExpandHeight = false;
        var row = UIKit.Rect("PromptRow", v.decision);
        UIKit.Horizontal(row, 12, TextAnchor.MiddleLeft).childForceExpandHeight = false;
        UIKit.Size(row, -1, 46);
        UIKit.Text(row, "Prompt", "Choose the best answer.", 25, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true)
            .gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        v.hint = HintControl.Build(row, v.decision, scoring, 44f, 19f, 150f);
        var timer = UIKit.Rect("TimerRow", v.decision);
        UIKit.Horizontal(timer, 10).childForceExpandHeight = false;
        v.timerText = UIKit.Text(timer, "Timer", "", 19, UIKit.TextSecondary);
        v.worthText = UIKit.Text(timer, "Worth", "", 19, UIKit.TextSecondary, TextAlignmentOptions.TopRight);
        v.citeRow = EvidenceCiteRow.Build(v.decision, 17f, 40f);
        for (int i = 0; i < MaxChoices; i++)
        {
            int position = i;
            var b = UIKit.HudButton(v.decision, "", () => v.Choose(position), UIKit.HudVariant.Secondary, 22);
            b.name = $"Choice {MessagePopupUI.ChoiceLetter(i)} Button";
            var label = b.GetComponentInChildren<TMP_Text>(true);
            label.enableAutoSizing = false;
            label.characterSpacing = 0f;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.margin = new Vector4(44, 8, 20, 8);
            if (UIKit.BodyFont != null) label.font = UIKit.BodyFont;
            v.buttons[i] = b;
            v.labels[i] = label;
        }

        v.feedbackBox = UIKit.Rect("Feedback", v.right);
        UIKit.Stretch(v.feedbackBox);
        UIKit.Vertical(v.feedbackBox, 20, 10).childForceExpandHeight = false;
        v.verdict = UIKit.Text(v.feedbackBox, "Verdict", "", 32, UIKit.TextPrimary, bold: true);
        v.points = UIKit.Text(v.feedbackBox, "Points", "", 20, UIKit.TextPrimary);
        v.answer = UIKit.Text(v.feedbackBox, "Answer", "", 21, UIKit.TextPrimary);
        foreach (var t in new[] { v.verdict, v.points, v.answer }) t.gameObject.AddComponent<LayoutKeepHeight>();
        v.why = UIKit.Text(v.feedbackBox, "Why", "", 21, UIKit.TextPrimary);
        ComputerTerminal.FitToSpace(v.why, 16f);
        var footer = UIKit.Rect("Footer", v.feedbackBox);
        UIKit.Horizontal(footer, 14, TextAnchor.MiddleLeft).childForceExpandWidth = false;
        UIKit.Size(footer, -1, 58).flexibleHeight = 0f;
        v.score = UIKit.Text(footer, "Score", "", 19, UIKit.TextSecondary, TextAlignmentOptions.MidlineLeft);
        v.score.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        v.closeButton = UIKit.HudButton(footer, "Continue", v.PressClose, UIKit.HudVariant.Primary, 23);
        UIKit.Size(v.closeButton, 250, 58);

        root.gameObject.SetActive(false);
        return v;
    }

    void PressClose()
    {
        if (!closeButton.interactable) return;
        UIKit.SetInteractable(closeButton, false);
        Closed?.Invoke();
    }

    static RectTransform Column(string name, RectTransform parent, float from, float to)
    {
        var r = UIKit.Rect(name, parent);
        r.anchorMin = new Vector2(from, 0f);
        r.anchorMax = new Vector2(to, 1f);
        r.offsetMin = r.offsetMax = Vector2.zero;
        return r;
    }
}
