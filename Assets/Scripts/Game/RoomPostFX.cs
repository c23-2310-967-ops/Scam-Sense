using UnityEngine;
using UnityEngine.Rendering.PostProcessing;
using UnityEngine.SceneManagement;

/// <summary>
/// Cinematic post-processing for the rooms (Unity Post Processing v2, built-in pipeline): ACES tone mapping and a
/// per-room colour grade, bloom so screens and ceiling panels glow, a soft vignette and, on strong PCs, ambient
/// occlusion in corners and under furniture.
///   - Creates itself when a scene loads that has a profile in Resources/PostFX/&lt;scene name&gt; (made by
///     Tools > Scam Sense > Environment > Cinematic Lighting). Nothing to set up in the scenes.
///   - Follows the quality setting, also when it is changed in Settings:
///       Very Low / Low: off.   Medium (Android default): grade, vignette, light bloom, FXAA.
///       High: + ambient occlusion (desktop only).   Very High / Ultra: + full-quality bloom.
///   - Any camera that renders the room gets the effect (player camera, cutscene cameras), checked once a second.
/// Does not touch lights or materials; AtmosphereDirector's tension vignette still works on top.
/// </summary>
public class RoomPostFX : MonoBehaviour
{
    const string ProfileFolder = "PostFX/";
    const string ConfigPath = "PostFX/RoomPostFXConfig";

    PostProcessVolume volume;
    PostProcessProfile profile;   // runtime copy, so the asset is never changed in Play mode
    RoomPostFXConfig config;
    int appliedQuality = -1;
    float nextCameraCheck;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        var shared = Resources.Load<PostProcessProfile>(ProfileFolder + scene.name);
        var config = Resources.Load<RoomPostFXConfig>(ConfigPath);
        if (shared == null || config == null || config.resources == null) return;

        var go = new GameObject("RoomPostFX");
        SceneManager.MoveGameObjectToScene(go, scene);
        var fx = go.AddComponent<RoomPostFX>();
        fx.config = config;
        fx.profile = Instantiate(shared);
        fx.volume = go.AddComponent<PostProcessVolume>();
        fx.volume.isGlobal = true;
        fx.volume.priority = 1f;
        fx.volume.sharedProfile = fx.profile;
        fx.AttachCameras(scene);
        fx.ApplyQuality();
    }

    void Awake() => current = this;

    void Update()
    {
        StepShock();
        if (QualitySettings.GetQualityLevel() != appliedQuality) ApplyQuality();
        if (Time.unscaledTime >= nextCameraCheck)
        {
            nextCameraCheck = Time.unscaledTime + 1f;
            var main = Camera.main;
            if (main != null && main.GetComponent<PostProcessLayer>() == null && main.gameObject.scene == gameObject.scene)
            {
                Attach(main);
                ApplyQuality();
            }
        }
    }

    // ---------- Shock (the wrong-answer event) ----------

    static RoomPostFX current;
    PostProcessVolume shock;
    float shockClock, shockTime, shockStrength;

    /// <summary>
    /// A short lens effect: colour fringes and a slight bulge that ease out in <paramref name="seconds"/>. It covers the 3D
    /// view only, never the screen UI. Does nothing in rooms or on quality levels without post-processing.
    /// </summary>
    public static void Shock(float strength, float seconds)
    {
        if (current == null || !current.volume.enabled) return;
        current.EndShock();
        var fringe = ScriptableObject.CreateInstance<ChromaticAberration>();
        fringe.enabled.Override(true);
        fringe.intensity.Override(1f);
        fringe.fastMode.Override(true);
        var bulge = ScriptableObject.CreateInstance<LensDistortion>();
        bulge.enabled.Override(true);
        bulge.intensity.Override(-26f);
        current.shock = PostProcessManager.instance.QuickVolume(current.gameObject.layer, 20f, fringe, bulge);
        current.shockStrength = strength;
        current.shockTime = Mathf.Max(0.05f, seconds);
        current.shockClock = 0f;
        current.shock.weight = strength;
    }

    void StepShock()
    {
        if (shock == null) return;
        shockClock += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float left = 1f - shockClock / shockTime;
        if (left <= 0f) EndShock();
        else shock.weight = shockStrength * left * left;
    }

    void EndShock()
    {
        if (shock != null) RuntimeUtilities.DestroyVolume(shock, true, true);
        shock = null;
    }

    void AttachCameras(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var cam in root.GetComponentsInChildren<Camera>(true))
                if (cam.targetTexture == null && !cam.orthographic) Attach(cam);
    }

    void Attach(Camera cam)
    {
        var layer = cam.GetComponent<PostProcessLayer>();
        if (layer == null)
        {
            layer = cam.gameObject.AddComponent<PostProcessLayer>();
            layer.Init(config.resources);
        }
        layer.volumeTrigger = cam.transform;
        layer.volumeLayer = 1 << gameObject.layer;
        layer.stopNaNPropagation = true;
    }

    /// <summary>Turns effects on or off to match the current quality level.</summary>
    void ApplyQuality()
    {
        appliedQuality = QualitySettings.GetQualityLevel();
        int q = appliedQuality;   // 0 Very Low, 1 Low, 2 Medium, 3 High, 4 Very High, 5 Ultra
        bool on = q >= 2;
        bool mobile = Application.isMobilePlatform;
        bool ao = q >= 3 && !mobile && SystemInfo.supportsComputeShaders;

        if (profile.TryGetSettings(out Bloom bloom))
        {
            bloom.enabled.value = on;
            bloom.fastMode.value = q < 4;
        }
        if (profile.TryGetSettings(out AmbientOcclusion occlusion)) occlusion.enabled.value = ao;

        foreach (var layer in FindObjectsByType<PostProcessLayer>(FindObjectsSortMode.None))
        {
            if (layer.gameObject.scene != gameObject.scene) continue;
            layer.enabled = on;
            layer.antialiasingMode = on && QualitySettings.antiAliasing == 0
                ? PostProcessLayer.Antialiasing.FastApproximateAntialiasing
                : PostProcessLayer.Antialiasing.None;
            layer.fastApproximateAntialiasing.fastMode = true;
        }
        volume.enabled = on;
    }

    void OnDestroy()
    {
        EndShock();
        if (current == this) current = null;
        if (profile != null) Destroy(profile);
    }
}
