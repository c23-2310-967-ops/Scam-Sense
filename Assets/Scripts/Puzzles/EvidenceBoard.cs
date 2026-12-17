using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The investigation board (2026-12-17 gameplay pass, plan A4): a corkboard in the room. Every piece of evidence the
/// player finds is pinned on it as a card (with a pin sound), so the case visibly builds up on the wall. At the end of
/// the room the Case Report is filed here, at the board, instead of in a screen that pops up on its own.
/// A room can also host a step on the board (Level 5: connect the reports before the drop box takes them).
///
/// Lives on the board's PuzzleNode (built by RoomInvestigationBuilder). The board handles E itself, like the
/// InvestigationStation: PuzzleNode.CanFocus leaves it alone. Cards are clones of the builder's hidden CardTemplate.
/// </summary>
[RequireComponent(typeof(PuzzleNode))]
public class EvidenceBoard : MonoBehaviour, IHighlightable
{
    [SerializeField] private Key useKey = Key.E;
    [SerializeField] private float interactDistance = 2.8f;
    [Tooltip("Where cards go on the board's face (local units; the face looks along local -Z).")]
    [SerializeField] private Vector2 cardArea = new Vector2(1.08f, 0.6f);
    [SerializeField] private Vector3 cardAreaCentre = new Vector3(0f, -0.05f, -0.03f);
    [SerializeField] private int columns = 4, rows = 3;
    [SerializeField] private string fileReportPrompt = "File your case report at the board";
    [SerializeField] private string reportNextStep = "Every message is judged. Go to the investigation board and file your case report.";

    /// <summary>The room's board (null in a room without one).</summary>
    public static EvidenceBoard Current { get; private set; }

    PuzzleNode node;
    PuzzleDirector director;
    Camera cam;
    Transform player, template;
    LevelHUD hud;
    readonly List<string> pinned = new List<string>();
    readonly List<Transform> cards = new List<Transform>();
    bool busy;

    RoomPuzzleSet pendingSet;
    ICollection<string> pendingAsked;
    Action<CaseReportOutcome> pendingDone;

    public bool ReportPending => pendingDone != null;
    public int PinnedCount => pinned.Count;
    public Transform HighlightRoot => transform;

    void Awake()
    {
        node = GetComponent<PuzzleNode>();
        template = transform.Find("CardTemplate");
        if (template != null) template.gameObject.SetActive(false);
    }

    void OnEnable() => Current = this;

    void OnDisable()
    {
        if (Current == this) Current = null;
        InteractionPrompt.Clear(this);
    }

    void OnDestroy()
    {
        if (director != null && director.State != null) director.State.Changed -= OnStateChanged;
    }

    void Start()
    {
        cam = Camera.main;
        GameObject p = null;
        try { p = GameObject.FindWithTag("Player"); } catch { /* tag may not exist */ }
        player = p != null ? p.transform : (cam != null ? cam.transform.root : null);
        hud = FindFirstObjectByType<LevelHUD>();
    }

    void Bind()
    {
        if (director == PuzzleDirector.Current || PuzzleDirector.Current == null || PuzzleDirector.Current.State == null) return;
        if (director != null && director.State != null) director.State.Changed -= OnStateChanged;
        director = PuzzleDirector.Current;
        director.State.Changed += OnStateChanged;
        Sync(false);   // a restored run: its evidence is already on the board, quietly
        // The board itself counts as seen from the start, so a step hosted on it (Level 5) shows its prompt at once.
        var e = node != null ? node.Element : null;
        if (e != null && !director.State.IsOpened(e.id) && director.Engine.AllMet(e.requires)) director.Engine.Use(e.id);
    }

    void OnStateChanged() => Sync(true);

    /// <summary>Pins a card for each piece of evidence not on the board yet (and drops cards for evidence that left).</summary>
    void Sync(bool animate)
    {
        if (director == null || template == null) return;
        var ev = director.State.Evidence;
        bool removed = false;
        for (int i = pinned.Count - 1; i >= 0; i--)
        {
            bool still = false;
            foreach (var e in ev) if (e != null && e.key == pinned[i]) { still = true; break; }
            if (still) continue;
            if (cards[i] != null) Destroy(cards[i].gameObject);
            pinned.RemoveAt(i); cards.RemoveAt(i);
            removed = true;
        }
        if (removed) for (int i = 0; i < cards.Count; i++) if (cards[i] != null) cards[i].localPosition = Slot(i);
        foreach (var e in ev)
        {
            if (e == null || pinned.Contains(e.key) || pinned.Count >= columns * rows) continue;
            pinned.Add(e.key);
            var card = MakeCard(e.title, pinned.Count - 1);
            if (RoomConsequences.IsConsequence(e.key)) Tint(card, new Color(0.95f, 0.55f, 0.5f));
            cards.Add(card);
            if (animate && isActiveAndEnabled) StartCoroutine(PinIn(card));
        }
    }

    /// <summary>Adds a card that is not evidence (C3: a consequence of a trusted scam, e.g. a second victim).</summary>
    public void PinNote(string key, string title, Color tint)
    {
        if (template == null || pinned.Contains(key) || pinned.Count >= columns * rows) return;
        pinned.Add(key);
        var card = MakeCard(title, pinned.Count - 1);
        Tint(card, tint);
        cards.Add(card);
        if (isActiveAndEnabled) StartCoroutine(PinIn(card));
    }

    static void Tint(Transform card, Color tint)
    {
        var sheet = card.Find("Sheet");
        var sr = sheet != null ? sheet.GetComponent<Renderer>() : null;
        if (sr != null) sr.material.color = tint;
    }

    Vector3 Slot(int i)
    {
        int col = i % columns, row = i / columns;
        float x = -cardArea.x / 2f + (col + 0.5f) * cardArea.x / columns;
        float y = cardArea.y / 2f - (row + 0.5f) * cardArea.y / rows;
        return cardAreaCentre + new Vector3(x, y, 0f);
    }

    Transform MakeCard(string title, int index)
    {
        var card = Instantiate(template, transform);
        card.name = "Card_" + index;
        card.gameObject.SetActive(true);
        card.localPosition = Slot(index);
        // A slight, stable tilt per card so the board looks hand-pinned.
        float tilt = ((title != null ? title.GetHashCode() : index) % 7) - 3f;
        card.localRotation = Quaternion.Euler(0f, 0f, tilt);
        var label = card.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = title;
        return card;
    }

    IEnumerator PinIn(Transform card)
    {
        var to = card.localPosition;
        var from = to + new Vector3(0f, 0f, -0.25f);
        var size = card.localScale;
        FurnitureSounds.Play(FurnitureSounds.Kind.Pin, card.position, 0.9f);
        for (float t = 0f; t < 0.35f && card != null; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.35f, 3f);
            card.localPosition = Vector3.LerpUnclamped(from, to, k);
            card.localScale = size * Mathf.Lerp(0.4f, 1f, k);
            yield return null;
        }
        if (card != null) { card.localPosition = to; card.localScale = size; }
    }

    // ---------- Case Report (filed here) ----------

    /// <summary>Asks the player to file the Case Report at the board. False when the room has no report.</summary>
    public bool RequestReport(RoomPuzzleSet set, ICollection<string> askedQuestionIds, Action<CaseReportOutcome> done)
    {
        if (!isActiveAndEnabled || set == null || CaseReportGrader.StepsFor(set.caseReport, askedQuestionIds).Count == 0) return false;
        pendingSet = set;
        pendingAsked = askedQuestionIds;
        pendingDone = done;
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null)
        {
            hud.SetNextStep(reportNextStep);
            hud.ShowToast(reportNextStep, 4.5f);
        }
        return true;
    }

    // ---------- Interaction ----------

    void Update()
    {
        Bind();
        if (busy || cam == null || node == null) return;
        if (InteractionGate.UIOpen || PauseMenu.IsPaused || !IsLookedAt()) { InteractionPrompt.Clear(this); return; }
        string label, secondary;
        if (ReportPending) { label = fileReportPrompt; secondary = null; }
        else if (director != null && director.HostedTask(node.nodeId, out var task))
        {
            label = string.IsNullOrEmpty(task.prompt) ? "Work on the board" : task.prompt;
            secondary = director.Engine.LockStatus(task.id);
        }
        else
        {
            label = "Review the investigation board";
            secondary = pinned.Count == 0 ? "Evidence you find is pinned here" : $"{pinned.Count} {(pinned.Count == 1 ? "record" : "records")} pinned";
        }
        InteractionPrompt.Set(this, InteractionPrompt.KeyName(useKey), label, priority: 5, secondary: secondary);

        var kb = Keyboard.current;
        if (kb != null && kb[useKey].wasPressedThisFrame && !InteractionGate.InteractBlocked)
        {
            InteractionGate.ConsumeInteract();
            Use();
        }
    }

    /// <summary>E, a tap, or the development tour.</summary>
    public void Use()
    {
        if (busy) return;
        InteractionPrompt.Clear(this);
        if (ReportPending) { StartCoroutine(FileReport()); return; }
        if (director == null) return;
        var e = node.Element;
        if (e != null && !director.State.IsOpened(e.id)) director.Engine.Use(e.id);   // the board itself: seen
        if (director.HostedTask(node.nodeId, out var task)) { director.UseHosted(node, task); return; }
        var pages = new List<DocumentReaderUI.Page>();
        foreach (var ev in director.State.Evidence)
            if (ev != null) pages.Add(new DocumentReaderUI.Page(ev.title, director.Engine.Text(ev.body)));
        if (pages.Count == 0)
        {
            if (hud != null) hud.ShowToast("Nothing pinned yet. Every record you find goes up on this board.", 3.5f);
            return;
        }
        DocumentReaderUI.Open("Investigation board", "Records pinned so far", pages);
    }

    IEnumerator FileReport()
    {
        busy = true;
        CaseReportOutcome outcome = default;
        bool done = false;
        if (CaseReportUI.Open(pendingSet, pendingAsked, o => { outcome = o; done = true; }))
            while (!done) yield return null;
        var filed = pendingDone;
        pendingSet = null; pendingAsked = null; pendingDone = null;
        if (hud != null) hud.SetNextStep("");
        busy = false;
        filed?.Invoke(outcome);
    }

    bool IsLookedAt() =>
        LookRaycast.TryGetFirstHit(cam, player, interactDistance, out RaycastHit hit) && hit.transform.IsChildOf(transform);
}
