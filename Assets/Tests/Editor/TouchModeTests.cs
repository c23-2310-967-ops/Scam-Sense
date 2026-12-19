using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The phone version: off on a PC (nothing there changes), and its wording and screen fitting when on.</summary>
public class TouchModeTests
{
    [TearDown]
    public void BackToPc() => TouchMode.Force(null);

    [Test]
    public void OnAPc_NothingChanges()
    {
        TouchMode.Force(null);
        Assert.IsFalse(TouchMode.On, "a PC without -touch must not be in phone mode");
        Assert.AreEqual("Press [E] or click", TouchMode.Words("Press [E] or click"));
        Assert.AreEqual("pc", TouchMode.Pick("pc", "phone"));
        Assert.AreEqual(1080f, TouchMode.CanvasHeight);

        var go = new GameObject("canvas", typeof(Canvas), typeof(CanvasScaler));
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        MobileRuntime.FitCanvas(scaler);
        Assert.AreEqual(new Vector2(1920, 1080), scaler.referenceResolution);
        Object.DestroyImmediate(go);
    }

    [TestCase("Press E to open it", "Tap the prompt to open it")]
    [TestCase("Search your room (E): look", "Search your room (tap the prompt): look")]
    [TestCase("N opens your Notebook.", "Tap NOTEBOOK to read your notes.")]
    [TestCase("saved on this PC", "saved on this device")]
    [TestCase("Click the link", "Tap the link")]
    [TestCase("Press Enter", "Press Enter")]
    [TestCase("", "")]
    public void PhoneWording(string pc, string phone)
    {
        TouchMode.Force(true);
        Assert.AreEqual(phone, TouchMode.Words(pc));
    }

    [Test]
    public void EveryRoomsOpeningTip_NamesNoKeyboardKeyOnAPhone()
    {
        TouchMode.Force(true);
        foreach (var guid in AssetDatabase.FindAssets("t:RoomPuzzleSet"))
        {
            var set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(AssetDatabase.GUIDToAssetPath(guid));
            StringAssert.DoesNotMatch(@"\([A-Z]\)|\bN opens|\[[A-Z]\]", TouchMode.Words(set.introTip ?? ""), set.name);
        }
    }

    [TestCase(500f, 920f, 1f)]
    [TestCase(1000f, 920f, 0.888f)]
    [TestCase(0f, 920f, 1f)]
    public void TallPanels_ShrinkToTheScreen(float panel, float screen, float scale) =>
        Assert.AreEqual(scale, FitToScreen.Scale(panel, screen), 0.001f);
}
