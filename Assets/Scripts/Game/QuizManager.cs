using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runs the message sequence for one level:
///   wait (time or player activity) -> notification -> player opens it -> response timer runs while reading
///   -> answer is scored once -> feedback -> next message.
/// A wrong answer also gets its consequence (WrongAnswerConsequences: investigation error, simulated incident or
/// accuracy warning) and, for investigated messages, an optional follow-up re-check: the message opens again
/// (Recheck phase), and one more verdict is scored as a recovery - the first answer's score is never changed.
/// Text messages open on the phone pop-up (E anywhere). Emails are read on a computer (ComputerTerminal)
/// when the scene has one; otherwise they also use the pop-up. Scoring is always done here, once.
/// Runs early in the frame so that when E opens a message, doors and chairs ignore that press.
/// </summary>
[DefaultExecutionOrder(-100)]
public class QuizManager : MonoBehaviour
{
    private enum Phase { Idle, Waiting, Notified, Reading, Feedback, Recheck, Complete }

    [Header("References (auto-found on this object if empty)")]
    [SerializeField] private ScoringSystem scoring;
    [Tooltip("Phone pop-up. Also used for emails if the scene has no ComputerTerminal.")]
    [SerializeField] private MessagePopupUI popup;
    [SerializeField] private LevelHUD hud;
    [SerializeField] private LevelAudio levelAudio;
    [Tooltip("Defaults to the object tagged Player.")]
    [SerializeField] private Transform player;
    [Tooltip("Defaults to Camera.main.")]
    [SerializeField] private Camera playerCamera;

    [Header("Input")]
    [SerializeField] private Key interactKey = Key.E;
    [SerializeField] private float lookDistance = 3f;

    [Header("Activity Triggers")]
    [Tooltip("Metres walked since the last message that count as 'exploring'.")]
    [SerializeField] private float walkDistanceTrigger = 6f;
    [Tooltip("How close counts as 'near' the phone or a computer.")]
    [SerializeField] private float nearDeviceRadius = 3f;

    [Header("Reminders")]
    [Tooltip("Replay the notification sound if a message is ignored this long (0 = never).")]
    [SerializeField] private float reminderInterval = 20f;

    public event Action Completed;
    /// <summary>Raised whenever a message arrives, opens, is answered or is closed (computer screens refresh on it).</summary>
    public event Action StateChanged;

    public bool IsComplete => phase == Phase.Complete;
    public bool IsAnswering => phase == Phase.Reading || phase == Phase.Recheck;
    /// <summary>The message waiting to be opened, or null.</summary>
    public ScamMessage PendingMessage => phase == Phase.Notified ? Current : null;
    /// <summary>The message currently open (reading or feedback), or null.</summary>
    public ScamMessage OpenMessage => (phase == Phase.Reading || phase == Phase.Feedback || phase == Phase.Recheck) ? Current : null;
    public IMessagePresenter OpenPresenter => current;
    public ScoringSystem Scoring => scoring;
    public LevelDefinition Level => level;

    private LevelDefinition level;
    private Phase phase = Phase.Idle;
    private int index;
    private float waitTimer, waitTarget, walked, reminderTimer, responseTime;
    private int shownSeconds = -1, shownPoints = -1;
    private float allowance;
    private Vector3 lastPlayerPos;
    private MessageDevice[] devices = new MessageDevice[0];
    private bool hasComputers, hasCaseTerminal;
    private IMessagePresenter current;

    private int Total => level != null ? level.MessageCount : 0;
    // Questions are asked in this attempt's shuffled order (built once in Begin). With escape-room puzzles in the
    // room, a question whose puzzle gate is still closed is passed over: the first open one moves up to the current
    // slot (see SelectOpenQuestion), so `order` can be re-arranged from `index` onwards.
    private ScamMessage Current => level.messages[index < order.Count ? order[index] : index];
    private QuestionShuffle shuffle;
    private readonly System.Collections.Generic.List<int> order = new System.Collections.Generic.List<int>();
    /// <summary>The room's puzzles (null in rooms without them: questions arrive exactly as before).</summary>
    private PuzzleDirector puzzles;
    private bool waitingForPuzzle;

    /// <summary>
    /// Original choice indices in the order a presenter shows them this attempt (position 0 = "A").
    /// Empty for a message without choices.
    /// </summary>
    public System.Collections.Generic.IReadOnlyList<int> ChoiceOrder(ScamMessage m) =>
        shuffle != null ? shuffle.ChoiceOrder(m) : QuestionShuffle.Permutation(m != null && m.HasChoices ? m.choices.Length : 0, null);
    private MessageInvestigation investigation;
    private WrongAnswerConsequences consequences;
    private float recheckTime;

    void Awake()
    {
        if (scoring == null) scoring = GetComponent<ScoringSystem>();
        if (popup == null) popup = GetComponent<MessagePopupUI>();
        if (hud == null) hud = GetComponent<LevelHUD>();
        if (levelAudio == null) levelAudio = GetComponent<LevelAudio>();
        // Clickable details and finding cards for messages that have investigation data.
        investigation = GetComponent<MessageInvestigation>();
        if (investigation == null) investigation = gameObject.AddComponent<MessageInvestigation>();
        // Wrong-answer consequences and the follow-up re-check (needs the scoring system on this object).
        consequences = GetComponent<WrongAnswerConsequences>();
        if (consequences == null && scoring != null) consequences = gameObject.AddComponent<WrongAnswerConsequences>();
    }

    void OnEnable()
    {
        if (hud != null) hud.NotificationClicked += OnNotificationClicked;
    }

    void OnDisable()
    {
        if (hud != null) hud.NotificationClicked -= OnNotificationClicked;
        if (puzzles != null) { puzzles.GatesOpened -= OnGatesOpened; puzzles.Progressed -= OnPuzzleProgress; }
        Unsubscribe();
        InteractionGate.Release(this);
    }

    // ---------- Escape-room puzzles ----------

    void BindPuzzles()
    {
        if (puzzles != null) { puzzles.GatesOpened -= OnGatesOpened; puzzles.Progressed -= OnPuzzleProgress; }
        puzzles = PuzzleDirector.Current;
        waitingForPuzzle = false;
        if (puzzles == null) return;
        puzzles.GatesOpened += OnGatesOpened;
        puzzles.Progressed += OnPuzzleProgress;
        // Questions that are not in this room's content (inactive / removed by a teacher) never hold a gate shut.
        var ids = new System.Collections.Generic.HashSet<string>();
        if (level != null) foreach (var m in level.messages) if (m != null) ids.Add(m.id);
        // Rooms whose gates name slots: slot n = the n-th drawn question after the tutorial's guided one
        // (LevelContentResolver.Draw puts them in slot order: pinned slots hold the questions their evidence backs up).
        var slots = new System.Collections.Generic.List<string>();
        if (level != null)
            foreach (var m in level.messages)
                if (m != null && !(level.tutorial && m.id == level.tutorialFirstQuestion)) slots.Add(m.id);
        // An email, chat or web page that only a locked computer shows goes into a slot that waits for that computer.
        var terminals = FindObjectsByType<ComputerTerminal>(FindObjectsSortMode.None);
        var lockIds = new System.Collections.Generic.List<string>();
        foreach (var t in terminals) { var l = t.GetComponent<ComputerLock>(); if (l != null && !string.IsNullOrEmpty(l.ElementId)) lockIds.Add(l.ElementId); }
        bool NeedsLock(string id)
        {
            var m = level.messages.Find(x => x != null && x.id == id);
            if (m == null || !ForComputer(m)) return false;
            foreach (var t in terminals) if (t.GetComponent<ComputerLock>() == null && t.Serves(m)) return false;
            return true;
        }
        if (level != null) slots = RoomPuzzleSet.ArrangeForLocks(puzzles.AuthoredSet, slots, NeedsLock, lockIds,
                                                         (slot, id) => QuestionScenes.PinnedAt(level.levelId, slot, id));
        puzzles.BindSlots(slots);
        puzzles.SetActiveQuestions(ids);
    }

    bool IsOpen(ScamMessage m) => puzzles == null || m == null || puzzles.IsQuestionOpen(m.id);

    /// <summary>
    /// Makes the current slot hold the first unanswered question (in shuffled order) whose puzzle gate is open.
    /// Returns false when every remaining question is still behind a puzzle.
    /// </summary>
    bool SelectOpenQuestion()
    {
        if (puzzles == null || index >= order.Count) return true;
        for (int p = index; p < order.Count; p++)
        {
            if (!IsOpen(level.messages[order[p]])) continue;
            if (p != index) { int pick = order[p]; order.RemoveAt(p); order.Insert(index, pick); }
            return true;
        }
        return false;
    }

    /// <summary>Keeps the NEXT line on the current investigation goal while every remaining question waits.</summary>
    void OnPuzzleProgress()
    {
        if (phase == Phase.Waiting && waitingForPuzzle && hud != null) hud.SetNextStep(puzzles.NextStepText());
    }

    /// <summary>A puzzle step just opened question gates: an "Immediate" one arrives now if the player is waiting.</summary>
    void OnGatesOpened(System.Collections.Generic.IReadOnlyList<string> ids)
    {
        if (phase != Phase.Waiting || level == null || !SelectOpenQuestion()) return;
        bool immediate = false;
        foreach (var id in ids) if (id == Current.id && puzzles.ArrivesImmediately(id)) immediate = true;
        if (immediate || waitingForPuzzle) waitTarget = Mathf.Min(waitTarget, waitTimer + 1.5f);
        waitingForPuzzle = false;
        if (hud != null) hud.SetNextStep("Something new is on its way. Keep investigating.");
    }

    // ---------- Lifecycle ----------

    /// <summary>
    /// Starts (or restarts) the sequence from the first message with a clean score. Every call is a new attempt:
    /// the room's questions and each question's choices get a new shuffled order, fixed until the next attempt.
    /// </summary>
    public void Begin(LevelDefinition definition)
    {
        level = definition;
        index = 0;
        phase = Phase.Idle;
        // Tutorial room only: its guided question is asked first (the rest and all choices stay shuffled).
        int pin = level != null && level.tutorial && !string.IsNullOrEmpty(level.tutorialFirstQuestion)
            ? level.messages.FindIndex(m => m != null && m.id == level.tutorialFirstQuestion) : -1;
        shuffle = level != null ? new QuestionShuffle(level.messages, level.levelId, new System.Random(), pin) : null;
        order.Clear();
        if (shuffle != null) order.AddRange(shuffle.MessageOrder);
        else if (level != null) for (int i = 0; i < level.MessageCount; i++) order.Add(i);
        BindPuzzles();
        if (scoring != null) { scoring.Configure(level); scoring.ResetRun(); }
        if (popup != null) popup.Hide();
        if (hud != null) hud.HideNotification();
        if (consequences != null) consequences.Close();

        if (player == null)
        {
            GameObject tagged = null;
            try { tagged = GameObject.FindWithTag("Player"); } catch { /* tag may not exist */ }
            if (tagged != null) player = tagged.transform;
        }
        if (playerCamera == null) playerCamera = Camera.main;
        devices = FindObjectsByType<MessageDevice>(FindObjectsSortMode.None);
        computers = FindObjectsByType<ComputerTerminal>(FindObjectsSortMode.None);
        hasComputers = computers.Length > 0;
        computerQuestion = null;
        hasCaseTerminal = FindObjectsByType<FinalCaseTerminal>(FindObjectsSortMode.None).Length > 0;

        if (level == null || scoring == null || popup == null)
        {
            Debug.LogError("QuizManager: Level, ScoringSystem or MessagePopupUI is missing - cannot run the level.", this);
            return;
        }
        if (Total == 0)
        {
            Finish();
            return;
        }
        Schedule(level.firstMessageDelay);
        StateChanged?.Invoke();   // lets computer screens fill their inbox right away

        // Step-by-step guide - only in a room marked as the tutorial (Level 1). Other rooms never create it.
        var coach = GetComponent<TutorialCoach>();
        if (level.tutorial)
        {
            if (coach == null) coach = gameObject.AddComponent<TutorialCoach>();
            coach.Begin(this);
        }
        else if (coach != null) coach.Stop();
    }

    void Update()
    {
        if (level == null || CutsceneDirector.IsPlaying) return;   // no message arrives during a cutscene

        switch (phase)
        {
            case Phase.Waiting:
                TickWaiting();
                UpdateLookPrompt();
                break;

            case Phase.Notified:
                TickNotified();
                break;

            case Phase.Reading:
                // Scaled time: the pause menu (timeScale 0) also pauses the response timer.
                // A presenter that is still opening (phone coming out of the pocket) holds the timer at 0.
                // Reading a newly inspected detail's finding is free for a few seconds (MessageInvestigation).
                if ((!(current is IPresenterTiming timing) || timing.TimerRunning) && !MessageInvestigation.PausesTimer && !EvidenceCitations.PausesTimer)
                    responseTime += Time.deltaTime;
                // The timer shows whole seconds: rebuild its text only when what it shows changes
                // (not every frame - each update allocates strings and re-meshes the text).
                int secs = Mathf.FloorToInt(responseTime);
                int points = scoring.PointsFor(Current, true, responseTime);
                if (secs != shownSeconds || points != shownPoints)
                {
                    shownSeconds = secs;
                    shownPoints = points;
                    current?.SetTimer(responseTime, scoring.HasTimePressure ? allowance : 0f, points);
                }
                break;

            case Phase.Recheck:
                recheckTime += Time.deltaTime;   // not timed for points; only recorded with the recovery answer
                break;
        }
    }

    // ---------- Phases ----------

    void Schedule(float delay)
    {
        phase = Phase.Waiting;
        waitTimer = 0f;
        waitTarget = Mathf.Max(0f, delay);
        walked = 0f;
        if (player != null) lastPlayerPos = player.position;
        if (hud != null) hud.SetNextStep("Explore the room. A new message is on its way.");
    }

    void TickWaiting()
    {
        waitTimer += Time.deltaTime;

        if (player != null)
        {
            Vector3 delta = player.position - lastPlayerPos;
            delta.y = 0f;
            walked += delta.magnitude;
            lastPlayerPos = player.position;
        }

        // Escape-room rooms: every remaining question is behind a puzzle - point the player at the investigation.
        if (!SelectOpenQuestion())
        {
            if (!waitingForPuzzle)
            {
                waitingForPuzzle = true;
                if (hud != null) hud.SetNextStep(puzzles.NextStepText());
            }
            return;
        }
        if (waitingForPuzzle) { waitingForPuzzle = false; waitTarget = Mathf.Min(waitTarget, waitTimer + 1.5f); }

        bool activityReady = waitTimer >= level.minimumActivityDelay && ActivityMet(Current.trigger);
        if (waitTimer >= waitTarget || activityReady)
            Notify();
    }

    ComputerTerminal[] computers = new ComputerTerminal[0];
    ScamMessage computerQuestion;   // the current case question, when it arrived on a computer

    /// <summary>
    /// Emails and web pages always; a case question about an email, chat or web page when it arrived while a computer
    /// was free to use. Otherwise (Level 1, or the computer is still locked) it opens as a case review anywhere.
    /// </summary>
    public bool OpensOnComputer(ScamMessage m) => m != null && (MessageChannels.OnComputer(m.channel) || m == computerQuestion);

    /// <summary>A case question about a call, text or something on a phone: its scenario is shown on the player's phone.</summary>
    public bool OpensOnPhone(ScamMessage m) => m != null && !OpensOnComputer(m) && QuestionScenes.OnPhone(m);

    static bool IsCall(ScamMessage m) => QuestionScenes.For(m).Kind == ActivityKind.Call;

    /// <summary>Belongs on a computer in this room (Level 1's computers have no apps: only emails and web pages).</summary>
    bool ForComputer(ScamMessage m) => MessageChannels.OnComputer(m.channel) || (!level.tutorial && ComputerApps.For(m) != ComputerApp.None);

    bool ComputerFree(ScamMessage m)
    {
        foreach (var c in computers)
        {
            if (c == null || !c.isActiveAndEnabled || !c.Serves(m)) continue;
            var l = c.GetComponentInChildren<ComputerLock>();
            if (l == null || !l.IsLocked) return true;
        }
        return false;
    }

    void Notify()
    {
        phase = Phase.Notified;
        reminderTimer = 0f;
        computerQuestion = Current.HasChoices && ForComputer(Current) && ComputerFree(Current) ? Current : null;
        if (hud != null) hud.ShowNotification(Current, NeedsComputer(Current) ? (string.IsNullOrEmpty(Current.stationId) ? (Current.HasChoices ? "Check it on a computer" : "Read it at a computer") : $"Flagged on workstation {Current.stationId}")
                                                     : NeedsCaseTerminal(Current) ? "Submit at the final case terminal"
                                                     : $"{TouchMode.Pick($"Press {UIKit.Key(InteractionPrompt.KeyName(interactKey))}", "Tap here")} to {(OpensOnPhone(Current) ? IsCall(Current) ? "answer" : "look" : "read")}", OpensOnPhone(Current));   // key cap, like every other key hint
        if (hud != null)
        {
            string key = UIKit.Key(InteractionPrompt.KeyName(interactKey));
            if (TouchMode.On)
                hud.SetNextStep(NeedsCaseTerminal(Current) ? "Check the evidence, then tap the prompt at the final case terminal."
                              : NeedsComputer(Current) ? (string.IsNullOrEmpty(Current.stationId)
                                    ? $"New {ComputerApps.Item(ComputerApps.For(Current))}! Look at a computer screen and tap the prompt."
                                    : $"Go to workstation <b>{Current.stationId}</b>, look at the screen and tap the prompt.")
                              : IsCall(Current) ? "Your phone is ringing! Tap the call alert to answer it."
                              : "Something new arrived! Tap the alert to open it.");
            else
            hud.SetNextStep(NeedsCaseTerminal(Current) ? $"Check the evidence, then press {key} at the final case terminal."
                          : NeedsComputer(Current) ? (string.IsNullOrEmpty(Current.stationId)
                                ? $"New {ComputerApps.Item(ComputerApps.For(Current))}! Look at a computer screen and press {key}."
                                : $"Go to workstation <b>{Current.stationId}</b>, look at the screen and press {key}.")
                          : OpensOnPhone(Current) ? (IsCall(Current) ? $"Your phone is ringing! Press {key} to answer it." : $"Something new on your phone! Press {key} to look.")
                          : Current.channel == MessageChannel.Question ? $"New case question! Press {key} to open it."
                          : $"New message on your phone! Press {key} to read it.");
        }
        OfferFirstTimeTip();
        PlayNotificationSound();
        AnnounceOnDevice();
        StateChanged?.Invoke();
    }

    /// <summary>
    /// The arrival happens in the room (2026-12-17, plan C2): the computer that has it lights up and chimes where it
    /// stands, so the player sees and hears where to go; a phone message makes the phone buzz in the pocket.
    /// </summary>
    void AnnounceOnDevice()
    {
        if (OpensOnComputer(Current) || NeedsComputer(Current))
        {
            foreach (var c in computers)
            {
                if (c == null || !c.isActiveAndEnabled || !c.Serves(Current)) continue;
                var l = c.GetComponentInChildren<ComputerLock>();
                if (l != null && l.IsLocked) continue;
                var screen = c.ScreenCanvas != null ? c.ScreenCanvas.transform.position : c.transform.position + Vector3.up * 0.4f;
                InvestigationFeedback.DeviceCue(screen, UIKit.Accent, FurnitureSounds.Kind.Chime, 0.9f);
            }
        }
        else if (OpensOnPhone(Current) || MessageChannels.OnPhone(Current.channel))
            InvestigationFeedback.PhoneBuzz();
    }

    void PlayNotificationSound()
    {
        if (levelAudio == null) return;
        if (OpensOnPhone(Current) && IsCall(Current)) levelAudio.PlayRing();
        else levelAudio.PlayNotification(OpensOnPhone(Current) ? MessageChannel.SMS : Current.channel);
    }

    /// <summary>
    /// The first time a player meets a kind of message (phone, computer, workstation, final case terminal, question),
    /// a short tip explains it. The Level 1 guide teaches these itself, so while it runs the tip is only marked as seen.
    /// </summary>
    void OfferFirstTimeTip()
    {
        string id = FirstTimeTips.NextTip(Current, NeedsComputer(Current), NeedsCaseTerminal(Current), FirstTimeTips.Seen, out string text);
        if (id == null) return;
        FirstTimeTips.MarkSeen(id);
        var coach = GetComponent<TutorialCoach>();
        if (coach != null && coach.Running) return;
        if (hud != null) hud.ShowTip(text);
    }

    void TickNotified()
    {
        UpdateLookPrompt();

        if (reminderInterval > 0f)
        {
            reminderTimer += Time.deltaTime;
            if (reminderTimer >= reminderInterval)
            {
                reminderTimer = 0f;
                if (hud != null) hud.NudgeNotification();
                PlayNotificationSound();
            }
        }

        var kb = Keyboard.current;
        if (kb != null && kb[interactKey].wasPressedThisFrame && !InteractionGate.InteractBlocked)
        {
            if (NeedsCaseTerminal(Current))
            {
                // The final case terminal opens it (once the evidence has been reviewed).
                if (LookedAt<FinalCaseTerminal>() == null && hud != null)
                    hud.ShowToast("Check the evidence first, then press E at the final case terminal.");
                return;
            }
            if (NeedsComputer(Current))
            {
                // Looking at a monitor? Let the ComputerTerminal handle this press.
                if (!LookingAtComputer() && hud != null && !string.IsNullOrEmpty(Current.stationId))
                    hud.ShowToast($"Find workstation {Current.stationId}, look at its screen and press E.");
                else if (!LookingAtComputer() && hud != null)
                    hud.ShowToast($"This {ComputerApps.Item(ComputerApps.For(Current))} is on a computer: look at a screen and press E.");
                return;
            }
            InteractionGate.ConsumeInteract();   // doors/chairs ignore this press
            OpenPending(popup);
        }
    }

    bool NeedsComputer(ScamMessage msg) => OpensOnComputer(msg) && hasComputers;
    bool NeedsCaseTerminal(ScamMessage msg) => msg.channel == MessageChannel.Case && hasCaseTerminal;
    /// <summary>Opened on a station (computer or final case terminal) rather than the phone pop-up.</summary>
    bool NeedsStation(ScamMessage msg) => NeedsComputer(msg) || NeedsCaseTerminal(msg);

    void OnNotificationClicked()
    {
        if (phase == Phase.Notified && !NeedsStation(Current)) OpenPending(popup);
    }

    /// <summary>
    /// Opens the waiting message on the given presenter. The response timer starts now, once.
    /// Returns false if nothing is waiting.
    /// </summary>
    public bool OpenPending(IMessagePresenter presenter)
    {
        if (phase != Phase.Notified || presenter == null) return false;

        phase = Phase.Reading;
        responseTime = 0f;
        shownSeconds = shownPoints = -1;
        allowance = scoring.ReadingAllowance(Current);   // longer / more detailed messages get more reading time
        current = presenter;
        current.AnswerChosen += OnAnswer;
        current.ContinueClicked += OnContinue;
        if (current is IChoicePresenter choicePresenter) choicePresenter.ChoiceChosen += OnChoice;

        if (levelAudio != null) levelAudio.StopRing();
        if (hud != null) hud.HideNotification();
        InteractionPrompt.Clear(this);
        InteractionGate.Acquire(this);
        if (investigation != null) investigation.Begin(Current, current as IInvestigationDock);   // before ShowMessage, so its details bind as clickable
        current.ShowMessage(Current);
        StateChanged?.Invoke();
        return true;
    }

    void OnAnswer(MessageVerdict chosen)
    {
        if (phase == Phase.Recheck) { OnRecheckAnswer(chosen); return; }
        if (phase != Phase.Reading) return;   // ignores late or repeated clicks
        if (Current.HasChoices) return;       // choice questions are answered through OnChoice only
        phase = Phase.Feedback;

        if (!scoring.TryRecord(Current, chosen, responseTime, out var result))
        {
            // Only possible if two messages share an id: skip it rather than score twice or get stuck.
            Debug.LogError($"QuizManager: message id '{Current.id}' was already scored - check for duplicate ids.", this);
            OnContinue();
            return;
        }

        if (investigation != null) investigation.Submit(Current, chosen);   // evaluates the selected evidence once
        AfterFirstAnswer(result);
    }

    /// <summary>A choice question was answered. <paramref name="originalChoice"/> is the index before shuffling.</summary>
    void OnChoice(int originalChoice)
    {
        if (phase != Phase.Reading || !Current.HasChoices) return;   // ignores late or repeated clicks
        phase = Phase.Feedback;

        if (!scoring.TryRecordChoice(Current, originalChoice, responseTime, out var result))
        {
            Debug.LogError($"QuizManager: choice {originalChoice} for '{Current.id}' could not be scored (duplicate id or bad index).", this);
            OnContinue();
            return;
        }
        // Investigated choice questions (Level 1 tutorial): evaluate the clues found, for the feedback's clue list.
        if (investigation != null) investigation.Submit(Current, result.chosen);
        AfterFirstAnswer(result);
    }

    /// <summary>Feedback, progress and the wrong-answer reaction - shared by verdict and choice answers.</summary>
    void AfterFirstAnswer(ScoringSystem.AnswerResult result)
    {
        RecordEvidence();
        if (puzzles != null) puzzles.MarkAnswered(Current.id);   // right or wrong: a wrong answer never blocks a room
        // 2026-12-17 (plan C3): a trusted scam leaves a lasting mark in the room (scored already; never changes the score).
        if (!result.isCorrect && !Current.HasChoices && Current.correctVerdict == MessageVerdict.Scam && result.chosen != MessageVerdict.Scam) RoomConsequences.ScamTrusted(Current);
        int max = scoring.MaxScoreFor(Total);
        // A wrong answer brings its own sounds (WrongAnswerConsequences), except with reduced effects.
        if (levelAudio != null && (result.isCorrect || consequences == null || !MistakeScene.Moves)) levelAudio.PlayAnswer(result.isCorrect);
        EvidenceCitations.Resolve(Current);   // decides the "cite evidence" result once; the feedback panels show it
        current.ShowFeedback(result, scoring.TotalScore, max, index + 1, Total);
        if (hud != null) hud.SetProgress(index + 1, Total, scoring.TotalScore, max);
        if (consequences != null)
        {
            if (result.isCorrect) consequences.UpdateHudStatus();   // a correct answer never triggers a failure reaction
            else consequences.ShowMistake(result, current, Evaluation(),
                                          WrongAnswerConsequences.OffersFollowUp(Current) && scoring.CanRecover(Current.id),
                                          BeginRecheck, OnContinue);
        }
        StateChanged?.Invoke();
    }

    InvestigationSession.Result Evaluation() =>
        investigation != null && investigation.Session != null && investigation.Session.Message == Current ? investigation.Session.Evaluation : null;

    /// <summary>Key clues found in this message, for the case evaluation (best count per message, never doubled).</summary>
    void RecordEvidence()
    {
        var r = Evaluation();
        if (r != null) scoring.RecordEvidence(Current.id, r.found.Count);
    }

    // ---------- Follow-up re-check (after a wrong answer) ----------

    /// <summary>REVIEW EVIDENCE: the same message opens again with a fresh investigation; the verdict waits for the checklist.</summary>
    void BeginRecheck()
    {
        if (phase != Phase.Feedback || current == null || !scoring.CanRecover(Current.id)) { OnContinue(); return; }
        phase = Phase.Recheck;
        recheckTime = 0f;
        if (investigation != null) investigation.Begin(Current, current as IInvestigationDock);   // before ShowMessage (clickable details)
        current.ShowMessage(Current);
        if (consequences != null) consequences.BeginRecheck(Current, current, investigation, SkipRecheck);
        StateChanged?.Invoke();
    }

    void OnRecheckAnswer(MessageVerdict chosen)
    {
        if (consequences != null && !consequences.RecheckReady)
        {
            // Buttons are locked until the checklist is done; if a click still gets through, keep them locked.
            (current as IRecheckPresenter)?.SetRecheck(false, "Finish the follow-up checklist first");
            return;
        }
        phase = Phase.Feedback;
        bool hint = scoring.HintUsedFor(Current.id);
        if (!scoring.TryRecordRecovery(Current, chosen, recheckTime, hint, out var result))
        {
            OnContinue();   // no recovery attempt left (cannot normally happen)
            return;
        }
        if (investigation != null) investigation.Submit(Current, chosen);
        RecordEvidence();
        int max = scoring.MaxScoreFor(Total);
        if (levelAudio != null) levelAudio.PlayAnswer(result.isCorrect);
        current.ShowFeedback(result, scoring.TotalScore, max, index + 1, Total);
        if (hud != null) hud.SetProgress(index + 1, Total, scoring.TotalScore, max);
        if (consequences != null) consequences.ShowRecheckResult(result, Evaluation(), current, OnContinue);
        StateChanged?.Invoke();
    }

    /// <summary>SKIP: the recovery attempt is used up and the investigation moves on.</summary>
    void SkipRecheck()
    {
        if (phase != Phase.Recheck) return;
        scoring.ForfeitRecovery(Current.id);
        phase = Phase.Feedback;
        OnContinue();
    }

    void OnContinue()
    {
        if (phase != Phase.Feedback) return;
        if (consequences != null) consequences.Close();

        var finished = current;
        Unsubscribe();
        finished?.Hide();
        if (investigation != null) investigation.End();
        InteractionGate.Release(this);
        index++;

        if (index >= Total) Finish();
        else Schedule(UnityEngine.Random.Range(level.delayBetweenMessages.x, level.delayBetweenMessages.y));
        StateChanged?.Invoke();
    }

    void Unsubscribe()
    {
        if (current == null) return;
        current.AnswerChosen -= OnAnswer;
        current.ContinueClicked -= OnContinue;
        if (current is IChoicePresenter choicePresenter) choicePresenter.ChoiceChosen -= OnChoice;
        current = null;
    }

    void Finish()
    {
        phase = Phase.Complete;
        InteractionPrompt.Clear(this);
        if (hud != null) { hud.HideNotification(); hud.SetNextStep("All questions answered. Your results are next!"); }
        Completed?.Invoke();
    }

    // ---------- Activity & devices ----------

    bool ActivityMet(MessageTrigger trigger)
    {
        switch (trigger)
        {
            case MessageTrigger.PlayerWalked: return walked >= walkDistanceTrigger;
            case MessageTrigger.NearComputer: return NearDevice(MessageChannel.Email);
            case MessageTrigger.NearPhone:    return NearDevice(MessageChannel.SMS);
            default:                          return false;
        }
    }

    bool NearDevice(MessageChannel channel)
    {
        if (player == null) return false;
        foreach (var d in devices)
        {
            if (d == null || d.channel != channel) continue;
            Vector3 a = player.position; a.y = 0f;
            Vector3 b = d.transform.position; b.y = 0f;
            if (Mathf.Abs(player.position.y - d.transform.position.y) < 2.5f && Vector3.Distance(a, b) <= nearDeviceRadius)
                return true;
        }
        return false;
    }

    /// <summary>Prompt for simple devices (the phone). Computers show their own prompt.</summary>
    void UpdateLookPrompt()
    {
        MessageDevice device = LookedAt<MessageDevice>();
        if (device == null || device.GetComponentInParent<ComputerTerminal>() != null)
        {
            InteractionPrompt.Clear(this);
            return;
        }

        if (phase == Phase.Notified && !NeedsStation(Current))
            InteractionPrompt.Set(this, InteractionPrompt.KeyName(interactKey),
                Current.channel == MessageChannel.Chat ? "Read new chat message" : Current.channel == MessageChannel.SMS ? "Read new text message"
                : OpensOnPhone(Current) ? (IsCall(Current) ? "Answer the call" : "Check your phone")
                : Current.channel == MessageChannel.Question ? "Open case question" : "Read new email", priority: 3);
        else
            InteractionPrompt.Set(this, "", device.idleLabel, priority: 1);
    }

    bool LookingAtComputer() => LookedAt<ComputerTerminal>() != null;

    T LookedAt<T>() where T : Component
    {
        if (playerCamera == null) return null;
        // First thing in the way decides (player's own collider skipped); shared, allocation-free ray - see LookRaycast.
        return LookRaycast.TryGetFirstHit(playerCamera, player, lookDistance, out RaycastHit hit)
            ? hit.collider.GetComponentInParent<T>()
            : null;
    }
}
