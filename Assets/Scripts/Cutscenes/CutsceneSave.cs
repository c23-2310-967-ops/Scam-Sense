using System;
using UnityEngine;

/// <summary>
/// Which cutscenes each player profile has seen (local, PlayerPrefs, like PuzzleSave; not part of the cloud save).
/// RESET PROGRESS makes them all play again: a mark older than the last reset is ignored.
/// </summary>
public static class CutsceneSave
{
    static string Key(string id)
    {
        string profile = LocalDataManager.ProfileId;
        return "scamsense_cutscene_" + (string.IsNullOrEmpty(profile) ? "local" : profile) + "_" + id;
    }

    public static bool Seen(string id) =>
        long.TryParse(PlayerPrefs.GetString(Key(id), ""), out long at) && at > LocalDataManager.ResetUtc;

    public static void MarkSeen(string id)
    {
        PlayerPrefs.SetString(Key(id), DateTime.UtcNow.Ticks.ToString());
        PlayerPrefs.Save();
    }

    public static void Forget(string id) => PlayerPrefs.DeleteKey(Key(id));
}
