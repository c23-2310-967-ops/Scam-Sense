#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tools > Scam Sense > Escape Room > Validate Puzzle Sets
/// Checks every RoomPuzzleSet asset (references, locks, code clues, question gates, and that the room can be solved
/// from an empty start). If the open scene has a PuzzleDirector, its set is also checked against the scene's
/// PuzzleNodes. Results go to the Console; nothing is changed.
/// </summary>
public static class PuzzleSetTools
{
    [MenuItem("Tools/Scam Sense/Escape Room/Validate Puzzle Sets", priority = 41)]
    public static void ValidateAll()
    {
        var sb = new StringBuilder();
        int errors = 0, warnings = 0;
        var director = Object.FindFirstObjectByType<PuzzleDirector>();
        var sceneIds = director != null ? SceneNodeIds() : null;

        foreach (var set in AllSets())
        {
            var issues = PuzzleSetValidator.Validate(set, director != null && director.Set == set ? sceneIds : null);
            sb.AppendLine($"{set.name} ({set.levelId}): {(issues.Count == 0 ? "OK" : issues.Count + " issue(s)")}");
            foreach (var i in issues)
            {
                sb.AppendLine("   " + i);
                if (i.IsError) errors++; else warnings++;
            }
        }
        string summary = $"Puzzle sets: {errors} error(s), {warnings} warning(s).\n{sb}";
        if (errors > 0) Debug.LogError(summary); else if (warnings > 0) Debug.LogWarning(summary); else Debug.Log(summary);
    }

    /// <summary>
    /// Tools > Scam Sense > Escape Room > Refill Puzzle Sets From Content: rewrites Assets/Puzzles/Level1-5_PuzzleSet.asset
    /// from RoomPuzzleContent (evidence text, gates, citations) without opening or rebuilding any room scene.
    /// Element ids stay the same, so the scenes' furniture keeps working.
    /// </summary>
    [MenuItem("Tools/Scam Sense/Escape Room/Refill Puzzle Sets From Content", priority = 42)]
    public static void RefillSets()
    {
        for (int level = 1; level <= 5; level++)
        {
            var set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(RoomInvestigationBuilder.SetPath(level));
            if (set == null) { Debug.LogWarning($"Level {level}: no puzzle set at {RoomInvestigationBuilder.SetPath(level)} (build the room first)."); continue; }
            RoomPuzzleContent.Fill(level, set);
            EditorUtility.SetDirty(set);
        }
        AssetDatabase.SaveAssets();
        ValidateAll();
    }

    public static IEnumerable<RoomPuzzleSet> AllSets() =>
        AssetDatabase.FindAssets("t:RoomPuzzleSet")
            .Select(g => AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(s => s != null);

    /// <summary>Node ids of every PuzzleNode in the open scenes (inactive ones too).</summary>
    public static HashSet<string> SceneNodeIds()
    {
        var ids = new HashSet<string>();
        foreach (var n in Object.FindObjectsByType<PuzzleNode>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!string.IsNullOrEmpty(n.nodeId)) ids.Add(n.nodeId);
        return ids;
    }
}
#endif
