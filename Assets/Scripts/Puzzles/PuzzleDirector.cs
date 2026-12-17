using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Runs a room's puzzles: loads its RoomPuzzleSet, binds the scene's PuzzleNodes by id, applies the rules
/// (PuzzleEngine) and presents the results - lock shake, lock panels, unlock toast, the document reader for
/// found evidence, the inventory strip and the Investigation Notebook (N).
/// Put one on the level manager object. A scene without a director plays exactly as before.
///
/// Phase 2 hooks (QuizManager): <see cref="IsQuestionOpen"/>, <see cref="MarkAnswered"/>, <see cref="GatesOpened"/>.
/// </summary>
[DefaultExecutionOrder(-95)]
public class PuzzleDirector : MonoBehaviour
{
    [SerializeField] private RoomPuzzleSet puzzleSet;
    [SerializeField] private Key notebookKey = Key.N;

    /// <summary>The director of the loaded room (null when the room has no puzzles).</summary>
    public static PuzzleDirector Current { get; private set; }

    /// <summary>Raised with question ids whose gate just opened.</summary>
    public event Action<IReadOnlyList<string>> GatesOpened;
    /// <summary>Raised on any puzzle progress (used for stuck detection and HUD refresh).</summary>
    public event Action Progressed;

    public RoomPuzzleSet Set => puzzleSet;
    public PuzzleState State { get; private set; }
    public PuzzleEngine Engine { get; private set; }

    static readonly List<PuzzleNode> nodes = new List<PuzzleNode>();
    readonly Dictionary<PuzzleNode, PuzzleElement> bound = new Dictionary<PuzzleNode, PuzzleElement>();
    InventoryStrip inventory;
    LevelHUD hud;
    LevelAudio levelAudio;
    EvidenceTracker evidenceTracker;
    string pendingToast;

    // ---------- Lifecycle ----------

    [Tooltip("Carry an unfinished run's opened furniture, items and clues into the next visit (per player profile). " +
             "Off: the questions start again on every visit, so the puzzles do too.")]
    [SerializeField] private bool resumeUnfinishedRun = false;

    bool dirty;
    HashSet<string> activeQuestions;

    void Awake()
    {
        Current = this;
        EvidenceCitations.ResetRun();   // citations are counted per run of the room
        State = new PuzzleState { Seed = Environment.TickCount };
        var saved = resumeUnfinishedRun && puzzleSet != null ? PuzzleSave.Load(puzzleSet.levelId) : null;
        if (saved != null) State.Load(saved);
        State.Changed += () => dirty = true;
        // A save from before a room redesign may hold evidence the room no longer gives (Level 1's old calendar).
        if (saved != null && puzzleSet != null)
        {
            var keys = new System.Collections.Generic.HashSet<string>();
            foreach (var el in puzzleSet.elements)
                if (el != null)
                    foreach (var r in el.rewards)
                        if (r != null && r.type == PuzzleRewardType.AddEvidence) keys.Add(r.Key);
            if (State.PruneEvidence(keys.Contains) > 0) dirty = true;
            // Same for Notebook notes: written-note rewards and code fragments the room still has.
            var noteKeys = new System.Collections.Generic.HashSet<string>();
            foreach (var el in puzzleSet.elements)
                if (el != null)
                    foreach (var r in el.rewards)
                        if (r != null && r.type == PuzzleRewardType.NoteText) noteKeys.Add(r.Key);
            foreach (var sec in puzzleSet.secrets)
                if (sec != null)
                    foreach (var fr in sec.fragments)
                        if (fr != null) noteKeys.Add($"{sec.id}#{fr.Slot}");
            if (State.PruneNotes(k => noteKeys.Contains(k) || !k.Contains("#") && keys.Contains(k)) > 0) dirty = true;
            // ...and furniture opened before the redesign may now hold new evidence: give it, so it isn't lost forever.
            foreach (var el in puzzleSet.elements)
                if (el != null && State.IsOpened(el.id))
                    foreach (var r in el.rewards)
                        if (r != null && r.type == PuzzleRewardType.AddEvidence && State.AddEvidence(r.Key, r.title, r.body)) dirty = true;
        }
        BuildEngine();
    }

    void LateUpdate()
    {
        if (!dirty || !resumeUnfinishedRun || puzzleSet == null) return;
        dirty = false;
        PuzzleSave.Save(Snapshot());
    }

    /// <summary>
    /// The case is closed: forget this room's puzzle progress, so playing the room again means investigating it again
    /// (a save only carries an unfinished run, e.g. after quitting halfway).
    /// </summary>
    public void EndRun()
    {
        resumeUnfinishedRun = false;
        dirty = false;
        if (puzzleSet != null) PuzzleSave.Clear(puzzleSet.levelId);
    }

    void OnDestroy()
    {
        if (dirty && resumeUnfinishedRun && puzzleSet != null) PuzzleSave.Save(Snapshot());
        if (Current == this) Current = null;
    }

    /// <summary>Swaps the puzzle set (tests and tools); resets the state.</summary>
    public void Configure(RoomPuzzleSet set, PuzzleProgress progress = null)
    {
        puzzleSet = set;
        State.Load(progress);
        BuildEngine();
        RefreshNodes(false);
    }

    void BuildEngine()
    {
        Engine = new PuzzleEngine(puzzleSet, State, id => activeQuestions == null || activeQuestions.Contains(id));
        bound.Clear();
    }

    void Start()
    {
        hud = FindFirstObjectByType<LevelHUD>();
        levelAudio = FindFirstObjectByType<LevelAudio>();
        evidenceTracker = FindFirstObjectByType<EvidenceTracker>();
        inventory = GetComponent<InventoryStrip>();
        if (inventory == null) inventory = gameObject.AddComponent<InventoryStrip>();
        inventory.Bind(this);
        var hints = GetComponent<PuzzleHintDirector>();
        if (hints == null) hints = gameObject.AddComponent<PuzzleHintDirector>();
        hints.Bind(this);
        if (puzzleSet == null) Debug.LogWarning("PuzzleDirector: no Room Puzzle Set assigned - puzzles are off in this room.", this);
        else
            foreach (var i in PuzzleSetValidator.Validate(puzzleSet))
                if (i.IsError) Debug.LogWarning("Puzzle set: " + i, this);
        RefreshNodes(false);
    }

    void Update()
    {
        var kb = Keyboard.current;
        // Unlock news that arrived while the reader / a lock panel was open is shown once the player is back.
        if (pendingToast != null && !InteractionGate.UIOpen) { string t = pendingToast; pendingToast = null; Toast(t, 4.5f); }
        if (kb == null || puzzleSet == null) return;
        if (kb[notebookKey].wasPressedThisFrame && !InteractionGate.UIOpen && !PauseMenu.IsPaused) OpenNotebook();
    }

    /// <summary>A saved copy of the room's puzzle progress.</summary>
    public PuzzleProgress Snapshot() => State.ToProgress(puzzleSet != null ? puzzleSet.levelId : "");

    // ---------- Node registry ----------

    public static void Register(PuzzleNode n) { if (n != null && !nodes.Contains(n)) nodes.Add(n); }
    public static void Unregister(PuzzleNode n) => nodes.Remove(n);

    public PuzzleElement ElementFor(PuzzleNode node)
    {
        if (node == null || puzzleSet == null) return null;
        if (!bound.TryGetValue(node, out var e))
        {
            e = puzzleSet.Element(node.nodeId);
            bound[node] = e;
        }
        return e;
    }

    PuzzleNode NodeFor(string elementId) => nodes.Find(n => n != null && n.nodeId == elementId);

    /// <summary>The scene furniture for an element (null if it isn't in the scene or is hidden).</summary>
    public PuzzleNode NodeOf(string elementId) => NodeFor(elementId);

    /// <summary>Skips one step after the last hint: it opens as if solved and its rewards are given.</summary>
    public void SkipStep(string elementId)
    {
        if (Engine == null) return;
        var r = Engine.Skip(elementId);
        if (r.outcome == PuzzleEngine.Outcome.Opened) Present(NodeFor(elementId), r);
    }

    void RefreshNodes(bool animate)
    {
        foreach (var n in nodes.ToArray())
            if (n != null && State.IsOpened(n.nodeId)) n.ShowOpened(animate);
    }

    // ---------- Prompts ----------

    public string PromptFor(PuzzleNode node)
    {
        var e = ElementFor(node);
        if (e == null) return "";
        string name = string.IsNullOrEmpty(e.displayName) ? "it" : e.displayName;
        bool opened = State.IsOpened(e.id);
        if (!string.IsNullOrEmpty(e.prompt) && !opened) return e.prompt;
        // Furniture that moves can be closed again and re-opened.
        var o = node.Openable;
        if (opened && o != null && o.motion != Openable.Motion.None && e.kind != PuzzleElementKind.Device)
        {
            if (o.IsOpen) return e.kind == PuzzleElementKind.Container ? $"Close {name}" : $"Put back {name}";
            return e.kind == PuzzleElementKind.Container ? $"Open {name}" : (string.IsNullOrEmpty(e.prompt) ? $"Check {name}" : e.prompt);
        }
        switch (e.kind)
        {
            case PuzzleElementKind.Container: return opened ? $"Look inside {name}" : $"Open {name}";
            case PuzzleElementKind.Pickup: return $"Pick up {name}";
            case PuzzleElementKind.Clue: return opened ? $"Read {name} again" : $"Read {name}";
            case PuzzleElementKind.Device: return $"Use {name}";
            default: return $"Look at {name}";
        }
    }

    public string SecondaryFor(PuzzleNode node)
    {
        var e = ElementFor(node);
        return e == null ? null : Engine.LockStatus(e.id);
    }

    // ---------- Using ----------

    public void Use(PuzzleNode node)
    {
        var e = ElementFor(node);
        if (e == null || node.Busy || presenting) return;   // never re-trigger while something is still moving
        var r = Engine.Use(e.id);
        switch (r.outcome)
        {
            case PuzzleEngine.Outcome.Blocked:
            case PuzzleEngine.Outcome.Locked:
                if (node.Openable != null) node.Openable.Rattle();
                if (levelAudio != null) levelAudio.PlayWarning();
                // The prompt already shows the lock status under the key; only toast a different message.
                if (r.message != Engine.LockStatus(e.id)) Toast(r.message);
                break;
            case PuzzleEngine.Outcome.NeedsInput:
                OpenLockPanel(node, e);
                break;
            case PuzzleEngine.Outcome.Opened:
                Present(node, r);
                break;
            case PuzzleEngine.Outcome.AlreadyOpen:
                Revisit(node, e);
                break;
        }
    }

    /// <summary>Using something already opened: a moving piece closes (or opens again and shows its contents).</summary>
    void Revisit(PuzzleNode node, PuzzleElement e)
    {
        var o = node.Openable;
        if (o == null || o.motion == Openable.Motion.None || e.kind == PuzzleElementKind.Device) { ShowContents(e, null); return; }
        if (o.IsOpen) { o.Close(); return; }
        if (o.Open()) StartCoroutine(AfterMotion(o.OpenSeconds * 0.85f, () => ShowContents(e, null)));
    }

    bool presenting;

    static System.Collections.IEnumerator AfterMotion(float seconds, Action then)
    {
        yield return new WaitForSeconds(seconds);
        then?.Invoke();
    }

    void OpenLockPanel(PuzzleNode node, PuzzleElement e)
    {
        var l = e.lockSpec;
        string title = string.IsNullOrEmpty(e.displayName) ? "Lock" : Capitalise(e.displayName);
        // The result is presented after the panel has closed (the reader can't open over another panel).
        PuzzleEngine.Result solved = null;
        void OnSolved() { if (solved != null) Present(node, solved); }

        if (l.type == PuzzleLockType.Sequence)
        {
            SequenceLockUI.Open(title, Engine.Text(l.instruction), l.sequence, order =>
            {
                var r = Engine.SubmitOrder(e.id, order);
                if (r.outcome == PuzzleEngine.Outcome.Opened) { solved = r; return (true, "Correct!"); }
                return (false, r.message);
            }, OnSolved);
            return;
        }
        var secret = puzzleSet.Secret(l.secretId);
        string secretName = secret != null && !string.IsNullOrEmpty(secret.displayName) ? secret.displayName : null;
        CodeLockUI.Open(new CodeLockUI.Request
        {
            title = title,
            subtitle = l.type == PuzzleLockType.Code ? $"Enter the {Engine.SecretLength(l.secretId)}-digit code" : "Enter the password",
            password = l.type == PuzzleLockType.Password,
            maxLength = l.type == PuzzleLockType.Code ? Engine.SecretLength(l.secretId) : 24,
            notebook = NotebookLines(secretName),
            submit = input =>
            {
                var r = Engine.Submit(e.id, input);
                if (r.outcome == PuzzleEngine.Outcome.Opened) { solved = r; return (true, "UNLOCKED"); }
                return (false, r.message);
            },
            onSolved = OnSolved,
        });
    }

    /// <summary>Notebook lines for the lock panel: this secret's clues first, then the rest.</summary>
    List<string> NotebookLines(string secretName)
    {
        var mine = new List<string>();
        var rest = new List<string>();
        foreach (var n in State.Notes)
            (secretName != null && n.title == secretName ? mine : rest).Add($"<b>{n.title}</b>  {n.text}");
        mine.AddRange(rest);
        return mine;
    }

    /// <summary>
    /// Unlock feedback, in a natural order: a lock clicks (locked things only), a short pause, the furniture opens
    /// smoothly, and only once it is open do the documents (reader) and the "found" toast appear.
    /// The rules have already been applied; this is presentation only.
    /// </summary>
    void Present(PuzzleNode node, PuzzleEngine.Result r)
    {
        if (node == null) node = NodeFor(r.element.id);
        if (isActiveAndEnabled) StartCoroutine(PresentRoutine(node, r));
        else { if (node != null) node.ShowOpened(false); Reveal(r); }
    }

    System.Collections.IEnumerator PresentRoutine(PuzzleNode node, PuzzleEngine.Result r)
    {
        presenting = true;
        // A discovery with a cutscene: the film opens the furniture itself, then the evidence is shown as usual.
        var film = puzzleSet != null ? CutsceneDirector.Find(CutsceneTrigger.Discovery, puzzleSet.levelId, r.element.id) : null;
        if (film != null)
        {
            bool done = false;
            CutsceneDirector.Play(film, () =>
            {
                if (node == null) return;
                FurnitureSounds.Play(FurnitureSounds.Kind.Unlock, node.HighlightRoot.position, 0.8f);
                node.ShowOpened(true);
            }, () => done = true);
            while (!done) yield return null;
            presenting = false;
            Reveal(r);
            yield break;
        }
        var o = node != null ? node.Openable : null;
        bool moves = o != null && o.motion != Openable.Motion.None;
        if (r.element.IsLocked && node != null)
        {
            FurnitureSounds.Play(r.element.lockSpec.IsItemLock ? FurnitureSounds.Kind.Unlock : FurnitureSounds.Kind.LockClick, node.HighlightRoot.position, 0.8f);
            yield return new WaitForSeconds(0.3f);
        }
        else if (!moves && r.element.kind != PuzzleElementKind.Pickup && node != null)
            FurnitureSounds.Play(FurnitureSounds.Kind.PaperRustle, node.HighlightRoot.position, 0.6f);

        if (node != null) node.ShowOpened(true);
        float wait = r.element.kind == PuzzleElementKind.Pickup ? 0.55f : moves ? o.OpenSeconds * 0.85f : node != null && node.screen != null ? 0.6f : FirstPersonArms.Active ? 0.4f : 0.15f;   // time to see the hand pick it up
        yield return new WaitForSeconds(wait);
        presenting = false;
        Reveal(r);
    }

    void Reveal(PuzzleEngine.Result r)
    {
        if (levelAudio != null) levelAudio.PlayStar();

        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(r.usedItem)) sb.Append($"Used the {Engine.ItemName(r.usedItem)}. ");
        if (r.element.IsLocked) sb.Append(r.element.kind == PuzzleElementKind.Device ? "Unlocked! " : "Opened! ");
        foreach (var i in r.newItems) sb.Append($"Found: <b>{Engine.ItemName(i)}</b>. ");
        foreach (var ev in r.newEvidence)
        {
            sb.Append($"<b>{ev.title}</b> added to Evidence. ");
            if (evidenceTracker != null) evidenceTracker.Record(ev.title);
        }
        if (r.newNotes.Count > 0) sb.Append(TouchMode.Pick($"Written in your Notebook {UIKit.Key("N")}.", "Written in your Notebook."));
        if (r.openedGates.Count > 0)
        {
            foreach (var q in r.openedGates)
            {
                var g = puzzleSet.Gate(q);
                if (g != null && !string.IsNullOrEmpty(g.arrivalNote)) sb.Append(" " + Engine.Text(g.arrivalNote));
            }
            GatesOpened?.Invoke(r.openedGates);
        }

        bool reader = ShowContents(r.element, r);
        string toast = sb.ToString().Trim();
        if (toast.Length == 0 && !reader && !string.IsNullOrEmpty(r.element.flavourText)) toast = Engine.Text(r.element.flavourText);
        if (toast.Length > 0)
        {
            if (InteractionGate.UIOpen) pendingToast = toast;   // the HUD is hidden while the reader is open
            else Toast(toast, 4.5f);
        }
        Progressed?.Invoke();
    }

    /// <summary>
    /// Opens the reader when the element holds documents or a long text; a one-line Look text becomes a toast.
    /// Returns true if the reader opened.
    /// </summary>
    bool ShowContents(PuzzleElement e, PuzzleEngine.Result justOpened)
    {
        var pages = new List<DocumentReaderUI.Page>();
        string flavour = Engine.Text(e.flavourText);
        foreach (var reward in e.rewards)
        {
            if (reward == null || reward.type != PuzzleRewardType.AddEvidence) continue;
            var ev = FindEvidence(reward.Key);
            if (ev != null) pages.Add(new DocumentReaderUI.Page(ev.title, ev.body));
        }
        bool longText = flavour.Length > 90 || e.kind == PuzzleElementKind.Clue;
        if (!string.IsNullOrEmpty(flavour) && (longText || pages.Count > 0)) pages.Insert(0, new DocumentReaderUI.Page("", flavour));

        if (pages.Count == 0)
        {
            if (justOpened == null) Toast(!string.IsNullOrEmpty(flavour) ? flavour : "Nothing else here.");
            return false;
        }
        string kind = e.kind == PuzzleElementKind.Clue ? "Clue" : pages.Count > (string.IsNullOrEmpty(flavour) ? 0 : 1) ? "Evidence found" : "Note";
        return DocumentReaderUI.Open(kind, Capitalise(string.IsNullOrEmpty(e.displayName) ? "Evidence" : e.displayName), pages);
    }

    PuzzleEvidence FindEvidence(string key)
    {
        foreach (var ev in State.Evidence) if (ev.key == key) return ev;
        return null;
    }

    // ---------- Notebook ----------

    public void OpenNotebook()
    {
        var pages = new List<DocumentReaderUI.Page>();
        var sb = new StringBuilder();
        string lastTitle = null;
        foreach (var n in State.Notes)
        {
            if (n.title != lastTitle) { if (lastTitle != null) sb.AppendLine(); sb.AppendLine($"<color={UIKit.HexAccent}><b>{n.title}</b></color>"); lastTitle = n.title; }
            sb.AppendLine($"•  {n.text}");
        }
        if (sb.Length > 0) pages.Add(new DocumentReaderUI.Page("Clues", sb.ToString().TrimEnd()));

        if (State.Items.Count > 0)
        {
            var items = new StringBuilder();
            foreach (var id in State.Items)
            {
                var item = puzzleSet.Item(id);
                items.AppendLine($"<b>{Engine.ItemName(id)}</b>" + (item != null && !string.IsNullOrEmpty(item.description) ? $"  {item.description}" : ""));
            }
            pages.Add(new DocumentReaderUI.Page("Items you carry", items.ToString().TrimEnd()));
        }
        foreach (var ev in State.Evidence) pages.Add(new DocumentReaderUI.Page(ev.title, ev.body));

        if (pages.Count == 0) { Toast("Your notebook is empty. Clues you find are written here automatically."); return; }
        DocumentReaderUI.Open("Notebook", "Investigation notebook", pages);
    }

    // ---------- QuizManager hooks ----------

    /// <summary>May this bank question be delivered now? True when it has no gate.</summary>
    public bool IsQuestionOpen(string questionId) => Engine == null || Engine.IsQuestionOpen(questionId);
    public bool HasGate(string questionId) => Engine != null && Engine.HasGate(questionId);

    /// <summary>
    /// The room's questions begin (after the briefing). <paramref name="ids"/> = the questions this attempt asks
    /// (others count as answered for puzzle conditions, so content edits never softlock). Shows the intro tip.
    /// </summary>
    public void SetActiveQuestions(HashSet<string> ids)
    {
        activeQuestions = ids;
        if (puzzleSet != null && !string.IsNullOrEmpty(puzzleSet.introTip) && isActiveAndEnabled) StartCoroutine(IntroTip());
    }

    /// <summary>
    /// Questions are drawn at random per attempt, so a room's gates name numbered slots ("slot1", "slot2", ...) instead
    /// of question ids. Slot n becomes the n-th id of <paramref name="slotQuestions"/> (the drawn questions in slot
    /// order) in a runtime copy of the puzzle set; the asset itself is never changed. Gates and QuestionAnswered
    /// conditions that name a real question id are left as they are. Call before <see cref="SetActiveQuestions"/>.
    /// </summary>
    public void BindSlots(IList<string> slotQuestions)
    {
        if (authoredSet == null) authoredSet = puzzleSet;
        if (authoredSet == null || !RoomPuzzleSet.UsesSlots(authoredSet)) return;
        var copy = Instantiate(authoredSet);
        copy.name = authoredSet.name;
        string Map(string id)
        {
            int n = RoomPuzzleSet.SlotNumber(id);
            return n >= 1 && slotQuestions != null && n <= slotQuestions.Count ? slotQuestions[n - 1] : id;
        }
        foreach (var g in copy.gates)
        {
            if (g == null) continue;
            g.questionId = Map(g.questionId);
            foreach (var c in g.requires) if (c != null && c.type == PuzzleConditionType.QuestionAnswered) c.id = Map(c.id);
        }
        foreach (var o in copy.objectives)
            if (o != null) foreach (var c in o.completeWhen) if (c != null && c.type == PuzzleConditionType.QuestionAnswered) c.id = Map(c.id);
        foreach (var c in copy.citations) if (c != null) c.questionId = Map(c.questionId);
        if (boundCopy != null) Destroy(boundCopy);
        boundCopy = copy;
        puzzleSet = copy;
        BuildEngine();
        RefreshNodes(false);
    }

    RoomPuzzleSet authoredSet, boundCopy;

    /// <summary>The set as authored (gates may name slots), before BindSlots put the drawn questions in.</summary>
    public RoomPuzzleSet AuthoredSet => authoredSet != null ? authoredSet : puzzleSet;

    System.Collections.IEnumerator IntroTip()
    {
        yield return new WaitForSeconds(1.5f);
        while (InteractionGate.UIOpen) yield return null;
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        string text = Engine.Text(puzzleSet.introTip);
        if (hud != null) hud.ShowTip(text, 9f); else PuzzleToast.Show(text, 9f);
    }

    public bool ArrivesImmediately(string questionId)
    {
        var g = puzzleSet != null ? puzzleSet.Gate(questionId) : null;
        return g == null || g.arrival == GateArrival.Immediate;
    }

    /// <summary>The HUD "NEXT" line while every remaining question waits behind a puzzle.</summary>
    public string NextStepText()
    {
        var o = Engine != null ? Engine.CurrentObjective() : null;
        string goal = o != null && !string.IsNullOrEmpty(o.text) ? Engine.Text(o.text) : "Search the room for clues.";
        return $"Investigate: <b>{goal}</b>";   // the Notebook key is on screen already (top right)
    }

    /// <summary>Tell the puzzles a question was answered (right or wrong).</summary>
    public void MarkAnswered(string questionId)
    {
        if (Engine == null) return;
        var opened = Engine.MarkAnswered(questionId);
        if (opened.Count > 0) GatesOpened?.Invoke(opened);
        Progressed?.Invoke();
    }

    // ---------- Helpers ----------

    void Toast(string text, float seconds = 3.5f)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.ShowToast(text, seconds);
        else PuzzleToast.Show(text, seconds);
    }

    static string Capitalise(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
}
