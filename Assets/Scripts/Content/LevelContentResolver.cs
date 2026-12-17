using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>The level a scene will play, with where its questions came from and any problems found.</summary>
public class ResolvedLevel
{
    /// <summary>A runtime copy of the level asset with the content applied (the asset itself is never changed).</summary>
    public LevelDefinition level;
    public ContentSource source;
    public string contentVersion = "";
    public readonly List<ContentIssue> issues = new List<ContentIssue>();
    /// <summary>False = no valid question anywhere; show the content error screen instead of starting.</summary>
    public bool Playable => level != null && level.MessageCount > 0;
}

/// <summary>
/// Builds the level a scene plays from the question bank:
///   active, validated (QuestionValidationRules), valid questions whose levelId is this level = its pool;
///   the level's draw picks this attempt's questions from the pool at random (LevelContentRecord.draw);
///   the level record -> briefing, objectives, case notes, lessons, tutorial settings, inbox;
///   star and unlock scores worked out from the level's own scoring rules and question count (LevelContentRules).
/// Fallbacks: no usable bank, no record for this level, or no playable question -> the questions baked into the
/// LevelDefinition asset (kept in step by Tools > Scam Sense > Content > Bake Fallback Content into Levels).
/// Scene, scoring rules, unlock chain, timing and everything else stay as authored in the asset.
/// </summary>
public static class LevelContentResolver
{
    /// <summary>What GameManager plays: a fresh random draw from each level's validated pool on every load.</summary>
    public static ResolvedLevel Resolve(LevelDefinition authored) => Resolve(authored, QuestionBankRepository.Current, new System.Random());

    /// <summary>The canonical (non-random) draw: tools, the baked fallback and tests.</summary>
    public static ResolvedLevel Resolve(LevelDefinition authored, LoadedQuestionBank bank) => Resolve(authored, bank, null);

    /// <param name="rng">null = canonical draw (lowest "order" first); otherwise a random draw.</param>
    public static ResolvedLevel Resolve(LevelDefinition authored, LoadedQuestionBank bank, System.Random rng)
    {
        var result = new ResolvedLevel();
        if (authored == null) return result;

        var level = Object.Instantiate(authored);
        level.name = authored.name;
        result.level = level;

        var room = bank != null && bank.Usable ? bank.Level(authored.levelId) : null;
        if (room == null)
        {
            result.source = ContentSource.LevelAsset;
            if (bank != null && bank.Usable)
                result.issues.Add(new ContentIssue(ContentSeverity.Warning, authored.levelId, "not in the question bank; using the level's built-in questions"));
            Finish(result, authored);
            return result;
        }

        var messages = new List<ScamMessage>();
        string rule = QuestionValidationRules.Rule(bank.data);
        var pool = new List<QuestionRecord>();
        foreach (var q in ActiveQuestions(bank.data, authored.levelId))
        {
            if (!QuestionValidationRules.MeetsRule(q, rule)) continue;   // Pending / Needs Revision / Rejected never reach players
            var problems = QuestionBankValidator.ValidateQuestion(q, room.tutorial);
            result.issues.AddRange(problems.Where(p => p.IsError));
            if (problems.Any(p => p.IsError)) continue;
            pool.Add(q);
        }
        foreach (var q in Draw(pool, room, rng)) messages.Add(QuestionMapper.ToMessage(q, room.tutorial));

        if (messages.Count == 0)
        {
            result.source = ContentSource.LevelAsset;
            result.issues.Add(new ContentIssue(ContentSeverity.Warning, authored.levelId, "no validated, playable question in the bank; using the level's built-in questions"));
            Finish(result, authored);
            return result;
        }

        result.source = bank.source;
        result.contentVersion = bank.data.contentVersion ?? "";
        level.messages = messages;
        level.tutorial = room.tutorial;
        level.tutorialFirstQuestion = room.tutorial && messages.Any(m => m.id == room.firstQuestion) ? room.firstQuestion : "";
        if (room.inbox != null && room.inbox.Count > 0)
            level.inboxExtras = room.inbox.Where(m => m != null && QuestionMapper.TryParse(m.messageType, out MessageChannel _))
                                          .Select(m => QuestionMapper.ToMessage(m, false)).ToList();
        LevelContentRules.ApplyThresholds(level, messages.Count);
        LevelContentRules.ApplyTexts(level, room);
        Finish(result, authored);
        return result;
    }

    /// <summary>Active questions assigned to a level, in play order (order, then file order).</summary>
    public static List<QuestionRecord> ActiveQuestions(QuestionBankFile bank, string levelId)
    {
        if (bank?.questions == null) return new List<QuestionRecord>();
        var seen = new HashSet<string>();
        return bank.questions.Select((q, i) => (q, i))
                   .Where(x => x.q != null && x.q.isActive && x.q.levelId == levelId && !string.IsNullOrEmpty(x.q.questionId) && seen.Add(x.q.questionId))
                   .OrderBy(x => x.q.order).ThenBy(x => x.i).Select(x => x.q).ToList();
    }

    /// <summary>Active, validated, error-free questions a level can draw from (its pool), in play order.</summary>
    public static List<QuestionRecord> PoolQuestions(QuestionBankFile bank, string levelId)
    {
        var room = bank?.levels?.FirstOrDefault(l => l != null && l.levelId == levelId);
        string rule = QuestionValidationRules.Rule(bank);
        return ActiveQuestions(bank, levelId)
            .Where(q => QuestionValidationRules.MeetsRule(q, rule) && QuestionBankValidator.IsPlayable(q, room != null && room.tutorial)).ToList();
    }

    /// <summary>The questions one attempt asks, in slot order (see <see cref="Draw"/>). rng null = canonical draw.</summary>
    public static List<QuestionRecord> PlayedQuestions(QuestionBankFile bank, string levelId, System.Random rng = null)
    {
        var room = bank?.levels?.FirstOrDefault(l => l != null && l.levelId == levelId);
        return Draw(PoolQuestions(bank, levelId), room, rng);
    }

    /// <summary>
    /// Picks one attempt's questions from a level's pool:
    ///   * no draw set: every pool question, in order;
    ///   * draw set: the tutorial's guided first question (if any), then draw.easy Easy, draw.medium Medium and
    ///     draw.hard Hard questions, never two from the same conceptGroup. rng null = lowest "order" first.
    /// Pinned slots (QuestionScenes.Pins, 2026-12-16) are filled first, each with one of the questions its room
    /// evidence backs up, as long as that difficulty still has room, so the mix never changes.
    /// A random draw is repeated until it has the level's fewest phone and computer questions and no more than its
    /// most phone questions (QuestionScenes.Minimum).
    /// Result order = slot order: guided question, then each pinned question in its slot, the others filling the
    /// free slots Easy, then Medium, then Hard. (QuizManager still shuffles the asking order among the open questions.)
    /// </summary>
    public static List<QuestionRecord> Draw(List<QuestionRecord> pool, LevelContentRecord room, System.Random rng)
    {
        if (pool == null) return new List<QuestionRecord>();
        if (room == null || room.draw == null || !room.draw.IsSet) return pool.ToList();

        var min = rng != null ? QuestionScenes.Minimum(room.levelId) : null;
        if (min == null) return DrawOnce(pool, room, rng);
        var messages = pool.ToDictionary(q => q, q => QuestionMapper.ToMessage(q, room.tutorial));
        var phone = new HashSet<QuestionRecord>(pool.Where(q => QuestionScenes.AlwaysOnPhone(messages[q])));
        var computer = new HashSet<QuestionRecord>(pool.Where(q => ComputerApps.For(messages[q]) != ComputerApp.None));
        List<QuestionRecord> drawn = null;
        for (int tries = 0; tries < MaxDraws; tries++)
        {
            drawn = DrawOnce(pool, room, rng);
            int onPhone = drawn.Count(phone.Contains);
            if (onPhone >= min.phone && (min.maxPhone <= 0 || onPhone <= min.maxPhone) && drawn.Count(computer.Contains) >= min.computer) break;
        }
        return drawn;   // a pool without enough of them (a teacher switched some off) plays what it has
    }

    const int MaxDraws = 400;

    static List<QuestionRecord> DrawOnce(List<QuestionRecord> pool, LevelContentRecord room, System.Random rng)
    {
        var picked = new List<QuestionRecord>();
        var groups = new HashSet<string>();
        bool Free(QuestionRecord q) => q != null && !picked.Contains(q) && (string.IsNullOrEmpty(q.conceptGroup) || !groups.Contains(q.conceptGroup));
        bool Take(QuestionRecord q)
        {
            if (!Free(q)) return false;
            if (!string.IsNullOrEmpty(q.conceptGroup)) groups.Add(q.conceptGroup);
            picked.Add(q);
            return true;
        }
        void Shuffle(List<QuestionRecord> list)
        {
            if (rng == null) return;
            for (int i = list.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (list[i], list[j]) = (list[j], list[i]); }
        }
        var first = room.tutorial && !string.IsNullOrEmpty(room.firstQuestion) ? pool.FirstOrDefault(q => q.questionId == room.firstQuestion) : null;
        if (first != null) Take(first);
        var want = new Dictionary<string, int>();
        foreach (var d in QuestionBankValidator.Difficulties)
            want[d] = room.draw.For(d) - (first != null && first.difficulty == d ? 1 : 0);

        // Pinned slots first: one of the questions the slot's evidence backs up, if its difficulty has room.
        var pinned = new Dictionary<int, QuestionRecord>();
        foreach (var pin in QuestionScenes.Pins(room.levelId))
        {
            if (pinned.ContainsKey(pin.slot)) continue;
            var candidates = pool.Where(q => q != first && System.Array.IndexOf(pin.ids, q.questionId) >= 0 && Free(q)
                                             && want.TryGetValue(q.difficulty ?? "", out int left) && left > 0).ToList();
            Shuffle(candidates);
            if (candidates.Count == 0 || !Take(candidates[0])) continue;
            want[candidates[0].difficulty]--;
            pinned[pin.slot] = candidates[0];
        }

        var others = new List<QuestionRecord>();
        foreach (var d in QuestionBankValidator.Difficulties)
        {
            int left = want[d];
            var candidates = pool.Where(q => q != first && q.difficulty == d).ToList();   // pool is already in order
            Shuffle(candidates);
            foreach (var q in candidates)
            {
                if (left <= 0) break;
                if (Take(q)) { left--; others.Add(q); }
            }
        }

        // Slot order: pinned questions in their slots, the others in the free slots (Easy -> Medium -> Hard).
        int count = picked.Count - (first != null ? 1 : 0);
        var slots = new QuestionRecord[count];
        foreach (var p in pinned)
            if (p.Key <= count) slots[p.Key - 1] = p.Value;
            else others.Add(p.Value);   // a slot the draw doesn't reach (a teacher switched questions off)
        int next = 0;
        for (int i = 0; i < count; i++) if (slots[i] == null) slots[i] = others[next++];
        var result = new List<QuestionRecord>();
        if (first != null) result.Add(first);
        result.AddRange(slots);
        return result;
    }

    /// <summary>How many questions a level will ask (menus, classroom catalog) without building the whole level.</summary>
    public static int QuestionCount(LevelDefinition authored)
    {
        if (authored == null) return 0;
        var bank = QuestionBankRepository.Current;
        var room = bank != null && bank.Usable ? bank.Level(authored.levelId) : null;
        if (room == null) return authored.MessageCount;
        int n = PlayedQuestions(bank.data, authored.levelId).Count;
        return n > 0 ? n : authored.MessageCount;
    }

    static void Finish(ResolvedLevel r, LevelDefinition authored)
    {
        var level = r.level;
        if (level.messages == null) level.messages = new List<ScamMessage>();
        level.messages.RemoveAll(m => m == null);
        if (level.MessageCount == 0)
            r.issues.Add(new ContentIssue(ContentSeverity.Error, authored.levelId, "this level has no questions to play"));
        else if (level.MessageCount < LevelContentRules.MinQuestionsPerRoom || level.MessageCount > LevelContentRules.MaxQuestionsPerRoom)
            r.issues.Add(new ContentIssue(ContentSeverity.Warning, authored.levelId, $"{level.MessageCount} questions (a room is designed for {LevelContentRules.MinQuestionsPerRoom}-{LevelContentRules.MaxQuestionsPerRoom})"));
    }
}
