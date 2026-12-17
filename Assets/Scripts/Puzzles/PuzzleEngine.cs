using System;
using System.Collections.Generic;

/// <summary>
/// The rules of a room's puzzles, with no Unity scene dependency (PuzzleDirector presents the results; tests drive it
/// directly). Using an element goes: requirements -> lock -> open -> rewards. Opening also reveals any code fragment
/// hidden there and writes it into the Notebook.
/// </summary>
public class PuzzleEngine
{
    public enum Outcome
    {
        /// <summary>No such element (or it has no data).</summary>
        Nothing,
        /// <summary>A requirement is not met yet (Message says what is needed).</summary>
        Blocked,
        /// <summary>An item lock and the item is not carried.</summary>
        Locked,
        /// <summary>Code, password or sequence: the lock UI must ask the player.</summary>
        NeedsInput,
        /// <summary>Opened now (rewards applied).</summary>
        Opened,
        /// <summary>Was already open: show its contents again.</summary>
        AlreadyOpen,
        /// <summary>Wrong code / password / order.</summary>
        WrongInput,
        /// <summary>Choose Item lock: the player must pick which carried item to use (appended 2026-12-17).</summary>
        NeedsChoice,
        /// <summary>Choose Item lock: the chosen item is not the right one (Message says why).</summary>
        WrongItem,
    }

    /// <summary>What happened, for the presenter (toasts, reader, animations).</summary>
    public class Result
    {
        public Outcome outcome;
        public PuzzleElement element;
        public string message = "";
        /// <summary>Item used to open it (shown as "Used: brass key").</summary>
        public string usedItem;
        public readonly List<string> newItems = new List<string>();
        public readonly List<PuzzleEvidence> newEvidence = new List<PuzzleEvidence>();
        public readonly List<PuzzleNote> newNotes = new List<PuzzleNote>();
        /// <summary>Questions whose gate opened because of this step.</summary>
        public readonly List<string> openedGates = new List<string>();
    }

    public RoomPuzzleSet Set { get; }
    public PuzzleState State { get; }

    readonly Dictionary<string, string> secretValues = new Dictionary<string, string>();

    /// <summary>Wrong tries per element (not saved: a fresh session starts the hint count again).</summary>
    readonly Dictionary<string, int> wrongTries = new Dictionary<string, int>();

    /// <param name="isQuestionActive">Is this bank question active in the room? Null = assume yes. A gate whose
    /// question is not active is ignored (content edits can never lock a room).</param>
    public PuzzleEngine(RoomPuzzleSet set, PuzzleState state, Func<string, bool> isQuestionActive = null)
    {
        Set = set;
        State = state ?? new PuzzleState();
        QuestionFilter = isQuestionActive;
        ResolveSecrets();
    }

    /// <summary>Is this bank question active in the room? Null = assume yes (set by the director from the level).</summary>
    public Func<string, bool> QuestionFilter { get; set; }

    void ResolveSecrets()
    {
        secretValues.Clear();
        if (Set == null) return;
        var rng = new Random(State.Seed);
        foreach (var s in Set.secrets)
        {
            if (s == null || string.IsNullOrEmpty(s.id)) continue;
            secretValues[s.id] = s.randomizePerAttempt ? LockEvaluator.RandomValue(rng, Math.Max(1, s.length), s.charset) : (s.value ?? "");
        }
    }

    public string SecretValue(string id) => id != null && secretValues.TryGetValue(id, out var v) ? v : null;

    readonly Dictionary<string, int> issues = new Dictionary<string, int>();

    /// <summary>How many times a one-time code has been re-issued this run (0 = the first code).</summary>
    public int IssueCount(string secretId) => secretId != null && issues.TryGetValue(secretId, out int n) ? n : 0;

    /// <summary>
    /// A one-time code is sent again (2026-12-17: the Level 3 badge reader after the code expired): a randomised secret
    /// gets a new value, and found records and Notebook notes that show it are rewritten. Fixed secrets keep their value.
    /// Returns the new value (null if there is no such secret).
    /// </summary>
    public string ReissueSecret(string secretId)
    {
        var s = Set != null ? Set.Secret(secretId) : null;
        if (s == null) return null;
        if (!s.randomizePerAttempt) return SecretValue(secretId);
        int n = IssueCount(secretId) + 1;
        issues[secretId] = n;
        string old = SecretValue(secretId);
        var rng = new Random(unchecked(State.Seed + 7919 * n + secretId.GetHashCode()));
        string v;
        int guard = 0;
        do v = LockEvaluator.RandomValue(rng, Math.Max(1, s.length), s.charset);
        while (v == old && ++guard < 8);
        secretValues[secretId] = v;

        string token = "{secret:" + secretId;
        foreach (var e in Set.elements)
            if (e != null)
                foreach (var reward in e.rewards)
                    if (reward != null && reward.type == PuzzleRewardType.AddEvidence && (reward.body ?? "").Contains(token))
                        State.UpdateEvidence(reward.Key, Text(reward.body));
        foreach (var f in s.fragments)
            if (f != null && f.index < 0 && State.HasFragment(s.id, f.Slot))
                State.UpdateNote($"{s.id}#{f.Slot}", Text(f.text));
        return v;
    }

    /// <summary>Fills {secret:...} tokens.</summary>
    public string Text(string s) => LockEvaluator.Resolve(s, SecretValue);

    public string ItemName(string itemId)
    {
        var item = Set != null ? Set.Item(itemId) : null;
        return item != null && !string.IsNullOrEmpty(item.displayName) ? item.displayName : itemId;
    }

    // ---------- Conditions ----------

    public bool Met(PuzzleCondition c)
    {
        if (c == null || string.IsNullOrEmpty(c.id)) return true;
        switch (c.type)
        {
            case PuzzleConditionType.HasItem: return State.EverHad(c.id);
            case PuzzleConditionType.Flag: return State.HasFlag(c.id);
            case PuzzleConditionType.ElementOpened: return State.IsOpened(c.id);
            case PuzzleConditionType.QuestionAnswered: return State.IsAnswered(c.id) || !QuestionActive(c.id);
            default: return true;
        }
    }

    public bool AllMet(List<PuzzleCondition> list)
    {
        if (list == null) return true;
        foreach (var c in list) if (!Met(c)) return false;
        return true;
    }

    bool QuestionActive(string id) => QuestionFilter == null || QuestionFilter(id);

    // ---------- Question gates ----------

    /// <summary>True if the question may be delivered: no gate, gate met, or its question isn't active here.</summary>
    public bool IsQuestionOpen(string questionId)
    {
        var gate = Set != null ? Set.Gate(questionId) : null;
        return gate == null || AllMet(gate.requires);
    }

    public bool HasGate(string questionId) => Set != null && Set.Gate(questionId) != null;

    List<string> OpenGates()
    {
        var list = new List<string>();
        if (Set == null) return list;
        foreach (var g in Set.gates) if (g != null && !string.IsNullOrEmpty(g.questionId) && AllMet(g.requires)) list.Add(g.questionId);
        return list;
    }

    // ---------- Objectives ----------

    /// <summary>The first objective that is not complete yet (null when all are done or there are none).</summary>
    public PuzzleObjective CurrentObjective()
    {
        if (Set == null) return null;
        foreach (var o in Set.objectives)
            if (o != null && !AllMet(o.completeWhen)) return o;
        return null;
    }

    /// <summary>The first focus element of the objective the player can act on now (not opened, requirements met).</summary>
    public PuzzleElement NextFocus(PuzzleObjective o)
    {
        if (o == null || o.focusElements == null) return null;
        foreach (var id in o.focusElements)
        {
            var e = Set.Element(id);
            if (e != null && !State.IsOpened(id) && AllMet(e.requires)) return e;
        }
        return null;
    }

    // ---------- Using an element ----------

    /// <summary>Static status for the prompt: null if usable, otherwise a short reason ("Locked", "4-digit code").</summary>
    public string LockStatus(string elementId)
    {
        var e = Set != null ? Set.Element(elementId) : null;
        if (e == null || State.IsOpened(elementId)) return null;
        if (!AllMet(e.requires)) return string.IsNullOrEmpty(e.requiresHint) ? "Not yet: something else comes first" : e.requiresHint;
        if (!e.IsLocked) return null;
        var l = e.lockSpec;
        switch (l.type)
        {
            case PuzzleLockType.Key when e.chooseItem:
            case PuzzleLockType.RequiresItem when e.chooseItem: return State.Items.Count > 0 ? "Choose an item to use" : "Needs something";
            case PuzzleLockType.Key: return State.HasItem(l.itemId) ? null : $"Locked: needs {Article(ItemName(l.itemId))}";
            case PuzzleLockType.RequiresItem: return State.HasItem(l.itemId) ? null : $"Needs {Article(ItemName(l.itemId))}";
            case PuzzleLockType.Code: return $"{SecretLength(l.secretId)}-digit code";
            case PuzzleLockType.Password: return "Password";
            case PuzzleLockType.Sequence: return "Put in order";
            case PuzzleLockType.Select: return "Flag what doesn't fit";
            default: return null;
        }
    }

    public int SecretLength(string secretId) => SecretValue(secretId)?.Length ?? 0;

    /// <summary>The player pressed E on this element.</summary>
    string chosenItem;

    /// <summary>Choose Item lock: uses the element with the item the player picked (see Outcome.NeedsChoice).</summary>
    public Result UseWith(string elementId, string itemId)
    {
        chosenItem = string.IsNullOrEmpty(itemId) || !State.HasItem(itemId) ? null : itemId;
        try { return Use(elementId); }
        finally { chosenItem = null; }
    }

    public Result Use(string elementId)
    {
        var r = new Result { element = Set != null ? Set.Element(elementId) : null };
        var e = r.element;
        if (e == null) { r.outcome = Outcome.Nothing; return r; }
        if (State.IsOpened(e.id)) { r.outcome = Outcome.AlreadyOpen; return r; }
        if (!AllMet(e.requires))
        {
            r.outcome = Outcome.Blocked;
            r.message = string.IsNullOrEmpty(e.requiresHint) ? "You can't use this yet." : Text(e.requiresHint);
            return r;
        }
        if (e.IsLocked)
        {
            var l = e.lockSpec;
            if (l.IsItemLock)
            {
                if (e.chooseItem)
                {
                    // 2026-12-17: the player decides what to use; nothing is used automatically.
                    if (chosenItem == null)
                    {
                        if (State.Items.Count == 0)
                        {
                            r.outcome = Outcome.Locked;
                            r.message = l.type == PuzzleLockType.Key ? "Locked. It needs something you haven't found yet." : "You need something for this that you haven't found yet.";
                            return r;
                        }
                        r.outcome = Outcome.NeedsChoice;
                        return r;
                    }
                    if (chosenItem != l.itemId)
                    {
                        r.outcome = Outcome.WrongItem;
                        r.usedItem = chosenItem;
                        r.message = !string.IsNullOrEmpty(l.wrongItemText) ? Text(l.wrongItemText) : $"The {ItemName(chosenItem)} doesn't work here.";
                        return r;
                    }
                }
                if (!State.HasItem(l.itemId))
                {
                    r.outcome = Outcome.Locked;
                    r.message = l.type == PuzzleLockType.Key
                        ? $"Locked. It needs {Article(ItemName(l.itemId))}."
                        : $"You need {Article(ItemName(l.itemId))} for this.";
                    return r;
                }
                r.usedItem = l.itemId;
                if (l.consumeItem) State.UseItem(l.itemId);
            }
            else if (l.NeedsInput)
            {
                r.outcome = Outcome.NeedsInput;
                return r;
            }
        }
        Open(e, r);
        return r;
    }

    /// <summary>Code / password typed, or sequence order joined (see <see cref="SubmitOrder"/>).</summary>
    public Result Submit(string elementId, string input)
    {
        var r = new Result { element = Set != null ? Set.Element(elementId) : null };
        var e = r.element;
        if (e == null || !e.IsLocked || !e.lockSpec.NeedsInput) { r.outcome = Outcome.Nothing; return r; }
        if (State.IsOpened(e.id)) { r.outcome = Outcome.AlreadyOpen; return r; }
        if (!AllMet(e.requires)) { r.outcome = Outcome.Blocked; r.message = Text(e.requiresHint); return r; }

        var l = e.lockSpec;
        bool ok = l.type == PuzzleLockType.Select ? LockEvaluator.CheckSelection(l.rows, (input ?? "").Split('|'))
                : l.type == PuzzleLockType.Code ? LockEvaluator.CheckCode(SecretValue(l.secretId), input)
                : l.type == PuzzleLockType.Password ? LockEvaluator.CheckPassword(SecretValue(l.secretId), input, l.caseSensitive)
                : LockEvaluator.CheckSequence(l.sequence, (input ?? "").Split('|'));
        if (!ok)
        {
            wrongTries.TryGetValue(e.id, out int n);
            wrongTries[e.id] = n + 1;
            r.outcome = Outcome.WrongInput;
            r.message = l.type == PuzzleLockType.Select ? SelectMessage(l, input) : WrongInputMessage(e, n + 1);
            return r;
        }
        Open(e, r);
        return r;
    }

    public Result SubmitOrder(string elementId, IList<string> order) => Submit(elementId, string.Join("|", order));

    public int WrongTries(string elementId) => elementId != null && wrongTries.TryGetValue(elementId, out int n) ? n : 0;

    /// <summary>Select lock: says how close the flags are, never which rows are wrong.</summary>
    static string SelectMessage(PuzzleLock l, string input)
    {
        var (right, wrong, total) = LockEvaluator.ScoreSelection(l.rows, (input ?? "").Split('|'));
        if (right + wrong == 0) return "Flag the rows that look wrong first.";
        if (wrong > 0 && right == total) return $"You found all {total}, but {wrong} of your flags {(wrong == 1 ? "is" : "are")} normal activity.";
        if (wrong > 0) return $"{wrong} of your flags {(wrong == 1 ? "is" : "are")} normal activity. Check each row against what you know.";
        return $"Good so far: {right} of {total} found. Something else here doesn't fit.";
    }

    /// <summary>After 3 wrong tries: how many clues have been found, never the value.</summary>
    string WrongInputMessage(PuzzleElement e, int tries)
    {
        var l = e.lockSpec;
        if (tries < 3) return l.type == PuzzleLockType.Sequence ? "That order isn't right." : "That isn't it.";
        if (l.type == PuzzleLockType.Sequence) return "Not yet. Look closely at the details on each card.";
        var s = Set.Secret(l.secretId);
        int total = 0, found = 0;
        if (s != null)
            foreach (var f in s.fragments)
            {
                if (f == null) continue;
                total++;
                if (State.HasFragment(s.id, f.Slot)) found++;
            }
        if (total == 0) return "That isn't it. Look around the room for clues.";
        return found < total
            ? $"That isn't it. You've found {found} of {total} clues. Check your Notebook (N)."
            : "That isn't it. You have every clue: check your Notebook (N) for the order.";
    }

    /// <summary>Skips a step after the last hint: opens it as if solved (rewards included).</summary>
    public Result Skip(string elementId)
    {
        var r = new Result { element = Set != null ? Set.Element(elementId) : null };
        if (r.element == null || State.IsOpened(elementId)) { r.outcome = r.element == null ? Outcome.Nothing : Outcome.AlreadyOpen; return r; }
        State.MarkSkipped(elementId);
        if (r.element.IsLocked && r.element.lockSpec.IsItemLock && r.element.lockSpec.consumeItem) State.UseItem(r.element.lockSpec.itemId);
        Open(r.element, r);
        return r;
    }

    /// <summary>Records an answered question (right or wrong) and reports gates it opened.</summary>
    public List<string> MarkAnswered(string questionId)
    {
        var before = OpenGates();
        State.MarkAnswered(questionId);
        var after = OpenGates();
        after.RemoveAll(before.Contains);
        return after;
    }

    void Open(PuzzleElement e, Result r)
    {
        var gatesBefore = OpenGates();
        r.outcome = Outcome.Opened;
        State.MarkOpened(e.id);

        foreach (var reward in e.rewards)
        {
            if (reward == null) continue;
            switch (reward.type)
            {
                case PuzzleRewardType.GiveItem:
                    if (State.AddItem(reward.id)) r.newItems.Add(reward.id);
                    break;
                case PuzzleRewardType.SetFlag:
                    State.SetFlag(reward.id);
                    break;
                case PuzzleRewardType.AddEvidence:
                    if (State.AddEvidence(reward.Key, Text(reward.title), Text(reward.body)))
                        r.newEvidence.Add(State.Evidence[State.Evidence.Count - 1]);
                    break;
                case PuzzleRewardType.NoteText:
                    if (State.AddNote(reward.Key, Text(reward.title), Text(reward.body)))
                        r.newNotes.Add(State.Notes[State.Notes.Count - 1]);
                    break;
            }
        }

        // Code fragments hidden at this element go into the Notebook.
        foreach (var s in Set.secrets)
        {
            if (s == null) continue;
            foreach (var f in s.fragments)
            {
                if (f == null || f.elementId != e.id || !State.RevealFragment(s.id, f.Slot)) continue;
                string name = string.IsNullOrEmpty(s.displayName) ? s.id : s.displayName;
                string text = f.index < 0
                    ? Text(f.text)
                    : $"{(string.IsNullOrEmpty(f.label) ? LockEvaluator.Ordinal(f.index) + " character" : f.label)}: <b>{Text($"{{secret:{s.id}:{f.index}}}")}</b>";
                if (State.AddNote($"{s.id}#{f.Slot}", name, text)) r.newNotes.Add(State.Notes[State.Notes.Count - 1]);
            }
        }

        var gatesAfter = OpenGates();
        gatesAfter.RemoveAll(gatesBefore.Contains);
        r.openedGates.AddRange(gatesAfter);
    }

    static string Article(string noun)
    {
        if (string.IsNullOrEmpty(noun)) return "something";
        char c = char.ToLowerInvariant(noun[0]);
        return ("aeiou".IndexOf(c) >= 0 ? "an " : "a ") + noun;
    }
}
