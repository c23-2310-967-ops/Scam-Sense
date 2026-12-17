using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using V = QuestionValidationRules;

/// <summary>
/// 2026-12-06: each attempt draws its questions from the level's pool of validated questions
/// (LevelContentRecord.draw: so many Easy, Medium and Hard), with no repeats and never two twins (same conceptGroup);
/// the teacher and expert verdicts decide which questions are in the pool (QuestionValidationRules);
/// rooms bind the drawn questions to their slot gates (RoomPuzzleSet). Nothing is saved.
/// </summary>
public class QuestionDrawTests
{
    static QuestionBankFile Bank() => JsonUtility.FromJson<QuestionBankFile>(File.ReadAllText(QuestionBankTools.BankPath));
    static readonly string[] LevelIds = { "level_1", "level_2", "level_3", "level_4", "level_5" };

    static QuestionRecord Q(string teacher, string expert) => new QuestionRecord
    {
        questionId = "X",
        validation = new QuestionValidation
        {
            teacher = new ValidationRecord { status = teacher },
            expert = new ValidationRecord { status = expert },
        },
    };

    // ---------- The play rule ----------

    [TestCase("Pending", "Pending", false, false)]
    [TestCase("Approved", "Pending", true, false)]
    [TestCase("Pending", "Approved", true, false)]
    [TestCase("Approved", "Approved", true, true)]
    [TestCase("Approved", "Needs Revision", false, false)]
    [TestCase("Needs Revision", "Approved", false, false)]
    [TestCase("Rejected", "Approved", false, false)]
    [TestCase("Approved", "Rejected", false, false)]
    [TestCase("", "", false, false)]
    [TestCase("approved", "", true, false)]
    [TestCase("Maybe", "Pending", false, false)]
    public void PlayRule(string teacher, string expert, bool either, bool both)
    {
        Assert.AreEqual(either, V.MeetsRule(Q(teacher, expert), V.EitherApproved), "either approved");
        Assert.AreEqual(both, V.MeetsRule(Q(teacher, expert), V.BothApproved), "both approved");
        Assert.AreEqual(either, V.BlockReason(Q(teacher, expert), V.EitherApproved) == "");
    }

    [Test]
    public void TheTwoTracks_AreIndependent()
    {
        var q = Q("Approved", "Pending");
        Assert.AreEqual(V.Approved, V.TeacherStatus(q));
        Assert.AreEqual(V.Pending, V.ExpertStatus(q), "approving one track never approves the other");
        Assert.AreEqual(V.Pending, V.StatusOf(null), "no record = Pending");
        Assert.AreEqual(V.Pending, V.StatusOf(new ValidationRecord()), "a new record starts Pending");
    }

    [Test]
    public void BankRecords_KeepTeacherAndExpertApart()
    {
        // Source-based questions (B..) were approved by the expert; Set 2 (C..) by the teacher. Neither is copied across.
        foreach (var q in Bank().questions.Where(q => !string.IsNullOrEmpty(q.sourceRef)))
        {
            if (q.sourceRef.StartsWith("B")) Assert.AreEqual(V.Pending, V.TeacherStatus(q), $"{q.questionId}: no teacher record exists for {q.sourceRef}");
            if (q.sourceRef.StartsWith("C")) Assert.AreEqual(V.Pending, V.ExpertStatus(q), $"{q.questionId}: no expert record exists for {q.sourceRef}");
        }
    }

    // ---------- The draw ----------

    [TestCaseSource(nameof(LevelIds))]
    public void EveryAttempt_DrawsTheSetMix_WithNoRepeatsOrTwins(string levelId)
    {
        var bank = Bank();
        var room = bank.levels.Single(l => l.levelId == levelId);
        Assert.IsTrue(room.draw.IsSet, $"{levelId}: no draw set");
        for (int seed = 0; seed < 300; seed++)
        {
            var drawn = LevelContentResolver.PlayedQuestions(bank, levelId, new System.Random(seed));
            Assert.AreEqual(room.draw.Total, drawn.Count, $"{levelId} draw {seed}: wrong number of questions");
            foreach (var d in QuestionBankValidator.Difficulties)
                Assert.AreEqual(room.draw.For(d), drawn.Count(q => q.difficulty == d), $"{levelId} draw {seed}: {d}");
            Assert.AreEqual(drawn.Count, drawn.Select(q => q.questionId).Distinct().Count(), $"{levelId} draw {seed}: a question repeats");
            var groups = drawn.Where(q => !string.IsNullOrEmpty(q.conceptGroup)).Select(q => q.conceptGroup).ToList();
            Assert.AreEqual(groups.Count, groups.Distinct().Count(), $"{levelId} draw {seed}: two questions on the same concept");
            Assert.IsTrue(drawn.All(q => V.MeetsRule(q, V.Rule(bank))), $"{levelId} draw {seed}: an unvalidated question");
            // Slot order: guided first (Level 1), then the pinned slots hold their questions and the rest go Easy, Medium, Hard.
            var rest = room.tutorial && !string.IsNullOrEmpty(room.firstQuestion) ? drawn.Skip(1).ToList() : drawn;
            if (rest.Count != drawn.Count) Assert.AreEqual(room.firstQuestion, drawn[0].questionId, "the guided question comes first");
            var rank = rest.Where((q, i) => !QuestionScenes.PinnedAt(levelId, i + 1, q.questionId))
                           .Select(q => System.Array.IndexOf(QuestionBankValidator.Difficulties, q.difficulty)).ToList();
            CollectionAssert.IsOrdered(rank, $"{levelId} draw {seed}: easier questions come first");
        }
    }

    [TestCaseSource(nameof(LevelIds))]
    public void Draws_AreShuffled_AndUseTheWholePool(string levelId)
    {
        var bank = Bank();
        var pool = LevelContentResolver.PoolQuestions(bank, levelId);
        var seen = new HashSet<string>();
        var sets = new HashSet<string>();
        for (int seed = 0; seed < 300; seed++)
        {
            var drawn = LevelContentResolver.PlayedQuestions(bank, levelId, new System.Random(seed)).Select(q => q.questionId).ToList();
            seen.UnionWith(drawn);
            sets.Add(string.Join(",", drawn.OrderBy(x => x)));
        }
        Assert.Greater(sets.Count, 1, $"{levelId}: every attempt got the same questions");
        // A level that allows only one phone question and pins its slots to others can leave a phone question out
        // (Level 1: C04; Level 2: B10 and C07, because GC1 always takes its one phone slot). Every other validated question must come up.
        var min = QuestionScenes.Minimum(levelId);
        var never = pool.Where(q => !seen.Contains(q.questionId)).ToList();
        foreach (var q in never)
            Assert.IsTrue(min != null && min.maxPhone > 0 && QuestionScenes.AlwaysOnPhone(QuestionMapper.ToMessage(q, false)),
                $"{levelId}: {q.questionId} is never drawn");
    }

    [TestCaseSource(nameof(LevelIds))]
    public void EveryAttempt_HasItsPhoneAndComputerQuestions(string levelId)
    {
        var bank = Bank();
        var min = QuestionScenes.Minimum(levelId);
        Assert.IsNotNull(min);
        Assert.GreaterOrEqual(min.phone, 1, "every level uses the phone");
        for (int seed = 0; seed < 500; seed++)
        {
            var drawn = LevelContentResolver.PlayedQuestions(bank, levelId, new System.Random(seed)).Select(q => QuestionMapper.ToMessage(q, false)).ToList();
            Assert.GreaterOrEqual(drawn.Count(QuestionScenes.AlwaysOnPhone), min.phone, $"{levelId} draw {seed}: phone");
            if (min.maxPhone > 0) Assert.LessOrEqual(drawn.Count(QuestionScenes.AlwaysOnPhone), min.maxPhone, $"{levelId} draw {seed}: too many phone questions");
            Assert.GreaterOrEqual(drawn.Count(m => ComputerApps.For(m) != ComputerApp.None), min.computer, $"{levelId} draw {seed}: computer");
        }
    }

    [Test]
    public void TheCanonicalDraw_IsTheSameEveryTime()
    {
        var bank = Bank();
        foreach (var id in LevelIds)
            CollectionAssert.AreEqual(LevelContentResolver.PlayedQuestions(bank, id).Select(q => q.questionId),
                                      LevelContentResolver.PlayedQuestions(bank, id).Select(q => q.questionId), id);
    }

    [Test]
    public void ASmallPool_AsksWhatItHas()
    {
        var bank = Bank();
        bank.questions.RemoveAll(q => q.levelId == "level_5" && q.difficulty == "Hard" && q.questionId != "B05");
        var drawn = LevelContentResolver.PlayedQuestions(bank, "level_5", new System.Random(1));
        Assert.AreEqual(1, drawn.Count(q => q.difficulty == "Hard"), "only one Hard question left");
        Assert.IsTrue(QuestionBankValidator.Validate(bank).Any(i => i.where == "level_5" && i.message.Contains("Hard")), "the validator says the pool is too small");
    }

    [Test]
    public void ANewVerdict_ChangesThePool()
    {
        var bank = Bank();
        // 2026-12-06: questions that were Pending or Needs Revision were removed, so every question in the bank can play.
        Assert.IsTrue(bank.questions.All(q => V.MeetsRule(q, V.Rule(bank))), "the bank holds only validated questions");
        var b01 = bank.questions.Single(q => q.questionId == "B01");
        Assert.IsTrue(LevelContentResolver.PoolQuestions(bank, "level_2").Contains(b01));
        b01.validation.teacher.status = V.Rejected;   // a teacher rejects it: the expert approval no longer lets it play
        Assert.IsFalse(LevelContentResolver.PoolQuestions(bank, "level_2").Contains(b01));
    }

    // ---------- Slots ----------

    [Test]
    public void Levels1And2_HaveOnePhoneQuestion()
    {
        Assert.AreEqual(1, QuestionScenes.Minimum("level_1").maxPhone);
        Assert.AreEqual(1, QuestionScenes.Minimum("level_2").maxPhone);
    }

    /// <summary>2026-12-16: a pinned slot holds one of the questions its room evidence backs up.</summary>
    [TestCaseSource(nameof(LevelIds))]
    public void PinnedSlots_HoldTheQuestionsTheirEvidenceBacksUp(string levelId)
    {
        var bank = Bank();
        var room = bank.levels.Single(l => l.levelId == levelId);
        var pins = QuestionScenes.Pins(levelId);
        Assert.IsNotEmpty(pins, $"{levelId}: no pinned slot");
        var hits = pins.ToDictionary(p => p.slot, p => 0);
        const int runs = 300;
        for (int seed = 0; seed < runs; seed++)
        {
            var drawn = LevelContentResolver.PlayedQuestions(bank, levelId, new System.Random(seed));
            var slots = room.tutorial && !string.IsNullOrEmpty(room.firstQuestion) ? drawn.Skip(1).ToList() : drawn;
            foreach (var p in pins)
                if (p.slot <= slots.Count && System.Array.IndexOf(p.ids, slots[p.slot - 1].questionId) >= 0) hits[p.slot]++;
        }
        foreach (var p in pins)
        {
            Assert.IsTrue(p.ids.All(id => bank.questions.Any(q => q.questionId == id && q.levelId == levelId)), $"{levelId} slot {p.slot}: pins a question that is not in the level");
            // Level 3 slot 2 shares the room's one Easy question with slot 1, so it holds its pins in about 45% of draws.
            Assert.Greater(hits[p.slot], runs * 2 / 5, $"{levelId} slot {p.slot}: holds its pinned questions in only {hits[p.slot]} of {runs} draws");
        }
    }

    [Test]
    public void PinnedQuestions_StayInTheirSlots_WhenComputerQuestionsMove()
    {
        var set = ScriptableObject.CreateInstance<RoomPuzzleSet>();
        try
        {
            var pc = new PuzzleElement { id = "pc" };
            set.elements.Add(new PuzzleElement { id = "drawer" });
            set.elements.Add(pc);
            set.gates.Add(new QuestionGate { questionId = RoomPuzzleSet.Slot(1), requires = { new PuzzleCondition(PuzzleConditionType.ElementOpened, "drawer") } });
            set.gates.Add(new QuestionGate { questionId = RoomPuzzleSet.Slot(2), requires = { new PuzzleCondition(PuzzleConditionType.ElementOpened, "pc") } });
            bool Email(string id) => id.StartsWith("mail");
            CollectionAssert.AreEqual(new[] { "sms", "mail" }, RoomPuzzleSet.ArrangeForLocks(set, new[] { "mail", "sms" }, Email, new[] { "pc" }), "not pinned: swaps");
            CollectionAssert.AreEqual(new[] { "mail", "sms" }, RoomPuzzleSet.ArrangeForLocks(set, new[] { "mail", "sms" }, Email, new[] { "pc" }, (slot, id) => slot == 2 && id == "sms"),
                "the question pinned to slot 2 stays there");
        }
        finally { Object.DestroyImmediate(set); }
    }

    [Test]
    public void SlotIds_AreRecognised()
    {
        Assert.AreEqual("slot3", RoomPuzzleSet.Slot(3));
        Assert.AreEqual(3, RoomPuzzleSet.SlotNumber("slot3"));
        Assert.AreEqual(0, RoomPuzzleSet.SlotNumber("B03"));
        Assert.AreEqual(0, RoomPuzzleSet.SlotNumber("slot"));
        Assert.AreEqual(0, RoomPuzzleSet.SlotNumber("slot0"));
        Assert.AreEqual(0, RoomPuzzleSet.SlotNumber(null));
    }

    [Test]
    public void ComputerQuestions_MoveToSlotsBehindTheLockedComputer()
    {
        var set = ScriptableObject.CreateInstance<RoomPuzzleSet>();
        try
        {
            set.elements.Add(new PuzzleElement { id = "drawer" });
            var pc = new PuzzleElement { id = "pc" };
            pc.rewards.Add(new PuzzleReward { type = PuzzleRewardType.SetFlag, id = "computer_unlocked" });
            set.elements.Add(pc);
            set.gates.Add(new QuestionGate { questionId = RoomPuzzleSet.Slot(1), requires = { new PuzzleCondition(PuzzleConditionType.ElementOpened, "drawer") } });
            set.gates.Add(new QuestionGate { questionId = RoomPuzzleSet.Slot(2), requires = { new PuzzleCondition(PuzzleConditionType.Flag, "computer_unlocked") } });
            set.gates.Add(new QuestionGate { questionId = RoomPuzzleSet.Slot(3), requires = { new PuzzleCondition(PuzzleConditionType.ElementOpened, "pc") } });
            Assert.IsFalse(RoomPuzzleSet.SlotWaitsFor(set, 1, "pc"));
            Assert.IsTrue(RoomPuzzleSet.SlotWaitsFor(set, 2, "pc"), "a flag the computer sets");
            Assert.IsTrue(RoomPuzzleSet.SlotWaitsFor(set, 3, "pc"), "opening the computer itself");

            bool Email(string id) => id.StartsWith("mail");
            var locks = new[] { "pc" };
            CollectionAssert.AreEqual(new[] { "sms1", "mail", "sms2" }, RoomPuzzleSet.ArrangeForLocks(set, new[] { "mail", "sms1", "sms2" }, Email, locks));
            CollectionAssert.AreEqual(new[] { "sms1", "sms2", "mail" }, RoomPuzzleSet.ArrangeForLocks(set, new[] { "sms1", "sms2", "mail" }, Email, locks), "already behind the computer: unchanged");
            CollectionAssert.AreEqual(new[] { "sms1", "mail2", "mail1" }, RoomPuzzleSet.ArrangeForLocks(set, new[] { "mail1", "mail2", "sms1" }, Email, locks), "swaps with the nearest phone question");
            CollectionAssert.AreEqual(new[] { "a", "b", "c" }, RoomPuzzleSet.ArrangeForLocks(set, new[] { "a", "b", "c" }, Email, new string[0]), "no locked computer");
        }
        finally { Object.DestroyImmediate(set); }
    }
}
