using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Furniture motion (2026-12-21 animation pass): the shared FurnitureMotion curves start and end exactly on their
/// targets and never push a part through its frame; heavier parts take longer; an Openable's hinge turns around its
/// pivot and returns exactly to its rest pose; and in every room no moving furniture part is static-batched (which
/// would leave it frozen on screen while only its collider moves). The room test opens the scenes without saving
/// and reopens the scenes that were open before.
/// </summary>
public class FurnitureMotionTests
{
    static IEnumerable<int> Levels() => Enumerable.Range(1, 5);
    readonly List<GameObject> made = new List<GameObject>();

    [TearDown]
    public void CleanUp()
    {
        foreach (var go in made) if (go != null) Object.DestroyImmediate(go);
        made.Clear();
    }

    [Test]
    public void Curves_StartAndEndExactly()
    {
        foreach (bool unlatch in new[] { true, false })
        {
            Assert.AreEqual(0f, FurnitureMotion.Open(0f, 0.7f, unlatch), 1e-5f);
            Assert.AreEqual(1f, FurnitureMotion.Open(1f, 0.7f, unlatch), 1e-5f);
            Assert.AreEqual(1f, FurnitureMotion.Open(1f, 0f, unlatch), 1e-5f);
            Assert.AreEqual(1f, FurnitureMotion.Close(0f, unlatch), 1e-5f);
            Assert.AreEqual(0f, FurnitureMotion.Close(1f, unlatch), 1e-5f);
        }
    }

    [Test]
    public void Curves_NeverGoPastClosed_AndOvershootStaysSmall()
    {
        for (float u = 0f; u <= 1f; u += 0.005f)
        {
            float open = FurnitureMotion.Open(u, 0.7f), close = FurnitureMotion.Close(u);
            Assert.GreaterOrEqual(open, 0f, $"opening at {u}");
            Assert.GreaterOrEqual(close, 0f, $"closing at {u}: a part must never be pushed into its frame");
            Assert.LessOrEqual(open, 1.04f, $"opening overshoot at {u}");
            if (FurnitureMotion.HasClosed(u)) Assert.LessOrEqual(close, FurnitureMotion.SettleAmount + 1e-4f, $"rebound at {u}");
        }
        Assert.IsTrue(FurnitureMotion.Open(FurnitureMotion.LatchPart + FurnitureMotion.LatchHold * 0.5f, 0.7f) > 0f, "the unlatch frees the part a little first");
    }

    [Test]
    public void Duration_FollowsSize()
    {
        float lid = FurnitureMotion.DurationForSize(0.3f), drawer = FurnitureMotion.DurationForSize(0.6f), locker = FurnitureMotion.DurationForSize(1.9f);
        Assert.Less(lid, drawer);
        Assert.Less(drawer, locker);
        Assert.That(lid, Is.InRange(0.4f, 0.5f));
        Assert.That(locker, Is.InRange(0.9f, 1.0f));
    }

    [Test]
    public void Openable_HingeTurnsOnItsPivot_AndReturnsToRest()
    {
        var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        made.Add(door);
        door.transform.SetPositionAndRotation(new Vector3(1f, 0.5f, 2f), Quaternion.Euler(0f, 30f, 0f));
        door.transform.localScale = new Vector3(0.6f, 1.8f, 0.02f);
        Vector3 restPos = door.transform.position;
        Quaternion restRot = door.transform.rotation;
        Vector3 hinge = door.transform.TransformPoint(new Vector3(-0.5f, 0f, 0f));

        var o = door.AddComponent<Openable>();
        o.motion = Openable.Motion.Hinge;
        o.axis = Vector3.up;
        o.pivot = new Vector3(-0.5f, 0f, 0f);
        o.angle = -100f;

        o.SetOpenInstant(true);
        Assert.AreEqual(Openable.State.Open, o.CurrentState);
        Assert.Less(Vector3.Distance(hinge, door.transform.TransformPoint(new Vector3(-0.5f, 0f, 0f))), 1e-4f, "the hinge edge stays put");
        Assert.Greater(Vector3.Distance(restPos, door.transform.position), 0.2f, "the door swung");
        Assert.That(o.Size, Is.InRange(1.7f, 1.9f), "size is measured from the renderer");
        Assert.Greater(o.OpenSeconds, 0.85f, "a full-height door is slow");

        o.SetOpenInstant(false);
        Assert.AreEqual(Openable.State.Closed, o.CurrentState);
        Assert.Less(Vector3.Distance(restPos, door.transform.position), 1e-5f, "back exactly at rest");
        Assert.Less(Quaternion.Angle(restRot, door.transform.rotation), 0.01f, "back exactly at rest");
    }

    [Test]
    public void Openable_ExtraPartsFollowAndReturn()
    {
        var drawer = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var handle = new GameObject("Handle");
        made.Add(drawer);
        made.Add(handle);
        handle.transform.position = new Vector3(0f, 0f, 0.6f);
        var o = drawer.AddComponent<Openable>();
        o.motion = Openable.Motion.Slide;
        o.axis = Vector3.forward;
        o.axisInWorld = true;
        o.distance = 0.3f;
        o.extraParts = new[] { handle.transform };

        o.SetOpenInstant(true);
        Assert.AreEqual(0.3f, drawer.transform.position.z, 1e-5f);
        Assert.AreEqual(0.9f, handle.transform.position.z, 1e-5f, "the handle moves with the drawer");
        o.SetOpenInstant(false);
        Assert.AreEqual(0f, drawer.transform.position.z, 1e-5f);
        Assert.AreEqual(0.6f, handle.transform.position.z, 1e-5f);
    }

    [TestCaseSource(nameof(Levels))]
    public void Rooms_MovingFurnitureIsNeverStaticBatched(int level)
    {
        if (Application.isPlaying) Assert.Ignore("Stop Play Mode before running the room tests.");
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty)
                Assert.Ignore("Save or discard your scene changes first - this test opens other scenes.");
        var before = EditorSceneManager.GetSceneManagerSetup();
        try
        {
            var scene = EditorSceneManager.OpenScene(RoomInvestigationBuilder.Scenes[level - 1], OpenSceneMode.Single);
            var bad = new List<string>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var o in root.GetComponentsInChildren<Openable>(true))
                {
                    var parts = new List<Transform> { o.part != null ? o.part : o.transform };
                    if (o.extraParts != null) parts.AddRange(o.extraParts.Where(e => e != null));
                    foreach (var p in parts)
                        foreach (var t in p.GetComponentsInChildren<Transform>(true))
                            if (GameObjectUtility.AreStaticEditorFlagsSet(t.gameObject, StaticEditorFlags.BatchingStatic))
                                bad.Add($"{o.name}: {t.name}");
                }
            Assert.IsEmpty(bad, "moving parts marked Batching Static don't move on screen (run the room's investigation build, " +
                                "or RoomInvestigationBuilder.UnbatchMovingParts):\n" + string.Join("\n", bad));
        }
        finally
        {
            if (before != null && before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
        }
    }
}
