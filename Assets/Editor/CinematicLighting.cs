#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

/// <summary>
/// Lighting pass toward "dark, modern cybersecurity investigation, but readable" (Docs/Visual_Assessment_2026-12-16.md,
/// items 1.1, 1.2, 1.5 and 1.6). Sets fixed values, so it is safe to run again:
///   - ambient light, the strength and colour of named lights, and the floor / wall / ceiling colours per room, so floors,
///     walls and ceilings separate (dark floor, mid walls, light ceiling) and screen glows carry the cyan accent;
///   - a post-processing profile per room in Assets/Resources/PostFX/ (used at runtime by RoomPostFX);
///   - bakes every reflection probe into Assets/Scenes/&lt;scene&gt;_Probes/ and sets it to use that texture (Custom mode),
///     so metal and glass reflect the room instead of the default outdoor sky.
///   Tools > Scam Sense > Environment > Cinematic Lighting
/// Run it again after a room builder or "Polish Light, Colours and Sound" (which calls it at the end).
/// </summary>
public static class CinematicLighting
{
    const string PostFXFolder = "Assets/Resources/PostFX";
    const string ResourcesAsset = "Packages/com.unity.postprocessing/PostProcessing/PostProcessResources.asset";

    struct LightTweak
    {
        public string name; public float intensity, range; public string hex;
        public LightTweak(string name, float intensity, float range = 0f, string hex = null) { this.name = name; this.intensity = intensity; this.range = range; this.hex = hex; }
    }

    struct Grade
    {
        public float exposure, temperature, tint, saturation, contrast, bloom, vignette;
        public string vignetteHex;
    }

    class RoomLook
    {
        public string scene, sky, sides, ground;
        public LightTweak[] lights = new LightTweak[0];
        public (string material, string hex)[] colours = new (string, string)[0];
        public Grade grade;
    }

    static readonly RoomLook[] Rooms =
    {
        new RoomLook
        {
            // Level 1 stays a warm home; the upstairs investigation station keeps the cool, cyan monitor light.
            scene = "Game", sky = "#6E655A", sides = "#5A4F44", ground = "#4A4139",
            colours = new[] { ("L1_Ceiling", "#CFC3B2"), ("Room1/Warm Taupe", "#9A8C7E"), ("Room1/Beige", "#8C7058") },
            lights = new[] { new LightTweak("MonitorBiasLight", 1.4f, 2.4f), new LightTweak("Bedroom_DeskGlow", 1.0f, 2.0f) },
            grade = new Grade { exposure = 0.45f, temperature = 6f, tint = 0f, saturation = 4f, contrast = 12f, bloom = 0.5f, vignette = 0.26f, vignetteHex = "#1A120C" },
        },
        new RoomLook
        {
            scene = "Room2_InvestigationOffice", sky = "#4C576C", sides = "#3E485C", ground = "#394152",
            colours = new[] { ("R2_Floor", "#3A4352") },
            lights = new[]
            {
                new LightTweak("Ceiling_1", 1.2f, 0f, "#D6E2FF"), new LightTweak("Ceiling_2", 1.2f, 0f, "#D6E2FF"),
                new LightTweak("MonitorGlow", 1.4f, 2.6f), new LightTweak("Comms_ScreenGlow", 0.8f, 2.4f),
            },
            grade = new Grade { exposure = 0.85f, temperature = -3f, tint = 0f, saturation = -4f, contrast = 8f, bloom = 0.7f, vignette = 0.24f, vignetteHex = "#050A14" },
        },
        new RoomLook
        {
            scene = "Room3_DigitalTrap", sky = "#5C6B8C", sides = "#4D5C80", ground = "#4E5C7E",
            lights = new[]
            {
                new LightTweak("WallDisplayGlow", 0.85f), new LightTweak("Dashboard_Glow", 0.8f), new LightTweak("CaseMonitorGlow", 0.9f),
                new LightTweak("MainMonitorGlow", 1.0f), new LightTweak("Rack_Accent", 0.6f),
            },
            grade = new Grade { exposure = 0.9f, temperature = -4f, tint = 0f, saturation = -6f, contrast = 8f, bloom = 0.9f, vignette = 0.26f, vignetteHex = "#030812" },
        },
        new RoomLook
        {
            scene = "Room4_DigitalForensicsLab", sky = "#5E6A82", sides = "#4F5A70", ground = "#3E4656",
            colours = new[] { ("R4_Ceiling", "#A0A7B1"), ("R4_Floor", "#555C66"), ("R4_Wall", "#9AA2AC") },
            lights = new[]
            {
                new LightTweak("Fill_Lab", 0.6f), new LightTweak("Fill_West", 0.4f), new LightTweak("Network_Glow", 0.9f, 2.6f),
                new LightTweak("FinalCase_Glow", 0.9f, 2.4f), new LightTweak("EvidenceWall_Spot", 2.5f),
            },
            grade = new Grade { exposure = 0.85f, temperature = -3f, tint = 0f, saturation = -4f, contrast = 8f, bloom = 0.7f, vignette = 0.24f, vignetteHex = "#050A14" },
        },
        new RoomLook
        {
            // The campus Mac lab stays a bright daytime room, with more contrast and stronger window light.
            scene = "Room5_MacLab", sky = "#A3ACB9", sides = "#959CA6", ground = "#8E949C",
            colours = new[] { ("R5_FloorTile", "#949CA6"), ("R5_CeilingTile", "#E2E5E8") },
            lights = new[] { new LightTweak("Fill_Room", 0.4f), new LightTweak("Daylight_West", 1.7f), new LightTweak("Daylight_East", 1.6f) },
            grade = new Grade { exposure = 0.3f, temperature = -2f, tint = 0f, saturation = 2f, contrast = 12f, bloom = 0.45f, vignette = 0.20f, vignetteHex = "#0A0E14" },
        },
    };

    /// <summary>The menu's 3D background (no lighting changes, only the grade).</summary>
    static readonly Grade MenuBackdrop = new Grade { exposure = 0.75f, temperature = -4f, tint = 0f, saturation = -2f, contrast = 10f, bloom = 0.8f, vignette = 0.32f, vignetteHex = "#030812" };

    // ------------------------------------------------------------------ entry points

    [MenuItem("Tools/Scam Sense/Environment/Cinematic Lighting")]
    public static void ApplyMenu()
    {
        if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Apply();
    }

    /// <summary>Applies everything. The scene that was open is open again afterwards.</summary>
    public static void Apply()
    {
        string previous = SceneManager.GetActiveScene().path;
        EnsureConfig();
        foreach (var room in Rooms)
        {
            foreach (var (material, hex) in room.colours) Tint(material, hex);
            Profile(room.scene, room.grade);
        }
        Profile("MenuBackdrop_Room1", MenuBackdrop);
        AssetDatabase.SaveAssets();

        FixturesAndScreens.Apply();   // LED panels and screen content first, so the reflection probes capture them
        foreach (var room in Rooms) Scene(room);
        AssetDatabase.SaveAssets();
        if (!string.IsNullOrEmpty(previous)) EditorSceneManager.OpenScene(previous);
        Debug.Log("CinematicLighting: lights, colours, post-processing profiles and reflection probes updated in all five rooms.");
    }

    // ------------------------------------------------------------------ scenes

    static void Scene(RoomLook room)
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/" + room.scene + ".unity", OpenSceneMode.Single);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex(room.sky);
        RenderSettings.ambientEquatorColor = Hex(room.sides);
        RenderSettings.ambientGroundColor = Hex(room.ground);

        var lights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var t in room.lights)
        {
            bool found = false;
            foreach (var l in lights)
            {
                if (l.name != t.name) continue;
                found = true;
                l.intensity = t.intensity;
                if (t.range > 0f) l.range = t.range;
                if (t.hex != null) l.color = Hex(t.hex);
                EditorUtility.SetDirty(l);
            }
            if (!found) Debug.LogWarning($"CinematicLighting: {room.scene} has no light '{t.name}'.");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        BakeProbes(scene);
        EditorSceneManager.SaveScene(scene);
    }

    /// <summary>Bakes each reflection probe to an .exr next to the scene and makes the probe use it.</summary>
    static void BakeProbes(Scene scene)
    {
        string short_ = scene.name == "Room2_InvestigationOffice" ? "Room2" : scene.name;   // Room 2 already had Room2_Probes
        string folder = $"Assets/Scenes/{short_}_Probes";
        foreach (var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Scenes", short_ + "_Probes");
            string path = $"{folder}/{probe.name}.exr";
            probe.mode = ReflectionProbeMode.Custom;   // keep the texture even without a lighting bake
            probe.customBakedTexture = null;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            if (!Lightmapping.BakeReflectionProbe(probe, path)) { Debug.LogWarning("CinematicLighting: could not bake " + probe.name); continue; }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
            EditorUtility.SetDirty(probe);
        }
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // ------------------------------------------------------------------ post-processing

    static void EnsureConfig()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(PostFXFolder)) AssetDatabase.CreateFolder("Assets/Resources", "PostFX");
        string path = PostFXFolder + "/RoomPostFXConfig.asset";
        var config = AssetDatabase.LoadAssetAtPath<RoomPostFXConfig>(path);
        if (config == null) { config = ScriptableObject.CreateInstance<RoomPostFXConfig>(); AssetDatabase.CreateAsset(config, path); }
        config.resources = AssetDatabase.LoadAssetAtPath<PostProcessResources>(ResourcesAsset);
        if (config.resources == null) Debug.LogError("CinematicLighting: Post Processing package resources not found at " + ResourcesAsset);
        EditorUtility.SetDirty(config);
    }

    static void Profile(string sceneName, Grade g)
    {
        string path = $"{PostFXFolder}/{sceneName}.asset";
        var p = AssetDatabase.LoadAssetAtPath<PostProcessProfile>(path);
        if (p == null) { p = ScriptableObject.CreateInstance<PostProcessProfile>(); AssetDatabase.CreateAsset(p, path); }

        var grading = Setting<ColorGrading>(p);
        grading.gradingMode.Override(GradingMode.HighDefinitionRange);
        grading.tonemapper.Override(Tonemapper.ACES);
        grading.postExposure.Override(g.exposure);
        grading.temperature.Override(g.temperature);
        grading.tint.Override(g.tint);
        grading.saturation.Override(g.saturation);
        grading.contrast.Override(g.contrast);

        var bloom = Setting<Bloom>(p);
        bloom.intensity.Override(g.bloom);
        bloom.threshold.Override(1.0f);
        bloom.softKnee.Override(0.5f);
        bloom.diffusion.Override(6.5f);
        bloom.color.Override(new Color(0.85f, 0.93f, 1f));
        bloom.fastMode.Override(true);

        var vignette = Setting<Vignette>(p);
        vignette.intensity.Override(g.vignette);
        vignette.smoothness.Override(0.42f);
        vignette.rounded.Override(false);
        vignette.color.Override(Hex(g.vignetteHex));

        var ao = Setting<AmbientOcclusion>(p);
        ao.mode.Override(AmbientOcclusionMode.MultiScaleVolumetricObscurance);
        ao.intensity.Override(0.55f);
        ao.thicknessModifier.Override(1.2f);
        ao.color.Override(Color.black);

        EditorUtility.SetDirty(p);
        foreach (var s in p.settings) EditorUtility.SetDirty(s);
    }

    static T Setting<T>(PostProcessProfile p) where T : PostProcessEffectSettings
    {
        if (p.TryGetSettings(out T s)) { s.enabled.Override(true); return s; }
        s = p.AddSettings<T>();
        s.enabled.Override(true);
        s.name = typeof(T).Name;
        s.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(s, p);
        return s;
    }

    // ------------------------------------------------------------------ helpers

    static void Tint(string material, string hex)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/" + material + ".mat");
        if (m == null) { Debug.LogWarning("CinematicLighting: material not found: " + material); return; }
        m.color = Hex(hex);
        EditorUtility.SetDirty(m);
    }

    static Color Hex(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
}
#endif
