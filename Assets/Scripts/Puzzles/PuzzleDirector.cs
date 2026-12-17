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
        var feedback = GetComponent<InvestigationFeedback>();
        if (feedback == null) feedback = gameObject.AddComponent<InvestigationFeedback>();
        feedback.Bind(this);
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
        var el = puzzleSet != null ? puzzleSet.Element(elementId) : null;
        if (el != null && el.noSkip) return;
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
        if (opened && HostedTask(e.id, out var hosted)) return !string.IsNullOrEmpty(hosted.prompt) ? hosted.prompt : $"Check {hosted.displayName}";
        if (!string.IsNullOrEmpty(e.prompt) && !opened) return e.prompt;
        if (e.examine) return opened ? $"Examine {name} again" : $"Pick up {name}";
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
        // An opened device with a step of its own waiting (the sign-in log on Dana's computer): that step first.
        if (State.IsOpened(e.id) && HostedTask(e.id, out var task)) { UseElement(node, task); return; }
        UseElement(node, e);
    }

    /// <summary>
    /// The next step that happens at this (opened) device: an element whose Host Element is <paramref name="hostId"/>,
    /// not opened yet and available now. False when there is none.
    /// </summary>
    public bool HostedTask(string hostId, out PuzzleElement task)
    {
        task = null;
        if (puzzleSet == null || string.IsNullOrEmpty(hostId) || Engine == null) return false;
        foreach (var el in puzzleSet.elements)
            if (el != null && el.hostElement == hostId && !State.IsOpened(el.id) && Engine.AllMet(el.requires)) { task = el; return true; }
        return false;
    }

    /// <summary>Runs a hosted step (used by ComputerLock once its computer is unlocked).</summary>
    public void UseHosted(PuzzleNode host, PuzzleElement task)
    {
        if (task == null || presenting) return;
        UseElement(host, task);
    }

    void UseElement(PuzzleNode node, PuzzleElement e)
    {
        if (e.examine && TryExamine(node, e)) return;
        var r = Engine.Use(e.id);
        switch (r.outcome)
        {
            case PuzzleEngine.Outcome.Blocked:
            case PuzzleEngine.Outcome.Locked:
                if (node != null && node.Openable != null) node.Openable.Rattle();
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
                if (node != null) Revisit(node, e);
                break;
            case PuzzleEngine.Outcome.NeedsChoice:
                OpenItemPicker(node, e);
                break;
        }
    }

    // ---------- One-time codes (2026-12-17) ----------

    readonly HashSet<string> expiredCodes = new HashSet<string>();
    readonly Dictionary<string, float> lockedUntil = new Dictionary<string, float>();

    bool IsOneTime(string secretId)
    {
        var s = puzzleSet != null ? puzzleSet.Secret(secretId) : null;
        return s != null && s.IsOneTimeCode;
    }

    bool CodeExpired(string secretId) => IsOneTime(secretId) && expiredCodes.Contains(secretId);

    /// <summary>One-time codes this element sends (its opening reveals one of their clues).</summary>
    IEnumerable<CodeSecret> CodesSentBy(PuzzleElement e)
    {
        if (puzzleSet == null || e == null) yield break;
        foreach (var s in puzzleSet.secrets)
            if (s != null && s.IsOneTimeCode && s.fragments.Exists(f => f != null && f.elementId == e.id)) yield return s;
    }

    /// <summary>The lock that a one-time code opens has been opened already.</summary>
    bool CodeUsed(CodeSecret s)
    {
        foreach (var el in puzzleSet.elements)
            if (el != null && el.IsLocked && el.lockSpec.secretId == s.id && State.IsOpened(el.id)) return true;
        return false;
    }

    void SendOneTimeCodes(PuzzleElement e)
    {
        foreach (var s in CodesSentBy(e))
            if (!CodeUsed(s))
            {
                var node = NodeFor(e.id);
                if (node != null) FurnitureSounds.Play(FurnitureSounds.Kind.Beep, node.HighlightRoot.position, 0.8f);
                ShowCodeOnPhone(s);
            }
    }

    void ShowCodeOnPhone(CodeSecret s)
    {
        expiredCodes.Remove(s.id);
        string id = s.id;
        string text = !string.IsNullOrEmpty(s.smsText) ? Engine.Text(s.smsText) : $"Your code is <b>{Engine.SecretValue(s.id)}</b>.";
        PhoneGlance.Show(string.IsNullOrEmpty(s.smsSender) ? "Unknown" : s.smsSender, text, s.expiresSeconds, () =>
        {
            expiredCodes.Add(id);
            Toast("The code on your phone has expired. Scan your badge again for a new one.", 4f);
            Progressed?.Invoke();
        });
    }

    /// <summary>Using the sender again (scanning the badge again) sends a new code, while its lock is still closed.</summary>
    bool ResendOneTimeCode(PuzzleElement e)
    {
        bool sent = false;
        foreach (var s in CodesSentBy(e))
        {
            if (CodeUsed(s)) continue;
            Engine.ReissueSecret(s.id);
            var node = NodeFor(e.id);
            if (node != null) FurnitureSounds.Play(FurnitureSounds.Kind.Beep, node.HighlightRoot.position, 0.8f);
            ShowCodeOnPhone(s);
            sent = true;
        }
        if (sent) Toast("Beep. A new code is on its way to your phone.", 3f);
        return sent;
    }

    // ---------- Examine mode (2026-12-17) ----------

    /// <summary>
    /// Takes a small piece of evidence in hand (ExamineView). With a back text the clue only counts once the player has
    /// turned it over; without one it counts as soon as it is in hand. Locked or not-yet-available elements use the
    /// normal flow (rattle, lock panel). Returns false when examine mode can't be used.
    /// </summary>
    bool TryExamine(PuzzleNode node, PuzzleElement e)
    {
        bool opened = State.IsOpened(e.id);
        if (!opened && (e.IsLocked || !Engine.AllMet(e.requires))) return false;
        bool hasBack = !string.IsNullOrEmpty(e.backText);
        var docs = new StringBuilder();
        foreach (var reward in e.rewards)
            if (reward != null && reward.type == PuzzleRewardType.AddEvidence)
                docs.Append(docs.Length > 0 ? "\n\n" : "").Append($"<b>{reward.title}</b>\n{Engine.Text(reward.body)}");
        string flavour = Engine.Text(e.flavourText);
        string front = hasBack ? flavour : flavour + (docs.Length > 0 ? (flavour.Length > 0 ? "\n\n" : "") + docs : "");
        string back = hasBack ? Engine.Text(e.backText) + (docs.Length > 0 ? "\n\n" + docs : "") : "";
        string name = string.IsNullOrEmpty(e.displayName) ? "Evidence" : Capitalise(e.displayName);
        var req = new ExamineView.Request
        {
            title = name,
            front = front,
            back = back,
            photo = e.displayName != null && e.displayName.Contains("photo"),
            from = Centre(node.HighlightRoot),
            onBackSeen = () => { if (!State.IsOpened(e.id)) RevealExamined(node, e); },
            onClosed = full =>
            {
                if (!full) return;
                // READ: the full-size reader shows both sides, so it counts as having looked at everything.
                if (!State.IsOpened(e.id)) RevealExamined(node, e);
                var pages = new List<DocumentReaderUI.Page>();
                if (front.Length > 0) pages.Add(new DocumentReaderUI.Page("Front", front));
                if (back.Length > 0) pages.Add(new DocumentReaderUI.Page("Back", back));
                if (pages.Count > 0) DocumentReaderUI.Open("Evidence", name, pages);
            },
        };
        if (!ExamineView.Open(req)) return false;
        if (!opened && !hasBack) StartCoroutine(AfterRealtime(0.5f, () => { if (!State.IsOpened(e.id)) RevealExamined(node, e); }));
        return true;
    }

    /// <summary>The examined clue counts as found: rules applied, feedback given, no reader (the player just read it).</summary>
    void RevealExamined(PuzzleNode node, PuzzleElement e)
    {
        var r = Engine.Use(e.id);
        if (r.outcome != PuzzleEngine.Outcome.Opened) return;
        if (node != null) node.ShowOpened(true);
        if (IsKeyFind(r)) InvestigationFeedback.KeyMoment();
        Reveal(r, false);
    }

    static System.Collections.IEnumerator AfterRealtime(float seconds, Action then)
    {
        yield return new WaitForSecondsRealtime(seconds);
        then?.Invoke();
    }

    static Vector3 Centre(Transform t)
    {
        bool any = false;
        var b = new Bounds(t.position, Vector3.zero);
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (r.GetComponentInParent<Canvas>() != null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b.center;
    }


    /// <summary>Choose Item locks (2026-12-17): the player picks which carried item to use.</summary>
    void OpenItemPicker(PuzzleNode node, PuzzleElement e)
    {
        var items = new List<(string id, string name, string desc)>();
        foreach (var id in State.Items)
        {
            var it = puzzleSet.Item(id);
            items.Add((id, Engine.ItemName(id), it != null ? it.description : ""));
        }
        string what = string.IsNullOrEmpty(e.displayName) ? "this" : $"the {e.displayName}";
        InvestigationFeedback.FocusIn();
        ItemPickerUI.Open($"What do you use on {what}?", items, pick =>
        {
            var r = Engine.UseWith(e.id, pick);
            switch (r.outcome)
            {
                case PuzzleEngine.Outcome.Opened:
                    Present(node, r);
                    break;
                case PuzzleEngine.Outcome.WrongItem:
                case PuzzleEngine.Outcome.Locked:
                case PuzzleEngine.Outcome.Blocked:
                    if (node != null && node.Openable != null) node.Openable.Rattle();
                    FurnitureSounds.Play2D(FurnitureSounds.Kind.Mismatch, 0.7f);
                    WrongItemUses++;
                    Toast(r.message, 4f);
                    break;
            }
        });
    }

    /// <summary>Wrong items tried at Choose Item locks this run (procedure slips; shown in the Case Report).</summary>
    public int WrongItemUses { get; private set; }
    /// <summary>Using something already opened: a moving piece closes (or opens again and shows its contents).</summary>
    void Revisit(PuzzleNode node, PuzzleElement e)
    {
        if (ResendOneTimeCode(e)) return;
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
        InvestigationFeedback.FocusIn();   // the view eases in while the panel is open (C4)
        var l = e.lockSpec;
        string title = string.IsNullOrEmpty(e.displayName) ? "Lock" : Capitalise(e.displayName);
        // The result is presented after the panel has closed (the reader can't open over another panel).
        PuzzleEngine.Result solved = null;
        void OnSolved() { if (solved != null) Present(node, solved); }

        if (l.type == PuzzleLockType.Select)
        {
            SelectLockUI.Open(l.screenApp, title, Engine.Text(l.instruction), l.rows, chosen =>
            {
                var r = Engine.Submit(e.id, string.Join("|", chosen));
                if (r.outcome == PuzzleEngine.Outcome.Opened) { solved = r; return (true, "That's it."); }
                return (false, r.message);
            }, OnSolved);
            return;
        }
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
                if (CodeExpired(l.secretId)) return (false, "That code has expired. Scan your badge again for a new one.");
                // Lockout after too many wrong tries (2026-12-17, Level 2): real systems slow guessers down.
                if (lockedUntil.TryGetValue(e.id, out float until) && Time.unscaledTime < until)
                    return (false, $"Too many wrong tries. Locked for {Mathf.CeilToInt(until - Time.unscaledTime)} more seconds.");
                var r = Engine.Submit(e.id, input);
                if (r.outcome == PuzzleEngine.Outcome.Opened)
                {
                    solved = r;
                    if (IsOneTime(l.secretId)) PhoneGlance.Hide();
                    if (l.lockoutAfter > 0)
                    {
                        int guesses = Engine.WrongTries(e.id) + 1;
                        State.AddNote(e.id + "#guesses", secretName ?? "Guesses",
                            $"You got in after <b>{guesses} {(guesses == 1 ? "guess" : "guesses")}</b>, using only what was on the desk. An attacker standing here could too.");
                    }
                    return (true, "UNLOCKED");
                }
                if (r.outcome == PuzzleEngine.Outcome.WrongInput && l.lockoutAfter > 0 && Engine.WrongTries(e.id) % l.lockoutAfter == 0)
                {
                    lockedUntil[e.id] = Time.unscaledTime + l.lockoutSeconds;
                    FurnitureSounds.Play2D(FurnitureSounds.Kind.LockedRattle, 0.8f);
                    return (false, $"{l.lockoutAfter} wrong tries: the account is locked for {Mathf.RoundToInt(l.lockoutSeconds)} seconds. Lockouts slow down people who guess passwords.");
                }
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
        if (IsKeyFind(r)) { InvestigationFeedback.KeyMoment(); yield return new WaitForSecondsRealtime(0.45f); }
        presenting = false;
        Reveal(r);
    }

    void Reveal(PuzzleEngine.Result r, bool showReader = true)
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
            // The arrival itself is announced by the device (QuizManager); the note becomes a short banner.
            foreach (var q in r.openedGates)
            {
                var g = puzzleSet.Gate(q);
                if (g != null && !string.IsNullOrEmpty(g.arrivalNote))
                    InvestigationFeedback.Show(InvestigationFeedback.BannerKind.Arrival, Engine.Text(g.arrivalNote));
            }
            GatesOpened?.Invoke(r.openedGates);
        }
        if (IsKeyFind(r))
        {
            var titles = new List<string>();
            foreach (var ev in r.newEvidence) titles.Add(ev.title);
            foreach (var i in r.newItems) titles.Add(Capitalise(Engine.ItemName(i)));
            InvestigationFeedback.Show(InvestigationFeedback.BannerKind.KeyEvidence, string.Join("  ·  ", titles),
                TouchMode.Pick($"Added to your Notebook {UIKit.Key("N")}. Cross-check it against what arrives.", "Added to your Notebook. Cross-check it against what arrives."));
        }

        SendOneTimeCodes(r.element);
        if (r.element.IsLocked && IsOneTime(r.element.lockSpec.secretId)) PhoneGlance.Hide();   // the code was used (or the step skipped)
        if (showReader && r.element != null && r.element.kind == PuzzleElementKind.Device) InvestigationFeedback.FocusIn();   // devices: lean in (C4)
        bool reader = showReader && ShowContents(r.element, r);
        string toast = sb.ToString().Trim();
        if (toast.Length == 0 && !reader && showReader && !string.IsNullOrEmpty(r.element.flavourText)) toast = Engine.Text(r.element.flavourText);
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

    /// <summary>A key element that just gave the player something new (evidence or an item).</summary>
    static bool IsKeyFind(PuzzleEngine.Result r) =>
        r != null && r.element != null && r.element.isKey && (r.newEvidence.Count > 0 || r.newItems.Count > 0);

    static string Capitalise(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);
}
