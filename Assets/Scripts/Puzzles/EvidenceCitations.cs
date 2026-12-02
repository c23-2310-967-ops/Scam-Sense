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
}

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
        resolved.Clear();
        lines.Clear();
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
        return st != null ? st.Evidence : (IReadOnlyList<PuzzleEvidence>)Array.Empty<PuzzleEvidence>();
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

    /// <summary>A question is shown again (follow-up re-check): its citation can be decided afresh, without recounting.</summary>
    public static void Reopen(string questionId)
    {
        if (!string.IsNullOrEmpty(questionId)) lines.Remove(questionId);
    }

    static readonly Dictionary<string, string> lines = new Dictionary<string, string>();
}

/// <summary>
/// The "cite evidence" row on an answer card: a small header and one chip per piece of evidence found so far.
/// Shown only for questions that have a citation in the current room; tapping a chip selects it (tap again to clear).
/// </summary>
public class EvidenceCiteRow : MonoBehaviour
{
    const int MaxChips = 4;

    TMP_Text header;
    RectTransform chips;
    float fontSize, chipHeight;
    bool locked;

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
        r.gameObject.SetActive(false);
        return row;
    }

    /// <summary>Shows the row for this question (hidden when the question has no citation in this room).</summary>
    public void Show(ScamMessage m)
    {
        EvidenceCitations.ClearSelection();
        if (m != null) EvidenceCitations.Reopen(m.id);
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

    void Render()
    {
        foreach (Transform c in chips) { c.gameObject.SetActive(false); Destroy(c.gameObject); }
        var found = EvidenceCitations.Found();
        if (found.Count == 0)
        {
            header.text = $"<color={UIKit.HexWarning}><b>ROOM EVIDENCE</b></color>   None found yet. Search the room to back up your answer.";
            chips.gameObject.SetActive(false);
            return;
        }
        header.text = $"<color={UIKit.HexAccent}><b>CITE ROOM EVIDENCE</b></color>   Optional: tap what proves your answer.";
        chips.gameObject.SetActive(true);
        int start = Mathf.Max(0, found.Count - MaxChips);   // newest finds, if there are many
        for (int i = start; i < found.Count; i++)
        {
            var e = found[i];
            bool on = EvidenceCitations.Selected == e.key;
            string key = e.key;
            var b = UIKit.HudButton(chips, (on ? "✓  " : "") + e.title, () => { if (locked) return; EvidenceCitations.Select(key); Render(); },
                                    on ? UIKit.HudVariant.Primary : UIKit.HudVariant.Secondary, fontSize);
            b.name = "Cite_" + key;
            var label = b.GetComponentInChildren<TMP_Text>(true);
            float w = label != null ? label.GetPreferredValues(label.text).x : 160f;
            var le = UIKit.Size(b, Mathf.Clamp(w + 70f, 140f, 420f), chipHeight);
            le.minWidth = 90f;   // chips shrink to fit the card instead of pushing it wider
            if (label != null)
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 13f;
                label.fontSizeMax = fontSize;
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Ellipsis;
            }
        }
    }
}
