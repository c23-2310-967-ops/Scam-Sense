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
    public PuzzleHintTuning hints = new PuzzleHintTuning();

    public PuzzleElement Element(string id) => string.IsNullOrEmpty(id) ? null : elements.Find(e => e != null && e.id == id);
    public PuzzleItem Item(string id) => string.IsNullOrEmpty(id) ? null : items.Find(i => i != null && i.id == id);
    public CodeSecret Secret(string id) => string.IsNullOrEmpty(id) ? null : secrets.Find(s => s != null && s.id == id);
    public QuestionGate Gate(string questionId) => string.IsNullOrEmpty(questionId) ? null : gates.Find(g => g != null && g.questionId == questionId);
}
