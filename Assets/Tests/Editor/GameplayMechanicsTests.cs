using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The 2026-12-17 gameplay pass (Docs/Gameplay_Mechanics_Plan_2026-12-17.md): cross-checking evidence, Select locks
/// (device activities and the Level 5 board), one-time codes that are re-sent, deliberate item choice, and that the
/// room content uses each mechanic where the plan puts it.
/// </summary>
public class GameplayMechanicsTests
{
    static RoomPuzzleSet Set(int level)
    {
        var set = AssetDatabase.LoadAssetAtPath<RoomPuzzleSet>(RoomInvestigationBuilder.SetPath(level));
        Assert.IsNotNull(set, $"Level {level}: no puzzle set");
        return set;
    }

    // ---------- A1 Cross-check ----------

    [Test]
    public void CrossCheck_MatchMissAndOutOfTries()
    {
        var c = new EvidenceCitation { questionId = "q", evidenceKey = "right" };
        Assert.AreEqual(CrossCheckResult.Match, EvidenceCitations.Evaluate(c, "right", 0, false));
        Assert.AreEqual(CrossCheckResult.NotRelated, EvidenceCitations.Evaluate(c, "other", 0, false));
        Assert.AreEqual(CrossCheckResult.Match, EvidenceCitations.Evaluate(c, "right", EvidenceCitations.MaxMisses - 1, false), "a match is still possible after one miss");
        Assert.AreEqual(CrossCheckResult.OutOfTries, EvidenceCitations.Evaluate(c, "right", EvidenceCitations.MaxMisses, false));
        Assert.AreEqual(CrossCheckResult.None, EvidenceCitations.Evaluate(c, "right", 0, true), "nothing more after a match");
        Assert.AreEqual(CrossCheckResult.None, EvidenceCitations.Evaluate(null, "right", 0, false));
    }

    [Test]
    public void CrossCheck_EveryCitationHasANeutralFact()
    {
        for (int level = 1; level <= 5; level++)
            foreach (var c in Set(level).citations)
            {
                Assert.IsFalse(string.IsNullOrEmpty(c.fact), $"Level {level} {c.questionId}: the matching record needs a fact line");
                StringAssert.DoesNotContain("scam", c.fact.ToLowerInvariant(), $"Level {level} {c.questionId}: the fact must not give the verdict away");
            }
    }

    // ---------- A3 / A4 Select locks ----------

    static List<SelectRow> Rows() => new List<SelectRow>
    {
        new SelectRow { id = "a", flag = true }, new SelectRow { id = "b", flag = false }, new SelectRow { id = "c", flag = true },
    };

    [Test]
    public void Selection_ExactlyTheFlaggedRows()
    {
        Assert.IsTrue(LockEvaluator.CheckSelection(Rows(), new[] { "c", "a" }));
        Assert.IsTrue(LockEvaluator.CheckSelection(Rows(), new[] { "a", "c", "a", "" }), "duplicates and blanks are ignored");
        Assert.IsFalse(LockEvaluator.CheckSelection(Rows(), new[] { "a" }), "one missing");
        Assert.IsFalse(LockEvaluator.CheckSelection(Rows(), new[] { "a", "b", "c" }), "one too many");
        Assert.IsFalse(LockEvaluator.CheckSelection(new List<SelectRow> { new SelectRow { id = "x" } }, new string[0]), "a lock with nothing to flag never opens");
    }

    [Test]
    public void Selection_ScoreNeverCountsBlanks()
    {
        var s = LockEvaluator.ScoreSelection(Rows(), new[] { "a", "b", "", "a" });
        Assert.AreEqual(1, s.right);
        Assert.AreEqual(1, s.wrong);
        Assert.AreEqual(2, s.total);
    }

    [Test]
    public void SelectLock_OpensThroughTheEngine()
    {
        var set = ScriptableObject.CreateInstance<RoomPuzzleSet>();
        set.elements.Add(new PuzzleElement { id = "log", kind = PuzzleElementKind.Device, lockSpec = new PuzzleLock { type = PuzzleLockType.Select, rows = Rows() } });
        var engine = new PuzzleEngine(set, new PuzzleState { Seed = 1 });
        Assert.AreEqual(PuzzleEngine.Outcome.NeedsInput, engine.Use("log").outcome);
        var wrong = engine.Submit("log", "a|b");
        Assert.AreEqual(PuzzleEngine.Outcome.WrongInput, wrong.outcome);
        StringAssert.DoesNotContain("\"b\"", wrong.message ?? "", "the message never names the wrong row");
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, engine.Submit("log", "c|a").outcome);
        Object.DestroyImmediate(set);
    }

    // ---------- A3 one-time code ----------

    [Test]
    public void OneTimeCode_ReissueGivesANewValueAndRewritesNotes()
    {
        var set = Set(3);
        var secret = set.Secret("locker_pin");
        Assert.IsNotNull(secret, "Level 3 has the locker code");
        Assert.IsTrue(secret.IsOneTimeCode, "the locker code is a one-time code");
        Assert.AreEqual(60f, secret.expiresSeconds, 0.01f);
        var state = new PuzzleState { Seed = 99 };
        var engine = new PuzzleEngine(set, state);
        string first = engine.SecretValue("locker_pin");
        string second = engine.ReissueSecret("locker_pin");
        Assert.AreEqual(first.Length, second.Length);
        if (secret.randomizePerAttempt) Assert.AreNotEqual(first, second, "a re-sent code is a new code");
        Assert.AreEqual(second, engine.SecretValue("locker_pin"));
    }

    // ---------- B1 item choice ----------

    [Test]
    public void ChooseItem_WrongItemIsNotUsedUp()
    {
        var set = ScriptableObject.CreateInstance<RoomPuzzleSet>();
        set.items.Add(new PuzzleItem { id = "stamp", displayName = "stamp" });
        set.items.Add(new PuzzleItem { id = "usb", displayName = "USB drive" });
        set.elements.Add(new PuzzleElement
        {
            id = "form", chooseItem = true, kind = PuzzleElementKind.Pickup,
            lockSpec = new PuzzleLock { type = PuzzleLockType.RequiresItem, itemId = "stamp", consumeItem = true, wrongItemText = "Not that." },
        });
        var state = new PuzzleState { Seed = 1 };
        var engine = new PuzzleEngine(set, state);
        Assert.AreEqual(PuzzleEngine.Outcome.Locked, engine.Use("form").outcome, "nothing carried yet");
        state.AddItem("usb");
        state.AddItem("stamp");
        Assert.AreEqual(PuzzleEngine.Outcome.NeedsChoice, engine.Use("form").outcome, "the player chooses");
        var wrong = engine.UseWith("form", "usb");
        Assert.AreEqual(PuzzleEngine.Outcome.WrongItem, wrong.outcome);
        Assert.AreEqual("Not that.", wrong.message);
        Assert.IsTrue(state.HasItem("usb") && state.HasItem("stamp"), "a wrong choice uses nothing up");
        Assert.IsFalse(state.IsOpened("form"));
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, engine.UseWith("form", "stamp").outcome);
        Assert.IsFalse(state.HasItem("stamp"), "the right item is used up");
        Object.DestroyImmediate(set);
    }

    // ---------- Content: each mechanic where the plan puts it ----------

    [Test]
    public void Content_MechanicsAreWhereThePlanPutsThem()
    {
        // L1: examine the photo, turn it over for the PIN.
        var photo = Set(1).Element("bedroom_photo");
        Assert.IsTrue(photo.examine && !string.IsNullOrEmpty(photo.backText), "L1 photo is examined, with a clue on the back");
        // L2: lockout on Dana's password, and the sign-in log on her computer.
        var dana = Set(2).Element("dana_computer");
        Assert.AreEqual(3, dana.lockSpec.lockoutAfter, "L2 password locks after 3 wrong tries");
        var log = Set(2).Element("dana_activity");
        Assert.AreEqual("dana_computer", log.hostElement);
        Assert.AreEqual(PuzzleLockType.Select, log.lockSpec.type);
        // L4: item choice, file inspector and the council timeline.
        var l4 = Set(4);
        Assert.IsTrue(l4.Element("custody_form").chooseItem && l4.Element("evidence_locker").chooseItem && l4.Element("sandbox_laptop").chooseItem);
        Assert.AreEqual(PuzzleLockType.Select, l4.Element("usb_analysis").lockSpec.type);
        Assert.AreEqual(PuzzleLockType.Sequence, l4.Element("council_timeline").lockSpec.type);
        // L5: the board finale gates the drop box and can't be skipped.
        var l5 = Set(5);
        var link = l5.Element("scam_link");
        Assert.AreEqual("case_board", link.hostElement);
        Assert.IsTrue(link.noSkip, "the finale has no Skip");
        Assert.IsTrue(l5.Element("drop_box").requires.Any(c => c.type == PuzzleConditionType.ElementOpened && c.id == "scam_link"), "the drop box waits for the board");
        // Boards in rooms 2-5; key evidence in every room; a consequence for every room.
        for (int level = 1; level <= 5; level++)
        {
            var set = Set(level);
            if (level >= 2) Assert.IsNotNull(set.Element("case_board"), $"Level {level} has an investigation board");
            Assert.IsTrue(set.elements.Any(e => e.isKey), $"Level {level} has key evidence");
            Assert.IsFalse(string.IsNullOrEmpty(set.consequence.title), $"Level {level} shows what a trusted scam causes");
        }
    }

    [Test]
    public void Consequences_AreNeverOfferedAsEvidence()
    {
        Assert.IsTrue(RoomConsequences.IsConsequence(RoomConsequences.KeyPrefix + "msg_1"));
        Assert.IsFalse(RoomConsequences.IsConsequence("sign_in_log"));
        Assert.IsFalse(RoomConsequences.IsConsequence(null));
    }
}
