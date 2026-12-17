using System;
using System.Collections.Generic;

/// <summary>A document found in the room (shown in the reader and listed in the Notebook).</summary>
[Serializable]
public class PuzzleEvidence
{
    public string key = "", title = "", body = "";
}

/// <summary>A line in the Investigation Notebook (code digits, password hints, key facts).</summary>
[Serializable]
public class PuzzleNote
{
    public string key = "", title = "", text = "";
}

/// <summary>Saved puzzle progress for one room (JsonUtility-friendly: lists only).</summary>
[Serializable]
public class PuzzleProgress
{
    public string levelId = "";
    /// <summary>UTC ticks when saved (a save older than RESET PROGRESS is ignored).</summary>
    public long savedUtc;
    /// <summary>Seed for randomised codes, so a resumed room keeps the same codes.</summary>
    public int seed;
    public List<string> flags = new List<string>();
    public List<string> items = new List<string>();
    public List<string> usedItems = new List<string>();
    public List<string> opened = new List<string>();
    public List<string> fragments = new List<string>();
    public List<string> answered = new List<string>();
    public List<string> skipped = new List<string>();
    public List<PuzzleEvidence> evidence = new List<PuzzleEvidence>();
    public List<PuzzleNote> notes = new List<PuzzleNote>();
    public int hintsUsed;
}

/// <summary>
/// The run state of a room's puzzles: flags, carried items, opened elements, found code fragments, answered questions,
/// evidence and notebook lines. Plain C# (no Unity objects) so it can be tested and saved directly.
/// Every change raises <see cref="Changed"/>; methods return true only when something actually changed.
/// </summary>
public class PuzzleState
{
    public event Action Changed;

    readonly HashSet<string> flags = new HashSet<string>();
    readonly List<string> items = new List<string>();
    readonly HashSet<string> usedItems = new HashSet<string>();
    readonly HashSet<string> opened = new HashSet<string>();
    readonly HashSet<string> fragments = new HashSet<string>();
    readonly HashSet<string> answered = new HashSet<string>();
    readonly HashSet<string> skipped = new HashSet<string>();
    readonly List<PuzzleEvidence> evidence = new List<PuzzleEvidence>();
    readonly List<PuzzleNote> notes = new List<PuzzleNote>();

    public int Seed { get; set; }
    public int HintsUsed { get; private set; }

    public IReadOnlyList<string> Items => items;
    public IReadOnlyList<PuzzleEvidence> Evidence => evidence;
    public IReadOnlyList<PuzzleNote> Notes => notes;
    public int OpenedCount => opened.Count;

    // ---------- Queries ----------

    public bool HasFlag(string f) => !string.IsNullOrEmpty(f) && flags.Contains(f);
    /// <summary>Carried now (a used-up key is no longer carried).</summary>
    public bool HasItem(string id) => !string.IsNullOrEmpty(id) && items.Contains(id);
    /// <summary>Was ever picked up (also true after it was used up).</summary>
    public bool EverHad(string id) => HasItem(id) || (!string.IsNullOrEmpty(id) && usedItems.Contains(id));
    public bool IsOpened(string elementId) => !string.IsNullOrEmpty(elementId) && opened.Contains(elementId);
    public bool IsSkipped(string elementId) => !string.IsNullOrEmpty(elementId) && skipped.Contains(elementId);
    public bool HasFragment(string secretId, string slot) => fragments.Contains(FragmentKey(secretId, slot));
    public bool IsAnswered(string questionId) => !string.IsNullOrEmpty(questionId) && answered.Contains(questionId);

    static string FragmentKey(string secretId, string slot) => secretId + "#" + slot;

    // ---------- Changes ----------

    public bool SetFlag(string f) => !string.IsNullOrEmpty(f) && flags.Add(f) && Raise();

    public bool AddItem(string id)
    {
        if (string.IsNullOrEmpty(id) || items.Contains(id) || usedItems.Contains(id)) return false;
        items.Add(id);
        return Raise();
    }

    /// <summary>Uses an item up (it leaves the inventory but still counts as found).</summary>
    public bool UseItem(string id)
    {
        if (!items.Remove(id)) return false;
        usedItems.Add(id);
        return Raise();
    }

    public bool MarkOpened(string elementId) => !string.IsNullOrEmpty(elementId) && opened.Add(elementId) && Raise();
    public bool MarkSkipped(string elementId) => !string.IsNullOrEmpty(elementId) && skipped.Add(elementId) && Raise();
    public bool RevealFragment(string secretId, string slot) => !string.IsNullOrEmpty(secretId) && fragments.Add(FragmentKey(secretId, slot)) && Raise();
    public bool MarkAnswered(string questionId) => !string.IsNullOrEmpty(questionId) && answered.Add(questionId) && Raise();

    public bool AddEvidence(string key, string title, string body)
    {
        if (string.IsNullOrEmpty(key) || evidence.Exists(e => e.key == key)) return false;
        evidence.Add(new PuzzleEvidence { key = key, title = title ?? "", body = body ?? "" });
        return Raise();
    }

    /// <summary>Rewrites a found record's text (a re-issued one-time code). False if it hasn't been found.</summary>
    public bool UpdateEvidence(string key, string body)
    {
        var e = evidence.Find(x => x.key == key);
        if (e == null || e.body == body) return false;
        e.body = body ?? "";
        return Raise();
    }

    /// <summary>Rewrites a Notebook note's text (a re-issued one-time code). False if there is no such note.</summary>
    public bool UpdateNote(string key, string text)
    {
        var n = notes.Find(x => x.key == key);
        if (n == null || n.text == text) return false;
        n.text = text ?? "";
        return Raise();
    }

    /// <summary>Drops saved evidence the room can no longer give (after a content redesign). Returns how many were removed.</summary>
    public int PruneEvidence(Func<string, bool> keep)
    {
        if (keep == null) return 0;
        int n = evidence.RemoveAll(e => !keep(e.key));
        if (n > 0) Raise();
        return n;
    }

    /// <summary>Drops saved Notebook notes the room can no longer give (after a content redesign).</summary>
    public int PruneNotes(Func<string, bool> keep)
    {
        if (keep == null) return 0;
        int n = notes.RemoveAll(x => !keep(x.key));
        if (n > 0) Raise();
        return n;
    }

    public bool AddNote(string key, string title, string text)
    {
        if (string.IsNullOrEmpty(key) || notes.Exists(n => n.key == key)) return false;
        notes.Add(new PuzzleNote { key = key, title = title ?? "", text = text ?? "" });
        return Raise();
    }

    public void CountHint() { HintsUsed++; Raise(); }

    bool Raise() { Changed?.Invoke(); return true; }

    // ---------- Save / load ----------

    public PuzzleProgress ToProgress(string levelId)
    {
        var p = new PuzzleProgress { levelId = levelId ?? "", seed = Seed, hintsUsed = HintsUsed };
        p.flags.AddRange(flags);
        p.items.AddRange(items);
        p.usedItems.AddRange(usedItems);
        p.opened.AddRange(opened);
        p.fragments.AddRange(fragments);
        p.answered.AddRange(answered);
        p.skipped.AddRange(skipped);
        foreach (var e in evidence) p.evidence.Add(new PuzzleEvidence { key = e.key, title = e.title, body = e.body });
        foreach (var n in notes) p.notes.Add(new PuzzleNote { key = n.key, title = n.title, text = n.text });
        return p;
    }

    /// <summary>Replaces this state with saved progress (null = a clean state). Raises Changed once.</summary>
    public void Load(PuzzleProgress p)
    {
        flags.Clear(); items.Clear(); usedItems.Clear(); opened.Clear(); fragments.Clear();
        answered.Clear(); skipped.Clear(); evidence.Clear(); notes.Clear();
        HintsUsed = 0;
        if (p != null)
        {
            Seed = p.seed;
            HintsUsed = Math.Max(0, p.hintsUsed);
            AddAll(flags, p.flags);
            if (p.items != null) foreach (var i in p.items) if (!string.IsNullOrEmpty(i) && !items.Contains(i)) items.Add(i);
            AddAll(usedItems, p.usedItems);
            AddAll(opened, p.opened);
            AddAll(fragments, p.fragments);
            AddAll(answered, p.answered);
            AddAll(skipped, p.skipped);
            if (p.evidence != null) foreach (var e in p.evidence) if (e != null && !string.IsNullOrEmpty(e.key)) evidence.Add(e);
            if (p.notes != null) foreach (var n in p.notes) if (n != null && !string.IsNullOrEmpty(n.key)) notes.Add(n);
        }
        Raise();
    }

    static void AddAll(HashSet<string> set, List<string> list)
    {
        if (list == null) return;
        foreach (var s in list) if (!string.IsNullOrEmpty(s)) set.Add(s);
    }
}
