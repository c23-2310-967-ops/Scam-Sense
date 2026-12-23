using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// What happens after a wrong answer, on top of the normal feedback. QuizManager calls it with the real result
/// from ScoringSystem (it never decides correctness itself):
///   trusted a scam            -> a simulated security incident ("security risk missed")
///   flagged a genuine message -> investigation accuracy warning: the details that support legitimacy, verify first
///   wrong final case          -> the evidence that was overlooked (records not opened at the evidence stations)
/// Every report names the clues, points them out in the message, and explains why the answer was wrong. For investigated
/// messages it offers a follow-up: the message opens again, a checklist asks the player to re-check the key details, and
/// only then can the verdict be given again (once) for recovery points.
///
/// This class decides what is said (MistakeReport) and what the buttons do; MistakeScene shows it as a scene.
/// Per-message settings live in ScamMessage.consequence (empty = generated from the message's own data).
/// Created by QuizManager at runtime (no Inspector setup). Everything shown is fictional: nothing real is
/// opened, sent or changed.
/// </summary>
public class WrongAnswerConsequences : MonoBehaviour
{
    public enum Reaction { SecurityIncident, AccuracyWarning, MissedClue, FeedbackOnly }

    const int SortingOrder = 36;          // above the investigation UI (35), below the document reader, results and pause menu
    const int TrackerSortingOrder = 34;   // checklist sits under the investigation UI, so finding cards open over it
    const int MaxRecheckDetails = 3, MaxClues = 3;

    /// <summary>The report of a wrong answer (or of a second try) is waiting for the player.</summary>
    public bool IsShowing => open;
    /// <summary>Any of it is on screen, also while it is still leaving.</summary>
    public bool OnScreen => open || (scene != null && scene.Visible);
    /// <summary>How it is shown (tests and captures).</summary>
    public MistakeScene Scene => scene;
    /// <summary>A follow-up re-check is running.</summary>
    public bool RecheckActive => recheckMsg != null;
    /// <summary>The re-check checklist is complete: the verdict may be given again.</summary>
    public bool RecheckReady { get; private set; }

    ScoringSystem scoring;
    LevelAudio levelAudio;
    LevelHUD hud;
    QuizManager quiz;
    MistakeScene scene;
    bool open;
    Action primaryAction, secondaryAction;
    readonly HashSet<string> reacted = new HashSet<string>();   // answer events already reacted to (no double reactions)
    CanvasGroup hiddenFeedback;   // the presenter's own feedback, hidden while the report is open

    RectTransform trackerRoot, tracker;
    IInvestigationDock recheckDock;
    TMP_Text trackerObjective, trackerList, trackerHint, trackerReward;
    Button hintButton, collapseButton;
    bool trackerCollapsed;
    ScamMessage recheckMsg;
    IRecheckPresenter recheckPresenter;
    MessageInvestigation investigation;
    readonly List<MessageInspectable> recheckParts = new List<MessageInspectable>();
    int shownProgress = -1;
    Action skipAction;

    void Awake()
    {
        scoring = GetComponent<ScoringSystem>();
        levelAudio = GetComponent<LevelAudio>();
        hud = GetComponent<LevelHUD>();
        quiz = GetComponent<QuizManager>();
        Build();
        tracker.gameObject.SetActive(false);
    }

    void OnDestroy() => InteractionGate.RemoveEscapeHandler(this);

    // ---------- Scenario rules ----------

    /// <summary>The reaction for a wrong answer. A genuine message never gets a fake security incident.</summary>
    public static Reaction ReactionFor(ScamMessage msg)
    {
        // A choice question has no verdict to fake an incident from: it gets the explanation only.
        if (msg.HasChoices) return Reaction.FeedbackOnly;
        var kind = msg.consequence != null ? msg.consequence.kind : ConsequenceKind.Auto;
        bool scam = msg.correctVerdict == MessageVerdict.Scam;
        switch (kind)
        {
            case ConsequenceKind.SecurityIncident: return scam ? Reaction.SecurityIncident : Reaction.AccuracyWarning;
            case ConsequenceKind.AccuracyWarning:  return Reaction.AccuracyWarning;
            case ConsequenceKind.MissedClue:       return Reaction.MissedClue;
            case ConsequenceKind.FeedbackOnly:     return Reaction.FeedbackOnly;
        }
        if (msg.channel == MessageChannel.Case) return Reaction.MissedClue;
        return scam ? Reaction.SecurityIncident : Reaction.AccuracyWarning;
    }

    /// <summary>True if a wrong answer to this message unlocks the follow-up re-check (investigated messages only).</summary>
    public static bool OffersFollowUp(ScamMessage msg) =>
        msg != null && msg.channel != MessageChannel.Case && MessageInvestigation.Investigates(msg) &&
        (msg.consequence == null || msg.consequence.followUp == FollowUpMode.Auto) && RecheckParts(msg).Count > 0;

    /// <summary>Details to re-check: the configured ids, or up to three that reveal key clues (links and senders first).</summary>
    public static List<MessageInspectable> RecheckParts(ScamMessage m)
    {
        var list = new List<MessageInspectable>();
        if (m == null || m.inspectables == null) return list;
        var ids = m.consequence != null ? m.consequence.recheckDetails : null;
        if (ids != null && ids.Length > 0)
        {
            foreach (var id in ids)
            {
                var p = m.inspectables.Find(i => i.id == id);
                if (p != null && !list.Contains(p)) list.Add(p);
            }
            return list;
        }
        int Rank(MessageInspectable p) => p.IsLink ? 0 : p.field == InspectField.Sender || p.field == InspectField.SenderDetail ? 1 : p.field == InspectField.Subject ? 2 : 3;
        var candidates = m.inspectables.FindAll(p => IsKeyClue(m, p.clueId));
        for (int rank = 0; rank <= 3 && list.Count < MaxRecheckDetails; rank++)
            foreach (var p in candidates)
                if (Rank(p) == rank && list.Count < MaxRecheckDetails) list.Add(p);
        return list;
    }

    static bool IsKeyClue(ScamMessage m, string clueId)
    {
        if (string.IsNullOrEmpty(clueId) || m.evidence == null) return false;
        var c = m.evidence.Find(e => e.id == clueId);
        return c != null && c.supportsVerdict;
    }

    // ---------- Wrong answer ----------

    /// <summary>
    /// Reacts to a wrong first answer (once per message: repeated calls for the same answer are ignored).
    /// <paramref name="onFollowUp"/> is offered only when <paramref name="canFollowUp"/>; Continue / Esc runs <paramref name="onContinue"/>.
    /// </summary>
    public bool ShowMistake(ScoringSystem.AnswerResult r, IMessagePresenter presenter, InvestigationSession.Result eval,
                            bool canFollowUp, Action onFollowUp, Action onContinue)
    {
        if (r.message == null || r.isCorrect || !reacted.Add(r.message.id + "#answer")) return false;
        var m = r.message;
        var reaction = ReactionFor(m);
        var report = new MistakeReport
        {
            // Red for a real mistake (trusted a scam, or a wrong answer); amber for an over-cautious or incomplete verdict.
            tone = reaction == Reaction.SecurityIncident || reaction == Reaction.FeedbackOnly ? UIKit.PopupTone.Error : UIKit.PopupTone.Warning,
            headline = "INCORRECT",
            points = Points(r),
            // With the letters the player saw (choices are shuffled per attempt).
            chosen = r.IsChoice ? Shown(m, r.chosenChoice) : UIKit.VerdictWord(r.chosen),
            correct = r.IsChoice ? Shown(m, m.correctChoice) : UIKit.VerdictWord(m.correctVerdict),
            reason = Reason(m),
        };
        if (reaction == Reaction.MissedClue) report.clues.Add(new MistakeReport.Clue { label = "LOOK AGAIN AT", text = MissedEvidence(m) });
        else report.clues.AddRange(Clues(m, eval));

        // Behind MORE: the full explanation, the room evidence that proves it (rooms with citations) and what it could lead to.
        AddPage(report, reaction == Reaction.SecurityIncident ? "WHY IT'S A SCAM" : reaction == Reaction.AccuracyWarning ? "WHY IT'S REAL" : "WHY IT WAS WRONG",
                MessagePopupUI.OutcomeLine(r) + (r.IsChoice ? MessagePopupUI.ShownLetters(r.Takeaway, i => Letter(m, i)) : r.Takeaway));
        var (heading, proof) = EvidenceCitations.ResolveParts(m);
        AddPage(report, heading, proof);
        if (reaction == Reaction.SecurityIncident || reaction == Reaction.AccuracyWarning)
        {
            var (title, text) = ImpactOf(m, reaction);
            AddPage(report, title, text);
        }

        UpdateHudStatus();
        Open(presenter, report, impact: true,
             canFollowUp ? $"TRY AGAIN  +{scoring.RecoveryPointsFor(false)}" : "CONTINUE", canFollowUp ? onFollowUp : onContinue,
             canFollowUp ? "SKIP" : null, canFollowUp ? onContinue : null);
        return true;
    }

    static void AddPage(MistakeReport report, string title, string text)
    {
        if (!string.IsNullOrWhiteSpace(text)) report.more.Add(new MistakeReport.Page { title = title, text = text });
    }

    /// <summary>What this answer did to the score, in two words.</summary>
    static string Points(ScoringSystem.AnswerResult r) => r.penalty > 0 ? $"-{r.penalty} points" : $"+{r.points} points";

    char Letter(ScamMessage m, int original)
    {
        if (quiz != null)
        {
            var order = quiz.ChoiceOrder(m);
            for (int i = 0; i < order.Count; i++) if (order[i] == original) return MessagePopupUI.ChoiceLetter(i);
        }
        return MessagePopupUI.ChoiceLetter(original);
    }

    string Shown(ScamMessage m, int original) => $"{Letter(m, original)}. {m.ChoiceText(original)}";

    /// <summary>
    /// What the player should have noticed: up to three key clues, the missed ones first, each with why it matters and its
    /// exact words in the message. A clue written for this message (consequence.overlookedClue) replaces the first text.
    /// </summary>
    public static List<MistakeReport.Clue> Clues(ScamMessage m, InvestigationSession.Result eval)
    {
        var list = new List<MistakeReport.Clue>();
        bool real = !m.HasChoices && m.correctVerdict != MessageVerdict.Scam;
        string missed = real ? "WHAT MAKES IT REAL" : eval != null ? "THE CLUE YOU MISSED" : "THE CLUE TO NOTICE", found = real ? missed : "A CLUE YOU FOUND";
        for (int pass = 0; pass < 2 && m.evidence != null; pass++)
            foreach (var c in m.evidence)
            {
                bool wasFound = eval != null && eval.found.Contains(c);
                if (!c.supportsVerdict || wasFound != (pass == 1) || list.Count >= MaxClues) continue;
                var clue = new MistakeReport.Clue { label = wasFound ? found : missed, title = c.title, text = c.whyItMatters };
                if (m.inspectables != null)
                    foreach (var part in m.inspectables)
                        if (part.clueId == c.id) clue.words.Add(string.IsNullOrEmpty(part.match) ? InvestigationSession.FieldText(m, part.field, part.part) : part.match);
                list.Add(clue);
            }
        string written = m.consequence != null ? m.consequence.overlookedClue : null;
        if (list.Count == 0) list.Add(new MistakeReport.Clue { label = missed, text = string.IsNullOrEmpty(written) ? OtherClue(m, real) : written });
        else if (!string.IsNullOrEmpty(written)) list[0].text = written;
        return list;
    }

    /// <summary>Messages without key clues: the Details clues, or what to compare.</summary>
    static string OtherClue(ScamMessage m, bool real)
    {
        if (m.clues != null && m.clues.Length > 0) return m.clues[0];
        if (real) return "It matches something you actually did and asks for nothing risky.";
        if (!string.IsNullOrEmpty(m.linkNote)) return m.linkNote;
        if (!string.IsNullOrEmpty(m.senderDetail)) return $"Who really sent it: {Literal(m.senderDetail)}";
        return "Compare the message with your case notes: did you expect it, and does it ask for something risky?";
    }

    /// <summary>
    /// The question's one-line takeaway. It is written for a right answer, so praise at the start ("Correct!") is left
    /// out; a line that names choices by letter is skipped (choices are shuffled).
    /// </summary>
    public static string Lesson(ScamMessage m)
    {
        string s = Regex.Replace(m.feedback ?? "", @"^(Correct|Exactly|Right|Smart|Good call|Good habit|Best move|Professional move|(Strong|Safe|Responsible) choice)!\s*", "").Trim();
        return Regex.IsMatch(s, @"\b[B-D]\b") ? "" : s;
    }

    /// <summary>Why, in one breath: the takeaway, or the start of the explanation for a question without a usable one.</summary>
    public static string Reason(ScamMessage m)
    {
        string s = Lesson(m);
        return s.Length > 0 ? s : Regex.Match(m.explanation ?? "", @"^.*?[.!?](?=\s|$)", RegexOptions.Singleline).Value;
    }

    // ---------- Follow-up re-check ----------

    /// <summary>The message has been shown again for the follow-up: lock the verdict until the checklist is done.</summary>
    public void BeginRecheck(ScamMessage msg, IMessagePresenter presenter, MessageInvestigation inv, Action onSkip)
    {
        CloseReport(null);
        recheckMsg = msg;
        recheckPresenter = presenter as IRecheckPresenter;
        recheckDock = presenter as IInvestigationDock;
        investigation = inv;
        skipAction = onSkip;
        recheckParts.Clear();
        recheckParts.AddRange(RecheckParts(msg));
        RecheckReady = false;
        shownProgress = -1;

        bool scam = msg.correctVerdict == MessageVerdict.Scam;
        string noun = MessageChannels.Noun(msg.channel);
        trackerObjective.text = scam
            ? $"The trouble started with this {noun}. Find its warning signs, then answer again."
            : $"Check the details that show this {noun} is real, then answer again.";
        trackerHint.text = "";
        UIKit.SetInteractable(hintButton, true);
        SetTrackerCollapsed(false);
        tracker.gameObject.SetActive(true);
        RefreshTracker(force: true);
    }

    /// <summary>The follow-up is over (answered or skipped).</summary>
    public void EndRecheck()
    {
        recheckMsg = null;
        recheckPresenter = null;
        recheckDock = null;
        investigation = null;
        skipAction = null;
        RecheckReady = false;
        if (tracker != null) tracker.gameObject.SetActive(false);
    }

    void Update()
    {
        if (RecheckActive) RefreshTracker(force: false);
    }

    /// <summary>
    /// The checklist goes at the bottom of the presenter's investigation dock (the computer's inbox column, not needed
    /// while re-checking), so it never covers the message details the player must click. Otherwise bottom-left.
    /// </summary>
    void LateUpdate()
    {
        if (!RecheckActive || !tracker.gameObject.activeSelf) return;
        var canvas = trackerRoot.GetComponent<Canvas>();
        float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        tracker.anchorMin = tracker.anchorMax = Vector2.zero;
        tracker.pivot = Vector2.zero;
        if (recheckDock != null && recheckDock.TryGetDockArea(out var area) && area.width / scale >= 300f)
        {
            float w = Mathf.Min(area.width / scale, 620f);
            tracker.anchoredPosition = new Vector2(area.x / scale + (area.width / scale - w) * 0.5f, area.y / scale);
            tracker.sizeDelta = new Vector2(w, tracker.sizeDelta.y);
        }
        else
        {
            tracker.anchoredPosition = new Vector2(24f, 24f);
            tracker.sizeDelta = new Vector2(560f, tracker.sizeDelta.y);
        }
    }

    /// <summary>Rebuilds the checklist only when its progress changes (no per-frame strings).</summary>
    void RefreshTracker(bool force)
    {
        var s = investigation != null ? investigation.Session : null;
        int inspected = 0;
        foreach (var p in recheckParts) if (s != null && s.WasInspected(p.id)) inspected++;
        bool hint = scoring.HintUsedFor(recheckMsg.id);
        int progress = inspected * 2 + (hint ? 1 : 0);
        if (!force && progress == shownProgress) return;
        shownProgress = progress;

        bool ready = inspected >= recheckParts.Count;
        var sb = new StringBuilder();
        foreach (var p in recheckParts)
        {
            bool done = s != null && s.WasInspected(p.id);
            sb.Append(Check(done)).Append($"Inspect: <b>{p.label}</b>").Append(done ? "" : $" <color={UIKit.HexSecondary}>({Where(p)})</color>").Append('\n');
        }
        sb.Append(Check(false)).Append(ready ? "<b>Give your verdict again</b>" : $"<color={UIKit.HexSecondary}>Give your verdict again</color>");
        trackerList.text = sb.ToString();
        trackerReward.text = $"Recovery worth <color={UIKit.HexAccent}><b>{scoring.RecoveryPointsFor(hint)} pts</b></color>" + (hint ? "  (hint used)" : "");

        if (ready && !RecheckReady && !force && levelAudio != null) levelAudio.PlayClick();
        RecheckReady = ready;
        recheckPresenter?.SetRecheck(ready, ready ? "Checks complete - answer again" : $"Follow-up checklist  {inspected}/{recheckParts.Count}");
    }


    /// <summary>HIDE / SHOW (2026-12-17): folds the checklist to its title and buttons, so nothing covers the message.</summary>
    void ToggleTracker() => SetTrackerCollapsed(!trackerCollapsed);

    void SetTrackerCollapsed(bool collapsed)
    {
        trackerCollapsed = collapsed;
        foreach (var t in new[] { trackerObjective, trackerList, trackerHint, trackerReward })
            if (t != null) t.gameObject.SetActive(!collapsed);
        if (collapseButton != null) UIKit.SetLabel(collapseButton, collapsed ? "SHOW" : "HIDE");
    }
    static string Check(bool done) => done ? $"<color={UIKit.HexSafe}>✓</color>  " : $"<color={UIKit.HexAccent}>•</color>  ";

    static string Where(MessageInspectable p) =>
        p.IsLink ? "the link" : p.field == InspectField.Sender ? "the sender" : p.field == InspectField.SenderDetail ? "the sender's address"
        : p.field == InspectField.Subject ? "the subject line" : "the message text";

    void UseHint()
    {
        if (!RecheckActive) return;
        scoring.RecordHint(recheckMsg.id);   // counted once per message
        SetTrackerCollapsed(false);   // the hint shows in the checklist
        var s = investigation != null ? investigation.Session : null;
        var next = recheckParts.Find(p => s == null || !s.WasInspected(p.id));
        trackerHint.text = next != null
            ? $"<color={UIKit.HexWarning}>Hint:</color> in {Where(next)}, click <color=#7DD3FC><u>{Literal(string.IsNullOrEmpty(next.match) ? next.label : next.match)}</u></color>."
            : $"<color={UIKit.HexWarning}>Hint:</color> every detail is checked - give your verdict again.";
        if (levelAudio != null) levelAudio.PlayClick();
        RefreshTracker(force: true);
    }

    void Skip()
    {
        var a = skipAction;
        EndRecheck();
        a?.Invoke();
    }

    // ---------- Follow-up result ----------

    /// <summary>Feedback for the follow-up answer (once per message).</summary>
    public bool ShowRecheckResult(ScoringSystem.AnswerResult r, InvestigationSession.Result eval, IMessagePresenter presenter, Action onContinue)
    {
        EndRecheck();
        if (r.message == null || !reacted.Add(r.message.id + "#recheck")) return false;
        var m = r.message;
        string noun = MessageChannels.Noun(m.channel);
        bool scam = m.correctVerdict == MessageVerdict.Scam, solved = r.isCorrect;
        var report = new MistakeReport
        {
            tone = solved ? UIKit.PopupTone.Success : UIKit.PopupTone.Warning,
            solved = solved,
            headline = solved ? "CASE RECOVERED" : "INCORRECT",
            points = Points(r),
            chosen = solved ? "" : UIKit.VerdictWord(r.chosen),
            correct = UIKit.VerdictWord(m.correctVerdict),
            reason = Reason(m),
        };
        report.clues.AddRange(Clues(m, eval));
        AddPage(report, scam ? "WHY IT'S A SCAM" : "WHY IT'S REAL", m.explanation);
        if (solved) AddPage(report, scam ? "THREAT STOPPED  ·  JUST PRACTICE" : "FIXED  ·  JUST PRACTICE", scam
            ? $"This {noun} is now reported as a scam. In real life: change your password on the official site, turn on two-step sign-in, and tell your IT team."
            : $"This {noun} is now marked as real. In real life: not sure? Check it in the official app or with someone you know, then act.");
        UpdateHudStatus();
        Open(presenter, report, impact: false, "CONTINUE", onContinue, null, null);
        return true;
    }

    // ---------- HUD ----------

    /// <summary>"Case status  On track · Accuracy 3/4" on the HUD; unresolved mistakes are named.</summary>
    public void UpdateHudStatus()
    {
        if (hud == null || scoring == null) return;
        int risks = 0, alarms = 0, wrong = 0, missedAnswers = 0;
        foreach (var r in scoring.Results)
        {
            if (r.isCorrect || r.message == null) continue;
            wrong++;
            if (scoring.WasRecovered(r.message.id)) continue;
            if (r.IsChoice) missedAnswers++;   // a wrong choice is neither a missed scam nor a false alarm
            else if (r.message.correctVerdict == MessageVerdict.Scam) risks++; else alarms++;
        }
        string state = risks > 0 ? $"<color={UIKit.HexDanger}>{risks} security risk{(risks > 1 ? "s" : "")} missed</color>"
                     : alarms > 0 ? $"<color={UIKit.HexWarning}>{alarms} false alarm{(alarms > 1 ? "s" : "")}</color>"
                     : missedAnswers > 0 ? $"<color={UIKit.HexWarning}>{missedAnswers} answer{(missedAnswers > 1 ? "s" : "")} to review</color>"
                     : wrong > 0 ? $"<color={UIKit.HexSafe}>Recovered - on track</color>"
                     : $"<color={UIKit.HexSafe}>On track</color>";
        hud.SetCaseStatus($"Case status   {state}   <color={UIKit.HexSecondary}>·   accuracy {scoring.CorrectCount}/{scoring.Results.Count}</color>");
    }

    // ---------- Opening and closing ----------

    void Open(IMessagePresenter presenter, MistakeReport report, bool impact, string primary, Action onPrimary, string secondary, Action onSecondary)
    {
        open = true;
        primaryAction = onPrimary;
        secondaryAction = onSecondary;
        var stage = presenter as IMistakeStage;
        if (stage != null) stage.ShowEvidence();
        InteractionGate.PushEscapeHandler(this, OnEscape);
        HidePresenterFeedback(stage != null ? stage.FeedbackCard : null);
        scene.Debrief.SetButtons(primary, secondary);
        scene.Play(report, stage, impact);
    }

    /// <summary>Hides everything (the message is finished or the level ended).</summary>
    public void Close()
    {
        CloseReport(null);
        EndRecheck();
    }

    /// <summary>What is left of it fades over whatever <paramref name="then"/> brings; the game goes on at once.</summary>
    void CloseReport(Action then, bool quick = false)
    {
        if (!open) return;
        open = false;
        primaryAction = secondaryAction = null;   // first, so a double click can't run one twice
        InteractionGate.RemoveEscapeHandler(this);
        scene.Leave(() =>
        {
            ShowPresenterFeedback();
            then?.Invoke();
        }, quick);
    }

    void Click(bool primary)
    {
        var a = primary ? primaryAction : secondaryAction;
        if (a == null) return;
        if (levelAudio != null) levelAudio.PlayClick();
        CloseReport(a, quick: primary && secondaryAction != null);   // a second button = the first one reviews the message
    }

    /// <summary>Esc = the safe choice: continue (or skip the review).</summary>
    bool OnEscape()
    {
        if (!open || PauseMenu.IsPaused) return false;
        if (scene.Playing) scene.Finish();   // the first Esc only skips ahead
        else Click(secondaryAction == null);
        return true;
    }

    void HidePresenterFeedback(RectTransform feedback)
    {
        ShowPresenterFeedback();
        if (feedback == null) return;
        if (!feedback.TryGetComponent(out hiddenFeedback)) hiddenFeedback = feedback.gameObject.AddComponent<CanvasGroup>();
        hiddenFeedback.alpha = 0f;
    }

    void ShowPresenterFeedback()
    {
        if (hiddenFeedback != null) hiddenFeedback.alpha = 1f;
        hiddenFeedback = null;
    }

    // ---------- Text ----------

    /// <summary>What the mistake could lead to in real life (always fictional), or what a false alarm costs.</summary>
    static (string title, string text) ImpactOf(ScamMessage m, Reaction reaction)
    {
        string noun = MessageChannels.Noun(m.channel), title, headline, body;
        if (reaction == Reaction.SecurityIncident)
        {
            title = "WHAT COULD HAPPEN  ·  JUST PRACTICE";
            bool link = !string.IsNullOrEmpty(m.link);
            if (m.channel == MessageChannel.Website)
            {
                headline = "Your login went to a fake site";
                body = "The fake page saved what you typed. Minutes later, someone <b>signed in to your account from a new device</b>.";
            }
            else if (link && MessageChannels.OnPhone(m.channel))
            {
                headline = "Someone tried to spend your money";
                body = $"The link in the {noun} opened a fake page that saved your details. Your bank flagged a <b>payment you didn't make</b>.";
            }
            else if (link)
            {
                headline = "Someone signed in as you";
                body = $"The link in this {noun} opened a fake sign-in page. Your password was used minutes later to <b>sign in from an unknown place</b>.";
            }
            else
            {
                headline = "The scammer got what they wanted";
                body = string.IsNullOrEmpty(m.requestedAction)
                    ? $"Doing what this {noun} asked gave the scammer what they wanted. Money, codes or info sent to a scammer usually can't be taken back."
                    : $"You did what it asked: <i>{Literal(m.requestedAction.TrimEnd('.', ' '))}</i>. Money, codes or info sent to a scammer usually can't be taken back.";
            }
        }
        else
        {
            title = "FALSE ALARM  ·  JUST PRACTICE";
            headline = $"A real {noun} was blocked";
            body = "Calling a real message a scam has a cost too: a missed delivery, a late payment or an ignored friend. Check before you judge.";
        }
        var c = m.consequence;
        if (c != null && !string.IsNullOrEmpty(c.alertTitle)) headline = c.alertTitle;
        if (c != null && !string.IsNullOrEmpty(c.alertBody)) body = c.alertBody;
        return (title, $"<b>{headline}.</b> {body}");
    }

    /// <summary>Final case: required evidence records the player never opened (from the evidence stations).</summary>
    static string MissedEvidence(ScamMessage m)
    {
        if (m.consequence != null && !string.IsNullOrEmpty(m.consequence.overlookedClue)) return m.consequence.overlookedClue;
        var terminal = FindFirstObjectByType<FinalCaseTerminal>();
        var tracker = FindFirstObjectByType<EvidenceTracker>();
        var notOpened = new List<string>();
        if (terminal != null && terminal.RequiredEvidence != null)
            foreach (var e in terminal.RequiredEvidence)
                if (tracker == null || !tracker.IsInspected(e)) notOpened.Add(e);
        if (notOpened.Count > 0)
            return $"Records you did not open: <b>{string.Join(", ", notOpened)}</b>. Open them at the evidence stations before concluding a case.";
        if (m.clues != null && m.clues.Length > 0) return m.clues[0];
        return "You opened every record - compare the sender, the domain and the website capture side by side: do they all point to the same conclusion?";
    }

    static string Literal(string s) => string.IsNullOrEmpty(s) ? "" : "<noparse>" + s.Replace("</noparse>", "") + "</noparse>";

    // ---------- Build ----------

    void Build()
    {
        scene = gameObject.AddComponent<MistakeScene>();
        scene.Init(UIKit.CreateCanvas(transform, "Consequences Canvas", SortingOrder), Click);

        // Follow-up checklist (top centre, not modal: the message stays usable underneath)
        trackerRoot = UIKit.CreateCanvas(transform, "FollowUp Canvas", TrackerSortingOrder);
        tracker = UIKit.Rect("FollowUp", trackerRoot);
        UIKit.Place(tracker, Vector2.zero, Vector2.zero, new Vector2(24, TouchMode.On ? 400 : 24), new Vector2(560, 0));   // phone: above the walking stick
        UIKit.PanelImage(tracker).raycastTarget = false;   // 2026-12-17: clicks pass through; only its buttons catch them
        UIKit.AccentStrip(tracker, UIKit.Warning, 6f);
        var tv = UIKit.Vertical(tracker, 16, 5);
        tv.padding.left = 26;
        tv.childForceExpandHeight = false;
        UIKit.FitHeight(tracker);
        var head = UIKit.Text(tracker, "Title", "FOLLOW-UP INVESTIGATION", 18, UIKit.Warning, bold: true);
        head.characterSpacing = 3f;
        trackerObjective = UIKit.Text(tracker, "Objective", "", 18, UIKit.TextPrimary);
        trackerList = UIKit.Text(tracker, "Checklist", "", 18, UIKit.TextPrimary);
        trackerList.lineSpacing = 3f;
        trackerHint = UIKit.Text(tracker, "Hint", "", 17, UIKit.TextPrimary);
        trackerReward = UIKit.Text(tracker, "Reward", "", 17, UIKit.TextSecondary);
        var trow = UIKit.Rect("Row", tracker);
        UIKit.Horizontal(trow, 10);
        UIKit.Size(trow, -1, 44);
        hintButton = UIKit.HudButton(trow, "HINT", UseHint, UIKit.HudVariant.Secondary, 17);
        UIKit.HudButton(trow, "SKIP", Skip, UIKit.HudVariant.Secondary, 17);   // "SKIP FOLLOW-UP" was clipped beside HIDE
        collapseButton = UIKit.HudButton(trow, "HIDE", ToggleTracker, UIKit.HudVariant.Secondary, 17);
        UIKit.Size(collapseButton, 110f, -1f);
    }
}
