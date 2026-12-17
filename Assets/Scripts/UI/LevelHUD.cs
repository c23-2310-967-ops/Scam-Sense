using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// In-game HUD: level name, objectives, case notes, messages reviewed, score,
/// incoming-message notifications (phone banner or desktop email toast), short info toasts and a crosshair.
/// Builds itself at runtime. QuizManager / GameManager drive it through the public methods.
/// (Interaction prompts are shown by InteractionPrompt.)
/// </summary>
public class LevelHUD : MonoBehaviour
{
    [SerializeField] private int sortingOrder = 10;
    [SerializeField] private bool showCrosshair = true;

    [Header("Task panel toggle")]
    [Tooltip("Hides / shows the objectives card for a clearer view. Only the UI changes; the camera FOV is untouched.")]
    [SerializeField] private Key toggleTasksKey = Key.Tab;
    [SerializeField] private float toggleAnimTime = 0.25f;

    /// <summary>Raised when the player clicks the notification (only possible while the cursor is free).</summary>
    public event System.Action NotificationClicked;

    /// <summary>True while the objectives card is shown.</summary>
    public bool TasksVisible => tasksVisible;

    // Remembered for the session, so the choice carries over from Level 1 to Level 2 and on replay.
    private static bool sessionTasksHidden;
    private bool tasksVisible = true;
    private RectTransform tasksCard, tasksReminder;
    private CanvasGroup tasksGroup, reminderGroup;
    private Vector2 tasksRest;
    private Coroutine tasksRoutine;

    private RectTransform root;
    private TMP_Text levelTitle, objectivesText, notesText, reviewedText, scoreText, caseStatusText, toastText, nextText;
    private GameObject nextBlock;
    private RectTransform phoneBanner, emailToast;
    private TutorialCoach coach;   // phone only
    private TMP_Text phoneApp, phoneSender, phonePreview, phoneHint, emailSender, emailSubject, emailHint, emailApp;
    private CanvasGroup phoneGroup, emailGroup, toastGroup;
    private Coroutine toastRoutine, bannerRoutine, nudgeRoutine;
    private Vector2 phoneRest, emailRest;

    private string[] objectives;
    private bool allReviewed;

    // Room search progress (rooms with an investigation)
    private GameObject searchBlock;
    private RectTransform searchFill;
    private TMP_Text searchHeader, searchText, objectivesHeader;
    private float searchTarget, searchShown, nextSearchPoll;
    private int passScore;

    void Awake()
    {
        Build();
        SetTasksVisible(!sessionTasksHidden, instant: true);
    }

    void Update()
    {
        UpdateSearch();
        var kb = Keyboard.current;
        // Not while paused, or while the whole HUD is hidden (briefing / results).
        if (kb == null || PauseMenu.IsPaused || !root.gameObject.activeInHierarchy) return;
        if (kb[toggleTasksKey].wasPressedThisFrame) SetTasksVisible(!tasksVisible);
    }

    // ---------- Public API ----------

    /// <summary>
    /// Shows or hides the objectives card (slide + fade). Purely visual: progress, score and the
    /// message sequence are untouched, and notifications, toasts and the crosshair stay on screen.
    /// </summary>
    public void SetTasksVisible(bool visible, bool instant = false)
    {
        tasksVisible = visible;
        sessionTasksHidden = !visible;
        if (tasksRoutine != null) StopCoroutine(tasksRoutine);
        tasksRoutine = null;

        if (instant || !isActiveAndEnabled)
        {
            tasksCard.anchoredPosition = visible ? tasksRest : HiddenTasksPos();
            tasksGroup.alpha = visible ? 1f : 0f;
            tasksCard.gameObject.SetActive(visible);
            reminderGroup.alpha = visible ? 0f : 1f;
            tasksReminder.gameObject.SetActive(!visible);
            return;
        }
        tasksRoutine = StartCoroutine(AnimateTasks(visible));
    }

    public void Setup(LevelDefinition level)
    {
        levelTitle.text = $"LEVEL {level.levelNumber}  ·  {level.displayName.ToUpperInvariant()}";
        objectives = level.objectives;
        passScore = level.minScoreToUnlockNext;
        allReviewed = false;
        RefreshObjectives();

        bool hasNotes = level.caseNotes != null && level.caseNotes.Length > 0;
        notesText.transform.parent.gameObject.SetActive(hasNotes);
        if (hasNotes)
        {
            var sb = new StringBuilder();
            foreach (var n in level.caseNotes) sb.Append("•  ").AppendLine(n);
            notesText.text = sb.ToString().TrimEnd();
        }
    }

    public void SetProgress(int reviewed, int total, int score, int maxScore)
    {
        reviewedText.text = $"Answered   <color={UIKit.HexAccent}><b>{reviewed} / {total}</b></color>";
        scoreText.text = $"Score   <color={UIKit.HexAccent}><b>{score}</b></color> / {maxScore}" +
                         (passScore > 0 ? $"   <color={UIKit.HexSecondary}><size=85%>pass {passScore}</size></color>" : "");
        allReviewed = reviewed >= total && total > 0;
        RefreshObjectives();
    }

    /// <summary>
    /// Shows or hides the whole HUD with a short fade (<see cref="fadeSeconds"/>) instead of popping. Hidden means
    /// inactive once faded, as before; it stops taking clicks the moment it starts to hide.
    /// </summary>
    public void SetVisible(bool visible)
    {
        if (root == null) return;
        if (hudGroup == null) hudGroup = root.GetComponent<CanvasGroup>();
        if (hudGroup == null) hudGroup = root.gameObject.AddComponent<CanvasGroup>();   // not "??": a missing Unity component is not C# null
        if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }
        hudGroup.blocksRaycasts = visible;
        if (!isActiveAndEnabled || fadeSeconds <= 0f)
        {
            hudGroup.alpha = visible ? 1f : 0f;
            root.gameObject.SetActive(visible);
            return;
        }
        if (visible && !root.gameObject.activeSelf) { hudGroup.alpha = 0f; root.gameObject.SetActive(true); }
        if (!visible && !root.gameObject.activeSelf) return;
        fadeRoutine = StartCoroutine(FadeHud(visible));
    }

    [Tooltip("Seconds the HUD takes to fade in or out when a computer, document or report opens and closes.")]
    [SerializeField] private float fadeSeconds = 0.18f;
    CanvasGroup hudGroup;
    Coroutine fadeRoutine;

    IEnumerator FadeHud(bool visible)
    {
        float from = hudGroup.alpha, to = visible ? 1f : 0f;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / fadeSeconds)
        {
            hudGroup.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
            yield return null;
        }
        hudGroup.alpha = to;
        if (!visible) root.gameObject.SetActive(false);
        fadeRoutine = null;
    }

    /// <summary>"What to do now" line at the top of the task card (rich text; empty hides it).</summary>
    public void SetNextStep(string richText)
    {
        if (nextText == null) return;
        nextText.text = TouchMode.Words($"<color={UIKit.HexAccent}><b>NEXT</b></color>   {richText}");
        nextBlock.SetActive(!string.IsNullOrEmpty(richText));
    }

    /// <summary>Case status line under the score (e.g. "Security risk missed"); empty hides it.</summary>
    public void SetCaseStatus(string richText)
    {
        if (caseStatusText == null) return;
        caseStatusText.text = richText ?? "";
        caseStatusText.gameObject.SetActive(!string.IsNullOrEmpty(richText));
    }

    /// <summary>Shows the incoming-message notification. <paramref name="hint"/> says how to open it.</summary>
    public void ShowNotification(ScamMessage msg, string hint, bool phoneQuestion = false)
    {
        HideNotification();
        bool sms = phoneQuestion || MessageChannels.OnPhone(msg.channel);   // texts and chats arrive on the phone
        if (sms)
        {
            phoneApp.text = phoneQuestion && QuestionScenes.For(msg).Kind != ActivityKind.Chat ? "PHONE  ·  now" : "MESSAGES  ·  now";
            phoneSender.text = phoneQuestion ? QuestionScenes.PhoneTitle(QuestionScenes.For(msg)) : msg.sender;
            phonePreview.text = msg.body;
            phoneHint.text = hint;
        }
        else
        {
            // The same toast serves emails, web pages and case questions: name what actually arrived.
            if (emailApp != null)
                emailApp.text = msg.channel == MessageChannel.Question ? $"CASE QUESTION  ·  {QuestionScenes.Title(QuestionScenes.For(msg).Kind)}"
                              : msg.channel == MessageChannel.Website ? "BROWSER  ·  New page to check"
                              : msg.channel == MessageChannel.Case ? "CASE FILE  ·  Final case"
                              : "MAIL  ·  New email";
            emailSender.text = msg.sender;
            emailSubject.text = msg.subject;
            emailHint.text = hint;
        }
        var group = sms ? phoneGroup : emailGroup;
        group.gameObject.SetActive(true);
        bannerRoutine = StartCoroutine(SlideIn(sms ? phoneBanner : emailToast, group, sms));
    }

    /// <summary>Gives an ignored notification a small shake to remind the player it is waiting.</summary>
    public void NudgeNotification()
    {
        if (bannerRoutine != null || nudgeRoutine != null) return;
        RectTransform target = phoneGroup.gameObject.activeSelf ? phoneBanner :
                               emailGroup.gameObject.activeSelf ? emailToast : null;
        if (target != null) nudgeRoutine = StartCoroutine(Nudge(target));
    }

    public void HideNotification()
    {
        if (bannerRoutine != null) StopCoroutine(bannerRoutine);
        if (nudgeRoutine != null) StopCoroutine(nudgeRoutine);
        bannerRoutine = nudgeRoutine = null;
        phoneBanner.anchoredPosition = phoneRest;
        emailToast.anchoredPosition = emailRest;
        phoneGroup.gameObject.SetActive(false);
        emailGroup.gameObject.SetActive(false);
    }

    /// <summary>A one-time instruction (FirstTimeTips): the toast with a TIP tag, shown a little longer.</summary>
    public void ShowTip(string text, float seconds = 7f) =>
        ShowToast($"<color={UIKit.HexAccent}><b>TIP</b></color>   {text}", seconds);

    public void ShowToast(string text, float seconds = 3f)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastRoutine = StartCoroutine(Toast(text, seconds));
    }

    // ---------- Internals ----------

    void RefreshObjectives()
    {
        if (objectives == null || objectives.Length == 0) { objectivesText.text = ""; return; }
        var sb = new StringBuilder();
        for (int i = 0; i < objectives.Length; i++)
        {
            // Objectives 1 and 2 complete when every message is answered; exploring stays open.
            bool done = allReviewed && i < 2;
            string box = done ? $"<color={UIKit.HexSafe}>✓</color>" : $"<color={UIKit.HexAccent}>•</color>";
            string line = done ? $"<color={UIKit.HexSecondary}><s>{objectives[i]}</s></color>" : objectives[i];
            sb.Append(box).Append("  ").AppendLine(line);
        }
        objectivesText.text = sb.ToString().TrimEnd();
    }

    /// <summary>
    /// Room search: reads the puzzle director a few times a second and eases the bar toward the new value.
    /// With an investigation the search goal replaces the generic objectives list (Answered / Score already say it).
    /// </summary>
    void UpdateSearch()
    {
        if (searchBlock == null) return;
        if (Time.unscaledTime >= nextSearchPoll)
        {
            nextSearchPoll = Time.unscaledTime + 0.3f;
            var d = PuzzleDirector.Current;
            var engine = d != null ? d.Engine : null;
            var set = engine != null ? engine.Set : null;
            bool on = set != null && set.objectives != null && set.objectives.Count > 0;
            if (searchBlock.activeSelf != on)
            {
                searchBlock.SetActive(on);
                if (!on) searchShown = 0f;
            }
            if (objectivesHeader != null) objectivesHeader.gameObject.SetActive(!on);
            objectivesText.gameObject.SetActive(!on);
            if (on)
            {
                int total = 0, done = 0;
                foreach (var o in set.objectives)
                {
                    if (o == null) continue;
                    total++;
                    if (engine.AllMet(o.completeWhen)) done++;
                }
                searchTarget = total > 0 ? (float)done / total : 0f;
                var current = engine.CurrentObjective();
                searchHeader.text = $"ROOM SEARCH   <color={UIKit.HexAccent}>{done} / {total}</color>";
                string goal = current != null ? engine.Text(current.text) : "";
                searchText.text = current != null ? goal : $"<color={UIKit.HexSafe}>✓</color>  Room fully searched";
                // NEXT often already says "Investigate: <goal>"; don't print the same goal twice.
                bool inNext = current != null && nextBlock != null && nextBlock.activeSelf && nextText.text.Contains(goal);
                searchText.gameObject.SetActive(!inNext);
            }
        }
        if (searchFill != null && Mathf.Abs(searchShown - searchTarget) > 0.001f)
        {
            searchShown = Mathf.MoveTowards(searchShown, searchTarget, Time.unscaledDeltaTime * 1.5f);   // about 0.35 s per step
            searchFill.anchorMax = new Vector2(searchShown, 1f);
        }
    }

    Vector2 HiddenTasksPos() => tasksRest - new Vector2(tasksCard.rect.width + 60f, 0f);

    IEnumerator AnimateTasks(bool show)
    {
        tasksCard.gameObject.SetActive(true);
        tasksReminder.gameObject.SetActive(true);
        Vector2 fromPos = tasksCard.anchoredPosition, toPos = show ? tasksRest : HiddenTasksPos();
        float fromA = tasksGroup.alpha, toA = show ? 1f : 0f;
        float fromR = reminderGroup.alpha, toR = show ? 0f : 1f;

        // Unscaled time: works the same whether or not a message is open.
        for (float t = 0f; t < toggleAnimTime; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / toggleAnimTime, 3f);
            tasksCard.anchoredPosition = Vector2.LerpUnclamped(fromPos, toPos, k);
            tasksGroup.alpha = Mathf.Lerp(fromA, toA, k);
            reminderGroup.alpha = Mathf.Lerp(fromR, toR, k);
            yield return null;
        }
        tasksCard.anchoredPosition = toPos;
        tasksGroup.alpha = toA;
        reminderGroup.alpha = toR;
        tasksCard.gameObject.SetActive(show);
        tasksReminder.gameObject.SetActive(!show);
        tasksRoutine = null;
    }

    IEnumerator SlideIn(RectTransform r, CanvasGroup g, bool fromTop)
    {
        Vector2 target = r.anchoredPosition;
        Vector2 from = target + (fromTop ? new Vector2(0f, 200f) : new Vector2(TouchMode.On ? 0f : 640f, TouchMode.On ? 200f : 0f));
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.35f, 3f);
            r.anchoredPosition = Vector2.LerpUnclamped(from, target, k);
            g.alpha = k;
            yield return null;
        }
        r.anchoredPosition = target;
        g.alpha = 1f;
        bannerRoutine = null;
    }

    IEnumerator Nudge(RectTransform r)
    {
        Vector2 origin = r.anchoredPosition;
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime)
        {
            r.anchoredPosition = origin + new Vector2(Mathf.Sin(t * 60f) * 10f * (1f - t / 0.4f), 0f);
            yield return null;
        }
        r.anchoredPosition = origin;
        nudgeRoutine = null;
    }

    IEnumerator Toast(string text, float seconds)
    {
        toastText.text = TouchMode.Words(text);
        if (TouchMode.On)
        {
            // Between the stick and the buttons, or above the crosshair while a tutorial card is there.
            if (coach == null) coach = FindFirstObjectByType<TutorialCoach>();
            ((RectTransform)toastGroup.transform).anchoredPosition = new Vector2(0, coach != null && coach.CardVisible ? 600 : 150);
        }
        toastGroup.gameObject.SetActive(true);
        for (float t = 0f; t < 0.2f; t += Time.unscaledDeltaTime) { toastGroup.alpha = t / 0.2f; yield return null; }
        toastGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(seconds);
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) { toastGroup.alpha = 1f - t / 0.4f; yield return null; }
        toastGroup.gameObject.SetActive(false);
        toastRoutine = null;
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "LevelHUD Canvas", sortingOrder);

        // Objectives card (top-left)
        // Compact on purpose: the room is the game, so the card only says what to do now and how far along you are.
        var card = UIKit.Rect("ObjectivesCard", root);
        UIKit.Place(card, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), new Vector2(480, 0));   // ends before the centred phone banner
        UIKit.PanelImage(card).raycastTarget = false;
        var v = UIKit.Vertical(card, 18, 8);
        v.padding.left = 26;
        UIKit.FitHeight(card);
        UIKit.AccentStrip(card);

        levelTitle = UIKit.Text(card, "LevelTitle", "LEVEL", 20, UIKit.TextSecondary, bold: true);
        levelTitle.characterSpacing = 2f;

        // What to do right now (set by QuizManager): the first thing the eye lands on after the level name.
        var nb = UIKit.Rect("NextStep", card);
        UIKit.Callout(nb, UIKit.PopupTone.Info);
        var nv = UIKit.Vertical(nb, 12, 0);
        nv.padding.left = 16;
        nextText = UIKit.Text(nb, "Next", "", 21, UIKit.TextPrimary);
        nextText.lineSpacing = 4f;
        nextBlock = nb.gameObject;
        nextBlock.SetActive(false);

        // Room search: a progress bar and the current search goal (rooms with an investigation).
        var sb = UIKit.Rect("SearchBlock", card);
        UIKit.Vertical(sb, 0, 6);
        searchHeader = UIKit.Header(sb, "Room search", 18);
        var track = UIKit.Rect("SearchTrack", sb);
        UIKit.Size(track, -1, 8);
        UIKit.AddImage(track, UIKit.Border, rounded: true).raycastTarget = false;
        searchFill = UIKit.Rect("Fill", track);
        searchFill.anchorMin = Vector2.zero;
        searchFill.anchorMax = new Vector2(0f, 1f);
        searchFill.offsetMin = searchFill.offsetMax = Vector2.zero;
        UIKit.AddImage(searchFill, UIKit.Accent, rounded: true).raycastTarget = false;
        searchText = UIKit.Text(sb, "SearchGoal", "", 20, UIKit.TextPrimary);
        searchBlock = sb.gameObject;
        searchBlock.SetActive(false);

        objectivesHeader = UIKit.Header(card, "Objectives", 18);
        objectivesText = UIKit.Text(card, "Objectives", "", 21, UIKit.TextPrimary);
        objectivesText.lineSpacing = 8f;

        var notesBlock = UIKit.Rect("NotesBlock", card);
        UIKit.Vertical(notesBlock, 0, 4);
        UIKit.Header(notesBlock, "Case notes", 18);
        notesText = UIKit.Text(notesBlock, "Notes", "", 20, UIKit.TextSecondary);

        UIKit.Divider(card);
        reviewedText = UIKit.Text(card, "Reviewed", "", 22, UIKit.TextPrimary);
        scoreText = UIKit.Text(card, "Score", "", 22, UIKit.TextPrimary);
        caseStatusText = UIKit.Text(card, "CaseStatus", "", 19, UIKit.TextSecondary);
        caseStatusText.gameObject.SetActive(false);
        UIKit.Text(card, "ToggleHint", TouchMode.Pick($"{UIKit.Key("Tab")}  hide", "Tap to hide"), TouchMode.On ? 19 : 16, UIKit.TextSecondary).characterSpacing = 1f;

        tasksCard = card;
        tasksRest = card.anchoredPosition;
        tasksGroup = card.gameObject.AddComponent<CanvasGroup>();
        tasksGroup.blocksRaycasts = TouchMode.On;   // on a phone the card is tapped instead of pressing Tab
        if (TouchMode.On)
        {
            card.GetComponent<Image>().raycastTarget = true;
            card.gameObject.AddComponent<Button>().onClick.AddListener(() => SetTasksVisible(false));
        }

        // Small reminder shown while the tasks are hidden (top-left, same panel style)
        tasksReminder = UIKit.Rect("TasksReminder", root);
        UIKit.Place(tasksReminder, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -28), new Vector2(300, 50));
        UIKit.PanelImage(tasksReminder).raycastTarget = false;
        UIKit.AccentStrip(tasksReminder);
        var remText = UIKit.Text(tasksReminder, "Text", TouchMode.Pick("<color=" + UIKit.HexAccent + ">TAB</color>  —  SHOW TASKS", "SHOW TASKS"), 20,
                                 UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        remText.characterSpacing = 2f;
        UIKit.Stretch(remText.rectTransform, 6);
        reminderGroup = tasksReminder.gameObject.AddComponent<CanvasGroup>();
        reminderGroup.blocksRaycasts = TouchMode.On;
        if (TouchMode.On)
        {
            tasksReminder.sizeDelta = new Vector2(300, 64);
            tasksReminder.GetComponent<Image>().raycastTarget = true;
            tasksReminder.gameObject.AddComponent<Button>().onClick.AddListener(() => SetTasksVisible(true));
        }
        tasksReminder.gameObject.SetActive(false);

        // Phone banner (top-centre, smartphone style: light card, dark text)
        phoneBanner = UIKit.Rect("PhoneBanner", root);
        UIKit.Place(phoneBanner, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(720, 176));
        phoneRest = phoneBanner.anchoredPosition;
        UIKit.AddImage(phoneBanner, new Color32(0xF8, 0xFA, 0xFC, 250), rounded: true);
        phoneGroup = phoneBanner.gameObject.AddComponent<CanvasGroup>();
        phoneBanner.gameObject.AddComponent<Button>().onClick.AddListener(() => NotificationClicked?.Invoke());

        var appIcon = UIKit.Rect("AppIcon", phoneBanner);
        UIKit.Place(appIcon, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -20), new Vector2(36, 36));
        UIKit.AddImage(appIcon, UIKit.SafeButton, rounded: true).raycastTarget = false;
        phoneApp = UIKit.Text(phoneBanner, "AppName", "MESSAGES  ·  now", 20, new Color32(0x47, 0x55, 0x69, 255), bold: true);
        UIKit.Place(phoneApp.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(72, -24), new Vector2(500, 30));
        phoneSender = UIKit.Text(phoneBanner, "Sender", "", 26, new Color32(0x0F, 0x17, 0x2A, 255), bold: true);
        UIKit.Place(phoneSender.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -64), new Vector2(676, 34));
        phonePreview = UIKit.Text(phoneBanner, "Preview", "", 23, new Color32(0x1E, 0x29, 0x3B, 255));
        phonePreview.textWrappingMode = TextWrappingModes.NoWrap;
        phonePreview.overflowMode = TextOverflowModes.Ellipsis;
        UIKit.Place(phonePreview.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -100), new Vector2(676, 32));
        phoneHint = AddKeyHint(phoneBanner, UIKit.AccentDark);
        phoneGroup.gameObject.SetActive(false);

        // Email toast (bottom-right, desktop style)
        emailToast = UIKit.Rect("EmailToast", root);
        UIKit.Place(emailToast, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-28, 40), new Vector2(620, 176));
        // On a phone the USE button is in that corner, so emails arrive at the top like texts do.
        if (TouchMode.On) UIKit.Place(emailToast, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -28), new Vector2(720, 176));
        emailRest = emailToast.anchoredPosition;
        UIKit.PanelImage(emailToast, UIKit.PanelRaised);
        emailGroup = emailToast.gameObject.AddComponent<CanvasGroup>();
        emailToast.gameObject.AddComponent<Button>().onClick.AddListener(() => NotificationClicked?.Invoke());

        var mailIcon = UIKit.Rect("MailIcon", emailToast);
        UIKit.Place(mailIcon, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -22), new Vector2(36, 28));
        UIKit.AddImage(mailIcon, UIKit.Link, rounded: true).raycastTarget = false;
        var mailApp = emailApp = UIKit.Text(emailToast, "AppName", "MAIL  ·  New email", 20, UIKit.TextSecondary, bold: true);
        UIKit.Place(mailApp.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(72, -22), new Vector2(500, 30));
        emailSender = UIKit.Text(emailToast, "Sender", "", 26, UIKit.TextPrimary, bold: true);
        emailSender.textWrappingMode = TextWrappingModes.NoWrap;
        emailSender.overflowMode = TextOverflowModes.Ellipsis;
        UIKit.Place(emailSender.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -62), new Vector2(576, 34));
        emailSubject = UIKit.Text(emailToast, "Subject", "", 23, UIKit.TextSecondary);
        emailSubject.textWrappingMode = TextWrappingModes.NoWrap;
        emailSubject.overflowMode = TextOverflowModes.Ellipsis;
        UIKit.Place(emailSubject.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(22, -98), new Vector2(576, 32));
        emailHint = AddKeyHint(emailToast, UIKit.Accent);
        emailGroup.gameObject.SetActive(false);

        // Toast (lower-centre, short info lines)
        var toast = UIKit.Rect("Toast", root);
        UIKit.Place(toast, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 250), new Vector2(1060, 92));   // above the email notification (bottom-right)
        UIKit.PanelImage(toast, new Color(UIKit.Background.r, UIKit.Background.g, UIKit.Background.b, 0.94f)).raycastTarget = false;
        toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
        toastGroup.blocksRaycasts = false;
        toastText = UIKit.Text(toast, "Text", "", 26, UIKit.TextPrimary, TextAlignmentOptions.Center);
        UIKit.Stretch(toastText.rectTransform, 10);
        toastText.margin = new Vector4(18, 0, 18, 0);
        toastText.enableAutoSizing = true;   // two-line tips shrink a little instead of overflowing
        toastText.fontSizeMax = 26f;
        toastText.fontSizeMin = 20f;
        toast.gameObject.SetActive(false);

        if (showCrosshair)
        {
            var dot = UIKit.Rect("Crosshair", root);
            UIKit.Place(dot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 10));
            UIKit.AddImage(dot, new Color(1f, 1f, 1f, 0.85f), UIKit.CircleSprite).raycastTarget = false;
            dot.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);
        }
    }

    static TMP_Text AddKeyHint(RectTransform parent, Color color)
    {
        var hint = UIKit.Text(parent, "KeyHint", "", 22, color, TextAlignmentOptions.BottomRight, bold: true);
        UIKit.Place(hint.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-22, 14), new Vector2(520, 32));
        return hint;
    }
}
