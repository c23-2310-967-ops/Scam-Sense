using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A usable computer. A World Space canvas is fitted onto the physical screen face and shows a small
/// desktop with a Mail app (inbox + reading pane). Look at the monitor and press E: the camera eases in
/// to face the screen, the cursor is freed, and you click emails directly on the monitor.
/// Emails, timing and scoring come from QuizManager - this only displays them (IMessagePresenter).
///
/// Setup: put this on an UNSCALED parent object that contains the monitor model and the screen surface
/// (a thin quad/cube covering the display area, with a collider). Assign Screen Surface; View Point is
/// created automatically in front of the screen if left empty.
/// </summary>
[DefaultExecutionOrder(-90)]
public partial class ComputerTerminal : MonoBehaviour, IMessagePresenter, IInvestigationDock, IRecheckPresenter, IMistakeStage, IHighlightable, ITutorialTargets
{
    private HintControl hintCtl;

    /// <summary>Screen areas the Level 1 guide can frame on this computer (message pane, HINT, verdict buttons, feedback).</summary>
    public bool TryGetTutorialRect(TutorialFocus focus, out Rect rect)
    {
        rect = default;
        if (shown == null || pane == null || !pane.gameObject.activeInHierarchy) return false;
        switch (focus)
        {
            case TutorialFocus.Message:
                return MessageInvestigation.ScreenRect(pane, out rect);
            case TutorialFocus.Hint:
                return hintCtl != null && hintCtl.Button.gameObject.activeInHierarchy &&
                       MessageInvestigation.ScreenRect((RectTransform)hintCtl.Button.transform, out rect);
            case TutorialFocus.Answers:
                if (!scamButton.gameObject.activeInHierarchy || !MessageInvestigation.ScreenRect((RectTransform)scamButton.transform, out var a)
                    || !MessageInvestigation.ScreenRect((RectTransform)legitButton.transform, out var b)) return false;
                rect = Rect.MinMaxRect(Mathf.Min(a.xMin, b.xMin), Mathf.Min(a.yMin, b.yMin), Mathf.Max(a.xMax, b.xMax), Mathf.Max(a.yMax, b.yMax));
                return true;
            case TutorialFocus.Feedback:
                return feedbackBox.gameObject.activeInHierarchy && MessageInvestigation.ScreenRect(feedbackBox, out rect);
        }
        return false;
    }
    [Header("Screen")]
    [Tooltip("The monitor model (with Screen Submesh set) or a thin object covering the display area.")]
    [SerializeField] private Transform screenSurface;
    [Tooltip("Index of the monitor mesh's screen sub-mesh (computerScreen.fbx: 1). -1 = use the object's thin box instead.")]
    [SerializeField] private int screenSubmesh = -1;
    [Tooltip("Where the camera moves while using the computer. Auto-created if empty.")]
    [SerializeField] private Transform viewPoint;
    [Tooltip("Optional: which side the screen faces. Defaults to the side facing the View Point.")]
    [SerializeField] private Transform frontHint;
    [SerializeField] private float canvasWidth = 1280f;
    [SerializeField] private float surfaceOffset = 0.004f;
    [Tooltip("How much of the vertical view the screen fills when the View Point is auto-placed.")]
    [SerializeField, Range(0.5f, 0.95f)] private float viewFill = 0.86f;

    [Header("Interaction")]
    [SerializeField] private string displayName = "Use computer";
    [Tooltip("Optional workstation id (e.g. MAC-07). Messages with this Station Id open only here; messages without one open at any computer.")]
    [SerializeField] private string stationId = "";
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private Key useKey = Key.E;
    [SerializeField] private float cameraMoveTime = 0.45f;
    [Tooltip("Off for a computer that shows no emails or web pages (an InvestigationStation runs it instead).")]
    [SerializeField] private bool servesMessages = true;

    [Header("References (auto-found if empty)")]
    [SerializeField] private QuizManager quiz;

    public event Action<MessageVerdict> AnswerChosen;
    public event Action ContinueClicked;

    public bool InUse { get; private set; }
    public string StationId => stationId;

    /// <summary>True if this computer shows the message: unassigned messages go to every computer, assigned ones only to their station.</summary>
    public bool Serves(ScamMessage m) => m != null && servesMessages && (string.IsNullOrEmpty(m.stationId) || m.stationId == stationId);

    /// <summary>A message waits on (or is open at) this computer, so pressing E here should open the inbox.</summary>
    public bool HasMessageWaiting => quiz != null && (ShowsHere(quiz.PendingMessage) || ShowsHere(quiz.OpenMessage));

    /// <summary>This computer lists emails and web pages at all.</summary>
    public bool ServesMessages => servesMessages;

    /// <summary>The camera has finished moving onto the screen.</summary>
    public bool AtScreen => InUse && camAtScreen;
    bool interactiveSession = true;

    RectTransform inboxColumn, paneRoot, hintSpot;

    public MistakeKind Kind => MistakeKind.Computer;

    /// <summary>What takes part in a wrong answer: the open message, or the case question that covers it.</summary>
    public RectTransform Evidence =>
        !InUse ? null : questionView != null && questionView.IsOpen ? questionView.Evidence : pane.gameObject.activeInHierarchy ? paneRoot : null;

    /// <summary>ShowFeedback folds the message away to make room; the wrong-answer event needs it back.</summary>
    public void ShowEvidence()
    {
        if (questionView != null && questionView.IsOpen) return;
        feedbackBox.gameObject.SetActive(false);
        SetDetailsView(false);
    }

    public RectTransform FeedbackCard => questionView != null && questionView.IsOpen ? questionView.FeedbackBox : feedbackBox;

    /// <summary>The monitor glows when the player can use this computer (the terminal object itself may only hold collider boxes).</summary>
    public Transform HighlightRoot => screenSurface != null ? screenSurface : transform;

    /// <summary>While a message is open, the investigation UI sits over the inbox column (not needed while reading).</summary>
    public bool TryGetDockArea(out Rect area)
    {
        area = default;
        return InUse && inboxColumn != null && inboxColumn.gameObject.activeInHierarchy && MessageInvestigation.ScreenRect(inboxColumn, out area);
    }

    /// <summary>The "click the highlighted details" hint goes in the title bar above the email, clear of the inbox rows.</summary>
    public bool TryGetHintArea(out Rect area)
    {
        area = default;
        return InUse && hintSpot != null && MessageInvestigation.ScreenRect(hintSpot, out area);
    }

    // Camera / player
    private Camera cam;
    private Transform player;
    private FloatingHand hands;
    private LevelHUD hud;
    private Vector3 camLocalPos;
    private Quaternion camLocalRot;
    private float camFov;
    private Coroutine camRoutine;
    private bool camAtScreen;

    // Screen UI
    private Canvas canvas;
    /// <summary>The world-space canvas fitted on the monitor (a scene-root object; built in Awake).</summary>
    public Canvas ScreenCanvas => canvas;
    private GraphicRaycaster raycaster;
    private RectTransform inboxList, pane, emptyPane, decisionBar, feedbackBox, reviewBox;
    private TMP_Text unreadText, clockText, toastText, paneSubject, paneFrom, paneMeta, paneBody, paneLink;
    private TMP_Text timerText, worthText, verdictText, pointsText, answerText, explanationText, scoreText;
    private TMP_Text reviewVerdict, reviewExplanation;
    private Button scamButton, legitButton, backButton, exitButton, detailsToggle;
    private EvidenceCiteRow citeRow;
    private TMP_Text paneDetails, question;
    private GameObject paneDivider;
    private RectTransform browserBar;   // web pages only: window buttons and the address bar
    private TMP_Text browserAddress;
    private bool showingDetails;
    private GameObject toast;

    private ScamMessage shown;         // message in the reading pane
    private int clockMinute = -1;
    private bool answering;

    // ---------- Unity ----------

    void Awake()
    {
        if (quiz == null) quiz = FindFirstObjectByType<QuizManager>();
        if (screenSurface == null)
        {
            Debug.LogError($"{name}: ComputerTerminal needs a Screen Surface.", this);
            enabled = false;
            return;
        }
        BuildScreen();
    }

    void OnEnable()
    {
        if (quiz != null) quiz.StateChanged += Refresh;
    }

    void OnDisable()
    {
        if (quiz != null) quiz.StateChanged -= Refresh;
        InteractionPrompt.Clear(this);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
    }

    void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    void Start()
    {
        cam = Camera.main;
        GameObject p = null;
        try { p = GameObject.FindWithTag("Player"); } catch { /* tag may not exist */ }
        player = p != null ? p.transform : (cam != null ? cam.transform.root : null);
        hands = cam != null ? cam.GetComponent<FloatingHand>() : null;
        if (canvas != null) canvas.worldCamera = cam;
        Refresh();
    }

    void Update()
    {
        // The clock shows minutes: format it only when the minute changes (not a new string every frame).
        var now = DateTime.Now;
        int minute = now.Hour * 60 + now.Minute;
        if (minute != clockMinute)
        {
            clockMinute = minute;
            clockText.text = now.ToString("h:mm tt");
        }
        if (InUse || cam == null) return;

        bool focused = !InteractionGate.UIOpen && !PauseMenu.IsPaused && IsLookedAt();
        if (!focused)
        {
            InteractionPrompt.Clear(this);
            return;
        }

        bool newMail = quiz != null && ShowsHere(quiz.PendingMessage);
        string secondary = SittableChair.PlayerSeated ? "Space: stand up" : null;
        InteractionPrompt.Set(this, InteractionPrompt.KeyName(useKey), newMail ? PromptFor(quiz.PendingMessage) : displayName, priority: 4, secondary: secondary);

        var kb = Keyboard.current;
        if (kb != null && kb[useKey].wasPressedThisFrame && !InteractionGate.InteractBlocked)
        {
            InteractionGate.ConsumeInteract();
            Enter();
        }
    }

    void LateUpdate()
    {
        // Hold the camera on the screen while in use (nothing else should move it, but be safe).
        if (InUse && camAtScreen && cam != null)
            cam.transform.SetPositionAndRotation(viewPoint.position, viewPoint.rotation);
    }

    bool IsLookedAt()
    {
        // First thing in the way decides (player's own collider skipped); shared, allocation-free ray - see LookRaycast.
        return LookRaycast.TryGetFirstHit(cam, player, interactDistance, out RaycastHit hit) && hit.transform.IsChildOf(transform);
    }

    // ---------- Enter / exit ----------

    public void Enter() => Enter(true);

    /// <summary>
    /// Sits the camera in front of the screen. <paramref name="interactive"/> false: only the camera moves (no clicks on
    /// the monitor, no Esc to leave); whoever called it shows its own panel and calls <see cref="Exit"/> when done.
    /// </summary>
    public void Enter(bool interactive)
    {
        if (InUse || cam == null) return;
        InUse = true;
        interactiveSession = interactive;
        InteractionPrompt.Clear(this);
        InteractionGate.Acquire(this);
        if (interactive) InteractionGate.PushEscapeHandler(this, OnEscape);

        camLocalPos = cam.transform.localPosition;
        camLocalRot = cam.transform.localRotation;
        camFov = cam.fieldOfView;
        if (hands != null) hands.SetHandsVisible(false);
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);   // nothing should cover the monitor

        raycaster.enabled = false;   // clicks count once the camera has reached the screen (MoveCamera)
        GoHome();
        if (camRoutine != null) StopCoroutine(camRoutine);
        camRoutine = StartCoroutine(MoveCamera(true));
    }

    public void Exit()
    {
        if (!InUse) return;
        if (answering) return;                       // finish the open email first (button is disabled too)
        if (quiz != null && quiz.OpenPresenter == (IMessagePresenter)this)
            ContinueClicked?.Invoke();               // closing during feedback counts as "back to inbox"

        raycaster.enabled = false;
        InteractionGate.RemoveEscapeHandler(this);
        if (camRoutine != null) StopCoroutine(camRoutine);
        camRoutine = StartCoroutine(MoveCamera(false));
    }

    bool OnEscape()
    {
        if (!InUse || PauseMenu.IsPaused || answering) return false;   // answering: let the pause menu open instead
        Exit();
        return true;
    }

    IEnumerator MoveCamera(bool toScreen)
    {
        camAtScreen = false;
        Transform t = cam.transform;
        Vector3 p0 = t.position;
        Quaternion r0 = t.rotation;
        float f0 = cam.fieldOfView;
        float targetFov = toScreen ? 60f : camFov;

        for (float k = 0f; k < 1f; k += Time.unscaledDeltaTime / Mathf.Max(0.01f, cameraMoveTime))
        {
            float s = Mathf.SmoothStep(0f, 1f, k);
            Vector3 pEnd = toScreen ? viewPoint.position : t.parent.TransformPoint(camLocalPos);
            Quaternion rEnd = toScreen ? viewPoint.rotation : t.parent.rotation * camLocalRot;
            t.SetPositionAndRotation(Vector3.Lerp(p0, pEnd, s), Quaternion.Slerp(r0, rEnd, s));
            cam.fieldOfView = Mathf.Lerp(f0, targetFov, s);
            yield return null;
        }

        if (toScreen)
        {
            camAtScreen = true;
            raycaster.enabled = interactiveSession;
            t.SetPositionAndRotation(viewPoint.position, viewPoint.rotation);
            cam.fieldOfView = targetFov;
        }
        else
        {
            t.localPosition = camLocalPos;
            t.localRotation = camLocalRot;
            cam.fieldOfView = camFov;
            if (hands != null) hands.SetHandsVisible(true);
            if (hud != null) hud.SetVisible(true);
            InUse = false;
            InteractionGate.Release(this);
            Refresh();
        }
        camRoutine = null;
    }

    // ---------- IMessagePresenter (driven by QuizManager) ----------

    public void ShowMessage(ScamMessage msg)
    {
        answering = true;
        shown = msg;
        if (msg.HasChoices)
        {
            ShowQuestion(msg);
            SetTimer(0f, quiz.Scoring.HasTimePressure ? quiz.Scoring.ReadingAllowance(msg) : 0f, quiz.Scoring.PointsFor(msg, true, 0f));
            return;
        }
        questionView.Close();
        atHome = false;
        // 2026-12-17: a follow-up re-check reopens the message while the desktop may still be up; hide it, or the
        // desktop covers the message and its verdict buttons.
        if (home != null) home.gameObject.SetActive(false);
        app = ComputerApps.For(msg);
        ShowPane(msg);
        decisionBar.gameObject.SetActive(true);
        feedbackBox.gameObject.SetActive(false);
        reviewBox.gameObject.SetActive(false);
        UIKit.SetInteractable(scamButton, true);
        UIKit.SetInteractable(legitButton, true);
        UIKit.SetInteractable(exitButton, false);
        hintCtl.Show(msg);
        if (citeRow != null) citeRow.Show(msg);
        SetTimer(0f, quiz != null && quiz.Scoring.HasTimePressure ? quiz.Scoring.ReadingAllowance(msg) : 0f,
                 quiz != null ? quiz.Scoring.PointsFor(msg, true, 0f) : 0);
    }

    public void SetTimer(float seconds, float allowance, int pointsIfCorrect)
    {
        timerText.text = allowance <= 0f ? $"No time pressure  ·  <b>{ScoringSystem.Clock(seconds)}</b>"
                       : seconds <= allowance ? $"Reading time left  <b>{ScoringSystem.Clock(allowance - seconds)}</b>"
                       : $"<color={UIKit.HexWarning}>Overtime  <b>+{ScoringSystem.Clock(seconds - allowance)}</b></color>";
        worthText.text = $"Correct now: <color={UIKit.HexAccent}><b>{pointsIfCorrect} pts</b></color>";
        questionView.SetTimer(timerText.text, worthText.text);
    }

    public void ShowFeedback(ScoringSystem.AnswerResult r, int score, int maxScore, int reviewed, int total)
    {
        answering = false;
        string done = reviewed >= total ? "Finish case" : HasDesktop ? "Back to desktop" : "Back to inbox";
        if (r.IsChoice)
        {
            UIKit.SetInteractable(exitButton, true);
            questionView.ShowResult(r, quiz.ChoiceOrder(r.message), $"Score {score} / {maxScore}  ·  Answered {reviewed}/{total}", done);
            return;
        }
        SetDetailsView(false);   // the feedback needs the room; the toggle lives in the hidden decision bar
        // Keep the subject and sender for context; fold the body away so the explanation and clues fit
        // (opening any email again shows it in full - ShowPane resets the view).
        paneBody.gameObject.SetActive(false);
        paneLink.gameObject.SetActive(false);
        paneMeta.gameObject.SetActive(false);
        if (paneDivider != null) paneDivider.SetActive(false);
        decisionBar.gameObject.SetActive(false);
        feedbackBox.gameObject.SetActive(true);
        UIKit.SetInteractable(exitButton, true);

        string word = UIKit.VerdictWord(r.message.correctVerdict);
        string hex = r.message.correctVerdict == MessageVerdict.Scam ? UIKit.HexDanger : UIKit.HexSafe;
        if (r.isCorrect)
        {
            verdictText.text = $"<color={UIKit.HexSafe}>✓  CORRECT</color>";
            answerText.text = $"This {MessageChannels.Noun(r.message.channel)} is <color={hex}><b>{word}</b></color>.";
        }
        else
        {
            verdictText.text = $"<color={UIKit.HexWarning}>×  INCORRECT</color>";
            answerText.text = $"You chose {UIKit.VerdictWord(r.chosen)}. This {MessageChannels.Noun(r.message.channel)} is <color={hex}><b>{word}</b></color>.";
        }
        pointsText.text = $"{ScoringSystem.PointsSummary(r)}   ·   answered in {ScoringSystem.Clock(r.seconds)}";
        // Right: the short takeaway. Wrong: the explanation. + missed evidence.
        explanationText.text = r.Takeaway + MessageInvestigation.FeedbackFor(r.message)
                               + EvidenceCitations.Resolve(r.message);
        scoreText.text = $"Score {score} / {maxScore}  ·  Reviewed {reviewed}/{total}";
        UIKit.SetLabel(backButton, done);
        UIKit.SetInteractable(backButton, true);
    }

    public void Hide()
    {
        answering = false;
        shown = null;
        questionView.Close();
        ShowEmptyPane();
        atHome = true;   // Level 1 has no desktop and stays on its inbox
        Refresh();
    }

    /// <summary>Follow-up re-check: the verdict buttons wait for the checklist; the status replaces the timer.</summary>
    public void SetRecheck(bool answersEnabled, string status)
    {
        UIKit.SetInteractable(scamButton, answersEnabled);
        UIKit.SetInteractable(legitButton, answersEnabled);
        string noun = shown != null ? MessageChannels.Noun(shown.channel) : "email";
        question.text = answersEnabled ? $"Checks done - is this {noun} a scam or legitimate?" : "Re-check the evidence first";
        timerText.text = status;
        worthText.text = "";
    }

    void Choose(MessageVerdict v)
    {
        if (!answering || !scamButton.interactable) return;
        UIKit.SetInteractable(scamButton, false);   // one answer only
        UIKit.SetInteractable(legitButton, false);
        AnswerChosen?.Invoke(v);
    }

    void BackToInbox()
    {
        if (!backButton.interactable) return;
        UIKit.SetInteractable(backButton, false);
        ContinueClicked?.Invoke();
    }

    // ---------- Inbox ----------

    void Refresh()
    {
        if (canvas == null || quiz == null || quiz.Level == null) return;

        var level = quiz.Level;
        ScamMessage open = quiz.OpenMessage;
        ScamMessage pending = quiz.PendingMessage;
        int unread = 0;

        // Newest first: the waiting/open email, then answered ones (latest first), then older inbox mail.
        var list = new List<ScamMessage>();
        // Only this station's mail (or unassigned mail): a message flagged on another workstation never shows here.
        if (ShowsHere(open)) list.Add(open);
        if (ShowsHere(pending)) { list.Add(pending); unread++; }
        for (int i = level.messages.Count - 1; i >= 0; i--)
        {
            var m = level.messages[i];
            bool here = MessageChannels.OnComputer(m.channel) || (HasDesktop && ComputerApps.For(m) != ComputerApp.None);
            if (here && Serves(m) && quiz.Scoring.HasAnswered(m.id) && m != open) list.Add(m);
        }
        if (HasDesktop) list.RemoveAll(m => ComputerApps.For(m) != app);   // each app lists its own; Level 1 keeps one inbox
        // Rows are reused: only a row whose state changed (new -> open -> answered) is rebuilt. Rebuilding the
        // whole inbox on every message event created dozens of UI objects and text buffers at once (a hitch).
        usedRows.Clear();
        int sibling = 0;
        foreach (var m in list) PlaceRow(m, m == pending, m == open, false, sibling++);
        if (level.inboxExtras != null && (!HasDesktop || app == ComputerApp.Email))
            foreach (var m in level.inboxExtras) PlaceRow(m, false, false, true, sibling++);
        staleRows.Clear();
        foreach (var kv in rowCache) if (!usedRows.Contains(kv.Key)) staleRows.Add(kv.Key);
        foreach (var m in staleRows) { DestroyRow(rowCache[m].go); rowCache.Remove(m); }

        bool newHere = unread > 0 && (!HasDesktop || ComputerApps.For(pending) == app);
        unreadText.text = newHere ? $"{unread} new" : HasDesktop ? "" : "No new mail";
        toast.SetActive(!InUse && unread > 0);
        if (unread > 0) toastText.text = pending.HasChoices ? $"New {ComputerApps.Item(ComputerApps.For(pending))} to check" : pending.channel == MessageChannel.Website ? $"Web page to review: {pending.sender}" : $"New email from {pending.sender}";
        RefreshApps(pending);
    }

    struct RowEntry { public GameObject go; public int state; }
    private readonly Dictionary<ScamMessage, RowEntry> rowCache = new Dictionary<ScamMessage, RowEntry>();
    private readonly HashSet<ScamMessage> usedRows = new HashSet<ScamMessage>();
    private readonly List<ScamMessage> staleRows = new List<ScamMessage>();

    /// <summary>Shows the row for a message at the given position, reusing it if its state hasn't changed.</summary>
    void PlaceRow(ScamMessage m, bool isNew, bool isOpen, bool isOld, int sibling)
    {
        int state = isOpen ? 1 : isNew ? 2 : isOld ? 3 : (FindResult(m).isCorrect ? 4 : 5);
        if (!rowCache.TryGetValue(m, out var entry) || entry.go == null || entry.state != state)
        {
            if (entry.go != null) DestroyRow(entry.go);
            entry = new RowEntry { go = MakeRow(m, isNew, isOpen, isOld), state = state };
            rowCache[m] = entry;
        }
        entry.go.transform.SetSiblingIndex(sibling);
        usedRows.Add(m);
    }

    static void DestroyRow(GameObject go)
    {
        go.SetActive(false);   // leaves the layout immediately; the object itself is destroyed at the end of the frame
        Destroy(go);
    }

    /// <summary>The inbox preview shows about 45 characters before "…"; passing the whole body only made the text bigger to process.</summary>
    static string PreviewText(string body)
    {
        if (string.IsNullOrEmpty(body)) return body;
        body = body.Replace("<b>", "").Replace("</b>", "");   // a tag cut in half would show as text
        return body.Length <= 100 ? body : body.Substring(0, 100);
    }

    GameObject MakeRow(ScamMessage m, bool isNew, bool isOpen, bool isOld)
    {
        var row = UIKit.Rect("Row_" + m.id, inboxList);
        var bg = UIKit.AddImage(row, isOpen ? UIKit.PanelRaised : new Color(1, 1, 1, 0.03f), rounded: true);
        UIKit.Size(row, -1, 108);
        var btn = row.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        var colors = btn.colors;
        colors.highlightedColor = new Color(1.6f, 1.6f, 1.8f, 1f);
        colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(() => Select(m));

        if (isNew || isOpen)
        {
            var dot = UIKit.Rect("Unread", row);
            UIKit.Place(dot, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(12, 12));
            UIKit.AddImage(dot, UIKit.Accent, UIKit.CircleSprite).raycastTarget = false;
        }

        var sender = UIKit.Text(row, "Sender", m.HasChoices ? QuestionScenes.Title(QuestionScenes.For(m).Kind) : m.sender, 24, UIKit.TextPrimary, bold: isNew || isOpen);
        sender.textWrappingMode = TextWrappingModes.NoWrap;
        sender.overflowMode = TextOverflowModes.Ellipsis;
        UIKit.Place(sender.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -12), new Vector2(330, 32));

        var subject = UIKit.Text(row, "Subject", m.HasChoices ? "Case question" : m.subject, 21, isNew ? UIKit.TextPrimary : UIKit.TextSecondary, bold: isNew);
        subject.textWrappingMode = TextWrappingModes.NoWrap;
        subject.overflowMode = TextOverflowModes.Ellipsis;
        bool answered = !isNew && !isOpen && !isOld;   // leaves room for the "you were right" line
        UIKit.Place(subject.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -44), new Vector2(answered ? 270 : 440, 28));

        var preview = UIKit.Text(row, "Preview", PreviewText(m.body), 19, UIKit.TextSecondary);
        preview.textWrappingMode = TextWrappingModes.NoWrap;
        preview.overflowMode = TextOverflowModes.Ellipsis;
        UIKit.Place(preview.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -74), new Vector2(440, 26));

        // Status tag (always a word, never colour alone)
        string tag; Color tagBg, tagFg = UIKit.Background;
        if (isOpen) { tag = "OPEN"; tagBg = UIKit.Accent; }
        else if (isNew) { tag = "NEW"; tagBg = UIKit.Accent; }
        else if (isOld) { tag = "OLD"; tagBg = UIKit.Border; tagFg = UIKit.TextPrimary; }
        else
        {
            // Tag = the real verdict; the line under it = how the player did (kept separate so
            // "SCAM" can never be misread as "not scam").
            bool scam = m.correctVerdict == MessageVerdict.Scam;
            tag = scam ? "SCAM" : "LEGIT";
            tagBg = scam ? UIKit.DangerButton : UIKit.SafeButton;
            tagFg = Color.white;
            if (m.HasChoices) { tag = "DONE"; tagBg = UIKit.Border; }   // a question has an answer, not a verdict
            bool right = FindResult(m).isCorrect;
            bool recovered = !right && quiz != null && quiz.Scoring.WasRecovered(m.id);
            var you = UIKit.Text(row, "YourAnswer", right ? $"<color={UIKit.HexSafe}>✓ you were right</color>"
                                                  : recovered ? $"<color={UIKit.HexAccent}>✓ corrected later</color>"
                                                          : $"<color={UIKit.HexWarning}>× you missed it</color>",
                                 17, UIKit.TextSecondary, TextAlignmentOptions.TopRight, bold: true);
            you.textWrappingMode = TextWrappingModes.NoWrap;
            UIKit.Place(you.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -48), new Vector2(170, 24));
        }
        var badge = UIKit.Badge(row, tag, tagBg, tagFg, 17);
        var brt = (RectTransform)badge.transform.parent;
        UIKit.Place(brt, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-12, -14), new Vector2(110, 30));
        brt.GetComponent<HorizontalLayoutGroup>().enabled = false;

        return row.gameObject;
    }

    void Select(ScamMessage m)
    {
        if (answering) return;                                   // the open email must be answered first
        if (quiz != null && quiz.PendingMessage == m && Serves(m))
        {
            quiz.OpenPending(this);                              // QuizManager calls ShowMessage and starts the timer
            return;
        }
        if (quiz != null && quiz.OpenPresenter == (IMessagePresenter)this) return;   // feedback showing

        if (m.HasChoices) { ReviewQuestion(m); return; }

        // Read-only view of an answered or old email
        shown = m;
        ShowPane(m);
        decisionBar.gameObject.SetActive(false);
        feedbackBox.gameObject.SetActive(false);
        reviewBox.gameObject.SetActive(true);

        if (quiz.Level.inboxExtras != null && quiz.Level.inboxExtras.Contains(m))
        {
            reviewVerdict.text = $"<color={UIKit.HexSecondary}>Older email · not part of this case</color>";
            reviewExplanation.text = "";
        }
        else
        {
            var r = FindResult(m);
            string word = UIKit.VerdictWord(m.correctVerdict);
            string hex = m.correctVerdict == MessageVerdict.Scam ? UIKit.HexDanger : UIKit.HexSafe;
            reviewVerdict.text = (r.isCorrect ? $"<color={UIKit.HexSafe}>✓ You answered correctly</color>"
                                              : $"<color={UIKit.HexWarning}>× You answered {UIKit.VerdictWord(r.chosen)}</color>")
                                 + $"  ·  This {MessageChannels.Noun(m.channel)} is <color={hex}><b>{word}</b></color>";
            reviewExplanation.text = m.explanation;
        }
    }

    ScoringSystem.AnswerResult FindResult(ScamMessage m)
    {
        if (quiz != null)
            foreach (var r in quiz.Scoring.Results)
                if (r.message != null && r.message.id == m.id) return r;
        return default;
    }

    void ShowPane(ScamMessage m)
    {
        emptyPane.gameObject.SetActive(false);
        pane.gameObject.SetActive(true);
        // Bind/Mark: inspectable details become clickable while the message is investigated (plain text otherwise).
        MessageInvestigation.Bind(paneSubject, () => string.IsNullOrEmpty(m.subject) ? "(no subject)" : MessageInvestigation.Mark(m, InspectField.Subject, m.subject));
        bool site = m.channel == MessageChannel.Website;
        // <noparse> shows the angle brackets literally (TMP does not decode &lt; / &gt;).
        MessageInvestigation.Bind(paneFrom, () => site
            ? $"Site: <b>{MessageInvestigation.Mark(m, InspectField.Sender, m.sender)}</b>" + (string.IsNullOrEmpty(m.senderDetail) ? "" : $"  <color={UIKit.HexSecondary}>{MessageInvestigation.Mark(m, InspectField.SenderDetail, m.senderDetail)}</color>")
            : $"From: <b>{MessageInvestigation.Mark(m, InspectField.Sender, m.sender)}</b>" + (string.IsNullOrEmpty(m.senderDetail) ? "" : $"  <color={UIKit.HexSecondary}><noparse><</noparse>{MessageInvestigation.Mark(m, InspectField.SenderDetail, m.senderDetail)}<noparse>></noparse></color>"));
        paneMeta.text = site ? "Captured page (training copy - nothing here is live)   ·   Today" : "To: me   ·   Today";
        MessageInvestigation.Bind(paneBody, () => MessageInvestigation.Mark(m, InspectField.Body, m.body));
        question.text = $"Is this {MessageChannels.Noun(m.channel)} a scam or legitimate?";
        bool hasLink = !string.IsNullOrEmpty(m.link);
        MessageInvestigation.Bind(paneLink, () => hasLink ? $"Link in email: <u>{MessageInvestigation.Mark(m, InspectField.Link, m.link)}</u>" : "");
        // A page without a recorded address shows where it was seen instead, so nothing is made up.
        MessageInvestigation.Bind(browserAddress, () => !site ? "" : hasLink ? MessageInvestigation.Mark(m, InspectField.Link, m.link)
            : $"<b>{MessageInvestigation.Mark(m, InspectField.Sender, m.sender)}</b>" + (string.IsNullOrEmpty(m.senderDetail) ? "" : $"  ·  {MessageInvestigation.Mark(m, InspectField.SenderDetail, m.senderDetail)}"));

        string details = UIKit.MessageDetailsText(m, quiz != null && quiz.Level != null ? quiz.Level.caseNotes : null);
        paneDetails.text = details;
        detailsToggle.gameObject.SetActive(!string.IsNullOrEmpty(details));
        SetDetailsView(false);   // every email opens on the message itself
    }

    void SetDetailsView(bool details)
    {
        showingDetails = details;
        paneDetails.gameObject.SetActive(details);
        paneBody.gameObject.SetActive(!details);
        // The details already list the sender, so the header lines make room for them.
        bool site = shown != null && shown.channel == MessageChannel.Website, link = shown != null && !string.IsNullOrEmpty(shown.link);
        browserBar.gameObject.SetActive(site && !details);
        paneFrom.gameObject.SetActive(!details && (!site || link));   // otherwise the address bar already says it
        paneMeta.gameObject.SetActive(!details);
        if (paneDivider != null) paneDivider.SetActive(!details);
        paneLink.gameObject.SetActive(!details && link && !site);
        UIKit.SetLabel(detailsToggle, details ? "MESSAGE" : "DETAILS");
    }

    void ShowEmptyPane()
    {
        pane.gameObject.SetActive(false);
        emptyPane.gameObject.SetActive(true);
        UIKit.SetInteractable(exitButton, true);
    }

    // ---------- Screen geometry & build ----------

    /// <summary>
    /// Finds the display rectangle in world space: from the monitor's screen sub-mesh (exact, follows any
    /// tilt) or from a thin box's mesh bounds. Returns the corner points and the face normal.
    /// </summary>
    void GetScreenPoints(List<Vector3> points, out Vector3 normal, out float thickness)
    {
        var mf = screenSurface.GetComponent<MeshFilter>();
        var mesh = mf != null ? mf.sharedMesh : null;
        thickness = 0f;

        if (mesh != null && screenSubmesh >= 0 && !mesh.isReadable)
            Debug.LogWarning($"{name}: enable Read/Write on '{mesh.name}' (model import settings) so the screen can be fitted exactly. Using the mesh bounds instead.", this);

        if (mesh != null && mesh.isReadable && screenSubmesh >= 0 && screenSubmesh < mesh.subMeshCount)
        {
            var v = mesh.vertices;
            var tris = mesh.GetTriangles(screenSubmesh);
            foreach (var i in tris) points.Add(screenSurface.TransformPoint(v[i]));
            normal = Vector3.Cross(points[1] - points[0], points[2] - points[0]).normalized;
            return;
        }

        Bounds lb = mesh != null ? mesh.bounds : new Bounds(Vector3.zero, Vector3.one);
        Vector3[] axes = { screenSurface.right, screenSurface.up, screenSurface.forward };
        Vector3 ls = screenSurface.lossyScale;
        float[] ext = { Mathf.Abs(lb.size.x * ls.x), Mathf.Abs(lb.size.y * ls.y), Mathf.Abs(lb.size.z * ls.z) };
        int thin = 0;
        for (int i = 1; i < 3; i++) if (ext[i] < ext[thin]) thin = i;
        normal = axes[thin];
        thickness = ext[thin];
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                    points.Add(screenSurface.TransformPoint(lb.center + Vector3.Scale(lb.extents, new Vector3(x, y, z))));
    }

    void BuildScreen()
    {
        var pts = new List<Vector3>();
        GetScreenPoints(pts, out Vector3 normal, out float thickness);
        Vector3 avg = Vector3.zero;
        foreach (var p in pts) avg += p;
        avg /= pts.Count;

        // Front = side facing the hint / view point / the nearest chair.
        Vector3 toFront = frontHint != null ? frontHint.position - avg :
                          viewPoint != null ? viewPoint.position - avg : GuessFront(avg);
        if (Vector3.Dot(normal, toFront) < 0f) normal = -normal;

        // In-plane axes: "up" follows the screen's tilt, "right" completes the frame.
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal).normalized;
        Vector3 right = Vector3.Cross(up, normal).normalized;
        float minR = float.MaxValue, maxR = float.MinValue, minU = float.MaxValue, maxU = float.MinValue;
        foreach (var p in pts)
        {
            float r = Vector3.Dot(p - avg, right), u = Vector3.Dot(p - avg, up);
            minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
            minU = Mathf.Min(minU, u); maxU = Mathf.Max(maxU, u);
        }
        float w = maxR - minR, h = maxU - minU;
        Vector3 centre = avg + right * (minR + maxR) * 0.5f + up * (minU + maxU) * 0.5f;

        // Canvas (scene root: monitors can have zero/odd scale on their thin axis)
        var go = new GameObject(name + " Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.layer = gameObject.layer;
        canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.dynamicPixelsPerUnit = 2f;
        raycaster = go.GetComponent<GraphicRaycaster>();
        raycaster.enabled = false;

        var rt = (RectTransform)go.transform;
        float canvasHeight = Mathf.Round(canvasWidth * h / Mathf.Max(0.01f, w));
        rt.sizeDelta = new Vector2(canvasWidth, canvasHeight);
        rt.position = centre + normal * (thickness * 0.5f + surfaceOffset);
        rt.rotation = Quaternion.LookRotation(-normal, up);   // canvas front faces the viewer
        rt.localScale = Vector3.one * (w / canvasWidth);

        if (viewPoint == null)
        {
            var vp = new GameObject("ViewPoint").transform;
            vp.SetParent(transform, false);
            float vfov = 60f * Mathf.Deg2Rad;
            if (TouchMode.On) viewFill = 0.97f;   // a phone screen is small: let the monitor fill it
            float dist = (h * 0.5f) / Mathf.Tan(vfov * viewFill * 0.5f);
            dist = Mathf.Max(dist, (w * 0.5f) / Mathf.Tan(Mathf.Atan(Mathf.Tan(vfov * 0.5f) * 16f / 9f) * viewFill));
            vp.position = rt.position + normal * dist;
            vp.rotation = Quaternion.LookRotation(-normal, up);
            viewPoint = vp;
        }

        BuildDesktop(rt, canvasHeight);
    }

    Vector3 GuessFront(Vector3 centre)
    {
        float best = float.MaxValue;
        Vector3 dir = -transform.forward;
        foreach (var chair in FindObjectsByType<SittableChair>(FindObjectsSortMode.None))
        {
            if (chair.SeatPoint == null) continue;
            float d = Vector3.Distance(chair.SeatPoint.position, centre);
            if (d < best && d < 3f) { best = d; dir = chair.SeatPoint.position - centre; }
        }
        return dir;
    }

    /// <summary>
    /// Lets a long text take the space left in the reading pane and shrink its font to fit,
    /// instead of overlapping the answer buttons below it.
    /// </summary>
    internal static void FitToSpace(TMP_Text t, float minFont)
    {
        var le = t.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 60f;
        le.preferredHeight = 60f;
        le.flexibleHeight = 1f;
        t.enableAutoSizing = true;
        t.fontSizeMax = t.fontSize;
        t.fontSizeMin = minFont;
        t.overflowMode = TextOverflowModes.Ellipsis;
    }

    void BuildDesktop(RectTransform root, float height)
    {
        // Wallpaper
        var wall = UIKit.Rect("Desktop", root);
        UIKit.Stretch(wall);
        UIKit.AddImage(wall, UIKit.Background);
        var brand = UIKit.Text(wall, "Brand", "SCAM SENSE  ·  SECURE WORKSTATION", 18, new Color(1, 1, 1, 0.18f), TextAlignmentOptions.BottomLeft, bold: true);
        UIKit.Stretch(brand.rectTransform, 0);
        brand.margin = new Vector4(20, 0, 0, 64);
        brand.characterSpacing = 4f;

        // Taskbar
        var bar = UIKit.Rect("Taskbar", root);
        bar.anchorMin = new Vector2(0, 0); bar.anchorMax = new Vector2(1, 0); bar.pivot = new Vector2(0.5f, 0);
        bar.sizeDelta = new Vector2(0, 56); bar.anchoredPosition = Vector2.zero;
        UIKit.AddImage(bar, new Color32(0x07, 0x0C, 0x16, 255));
        var mailIcon = mailLabel = UIKit.Text(bar, "MailApp", "MAIL", 22, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true);
        UIKit.Stretch(mailIcon.rectTransform);
        mailIcon.margin = new Vector4(20, 0, 0, 0);
        clockText = UIKit.Text(bar, "Clock", "", 22, UIKit.TextSecondary, TextAlignmentOptions.Midline);
        UIKit.Stretch(clockText.rectTransform);
        exitButton = UIKit.Button(bar, TouchMode.Pick("Exit computer  [Esc]", "Exit computer"), Exit, UIKit.Secondary, 20);
        var ert = (RectTransform)exitButton.transform;
        UIKit.Place(ert, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-10, 0), new Vector2(300, 44));

        // Mail window
        var win = UIKit.Rect("MailWindow", root);
        win.anchorMin = Vector2.zero; win.anchorMax = Vector2.one;
        win.offsetMin = new Vector2(16, 70); win.offsetMax = new Vector2(-16, -16);
        UIKit.PanelImage(win, UIKit.Panel);

        var title = UIKit.Rect("TitleBar", win);
        title.anchorMin = new Vector2(0, 1); title.anchorMax = new Vector2(1, 1); title.pivot = new Vector2(0.5f, 1);
        title.sizeDelta = new Vector2(0, 54); title.anchoredPosition = Vector2.zero;
        var tt = windowTitle = UIKit.Text(title, "Title", "Inbox", 28, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true);
        UIKit.Stretch(tt.rectTransform); tt.margin = new Vector4(24, 0, 0, 0);
        unreadText = UIKit.Text(title, "Unread", "", 22, UIKit.Accent, TextAlignmentOptions.MidlineLeft, bold: true);
        UIKit.Stretch(unreadText.rectTransform); unreadText.margin = new Vector4(130, 0, 0, 0);

        hintSpot = UIKit.Rect("HintSpot", title);
        UIKit.Stretch(hintSpot);
        hintSpot.offsetMin = new Vector2(528, 0); hintSpot.offsetMax = new Vector2(-24, 0);   // same columns as the reading pane

        // Inbox column
        var listBg = UIKit.Rect("InboxColumn", win);
        inboxColumn = listBg;
        listBg.anchorMin = new Vector2(0, 0); listBg.anchorMax = new Vector2(0, 1); listBg.pivot = new Vector2(0, 0.5f);
        listBg.offsetMin = new Vector2(12, 12); listBg.offsetMax = new Vector2(12 + 500, -60);
        inboxList = UIKit.Rect("List", listBg);
        UIKit.Stretch(inboxList);
        var lv = UIKit.Vertical(inboxList, 0, 8);
        lv.childControlHeight = true;
        listBg.gameObject.AddComponent<RectMask2D>();

        // Reading pane
        paneRoot = UIKit.Rect("PaneRoot", win);
        paneRoot.anchorMin = new Vector2(0, 0); paneRoot.anchorMax = new Vector2(1, 1);
        paneRoot.offsetMin = new Vector2(528, 12); paneRoot.offsetMax = new Vector2(-12, -60);
        UIKit.AddImage(paneRoot, UIKit.PanelRaised, rounded: true);
        paneRoot.gameObject.AddComponent<RectMask2D>();

        emptyPane = UIKit.Rect("Empty", paneRoot);
        UIKit.Stretch(emptyPane);
        var et = emptyText = UIKit.Text(emptyPane, "Hint", "Select an email on the left to read it.", UIKit.SizeBody, UIKit.TextSecondary, TextAlignmentOptions.Center);
        UIKit.Stretch(et.rectTransform, 30);

        pane = UIKit.Rect("Pane", paneRoot);
        UIKit.Stretch(pane);
        var pv = UIKit.Vertical(pane, 26, 10);
        pv.padding.top = 22;

        browserBar = UIKit.Rect("BrowserBar", pane);
        browserAddress = UIKit.BrowserBar(browserBar, 21f);
        UIKit.Size(browserBar, -1, 50).flexibleHeight = 0f;
        browserBar.gameObject.SetActive(false);

        paneSubject = UIKit.Text(pane, "Subject", "", 32, UIKit.TextPrimary, bold: true);
        paneFrom = UIKit.Text(pane, "From", "", 23, UIKit.TextPrimary);
        paneMeta = UIKit.Text(pane, "Meta", "", 20, UIKit.TextSecondary);
        foreach (var t in new[] { paneSubject, paneFrom, paneMeta }) t.gameObject.AddComponent<LayoutKeepHeight>();   // a long subject wraps instead of overlapping the sender
        paneDivider = UIKit.Divider(pane).gameObject;
        paneBody = UIKit.Text(pane, "Body", "", 25, UIKit.TextPrimary);
        paneBody.lineSpacing = 10f;
        FitToSpace(paneBody, 17f);
        paneLink = UIKit.Text(pane, "Link", "", 22, UIKit.Link);
        paneLink.gameObject.AddComponent<LayoutKeepHeight>();
        paneDetails = UIKit.Text(pane, "Details", "", 21, UIKit.TextPrimary);
        paneDetails.lineSpacing = 4f;
        FitToSpace(paneDetails, 16f);
        paneDetails.gameObject.SetActive(false);

        // Decision bar
        decisionBar = UIKit.Rect("Decision", pane);
        UIKit.AddImage(decisionBar, new Color(0, 0, 0, 0.25f), rounded: true);
        UIKit.Vertical(decisionBar, 16, 10);
        var qRow = UIKit.Rect("QuestionRow", decisionBar);
        var qh = UIKit.Horizontal(qRow, 12, TextAnchor.MiddleLeft);
        qh.childForceExpandHeight = false;
        UIKit.Size(qRow, -1, 48);
        question = UIKit.Text(qRow, "Question", "Is this email a scam or legitimate?", 24, UIKit.TextPrimary, TextAlignmentOptions.MidlineLeft, bold: true);
        question.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        detailsToggle = UIKit.HudButton(qRow, "DETAILS", () => SetDetailsView(!showingDetails), UIKit.HudVariant.Secondary, 20);
        UIKit.Size(detailsToggle, 200, 46);
        // HINT (messages that have a hint - every curriculum question); hidden for messages without one.
        hintCtl = HintControl.Build(qRow, decisionBar, () => quiz != null ? quiz.Scoring : null, 46f, 20f, 170f);
        var timerRow = UIKit.Rect("TimerRow", decisionBar);
        UIKit.Horizontal(timerRow, 10).childForceExpandHeight = false;
        timerText = UIKit.Text(timerRow, "Timer", "", 21, UIKit.TextSecondary);
        worthText = UIKit.Text(timerRow, "Worth", "", 21, UIKit.TextSecondary, TextAlignmentOptions.TopRight);
        // "Cite your evidence" (rooms with an investigation; hidden for emails without a citation).
        citeRow = EvidenceCiteRow.Build(decisionBar, 18f, 42f);
        var btnRow = UIKit.Rect("Buttons", decisionBar);
        UIKit.Horizontal(btnRow, 14);
        UIKit.Size(btnRow, -1, 66);
        scamButton = UIKit.HudButton(btnRow, "×  SCAM", () => Choose(MessageVerdict.Scam), UIKit.HudVariant.Danger, 26);
        legitButton = UIKit.HudButton(btnRow, "✓  LEGITIMATE", () => Choose(MessageVerdict.Legitimate), UIKit.HudVariant.Safe, 26);

        // Feedback
        feedbackBox = UIKit.Rect("Feedback", pane);
        UIKit.AddImage(feedbackBox, new Color(0, 0, 0, 0.25f), rounded: true);
        UIKit.Vertical(feedbackBox, 16, 8);
        verdictText = UIKit.Text(feedbackBox, "Verdict", "", 30, UIKit.TextPrimary, bold: true);
        pointsText = UIKit.Text(feedbackBox, "Points", "", 21, UIKit.TextPrimary);
        answerText = UIKit.Text(feedbackBox, "Answer", "", 21, UIKit.TextPrimary);
        explanationText = UIKit.Text(feedbackBox, "Why", "", 21, UIKit.TextPrimary);
        FitToSpace(explanationText, 16f);   // the explanation + clue list takes the room left and shrinks to fit
        foreach (var t in new[] { verdictText, pointsText, answerText }) t.gameObject.AddComponent<LayoutKeepHeight>();
        // Score and the button share the bottom row to leave the explanation more room
        var footer = UIKit.Rect("Footer", feedbackBox);
        var fh = UIKit.Horizontal(footer, 14, TextAnchor.MiddleLeft);
        fh.childForceExpandWidth = false;
        UIKit.Size(footer, -1, 58).flexibleHeight = 0f;   // spare height goes to the explanation, not the button
        scoreText = UIKit.Text(footer, "Score", "", 19, UIKit.TextSecondary, TextAlignmentOptions.MidlineLeft);
        scoreText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        backButton = UIKit.HudButton(footer, "Back to inbox", BackToInbox, UIKit.HudVariant.Primary, 24);
        UIKit.Size(backButton, 240, 58);

        // Review (answered / old email)
        reviewBox = UIKit.Rect("Review", pane);
        UIKit.AddImage(reviewBox, new Color(0, 0, 0, 0.25f), rounded: true);
        UIKit.Vertical(reviewBox, 16, 8);
        reviewVerdict = UIKit.Text(reviewBox, "Verdict", "", 22, UIKit.TextPrimary, bold: true);
        reviewExplanation = UIKit.Text(reviewBox, "Why", "", 21, UIKit.TextSecondary);
        foreach (var t in new[] { reviewVerdict, reviewExplanation }) t.gameObject.AddComponent<LayoutKeepHeight>();

        // Boxes keep their natural height; only the body/details text grows into spare space.
        // The feedback box is the exception: the email body folds away while it shows, so it fills the pane.
        foreach (var box in new[] { decisionBar, feedbackBox, reviewBox })
            box.gameObject.AddComponent<LayoutElement>().flexibleHeight = box == feedbackBox ? 1f : 0f;

        pane.gameObject.SetActive(false);
        decisionBar.gameObject.SetActive(false);
        feedbackBox.gameObject.SetActive(false);
        reviewBox.gameObject.SetActive(false);

        BuildApps(root, win, bar);

        // "New email" toast visible on the monitor from across the room
        var tr = UIKit.Rect("NewMailToast", root);
        UIKit.Place(tr, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-20, 76), new Vector2(560, 110));
        UIKit.PanelImage(tr, UIKit.AccentDark);
        toastText = UIKit.Text(tr, "Text", "", 28, Color.white, TextAlignmentOptions.Center, bold: true);
        UIKit.Stretch(toastText.rectTransform, 12);
        toast = tr.gameObject;
        toast.SetActive(false);
    }
}
