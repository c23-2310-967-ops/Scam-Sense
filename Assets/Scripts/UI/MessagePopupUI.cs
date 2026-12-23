using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Full-screen message view used for text messages (and for emails if the scene has no ComputerTerminal).
/// Left: a smartphone (SMS), a mail window (Email) or a case-question sheet (choice questions). Right: the decision
/// card with the response timer and SCAM / LEGITIMATE buttons - or, for a choice question, its answer buttons in
/// this attempt's shuffled order - which turns into the feedback card after answering.
/// Builds itself at runtime. QuizManager drives it through IMessagePresenter (and IChoicePresenter).
/// </summary>
public class MessagePopupUI : MonoBehaviour, IMessagePresenter, IChoicePresenter, IPresenterTiming, IInvestigationDock, IInvestigationInline, IRecheckPresenter, IMistakeStage, ITutorialTargets
{
    // ---------- Interactive activities (simulated app + evidence board + clue gate) ----------

    private ActivityView activityView;
    private Button skipGateButton;
    private bool gateLocked;
    private const float ActivityWindowWidth = 1000f, SheetWidth = 900f, ActivityCaseTextSize = 25f;
    static readonly float[] ActivityScales = { 1f, 0.93f, 0.86f, 0.8f };

    /// <summary>
    /// Long activities step their text down (never below 80%) until the whole case sheet fits the screen,
    /// instead of running off the bottom. Most cases stay at full size.
    /// </summary>
    /// <summary>Activities get tighter sheet margins; the "fictional" note moves into the app's title bar.</summary>
    void SetSheetSpacing(bool activity)
    {
        var v = questionBody.transform.parent.GetComponent<VerticalLayoutGroup>();
        int pad = activity ? 26 : 38;
        int side = activity ? 32 : 38;   // the plain sheet keeps its original 38 on every side
        v.padding = new RectOffset(side, side, pad, pad);
        v.spacing = activity ? 12f : 16f;
        qwFooter.gameObject.SetActive(!activity);
    }

    /// <summary>Thickens (or restores) one text's glyph strokes through its own material instance (others are unaffected).</summary>
    public static void SetInkWeight(TMP_Text t, float dilate)
    {
        var mat = t.fontMaterial;   // per-text instance
        if (mat.HasProperty(ShaderUtilities.ID_FaceDilate)) mat.SetFloat(ShaderUtilities.ID_FaceDilate, dilate);
    }

    void FitQuestionWindow()
    {
        if (activityView == null || !activityView.IsShowing || !questionWindow.gameObject.activeInHierarchy) return;
        float max = content != null && content.rect.height > 100f ? content.rect.height : 1000f;
        foreach (float k in ActivityScales)
        {
            activityView.ApplyScale(k);
            questionBody.fontSize = Mathf.Round(ActivityCaseTextSize * Mathf.Lerp(1f, 0.88f, (1f - k) / 0.2f));
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(questionWindow);
            if (LayoutUtility.GetPreferredHeight(questionWindow) <= max) return;
        }
    }

    /// <summary>Inspection results of an activity go on its evidence board (not the floating card).</summary>
    public bool ShowFinding(ScamMessage msg, MessageInspectable part, MessageEvidence clue, InvestigationSession.InspectOutcome outcome)
    {
        if (activityView == null || !activityView.ShowFinding(msg, part, clue, outcome)) return false;
        UpdateGate(msg);
        RelayoutQuestion();
        return true;
    }

    /// <summary>Key clues the open activity still needs before its answers unlock (0 = open).</summary>
    int CluesStillNeeded(ScamMessage msg)
    {
        if (msg == null || !msg.HasActivity || activityView == null || !activityView.IsShowing) return 0;
        int need = Mathf.Min(msg.activity.minClues, activityView.KeyTotal);
        return Mathf.Max(0, need - activityView.KeyFound);
    }

    /// <summary>Answers stay locked until enough key clues are on the evidence board (or the player skips).</summary>
    void UpdateGate(ScamMessage msg)
    {
        if (msg == null || shownChoices.Length == 0 || feedbackGroup.activeSelf) return;
        int need = gateLocked ? CluesStillNeeded(msg) : 0;
        gateLocked = need > 0;
        for (int i = 0; i < shownChoices.Length; i++) UIKit.SetInteractable(choiceButtons[i], !gateLocked);
        skipGateButton.gameObject.SetActive(gateLocked);
        if (!msg.HasActivity) return;
        hintText.text = gateLocked
            ? $"<color={UIKit.HexWarning}><b>ANSWERS LOCKED</b></color>  {TouchMode.Pick("Click", "Tap")} the underlined details: find {need} more key clue{(need == 1 ? "" : "s")}."
            : activityView.KeyFound >= activityView.KeyTotal && activityView.KeyTotal > 0
                ? $"<color={UIKit.HexSafe}><b>ALL CLUES FOUND</b></color>  Now choose your answer."
                : $"<color={UIKit.HexSafe}><b>ANSWERS UNLOCKED</b></color>  Choose an answer, or keep looking for clues.";
    }

    /// <summary>The sheet's height changed: lay the row out now, so nothing is placed off screen for a frame.</summary>
    void RelayoutQuestion()
    {
        FitDecisionCard();
        FitQuestionWindow();
        if (questionWindow == null || !questionWindow.gameObject.activeInHierarchy) return;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(questionWindow);
        LayoutRebuilder.ForceRebuildLayoutImmediate(decisionCard);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    static readonly float[] ExplanationSizes = { 25f, 23f, 21f, 19f }, AnswerSizes = { 26f, 24f, 22f, 20f }, ChoiceSizes = { 22f, 21f, 20f, 18f };

    /// <summary>
    /// Keeps the decision card on screen: long answer choices, explanations and outcomes step the text size down
    /// (never below 18-19 pt) until the card fits the screen height.
    /// </summary>
    void FitDecisionCard()
    {
        if (decisionCard == null || !decisionCard.gameObject.activeInHierarchy) return;
        float max = content != null && content.rect.height > 100f ? content.rect.height : 1000f;
        if (TouchMode.On && usingPocket) max -= 72f;   // leaves the MENU button above it free
        for (int i = 0; i < ExplanationSizes.Length; i++)
        {
            explanationText.fontSize = ExplanationSizes[i];
            explanationText.lineSpacing = i == 0 ? 8f : 4f;
            answerLine.fontSize = AnswerSizes[i];
            outcomeText.fontSize = AnswerSizes[i] - 2f;   // 24 down to 18
            SizeChoiceButtons(ChoiceSizes[i]);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(decisionCard);
            if (LayoutUtility.GetPreferredHeight(decisionCard) <= max) return;
        }
    }

    void SizeChoiceButtons(float size)
    {
        for (int pos = 0; pos < shownChoices.Length && pos < MaxChoices; pos++)
        {
            var label = choiceLabels[pos];
            label.fontSize = size;
            float h = label.GetPreferredValues(label.text, ChoiceLabelWidth, 0f).y + 26f;
            UIKit.Size(choiceButtons[pos], -1, Mathf.Max(size >= 22f ? 64f : 56f, h));
        }
    }

    void SkipGate()
    {
        gateLocked = false;
        UpdateGate(activityView != null ? activityView.Message : null);
        RelayoutQuestion();
    }

    public event Action<int> ChoiceChosen;
    private HintControl hintCtl;

    // ---------- Tutorial targets (Level 1 guide) ----------

    public bool TryGetTutorialRect(TutorialFocus focus, out Rect rect)
    {
        rect = default;
        if (!IsOpen) return false;
        switch (focus)
        {
            case TutorialFocus.Message:
                var left = phone != null && phone.gameObject.activeInHierarchy ? phone
                         : questionWindow != null && questionWindow.gameObject.activeInHierarchy ? questionWindow
                         : emailWindow != null && emailWindow.gameObject.activeInHierarchy ? emailWindow : null;
                return left != null && MessageInvestigation.ScreenRect(left, out rect);
            case TutorialFocus.Hint:
                return hintCtl != null && hintCtl.Button.gameObject.activeInHierarchy &&
                       MessageInvestigation.ScreenRect((RectTransform)hintCtl.Button.transform, out rect);
            case TutorialFocus.Answers:
                bool any = false;
                foreach (var b in shownChoices.Length > 0 ? choiceButtons : new[] { scamButton, legitButton })
                {
                    if (b == null || !b.gameObject.activeInHierarchy || !MessageInvestigation.ScreenRect((RectTransform)b.transform, out var r)) continue;
                    rect = any ? Rect.MinMaxRect(Mathf.Min(rect.xMin, r.xMin), Mathf.Min(rect.yMin, r.yMin), Mathf.Max(rect.xMax, r.xMax), Mathf.Max(rect.yMax, r.yMax)) : r;
                    any = true;
                }
                return any;
            case TutorialFocus.Feedback:
                return feedbackGroup != null && feedbackGroup.activeInHierarchy && MessageInvestigation.ScreenRect(decisionCard, out rect);
        }
        return false;
    }

    // Choice questions
    private RectTransform questionWindow;
    private QuestionSceneView sceneView;
    private CaseReviewAnimator review;
    private TMP_Text questionKicker, questionBody, questionPrompt;
    private const int MaxChoices = 4;
    private readonly Button[] choiceButtons = new Button[MaxChoices];
    private readonly TMP_Text[] choiceLabels = new TMP_Text[MaxChoices];
    private int[] shownChoices = new int[0];   // original choice index at each button position
    private const float CardWidth = 580f, ChoiceCardWidth = 720f;
    private const float ChoiceLabelWidth = ChoiceCardWidth - 44f - 36f - 48f - 24f;   // card padding + label margins

    [SerializeField] private int sortingOrder = 20;
    [Tooltip("Text messages are read on a first-person phone pulled out of the pocket (PocketPhone). " +
             "Off = the original full-screen phone view.")]
    [SerializeField] private bool textsOnHandheldPhone = true;

    public event Action<MessageVerdict> AnswerChosen;
    public event Action ContinueClicked;

    public bool IsOpen => root != null && root.gameObject.activeSelf;

    /// <summary>Investigation UI goes in the gap between the phone (or mail window) and the decision card.</summary>
    public bool TryGetDockArea(out Rect area)
    {
        area = default;
        if (!IsOpen || decisionCard == null || !decisionCard.gameObject.activeInHierarchy) return false;
        var left = phone != null && phone.gameObject.activeInHierarchy ? phone : emailWindow != null && emailWindow.gameObject.activeInHierarchy ? emailWindow
                 : questionWindow != null && questionWindow.gameObject.activeInHierarchy ? questionWindow : null;
        if (left == null || !MessageInvestigation.ScreenRect(left, out var l) || !MessageInvestigation.ScreenRect(decisionCard, out var d)) return false;
        // Case questions: the gap beside the card is narrow, so the finding card goes under the question sheet.
        if (left == questionWindow) area = Rect.MinMaxRect(l.xMin, 16f, l.xMax, l.yMin - 16f);
        // Beside the wide answer card, the finding card's close button (on its corner) needs room too.
        else area = Rect.MinMaxRect(l.xMax + 20f, d.yMin, d.xMin - (shownChoices.Length > 0 ? 56f : 20f) * root.localScale.x, d.yMax);
        return area.width > 0f && area.height > 0f;
    }

    public bool TryGetHintArea(out Rect area) { area = default; return false; }

    private RectTransform root, content;
    private CanvasGroup group;

    // SMS view
    private RectTransform phone;
    private PhoneQuestionView phoneQuestion;
    private TMP_Text smsSender, smsDetail, smsBody, smsLink, smsAvatar;

    // Email view
    private RectTransform emailWindow;
    private TMP_Text emailSubject, emailFrom, emailBody, emailLink;

    // Decision card
    private GameObject decisionGroup, feedbackGroup;
    private TMP_Text channelHeader, timerLabel, timerText, worthText;
    private Button scamButton, legitButton, detailsButton;
    private TMP_Text hintText, detailsText, detailsMoreHint;
    private RectTransform detailsBox;
    private LayoutElement detailsLayout;
    private ScrollRect detailsScroll;
    private bool detailsOverflow;
    private const float DetailsMaxHeight = 260f, DetailsPadding = 16f, DetailsTextWidth = 468f;
    private bool detailsOpen;
    private QuizManager quiz;

    // Feedback
    private TMP_Text verdictTitle, pointsLine, answerLine, explanationText, scoreLine, whyHeader;
    private EvidenceCiteRow citeRow;
    private Button continueButton;
    private PopupIcon verdictIcon;
    private Image answerCallout, outcomeCallout;
    private RectTransform outcomeBox;
    private TMP_Text outcomeText;
    private PopupAnimator feedbackAnimator;

    // Handheld phone mode (text messages)
    private RectTransform decisionCard;
    private Image dimmer;
    private HorizontalLayoutGroup row;
    private PocketPhone pocket;
    private LevelHUD hud;
    private bool usingPocket, phoneReady, hudHiddenByPhone;

    /// <summary>The response timer waits until the phone is up, or the case review has opened, and everything is readable.</summary>
    public bool TimerRunning => (!usingPocket || phoneReady) && (review == null || !review.Playing);

    void Awake()
    {
        Build();
        root.gameObject.SetActive(false);
    }

    // ---------- IMessagePresenter ----------

    public void ShowMessage(ScamMessage msg)
    {
        if (quiz == null) quiz = FindFirstObjectByType<QuizManager>();
        if (msg.HasChoices)
        {
            ShowQuestion(msg);
            return;
        }
        SetChoiceMode(false);
        if (citeRow != null) citeRow.Show(msg);

        phoneQuestion.Hide();
        bool sms = MessageChannels.OnPhone(msg.channel);   // text messages and chats use the phone layout
        phone.gameObject.SetActive(sms);
        emailWindow.gameObject.SetActive(!sms);

        bool hasLink = !string.IsNullOrEmpty(msg.link);
        if (sms)
        {
            // Bind/Mark: inspectable details become clickable while the message is investigated (plain text otherwise).
            MessageInvestigation.Bind(smsSender, () => MessageInvestigation.Mark(msg, InspectField.Sender, msg.sender));
            MessageInvestigation.Bind(smsDetail, () => MessageInvestigation.Mark(msg, InspectField.SenderDetail, msg.senderDetail));
            smsDetail.gameObject.SetActive(!string.IsNullOrEmpty(msg.senderDetail));
            smsAvatar.text = string.IsNullOrEmpty(msg.sender) ? "?" : msg.sender.Substring(0, 1).ToUpperInvariant();
            MessageInvestigation.Bind(smsBody, () => MessageInvestigation.Mark(msg, InspectField.Body, msg.body));
            MessageInvestigation.Bind(smsLink, () => hasLink ? $"<u>{MessageInvestigation.Mark(msg, InspectField.Link, msg.link)}</u>" : "");
            smsLink.gameObject.SetActive(hasLink);
        }
        else
        {
            MessageInvestigation.Bind(emailSubject, () => MessageInvestigation.Mark(msg, InspectField.Subject, msg.subject));
            MessageInvestigation.Bind(emailFrom, () => $"From: <b>{MessageInvestigation.Mark(msg, InspectField.Sender, msg.sender)}</b>" +
                (string.IsNullOrEmpty(msg.senderDetail) ? "" : $"  <color=#64748B><noparse><</noparse>{MessageInvestigation.Mark(msg, InspectField.SenderDetail, msg.senderDetail)}<noparse>></noparse></color>"));
            MessageInvestigation.Bind(emailBody, () => MessageInvestigation.Mark(msg, InspectField.Body, msg.body));
            MessageInvestigation.Bind(emailLink, () => hasLink ? $"Link in email: <u>{MessageInvestigation.Mark(msg, InspectField.Link, msg.link)}</u>" : "");
            emailLink.gameObject.SetActive(hasLink);
        }

        channelHeader.text = msg.channel == MessageChannel.Chat ? "Incoming chat message" : sms ? "Incoming text message" : "Incoming email";
        decisionGroup.SetActive(true);

        // Details start collapsed for every new message.
        string details = UIKit.MessageDetailsText(msg, quiz != null && quiz.Level != null ? quiz.Level.caseNotes : null);
        detailsText.text = details;
        // Fit the box to short details; cap it (and scroll) for long ones.
        float needed = string.IsNullOrEmpty(details) ? 0f
            : detailsText.GetPreferredValues(details, DetailsTextWidth, 0f).y + DetailsPadding * 2f;
        detailsOverflow = needed > DetailsMaxHeight;
        detailsLayout.preferredHeight = Mathf.Min(needed, DetailsMaxHeight);
        detailsOpen = false;
        detailsBox.gameObject.SetActive(false);
        detailsMoreHint.gameObject.SetActive(false);
        hintText.gameObject.SetActive(true);
        detailsButton.gameObject.SetActive(!string.IsNullOrEmpty(details));
        UIKit.SetLabel(detailsButton, "SHOW DETAILS");
        hintCtl.Show(msg);   // HINT only for messages that carry one (Level 1 tutorial)
        feedbackGroup.SetActive(false);
        UIKit.SetInteractable(scamButton, true);
        UIKit.SetInteractable(legitButton, true);
        var sc = quiz != null ? quiz.Scoring : null;
        SetTimer(0f, sc != null && sc.HasTimePressure ? sc.ReadingAllowance(msg) : 0f, sc != null ? sc.PointsFor(msg, true, 0f) : 0);

        if (sms && textsOnHandheldPhone && EnsurePocket())
        {
            ShowOnHandheld();
            return;
        }
        RestoreDesktopLayout();
        root.gameObject.SetActive(true);
        StartCoroutine(PopIn());
    }

    // ---------- Choice questions ----------

    /// <summary>A case question: the scenario on the left, its choices (in this attempt's order) on the card.</summary>
    void ShowQuestion(ScamMessage msg)
    {
        bool onPhone = quiz != null ? quiz.OpensOnPhone(msg) : QuestionScenes.OnPhone(msg);
        phone.gameObject.SetActive(onPhone);
        emailWindow.gameObject.SetActive(false);
        StyleCaseReview(msg);   // Level 1: report style; other rooms: unchanged light sheet
        questionKicker.text = caseTitle = string.IsNullOrEmpty(msg.subject) ? "CASE QUESTION" : msg.subject.ToUpperInvariant();
        // Underlined clues when the question is investigated (Level 1 tutorial); plain rich text otherwise.
        // Rooms 2-5: the scenario is framed as a call, chat, web page... and the sheet keeps the question itself.
        string sheetText = msg.body;
        var scene = QuestionScenes.For(msg);
        if (!ReportStyle && !msg.HasActivity && QuestionScenes.TrySplit(msg.body, scene.quote, out var parts))
        {
            sceneView.Show(msg, scene.Kind, parts);
            sheetText = parts.question;
        }
        else sceneView.Hide();
        MessageInvestigation.Bind(questionBody, () => MessageInvestigation.MarkRich(msg, InspectField.Body, sheetText));

        // Interactive activity: the simulated app and evidence board sit under the case text.
        bool activity = msg.HasActivity;
        questionWindow.sizeDelta = new Vector2(activity ? ActivityWindowWidth : SheetWidth, questionWindow.sizeDelta.y);
        if (activity)
        {
            activityView.Show(msg);
            SetSheetSpacing(true);
            questionBody.fontSize = ActivityCaseTextSize;
            questionBody.lineSpacing = 6f;
        }
        else
        {
            activityView.Hide();
            SetSheetSpacing(false);
            questionBody.lineSpacing = 10f;
        }

        channelHeader.text = onPhone ? "On your phone" : activity ? $"{ActivityView.KindLabel(msg.activity.kind)} investigation" : "Case question";
        questionPrompt.text = "Choose the best answer.";
        hintText.text = "";
        hintText.gameObject.SetActive(activity);   // activities show the clue-gate status here; plain questions need no extra line
        detailsOpen = false;
        detailsBox.gameObject.SetActive(false);
        detailsMoreHint.gameObject.SetActive(false);
        detailsButton.gameObject.SetActive(false);
        feedbackGroup.SetActive(false);
        decisionGroup.SetActive(true);
        SetChoiceMode(true);
        if (onPhone)
        {
            // The phone shows what happened; the card asks the question.
            questionWindow.gameObject.SetActive(false);
            QuestionScenes.TrySplit(msg.body, false, out var asked);
            string ask = asked.question.Replace("<b>", "").Replace("</b>", "");   // the card's heading is already bold
            MessageInvestigation.Bind(questionPrompt, () => MessageInvestigation.MarkRich(msg, InspectField.Body, ask));
            questionPrompt.fontSize = 29;
            phoneQuestion.Show(msg, scene, asked.before);
        }
        if (citeRow != null) citeRow.Show(msg);

        // Buttons follow this attempt's shuffled order; letters A-D are by position on screen.
        var order = quiz != null ? quiz.ChoiceOrder(msg) : QuestionShuffle.Permutation(msg.choices.Length, null);
        int count = Mathf.Min(MaxChoices, order.Count);
        shownChoices = new int[count];
        for (int pos = 0; pos < MaxChoices; pos++)
        {
            bool used = pos < count;
            choiceButtons[pos].gameObject.SetActive(used);
            if (!used) continue;
            shownChoices[pos] = order[pos];
            string label = $"<b>{ChoiceLetter(pos)}.</b>  {msg.ChoiceText(order[pos])}";
            choiceLabels[pos].text = label;
            float h = choiceLabels[pos].GetPreferredValues(label, ChoiceLabelWidth, 0f).y + 26f;
            UIKit.Size(choiceButtons[pos], -1, Mathf.Max(64f, h));
            UIKit.SetInteractable(choiceButtons[pos], true);
        }

        hintCtl.Show(msg);

        // Clue gate: answers unlock once the activity's minimum key clues are on the evidence board.
        gateLocked = activity && CluesStillNeeded(msg) > 0;
        UpdateGate(msg);

        var sc = quiz != null ? quiz.Scoring : null;
        SetTimer(0f, sc != null && sc.HasTimePressure ? sc.ReadingAllowance(msg) : 0f, sc != null ? sc.PointsFor(msg, true, 0f) : 0);
        if (onPhone && EnsurePocket())
        {
            ShowOnHandheld();
            return;
        }
        RestoreDesktopLayout();
        // Investigated questions sit at the top so the finding card has room under the question sheet.
        if (MessageInvestigation.Investigates(msg)) row.childAlignment = TextAnchor.UpperCenter;
        root.gameObject.SetActive(true);
        RelayoutQuestion();   // after activating: layout is skipped on hidden objects, which left the card off screen on first open
        content.localScale = Vector3.one;
        var answers = new RectTransform[count];
        for (int i = 0; i < count; i++) answers[i] = (RectTransform)choiceButtons[i].transform;
        if (!onPhone) review.Play(answers);
    }

    /// <summary>Switches the decision card between SCAM / LEGITIMATE and the choice buttons.</summary>
    void SetChoiceMode(bool on)
    {
        questionWindow.gameObject.SetActive(on);
        scamButton.gameObject.SetActive(!on);
        legitButton.gameObject.SetActive(!on);
        for (int i = 0; i < MaxChoices; i++) choiceButtons[i].gameObject.SetActive(false);
        decisionCard.sizeDelta = new Vector2(on ? ChoiceCardWidth : CardWidth, decisionCard.sizeDelta.y);
        questionPrompt.fontSize = 34;
        UIKit.TintPanel(decisionCard, UIKit.PopupTone.Info);   // back to the neutral look after a result
        if (skipGateButton != null) skipGateButton.gameObject.SetActive(false);
        gateLocked = false;
        if (!on)
        {
            if (activityView != null) activityView.Hide();
            questionPrompt.text = "Is this message a scam or legitimate?";
            hintText.text = DefaultHint;
            shownChoices = new int[0];
        }
    }

    const string DefaultHint = "Check: <b>sender</b> · <b>links</b> · <b>expected</b>? · <b>rushed</b>?";   // one line on the answer card

    public static char ChoiceLetter(int position) => (char)('A' + position);

    /// <summary>Screen position (0 = A) of an original choice index this attempt, or -1.</summary>
    int PositionOf(int originalIndex) => Array.IndexOf(shownChoices, originalIndex);

    void ChooseChoice(int position)
    {
        if (position < 0 || position >= shownChoices.Length || !choiceButtons[position].interactable) return;
        // Disable all at once so a double click can never submit twice.
        for (int i = 0; i < MaxChoices; i++) UIKit.SetInteractable(choiceButtons[i], false);
        ChoiceChosen?.Invoke(shownChoices[position]);
    }

    // ---------- Handheld phone ----------

    bool EnsurePocket()
    {
        if (pocket == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return false;
            pocket = PocketPhone.For(cam);
        }
        return pocket != null && pocket.ScreenRoot != null;
    }

    /// <summary>
    /// Moves the phone screen onto the 3D phone, pulls it out of the pocket, and shows the decision
    /// card on the right once it is held up. No dimmer: the phone is part of the 3D view.
    /// </summary>
    void ShowOnHandheld()
    {
        usingPocket = true;
        phoneReady = false;

        phone.SetParent(pocket.ScreenRoot, false);
        phone.anchorMin = phone.anchorMax = phone.pivot = new Vector2(0.5f, 0.5f);
        phone.anchoredPosition3D = Vector3.zero;
        phone.localRotation = Quaternion.identity;
        phone.localScale = Vector3.one;
        phone.sizeDelta = new Vector2(PocketPhone.ScreenUnitsW, PocketPhone.ScreenUnitsH);

        pocket.ExtraRightUnits = decisionCard.sizeDelta.x > CardWidth ? decisionCard.sizeDelta.x - CardWidth + 100f : 0f;   // case questions have a wider card

        dimmer.enabled = false;
        row.childAlignment = TouchMode.On ? TextAnchor.LowerRight : TextAnchor.MiddleRight;
        decisionCard.gameObject.SetActive(false);
        root.gameObject.SetActive(true);

        // The objectives card would sit on top of the phone; it comes back when the phone is put away.
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null && !hudHiddenByPhone) { hud.SetVisible(false); hudHiddenByPhone = true; }

        pocket.PullOut(() =>
        {
            phoneReady = true;   // QuizManager starts counting response time from here
            decisionCard.gameObject.SetActive(true);
            if (shownChoices.Length > 0) RelayoutQuestion();   // hidden until now, so its long answers were never fitted
            StartCoroutine(PopIn());
        });
    }

    /// <summary>Back to the original full-screen layout (phone view in the row, dimmer on).</summary>
    void RestoreDesktopLayout()
    {
        if (phone.parent != content)
        {
            phone.SetParent(content, false);
            phone.SetSiblingIndex(0);
            phone.localScale = Vector3.one;
            phone.sizeDelta = new Vector2(PocketPhone.ScreenUnitsW, PocketPhone.ScreenUnitsH);
        }
        dimmer.enabled = true;
        row.childAlignment = TextAnchor.MiddleCenter;
        decisionCard.gameObject.SetActive(true);
        usingPocket = false;
        phoneReady = false;
        if (hudHiddenByPhone && hud != null) hud.SetVisible(true);
        hudHiddenByPhone = false;
    }

    public void SetTimer(float seconds, float allowance, int pointsIfCorrect)
    {
        bool over = allowance > 0f && seconds > allowance;
        timerLabel.text = allowance <= 0f ? "TIME SPENT  ·  NO RUSH" : over ? "OVERTIME" : "READING TIME LEFT";
        timerText.text = allowance <= 0f ? ScoringSystem.Clock(seconds)
                       : over ? $"<color={UIKit.HexWarning}>+{ScoringSystem.Clock(seconds - allowance)}</color>"
                       : ScoringSystem.Clock(allowance - seconds);
        worthText.text = $"A correct answer now earns <color={UIKit.HexAccent}><b>{pointsIfCorrect} pts</b></color>";
    }

    public void ShowFeedback(ScoringSystem.AnswerResult r, int score, int maxScore, int reviewed, int total)
    {
        review.Finish();
        decisionGroup.SetActive(false);
        feedbackGroup.SetActive(true);

        // Success / incorrect styling: icon, card border and strip, and the answer box all take the result's tone.
        var tone = r.isCorrect ? UIKit.PopupTone.Success : UIKit.PopupTone.Error;
        verdictTitle.text = r.isCorrect ? $"<color={UIKit.HexSafe}>✓  CORRECT</color>" : $"<color={UIKit.HexDanger}>×  INCORRECT</color>";
        verdictIcon.SetTone(tone);
        UIKit.TintPanel(decisionCard, tone);
        UIKit.TintCallout(answerCallout, tone);
        whyHeader.text = r.isCorrect ? "WHY IT'S RIGHT" : "WHAT TO LOOK FOR";
        feedbackAnimator.Open();
        verdictIcon.Play();
        ShowCaseReport(r);   // Level 1 only: the Case Review turns into a short case report
        if (r.IsChoice)
        {
            // Letters are the ones the player saw this attempt (choices are shuffled per attempt).
            var m = r.message;
            string Shown(int original) => $"{ChoiceLetter(PositionOf(original))}. {m.ChoiceText(original)}";
            answerLine.text = r.isCorrect
                ? $"Your answer: <color={UIKit.HexSafe}><b>{Shown(m.correctChoice)}</b></color>"
                : $"You chose <b>{Shown(r.chosenChoice)}</b>.\nThe best answer is <color={UIKit.HexSafe}><b>{Shown(m.correctChoice)}</b></color>";
        }
        else
        {
            string word = UIKit.VerdictWord(r.message.correctVerdict);
            string hex = r.message.correctVerdict == MessageVerdict.Scam ? UIKit.HexDanger : UIKit.HexSafe;
            answerLine.text = r.isCorrect
                ? $"This message is <color={hex}><b>{word}</b></color>."
                : $"You chose {UIKit.VerdictWord(r.chosen)}, but this message is <color={hex}><b>{word}</b></color>.";
        }

        pointsLine.text = $"{ScoringSystem.PointsSummary(r)}   ·   answered in {ScoringSystem.Clock(r.seconds)}";
        // Activities show found / missed clues on their evidence board; other investigated messages list them here.
        bool onBoard = r.message.HasActivity && activityView != null && activityView.IsShowing && activityView.RevealMissed();
        // Right: one short takeaway (players skim). Wrong: the explanation, because the takeaway praises the right answer.
        string why = r.message.HasChoices ? ShownLetters(r.Takeaway, i => ChoiceLetter(PositionOf(i))) : r.Takeaway;
        explanationText.text = why + (onBoard ? EvidenceLine() : MessageInvestigation.FeedbackFor(r.message)) + EvidenceCitations.Resolve(r.message);
        if (citeRow != null) citeRow.Hide();
        string outcome = OutcomeLine(r);
        outcomeBox.gameObject.SetActive(outcome.Length > 0);
        outcomeText.text = outcome.TrimEnd();
        UIKit.TintCallout(outcomeCallout, r.isCorrect ? UIKit.PopupTone.Success : UIKit.PopupTone.Error);
        if (skipGateButton != null) skipGateButton.gameObject.SetActive(false);
        scoreLine.text = $"Score <b>{score}</b> / {maxScore}   ·   Answered <b>{reviewed}/{total}</b>";
        UIKit.SetLabel(continueButton, reviewed >= total ? "SEE RESULTS" : "CONTINUE");
        UIKit.SetInteractable(continueButton, true);
        RelayoutQuestion();   // fits the card on screen (long answers / explanations)
        if (r.IsChoice && questionWindow.gameObject.activeInHierarchy) review.Stamp(r.isCorrect);
    }

    /// <summary>
    /// Explanations may name a choice by its original letter ("only option C..."). Choices are shuffled, so the
    /// letters are replaced with the ones on screen. <paramref name="letterOf"/> takes the original index.
    /// </summary>
    public static string ShownLetters(string text, System.Func<int, char> letterOf) =>
        string.IsNullOrEmpty(text) ? "" : System.Text.RegularExpressions.Regex.Replace(text,
            @"\b[Oo]ptions? [A-D]\b((, and |, | and | or )[A-D]\b)*",
            m => System.Text.RegularExpressions.Regex.Replace(m.Value, @"\b[A-D]\b", l => letterOf(l.Value[0] - 'A').ToString()));

    /// <summary>Decision challenges: what happens next after the chosen action ("" for other questions).</summary>
    public static string OutcomeLine(ScoringSystem.AnswerResult r)
    {
        if (!r.IsChoice || r.message == null || !r.message.HasActivity) return "";
        string outcome = r.message.activity.Outcome(r.chosenChoice);
        if (string.IsNullOrEmpty(outcome)) return "";
        string hex = r.isCorrect ? UIKit.HexSafe : UIKit.HexDanger;
        return $"<color={hex}><b>WHAT HAPPENS NEXT</b></color>\n{outcome}\n\n";
    }

    /// <summary>One short line under the explanation pointing to the evidence board (activities only).</summary>
    string EvidenceLine()
    {
        int found = activityView.KeyFound, total = activityView.KeyTotal;
        if (total == 0) return "";
        string hex = found >= total ? UIKit.HexSafe : UIKit.HexWarning;
        return $"\n\n<color={UIKit.HexAccent}><b>EVIDENCE</b></color>  <color={hex}><b>{found} of {total}</b></color> key clues found" +
               (found >= total ? ". Great detective work!" : ". The evidence board shows the ones you missed.");
    }

    // ---------- Wrong-answer event ----------

    public MistakeKind Kind => Visible(phone) ? MistakeKind.Phone : MistakeKind.CaseSheet;

    /// <summary>What the player judged: the phone, the case sheet or the email. It takes part in the event; the decision card is hidden by then.</summary>
    public RectTransform Evidence =>
        !IsOpen ? null : Visible(phone) ? phone : Visible(questionWindow) ? questionWindow : Visible(emailWindow) ? emailWindow : null;

    /// <summary>Level 1: the sheet stays the question instead of the case report. The event itself explains the answer, on the sheet's own words.</summary>
    public void ShowEvidence()
    {
        if (!qwReport.gameObject.activeSelf) return;
        qwReport.gameObject.SetActive(false);
        questionKicker.text = caseTitle;
        questionBody.fontSize = 28;
        qwOutline.effectColor = UIKit.Border;
        if (activityView != null) activityView.Reopen();
        RelayoutQuestion();
    }

    static bool Visible(RectTransform r) => r != null && r.gameObject.activeInHierarchy;

    public RectTransform FeedbackCard => decisionCard;

    /// <summary>Follow-up re-check: the verdict buttons wait for the checklist; the status replaces the timer.</summary>
    public void SetRecheck(bool answersEnabled, string status)
    {
        UIKit.SetInteractable(scamButton, answersEnabled);
        UIKit.SetInteractable(legitButton, answersEnabled);
        timerLabel.text = "FOLLOW-UP  ·  NOT TIMED";
        timerText.text = answersEnabled ? "READY" : "RE-CHECK";
        worthText.text = status;
    }

    public void Hide()
    {
        if (root == null) return;
        review.Finish();
        review.HideStamp();
        root.gameObject.SetActive(false);

        // Handheld: the card goes now; the phone (still showing the message) lowers back into the
        // pocket, and only then does the player get movement and mouse-look back.
        if (usingPocket && pocket != null && pocket.IsOut)
        {
            pocket.PutAway(RestoreDesktopLayout);
            return;
        }
        RestoreDesktopLayout();
    }

    // ---------- Button handlers ----------

    void ToggleDetails()
    {
        detailsOpen = !detailsOpen;
        detailsBox.gameObject.SetActive(detailsOpen);
        detailsMoreHint.gameObject.SetActive(detailsOpen && detailsOverflow);
        hintText.gameObject.SetActive(!detailsOpen);   // keeps the card height in check
        if (detailsOpen) detailsScroll.verticalNormalizedPosition = 1f;   // start at the top
        UIKit.SetLabel(detailsButton, detailsOpen ? "HIDE DETAILS" : "SHOW DETAILS");
    }

    void Choose(MessageVerdict v)
    {
        // Disable both at once so a double click can never submit twice.
        if (!scamButton.interactable) return;
        UIKit.SetInteractable(scamButton, false);
        UIKit.SetInteractable(legitButton, false);
        AnswerChosen?.Invoke(v);
    }

    void Continue()
    {
        if (!continueButton.interactable) return;
        UIKit.SetInteractable(continueButton, false);
        ContinueClicked?.Invoke();
    }

    IEnumerator PopIn()
    {
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime)
        {
            float k = t / 0.18f;
            group.alpha = k;
            content.localScale = Vector3.one * Mathf.Lerp(0.97f, 1f, k);
            yield return null;
        }
        group.alpha = 1f;
        content.localScale = Vector3.one;
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "MessagePopup Canvas", sortingOrder);
        // Expand: the 1920 x 1080 layout always fits whole. With "match height", windows narrower than 16:9
        // pushed the answer card off the right edge.
        root.GetComponent<CanvasScaler>().screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        group = root.gameObject.AddComponent<CanvasGroup>();
        dimmer = UIKit.Dimmer(root, 0.8f).GetComponent<Image>();

        content = UIKit.Rect("Content", root);
        UIKit.Stretch(content, 40);
        row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.spacing = 48;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = false;
        row.childForceExpandWidth = row.childForceExpandHeight = false;

        BuildPhone(content);
        BuildEmail(content);
        BuildQuestion(content);
        BuildDecisionCard(content);
        review = gameObject.AddComponent<CaseReviewAnimator>();
        review.Init(group, questionWindow, questionBody.rectTransform, sceneView, decisionCard);
        questionWindow.gameObject.SetActive(false);
    }

    /// <summary>Case-question sheet: question type, the scenario text and a note that everything is fictional.</summary>
    void BuildQuestion(RectTransform parent)
    {
        Color ink = new Color32(0x0F, 0x17, 0x2A, 255);

        questionWindow = UIKit.Rect("QuestionWindow", parent);
        questionWindow.sizeDelta = new Vector2(900, 0);
        questionWindow.pivot = new Vector2(0.5f, 1f);   // grows downward (an activity's evidence board can grow while open)
        qwImage = UIKit.AddImage(questionWindow, new Color32(0xF8, 0xFA, 0xFC, 255), rounded: true);
        qwOutline = questionWindow.gameObject.AddComponent<Outline>();
        qwOutline.effectDistance = new Vector2(2f, -2f);
        qwOutline.enabled = false;   // Level 1 report style only
        UIKit.Vertical(questionWindow, 0, 0);
        UIKit.FitHeight(questionWindow);

        var bar = UIKit.Rect("TitleBar", questionWindow);
        qwBar = UIKit.AddImage(bar, UIKit.PanelRaised, rounded: true);
        UIKit.Size(bar, -1, 62);
        qwBarText = UIKit.Text(bar, "Title", "Case Review  ·  Question", 24, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        UIKit.Stretch(qwBarText.rectTransform);

        var body = UIKit.Rect("Body", questionWindow);
        UIKit.Vertical(body, 38, 16);
        questionKicker = UIKit.Text(body, "Kicker", "", 22, new Color32(0x0E, 0x74, 0x90, 255), bold: true);
        questionKicker.characterSpacing = 3f;
        var div = UIKit.Rect("Divider", body);
        qwDivider = UIKit.AddImage(div, new Color32(0xCB, 0xD5, 0xE1, 255));
        UIKit.Size(div, -1, 2);
        qwCaseHeader = UIKit.Header(body, "The case");
        qwCaseHeader.gameObject.SetActive(false);
        sceneView = QuestionSceneView.Build(body);
        questionBody = UIKit.Text(body, "Scenario", "", 27, ink);
        questionBody.lineSpacing = 10f;
        activityView = ActivityView.Build(body, -1f);

        // Case report (Level 1): shown after answering - verdict, clues to notice, what you learned.
        qwReport = UIKit.Rect("Report", body);
        UIKit.Vertical(qwReport, 0, 12).childForceExpandHeight = false;
        var vb = UIKit.Rect("Verdict", qwReport);
        qwVerdictBox = UIKit.Callout(vb, UIKit.PopupTone.Success);
        var vv = UIKit.Vertical(vb, 16, 4);
        vv.padding.left = vv.padding.right = 20;
        qwVerdict = UIKit.Text(vb, "VerdictText", "", 24, UIKit.TextPrimary);
        qwVerdict.lineSpacing = 4f;
        UIKit.Header(qwReport, "What to look for");
        qwClues = UIKit.Text(qwReport, "Clues", "", 22, UIKit.TextPrimary);
        qwClues.lineSpacing = 6f;
        UIKit.Header(qwReport, "What you learned");
        qwLesson = UIKit.Text(qwReport, "Lesson", "", 22, UIKit.TextPrimary);
        qwReport.gameObject.SetActive(false);

        qwFooter = UIKit.Text(body, "Footer", "Training scenario · all names, numbers and links are fictional.", 19, new Color32(0x64, 0x74, 0x8B, 255));
        qwFooter.fontStyle = FontStyles.Italic;
    }

    // ---------- Case Review style (Level 1 tutorial only) ----------

    private Image qwImage, qwBar, qwDivider, qwVerdictBox;
    private Outline qwOutline;
    private TMP_Text qwBarText, qwCaseHeader, qwVerdict, qwClues, qwLesson, qwFooter;
    private RectTransform qwReport;
    private string caseTitle = "";

    /// <summary>True while the tutorial room (Level 1) is played - the only room with the Case Review report style.</summary>
    bool ReportStyle => quiz != null && quiz.Level != null && quiz.Level.tutorial;

    /// <summary>
    /// Level 1: a dark, high-contrast investigation-report look for the case-question sheet. Other rooms keep the
    /// original light sheet exactly as before.
    /// </summary>
    void StyleCaseReview(ScamMessage msg)
    {
        bool report = ReportStyle;
        qwReport.gameObject.SetActive(false);
        qwCaseHeader.gameObject.SetActive(report);
        qwOutline.enabled = report;
        if (report)
        {
            int n = quiz.Scoring != null ? quiz.Scoring.Results.Count + 1 : 1, total = quiz.Level.MessageCount;
            qwImage.color = new Color32(0x0F, 0x1A, 0x2E, 255);
            qwOutline.effectColor = UIKit.Border;
            qwBar.color = new Color32(0x0B, 0x2A, 0x45, 255);
            qwBarText.text = $"<color={UIKit.HexAccent}>CASE REVIEW</color>   ·   QUESTION {Mathf.Min(n, total)} OF {total}";
            qwBarText.characterSpacing = 2f;
            questionKicker.color = UIKit.Accent;
            questionKicker.fontSize = 24;
            qwDivider.color = UIKit.Border;
            questionBody.color = UIKit.TextPrimary;
            questionBody.fontSize = 28;
            SetInkWeight(questionBody, 0f);
            qwFooter.color = UIKit.TextSecondary;
        }
        else
        {
            qwImage.color = new Color32(0xF8, 0xFA, 0xFC, 255);
            // Light case sheet (Rooms 2-5): dark navy title bar with the question number, like an investigation report.
            int n = quiz != null && quiz.Scoring != null ? quiz.Scoring.Results.Count + 1 : 1, total = quiz != null && quiz.Level != null ? quiz.Level.MessageCount : 6;
            qwBar.color = new Color32(0x0B, 0x2A, 0x45, 255);
            qwBarText.text = $"<color={UIKit.HexAccent}>CASE REVIEW</color>   ·   QUESTION {Mathf.Min(n, total)} OF {total}";
            qwBarText.characterSpacing = 2f;
            questionKicker.color = new Color32(0x0E, 0x74, 0x90, 255);
            questionKicker.fontSize = 25;
            qwDivider.color = new Color32(0xCB, 0xD5, 0xE1, 255);
            questionBody.color = new Color32(0x0F, 0x17, 0x2A, 255);
            questionBody.fontSize = 27;
            SetInkWeight(questionBody, 0.18f);   // dark text on the white sheet: slightly heavier strokes so it reads black, not grey
            qwFooter.color = new Color32(0x64, 0x74, 0x8B, 255);
        }
    }

    /// <summary>Level 1: after answering, the Case Review becomes a short case report next to the feedback.</summary>
    void ShowCaseReport(ScoringSystem.AnswerResult r)
    {
        if (!ReportStyle || !questionWindow.gameObject.activeInHierarchy || r.message == null) return;
        var m = r.message;
        var tone = r.isCorrect ? UIKit.PopupTone.Success : UIKit.PopupTone.Error;
        questionKicker.text = $"CASE REPORT   ·   {caseTitle}";
        questionBody.fontSize = 23;   // the case stays readable; the report below gets the room
        if (activityView != null) activityView.Collapse();   // the report lists the clues instead

        string correct = m.HasChoices ? m.ChoiceText(m.correctChoice) : UIKit.VerdictWord(m.correctVerdict);
        string yours = r.IsChoice ? m.ChoiceText(r.chosenChoice) : UIKit.VerdictWord(r.chosen);
        qwVerdict.text = $"<color={UIKit.ToneHex(tone)}><b>{(r.isCorrect ? "✓  CORRECT" : "×  INCORRECT")}</b></color>\n" +
                         $"Correct answer: <b>{correct}</b>" + (r.isCorrect ? "" : $"\n<color={UIKit.HexSecondary}>You answered: {yours}</color>");
        UIKit.TintCallout(qwVerdictBox, tone);

        // What to look for: the key clues, marked found / missed when the case was investigated.
        var sb = new System.Text.StringBuilder();
        var eval = MessageInvestigation.Active != null && MessageInvestigation.Active.Session != null && MessageInvestigation.Active.Session.Message == m
            ? MessageInvestigation.Active.Session.Evaluation : null;
        if (m.evidence != null)
            foreach (var c in m.evidence)
            {
                if (!c.supportsVerdict) continue;
                bool found = eval != null && eval.found.Contains(c);
                sb.Append(found ? $"<color={UIKit.HexSafe}>✓</color>  " : $"<color={UIKit.HexWarning}>•</color>  ")
                  .Append($"<b>{c.title}</b>  <color={UIKit.HexSecondary}>- {c.whyItMatters}</color>")
                  .Append(found ? "" : $"  <color={UIKit.HexWarning}><size=85%>(missed)</size></color>").Append('\n');
            }
        qwClues.text = sb.Length > 0 ? sb.ToString().TrimEnd() : m.explanation;

        int i = quiz.Level.messages.IndexOf(m);
        var lessons = quiz.Level.lessons;
        qwLesson.text = lessons != null && i >= 0 && i < lessons.Length ? lessons[i] : (string.IsNullOrEmpty(m.feedback) ? "" : m.feedback);
        qwReport.gameObject.SetActive(true);
        qwOutline.effectColor = new Color(UIKit.ToneColor(tone).r, UIKit.ToneColor(tone).g, UIKit.ToneColor(tone).b, 0.8f);
        // The sheet just grew: re-run the row layout now so it grows downward from the top, never off screen.
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(questionWindow);
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    void BuildPhone(RectTransform parent)
    {
        Color ink = new Color32(0x0F, 0x17, 0x2A, 255);
        Color grey = new Color32(0x33, 0x41, 0x55, 255);

        phone = UIKit.Rect("Phone", parent);
        phone.sizeDelta = new Vector2(500, 920);
        UIKit.AddImage(phone, new Color32(0x05, 0x08, 0x10, 255), rounded: true);
        var bezel = phone.gameObject.AddComponent<Outline>();
        bezel.effectColor = UIKit.Border;
        bezel.effectDistance = new Vector2(3, -3);

        var screen = UIKit.Rect("Screen", phone);
        UIKit.Stretch(screen, 16);
        UIKit.AddImage(screen, new Color32(0xF8, 0xFA, 0xFC, 255), rounded: true);

        var status = UIKit.Text(screen, "Status", "9:41", 20, ink, bold: true);
        UIKit.Place(status.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -14), new Vector2(120, 28));
        var signal = UIKit.Text(screen, "Signal", "LTE  100%", 18, ink, TextAlignmentOptions.TopRight, bold: true);
        UIKit.Place(signal.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -15), new Vector2(180, 28));

        var avatar = UIKit.Rect("Avatar", screen);
        UIKit.Place(avatar, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -54), new Vector2(72, 72));
        UIKit.AddImage(avatar, new Color32(0x64, 0x74, 0x8B, 255), UIKit.CircleSprite);
        smsAvatar = UIKit.Text(avatar, "Initial", "?", 34, Color.white, TextAlignmentOptions.Center, bold: true);
        UIKit.Stretch(smsAvatar.rectTransform);

        smsSender = UIKit.Text(screen, "Sender", "", 28, ink, TextAlignmentOptions.Top, bold: true);
        UIKit.Place(smsSender.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -134), new Vector2(440, 36));
        smsDetail = UIKit.Text(screen, "Detail", "", 21, grey, TextAlignmentOptions.Top);
        UIKit.Place(smsDetail.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -172), new Vector2(440, 52));
        // The sender detail is often the clue itself ("In the same thread as your real ExampleBank messages"), so it
        // gets two lines and never drops below 17 px; the divider and chat sit below that second line.
        smsDetail.textWrappingMode = TextWrappingModes.Normal;
        smsDetail.enableAutoSizing = true;
        smsDetail.fontSizeMin = 17f;
        smsDetail.fontSizeMax = 21f;
        smsDetail.lineSpacing = -6f;
        smsDetail.overflowMode = TextOverflowModes.Ellipsis;   // last resort only, past two lines at 17 px

        var line = UIKit.Rect("Divider", screen);
        UIKit.Place(line, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -232), new Vector2(436, 2));
        UIKit.AddImage(line, new Color32(0xCB, 0xD5, 0xE1, 255));

        var chat = UIKit.Rect("Chat", screen);
        chat.anchorMin = new Vector2(0, 0);
        chat.anchorMax = new Vector2(1, 1);
        chat.offsetMin = new Vector2(22, 96);
        chat.offsetMax = new Vector2(-22, -244);
        var cv = chat.gameObject.AddComponent<VerticalLayoutGroup>();
        cv.spacing = 12;
        cv.childAlignment = TextAnchor.UpperLeft;
        cv.childControlWidth = cv.childControlHeight = true;
        cv.childForceExpandWidth = cv.childForceExpandHeight = false;

        var stamp = UIKit.Text(chat, "Time", "Text Message · Today 9:41 AM", 19, grey, TextAlignmentOptions.Center);
        UIKit.Size(stamp, 424);

        var bubble = UIKit.Rect("Bubble", chat);
        UIKit.AddImage(bubble, new Color32(0xE2, 0xE8, 0xF0, 255), rounded: true);
        UIKit.Vertical(bubble, 20, 12);
        UIKit.Size(bubble, 400);

        // The phone is shown small and at an angle in the player's hand, so its message uses the heavier
        // face and a larger size: thin text at that size blurs.
        smsBody = UIKit.Text(bubble, "Body", "", 31, ink, bold: true);
        smsBody.lineSpacing = 6f;
        smsLink = UIKit.Text(bubble, "Link", "", 27, new Color32(0x1D, 0x4E, 0xD8, 255), bold: true);
        // Same safety note as the email view (#64748B on the light screen is about 4.6:1).
        var smsFooter = UIKit.Text(chat, "Footer", "Simulated message · links are disabled in this training.", 18,
                                   new Color32(0x64, 0x74, 0x8B, 255), TextAlignmentOptions.Center);
        smsFooter.fontStyle = FontStyles.Italic;
        UIKit.Size(smsFooter, 424);

        var input = UIKit.Rect("InputBar", screen);
        UIKit.Place(input, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 28), new Vector2(430, 52));
        UIKit.AddImage(input, new Color32(0xE2, 0xE8, 0xF0, 255), rounded: true);
        var ph = UIKit.Text(input, "Placeholder", "Text Message", 21, grey, TextAlignmentOptions.MidlineLeft);
        UIKit.Stretch(ph.rectTransform, 0);
        ph.margin = new Vector4(22, 0, 22, 0);
        phoneQuestion = PhoneQuestionView.Build(screen);
    }

    void BuildEmail(RectTransform parent)
    {
        Color ink = new Color32(0x0F, 0x17, 0x2A, 255);

        emailWindow = UIKit.Rect("EmailWindow", parent);
        emailWindow.sizeDelta = new Vector2(900, 0);
        UIKit.AddImage(emailWindow, new Color32(0xF8, 0xFA, 0xFC, 255), rounded: true);
        UIKit.Vertical(emailWindow, 0, 0);
        UIKit.FitHeight(emailWindow);

        var bar = UIKit.Rect("TitleBar", emailWindow);
        UIKit.AddImage(bar, UIKit.PanelRaised, rounded: true);
        UIKit.Size(bar, -1, 54);
        var barText = UIKit.Text(bar, "Title", "Mail  ·  Inbox", 21, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        UIKit.Stretch(barText.rectTransform);

        var body = UIKit.Rect("Body", emailWindow);
        UIKit.Vertical(body, 38, 16);

        emailSubject = UIKit.Text(body, "Subject", "", 34, ink, bold: true);
        emailFrom = UIKit.Text(body, "From", "", 25, ink);
        UIKit.Text(body, "To", "To: me   ·   Today", 21, new Color32(0x47, 0x55, 0x69, 255));
        var div = UIKit.Rect("Divider", body);
        UIKit.AddImage(div, new Color32(0xCB, 0xD5, 0xE1, 255));
        UIKit.Size(div, -1, 2);
        emailBody = UIKit.Text(body, "Message", "", 27, ink);
        emailBody.lineSpacing = 10f;
        emailLink = UIKit.Text(body, "Link", "", 24, new Color32(0x1D, 0x4E, 0xD8, 255));
        UIKit.Text(body, "Footer", "Simulated message · links are disabled in this training.", 19, new Color32(0x64, 0x74, 0x8B, 255)).fontStyle = FontStyles.Italic;
    }

    void BuildDecisionCard(RectTransform parent)
    {
        var card = UIKit.Rect("DecisionCard", parent);
        decisionCard = card;
        card.sizeDelta = new Vector2(CardWidth, 0);
        UIKit.PanelImage(card);
        UIKit.Vertical(card, 0, 0);
        UIKit.FitHeight(card);
        UIKit.AccentStrip(card);

        // ----- Decision state -----
        var d = UIKit.Rect("Decision", card);
        var dv = UIKit.Vertical(d, 36, 18);
        dv.padding.left = 44;
        decisionGroup = d.gameObject;

        channelHeader = UIKit.Header(d, "Incoming");
        questionPrompt = UIKit.Text(d, "Question", "Is this message a scam or legitimate?", 34, UIKit.TextPrimary, bold: true);
        hintText = UIKit.Text(d, "Hint", DefaultHint, UIKit.SizeSmall, UIKit.TextSecondary);

        // Investigation details (collapsed by default; opening them doesn't reveal the answer)
        detailsButton = UIKit.HudButton(d, "SHOW DETAILS", ToggleDetails, UIKit.HudVariant.Secondary, 22);
        UIKit.Size(detailsButton, -1, 56);
        // Scrollable box with a capped height, so long details never push the answer buttons off screen.
        detailsBox = UIKit.Rect("Details", d);
        UIKit.AddImage(detailsBox, UIKit.Background, rounded: true);
        detailsLayout = detailsBox.gameObject.AddComponent<LayoutElement>();
        detailsLayout.preferredHeight = DetailsMaxHeight;
        var viewport = UIKit.Rect("Viewport", detailsBox);
        UIKit.Stretch(viewport, DetailsPadding);
        viewport.gameObject.AddComponent<RectMask2D>();
        detailsText = UIKit.Text(viewport, "Text", "", 20, UIKit.TextPrimary);
        detailsText.lineSpacing = 4f;
        var trt = detailsText.rectTransform;
        trt.anchorMin = new Vector2(0, 1); trt.anchorMax = new Vector2(1, 1); trt.pivot = new Vector2(0.5f, 1);
        trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
        detailsText.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        detailsScroll = detailsBox.gameObject.AddComponent<ScrollRect>();
        detailsScroll.viewport = viewport;
        detailsScroll.content = trt;
        detailsScroll.horizontal = false;
        detailsScroll.movementType = ScrollRect.MovementType.Clamped;
        detailsScroll.scrollSensitivity = 30f;
        detailsBox.gameObject.SetActive(false);
        detailsMoreHint = UIKit.Text(d, "MoreHint", "Scroll the details for more", 18, UIKit.TextSecondary, TextAlignmentOptions.Right);
        detailsMoreHint.gameObject.SetActive(false);

        // HINT (messages with a hint only): button + amber hint box, both hidden otherwise.
        hintCtl = HintControl.Build(d, d, () => quiz != null ? quiz.Scoring : null);

        // Activities: answering before the minimum clues are found is allowed, but it's a deliberate choice.
        skipGateButton = UIKit.HudButton(d, "SKIP CLUES, ANSWER NOW", SkipGate, UIKit.HudVariant.Secondary, 18);
        UIKit.Size(skipGateButton, -1, 46);
        skipGateButton.gameObject.SetActive(false);

        var timerRow = UIKit.Rect("TimerRow", d);
        UIKit.AddImage(timerRow, UIKit.Background, rounded: true);
        var tv = UIKit.Vertical(timerRow, 18, 4);
        tv.childAlignment = TextAnchor.MiddleCenter;
        timerLabel = UIKit.Text(timerRow, "Label", "READING TIME LEFT", 20, UIKit.TextSecondary, TextAlignmentOptions.Center, bold: true);
        timerLabel.characterSpacing = 4f;
        timerText = UIKit.Text(timerRow, "Timer", "0:00", 52, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        worthText = UIKit.Text(timerRow, "Worth", "", UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.Center);

        // "Cite your evidence" (rooms with an investigation; hidden for questions without a citation).
        citeRow = EvidenceCiteRow.Build(d, 19f, 46f);

        scamButton = UIKit.HudButton(d, "×  SCAM", () => Choose(MessageVerdict.Scam), UIKit.HudVariant.Danger, 32);
        UIKit.Size(scamButton, -1, 80);
        legitButton = UIKit.HudButton(d, "✓  LEGITIMATE", () => Choose(MessageVerdict.Legitimate), UIKit.HudVariant.Safe, 32);
        UIKit.Size(legitButton, -1, 80);

        // Choice buttons (choice questions only). Labels wrap, so long choices get taller buttons instead of tiny text.
        for (int i = 0; i < MaxChoices; i++)
        {
            int pos = i;
            var b = UIKit.HudButton(d, "", () => ChooseChoice(pos), UIKit.HudVariant.Secondary, 22);
            b.name = $"Choice {ChoiceLetter(i)} Button";
            var label = b.GetComponentInChildren<TMP_Text>(true);
            label.enableAutoSizing = false;
            label.fontSize = 22;
            label.characterSpacing = 0f;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.margin = new Vector4(48, 10, 24, 10);
            label.font = UIKit.BodyFont != null ? UIKit.BodyFont : label.font;
            choiceButtons[i] = b;
            choiceLabels[i] = label;
            b.gameObject.SetActive(false);
        }

        // ----- Feedback state -----
        var f = UIKit.Rect("Feedback", card);
        var fv = UIKit.Vertical(f, 36, 16);
        fv.padding.left = 44;
        feedbackGroup = f.gameObject;

        feedbackAnimator = f.gameObject.AddComponent<PopupAnimator>();
        feedbackAnimator.drift = 0f;            // inside the card's layout
        feedbackAnimator.startScale = 0.98f;

        // Header: status icon + verdict + points
        var head = UIKit.IconHeader(f, UIKit.PopupTone.Success, out verdictIcon, 76f);
        verdictTitle = UIKit.Text(head, "Verdict", "", UIKit.SizeDisplay, UIKit.TextPrimary, bold: true);
        verdictTitle.characterSpacing = 3f;
        pointsLine = UIKit.Text(head, "Points", "", 24, UIKit.TextPrimary);

        // The answer is the one line the player must not miss: a tinted box in the result's colour.
        var answerBox = UIKit.Rect("AnswerBox", f);
        answerCallout = UIKit.Callout(answerBox, UIKit.PopupTone.Success);
        var ab = UIKit.Vertical(answerBox, 18, 0);
        ab.padding.left = ab.padding.right = 22;
        answerLine = UIKit.Text(answerBox, "Answer", "", 26, UIKit.TextPrimary);
        answerLine.lineSpacing = 6f;

        // Decision challenges: what happens next after the chosen action, in its own box (not mixed into the explanation).
        outcomeBox = UIKit.Rect("OutcomeBox", f);
        outcomeCallout = UIKit.Callout(outcomeBox, UIKit.PopupTone.Info);
        var ob = UIKit.Vertical(outcomeBox, 14, 4);
        ob.padding.left = ob.padding.right = 22;
        outcomeText = UIKit.Text(outcomeBox, "Outcome", "", 22, UIKit.TextPrimary);
        outcomeText.lineSpacing = 4f;
        outcomeBox.gameObject.SetActive(false);

        whyHeader = UIKit.Header(f, "Why");
        explanationText = UIKit.Text(f, "Explanation", "", 25, UIKit.TextPrimary);
        explanationText.lineSpacing = 8f;
        UIKit.Divider(f);
        scoreLine = UIKit.Text(f, "Score", "", UIKit.SizeSmall, UIKit.TextSecondary);
        continueButton = UIKit.HudButton(f, "CONTINUE", Continue, UIKit.HudVariant.Primary, 30);
        UIKit.Size(continueButton, -1, 80);

        feedbackGroup.SetActive(false);
    }
}
