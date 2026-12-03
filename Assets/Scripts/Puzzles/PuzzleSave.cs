using System;
using UnityEngine;

/// <summary>
/// Keeps each room's puzzle progress (opened furniture, items, clues, notebook) between sessions and replays, per
/// player profile. Stored locally in PlayerPrefs next to the main save, but separate from the cloud-synced progress so
/// the score/unlock sync is unaffected. RESET PROGRESS also clears it: a save older than the last reset is ignored.
/// </summary>
public static class PuzzleSave
{
    // v2 (2026-12-03): rooms were redesigned and every question now needs its evidence, so older saves (which could
    // open every question at once) are dropped. Scores, stars and unlocked rooms are saved elsewhere and are kept.
    const string BaseKey = "scamsense_puzzles_v2";

    static string Key(string levelId)
    {
        string profile = LocalDataManager.ProfileId;
        return BaseKey + "_" + (string.IsNullOrEmpty(profile) ? "local" : profile) + "_" + levelId;
    }

    /// <summary>The saved progress for a room, or null (none, unreadable, or older than RESET PROGRESS).</summary>
    public static PuzzleProgress Load(string levelId)
    {
        if (string.IsNullOrEmpty(levelId)) return null;
        string json = PlayerPrefs.GetString(Key(levelId), "");
        if (string.IsNullOrEmpty(json)) return null;
        try
        {
            var p = JsonUtility.FromJson<PuzzleProgress>(json);
            if (p == null || p.levelId != levelId) return null;
            if (p.savedUtc <= LocalDataManager.ResetUtc) return null;
            return p;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"PuzzleSave: couldn't read the saved puzzles for {levelId} ({e.Message}); starting fresh.");
            return null;
        }
    }

    public static void Save(PuzzleProgress p)
    {
        if (p == null || string.IsNullOrEmpty(p.levelId)) return;
        p.savedUtc = DateTime.UtcNow.Ticks;
        PlayerPrefs.SetString(Key(p.levelId), JsonUtility.ToJson(p));
        PlayerPrefs.Save();
    }

    public static void Clear(string levelId)
    {
        if (string.IsNullOrEmpty(levelId)) return;
        PlayerPrefs.DeleteKey(Key(levelId));
        PlayerPrefs.Save();
    }
}
