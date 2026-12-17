using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// All puzzle content for one room: items, elements (furniture), codes, question gates, objectives and hint timing.
/// Change puzzles here (or by re-running the room's builder) without touching any script.
/// Create more with Assets > Create > Scam Sense > Puzzles > Room Puzzle Set. Check one with
/// Tools > Scam Sense > Escape Room > Validate Puzzle Sets.
/// </summary>
[CreateAssetMenu(fileName = "RoomPuzzleSet", menuName = "Scam Sense/Puzzles/Room Puzzle Set")]
public class RoomPuzzleSet : ScriptableObject
{
    [Tooltip("The level this set belongs to (LevelDefinition.levelId), e.g. level_1.")]
    public string levelId = "";
    [Tooltip("One line for teachers: what the room's puzzles are about.")]
    [TextArea(1, 3)] public string summary = "";
    [Tooltip("Shown once when the room's questions begin (after the briefing): the investigation's starting situation.")]
    [TextArea(1, 3)] public string introTip = "";

    public List<PuzzleItem> items = new List<PuzzleItem>();
    public List<PuzzleElement> elements = new List<PuzzleElement>();
    public List<CodeSecret> secrets = new List<CodeSecret>();
    public List<QuestionGate> gates = new List<QuestionGate>();
    public List<PuzzleObjective> objectives = new List<PuzzleObjective>();
    [Tooltip("Which room evidence proves which question's answer (\"cite your evidence\"). Optional per question.")]
    public List<EvidenceCitation> citations = new List<EvidenceCitation>();
    [Tooltip("The Case Report that closes the room: the player names the incident, shows the evidence and decides the response.")]
    public CaseReport caseReport = new CaseReport();
    public PuzzleHintTuning hints = new PuzzleHintTuning();
    [Tooltip("What a trusted scam leaves in the room (2026-12-17): a record on the board and in the Case Report. Never the score.")]
    public RoomConsequence consequence = new RoomConsequence();

    public PuzzleElement Element(string id) => string.IsNullOrEmpty(id) ? null : elements.Find(e => e != null && e.id == id);
    public PuzzleItem Item(string id) => string.IsNullOrEmpty(id) ? null : items.Find(i => i != null && i.id == id);
    public CodeSecret Secret(string id) => string.IsNullOrEmpty(id) ? null : secrets.Find(s => s != null && s.id == id);
    public QuestionGate Gate(string questionId) => string.IsNullOrEmpty(questionId) ? null : gates.Find(g => g != null && g.questionId == questionId);

    /// <summary>Gate ids "slot1", "slot2"... stand for the 1st, 2nd... question drawn for the attempt (PuzzleDirector.BindSlots).</summary>
    public const string SlotPrefix = "slot";

    public static string Slot(int n) => SlotPrefix + n;

    /// <summary>1-based slot number, or 0 if <paramref name="id"/> is a real question id.</summary>
    public static int SlotNumber(string id) =>
        id != null && id.StartsWith(SlotPrefix, System.StringComparison.Ordinal) && int.TryParse(id.Substring(SlotPrefix.Length), out int n) && n > 0 ? n : 0;

    public static bool UsesSlots(RoomPuzzleSet set) => set != null && set.gates.Exists(g => g != null && SlotNumber(g.questionId) > 0);

    /// <summary>True if slot <paramref name="slot"/>'s gate waits for <paramref name="elementId"/> (it is opened, or a flag it sets).</summary>
    public static bool SlotWaitsFor(RoomPuzzleSet set, int slot, string elementId)
    {
        var g = set != null ? set.Gate(Slot(slot)) : null;
        var e = set != null ? set.Element(elementId) : null;
        if (g == null || e == null) return false;
        return g.requires.Exists(c => c != null &&
            ((c.type == PuzzleConditionType.ElementOpened && c.id == elementId) ||
             (c.type == PuzzleConditionType.Flag && e.rewards.Exists(r => r != null && r.type == PuzzleRewardType.SetFlag && r.id == c.id))));
    }

    /// <summary>
    /// The drawn questions in slot order, with each question that needs a locked element (an email or web page on a
    /// locked computer) moved into a slot that waits for that element: it swaps with the nearest later question that
    /// doesn't need it. Everything else keeps the draw's order (Easy, then Medium, then Hard). A question pinned to its
    /// slot (<paramref name="pinned"/>: 1-based slot, question id) never moves and is never swapped out.
    /// </summary>
    public static List<string> ArrangeForLocks(RoomPuzzleSet set, IList<string> ids, System.Func<string, bool> needsLock, ICollection<string> lockElements,
                                               System.Func<int, string, bool> pinned = null)
    {
        var list = new List<string>(ids ?? new string[0]);
        if (set == null || needsLock == null || lockElements == null || lockElements.Count == 0) return list;
        bool Waits(int i) { foreach (var e in lockElements) if (SlotWaitsFor(set, i + 1, e)) return true; return false; }
        bool Pinned(int i) => pinned != null && pinned(i + 1, list[i]);
        for (int k = 0; k < list.Count; k++)
        {
            if (!needsLock(list[k]) || Waits(k) || Pinned(k)) continue;
            for (int j = k + 1; j < list.Count; j++)
                if (Waits(j) && !needsLock(list[j]) && !Pinned(j)) { (list[k], list[j]) = (list[j], list[k]); break; }
        }
        return list;
    }
}
