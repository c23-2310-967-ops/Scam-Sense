using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>Checks every cutscene asset, so a typo is caught here and not by a player.</summary>
public class CutsceneTests
{
    static CutsceneDefinition[] All => Resources.LoadAll<CutsceneDefinition>("Cutscenes");

    static IEnumerable<string> Levels() =>
        AssetDatabase.FindAssets("t:LevelDefinition").Select(g => AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(g)).levelId);

    [Test]
    public void Level_HasItsThreeCutscenes([Values("level_1", "level_2", "level_3", "level_4", "level_5")] string levelId) =>
        CollectionAssert.AreEquivalent(
            new[] { CutsceneTrigger.LevelIntro, CutsceneTrigger.Discovery, CutsceneTrigger.CaseClosed },
            All.Where(d => d.levelId == levelId).Select(d => d.trigger));

    [Test]
    public void Ids_AreSetAndUnique()
    {
        Assert.IsTrue(All.All(d => !string.IsNullOrEmpty(d.id)), "A cutscene has no id.");
        CollectionAssert.AllItemsAreUnique(All.Select(d => d.id));
    }

    [Test]
    public void Triggers_PointAtRealLevelsAndElements()
    {
        var levels = Levels().ToList();
        var sets = AssetDatabase.FindAssets("t:RoomPuzzleSet").Select(g => AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(AssetDatabase.GUIDToAssetPath(g))).ToList();
        foreach (var d in All)
        {
            CollectionAssert.Contains(levels, d.levelId, d.name);
            if (d.trigger == CutsceneTrigger.Discovery)
                Assert.IsTrue(sets.Any(s => s.levelId == d.levelId && s.Element(d.elementId) != null), $"{d.name}: no puzzle element '{d.elementId}' in {d.levelId}");
        }
    }

    [Test]
    public void Lengths_StayShort()
    {
        foreach (var d in All)
        {
            float max = d.trigger == CutsceneTrigger.Discovery ? 15f : 60f;
            Assert.That(d.Duration, Is.InRange(3f, max), d.name);
            if (d.trigger == CutsceneTrigger.Discovery) Assert.Less(d.openAt, d.Duration, d.name);
        }
    }

    [Test]
    public void Shots_AreValid()
    {
        foreach (var d in All)
            foreach (var s in d.shots)
            {
                string where = $"{d.name} / {s.name}";
                if (!s.fromPlayerView) Assert.Greater((s.fromLookAt - s.from).magnitude, 0.1f, where + ": start has no direction");
                if (!s.toPlayerView) Assert.Greater((s.toLookAt - s.to).magnitude, 0.1f, where + ": end has no direction");
                Assert.LessOrEqual(s.caption.Length, 70, where + ": caption too long for one line");
                Assert.That(s.sounds.Select(x => x.at), Is.Ordered, where + ": sounds must be in time order");
                Assert.IsTrue(s.sounds.All(x => x.at < s.duration), where + ": a sound starts after the shot ends");
            }
    }

    [Test]
    public void Seen_IsRememberedAndForgotten()
    {
        const string id = "unit_test_film";
        CutsceneSave.Forget(id);
        Assert.IsFalse(CutsceneSave.Seen(id));
        CutsceneSave.MarkSeen(id);
        Assert.IsTrue(CutsceneSave.Seen(id));
        CutsceneSave.Forget(id);
        Assert.IsFalse(CutsceneSave.Seen(id));
    }

    [Test]
    public void NothingToPlay_CarriesOnAtOnce()
    {
        int opened = 0, done = 0;
        CutsceneDirector.Play(null, () => opened++, () => done++);
        Assert.AreEqual(1, opened);
        Assert.AreEqual(1, done);
    }
}
