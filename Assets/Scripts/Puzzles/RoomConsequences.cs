using System.Collections.Generic;
using UnityEngine;

/// <summary>What a trusted scam leaves behind in the room (2026-12-17 gameplay pass, plan C3).</summary>
[System.Serializable]
public class RoomConsequence
{
    [Tooltip("Title of the record added to the room (e.g. 'A second victim'). Empty = this room shows no consequence.")]
    public string title = "";
    [Tooltip("What happened because the scam was trusted. {message} = the message's sender or subject.")]
    [TextArea(2, 4)] public string body = "";
}

/// <summary>
/// Trusting a scam changes the room for the rest of the run (plan C3), on top of the wrong-answer card:
/// a warning record is pinned on the investigation board and listed in the Case Report, and the room's light shifts
/// a little toward amber. It never changes the score: scoring has already happened when QuizManager calls this.
/// The record is not evidence: the Cross-check tray never offers it (see <see cref="IsConsequence"/>).
/// </summary>
public static class RoomConsequences
{
    public const string KeyPrefix = "consequence_";
    static readonly Color Amber = new Color(1f, 0.62f, 0.25f);
    const float ShiftPerMistake = 0.12f;
    const int MaxShifts = 2;

    public static bool IsConsequence(string evidenceKey) => evidenceKey != null && evidenceKey.StartsWith(KeyPrefix);

    /// <summary>Consequence records in this run so far.</summary>
    public static int Count(PuzzleState state)
    {
        int n = 0;
        if (state != null) foreach (var e in state.Evidence) if (e != null && IsConsequence(e.key)) n++;
        return n;
    }

    /// <summary>The player trusted the scam <paramref name="m"/>. Adds its record once per message.</summary>
    public static bool ScamTrusted(ScamMessage m)
    {
        var dir = PuzzleDirector.Current;
        if (m == null || dir == null || dir.Set == null || dir.State == null) return false;
        var c = dir.Set.consequence;
        if (c == null || string.IsNullOrEmpty(c.title)) return false;
        string who = !string.IsNullOrEmpty(m.sender) ? m.sender : m.subject;
        string body = (c.body ?? "").Replace("{message}", string.IsNullOrEmpty(who) ? "that message" : $"the message from <b>{who}</b>");
        int before = Count(dir.State);
        if (!dir.State.AddEvidence(KeyPrefix + m.id, "⚠ " + c.title, body)) return false;
        if (before < MaxShifts) RenderSettings.ambientLight = Color.Lerp(RenderSettings.ambientLight, Amber * RenderSettings.ambientLight.maxColorComponent, ShiftPerMistake);
        return true;
    }
}
