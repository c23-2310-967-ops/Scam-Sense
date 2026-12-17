using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// A computer used as the room's digital investigation station (Level 1: the upstairs computer, 2026-12-16).
/// 2026-12-17: it shows emails and web pages again (ComputerTerminal.servesMessages on); see StationHandlesUse.
/// On top of the inbox it does two jobs:
///  1. Digital evidence: its PuzzleNode element (e.g. "study_computer") gives evidence you can only see online (your
///     bank app). Using it moves the camera onto the screen, presents the evidence, then returns you to the room.
///  2. Filing the case: when every message is judged, GameManager hands the Case Report here
///     (<see cref="RequestReport"/>). The player walks to the station and files it at the screen; the level then closes.
/// Runs before ComputerTerminal (-90) and consumes the E press, like ComputerLock, so the terminal never opens its
/// (empty) inbox and only one interaction can start at a time.
/// </summary>
[DefaultExecutionOrder(-94)]
[RequireComponent(typeof(PuzzleNode))]
public class InvestigationStation : MonoBehaviour, IHighlightable
{
    [SerializeField] private Key useKey = Key.E;
    [SerializeField] private float interactDistance = 2.5f;
    [Tooltip("Pause after the camera reaches the screen before the panel opens.")]
    [SerializeField] private float settleSeconds = 0.08f;
    [Tooltip("How long to wait for the evidence reader to open after using the station.")]
    [SerializeField] private float readerWaitSeconds = 1.5f;
    [SerializeField] private string fileReportPrompt = "File your case report";
    [Tooltip("The HUD's NEXT line while the report waits here.")]
    [SerializeField] private string reportNextStep = "Go to the upstairs computer and file your case report.";

    PuzzleNode node;
    ComputerTerminal terminal;
    Camera cam;
    Transform player;
    LevelHUD hud;
    bool busy;

    RoomPuzzleSet pendingSet;
    ICollection<string> pendingAsked;
    Action<CaseReportOutcome> pendingDone;

    /// <summary>The Case Report is waiting to be filed here.</summary>
    public bool ReportPending => pendingDone != null;
    public string ElementId => node != null ? node.nodeId : "";
    public Transform HighlightRoot => terminal != null ? terminal.HighlightRoot : transform;

    void Awake()
    {
        node = GetComponent<PuzzleNode>();
        terminal = GetComponent<ComputerTerminal>();
        if (terminal == null) terminal = GetComponentInParent<ComputerTerminal>();
    }

    void Start()
    {
        cam = Camera.main;
        GameObject p = null;
        try { p = GameObject.FindWithTag("Player"); } catch { /* tag may not exist */ }
        player = p != null ? p.transform : (cam != null ? cam.transform.root : null);
        hud = FindFirstObjectByType<LevelHUD>();
    }

    void OnDisable() => InteractionPrompt.Clear(this);

    /// <summary>
    /// Asks the player to file the Case Report here. Returns false (nothing waits) when the room has no report.
    /// <paramref name="done"/> runs once the report is filed and the camera is back in the room.
    /// </summary>
    public bool RequestReport(RoomPuzzleSet set, ICollection<string> askedQuestionIds, Action<CaseReportOutcome> done)
    {
        if (!isActiveAndEnabled || terminal == null || set == null || CaseReportGrader.StepsFor(set.caseReport, askedQuestionIds).Count == 0) return false;
        pendingSet = set;
        pendingAsked = askedQuestionIds;
        pendingDone = done;
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null)
        {
            hud.SetNextStep(reportNextStep);
            hud.ShowToast("Every message is judged. " + reportNextStep, 4.5f);
        }
        return true;
    }

    /// <summary>
    /// 2026-12-17: the station only takes over the computer to file the report or to show its evidence the first time.
    /// Otherwise (an email or web page waiting, or the evidence already seen) the computer works as usual: E opens its
    /// inbox, so the upstairs computer still has messages to read and answer.
    /// </summary>
    bool StationHandlesUse()
    {
        if (ReportPending) return true;
        if (terminal.ServesMessages && terminal.HasMessageWaiting) return false;
        var dir = PuzzleDirector.Current;
        var e = node != null ? node.Element : null;
        if (dir == null || e == null) return !terminal.ServesMessages;
        return !dir.State.IsOpened(e.id) || !terminal.ServesMessages;
    }

    void Update()
    {
        if (busy || terminal == null || terminal.InUse || cam == null) return;
        if (InteractionGate.UIOpen || PauseMenu.IsPaused || !IsLookedAt()) { InteractionPrompt.Clear(this); return; }
        if (!StationHandlesUse()) { InteractionPrompt.Clear(this); return; }   // ComputerTerminal shows its prompt and opens

        var dir = PuzzleDirector.Current;
        string label = ReportPending ? fileReportPrompt : dir != null ? dir.PromptFor(node) : "Use computer";
        string secondary = ReportPending || dir == null ? null : dir.SecondaryFor(node);
        InteractionPrompt.Set(this, InteractionPrompt.KeyName(useKey), label, priority: 5, secondary: secondary);

        var kb = Keyboard.current;
        if (kb != null && kb[useKey].wasPressedThisFrame && !InteractionGate.InteractBlocked)
        {
            InteractionGate.ConsumeInteract();   // the terminal and the player's interactor ignore this press
            Use();
        }
    }

    /// <summary>Starts the station's interaction (E, a tap, or the development tour).</summary>
    public void Use()
    {
        if (busy || terminal == null || terminal.InUse) return;
        var dir = PuzzleDirector.Current;
        var e = node != null ? node.Element : null;
        // Not available yet (e.g. records still to find): say why without moving the camera.
        if (!ReportPending && dir != null && e != null && !dir.State.IsOpened(e.id) && !dir.Engine.AllMet(e.requires))
        {
            dir.Use(node);
            return;
        }
        InteractionPrompt.Clear(this);
        StartCoroutine(Session());
    }

    IEnumerator Session()
    {
        busy = true;
        terminal.Enter(false);                                  // the camera eases onto the screen
        while (terminal.InUse && !terminal.AtScreen) yield return null;
        yield return new WaitForSecondsRealtime(settleSeconds);

        CaseReportOutcome outcome = default;
        Action<CaseReportOutcome> filed = null;
        if (ReportPending)
        {
            // Never checked the station's own evidence? Show it first: the report asks about it.
            var dir = PuzzleDirector.Current;
            var e = node != null ? node.Element : null;
            if (dir != null && e != null && !dir.State.IsOpened(e.id) && dir.Engine.AllMet(e.requires))
                yield return ShowEvidence(dir);
            bool done = false;
            if (CaseReportUI.Open(pendingSet, pendingAsked, o => { outcome = o; done = true; }))
                while (!done) yield return null;
            filed = pendingDone;
            pendingSet = null; pendingAsked = null; pendingDone = null;
            if (hud != null) hud.SetNextStep("");
        }
        else if (PuzzleDirector.Current != null)
            yield return ShowEvidence(PuzzleDirector.Current);  // first time: the evidence; later: read it again

        terminal.Exit();                                        // ...and eases back to where the player stood
        while (terminal.InUse) yield return null;
        busy = false;
        filed?.Invoke(outcome);
    }

    /// <summary>Uses the station's element and waits until its document has been read and closed.</summary>
    IEnumerator ShowEvidence(PuzzleDirector dir)
    {
        dir.Use(node);
        for (float t = 0f; t < readerWaitSeconds && !DocumentReaderUI.IsOpen; t += Time.unscaledDeltaTime) yield return null;
        while (DocumentReaderUI.IsOpen) yield return null;
    }

    bool IsLookedAt() =>
        LookRaycast.TryGetFirstHit(cam, player, interactDistance, out RaycastHit hit) && hit.transform.IsChildOf(transform);

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    /// <summary>Development checks (TouchTour, which can't climb stairs): the first station waiting for a report.</summary>
    public static InvestigationStation DevWaiting()
    {
        foreach (var s in FindObjectsByType<InvestigationStation>(FindObjectsSortMode.None)) if (s.ReportPending && !s.busy) return s;
        return null;
    }
#endif
}
