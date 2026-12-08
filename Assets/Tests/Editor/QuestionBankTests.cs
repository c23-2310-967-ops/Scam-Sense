using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Data-driven content: the question bank (Assets/Resources/Content/question_bank.json) is what the game plays.
/// Every change below is made to bank DATA only - no gameplay script is edited - and the test checks the level the
/// game would build (LevelContentResolver, the same call GameManager makes) or how ScoringSystem scores it.
/// Nothing is saved: edits are made to in-memory copies of the bank.
/// </summary>
public class QuestionBankTests
{
    static LevelCatalog Catalog => AssetDatabase.LoadAssetAtPath<LevelCatalog>("Assets/Levels/LevelCatalog.asset");
    static LevelDefinition Asset(string id) => Catalog.levels.Single(l => l.levelId == id);

    /// <summary>A fresh, editable copy of the bundled bank.</summary>
    static QuestionBankFile Bank() => JsonUtility.FromJson<QuestionBankFile>(File.ReadAllText(QuestionBankTools.BankPath));

    static LoadedQuestionBank Loaded(QuestionBankFile f) =>
        new LoadedQuestionBank { data = f, source = ContentSource.Bundled, issues = QuestionBankValidator.Validate(f) };

    readonly List<Object> made = new List<Object>();

    ResolvedLevel Play(QuestionBankFile bank, string levelId) => Play(Loaded(bank), Asset(levelId));

    ResolvedLevel Play(LoadedQuestionBank bank, LevelDefinition asset)
    {
        var r = LevelContentResolver.Resolve(asset, bank);
        if (r.level != null) made.Add(r.level);
        return r;
    }

    [TearDown]
    public void CleanUp()
    {
        foreach (var o in made) if (o != null) Object.DestroyImmediate(o);
        made.Clear();
        QuestionBankRepository.UseForTesting((LoadedQuestionBank)null);
    }

    /// <summary>
    /// Since 2026-12-06 a level draws a few questions per attempt (LevelContentRecord.draw). Tests about the pool itself
    /// (add / edit / remove / move a question) turn the draw off, so every validated question of the level is asked.
    /// </summary>
    static QuestionBankFile NoDraw(QuestionBankFile bank)
    {
        foreach (var l in bank.levels) l.draw = new QuestionDraw();
        return bank;
    }

    /// <summary>An in-memory verdict for test questions only (never saved): players only get validated questions.</summary>
    static QuestionValidation Approved() => new QuestionValidation
    {
        expert = new ValidationRecord { status = QuestionValidationRules.Approved, reviewer = "Test", document = "in-memory test data" },
    };

    static QuestionRecord NewVerdictQuestion(string id, string levelId) => new QuestionRecord
    {
        validation = Approved(),
        questionId = id, levelId = levelId, order = 999, isActive = true, category = "Smishing", difficulty = "Easy",
        questionType = "Scam or Legitimate", messageType = "SMS", sender = "+63 900 000 0000",
        message = "Congratulations! You won a phone. Claim it at the link today.", link = "http://prize-claim.example/now",
        isScam = true, explanation = "You didn't join any raffle, and real prizes never need a link and a deadline.",
        feedback = "Scam! An unexpected prize with a rush is bait.", hint = "Did you join any raffle?",
    };

    // ---------- The bundled bank ----------

    [Test]
    public void BundledBank_IsValid()
    {
        var known = Catalog.levels.Select(l => l.levelId).ToList();
        var issues = QuestionBankValidator.Validate(Bank(), known);
        Assert.IsEmpty(issues.Where(i => i.IsError).Select(i => i.ToString()), "the bundled question bank has errors");
        Assert.IsEmpty(issues.Where(i => !i.message.StartsWith("(inactive)")).Select(i => i.ToString()), "the bundled question bank has warnings");
    }

    [Test]
    public void BundledBank_IsWhatTheGameLoads()
    {
        var bank = QuestionBankRepository.Parse(Resources.Load<TextAsset>(QuestionBankRepository.BundledResource).text, ContentSource.Bundled);
        Assert.IsTrue(bank.Usable);
        Assert.AreEqual(QuestionBankFile.CurrentSchemaVersion, bank.data.schemaVersion);
    }

    [Test]
    public void ExistingLevels_PlayExactlyAsBefore()
    {
        // The bank resolves to the same messages, texts and scores as the level assets (the built-in fallback).
        foreach (var asset in Catalog.levels)
        {
            var r = Play(Bank(), asset.levelId);
            Assert.AreEqual(ContentSource.Bundled, r.source, asset.levelId);
            var l = r.level;
            Assert.AreEqual(Json(asset.messages), Json(l.messages), $"{asset.levelId}: messages differ from the level asset - run Tools > Scam Sense > Content > Bake Fallback Content into Levels");
            Assert.AreEqual(Json(asset.inboxExtras), Json(l.inboxExtras), $"{asset.levelId}: inbox differs");
            Assert.AreEqual(asset.briefingText, l.briefingText, asset.levelId);
            CollectionAssert.AreEqual(asset.objectives, l.objectives, asset.levelId);
            CollectionAssert.AreEqual(asset.lessons, l.lessons, asset.levelId);
            CollectionAssert.AreEqual(asset.caseFiles.Select(f => f.title + f.body), l.caseFiles.Select(f => f.title + f.body), asset.levelId);
            Assert.AreEqual(new[] { asset.oneStarScore, asset.twoStarScore, asset.threeStarScore, asset.minScoreToUnlockNext },
                            new[] { l.oneStarScore, l.twoStarScore, l.threeStarScore, l.minScoreToUnlockNext }, asset.levelId + " scores");
            Assert.AreEqual(asset.tutorial, l.tutorial);
            Assert.AreEqual(asset.tutorialFirstQuestion, l.tutorialFirstQuestion);
            // Identity, scene, scoring rules and unlock chain are never touched.
            Assert.AreEqual(asset.sceneName, l.sceneName);
            Assert.AreEqual(asset.nextLevelId, l.nextLevelId);
            Assert.AreEqual(JsonUtility.ToJson(asset.scoring), JsonUtility.ToJson(l.scoring));
        }
    }

    [Test]
    public void Resolving_NeverChangesTheLevelAsset()
    {
        var bank = Bank();
        bank.questions.RemoveAll(q => q.levelId == "level_2" && q.questionId != "B01");
        string before = JsonUtility.ToJson(Asset("level_2"));
        var r = Play(bank, "level_2");
        Assert.AreEqual(1, r.level.MessageCount);
        Assert.AreNotSame(Asset("level_2"), r.level);
        Assert.AreEqual(before, JsonUtility.ToJson(Asset("level_2")));
    }

    // ---------- Migration kept everything ----------

    [Test]
    public void LegacyQuestions_WithoutAValidationRecord_AreRemoved()
    {
        var bank = Bank();
        var legacy = CurriculumQuestionsImporter.Load();
        // 2026-12-06: the 30 curriculum questions (E01-H10) have no validation record, so they were removed from the bank.
        // The four old game ids GC1, CC1, CC2 and GC2 stay: they carry the validated wording of B21, B22, B28 and B29.
        foreach (var q in legacy.rooms.SelectMany(r => r.questions).Concat(legacy.reserve))
        {
            var rec = bank.questions.SingleOrDefault(x => x.questionId == q.id);
            if (rec == null) continue;
            Assert.IsFalse(string.IsNullOrEmpty(rec.sourceRef) || rec.sourceRef == rec.questionId, q.id + " has no validation record but is still in the bank");
            StringAssert.StartsWith("B", rec.sourceRef, q.id);
        }
        Assert.IsFalse(bank.questions.Any(x => x.questionId == "L01" || x.questionId == "L02"), "L01 and L02 are in no validated set");
    }

    /// <param name="mayBeInReserve">Rooms were shortened to 3 questions (2026-11-29): a room question may now sit in the
    /// reserve instead, unchanged, so it can be switched back on.</param>
    static void AssertSame(CurriculumQuestionsImporter.QuestionData q, QuestionBankFile bank, bool tutorial, string levelId, bool mayBeInReserve = false)
    {
        var rec = bank.questions.SingleOrDefault(x => x.questionId == q.id);
        Assert.IsNotNull(rec, q.id + " is missing from the bank");
        if (!(mayBeInReserve && rec.levelId == "")) Assert.AreEqual(levelId, rec.levelId, q.id + " level");
        Assert.IsTrue(rec.isActive, q.id);
        Assert.AreEqual(q.difficulty, rec.difficulty, q.id);
        Assert.AreEqual(q.learningObjective, rec.learningObjective, q.id);
        Assert.IsFalse(string.IsNullOrEmpty(rec.category), q.id + " has no category");
        Assert.AreEqual(JsonUtility.ToJson(CurriculumQuestionsImporter.ToMessage(q, tutorial)), JsonUtility.ToJson(QuestionMapper.ToMessage(rec, tutorial)), q.id + " plays differently");
    }

    [Test]
    public void OldBuilderMessages_AreRemoved()
    {
        // 2026-12-06: the old Level 3-5 builder messages were never validated, so they were removed from the bank.
        var bank = Bank();
        foreach (var fill in new System.Action<LevelDefinition>[] { Level3Content.Fill, Level4Content.Fill, Level5Content.Fill })
        {
            var temp = ScriptableObject.CreateInstance<LevelDefinition>();
            made.Add(temp);
            fill(temp);
            foreach (var m in temp.messages)
                Assert.IsFalse(bank.questions.Any(q => q.questionId == m.id), m.id + " was never validated but is still in the bank");
        }
    }

    [Test]
    public void Mapper_RoundTripsEveryMessage()
    {
        foreach (var l in Catalog.levels)
            foreach (var m in l.messages.Concat(l.inboxExtras))
            {
                var back = QuestionMapper.ToMessage(QuestionMapper.ToRecord(m, l.levelId, 0, l.tutorial), l.tutorial);
                Assert.AreEqual(JsonUtility.ToJson(m), JsonUtility.ToJson(back), $"{l.levelId}/{m.id}");
            }
    }

    // ---------- The required behaviours (data edits only) ----------

    [Test]
    public void AddingAQuestion_MakesItAppearInTheGame()
    {
        // Counts are relative to the room's current size, so adding content to the bank never breaks this test.
        const string L = "level_4";
        var bank = NoDraw(Bank());
        int before = Play(bank, L).level.MessageCount, n = before + 1;
        bank.questions.Add(NewVerdictQuestion("T01", L));
        var l = Play(bank, L).level;
        Assert.AreEqual(n, l.MessageCount);
        var m = l.messages.Single(x => x.id == "T01");
        Assert.AreEqual("Congratulations! You won a phone. Claim it at the link today.", m.body);
        Assert.AreEqual(MessageTrigger.NearPhone, m.trigger, "default rule: phone messages arrive near the phone");
        // Scores, briefing and the classroom count follow the new size.
        LevelContentRules.ApplyThresholds(ScriptableObjectCopy(L, out var expected), n);
        Assert.AreEqual(expected.minScoreToUnlockNext, l.minScoreToUnlockNext);
        Assert.AreNotEqual(Asset(L).minScoreToUnlockNext, l.minScoreToUnlockNext, "the unlock score is recalculated for the new size");
        StringAssert.Contains($"{n} questions", l.briefingText);
        StringAssert.Contains($"Answer all {n} questions", l.objectives[0]);
        QuestionBankRepository.UseForTesting(bank);
        Assert.AreEqual(n, LevelContentResolver.QuestionCount(Asset(L)));

        // A question nobody has validated yet stays out of the game.
        var b2 = NoDraw(Bank());
        var pending = NewVerdictQuestion("T02", L);
        pending.validation = new QuestionValidation();
        b2.questions.Add(pending);
        Assert.IsFalse(Play(b2, L).level.messages.Any(x => x.id == "T02"), "a Pending question must not be played");
        // With the draw on, a new validated question joins the pool; the attempt still asks the draw's number.
        var b3 = Bank();
        int drawn = Play(b3, L).level.MessageCount;
        b3.questions.Add(NewVerdictQuestion("T03", L));
        Assert.AreEqual(drawn, Play(b3, L).level.MessageCount);
        Assert.IsTrue(LevelContentResolver.PoolQuestions(b3, L).Any(x => x.questionId == "T03"));
    }

    LevelDefinition ScriptableObjectCopy(string levelId, out LevelDefinition copy)
    {
        copy = Object.Instantiate(Asset(levelId));
        made.Add(copy);
        return copy;
    }

    [Test]
    public void EditingAQuestion_ChangesWhatIsShown()
    {
        var bank = NoDraw(Bank());
        var q = bank.questions.Single(x => x.questionId == "B10");
        q.message = "EDITED: Your laptop has 3 viruses. Call 1-800-555-0100.";
        q.explanation = "EDITED explanation.";
        q.feedback = "EDITED feedback.";
        q.hint = "EDITED hint.";
        // A clue that pointed at the old words must be updated with them (the validator checks this).
        foreach (var c in q.clues.Where(c => c.field == "Body")) c.match = "";
        var m = Play(bank, "level_2").level.messages.Single(x => x.id == "B10");
        Assert.AreEqual(q.message, m.body);
        Assert.AreEqual("EDITED explanation.", m.explanation);
        Assert.AreEqual("EDITED feedback.", m.feedback);
        Assert.AreEqual("EDITED hint.", m.hint);
    }

    [Test]
    public void ChangingTheCorrectAnswer_ChangesScoring()
    {
        var go = new GameObject("ScoringProbe");
        try
        {
            var scoring = go.AddComponent<ScoringSystem>();

            // Choice question: CC2's right answer moves to another choice.
            var bank = NoDraw(Bank());
            var q = bank.questions.Single(x => x.questionId == "CC2");
            int oldRight = q.correctChoice, newRight = (q.correctChoice + 1) % q.choices.Length;
            var before = Play(bank, "level_3").level;
            q.correctChoice = newRight;
            var after = Play(bank, "level_3").level;

            scoring.Configure(before); scoring.ResetRun();
            Assert.IsTrue(scoring.TryRecordChoice(before.messages.Single(m => m.id == "CC2"), oldRight, 5f, out var r1));
            Assert.IsTrue(r1.isCorrect, "before the edit the original answer is right");
            scoring.ResetRun();
            Assert.IsTrue(scoring.TryRecordChoice(after.messages.Single(m => m.id == "CC2"), oldRight, 5f, out var r2));
            Assert.IsFalse(r2.isCorrect, "after the edit the original answer is wrong");
            scoring.ResetRun();
            Assert.IsTrue(scoring.TryRecordChoice(after.messages.Single(m => m.id == "CC2"), newRight, 5f, out var r3));
            Assert.IsTrue(r3.isCorrect, "after the edit the new answer is right");
            Assert.Greater(r3.points, r2.points);

            // SCAM / LEGITIMATE question: CC1's answer flipped.
            var b2 = NoDraw(Bank());
            var cc1 = b2.questions.Single(x => x.questionId == "CC1");
            cc1.isScam = !cc1.isScam;
            var l1 = Play(b2, "level_1").level;
            scoring.Configure(l1); scoring.ResetRun();
            Assert.IsTrue(scoring.TryRecord(l1.messages.Single(m => m.id == "CC1"), cc1.isScam ? MessageVerdict.Scam : MessageVerdict.Legitimate, 5f, out var r4));
            Assert.IsTrue(r4.isCorrect);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void DeactivatingAQuestion_StopsItAppearing()
    {
        var bank = NoDraw(Bank());
        int n = Play(bank, "level_3").level.MessageCount - 1;
        bank.questions.Single(x => x.questionId == "B30").isActive = false;
        var l = Play(bank, "level_3").level;
        Assert.AreEqual(n, l.MessageCount);
        Assert.IsFalse(l.messages.Any(m => m.id == "B30"));
        StringAssert.Contains($"{n} questions", l.briefingText);
    }

    [Test]
    public void Questions_CanBeAssignedToDifferentLevels()
    {
        var bank = NoDraw(Bank());
        int l5Before = Play(bank, "level_5").level.MessageCount;
        bank.questions.Single(x => x.questionId == "B30").levelId = "level_5";   // move a question
        bank.questions.Single(x => x.questionId == "B26").levelId = "level_2";   // use a (validated) reserve question
        var l3 = Play(bank, "level_3").level;
        var l5 = Play(bank, "level_5").level;
        var l2 = Play(bank, "level_2").level;
        Assert.IsFalse(l3.messages.Any(m => m.id == "B30"));
        Assert.IsTrue(l5.messages.Any(m => m.id == "B30"));
        Assert.AreEqual(l5Before + 1, l5.MessageCount);
        Assert.IsTrue(l2.messages.Any(m => m.id == "B26"));
        // The play order follows "order" before the per-attempt shuffle.
        var b2 = NoDraw(Bank());
        b2.questions.Single(x => x.questionId == "B04").order = -1;
        Assert.AreEqual("B04", Play(b2, "level_2").level.messages[0].id);
    }

    [Test]
    public void TutorialSettings_ComeFromTheBank()
    {
        var bank = Bank();
        bank.levels.Single(l => l.levelId == "level_1").firstQuestion = "CC1";
        Assert.AreEqual("CC1", Play(bank, "level_1").level.tutorialFirstQuestion);
        Assert.AreEqual("CC1", Play(bank, "level_1").level.messages[0].id, "the guided question is always drawn, first");
        bank.questions.Single(x => x.questionId == "CC1").isActive = false;
        Assert.AreEqual("", Play(bank, "level_1").level.tutorialFirstQuestion, "a guided question that isn't playable is dropped, not crashed on");
    }

    // ---------- Invalid or missing data ----------

    [Test]
    public void Supabase_IsTheFirstContentSource()
    {
        var order = System.Enum.GetValues(typeof(ContentSource)).Cast<ContentSource>().ToList();
        Assert.Less(order.IndexOf(ContentSource.CloudCache), order.IndexOf(ContentSource.LocalOverride));
        Assert.Less(order.IndexOf(ContentSource.LocalOverride), order.IndexOf(ContentSource.Bundled), "the bundled copy is the offline fallback");
        string code = File.ReadAllText("Assets/Scripts/Content/QuestionBankRepository.cs");
        Assert.Less(code.IndexOf("FromFile(CloudCachePath"), code.IndexOf("FromFile(OverridePath"), "the Supabase download is read first");
        Assert.Less(code.IndexOf("FromFile(OverridePath"), code.IndexOf("Resources.Load<TextAsset>(BundledResource)"));
    }

    [Test]
    public void CloudBundle_ParsesLikeTheFile()
    {
        // What get_content_bundle() returns: the file's shape, management columns merged into each question.
        var bank = Bank();
        string bundle = JsonUtility.ToJson(new QuestionBankFile
        {
            schemaVersion = 2, contentVersion = "2026-11-28T09:00:00.000000Z", source = "supabase", categories = bank.categories,
            levels = bank.levels, questions = bank.questions.Where(q => q.isActive && q.levelId != "").ToList(),
        });
        var cloud = QuestionBankRepository.Parse(bundle, ContentSource.CloudCache, "supabase:" + CloudContentSync.RpcName);
        Assert.IsTrue(cloud.Usable, string.Join("\n", cloud.issues));
        foreach (var asset in Catalog.levels)
        {
            var r = Play(cloud, asset);
            Assert.AreEqual(ContentSource.CloudCache, r.source);
            Assert.AreEqual(Json(asset.messages), Json(r.level.messages), asset.levelId);
        }
    }

    [Test]
    public void BrokenFiles_AreRejected_NotFatal()
    {
        Assert.IsFalse(QuestionBankRepository.Parse("{ not json", ContentSource.LocalOverride).Usable);
        Assert.IsFalse(QuestionBankRepository.Parse("", ContentSource.LocalOverride).Usable);
        Assert.IsFalse(QuestionBankRepository.Parse("{\"schemaVersion\":99,\"levels\":[],\"questions\":[]}", ContentSource.LocalOverride).Usable, "a newer format is refused");
        // A rejected bank -> the level plays its built-in questions.
        var broken = QuestionBankRepository.Parse("{ not json", ContentSource.LocalOverride);
        var r = Play(broken, Asset("level_2"));
        Assert.AreEqual(ContentSource.LevelAsset, r.source);
        Assert.AreEqual(Asset("level_2").MessageCount, r.level.MessageCount);
        Assert.IsTrue(r.Playable);
    }

    [Test]
    public void AnInvalidQuestion_IsLeftOut_AndTheRestPlays()
    {
        var bank = NoDraw(Bank());
        bank.questions.Add(NewVerdictQuestion("T01", "level_3"));   // so one good question remains after breaking three
        int n = Play(bank, "level_3").level.MessageCount - 3;
        bank.questions.Single(x => x.questionId == "CC2").correctChoice = 9;
        bank.questions.Single(x => x.questionId == "B30").messageType = "Carrier pigeon";
        bank.questions.Single(x => x.questionId == "B25").explanation = "";
        var r = Play(bank, "level_3");
        Assert.AreEqual(n, r.level.MessageCount);
        Assert.IsTrue(r.issues.Any(i => i.IsError && i.where == "CC2" && i.message.Contains("correctChoice")));
        Assert.IsTrue(r.issues.Any(i => i.IsError && i.where == "B30" && i.message.Contains("messageType")));
        Assert.IsTrue(r.issues.Any(i => i.IsError && i.where == "B25" && i.message.Contains("explanation")));
    }

    [Test]
    public void ALevelWithNoPlayableQuestion_UsesItsBuiltInQuestions()
    {
        var bank = Bank();
        foreach (var q in bank.questions.Where(x => x.levelId == "level_4")) q.isActive = false;
        var r = Play(bank, "level_4");
        Assert.AreEqual(ContentSource.LevelAsset, r.source);
        Assert.AreEqual(Json(Asset("level_4").messages), Json(r.level.messages));
        var b2 = Bank();
        b2.levels.RemoveAll(l => l.levelId == "level_4");
        Assert.AreEqual(ContentSource.LevelAsset, Play(b2, "level_4").source, "a level missing from the bank keeps its built-in content");
    }

    [Test]
    public void NoQuestionsAnywhere_IsNotPlayable_SoTheErrorScreenShows()
    {
        var empty = ScriptableObject.CreateInstance<LevelDefinition>();
        made.Add(empty);
        empty.levelId = "level_1";
        empty.messages = new List<ScamMessage>();
        var bank = Bank();
        foreach (var q in bank.questions.Where(x => x.levelId == "level_1")) q.message = "";   // all invalid
        var r = Play(Loaded(bank), empty);
        Assert.IsFalse(r.Playable);
        Assert.IsTrue(r.issues.Any(i => i.IsError && i.message.Contains("no questions")));
    }

    [Test]
    public void ErrorScreen_Builds()
    {
        var go = new GameObject("Owner");
        try
        {
            bool clicked = false;
            var s = ContentErrorScreen.Show(go.transform, "The Investigation", "ERROR E07: correctChoice 9 is out of range", () => clicked = true);
            Assert.IsNotNull(s);
            var texts = s.GetComponentsInChildren<TMPro.TextMeshProUGUI>(true).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Contains(ContentErrorScreen.Title));
            var button = s.GetComponentInChildren<UnityEngine.UI.Button>(true);
            button.onClick.Invoke();
            Assert.IsTrue(clicked, "MAIN MENU leaves the level");
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void MissingFields_UseSafeDefaults()
    {
        // A hand-written question with only the basics: active by default, verdict question, default trigger.
        // Missing validation = Pending on both tracks, so it is not played until someone approves it.
        string Json(string validation) => "{\"schemaVersion\":2,\"levels\":[{\"levelId\":\"level_2\",\"intro\":\"x\"}],\"questions\":[" +
                      "{\"questionId\":\"T02\",\"levelId\":\"level_2\",\"messageType\":\"Email\",\"sender\":\"a@b.example\",\"subject\":\"Hi\"," +
                      "\"message\":\"Hello\",\"isScam\":false,\"explanation\":\"A normal note.\"" + validation + "}]}";
        var unreviewed = QuestionBankRepository.Parse(Json(""), ContentSource.LocalOverride);
        Assert.AreEqual(QuestionValidationRules.Pending, QuestionValidationRules.TeacherStatus(unreviewed.data.questions[0]));
        Assert.AreEqual(QuestionValidationRules.Pending, QuestionValidationRules.ExpertStatus(unreviewed.data.questions[0]));
        Assert.AreEqual(ContentSource.LevelAsset, Play(unreviewed, Asset("level_2")).source, "nothing validated: the built-in questions play");
        var bank = QuestionBankRepository.Parse(Json(",\"validation\":{\"teacher\":{\"status\":\"Approved\",\"reviewer\":\"T\"}}"), ContentSource.LocalOverride);
        Assert.IsTrue(bank.Usable, string.Join("\n", bank.issues));
        var l = Play(bank, Asset("level_2")).level;
        Assert.AreEqual(1, l.MessageCount);
        var m = l.messages[0];
        Assert.AreEqual(MessageVerdict.Legitimate, m.correctVerdict);
        Assert.AreEqual(MessageTrigger.NearComputer, m.trigger);
        Assert.IsFalse(m.HasChoices);
        Assert.AreEqual(ActivityKind.None, m.activity.kind);
    }

    [Test]
    public void Validator_CatchesAuthoringMistakes()
    {
        var q = NewVerdictQuestion("T03", "level_2");
        Assert.IsTrue(QuestionBankValidator.IsPlayable(q));
        q.choices = new[] { "Only one" };
        Assert.IsFalse(QuestionBankValidator.IsPlayable(q), "one choice");
        q.choices = new[] { "Yes", "Yes" };
        Assert.IsFalse(QuestionBankValidator.IsPlayable(q), "duplicate choices / not a Question type");
        q = NewVerdictQuestion("T03", "level_2");
        q.clues.Add(new ClueRecord { id = "c", field = "Body", match = "not in the text", indicatorId = "x" });
        Assert.IsFalse(QuestionBankValidator.IsPlayable(q), "a clue on words that aren't there");
        q = NewVerdictQuestion("bad id!", "level_2");
        Assert.IsFalse(QuestionBankValidator.IsPlayable(q), "bad id");
        var bank = Bank();
        bank.questions.Add(NewVerdictQuestion("CC1", "level_2"));
        Assert.IsTrue(QuestionBankValidator.Validate(bank).Any(i => i.IsError && i.message.Contains("used twice")), "duplicate ids");
        var b3 = Bank();
        b3.questions.Single(x => x.questionId == "CC1").hint = "This is a SCAM.";
        Assert.IsTrue(QuestionBankValidator.Validate(b3).Any(i => i.where == "CC1" && i.message.Contains("hint")), "a hint giving the answer away");
        var b4 = Bank();
        b4.questions.Single(x => x.questionId == "CC1").validation.teacher.status = "Maybe";
        Assert.IsTrue(QuestionBankValidator.Validate(b4).Any(i => i.where == "CC1" && i.message.Contains("status")), "an unknown validation status");
    }

    // ---------- No gameplay-script edits ----------

    [Test]
    public void GameManager_PlaysTheBankContent()
    {
        var bank = NoDraw(Bank());
        bank.questions.Single(x => x.questionId == "B10").message = "Changed only in the data.";
        bank.questions.Single(x => x.questionId == "B10").clues.ForEach(c => { if (c.field == "Body") c.match = ""; });
        QuestionBankRepository.UseForTesting(bank);
        var go = new GameObject("GM");
        try
        {
            var gm = go.AddComponent<GameManager>();
            var so = new SerializedObject(gm);
            so.FindProperty("level").objectReferenceValue = Asset("level_2");
            so.ApplyModifiedPropertiesWithoutUndo();
            made.Add(gm.Level);
            Assert.AreEqual("Changed only in the data.", gm.Level.messages.Single(m => m.id == "B10").body);
            Assert.AreEqual(ContentSource.LocalOverride, gm.Content.source);
        }
        finally { Object.DestroyImmediate(go); }
    }

    [Test]
    public void NoGameplayScript_HardCodesQuestionContent()
    {
        var ids = Bank().questions.Where(q => q.isActive).Select(q => q.questionId).ToList();
        var offenders = new List<string>();
        foreach (var path in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(path);
            foreach (var id in ids)
                if (Regex.IsMatch(text, "\"" + Regex.Escape(id) + "\"")) offenders.Add($"{path}: \"{id}\"");
        }
        Assert.IsEmpty(offenders, "runtime scripts must not name questions; put the behaviour in the bank data");
    }

    // ---------- Supabase seed ----------

    [Test]
    public void SupabaseSeed_IsUpToDate()
    {
        Assert.IsTrue(File.Exists(QuestionBankTools.SeedPath), QuestionBankTools.SeedPath + " is missing");
        string expected = QuestionBankTools.BuildSeedSql(Bank(), Catalog);
        Assert.AreEqual(expected.Replace("\r", ""), File.ReadAllText(QuestionBankTools.SeedPath).Replace("\r", ""),
            "the Supabase seed is out of date - run Tools > Scam Sense > Content > Export Supabase Seed");
        StringAssert.Contains("on conflict (question_id) do nothing", expected, "the seed never overwrites server edits");
        // The seed drops empty members; every record must read back exactly the same.
        foreach (var q in Bank().questions)
        {
            string full = JsonUtility.ToJson(q);
            Assert.AreEqual(full, JsonUtility.ToJson(JsonUtility.FromJson<QuestionRecord>(QuestionBankTools.Compact(full))), q.questionId);
        }
        foreach (var l in Bank().levels)
        {
            string full = JsonUtility.ToJson(l);
            Assert.AreEqual(full, JsonUtility.ToJson(JsonUtility.FromJson<LevelContentRecord>(QuestionBankTools.Compact(full))), l.levelId);
        }
    }

    [Test]
    public void SupabaseMigration_KeepsRulesInStepWithTheGame()
    {
        string sql = File.ReadAllText(QuestionBankTools.SchemaPath);
        StringAssert.Contains("create or replace function public.get_content_bundle() returns jsonb", sql);
        StringAssert.Contains("'schemaVersion', 2", sql);
        StringAssert.Contains("function public." + CloudContentSync.RpcName + "()", sql, "the game calls this function");
        StringAssert.Contains("ceil(n * 0.6)", sql, "unlock rule must match LevelContentRules.CorrectNeeded");
        StringAssert.IsMatch(@"revoke execute on function public\.get_content_bundle\(\)\s+from public, anon", sql, "signed-out requests get nothing");
        Assert.IsFalse(Regex.IsMatch(sql, @"grant[^;]*(insert|update|all)[^;]*content_admins", RegexOptions.IgnoreCase), "nobody can make themselves an admin from the game");
        // Roles: teachers and admins edit through RLS, only admins delete or manage categories, guests never edit.
        StringAssert.IsMatch(@"function public\.can_edit_content\(\)[\s\S]*?public\.is_content_admin\(\)[\s\S]*?public\.is_teacher\(\)", sql, "teachers and admins may edit");
        StringAssert.IsMatch(@"function public\.is_content_admin\(\)[\s\S]*?is_anonymous", sql, "guests are never admins");
        StringAssert.IsMatch(@"on public\.question_bank for delete to authenticated\s+using \(public\.is_content_admin\(\)\)", sql, "only admins hard-delete questions");
        StringAssert.IsMatch(@"on public\.question_bank for update to authenticated\s+using \(public\.can_edit_content\(\)\)", sql, "teachers can edit questions");
        StringAssert.IsMatch(@"on public\.content_categories for all to authenticated\s+using \(public\.is_content_admin\(\)\)", sql, "only admins manage categories");
        Assert.IsFalse(Regex.IsMatch(sql, @"for (all|insert|update|delete) to (anon|public)", RegexOptions.IgnoreCase), "no write policy for signed-out users");
        foreach (var t in QuestionBankValidator.Difficulties) StringAssert.Contains($"'{t}'", sql);
        foreach (var c in System.Enum.GetNames(typeof(MessageChannel))) StringAssert.Contains($"'{c}'", sql, "message_type check lists every channel");
    }

    static string Json(List<ScamMessage> list) => string.Join("\n", (list ?? new List<ScamMessage>()).Select(m => JsonUtility.ToJson(m)));

    [Test]
    public void ComputerApps_TakeEmailsChatsAndPages_NotCallsOrCaseFiles()
    {
        var bank = JsonUtility.FromJson<QuestionBankFile>(Resources.Load<TextAsset>(QuestionBankRepository.BundledResource).text).questions;
        ComputerApp App(string id) => ComputerApps.For(QuestionMapper.ToMessage(bank.First(q => q.questionId == id), false));
        Assert.AreEqual(ComputerApp.Email, App("B34"));
        Assert.AreEqual(ComputerApp.Chat, App("C05"));
        Assert.AreEqual(ComputerApp.Web, App("B40"));
        Assert.AreEqual(ComputerApp.Web, App("B09"), "a social media post");
        Assert.AreEqual(ComputerApp.None, App("CC2"), "a phone call");
        Assert.AreEqual(ComputerApp.None, App("B08"), "Wi-Fi");
        Assert.AreEqual(ComputerApp.None, App("B18"), "a plain case file");
    }

    [Test]
    public void PhoneQuestions_EveryLevelHasSome_AndTheyStayOffTheComputer()
    {
        var bank = JsonUtility.FromJson<QuestionBankFile>(Resources.Load<TextAsset>(QuestionBankRepository.BundledResource).text).questions;
        var onPhone = bank.Where(q => q.HasChoices && QuestionScenes.OnPhone(QuestionMapper.ToMessage(q, false)) && ComputerApps.For(QuestionMapper.ToMessage(q, false)) == ComputerApp.None).ToList();
        for (int level = 1; level <= 5; level++) Assert.IsTrue(onPhone.Exists(q => q.levelId == "level_" + level), "level " + level);
        Assert.AreEqual(QuestionScenes.All.Count(s => s.phone), onPhone.Count);
        Assert.IsFalse(onPhone.Exists(q => q.questionId == "B18"), "a plain case file");
    }

    [Test]
    public void Scenes_KeepEveryWordAndClueOfTheQuestion()
    {
        var questions = JsonUtility.FromJson<QuestionBankFile>(Resources.Load<TextAsset>(QuestionBankRepository.BundledResource).text).questions.ToList();
        foreach (var s in QuestionScenes.All) Assert.IsTrue(questions.Exists(q => q.questionId == s.id && q.HasChoices), s.id);
        foreach (var q in questions)
        {
            if (!q.HasChoices) continue;
            var scene = QuestionScenes.For(new ScamMessage { id = q.questionId });
            Assert.IsTrue(QuestionScenes.TrySplit(q.message, scene.quote, out var p), q.questionId);
            string Flat(string t) => System.Text.RegularExpressions.Regex.Replace(t, @"\s+", "");
            Assert.AreEqual(Flat(q.message), Flat(p.before + p.quote + p.after + p.question), q.questionId);
            Assert.AreEqual(scene.quote, p.quote.Length > 0, q.questionId + ": speech bubble");
            QuestionScenes.TrySplit(q.message, false, out var whole);
            var pieces = QuestionScenes.Segments(whole.before, scene.quote);   // the phone screen
            Assert.AreEqual(Flat(whole.before), Flat(string.Concat(pieces.Select(x => x.text))), q.questionId);
            foreach (var c in q.clues)
                Assert.IsTrue(whole.question.Contains(c.match) || pieces.Exists(x => x.text.Contains(c.match)), $"{q.questionId}: clue '{c.match}' is split on the phone");
            foreach (var c in q.clues)
                Assert.IsTrue(p.before.Contains(c.match) || p.quote.Contains(c.match) || p.after.Contains(c.match) || p.question.Contains(c.match),
                              $"{q.questionId}: clue '{c.match}' is split between two parts");
        }
    }
}
