using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// The Case Report that closes a room (2026-12-16, Docs/Case_Incidents_Design_2026-12-16.md): after the last question
/// the player uses the evidence they found to name the incident, show what proves it and decide the response.
/// Lives in the room's RoomPuzzleSet (written in RoomPuzzleContent), apart from the validated question bank.
/// It never changes the score, stars or unlocking: it earns career XP and the SOLVED stamp only.
/// </summary>
[Serializable]
public class CaseReport
{
    [Tooltip("The incident type, e.g. 'Account takeover attempt'. The report's title.")]
    public string incident = "";
    [Tooltip("What kind of report this is, e.g. 'Root cause and fix'.")]
    public string format = "";
    [Tooltip("One or two lines: what the player is reporting on.")]
    [TextArea(1, 3)] public string brief = "";
    public List<CaseReportStep> steps = new List<CaseReportStep>();

    public bool HasSteps => steps != null && steps.Count > 0;
}

public enum CaseReportStepKind
{
    /// <summary>Pick one answer, or every answer that fits when more than one option is correct.</summary>
    Choice,
    /// <summary>Pick the room evidence that proves it (every key in evidenceKeys, nothing else).</summary>
    Evidence,
    /// <summary>Tap the items in the right order (order = the correct order; shown shuffled).</summary>
    Order,
    /// <summary>Give each row one of the labels (e.g. REAL / FAKE).</summary>
    Match,
}

[Serializable]
public class CaseReportOption
{
    public string text = "";
    public bool correct;
}

[Serializable]
public class CaseReportRow
{
    public string text = "";
    [Tooltip("Index into the step's labels.")]
    public int answer;
    [Tooltip("Only shown when this question was asked in the attempt. Empty = always shown.")]
    public string questionId = "";
    [Tooltip("Shown after checking: why this row has this answer.")]
    public string why = "";
}

[Serializable]
public class CaseReportStep
{
    public CaseReportStepKind kind;
    [TextArea(1, 3)] public string prompt = "";
    [Tooltip("Shown after checking (right or wrong): the evidence that settles it.")]
    [TextArea(1, 4)] public string why = "";
    public List<CaseReportOption> options = new List<CaseReportOption>();
    public List<string> evidenceKeys = new List<string>();
    public List<string> order = new List<string>();
    public List<string> labels = new List<string>();
    public List<CaseReportRow> rows = new List<CaseReportRow>();

    /// <summary>A choice with more than one correct option: the player picks every one that fits.</summary>
    public bool Multi => kind == CaseReportStepKind.Choice && options.Count(o => o != null && o.correct) > 1;
}

/// <summary>How the player did on one room's report.</summary>
public struct CaseReportOutcome
{
    public string incident;
    public int right, total;
    public bool Played => total > 0;
    public bool Solved => total > 0 && right >= total;
}

/// <summary>Checks answers and prepares steps. No UI: the tests use it directly.</summary>
public static class CaseReportGrader
{
    /// <summary>The steps this attempt plays: a Match step keeps only rows for questions that were asked (none left = skipped).</summary>
    public static List<CaseReportStep> StepsFor(CaseReport report, ICollection<string> askedQuestionIds)
    {
        var list = new List<CaseReportStep>();
        if (report == null || !report.HasSteps) return list;
        foreach (var s in report.steps)
        {
            if (s == null) continue;
            if (s.kind != CaseReportStepKind.Match) { list.Add(s); continue; }
            var rows = RowsFor(s, askedQuestionIds);
            if (rows.Count == 0) continue;
            var copy = JsonUtility.FromJson<CaseReportStep>(JsonUtility.ToJson(s));
            copy.rows = rows;
            list.Add(copy);
        }
        return list;
    }

    public static List<CaseReportRow> RowsFor(CaseReportStep s, ICollection<string> askedQuestionIds) =>
        s.rows.Where(r => r != null && (string.IsNullOrEmpty(r.questionId) || (askedQuestionIds != null && askedQuestionIds.Contains(r.questionId)))).ToList();

    public static bool CheckChoice(CaseReportStep s, ICollection<int> chosen)
    {
        if (chosen == null || chosen.Count == 0) return false;
        for (int i = 0; i < s.options.Count; i++)
            if (s.options[i].correct != chosen.Contains(i)) return false;
        return true;
    }

    public static bool CheckEvidence(CaseReportStep s, ICollection<string> chosen) =>
        chosen != null && chosen.Count == s.evidenceKeys.Count && s.evidenceKeys.All(chosen.Contains);

    /// <summary><paramref name="sequence"/> = indexes into s.order, in the order the player tapped them.</summary>
    public static bool CheckOrder(CaseReportStep s, IList<int> sequence)
    {
        if (sequence == null || sequence.Count != s.order.Count) return false;
        for (int i = 0; i < sequence.Count; i++) if (sequence[i] != i) return false;
        return true;
    }

    /// <summary><paramref name="answers"/>[i] = the label picked for row i (-1 = none).</summary>
    public static bool CheckMatch(IList<CaseReportRow> rows, IList<int> answers)
    {
        if (rows == null || answers == null || answers.Count != rows.Count) return false;
        for (int i = 0; i < rows.Count; i++) if (answers[i] != rows[i].answer) return false;
        return true;
    }

    /// <summary>A display order for <paramref name="n"/> items that is never the answer itself (n &gt; 1).</summary>
    public static List<int> Shuffled(int n, System.Random rng)
    {
        var list = Enumerable.Range(0, n).ToList();
        if (n < 2) return list;
        rng = rng ?? new System.Random();
        do
        {
            for (int i = n - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        } while (list.Select((v, i) => v == i).All(x => x));
        return list;
    }

    /// <summary>Problems with a report's data (PuzzleSetValidator).</summary>
    public static List<string> Problems(CaseReport report, ICollection<string> evidenceKeys)
    {
        var p = new List<string>();
        if (report == null || !report.HasSteps) return p;
        if (string.IsNullOrWhiteSpace(report.incident)) p.Add("case report has no incident title");
        for (int i = 0; i < report.steps.Count; i++)
        {
            var s = report.steps[i];
            string at = $"case report step {i + 1}";
            if (s == null) { p.Add(at + " is empty"); continue; }
            if (string.IsNullOrWhiteSpace(s.prompt)) p.Add(at + " has no prompt");
            if (string.IsNullOrWhiteSpace(s.why)) p.Add(at + " has no explanation");
            switch (s.kind)
            {
                case CaseReportStepKind.Choice:
                    if (s.options.Count < 2) p.Add(at + ": a choice needs at least 2 options");
                    if (!s.options.Any(o => o != null && o.correct)) p.Add(at + ": no correct option");
                    if (s.options.All(o => o != null && o.correct)) p.Add(at + ": every option is correct");
                    break;
                case CaseReportStepKind.Evidence:
                    if (s.evidenceKeys.Count == 0) p.Add(at + ": no evidence to pick");
                    foreach (var k in s.evidenceKeys)
                        if (evidenceKeys != null && !evidenceKeys.Contains(k)) p.Add($"{at}: evidence '{k}' is not in the room");
                    if (evidenceKeys != null && evidenceKeys.Count <= s.evidenceKeys.Count) p.Add(at + ": every piece of room evidence is correct, so there is nothing to choose");
                    break;
                case CaseReportStepKind.Order:
                    if (s.order.Count < 3) p.Add(at + ": an order needs at least 3 items");
                    if (s.order.Distinct().Count() != s.order.Count) p.Add(at + ": two order items are the same");
                    break;
                case CaseReportStepKind.Match:
                    if (s.labels.Count < 2) p.Add(at + ": a match needs at least 2 labels");
                    if (s.rows.Count == 0) p.Add(at + ": no rows");
                    foreach (var r in s.rows)
                        if (r == null || r.answer < 0 || r.answer >= s.labels.Count) p.Add(at + $": row '{r?.text}' has no valid answer");
                    break;
            }
        }
        return p;
    }
}
