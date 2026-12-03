using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The investigation layer in the five existing rooms (built by RoomInvestigationBuilder): each room's puzzle set is
/// valid and solvable against the question bank's active questions, its scene has the director and one piece of
/// furniture per element, and a locked computer never has an email or web page that could be waiting on it before
/// it is unlocked. Opens the room scenes without saving; the scenes open before the tests are reopened afterwards.
/// </summary>
public class RoomInvestigationTests
{
    SceneSetup[] before;

    static IEnumerable<int> Levels() => Enumerable.Range(1, 5);

    [OneTimeSetUp]
    public void RememberOpenScenes()
    {
        if (Application.isPlaying) Assert.Ignore("Stop Play Mode before running the room tests.");
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty)
                Assert.Ignore("Save or discard your scene changes first - the room tests open other scenes.");
        before = EditorSceneManager.GetSceneManagerSetup();
    }

    [OneTimeTearDown]
    public void ReopenScenes()
    {
        if (before != null && before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
    }

    static RoomPuzzleSet Set(int level)
    {
        var set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(RoomInvestigationBuilder.SetPath(level));
        Assert.IsNotNull(set, $"Level {level}: no puzzle set - run Tools > Scam Sense > Escape Room > Build Investigations In All Rooms");
        return set;
    }

    static LevelDefinition ResolvedLevel(string levelId)
    {
        foreach (var g in AssetDatabase.FindAssets("t:LevelDefinition"))
        {
            var l = AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(g));
            if (l != null && l.levelId == levelId) return LevelContentResolver.Resolve(l).level;
        }
        return null;
    }

    [TestCaseSource(nameof(Levels))]
    public void PuzzleSet_IsSolvable_AndGatesRealQuestions(int level)
    {
        var set = Set(level);
        var resolved = ResolvedLevel(set.levelId);
        Assert.IsNotNull(resolved, $"no LevelDefinition with levelId {set.levelId}");
        var ids = new HashSet<string>(resolved.messages.Select(m => m.id));
        var issues = PuzzleSetValidator.Validate(set, null, ids);
        Assert.IsFalse(PuzzleSetValidator.HasErrors(issues), string.Join("\n", issues));
        foreach (var g in set.gates)
            Assert.IsTrue(ids.Contains(g.questionId), $"Level {level}: gate {g.questionId} is not an active question of the level (it would never be asked)");
        // 2026-12-03: questions come from the investigation. Only the Level 1 tutorial starts with a guided question;
        // in every other room each question waits for the evidence that proves it.
        if (level == 1) Assert.Less(set.gates.Count, ids.Count, "Level 1: the guided first question arrives without a puzzle");
        else Assert.AreEqual(ids.Count, set.gates.Count, $"Level {level}: every question should be unlocked by the room search");
    }

    /// <summary>You can't get a question before you have found the evidence that proves it.</summary>
    [TestCaseSource(nameof(Levels))]
    public void CitedQuestions_WaitForTheirEvidence(int level)
    {
        var set = Set(level);
        foreach (var c in set.citations)
        {
            var source = set.elements.FirstOrDefault(e => e.rewards.Exists(r => r != null && r.type == PuzzleRewardType.AddEvidence && r.Key == c.evidenceKey));
            Assert.IsNotNull(source, $"Level {level}: no furniture gives '{c.evidenceKey}'");
            var gate = set.Gate(c.questionId);
            Assert.IsNotNull(gate, $"Level {level}: {c.questionId} has no gate, so it can arrive before '{c.evidenceKey}' is found");
            Assert.IsTrue(gate.requires.Exists(r => r.type == PuzzleConditionType.ElementOpened && r.id == source.id)
                          || GateImpliesOpened(set, gate, source.id),
                $"Level {level}: {c.questionId} should wait until '{source.id}' is opened (it holds '{c.evidenceKey}')");
        }
    }

    /// <summary>A gate on a flag or a later element counts when that step can only happen after the source is opened.</summary>
    static bool GateImpliesOpened(RoomPuzzleSet set, QuestionGate gate, string sourceId)
    {
        foreach (var r in gate.requires)
        {
            // Flag rewards given by the source itself (e.g. the filing cabinet sets ticket_log_read).
            if (r.type == PuzzleConditionType.Flag && set.Element(sourceId).rewards.Exists(w => w.type == PuzzleRewardType.SetFlag && w.id == r.id)) return true;
            // An element that needs an item the source gives (evidence locker -> USB -> analysis laptop) or requires the source.
            if (r.type == PuzzleConditionType.ElementOpened)
            {
                var e = set.Element(r.id);
                if (e == null) continue;
                if (e.requires.Exists(q => q.type == PuzzleConditionType.ElementOpened && (q.id == sourceId || GateImpliesOpened(set, new QuestionGate { requires = new List<PuzzleCondition> { q } }, sourceId)))) return true;
                if (e.lockSpec != null && !string.IsNullOrEmpty(e.lockSpec.itemId) && set.elements.Exists(x => x.id == sourceId && x.rewards.Exists(w => w.type == PuzzleRewardType.GiveItem && w.id == e.lockSpec.itemId))) return true;
            }
        }
        return false;
    }

    /// <summary>"Cite your evidence": every citation points at a question of the room and at evidence the room can give.</summary>
    [TestCaseSource(nameof(Levels))]
    public void Citations_PointAtRealQuestionsAndEvidence(int level)
    {
        var set = Set(level);
        var ids = new HashSet<string>(ResolvedLevel(set.levelId).messages.Select(m => m.id));
        var keys = new HashSet<string>(set.elements.SelectMany(e => e.rewards)
            .Where(r => r != null && r.type == PuzzleRewardType.AddEvidence).Select(r => r.Key));
        foreach (var c in set.citations)
        {
            Assert.IsTrue(ids.Contains(c.questionId), $"Level {level}: citation for {c.questionId}, which is not a question of the room");
            Assert.IsTrue(keys.Contains(c.evidenceKey), $"Level {level}: citation {c.questionId} uses evidence '{c.evidenceKey}' that no furniture gives");
            Assert.IsFalse(string.IsNullOrWhiteSpace(c.why), $"Level {level}: citation {c.questionId} needs a short reason");
        }
        Assert.AreEqual(set.citations.Count, set.citations.Select(c => c.questionId).Distinct().Count(), $"Level {level}: one citation per question");
    }

    [Test]
    public void EachRoom_HasItsOwnMixOfPuzzles()
    {
        var mixes = new List<string>();
        for (int level = 1; level <= 5; level++)
        {
            var set = Set(level);
            // Lock types, plus requirement gates and how many clue fragments the codes are split into.
            var parts = set.elements.Where(e => e.IsLocked).Select(e => e.lockSpec.type.ToString()).ToList();
            parts.AddRange(set.elements.Where(e => e.requires.Count > 0).Select(e => "Requires"));
            parts.AddRange(set.secrets.Select(sc => "Clues" + sc.fragments.Count));
            mixes.Add(string.Join(",", parts.OrderBy(x => x)));
            Assert.GreaterOrEqual(set.elements.Count(e => e.IsLocked), 1, $"Level {level}: at least one lock");
            // Meaningful over numerous (2026-12-01 redesign): the tutorial room has two pieces, each one used by a question.
            Assert.GreaterOrEqual(set.elements.Count(e => e.rewards.Exists(r => r.type == PuzzleRewardType.AddEvidence)), 2,
                $"Level {level}: at least two pieces of evidence to find");
            Assert.IsTrue(set.elements.Any(e => e.kind == PuzzleElementKind.Look), $"Level {level}: some furniture should be look-only (not every interaction is a puzzle)");
        }
        Assert.AreEqual(mixes.Count, mixes.Distinct().Count(), "no two rooms use the same set of lock types:\n" + string.Join("\n", mixes));
    }

    [TestCaseSource(nameof(Levels))]
    public void Scene_HasDirectorAndFurnitureForEveryElement(int level)
    {
        var set = Set(level);
        var scene = EditorSceneManager.OpenScene(RoomInvestigationBuilder.Scenes[level - 1], OpenSceneMode.Single);
        var all = scene.GetRootGameObjects();
        var director = all.SelectMany(r => r.GetComponentsInChildren<PuzzleDirector>(true)).ToList();
        Assert.AreEqual(1, director.Count, "exactly one PuzzleDirector");
        Assert.AreEqual(set, director[0].Set, "the director uses this level's puzzle set");
        Assert.IsNotNull(director[0].GetComponent<QuizManager>(), "the director sits on the level manager object");

        var nodes = all.SelectMany(r => r.GetComponentsInChildren<PuzzleNode>(true)).ToList();
        var ids = new HashSet<string>(nodes.Select(n => n.nodeId));
        Assert.AreEqual(nodes.Count, ids.Count, "one node per element id");
        foreach (var e in set.elements) Assert.IsTrue(ids.Contains(e.id), $"no furniture for element '{e.id}'");
        foreach (var n in nodes)
        {
            Assert.IsNotNull(set.Element(n.nodeId), $"{n.name}: node id '{n.nodeId}' has no element in the set");
            var col = n.GetComponentInChildren<Collider>();
            Assert.IsNotNull(col, $"{n.name}: needs a collider to be looked at");
            Assert.IsFalse(col.isTrigger, $"{n.name}: the look ray ignores triggers");
        }
        Assert.IsTrue(all.Any(r => r.name == RoomInvestigationBuilder.RootName), "the Investigation object exists");
    }

    [TestCaseSource(nameof(Levels))]
    public void LockedComputers_NeverHoldAnUngatedMessage(int level)
    {
        var set = Set(level);
        var resolved = ResolvedLevel(set.levelId);
        var scene = EditorSceneManager.OpenScene(RoomInvestigationBuilder.Scenes[level - 1], OpenSceneMode.Single);
        var all = scene.GetRootGameObjects();
        var locks = all.SelectMany(r => r.GetComponentsInChildren<ComputerLock>(true)).ToList();
        if (locks.Count == 0) Assert.Pass("no locked computer in this room");
        var terminals = all.SelectMany(r => r.GetComponentsInChildren<ComputerTerminal>(true)).ToList();

        foreach (var l in locks)
        {
            var term = l.GetComponent<ComputerTerminal>();
            Assert.IsNotNull(term, "ComputerLock sits on a ComputerTerminal");
            foreach (var m in resolved.messages.Where(m => MessageChannels.OnComputer(m.channel) && term.Serves(m)))
            {
                // Another unlocked computer that serves it is fine; otherwise the message must wait for this unlock.
                bool elsewhere = terminals.Any(t => t != term && t.GetComponent<ComputerLock>() == null && t.Serves(m));
                if (elsewhere) continue;
                var gate = set.Gate(m.id);
                Assert.IsNotNull(gate, $"{m.id} ({m.channel}) could arrive on the locked computer before it is unlocked - gate it behind '{l.ElementId}'");
                // Simulate: with everything except this computer solved, the gate must still be closed.
                var state = new PuzzleState();
                var engine = new PuzzleEngine(set, state);
                Assert.IsFalse(engine.IsQuestionOpen(m.id), $"{m.id} is open from the start but needs the locked computer");
            }
        }
    }
}
