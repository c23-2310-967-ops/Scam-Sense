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

        public ActivityKind Kind => Enum.TryParse(kind, out ActivityKind k) && k != ActivityKind.None ? k : ActivityKind.Evidence;
    }

    [Serializable] class SceneList { public List<Scene> scenes = new List<Scene>(); }

    /// <summary>A question's text in reading order: before + quote + after = the scenario, then what is asked.</summary>
    public struct Parts { public string before, quote, after, question; }

    static List<Scene> all;
    static readonly Scene CaseFile = new Scene();

    public static IReadOnlyList<Scene> All
    {
        get
        {
            if (all != null) return all;
            var json = Resources.Load<TextAsset>("Content/question_scenes");
            return all = json != null ? JsonUtility.FromJson<SceneList>(json.text).scenes : new List<Scene>();
        }
    }

    public static Scene For(ScamMessage m)
    {
        foreach (var s in All) if (m != null && s.id == m.id) return s;
        return CaseFile;
    }

    public static string Title(ActivityKind k) =>
        k == ActivityKind.Call ? "Phone call" : k == ActivityKind.Chat ? "Chat" : k == ActivityKind.Browser ? "Web page"
        : k == ActivityKind.Email ? "Email" : k == ActivityKind.Social ? "Social media post" : k == ActivityKind.Form ? "Online form"
        : k == ActivityKind.Network ? "Wi-Fi" : k == ActivityKind.Files ? "Computer screen" : "Case file";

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
