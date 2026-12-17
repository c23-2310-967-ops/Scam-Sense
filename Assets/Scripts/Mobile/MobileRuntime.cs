using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Phone-only set-up: frame rate, graphics cost, canvas sizes, tap tolerance, and pausing when the player switches to
/// another app. Creates itself when the game starts in touch mode; on a PC it never exists.
/// </summary>
public class MobileRuntime : MonoBehaviour
{
    const int MaxScreenHeight = 1080;      // sharper screens are rendered at this height
    const int LowMemoryMb = 3500;

    /// <summary>A phone with little memory: the menu keeps its still pictures instead of the 3D rooms.</summary>
    public static bool LowEnd => TouchMode.On && SystemInfo.systemMemorySize < LowMemoryMb;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        if (!TouchMode.On) return;
        var go = new GameObject("MobileRuntime");
        DontDestroyOnLoad(go);
        go.AddComponent<MobileRuntime>();
        go.AddComponent<TouchControls>();
    }

    void Awake()
    {
        TouchMode.EnsureKeyboard();
        Application.targetFrameRate = LowEnd ? 30 : 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;   // players read for a while without touching the screen
        if (Application.isMobilePlatform && Screen.height > MaxScreenHeight && Screen.width > Screen.height)
            Screen.SetResolution(Mathf.RoundToInt(Screen.width * (MaxScreenHeight / (float)Screen.height)), MaxScreenHeight, true);
        ApplyQuality();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    /// <summary>Graphics limits for phones, whatever quality level is chosen. Call again after the quality changes.</summary>
    public static void ApplyQuality()
    {
        if (!TouchMode.On) return;
        QualitySettings.vSyncCount = 0;
        QualitySettings.pixelLightCount = LowEnd ? 2 : 4;
        QualitySettings.shadows = LowEnd ? ShadowQuality.Disable : ShadowQuality.HardOnly;
        QualitySettings.shadowResolution = ShadowResolution.Low;
        QualitySettings.shadowDistance = 15f;
        QualitySettings.shadowCascades = 1;
        QualitySettings.antiAliasing = LowEnd ? 0 : 2;
        QualitySettings.realtimeReflectionProbes = false;
        QualitySettings.softParticles = false;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            // A point light's shadow draws the room six more times, and the rooms have up to sixteen of them.
            foreach (var l in root.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Point) l.shadows = LightShadows.None;
            foreach (var s in root.GetComponentsInChildren<CanvasScaler>(true)) FitCanvas(s);
            foreach (var e in root.GetComponentsInChildren<EventSystem>(true))
                // The default 10 pixels is under a millimetre on a phone, so ordinary taps would count as drags.
                e.pixelDragThreshold = Mathf.Max(e.pixelDragThreshold, Mathf.RoundToInt((Screen.dpi > 0f ? Screen.dpi : 400f) * 0.07f));
        }
    }

    /// <summary>Sizes a full-screen 1920 x 1080 canvas for a phone. Other canvases (computer screens) are left alone.</summary>
    public static void FitCanvas(CanvasScaler s)
    {
        if (!TouchMode.On || s == null || s.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize) return;
        var canvas = s.GetComponent<Canvas>();
        if (canvas != null && canvas.renderMode == RenderMode.WorldSpace) return;
        if (s.referenceResolution != new Vector2(1920f, 1080f)) return;
        s.referenceResolution = TouchMode.Reference;
        s.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    void Update() => TouchMode.Tick();

    /// <summary>A call or another app came to the front: pause, and make sure the settings and progress are on disk.</summary>
    void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        PlayerPrefs.Save();
        if (PauseMenu.Instance != null && !PauseMenu.IsPaused) PauseMenu.Instance.Pause();
    }
}
