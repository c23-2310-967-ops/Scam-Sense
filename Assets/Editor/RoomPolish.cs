#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Light, colour and sound settings for the five rooms. It sets fixed values, so it is safe to run again; the layout,
/// furniture and puzzles are not touched. The extra props come from EnvironmentDressing.AddExtras.
///   Tools > Scam Sense > Environment > Polish Light, Colours and Sound
/// </summary>
public static class RoomPolish
{
    [MenuItem("Tools/Scam Sense/Environment/Polish Light, Colours and Sound")]
    public static void Apply()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string previous = SceneManager.GetActiveScene().path;

        // Ceilings, floors and walls that used to disappear into black.
        Tint("R2_Ceiling", "#505968"); Tint("R2_Floor", "#454F5F"); Tint("R2_Wall", "#465268");
        Tint("R3_Ceiling", "#4A5870"); Tint("R3_Floor", "#323C4B"); Tint("R3_Wall", "#2F4061"); Tint("R3_WallPanel", "#384B70");
        // Room 5's white floor used to merge with its walls and ceiling.
        Tint("R5_FloorTile", "#A9B0B8"); Tint("R5_TileSeam", "#8A929B");

        Room("Game", RoomSoundStyle.Home, "#7D7264", "#645749", "#544A40", WarmCeiling);
        Room("Room2_InvestigationOffice", RoomSoundStyle.Office, "#586479", "#48526A", "#414A5B");
        Room("Room3_DigitalTrap", RoomSoundStyle.NightOffice, "#66769A", "#56668C", "#56658A");
        Room("Room4_DigitalForensicsLab", RoomSoundStyle.Lab, "#808DAA", "#707D97", "#4C5667", Level4Cards);
        Room("Room5_MacLab", RoomSoundStyle.Classroom, "#C4CCD8", "#B8BDC4", "#BABEC4");

        AssetDatabase.SaveAssets();
        CinematicLighting.Apply();   // the lighting pass sets its own ambient, light and colour values on top
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
    }

    static void Room(string sceneName, RoomSoundStyle style, string sky, string sides, string ground, System.Action extra = null)
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + sceneName + ".unity");
        RenderSettings.ambientSkyColor = Hex(sky);
        RenderSettings.ambientEquatorColor = Hex(sides);
        RenderSettings.ambientGroundColor = Hex(ground);   // lights ceilings, which face down

        var audio = Object.FindFirstObjectByType<LevelAudio>(FindObjectsInactive.Include);
        if (audio == null) Debug.LogWarning(sceneName + ": no LevelAudio.");
        else
        {
            var so = new SerializedObject(audio);
            so.FindProperty("roomStyle").enumValueIndex = (int)style;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        extra?.Invoke();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Room 1's flat ceilings get their own warm colour; the green upper walls stay.</summary>
    static void WarmCeiling()
    {
        const string path = "Assets/Materials/L1_Ceiling.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Standard")), path);
        m.color = Hex("#A8937C");
        m.SetFloat("_Glossiness", 0.05f);
        EditorUtility.SetDirty(m);
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (r.name.StartsWith("Ceiling") && r.bounds.size.y < 0.3f && r.bounds.size.x * r.bounds.size.z > 15f) r.sharedMaterial = m;
    }

    /// <summary>Level 4's printed cards described a case the level no longer asks about: general checks instead.</summary>
    public static readonly string[,] EvidenceCards =
    {
        { "SENDER", "Is the full address the real one?" },
        { "LINK", "Where does it really go?" },
        { "REQUEST", "What does it want, and how fast?" },
        { "RECORDS", "Does the official source agree?" },
    };
    public const string WallTitle = "EVIDENCE WALL  ·  CHECK EVERY CLUE";
    public const string BoardTitle = "CASE-04  ·  HOW WE WORK A CASE";
    public const string BoardBody = "1   Read the whole message\n2   Check the sender and the link\n3   Compare with the official source\n4   Decide, then report it";
    public const string BoardNote = "don't stop at the first clue!";

    // Big and dark enough to read from where the player stands.
    public const float CardBodySize = 58f, BoardBodySize = 92f, BoardNoteSize = 84f;
    public static readonly Color32 CardInk = new Color32(0x11, 0x18, 0x27, 255);

    static void Level4Cards()
    {
        for (int i = 0; i < EvidenceCards.GetLength(0); i++)
        {
            SetText("EvidenceCard_" + (i + 1), "Head", EvidenceCards[i, 0], 0f, true);
            SetText("EvidenceCard_" + (i + 1), "Body", EvidenceCards[i, 1], CardBodySize, true);
        }
        SetText("WallLabel", "T", WallTitle);
        SetText("TimelineBoard", "Head", BoardTitle, 0f, true);
        SetText("TimelineBoard", "Body", BoardBody, BoardBodySize, true);
        SetText("TimelineBoard", "Note", BoardNote, BoardNoteSize);
    }

    static void SetText(string parent, string child, string text, float size = 0f, bool ink = false)
    {
        var p = GameObject.Find(parent);
        if (p != null)
            foreach (var t in p.GetComponentsInChildren<TMP_Text>(true))
                {
                if (t.name != child) continue;
                t.text = text;
                if (size > 0f) t.fontSize = t.fontSizeMax = size;
                if (ink) t.color = CardInk;
                EditorUtility.SetDirty(t);
                return;
            }
        Debug.LogWarning("Room 4: text not found: " + parent + "/" + child);
    }

    static void Tint(string material, string hex)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + material + ".mat");
        if (m == null) { Debug.LogWarning("Material not found: " + material); return; }
        m.color = Hex(hex);
        EditorUtility.SetDirty(m);
    }

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
}
#endif
