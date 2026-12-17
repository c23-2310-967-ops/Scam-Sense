using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Checks a RoomPuzzleSet before it ships: references, lock setup, code fragments, question gates, and that the room
/// can be solved from an empty start (a breadth-first simulation that assumes every unlocked question gets answered).
/// Errors make the room unplayable or unfair; warnings are worth a look. Used by the editor menu and EditMode tests.
/// </summary>
public static class PuzzleSetValidator
{
    /// <param name="sceneElementIds">Node ids found in the room's scene (null = skip the scene check).</param>
    /// <param name="levelQuestionIds">Active question ids of the level (null = skip the bank check).</param>
    public static List<ContentIssue> Validate(RoomPuzzleSet set, ICollection<string> sceneElementIds = null, ICollection<string> levelQuestionIds = null)
    {
        var issues = new List<ContentIssue>();
        if (set == null) { issues.Add(Err("", "no puzzle set")); return issues; }
        string where = string.IsNullOrEmpty(set.name) ? "puzzle set" : set.name;
        if (string.IsNullOrEmpty(set.levelId)) issues.Add(Err(where, "levelId is empty"));

        var itemIds = Ids(set.items, i => i?.id, "item", where, issues);
        var elementIds = Ids(set.elements, e => e?.id, "element", where, issues);
        var secretIds = Ids(set.secrets, s => s?.id, "secret", where, issues);
        Ids(set.gates, g => g?.questionId, "gate", where, issues);
        Ids(set.objectives, o => o?.id, "objective", where, issues);

        // Flags somebody sets (a Flag condition nobody sets can never be met).
        var flagsSet = new HashSet<string>();
        foreach (var e in set.elements)
            if (e?.rewards != null) foreach (var r in e.rewards) if (r != null && r.type == PuzzleRewardType.SetFlag && !string.IsNullOrEmpty(r.id)) flagsSet.Add(r.id);

        void CheckConditions(string at, List<PuzzleCondition> list)
        {
            if (list == null) return;
            foreach (var c in list)
            {
                if (c == null || string.IsNullOrEmpty(c.id)) { issues.Add(Err(at, "condition with no id")); continue; }
                switch (c.type)
                {
                    case PuzzleConditionType.HasItem when !itemIds.Contains(c.id): issues.Add(Err(at, $"unknown item '{c.id}'")); break;
                    case PuzzleConditionType.ElementOpened when !elementIds.Contains(c.id): issues.Add(Err(at, $"unknown element '{c.id}'")); break;
                    case PuzzleConditionType.Flag when !flagsSet.Contains(c.id): issues.Add(Err(at, $"flag '{c.id}' is never set")); break;
                    case PuzzleConditionType.QuestionAnswered when levelQuestionIds != null && !levelQuestionIds.Contains(c.id):
                        issues.Add(Warn(at, $"question '{c.id}' is not active in this level (the condition counts as met)")); break;
                }
            }
        }

        void CheckTokens(string at, string text)
        {
            foreach (System.Text.RegularExpressions.Match m in LockEvaluator.Tokens(text))
            {
                var s = set.Secret(m.Groups[1].Value);
                if (s == null) { issues.Add(Err(at, $"text refers to unknown secret '{m.Groups[1].Value}'")); continue; }
                if (m.Groups[2].Success && int.Parse(m.Groups[2].Value) >= SecretLength(s))
                    issues.Add(Err(at, $"text refers to character {m.Groups[2].Value} of '{s.id}', which is shorter"));
            }
        }

        foreach (var e in set.elements)
        {
            if (e == null) continue;
            string at = $"{where}/{e.id}";
            CheckConditions(at, e.requires);
            CheckTokens(at, e.flavourText);
            CheckTokens(at, e.requiresHint);
            if (e.hints != null) foreach (var h in e.hints) CheckTokens(at, h);
            var l = e.lockSpec;
            if (l != null)
            {
                if (l.IsItemLock && !itemIds.Contains(l.itemId)) issues.Add(Err(at, $"lock needs unknown item '{l.itemId}'"));
                if ((l.type == PuzzleLockType.Code || l.type == PuzzleLockType.Password) && !secretIds.Contains(l.secretId))
                    issues.Add(Err(at, $"lock uses unknown secret '{l.secretId}'"));
                if (l.type == PuzzleLockType.Code && set.Secret(l.secretId) is CodeSecret cs && !IsDigits(cs))
                    issues.Add(Err(at, $"keypad lock '{cs.id}' must be digits only"));
                if (l.type == PuzzleLockType.Sequence && (l.sequence == null || l.sequence.Length < 2))
                    issues.Add(Err(at, "sequence lock needs at least 2 cards"));
                if (l.type == PuzzleLockType.Sequence && l.sequence != null && new HashSet<string>(l.sequence).Count != l.sequence.Length)
                    issues.Add(Err(at, "sequence cards must be different"));
            }
            if (e.rewards != null)
                foreach (var r in e.rewards)
                {
                    if (r == null) continue;
                    if (r.type == PuzzleRewardType.GiveItem && !itemIds.Contains(r.id)) issues.Add(Err(at, $"gives unknown item '{r.id}'"));
                    if ((r.type == PuzzleRewardType.AddEvidence || r.type == PuzzleRewardType.NoteText) && string.IsNullOrEmpty(r.Key))
                        issues.Add(Err(at, "evidence / note needs a title"));
                    CheckTokens(at, r.title);
                    CheckTokens(at, r.body);
                }
            if (e.kind == PuzzleElementKind.Look && e.IsLocked) issues.Add(Warn(at, "a Look element with a lock: use Container or Clue"));
            bool hosted = !string.IsNullOrEmpty(e.hostElement);
            if (hosted && set.Element(e.hostElement) == null) issues.Add(Err(at, $"hosted on unknown element '{e.hostElement}'"));
            if (hosted && !e.requires.Exists(c => c != null && c.type == PuzzleConditionType.ElementOpened && c.id == e.hostElement))
                issues.Add(Err(at, "a hosted step must require its host element to be opened"));
            if (e.IsLocked && e.lockSpec.type == PuzzleLockType.Select && !e.lockSpec.rows.Exists(x => x != null && x.flag)) issues.Add(Err(at, "a Select lock needs at least one row to flag"));
            if (!hosted && sceneElementIds != null && !sceneElementIds.Contains(e.id)) issues.Add(Err(at, "no PuzzleNode with this id in the scene"));
        }

        foreach (var s in set.secrets)
        {
            if (s == null) continue;
            string at = $"{where}/{s.id}";
            if (!s.randomizePerAttempt && string.IsNullOrEmpty(s.value)) issues.Add(Err(at, "secret has no value"));
            if (s.randomizePerAttempt && (s.length < 1 || string.IsNullOrEmpty(s.charset))) issues.Add(Err(at, "random secret needs a length and a charset"));
            int len = SecretLength(s);
            var seen = new HashSet<int>();
            foreach (var f in s.fragments)
            {
                if (f == null) continue;
                if (!elementIds.Contains(f.elementId)) issues.Add(Err(at, $"fragment hidden at unknown element '{f.elementId}'"));
                if (f.index >= len || f.index < -1) issues.Add(Err(at, $"fragment index {f.index} is outside the value"));
                if (f.index >= 0 && !seen.Add(f.index)) issues.Add(Err(at, $"two fragments for character {f.index}"));
                CheckTokens(at, f.text);
            }
            if (s.fragments.Count == 0) issues.Add(Warn(at, "no clue in the room reveals this secret (put it in a document text instead)"));
        }

        foreach (var g in set.gates)
        {
            if (g == null) continue;
            string at = $"{where}/gate {g.questionId}";
            CheckConditions(at, g.requires);
            if (levelQuestionIds != null && RoomPuzzleSet.SlotNumber(g.questionId) == 0 && !levelQuestionIds.Contains(g.questionId))
                issues.Add(Warn(at, "question is not active in this level: the gate is ignored and its reward is just a document"));
            if (g.requires == null || g.requires.Count == 0) issues.Add(Warn(at, "gate with no conditions (it is always open)"));
        }
        foreach (var o in set.objectives)
        {
            if (o == null) continue;
            string at = $"{where}/objective {o.id}";
            CheckConditions(at, o.completeWhen);
            if (o.focusElements != null) foreach (var id in o.focusElements) if (!elementIds.Contains(id)) issues.Add(Err(at, $"focus on unknown element '{id}'"));
        }

        // Case report (2026-12-16): every step complete, evidence it names exists in the room.
        var roomEvidence = new HashSet<string>();
        foreach (var e in set.elements)
            if (e != null) foreach (var r in e.rewards) if (r != null && r.type == PuzzleRewardType.AddEvidence && !string.IsNullOrEmpty(r.Key)) roomEvidence.Add(r.Key);
        foreach (var problem in CaseReportGrader.Problems(set.caseReport, roomEvidence)) issues.Add(Err(where, problem));

        if (!HasErrors(issues)) CheckSolvable(set, where, issues);
        return issues;
    }

    public static bool HasErrors(List<ContentIssue> issues) => issues.Exists(i => i.IsError);

    /// <summary>
    /// Simulates a fair player: uses every element they can, types a code only once every fragment of it has been
    /// found (or the secret has no fragments, i.e. a document states it), and answers every question whose gate is
    /// open. Everything must be reached.
    /// </summary>
    static void CheckSolvable(RoomPuzzleSet set, string where, List<ContentIssue> issues)
    {
        var state = new PuzzleState();
        var engine = new PuzzleEngine(set, state);
        bool progress = true;
        int guard = 0;
        while (progress && guard++ < 1000)
        {
            progress = false;
            foreach (var g in set.gates)
                if (g != null && !state.IsAnswered(g.questionId) && engine.IsQuestionOpen(g.questionId)) { engine.MarkAnswered(g.questionId); progress = true; }
            foreach (var e in set.elements)
            {
                if (e == null || state.IsOpened(e.id)) continue;
                var r = engine.Use(e.id);
                if (r.outcome == PuzzleEngine.Outcome.NeedsChoice && e.IsLocked) r = engine.UseWith(e.id, e.lockSpec.itemId);
                if (r.outcome == PuzzleEngine.Outcome.Opened) { progress = true; continue; }
                if (r.outcome != PuzzleEngine.Outcome.NeedsInput) continue;
                var l = e.lockSpec;
                if (l.type == PuzzleLockType.Sequence) { if (engine.SubmitOrder(e.id, l.sequence).outcome == PuzzleEngine.Outcome.Opened) progress = true; continue; }
                if (l.type == PuzzleLockType.Select)
                {
                    var flagged = l.rows.Where(x => x != null && x.flag).Select(x => x.id);
                    if (engine.Submit(e.id, string.Join("|", flagged)).outcome == PuzzleEngine.Outcome.Opened) progress = true;
                    continue;
                }
                var s = set.Secret(l.secretId);
                if (s == null || !AllFragmentsFound(s, state)) continue;
                if (engine.Submit(e.id, engine.SecretValue(s.id)).outcome == PuzzleEngine.Outcome.Opened) progress = true;
            }
        }
        foreach (var e in set.elements)
            if (e != null && !state.IsOpened(e.id)) issues.Add(Err($"{where}/{e.id}", "can never be opened from an empty start (missing item, clue or requirement)"));
        foreach (var g in set.gates)
            if (g != null && !engine.IsQuestionOpen(g.questionId)) issues.Add(Err($"{where}/gate {g.questionId}", "this question can never be unlocked"));
        foreach (var o in set.objectives)
            if (o != null && !engine.AllMet(o.completeWhen)) issues.Add(Err($"{where}/objective {o.id}", "can never be completed"));
    }

    static bool AllFragmentsFound(CodeSecret s, PuzzleState state)
    {
        foreach (var f in s.fragments) if (f != null && !state.HasFragment(s.id, f.Slot)) return false;
        return true;
    }

    static int SecretLength(CodeSecret s) => s.randomizePerAttempt ? s.length : (s.value ?? "").Length;

    static bool IsDigits(CodeSecret s)
    {
        if (s.randomizePerAttempt) { foreach (char c in s.charset ?? "") if (!char.IsDigit(c)) return false; return true; }
        foreach (char c in s.value ?? "") if (!char.IsDigit(c)) return false;
        return true;
    }

    static HashSet<string> Ids<T>(List<T> list, Func<T, string> id, string what, string where, List<ContentIssue> issues)
    {
        var set = new HashSet<string>();
        if (list == null) return set;
        foreach (var x in list)
        {
            string v = id(x);
            if (string.IsNullOrEmpty(v)) { issues.Add(Err(where, $"a {what} has no id")); continue; }
            if (!set.Add(v)) issues.Add(Err(where, $"duplicate {what} id '{v}'"));
        }
        return set;
    }

    static ContentIssue Err(string where, string msg) => new ContentIssue(ContentSeverity.Error, where, msg);
    static ContentIssue Warn(string where, string msg) => new ContentIssue(ContentSeverity.Warning, where, msg);
}
