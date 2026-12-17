using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Escape-room layer (Phase 1): lock checks, clue tokens, puzzle state and saving, the puzzle rules (PuzzleEngine),
/// the solvability validator, and that the sandbox scene's furniture matches its puzzle set.
/// </summary>
public class PuzzleTests
{
    static PuzzleEngine NewEngine(out PuzzleState state, System.Func<string, bool> active = null)
    {
        state = new PuzzleState { Seed = 1234 };
        return new PuzzleEngine(SandboxPuzzleContent.Create(), state, active);
    }

    // ---------- LockEvaluator ----------

    [Test]
    public void Code_IgnoresSpacesAndDashes()
    {
        Assert.IsTrue(LockEvaluator.CheckCode("0614", "06-14"));
        Assert.IsTrue(LockEvaluator.CheckCode("0614", " 0 6 1 4 "));
        Assert.IsFalse(LockEvaluator.CheckCode("0614", "6140"));
        Assert.IsFalse(LockEvaluator.CheckCode("", ""));
    }

    [Test]
    public void Password_CaseInsensitiveUnlessAsked()
    {
        Assert.IsTrue(LockEvaluator.CheckPassword("Mochi2019", " mochi2019 ", false));
        Assert.IsFalse(LockEvaluator.CheckPassword("Mochi2019", "mochi2019", true));
        Assert.IsTrue(LockEvaluator.CheckPassword("Mochi2019", "Mochi2019", true));
    }

    [Test]
    public void Sequence_MustMatchExactly()
    {
        var right = new[] { "a", "b", "c" };
        Assert.IsTrue(LockEvaluator.CheckSequence(right, new[] { "a", "b", "c" }));
        Assert.IsFalse(LockEvaluator.CheckSequence(right, new[] { "b", "a", "c" }));
        Assert.IsFalse(LockEvaluator.CheckSequence(right, new[] { "a", "b" }));
    }

    [Test]
    public void Ordinals()
    {
        Assert.AreEqual("1st", LockEvaluator.Ordinal(0));
        Assert.AreEqual("2nd", LockEvaluator.Ordinal(1));
        Assert.AreEqual("3rd", LockEvaluator.Ordinal(2));
        Assert.AreEqual("4th", LockEvaluator.Ordinal(3));
        Assert.AreEqual("11th", LockEvaluator.Ordinal(10));
        Assert.AreEqual("22nd", LockEvaluator.Ordinal(21));
    }

    [Test]
    public void Tokens_ResolveWholeValueAndCharacters()
    {
        System.Func<string, string> v = id => id == "pin" ? "0614" : null;
        Assert.AreEqual("PIN 0614", LockEvaluator.Resolve("PIN {secret:pin}", v));
        Assert.AreEqual("2nd digit: 6", LockEvaluator.Resolve("2nd digit: {secret:pin:1}", v));
        Assert.AreEqual("? and ?", LockEvaluator.Resolve("{secret:nope} and {secret:pin:9}", v), "broken tokens show '?', never crash");
        Assert.AreEqual("plain", LockEvaluator.Resolve("plain", v));
    }

    [Test]
    public void SequencePanel_NeverStartsSolved()
    {
        var cards = new[] { "a", "b", "c" };
        for (int seed = 0; seed < 50; seed++)
            CollectionAssert.AreNotEqual(cards, SequenceLockUI.Shuffled(cards, new System.Random(seed)));
    }

    // ---------- PuzzleState ----------

    [Test]
    public void State_UsedItemsStillCountAsFound()
    {
        var s = new PuzzleState();
        Assert.IsTrue(s.AddItem("key"));
        Assert.IsFalse(s.AddItem("key"), "no duplicates");
        Assert.IsTrue(s.UseItem("key"));
        Assert.IsFalse(s.HasItem("key"));
        Assert.IsTrue(s.EverHad("key"));
        Assert.IsFalse(s.AddItem("key"), "a used-up item is not picked up again");
    }

    [Test]
    public void State_SaveAndLoadRoundTrip_ThroughJson()
    {
        var engine = NewEngine(out var state);
        engine.Use("desk_drawer");
        engine.Use("chest");
        engine.Use("photo_frame");
        engine.MarkAnswered("E03");

        string json = JsonUtility.ToJson(state.ToProgress("sandbox"));
        var restored = new PuzzleState();
        restored.Load(JsonUtility.FromJson<PuzzleProgress>(json));

        Assert.AreEqual(state.Seed, restored.Seed);
        Assert.IsTrue(restored.IsOpened("chest"));
        Assert.IsTrue(restored.EverHad("brass_key"));
        Assert.IsFalse(restored.HasItem("brass_key"), "the key was used up by the chest");
        Assert.IsTrue(restored.HasFlag("calendar_read"));
        Assert.IsTrue(restored.IsAnswered("E03"));
        Assert.AreEqual(state.Evidence.Count, restored.Evidence.Count);
        Assert.AreEqual(state.Notes.Count, restored.Notes.Count);
        Assert.IsTrue(restored.HasFragment("laptop_pin", "@photo_frame"));
    }

    [Test]
    public void State_LoadNull_IsCleanState()
    {
        var s = new PuzzleState();
        s.SetFlag("x");
        s.Load(null);
        Assert.IsFalse(s.HasFlag("x"));
        Assert.AreEqual(0, s.OpenedCount);
    }

    // ---------- PuzzleEngine ----------

    [Test]
    public void KeyAndChest_LockedUntilKeyFound_ThenEvidence()
    {
        var engine = NewEngine(out var state);
        var r = engine.Use("chest");
        Assert.AreEqual(PuzzleEngine.Outcome.Locked, r.outcome);
        StringAssert.Contains("brass key", r.message);

        r = engine.Use("desk_drawer");
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, r.outcome);
        CollectionAssert.Contains(r.newItems, "brass_key");
        Assert.AreEqual(1, r.newNotes.Count, "the sticky note goes into the Notebook");

        r = engine.Use("chest");
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, r.outcome);
        Assert.AreEqual("brass_key", r.usedItem);
        Assert.IsFalse(state.HasItem("brass_key"), "consumed");
        Assert.AreEqual("Printed calendar", r.newEvidence.Single().title);

        Assert.AreEqual(PuzzleEngine.Outcome.AlreadyOpen, engine.Use("chest").outcome);
    }

    [Test]
    public void CodeLock_WrongTriesNeverLockOut_AndHintAfterThree()
    {
        var engine = NewEngine(out _);
        Assert.AreEqual(PuzzleEngine.Outcome.NeedsInput, engine.Use("laptop").outcome);
        for (int i = 0; i < 2; i++) Assert.AreEqual(PuzzleEngine.Outcome.WrongInput, engine.Submit("laptop", "1111").outcome);
        var third = engine.Submit("laptop", "1111");
        StringAssert.Contains("0 of 1", third.message, "after 3 tries: how many clues are found, never the value");
        StringAssert.DoesNotContain("0614", third.message);

        engine.Use("photo_frame");
        var r = engine.Submit("laptop", "0614");
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, r.outcome);
    }

    [Test]
    public void Laptop_OpensItsQuestionGates()
    {
        var engine = NewEngine(out _);
        Assert.IsFalse(engine.IsQuestionOpen("L01"));
        Assert.IsTrue(engine.IsQuestionOpen("E03"), "questions without a gate are always open");
        var r = engine.Submit("laptop", "0614");
        CollectionAssert.AreEquivalent(new[] { "L01", "L02" }, r.openedGates);
        Assert.IsTrue(engine.IsQuestionOpen("L01"));
    }

    [Test]
    public void Fragments_WriteNotebookWithResolvedValue()
    {
        var engine = NewEngine(out var state);
        var r = engine.Use("photo_frame");
        var note = r.newNotes.Single();
        Assert.AreEqual("Laptop PIN", note.title);
        StringAssert.Contains("0614", note.text);
        Assert.AreEqual(1, state.Notes.Count);
        engine.Use("photo_frame");
        Assert.AreEqual(1, state.Notes.Count, "reading it again doesn't duplicate the note");
    }

    [Test]
    public void Password_TwoWholeValueClues_BothRecorded()
    {
        var engine = NewEngine(out var state);
        engine.Use("cat_photo");
        engine.Use("desk_drawer");
        engine.Use("chest");
        Assert.IsTrue(state.HasFragment("diary_password", "@cat_photo"));
        Assert.IsTrue(state.HasFragment("diary_password", "@chest"));
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, engine.Submit("diary", "mochi2019").outcome);
    }

    [Test]
    public void ItemNeedsItem()
    {
        var engine = NewEngine(out _);
        var r = engine.Use("torn_note");
        Assert.AreEqual(PuzzleEngine.Outcome.Locked, r.outcome);
        StringAssert.Contains("roll of tape", r.message);
        engine.Use("tape");
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, engine.Use("torn_note").outcome);
    }

    [Test]
    public void SequenceLock()
    {
        var engine = NewEngine(out _);
        var seq = SandboxPuzzleContent.Create().Element("receipts_box").lockSpec.sequence;
        Assert.AreEqual(PuzzleEngine.Outcome.WrongInput, engine.SubmitOrder("receipts_box", seq.Reverse().ToList()).outcome);
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, engine.SubmitOrder("receipts_box", seq).outcome);
    }

    [Test]
    public void Skip_OpensWithRewards()
    {
        var engine = NewEngine(out var state);
        var r = engine.Skip("chest");
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, r.outcome);
        Assert.IsTrue(state.IsSkipped("chest"));
        Assert.IsTrue(state.HasFlag("calendar_read"));
    }

    [Test]
    public void Requirement_BlocksWithItsHint()
    {
        var set = SandboxPuzzleContent.Create();
        set.Element("laptop").requires.Add(new PuzzleCondition(PuzzleConditionType.ElementOpened, "chest"));
        set.Element("laptop").requiresHint = "Plug the charger in first.";
        var engine = new PuzzleEngine(set, new PuzzleState());
        var r = engine.Use("laptop");
        Assert.AreEqual(PuzzleEngine.Outcome.Blocked, r.outcome);
        Assert.AreEqual("Plug the charger in first.", r.message);
    }

    [Test]
    public void QuestionAnswered_CountsWrongAnswers_AndInactiveQuestions()
    {
        var set = SandboxPuzzleContent.Create();
        set.gates.Add(new QuestionGate { questionId = "E02", requires = { new PuzzleCondition(PuzzleConditionType.QuestionAnswered, "E03") } });
        var engine = new PuzzleEngine(set, new PuzzleState());
        Assert.IsFalse(engine.IsQuestionOpen("E02"));
        CollectionAssert.Contains(engine.MarkAnswered("E03"), "E02", "answering (right or wrong) opens the gate");

        var inactive = new PuzzleEngine(set, new PuzzleState(), id => id != "E03");
        Assert.IsTrue(inactive.IsQuestionOpen("E02"), "a condition on a question that isn't active counts as met (no softlock)");
    }

    [Test]
    public void RandomSecret_SameForSameSeed_AndTokensFollow()
    {
        var set = SandboxPuzzleContent.Create();
        set.Secret("laptop_pin").randomizePerAttempt = true;
        var a = new PuzzleEngine(set, new PuzzleState { Seed = 7 });
        var b = new PuzzleEngine(set, new PuzzleState { Seed = 7 });
        string pin = a.SecretValue("laptop_pin");
        Assert.AreEqual(4, pin.Length);
        Assert.IsTrue(pin.All(char.IsDigit));
        Assert.AreEqual(pin, b.SecretValue("laptop_pin"));
        StringAssert.Contains(pin, a.Use("photo_frame").newNotes.Single().text);
        Assert.AreEqual(PuzzleEngine.Outcome.Opened, a.Submit("laptop", pin).outcome);
    }

    [Test]
    public void Objectives_AdvanceInOrder()
    {
        var engine = NewEngine(out _);
        Assert.AreEqual("find_key", engine.CurrentObjective().id);
        Assert.AreEqual("desk_drawer", engine.NextFocus(engine.CurrentObjective()).id);
        engine.Use("desk_drawer");
        Assert.AreEqual("open_chest", engine.CurrentObjective().id);
        engine.Use("chest");
        engine.Use("photo_frame");
        Assert.AreEqual("laptop", engine.NextFocus(engine.CurrentObjective()).id);
        engine.Submit("laptop", "0614");
        Assert.IsNull(engine.CurrentObjective());
    }

    [Test]
    public void LockStatus_ForPrompts()
    {
        var engine = NewEngine(out _);
        Assert.AreEqual("Locked: needs a brass key", engine.LockStatus("chest"), "a locked prompt says what it needs (2026-12-17)");
        Assert.AreEqual("4-digit code", engine.LockStatus("laptop"));
        Assert.AreEqual("Password", engine.LockStatus("diary"));
        Assert.AreEqual("Needs a roll of tape", engine.LockStatus("torn_note"));
        Assert.IsNull(engine.LockStatus("clock"));
    }

    // ---------- Validator ----------

    [Test]
    public void Validator_SandboxSetHasNoErrors()
    {
        var issues = PuzzleSetValidator.Validate(SandboxPuzzleContent.Create());
        Assert.IsFalse(PuzzleSetValidator.HasErrors(issues), string.Join("\n", issues));
    }

    [Test]
    public void Validator_FindsAnUnsolvableRoom()
    {
        var set = SandboxPuzzleContent.Create();
        set.Element("desk_drawer").rewards.RemoveAll(r => r.type == PuzzleRewardType.GiveItem);   // nobody gives the key
        var issues = PuzzleSetValidator.Validate(set);
        Assert.IsTrue(issues.Any(i => i.IsError && i.where.EndsWith("/chest") && i.message.Contains("never be opened")), string.Join("\n", issues));
        Assert.IsTrue(issues.Any(i => i.IsError && i.message.Contains("never be completed")), "objectives depending on it fail too");
    }

    [Test]
    public void Validator_CodeWithoutItsClueIsUnsolvable()
    {
        var set = SandboxPuzzleContent.Create();
        set.Secret("laptop_pin").fragments.Add(new CodeFragment { index = 0, elementId = "laptop" });   // clue hidden behind its own lock
        var issues = PuzzleSetValidator.Validate(set);
        Assert.IsTrue(issues.Any(i => i.IsError && i.where.Contains("gate L01")), string.Join("\n", issues));
    }

    [Test]
    public void Validator_ReportsBrokenReferences()
    {
        var set = SandboxPuzzleContent.Create();
        set.elements.Add(new PuzzleElement { id = "clock" });                                                  // duplicate id
        set.Element("laptop").requires.Add(new PuzzleCondition(PuzzleConditionType.Flag, "never_set"));        // flag nobody sets
        set.Element("chest").lockSpec.itemId = "golden_key";                                                   // unknown item
        set.Element("diary").flavourText = "{secret:missing}";                                                 // unknown secret
        set.secrets.Add(new CodeSecret { id = "bad", value = "12a4", fragments = { new CodeFragment { index = 0, elementId = "nowhere" } } });
        set.Element("receipts_box").lockSpec.sequence = new[] { "only one" };
        var e = set.Element("clock");
        e.lockSpec = new PuzzleLock { type = PuzzleLockType.Code, secretId = "bad" };

        var msgs = string.Join("\n", PuzzleSetValidator.Validate(set));
        StringAssert.Contains("duplicate element id 'clock'", msgs);
        StringAssert.Contains("flag 'never_set' is never set", msgs);
        StringAssert.Contains("unknown item 'golden_key'", msgs);
        StringAssert.Contains("unknown secret 'missing'", msgs);
        StringAssert.Contains("unknown element 'nowhere'", msgs);
        StringAssert.Contains("at least 2 cards", msgs);
        StringAssert.Contains("digits only", msgs);
    }

    [Test]
    public void Validator_WarnsWhenGatedQuestionIsNotInTheLevel()
    {
        var issues = PuzzleSetValidator.Validate(SandboxPuzzleContent.Create(), null, new[] { "L01" });
        Assert.IsTrue(issues.Any(i => !i.IsError && i.where.Contains("gate L02")), string.Join("\n", issues));
        Assert.IsFalse(PuzzleSetValidator.HasErrors(issues));
    }

    [Test]
    public void ShippedPuzzleSets_HaveNoErrors()
    {
        foreach (var set in PuzzleSetTools.AllSets())
        {
            var issues = PuzzleSetValidator.Validate(set);
            Assert.IsFalse(PuzzleSetValidator.HasErrors(issues), $"{set.name}:\n" + string.Join("\n", issues));
        }
    }

}
