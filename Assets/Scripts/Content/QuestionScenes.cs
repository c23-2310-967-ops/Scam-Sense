using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// How a case question is presented: as a phone call, chat, web page... or a plain case file when it isn't listed.
/// Looks only: the list is Resources/Content/question_scenes.json, kept apart from the question bank so the validated
/// questions (and their cloud copies) never change. The question's own text is split into parts, never rewritten.
/// </summary>
public static class QuestionScenes
{
    [Serializable]
    public class Scene
    {
        public string id = "";
        /// <summary>An <see cref="ActivityKind"/> name.</summary>
        public string kind = "";
        /// <summary>The words in quotes after a colon are what was said or posted: they get a speech bubble.</summary>
        public bool quote;
        /// <summary>It happens on a phone: the scenario is shown on the player's phone instead of the case sheet.</summary>
        public bool phone;
        /// <summary>Heading on the phone screen. Empty = the kind's title.</summary>
        public string title = "";
        /// <summary>The phone's status bar says "No SIM".</summary>
        public bool noSignal;

        public ActivityKind Kind => Enum.TryParse(kind, out ActivityKind k) && k != ActivityKind.None ? k : ActivityKind.Evidence;
    }

    /// <summary>The fewest questions each attempt at a level has on the phone and on a computer.</summary>
    [Serializable]
    public class LevelMinimum
    {
        public string levelId = "";
        public int phone, computer;
        /// <summary>The most phone questions an attempt may have; 0 = no limit.</summary>
        public int maxPhone;
    }

    /// <summary>
    /// A room slot that always gets one of these questions: the ones the room's evidence for that slot backs up
    /// (RoomPuzzleContent's slot gates and citations). Slot n = the n-th question after the tutorial's guided one.
    /// Only picks a question while its difficulty still has room in the level's draw, so the Easy/Medium/Hard mix
    /// never changes.
    /// </summary>
    [Serializable]
    public class SlotPin { public string levelId = ""; public int slot; public string[] ids = new string[0]; }

    [Serializable]
    class SceneList
    {
        public List<Scene> scenes = new List<Scene>();
        public List<LevelMinimum> minimums = new List<LevelMinimum>();
        public List<SlotPin> slots = new List<SlotPin>();
    }

    /// <summary>A question's text in reading order: before + quote + after = the scenario, then what is asked.</summary>
    public struct Parts { public string before, quote, after, question; }

    static SceneList file;
    static readonly Scene CaseFile = new Scene();

    static SceneList File
    {
        get
        {
            if (file != null) return file;
            var json = Resources.Load<TextAsset>("Content/question_scenes");
            return file = json != null ? JsonUtility.FromJson<SceneList>(json.text) : new SceneList();
        }
    }

    public static IReadOnlyList<Scene> All => File.scenes;

    public static LevelMinimum Minimum(string levelId) => File.minimums.Find(m => m.levelId == levelId);

    /// <summary>The level's slot pins, in slot order.</summary>
    public static List<SlotPin> Pins(string levelId)
    {
        var list = File.slots.FindAll(p => p != null && p.levelId == levelId && p.slot > 0 && p.ids != null && p.ids.Length > 0);
        list.Sort((a, b) => a.slot.CompareTo(b.slot));
        return list;
    }

    /// <summary>True if <paramref name="questionId"/> sits in a slot that is pinned to it (1-based slot).</summary>
    public static bool PinnedAt(string levelId, int slot, string questionId) =>
        File.slots.Exists(p => p != null && p.levelId == levelId && p.slot == slot && p.ids != null && Array.IndexOf(p.ids, questionId) >= 0);

    /// <summary>Always arrives on the phone: a text, a chat message, or a question marked for the phone.</summary>
    public static bool AlwaysOnPhone(ScamMessage m) =>
        m != null && (MessageChannels.OnPhone(m.channel) || (OnPhone(m) && For(m).phone));

    public static Scene For(ScamMessage m)
    {
        foreach (var s in All) if (m != null && s.id == m.id) return s;
        return CaseFile;
    }

    public static string Title(ActivityKind k) =>
        k == ActivityKind.Call ? "Phone call" : k == ActivityKind.Chat ? "Chat" : k == ActivityKind.Browser ? "Web page"
        : k == ActivityKind.Email ? "Email" : k == ActivityKind.Social ? "Social media post" : k == ActivityKind.Form ? "Online form"
        : k == ActivityKind.Network ? "Wi-Fi" : k == ActivityKind.Files ? "Computer screen" : "Case file";

    /// <summary>
    /// The question is read on the phone when it isn't opened on a computer: the ones marked for it, and any chat.
    /// </summary>
    public static bool OnPhone(ScamMessage m)
    {
        if (m == null || m.channel != MessageChannel.Question || !m.HasChoices || m.HasActivity) return false;
        var s = For(m);
        return (s.phone || s.Kind == ActivityKind.Chat) && TrySplit(m.body, false, out _);
    }

    public static string PhoneTitle(Scene s) => string.IsNullOrEmpty(s.title) ? Title(s.Kind) : s.title;

    /// <summary>
    /// The scenario in reading order, with every quote after a colon (what was said or sent) as its own piece.
    /// A quote in brackets, such as a translation, stays with its sentence.
    /// </summary>
    public static List<(string text, bool said)> Segments(string scenario, bool quote)
    {
        var list = new List<(string, bool)>();
        int from = 0;
        void Add(int to, bool said)
        {
            string t = scenario.Substring(from, to - from).Trim();
            if (t.Length > 0) list.Add((t, said));
            from = to;
        }
        if (quote)
            foreach (Match m in Regex.Matches(scenario, ":(</b>)? (\"[^\"]+\")(?![)])"))
            {
                Add(m.Groups[2].Index, false);
                Add(m.Groups[2].Index + m.Groups[2].Length, true);
            }
        Add(scenario.Length, false);
        return list;
    }

    /// <summary>False when the text has no scenario followed by a bold question: show it whole, as before.</summary>
    public static bool TrySplit(string body, bool quote, out Parts parts)
    {
        parts = new Parts { before = "", quote = "", after = "", question = "" };
        string text = (body ?? "").Trim();
        int ask = text.EndsWith("</b>") ? text.LastIndexOf("<b>", StringComparison.Ordinal) : -1;
        if (ask <= 0) return false;
        string scenario = text.Substring(0, ask).Trim();
        parts.question = text.Substring(ask);
        parts.before = scenario;
        var m = quote ? Regex.Match(scenario, ":(</b>)? (\"[^\"]+\")") : Match.Empty;
        if (!m.Success) return true;
        var said = m.Groups[2];
        parts.before = scenario.Substring(0, said.Index).Trim();
        parts.quote = said.Value;
        parts.after = scenario.Substring(said.Index + said.Length).Trim();
        return true;
    }
}
