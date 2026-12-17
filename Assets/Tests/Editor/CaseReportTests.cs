using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;

/// <summary>
/// The Case Report that closes each room (2026-12-16): every room has one, its data is complete, the evidence it asks
/// for is in that room, a Match step only shows rows for questions that can be drawn there, and the grader is exact.
/// </summary>
public class CaseReportTests
{
    static IEnumerable<int> Levels() => Enumerable.Range(1, 5);

    static RoomPuzzleSet Set(int level) => AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(RoomInvestigationBuilder.SetPath(level));

    static HashSet<string> RoomEvidence(RoomPuzzleSet s) => new HashSet<string>(
        s.elements.Where(e => e != null).SelectMany(e => e.rewards)
                  .Where(r => r != null && r.type == PuzzleRewardType.AddEvidence).Select(r => r.Key));

    [TestCaseSource(nameof(Levels))]
    public void EveryRoom_HasAValidCaseReport(int level)
    {
        var s = Set(level);
        Assert.IsNotNull(s, $"level {level}: no puzzle set");
        Assert.IsTrue(s.caseReport != null && s.caseReport.HasSteps, $"level {level}: no case report (run Refill Puzzle Sets From Content)");
        var problems = CaseReportGrader.Problems(s.caseReport, RoomEvidence(s));
        Assert.IsEmpty(problems, $"level {level}: " + string.Join("; ", problems));
        Assert.That(s.caseReport.steps.Count, Is.InRange(2, 6), $"level {level}: a report should stay short");
    }

    [Test]
    public void EachRoom_UsesADifferentReportFormat()
    {
        var formats = Levels().Select(l => Set(l).caseReport.format).ToList();
        Assert.AreEqual(5, formats.Distinct().Count(), "formats: " + string.Join(", ", formats));
    }

    [TestCaseSource(nameof(Levels))]
    public void MatchRows_OnlyNameQuestionsThatRoomCanDraw(int level)
    {
        var s = Set(level);
        var pool = new HashSet<string>(LevelContentResolver.PoolQuestions(QuestionBankRepository.Current.data, s.levelId).Select(q => q.questionId));
        foreach (var step in s.caseReport.steps.Where(x => x.kind == CaseReportStepKind.Match))
            foreach (var row in step.rows.Where(r => !string.IsNullOrEmpty(r.questionId)))
                Assert.IsTrue(pool.Contains(row.questionId), $"level {level}: row '{row.text}' names {row.questionId}, which this room never draws");
    }

    [Test]
    public void MatchStep_ShowsOnlyAskedQuestions_AndIsSkippedWhenNoneWere()
    {
        var report = Set(1).caseReport;
        var match = report.steps.First(x => x.kind == CaseReportStepKind.Match);
        var asked = new HashSet<string> { "B23", "GC2", "B33" };
        var steps = CaseReportGrader.StepsFor(report, asked);
        var shown = steps.First(x => x.kind == CaseReportStepKind.Match);
        CollectionAssert.AreEquivalent(asked, shown.rows.Select(r => r.questionId));
        Assert.Greater(match.rows.Count, shown.rows.Count, "the asset's own rows must not be changed");
        Assert.AreEqual(report.steps.Count - 1, CaseReportGrader.StepsFor(report, new HashSet<string>()).Count);
    }

    [Test]
    public void Grader_IsExact()
    {
        var choice = new CaseReportStep { kind = CaseReportStepKind.Choice, options =
            { new CaseReportOption { correct = true }, new CaseReportOption { correct = true }, new CaseReportOption() } };
        Assert.IsTrue(choice.Multi);
        Assert.IsTrue(CaseReportGrader.CheckChoice(choice, new HashSet<int> { 0, 1 }));
        Assert.IsFalse(CaseReportGrader.CheckChoice(choice, new HashSet<int> { 0 }), "a missing right answer is wrong");
        Assert.IsFalse(CaseReportGrader.CheckChoice(choice, new HashSet<int> { 0, 1, 2 }), "an extra wrong answer is wrong");

        var ev = new CaseReportStep { kind = CaseReportStepKind.Evidence, evidenceKeys = { "a", "b" } };
        Assert.IsTrue(CaseReportGrader.CheckEvidence(ev, new HashSet<string> { "b", "a" }));
        Assert.IsFalse(CaseReportGrader.CheckEvidence(ev, new HashSet<string> { "a" }));
        Assert.IsFalse(CaseReportGrader.CheckEvidence(ev, new HashSet<string> { "a", "b", "c" }));

        var order = new CaseReportStep { kind = CaseReportStepKind.Order, order = { "x", "y", "z" } };
        Assert.IsTrue(CaseReportGrader.CheckOrder(order, new List<int> { 0, 1, 2 }));
        Assert.IsFalse(CaseReportGrader.CheckOrder(order, new List<int> { 1, 0, 2 }));
        Assert.IsFalse(CaseReportGrader.CheckOrder(order, new List<int> { 0, 1 }));

        var rows = new List<CaseReportRow> { new CaseReportRow { answer = 1 }, new CaseReportRow { answer = 0 } };
        Assert.IsTrue(CaseReportGrader.CheckMatch(rows, new[] { 1, 0 }));
        Assert.IsFalse(CaseReportGrader.CheckMatch(rows, new[] { 1, -1 }));
    }

    [Test]
    public void Shuffle_NeverShowsTheAnswerOrder()
    {
        var rng = new System.Random(7);
        for (int i = 0; i < 200; i++)
        {
            var s = CaseReportGrader.Shuffled(3, rng);
            CollectionAssert.AreEquivalent(new[] { 0, 1, 2 }, s);
            CollectionAssert.AreNotEqual(new[] { 0, 1, 2 }, s);
        }
    }

    [Test]
    public void Outcome_SolvedOnlyWhenEveryStepIsRight()
    {
        Assert.IsTrue(new CaseReportOutcome { right = 4, total = 4 }.Solved);
        Assert.IsFalse(new CaseReportOutcome { right = 3, total = 4 }.Solved);
        Assert.IsFalse(new CaseReportOutcome().Solved);
        Assert.IsFalse(new CaseReportOutcome().Played);
    }

    [Test]
    public void LeadInvestigator_IsAKnownAchievement()
    {
        Assert.IsNotNull(CareerSystem.AchievementDef(CareerSystem.AchLeadInvestigator));
        Assert.Greater(CareerSystem.Config.perReportStepXp, 0);
    }
}
