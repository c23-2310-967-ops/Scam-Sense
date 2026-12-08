using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A reference computer with read-only case files (trusted contacts, orders, account activity, policy...).
/// Look at the monitor and press E: the camera eases in to face the screen, the cursor is freed, and you
/// click the tabs on the monitor. Esc or the Exit button leaves. It never scores or reveals an answer -
/// the player compares messages against this evidence and decides on the email computer or the phone.
///
/// The screen UI is a World Space canvas built in the scene (Tools > Scam Sense > Build Level 3 Room);
/// its tab buttons call ShowPage(index) and the exit button calls Exit() as persistent onClick events.
/// Pages come from the level's LevelDefinition.caseFiles (via GameManager); the Fallback Pages list is
/// used only when the level has none.
/// </summary>
[DefaultExecutionOrder(-90)]
public class CaseFilesTerminal : MonoBehaviour
{
    [Header("Screen (scene objects)")]
    [SerializeField] private Canvas screenCanvas;
    [Tooltip("Where the camera moves while using this computer.")]
    [SerializeField] private Transform viewPoint;
    [SerializeField] private Button[] tabButtons;
    [SerializeField] private TMP_Text pageTitle;
    [SerializeField] private TMP_Text pageBody;
    [SerializeField] private TMP_Text statusText;
    [Tooltip("Shown on the screen while a message is waiting to be read.")]
    [SerializeField] private GameObject newMessageBanner;
    [SerializeField] private Button exitButton;

    [Header("Content")]
    [Tooltip("Case Files: the level's pages (or this station's own). Evidence Found: what the player has found in the room so far. Answer Log: the questions answered so far, with their explanations.")]
    [SerializeField] private PageSource source = PageSource.CaseFiles;
    [Tooltip("Show this station's own pages (below) instead of the level's Case Files. Lets one scene have several different evidence stations.")]
    [SerializeField] private bool useOwnPages;
    [Tooltip("This station's pages when Use Own Pages is ticked; otherwise used only if the level has no Case Files.")]
    [SerializeField] private List<CaseFile> fallbackPages = new List<CaseFile>();

    [Header("Interaction")]
    [SerializeField] private string displayName = "Open case files";
    [SerializeField] private float interactDistance = 3f;
    [SerializeField] private Key useKey = Key.E;
    [SerializeField] private float cameraMoveTime = 0.45f;
    [SerializeField] private float screenFov = 60f;

    [Header("References (auto-found if empty)")]
    [SerializeField] private GameManager gameManager;
    [SerializeField] private QuizManager quiz;
    [Tooltip("Optional: records which pages the player has viewed (used by a FinalCaseTerminal).")]
    [SerializeField] private EvidenceTracker evidence;

    public enum PageSource { CaseFiles, EvidenceFound, AnswerLog }

    public bool InUse { get; private set; }

    private Camera cam;
    private Transform player;
    private FloatingHand hands;
    private LevelHUD hud;
    private GraphicRaycaster raycaster;
    private Vector3 camLocalPos;
    private Quaternion camLocalRot;
    private float camFov;
    private Coroutine camRoutine;
    private bool camAtScreen;
    private List<CaseFile> pages;
    private int currentPage;

    void Awake()
    {
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
        if (quiz == null) quiz = FindFirstObjectByType<QuizManager>();
        if (evidence == null) evidence = FindFirstObjectByType<EvidenceTracker>();
        if (screenCanvas == null || viewPoint == null || pageBody == null)
        {
            Debug.LogError($"{name}: CaseFilesTerminal needs Screen Canvas, View Point and Page Body (rebuild with Tools > Scam Sense > Build Level 3 Room).", this);
            enabled = false;
            return;
        }
        raycaster = screenCanvas.GetComponent<GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = false;   // clickable only while in use
    }

    void OnEnable()
    {
        if (quiz != null) quiz.StateChanged += OnQuizChanged;
    }

    void OnDisable()
    {
        if (quiz != null) quiz.StateChanged -= OnQuizChanged;
        InteractionPrompt.Clear(this);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
    }

    void Start()
    {
        cam = Camera.main;
        GameObject p = null;
        try { p = GameObject.FindWithTag("Player"); } catch { /* tag may not exist */ }
        player = p != null ? p.transform : (cam != null ? cam.transform.root : null);
        hands = cam != null ? cam.GetComponent<FloatingHand>() : null;
        screenCanvas.worldCamera = cam;

        RefreshPages();
        RefreshStatus();
    }

    /// <summary>Loads the pages. The live sources change during the level, so they are read again as it goes on.</summary>
    void RefreshPages()
    {
        var level = gameManager != null ? gameManager.Level : null;
        pages = source == PageSource.EvidenceFound ? EvidencePages() : source == PageSource.AnswerLog ? AnswerPages() :
                !useOwnPages && level != null && level.caseFiles != null && level.caseFiles.Count > 0 ? level.caseFiles : fallbackPages;

        // Label the scene's tab buttons from the data; hide extra ones.
        for (int i = 0; i < (tabButtons != null ? tabButtons.Length : 0); i++)
        {
            if (tabButtons[i] == null) continue;
            bool used = pages != null && i < pages.Count;
            tabButtons[i].gameObject.SetActive(used);
            if (used) UIKit.SetLabel(tabButtons[i], pages[i].title.ToUpperInvariant());
        }
        ShowPage(currentPage);
    }

    static List<CaseFile> EvidencePages()
    {
        var list = new List<CaseFile>();
        var puzzles = PuzzleDirector.Current;
        if (puzzles != null && puzzles.State != null)
            foreach (var e in puzzles.State.Evidence) list.Add(new CaseFile { title = e.title, body = e.body });
        if (list.Count == 0) list.Add(new CaseFile { title = "No evidence yet", body = "Search the room. What you find is pinned here." });
        return list;
    }

    /// <summary>Two answered questions per page, so a whole level fits on the tabs.</summary>
    List<CaseFile> AnswerPages()
    {
        var list = new List<CaseFile>();
        if (quiz != null && quiz.Scoring != null)
            for (int i = 0; i < quiz.Scoring.Results.Count; i++)
            {
                var r = quiz.Scoring.Results[i];
                if (r.message == null) continue;
                if (i % 2 == 0) list.Add(new CaseFile { title = $"Question {i + 1}", body = "" });
                var page = list[list.Count - 1];
                if (i % 2 == 1) { page.title = $"Questions {i}-{i + 1}"; page.body += "\n\n"; }
                string answer = r.message.HasChoices ? r.message.ChoiceText(r.message.correctChoice) : UIKit.VerdictWord(r.message.correctVerdict);
                page.body += $"<color={(r.isCorrect ? UIKit.HexSafe : UIKit.HexWarning)}><b>{i + 1}. {(r.isCorrect ? "✓ Correct" : "× Not quite")}</b></color>   Best answer: <b>{answer}</b>\n{r.message.explanation}";
            }
        if (list.Count == 0) list.Add(new CaseFile { title = "No answers yet", body = "Each question you answer is logged here with its explanation." });
        return list;
    }

    void OnQuizChanged()
    {
        if (pages != null && source != PageSource.CaseFiles) RefreshPages();
        RefreshStatus();
    }

    void Update()
    {
        if (InUse || cam == null) return;

        bool focused = !InteractionGate.UIOpen && !PauseMenu.IsPaused && IsLookedAt();
        if (!focused)
        {
            InteractionPrompt.Clear(this);
            return;
        }

        InteractionPrompt.Set(this, InteractionPrompt.KeyName(useKey), displayName, priority: 4);
        var kb = Keyboard.current;
        if (kb != null && kb[useKey].wasPressedThisFrame && !InteractionGate.InteractBlocked)
        {
            InteractionGate.ConsumeInteract();
            Enter();
        }
    }

    void LateUpdate()
    {
        if (InUse && camAtScreen && cam != null)
            cam.transform.SetPositionAndRotation(viewPoint.position, viewPoint.rotation);
    }

    bool IsLookedAt()
    {
        // First thing in the way decides (player's own collider skipped); shared, allocation-free ray - see LookRaycast.
        return LookRaycast.TryGetFirstHit(cam, player, interactDistance, out RaycastHit hit) && hit.transform.IsChildOf(transform);
    }

    // ---------- Pages (called by the tab buttons' onClick) ----------

    public void ShowPage(int index)
    {
        if (pages == null || pages.Count == 0)
        {
            if (pageTitle != null) pageTitle.text = "No case files";
            pageBody.text = "";
            return;
        }
        currentPage = Mathf.Clamp(index, 0, pages.Count - 1);
        if (pageTitle != null) pageTitle.text = pages[currentPage].title;
        pageBody.text = pages[currentPage].body;
        if (InUse && evidence != null && source == PageSource.CaseFiles) evidence.Record(pages[currentPage].title);   // only pages the player actually viewed

        // Selected tab: brighter label and a "›" marker (never colour alone).
        for (int i = 0; i < (tabButtons != null ? tabButtons.Length : 0); i++)
        {
            if (tabButtons[i] == null || i >= pages.Count) continue;
            bool on = i == currentPage;
            UIKit.SetLabel(tabButtons[i], pages[i].title.ToUpperInvariant());
            var label = tabButtons[i].GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.color = on ? UIKit.Accent : UIKit.TextPrimary;
        }
    }

    void RefreshStatus()
    {
        bool waiting = quiz != null && quiz.PendingMessage != null;
        if (newMessageBanner != null) newMessageBanner.SetActive(waiting);
        if (statusText != null && quiz != null && quiz.Level != null)
            statusText.text = $"Messages reviewed {quiz.Scoring.Results.Count}/{quiz.Level.MessageCount}";
    }

    // ---------- Enter / exit ----------

    public void Enter()
    {
        if (InUse || cam == null) return;
        InUse = true;
        InteractionPrompt.Clear(this);
        InteractionGate.Acquire(this);
        InteractionGate.PushEscapeHandler(this, OnEscape);

        camLocalPos = cam.transform.localPosition;
        camLocalRot = cam.transform.localRotation;
        camFov = cam.fieldOfView;
        if (hands != null) hands.SetHandsVisible(false);
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);

        if (raycaster != null) raycaster.enabled = true;
        if (source != PageSource.CaseFiles) RefreshPages();
        else if (evidence != null && pages != null && currentPage < pages.Count) evidence.Record(pages[currentPage].title);
        RefreshStatus();
        if (camRoutine != null) StopCoroutine(camRoutine);
        camRoutine = StartCoroutine(MoveCamera(true));
    }

    public void Exit()
    {
        if (!InUse || !camAtScreen) return;   // ignore clicks while the camera is still moving in
        if (raycaster != null) raycaster.enabled = false;
        InteractionGate.RemoveEscapeHandler(this);
        if (camRoutine != null) StopCoroutine(camRoutine);
        camRoutine = StartCoroutine(MoveCamera(false));
    }

    bool OnEscape()
    {
        if (!InUse || PauseMenu.IsPaused) return false;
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
        float targetFov = toScreen ? screenFov : camFov;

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
        }
        camRoutine = null;
    }
}
