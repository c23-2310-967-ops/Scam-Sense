using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Level 1's upstairs computer is the investigation station (2026-12-16): it carries the station and its puzzle
/// element, shows no emails (so the PIN-locked computer downstairs stays the only inbox), its evidence is in the
/// room's data, and the Level 1 case report asks about that evidence. Opens the scene without saving.
/// </summary>
public class InvestigationStationTests
{
    SceneSetup[] before;

    [OneTimeSetUp] public void Save() => before = EditorSceneManager.GetSceneManagerSetup();
    [OneTimeTearDown] public void Restore() { if (before != null && before.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(before); }

    [Test]
    public void Level1_UpstairsComputer_IsTheStation()
    {
        var scene = EditorSceneManager.OpenScene(RoomInvestigationBuilder.Scenes[0], OpenSceneMode.Single);
        var stations = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<InvestigationStation>(true)).ToList();
        Assert.AreEqual(1, stations.Count, "Level 1 has exactly one investigation station");
        var s = stations[0];
        Assert.AreEqual("Workstation", s.name);
        Assert.Greater(s.transform.position.y, 1.5f, "the station is the upstairs computer");
        Assert.AreEqual("study_computer", s.GetComponent<PuzzleNode>().nodeId);

        var term = s.GetComponent<ComputerTerminal>();
        Assert.IsNotNull(term);
        Assert.IsTrue(term.Serves(new ScamMessage()), "the station still shows emails and web pages (2026-12-17)");
        Assert.IsNull(s.GetComponent<ComputerLock>());
    }

    [Test]
    public void Level1_StationEvidence_IsUsedByTheReport()
    {
        var set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(RoomInvestigationBuilder.SetPath(1));
        var e = set.elements.FirstOrDefault(x => x != null && x.id == "study_computer");
        Assert.IsNotNull(e, "no study_computer element (run Refill Puzzle Sets From Content)");
        Assert.IsTrue(e.rewards.Any(r => r.type == PuzzleRewardType.AddEvidence && r.Key == "bank_app"));
        Assert.IsTrue(set.objectives.Any(o => o.focusElements != null && o.focusElements.Contains("study_computer")), "an objective points the player upstairs");
        Assert.IsTrue(set.caseReport.steps.Any(st => st.kind == CaseReportStepKind.Evidence && st.evidenceKeys.Contains("bank_app")));
    }
}
