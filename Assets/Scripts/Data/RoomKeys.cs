using UnityEngine;

/// <summary>
/// Which key opens the way out of a room. Every level with a next room has one key, named in its LevelDefinition
/// (Exit Key) and identified by the room it opens, so the same key can never exist twice.
/// There is no separate key save: owning a key IS the saved unlock of the next room (LocalDataManager), which already
/// survives restarts, syncs to the cloud and is cleared by RESET PROGRESS. Saves made before keys existed therefore
/// own the keys of every room they had unlocked.
/// </summary>
public static class RoomKeys
{
    public const string DefaultName = "Room Key";

    /// <summary>False for the last room: there is nothing left to open.</summary>
    public static bool HasKey(LevelDefinition level) => level != null && !string.IsNullOrEmpty(level.nextLevelId);

    /// <summary>The key's identity, e.g. "key_level_2" (it opens level_2); null for the last room.</summary>
    public static string IdFor(LevelDefinition level) => HasKey(level) ? "key_" + level.nextLevelId : null;

    public static string NameOf(LevelDefinition level) =>
        level == null || string.IsNullOrWhiteSpace(level.exitKeyName) ? DefaultName : level.exitKeyName.Trim();

    /// <summary>True once the player has earned the key to the room after <paramref name="level"/>.</summary>
    public static bool Owns(LevelDefinition level) => HasKey(level) && ProgressController.IsUnlocked(level.nextLevelId);
}
