using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Links a question to the room evidence that proves its answer ("Your order list" proves the delivery text is fake).
/// Lives in the room's RoomPuzzleSet; optional, so a question without one plays exactly as before.
/// </summary>
[Serializable]
public class EvidenceCitation
{
    [Tooltip("Question-bank id, e.g. E02.")]
    public string questionId = "";
    [Tooltip("Key of the evidence (PuzzleReward id) that proves the answer.")]
    public string evidenceKey = "";
    [Tooltip("One short line: why this evidence proves it. Shown after answering.")]
    [TextArea(1, 3)] public string why = "";
    [Tooltip("Cross-check (before answering): what the record says about this message, side by side with it. " +
             "Neutral facts only: it must never state the verdict. Empty = a generic 'compare them' line.")]
    [TextArea(1, 3)] public string fact = "";
}

/// <summary>The outcome of cross-checking one piece of evidence against the open message.</summary>
public enum CrossCheckResult { None, Match, NotRelated, OutOfTries, NotFound }

/// <summary>
/// "Cite your evidence": before answering, the player may tap the piece of room evidence that proves their answer.
/// Optional (answering without citing works as before) and never changes points, so pass marks and class records
/// stay valid. After answering, the feedback names the evidence that proves it; the run counts correct citations
/// for the results screen.
/// </summary>
public static class EvidenceCitations
{
    /// <summary>Evidence key the player tapped for the question on screen ("" = none).</summary>
    public static string Selected { get; private set; } = "";
    /// <summary>Questions answered this run that had a citation, and how many were cited correctly.</summary>
    public static int Possible { get; private set; }
    public static int Cited { get; private set; }

    static readonly HashSet<string> resolved = new HashSet<string>();

    public static void ResetRun()
    {
        Selected = "";
        Possible = Cited = 0;
        CrossChecksMade = CrossChecksMissed = 0;
        resolved.Clear();
        lines.Clear();
        tried.Clear();
    }

    // ---------- Cross-check (2026-12-17) ----------
    // The player compares the open message with one of their records. The right record lights up and shows, side by
    // side, what it says about the message (a neutral fact: the player still decides SCAM / LEGITIMATE). A record
    // that has nothing to do with the message is marked as such. Two wrong pairings per message, then the tray
    // locks, so tapping every record is not a strategy. Never changes points.

    /// <summary>Wrong pairings allowed per message before the tray locks.</summary>
    public const int MaxMisses = 2;
    public static int CrossChecksMade { get; private set; }
    public static int CrossChecksMissed { get; private set; }
    /// <summary>Raised after every cross-check (presenters refresh; the HUD / board react).</summary>
    public static event Action<string, string, CrossCheckResult> CrossChecked;
    /// <summary>Response time pauses while the player reads a cross-check result.</summary>
    public static bool PausesTimer => Time.time < pauseUntil;
    static float pauseUntil;

    static readonly Dictionary<string, List<string>> tried = new Dictionary<string, List<string>>();

    /// <summary>Records already tried for this message (in order).</summary>
    public static IReadOnlyList<string> Tried(string questionId) =>
        questionId != null && tried.TryGetValue(questionId, out var l) ? l : (IReadOnlyList<string>)Array.Empty<string>();

    public static int Misses(string questionId)
    {
        var c = For(questionId);
        int n = 0;
        foreach (var k in Tried(questionId)) if (c == null || k != c.evidenceKey) n++;
        return n;
    }

    /// <summary>The message was matched to its record (the tray's choice is final).</summary>
    public static bool Matched(string questionId)
    {
        var c = For(questionId);
        if (c == null) return false;
        foreach (var k in Tried(questionId)) if (k == c.evidenceKey) return true;
        return false;
    }

    /// <summary>Pure rule (unit-tested): what happens when <paramref name="key"/> is cross-checked.</summary>
    public static CrossCheckResult Evaluate(EvidenceCitation c, string key, int missesSoFar, bool alreadyMatched)
    {
        if (c == null || string.IsNullOrEmpty(key)) return CrossCheckResult.None;
        if (alreadyMatched) return CrossCheckResult.None;
        if (missesSoFar >= MaxMisses) return CrossCheckResult.OutOfTries;
        return key == c.evidenceKey ? CrossCheckResult.Match : CrossCheckResult.NotRelated;
    }

    /// <summary>Cross-checks a found record against the message on screen.</summary>
    public static CrossCheckResult CrossCheck(string questionId, string key)
    {
        var c = For(questionId);
        if (c == null || string.IsNullOrEmpty(key)) return CrossCheckResult.None;
        if (!HasFound(key)) return CrossCheckResult.NotFound;
        foreach (var k in Tried(questionId)) if (k == key) return CrossCheckResult.None;
        var r = Evaluate(c, key, Misses(questionId), Matched(questionId));
        if (r != CrossCheckResult.Match && r != CrossCheckResult.NotRelated) return r;
        if (!tried.TryGetValue(questionId, out var l)) tried[questionId] = l = new List<string>();
        l.Add(key);
        CrossChecksMade++;
        if (r == CrossCheckResult.Match) { Selected = key; pauseUntil = Time.time + 6f; }
        else { CrossChecksMissed++; pauseUntil = Time.time + 2f; }
        FurnitureSounds.Play2D(r == CrossCheckResult.Match ? FurnitureSounds.Kind.Match : FurnitureSounds.Kind.Mismatch, 0.8f);
        CrossChecked?.Invoke(questionId, key, r);
        return r;
    }

    /// <summary>The side-by-side line for a matched record (rich text).</summary>
    public static string FactLine(string questionId)
    {
        var c = For(questionId);
        if (c == null) return "";
        string fact = !string.IsNullOrEmpty(c.fact) ? c.fact : "This record covers the same thing as the message. Compare the two before you decide.";
        return $"<b>{Title(c.evidenceKey)}</b>: {fact}";
    }

    public static void Select(string key) => Selected = Selected == key ? "" : key ?? "";
    public static void ClearSelection() => Selected = "";

    static RoomPuzzleSet Set => PuzzleDirector.Current != null ? PuzzleDirector.Current.Set : null;

    public static EvidenceCitation For(string questionId)
    {
        var s = Set;
        if (s == null || s.citations == null || string.IsNullOrEmpty(questionId)) return null;
        return s.citations.Find(c => c != null && c.questionId == questionId);
    }

    /// <summary>Evidence the player has found in this room so far.</summary>
    public static IReadOnlyList<PuzzleEvidence> Found()
    {
        var st = PuzzleDirector.Current != null ? PuzzleDirector.Current.State : null;
        if (st == null) return Array.Empty<PuzzleEvidence>();
        // Consequence records (a trusted scam's aftermath) are not evidence: never offered as a cross-check.
        var list = new List<PuzzleEvidence>(st.Evidence.Count);
        foreach (var e in st.Evidence) if (e != null && !RoomConsequences.IsConsequence(e.key)) list.Add(e);
        return list;
    }

    public static bool HasFound(string key)
    {
        foreach (var e in Found()) if (e.key == key) return true;
        return false;
    }

    /// <summary>The evidence's title (from the room data, so it works before the player has found it).</summary>
    public static string Title(string key)
    {
        foreach (var e in Found()) if (e.key == key) return e.title;
        var s = Set;
        if (s != null)
            foreach (var el in s.elements)
                if (el != null)
                    foreach (var r in el.rewards)
                        if (r != null && r.type == PuzzleRewardType.AddEvidence && r.Key == key) return r.title;
        return key;
    }

    /// <summary>Where the evidence is found (for "you hadn't found it yet" feedback).</summary>
    static string Source(string key)
    {
        var s = Set;
        if (s != null)
            foreach (var el in s.elements)
                if (el != null)
                    foreach (var r in el.rewards)
                        if (r != null && r.type == PuzzleRewardType.AddEvidence && r.Key == key) return el.displayName;
        return "";
    }

    /// <summary>
    /// The feedback line for an answered question (rich text, starts with a blank line; "" when the question has no
    /// citation). Counts the question once per run.
    /// </summary>
    public static string Resolve(ScamMessage m)
    {
        var c = m != null ? For(m.id) : null;
        if (c == null) return "";
        // First call for this answer decides it; later calls (other feedback panels, follow-ups) reuse the same line.
        if (lines.TryGetValue(m.id, out var cached)) return cached;

        bool right = Selected == c.evidenceKey;
        Selected = "";
        if (resolved.Add(m.id))
        {
            Possible++;
            if (right) Cited++;
        }
        string title = Title(c.evidenceKey);
        string line;
        if (right)
            line = $"\n\n<color={UIKit.HexSafe}><b>✓ ROOM EVIDENCE</b></color>   <b>{title}</b>: {c.why}";
        else if (HasFound(c.evidenceKey))
            line = $"\n\n<color={UIKit.HexAccent}><b>ROOM EVIDENCE THAT PROVES IT</b></color>   <b>{title}</b>: {c.why}";
        else
        {
            string where = Source(c.evidenceKey);
            line = $"\n\n<color={UIKit.HexAccent}><b>ROOM EVIDENCE YOU MISSED</b></color>   <b>{title}</b>" +
                   (string.IsNullOrEmpty(where) ? "" : $" ({where})") + $": {c.why}";
        }
        lines[m.id] = line;
        return line;
    }

    /// <summary><see cref="Resolve"/> in two parts: the heading ("ROOM EVIDENCE YOU MISSED") and the evidence itself ("" = no citation).</summary>
    public static (string heading, string text) ResolveParts(ScamMessage m)
    {
        string line = Resolve(m).Trim();
        int end = line.IndexOf("</color>", System.StringComparison.Ordinal);
        return end < 0 ? ("", "") : (UIKit.StripRichText(line.Substring(0, end)), line.Substring(end + "</color>".Length).Trim());
    }

    /// <summary>A question is shown again (follow-up re-check): its citation can be decided afresh, without recounting.</summary>
    public static void Reopen(string questionId)
    {
        if (!string.IsNullOrEmpty(questionId)) lines.Remove(questionId);
    }

    static readonly Dictionary<string, string> lines = new Dictionary<string, string>();
}

/// <summary>
/// The Cross-check tray on an answer card (2026-12-17; was the optional "cite evidence" chips): a header, one chip per
/// record found so far, and a result line. Tapping a record compares it with the message: the right record lights up
/// and its fact is shown side by side with the message; an unrelated record is crossed out. After
/// <see cref="EvidenceCitations.MaxMisses"/> misses the tray locks. Shown only for questions that have a citation in the
/// current room. The matched record counts as the cited evidence when the verdict is given.
/// </summary>
public class EvidenceCiteRow : MonoBehaviour
{
    const int MaxChips = 5;

    TMP_Text header, result;
    RectTransform chips;
    float fontSize, chipHeight;
    bool locked;
    string questionId = "";

    public static EvidenceCiteRow Build(Transform parent, float fontSize = 19f, float chipHeight = 46f)
    {
        var r = UIKit.Rect("CiteEvidence", parent);
        UIKit.Vertical(r, 0, 6);
        var row = r.gameObject.AddComponent<EvidenceCiteRow>();
        row.fontSize = fontSize;
        row.chipHeight = chipHeight;
        row.header = UIKit.Text(r, "Header", "", fontSize - 1f, UIKit.TextSecondary);
        row.chips = UIKit.Rect("Chips", r);
        var h = UIKit.Horizontal(row.chips, 10, TextAnchor.MiddleLeft);
        h.childForceExpandWidth = false;
        UIKit.Size(row.chips, -1, chipHeight);
        row.result = UIKit.Text(r, "Result", "", fontSize - 1f, UIKit.TextPrimary);
        row.result.gameObject.SetActive(false);
        r.gameObject.SetActive(false);
        return row;
    }

    /// <summary>Shows the tray for this question (hidden when the question has no citation in this room).</summary>
    public void Show(ScamMessage m)
    {
        EvidenceCitations.ClearSelection();
        questionId = m != null ? m.id : "";
        if (m != null)
        {
            EvidenceCitations.Reopen(m.id);
            // A follow-up re-check keeps the earlier match: it still counts as the cited evidence.
            if (EvidenceCitations.Matched(m.id)) EvidenceCitations.Select(EvidenceCitations.For(m.id).evidenceKey);
        }
        locked = false;
        bool on = m != null && EvidenceCitations.For(m.id) != null;
        gameObject.SetActive(on);
        if (on) Render();
    }

    public void Hide() => gameObject.SetActive(false);

    /// <summary>After answering: the chips stop responding (the choice is final).</summary>
    public void Lock()
    {
        locked = true;
        foreach (var b in chips.GetComponentsInChildren<Button>(true)) UIKit.SetInteractable(b, false);
    }

    void Tap(string key)
    {
        if (locked) return;
        EvidenceCitations.CrossCheck(questionId, key);
        Render();
        if (TryGetComponent<RectTransform>(out var rt)) StartCoroutine(Pulse(rt));
    }

    static System.Collections.IEnumerator Pulse(RectTransform rt)
    {
        for (float t = 0f; t < 0.25f; t += Time.unscaledDeltaTime)
        {
            rt.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(t / 0.25f * Mathf.PI));
            yield return null;
        }
        rt.localScale = Vector3.one;
    }

    void Render()
    {
        foreach (Transform c in chips) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        var found = EvidenceCitations.Found();
        if (found.Count == 0)
        {
            header.text = $"<color={UIKit.HexWarning}><b>CROSS-CHECK</b></color>   No records yet. Search the room for evidence to compare with this message.";
            chips.gameObject.SetActive(false);
            result.gameObject.SetActive(false);
            return;
        }
        bool matched = EvidenceCitations.Matched(questionId);
        int misses = EvidenceCitations.Misses(questionId);
        bool spent = !matched && misses >= EvidenceCitations.MaxMisses;
        var tried = EvidenceCitations.Tried(questionId);

        header.text = matched
            ? $"<color={UIKit.HexAccent}><b>CROSS-CHECK</b></color>   Record found. Compare it with the message, then decide."
            : spent
                ? $"<color={UIKit.HexWarning}><b>CROSS-CHECK</b></color>   No cross-checks left. Decide from the message itself."
                : $"<color={UIKit.HexAccent}><b>CROSS-CHECK</b></color>   Which of your records covers this message? " +
                  $"<color={UIKit.HexSecondary}>({EvidenceCitations.MaxMisses - misses} {(EvidenceCitations.MaxMisses - misses == 1 ? "miss" : "misses")} left)</color>";
        chips.gameObject.SetActive(true);
        int start = Mathf.Max(0, found.Count - MaxChips);   // newest finds, if there are many
        for (int i = start; i < found.Count; i++)
        {
            var e = found[i];
            string key = e.key;
            bool wasTried = false;
            foreach (var k in tried) if (k == key) wasTried = true;
            bool isMatch = matched && EvidenceCitations.Selected == key;
            string label = isMatch ? "✓  " + e.title : wasTried ? "✕  " + e.title : e.title;
            var b = UIKit.HudButton(chips, label, () => Tap(key), isMatch ? UIKit.HudVariant.Primary : UIKit.HudVariant.Secondary, fontSize);
            b.name = "Cite_" + key;
            if (locked || matched || spent || wasTried) UIKit.SetInteractable(b, false);
            var lbl = b.GetComponentInChildren<TMP_Text>(true);
            float w = lbl != null ? lbl.GetPreferredValues(lbl.text).x : 160f;
            var le = UIKit.Size(b, Mathf.Clamp(w + 70f, 140f, 420f), chipHeight);
            le.minWidth = 90f;   // chips shrink to fit the card instead of pushing it wider
            if (lbl != null)
            {
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 13f;
                lbl.fontSizeMax = fontSize;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.overflowMode = TextOverflowModes.Ellipsis;
                if (wasTried && !isMatch) lbl.alpha = 0.55f;
            }
        }

        string last = tried.Count > 0 ? tried[tried.Count - 1] : "";
        if (matched)
            result.text = $"<color={UIKit.HexSafe}><b>MATCHING RECORD</b></color>   {EvidenceCitations.FactLine(questionId)}";
        else if (last.Length > 0)
            result.text = $"<color={UIKit.HexWarning}><b>NOT RELATED</b></color>   <b>{EvidenceCitations.Title(last)}</b> says nothing about this message.";
        else result.text = "";
        result.gameObject.SetActive(result.text.Length > 0);
    }
}
