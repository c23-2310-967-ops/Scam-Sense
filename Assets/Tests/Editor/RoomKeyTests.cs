using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The keys between the rooms: every room but the last has one key, one locked door and one pickup; keys are unique,
/// stay hidden until the case is solved (TouchTour plays the rest: earning, replaying, opening the door). Opens the room scenes without saving them.
/// </summary>
public class RoomKeyTests
{
    static readonly string[] Rooms = { "Game", "Room2_InvestigationOffice", "Room3_DigitalTrap", "Room4_DigitalForensicsLab" };

    SceneSetup[] before;

    static List<LevelDefinition> Levels() =>
        AssetDatabase.FindAssets("t:LevelDefinition").Select(g => AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(l => l != null && l.levelId != null && l.levelId.StartsWith("level_")).OrderBy(l => l.levelId).ToList();

    static LevelDefinition Level(string scene) => Levels().First(l => l.sceneName == scene);

    [OneTimeSetUp]
    public void Remember()
    {
        if (Application.isPlaying) Assert.Ignore("Stop Play Mode before running the room tests.");
        for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            if (EditorSceneManager.GetSceneAt(i).isDirty) Assert.Ignore("Save or discard your scene changes first - these tests open other scenes.");
        before = EditorSceneManager.GetSceneManagerSetup();
    }

    [OneTimeTearDown]
    public void Reopen()
    {
        if (before != null && before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before);
    }

    [Test]
    public void EveryRoomButTheLastHasItsOwnNamedKey()
    {
        var levels = Levels();
        var withKey = levels.Where(RoomKeys.HasKey).ToList();
        Assert.AreEqual(levels.Count - 1, withKey.Count, "only the last room has no key");
        CollectionAssert.AllItemsAreUnique(withKey.Select(RoomKeys.IdFor).ToList());
        CollectionAssert.AllItemsAreUnique(withKey.Select(RoomKeys.NameOf).ToList());
        foreach (var l in withKey)
        {
            Assert.AreNotEqual(RoomKeys.DefaultName, RoomKeys.NameOf(l), $"{l.levelId}: name its key");
            Assert.AreEqual("key_" + l.nextLevelId, RoomKeys.IdFor(l));
            var next = levels.FirstOrDefault(x => x.levelId == l.nextLevelId);
            Assert.IsNotNull(next, $"{l.levelId}: its key opens a room that doesn't exist");
            Assert.AreEqual(next.sceneName, l.nextSceneName, $"{l.levelId}: the key and the door lead to different rooms");
        }
    }

    [Test]
    public void TheRuntimeCopyOfALevelKeepsItsKey()
    {
        foreach (var l in Levels().Where(RoomKeys.HasKey))
        {
            var run = LevelContentResolver.Resolve(l).level;
            Assert.AreEqual(l.exitKeyName, run.exitKeyName);
            Assert.AreEqual(l.exitKeyColor, run.exitKeyColor);
            Assert.AreEqual(l.exitKeyPlace, run.exitKeyPlace);
        }
    }

    [TestCaseSource(nameof(Rooms))]
    public void TheRoomHasOneLockedDoorAndOneHiddenKey(string scene)
    {
        EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity", OpenSceneMode.Single);
        var doors = Object.FindObjectsByType<RoomExitDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var keys = Object.FindObjectsByType<RoomKeyPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        Assert.AreEqual(1, doors.Length, "exit doors");
        Assert.AreEqual(1, keys.Length, "keys");
        var exit = doors[0];
        Assert.AreSame(keys[0], exit.pickup);
        Assert.IsNotNull(exit.threshold);
        Assert.IsNotNull(exit.keyInLock);
        Assert.IsNotNull(exit.lamp);
        Assert.IsNotNull(exit.GetComponent<Door>());
        Assert.IsNotNull(exit.GetComponent<Collider>(), "the player looks at the door's collider");
        Assert.IsNotNull(exit.pickup.model);
        Assert.IsNotNull(exit.pickup.GetComponent<Collider>());
        Assert.AreEqual(RoomExitDoor.State.Locked, exit.Current);
        Assert.IsFalse(exit.pickup.CanFocus, "the key can't be taken before it is rewarded");
    }

    [TestCaseSource(nameof(Rooms))]
    public void TheDoorwayIsBlockedByTheDoorAlone(string scene)
    {
        EditorSceneManager.OpenScene($"Assets/Scenes/{scene}.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        var exit = Object.FindFirstObjectByType<RoomExitDoor>();
        var at = exit.threshold;
        bool Blocked() => Physics.CapsuleCast(at.position + Vector3.up * 0.45f - at.forward * 0.7f, at.position + Vector3.up * 1.6f - at.forward * 0.7f,
                                              0.3f, at.forward, 2.2f, ~0, QueryTriggerInteraction.Ignore);
        Assert.IsTrue(Blocked(), "the closed door must stop the player");
        exit.GetComponent<Collider>().isTrigger = true;   // what unlocking does
        Physics.SyncTransforms();
        Assert.IsFalse(Blocked(), "with the door open, nothing else may stand in the doorway or the hallway");
        for (float s = -0.3f; s <= 2.2f; s += 0.25f)
            Assert.IsTrue(Physics.Raycast(at.position + at.forward * s + Vector3.up * 0.5f, Vector3.down, 0.7f, ~0, QueryTriggerInteraction.Ignore), $"no floor {s} m past the door");
    }

    [Test]
    public void TheLastRoomHasNoKeyOrExitDoor()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Room5_MacLab.unity", OpenSceneMode.Single);
        Assert.AreEqual(0, Object.FindObjectsByType<RoomExitDoor>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        Assert.AreEqual(0, Object.FindObjectsByType<RoomKeyPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
    }
}
