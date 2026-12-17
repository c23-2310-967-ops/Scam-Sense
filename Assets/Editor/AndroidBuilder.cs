using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tools > Scam Sense > Android
///   Apply Android Settings   the app's package id, orientation, Android versions and icon (PC settings stay as they are)
///   Build Test APK           Builds/Android/ScamSense-{version}-dev.apk   (development build: logs and profiler)
///   Build Release APK        Builds/Android/ScamSense-{version}.apk       (smaller and faster)
///   Build Touch Test         a PC program that plays the phone version by itself (see TouchTour)
/// Needs the Android Build Support module (Unity Hub > Installs > 6000.0.38f1 > Add modules).
/// A release APK is signed with Unity's test key unless these environment variables are set:
/// SCAMSENSE_KEYSTORE, SCAMSENSE_KEYSTORE_PASS, SCAMSENSE_KEY_ALIAS, SCAMSENSE_KEY_PASS. Never commit a keystore or password.
/// </summary>
public static class AndroidBuilder
{
    public const string PackageId = "com.group17.scamsense";
    const int MinApi = 26;      // Android 8.0
    const int TargetApi = 35;   // Android 15
    static string ProjectFolder => Path.GetDirectoryName(Application.dataPath);
    static string[] Scenes => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

    [MenuItem("Tools/Scam Sense/Android/Apply Android Settings")]
    public static void Configure()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, PackageId);

        // Landscape both ways: the rooms, computers and question sheets are all wide.
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;

        PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)MinApi;
        PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)TargetApi;
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Low);
        PlayerSettings.Android.forceInternetPermission = true;       // accounts, classes and question updates
        PlayerSettings.Android.renderOutsideSafeArea = false;        // keep buttons clear of the camera hole
        PlayerSettings.Android.startInFullscreen = true;
        PlayerSettings.Android.optimizedFramePacing = true;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

        // Static batching, as on the PC (internal in Unity, hence the reflection).
        var m = typeof(PlayerSettings).GetMethod("SetBatchingForPlatform", BindingFlags.Static | BindingFlags.NonPublic);
        if (m != null) m.Invoke(null, new object[] { BuildTarget.Android, 1, 0 });
        else Debug.LogWarning("AndroidBuilder: could not set static batching; set it in Player Settings > Android.");

        SetIcons();
        AssetDatabase.SaveAssets();
        Debug.Log("AndroidBuilder: settings applied.");
    }

    static void SetIcons()
    {
        var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/ScamSense_Icon.png");
        if (icon == null) { Debug.LogWarning("AndroidBuilder: Assets/Branding/ScamSense_Icon.png not found."); return; }
        // Phones cut adaptive icons to a circle or squircle: this copy has the shield smaller so it stays whole.
        var cut = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Branding/ScamSense_IconAndroid.png");
        if (cut == null) cut = icon;
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
        {
            var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
            foreach (var i in icons) i.SetTextures(Enumerable.Repeat(i.maxLayerCount > 1 ? cut : icon, Mathf.Max(1, i.minLayerCount)).ToArray());
            PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
        }
    }

    [MenuItem("Tools/Scam Sense/Android/Build Test APK")]
    public static void BuildDev() => Build(true);

    [MenuItem("Tools/Scam Sense/Android/Build Release APK")]
    public static void BuildRelease() => Build(false);

    static void Build(bool dev)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            throw new Exception("Android Build Support is not installed: Unity Hub > Installs > 6000.0.38f1 > Add modules > Android Build Support (with OpenJDK, SDK and NDK).");
        Configure();
        if (!dev) Sign();
        string folder = Path.Combine(ProjectFolder, "Builds", "Android");
        Directory.CreateDirectory(folder);
        EditorUserBuildSettings.buildAppBundle = false;
        string file = Path.Combine(folder, $"ScamSense-{PlayerSettings.bundleVersion}{(dev ? "-dev" : "")}.apk");
        Check(BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = Scenes, locationPathName = file, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android,
            options = dev ? BuildOptions.Development | BuildOptions.CompressWithLz4 : BuildOptions.CompressWithLz4HC,
        }), file);
    }

    static void Sign()
    {
        string store = Environment.GetEnvironmentVariable("SCAMSENSE_KEYSTORE");
        PlayerSettings.Android.useCustomKeystore = !string.IsNullOrEmpty(store);
        if (string.IsNullOrEmpty(store)) { Debug.LogWarning("AndroidBuilder: no keystore set, so this APK uses the test key (fine for installing, not for Google Play)."); return; }
        PlayerSettings.Android.keystoreName = store;
        PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("SCAMSENSE_KEYSTORE_PASS");
        PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("SCAMSENSE_KEY_ALIAS");
        PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("SCAMSENSE_KEY_PASS");
    }

    [MenuItem("Tools/Scam Sense/Android/Build Touch Test")]
    public static void BuildTour()
    {
        string name = PlayerSettings.productName;
        string file = Path.Combine(ProjectFolder, "Builds", "TouchTest", "ScamSenseTour.exe");
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        try
        {
            PlayerSettings.productName = TouchTour.TestProduct;   // its own saves, apart from the real game's
            Check(BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes, locationPathName = file, target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.Development,
            }), file);
        }
        finally
        {
            PlayerSettings.productName = name;
            AssetDatabase.SaveAssets();
        }
    }

    static void Check(BuildReport report, string file)
    {
        if (report.summary.result != BuildResult.Succeeded) throw new Exception($"Build failed: {report.summary.result}, {report.summary.totalErrors} errors.");
        Debug.Log($"AndroidBuilder: built {file} ({new FileInfo(file).Length / 1048576f:0.0} MB)");
    }
}
