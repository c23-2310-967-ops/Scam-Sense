using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The wrong-answer event: every wrong answer gets it (choices too), once, and it says what was picked, what was right,
/// which clue shows it and what to remember. Closing runs the chosen action exactly once. Outside play mode it appears
/// finished and still, as with reduced effects. Throwaway objects only.
/// </summary>
public class WrongAnswerFeedbackTests
{
    GameObject host;
    ScoringSystem scoring;
    WrongAnswerConsequences card;

    [SetUp]
    public void SetUp()
    {
        host = new GameObject("WrongAnswerTest");
        scoring = host.AddComponent<ScoringSystem>();
        card = host.AddComponent<WrongAnswerConsequences>();
        typeof(WrongAnswerConsequences).GetMethod("Awake", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(card, null);
    }

    [TearDown] public void TearDown() => Object.DestroyImmediate(host);

    static ScamMessage Choice(string id = "q1") => new ScamMessage
    {
        id = id, channel = MessageChannel.Question, body = "Which?", correctVerdict = MessageVerdict.Scam,
        choices = new[] { "Reply with the code", "Hang up and call the bank" }, correctChoice = 1,
        explanation = "Only option B keeps the code private.", feedback = "Correct! No bank asks for a code.",
        consequence = new WrongAnswerConsequence { kind = ConsequenceKind.FeedbackOnly, followUp = FollowUpMode.None },
        evidence = new List<MessageEvidence> { new MessageEvidence { id = "c1", title = "Request", whyItMatters = "A code is a key.", supportsVerdict = true } },
    };

    static ScoringSystem.AnswerResult Wrong(ScamMessage m) => new ScoringSystem.AnswerResult { message = m, chosenChoice = 0, isCorrect = false };

    string ShownText() => string.Join("\n", host.GetComponentsInChildren<TMP_Text>().Select(t => UIKit.StripRichText(t.text)));
    Button Continue() => host.GetComponentsInChildren<Button>().Single(b => b.GetComponentsInChildren<TMP_Text>().Any(t => t.text == "CONTINUE"));

    [Test]
    public void WrongChoice_ShowsAnswerClueAndReasonAtOnce_AndTheRestBehindMore()
    {
        Assert.IsTrue(card.ShowMistake(Wrong(Choice()), null, null, false, null, () => { }));
        Assert.IsTrue(card.IsShowing);
        string shown = ShownText();
        StringAssert.Contains("INCORRECT", shown);
        StringAssert.Contains("You chose A. Reply with the code", shown);
        StringAssert.Contains("Correct answer: B. Hang up and call the bank", shown);
        StringAssert.Contains("A code is a key.", shown);
        StringAssert.Contains("No bank asks for a code.", shown);
        StringAssert.DoesNotContain("Correct! No bank", shown);
        StringAssert.DoesNotContain("Only option B keeps the code private.", shown, "the long explanation is on the first page");

        var card1 = card.Scene.Debrief;
        card1.MoreButton.onClick.Invoke();
        StringAssert.Contains("Only option B keeps the code private.", ShownText());
        while (card1.Page > 0) card1.MoreButton.onClick.Invoke();
        StringAssert.Contains("A code is a key.", ShownText());
    }

    [Test]
    public void SameAnswer_ReactsOnce_AndContinueRunsOnce()
    {
        int continued = 0;
        var r = Wrong(Choice());
        Assert.IsTrue(card.ShowMistake(r, null, null, false, null, () => continued++));
        Assert.IsFalse(card.ShowMistake(r, null, null, false, null, () => continued++), "the same answer reacted twice");
        var button = Continue();
        button.onClick.Invoke();
        button.onClick.Invoke();
        Assert.AreEqual(1, continued);
        Assert.IsFalse(card.IsShowing);
    }

    [Test]
    public void CorrectAnswer_NeverShowsTheReport()
    {
        var r = Wrong(Choice());
        r.isCorrect = true;
        Assert.IsFalse(card.ShowMistake(r, null, null, false, null, () => { }));
        Assert.IsFalse(card.IsShowing);
    }

    [Test]
    public void EveryBankQuestion_HasSomethingToTeach_WithoutPraise()
    {
        var bank = JsonUtility.FromJson<QuestionBankFile>(Resources.Load<TextAsset>("Content/question_bank").text);
        foreach (var q in bank.questions)
        {
            var m = QuestionMapper.ToMessage(q, false);
            string lesson = WrongAnswerConsequences.Lesson(m);
            string reason = WrongAnswerConsequences.Reason(m);
            Assert.IsNotEmpty(reason, q.questionId + " gives no reason on the card");
            Assert.LessOrEqual(reason.Split(' ').Length, 30, q.questionId + " has a reason too long for the card");
            Assert.IsNotEmpty(m.explanation, q.questionId + " does not explain the answer");
            foreach (var clue in WrongAnswerConsequences.Clues(m, null))
            {
                Assert.IsNotEmpty(clue.title + clue.text, q.questionId + " has an empty clue");
                foreach (var words in clue.words) Assert.IsNotEmpty(words, q.questionId + " points at nothing");
            }
            Assert.IsFalse(Regex.IsMatch(lesson, @"^\w+( \w+)? ?(choice|call|habit|move)!|^(Correct|Exactly|Right|Smart)!"), $"{q.questionId} praises a wrong answer: {lesson}");
        }
    }

    [Test]
    public void Clues_MissedOnesComeFirst_WithTheirExactWords()
    {
        var m = Choice();
        m.body = "Your code is 4821. Read it to the caller.";
        m.evidence.Add(new MessageEvidence { id = "c2", title = "Caller", whyItMatters = "Banks do not call for codes.", supportsVerdict = true });
        m.evidence.Add(new MessageEvidence { id = "c3", title = "Colour", whyItMatters = "Proves nothing.", supportsVerdict = false });
        m.inspectables = new List<MessageInspectable>
        {
            new MessageInspectable { id = "i1", match = "code is 4821", clueId = "c1" },
            new MessageInspectable { id = "i2", match = "Read it to the caller", clueId = "c2" },
        };
        var eval = new InvestigationSession.Result();
        eval.found.Add(m.evidence[0]);
        eval.missed.Add(m.evidence[1]);

        var clues = WrongAnswerConsequences.Clues(m, eval);
        Assert.AreEqual(2, clues.Count, "only clues that support the answer");
        Assert.AreEqual("THE CLUE YOU MISSED", clues[0].label);
        CollectionAssert.AreEqual(new[] { "Read it to the caller" }, clues[0].words);
        Assert.AreEqual("A CLUE YOU FOUND", clues[1].label);
    }

    [Test]
    public void TappingTheClue_ShowsTheNextOne()
    {
        var m = Choice();
        m.evidence.Add(new MessageEvidence { id = "c2", title = "Caller", whyItMatters = "Banks do not call for codes.", supportsVerdict = true });
        card.ShowMistake(Wrong(m), null, null, false, null, () => { });
        StringAssert.Contains("A code is a key.", ShownText());
        card.Scene.Debrief.ClueButton.onClick.Invoke();
        StringAssert.Contains("Banks do not call for codes.", ShownText());
        StringAssert.DoesNotContain("A code is a key.", ShownText());
    }

    [Test]
    public void SecondTry_ReportsOnce_AndPraisesOnlyARightAnswer()
    {
        var m = Choice("q2");
        m.choices = null;
        var r = new ScoringSystem.AnswerResult { message = m, chosen = MessageVerdict.Scam, isCorrect = true, recovery = true };
        int continued = 0;
        Assert.IsTrue(card.ShowRecheckResult(r, null, null, () => continued++));
        StringAssert.Contains("CASE RECOVERED", ShownText());
        StringAssert.DoesNotContain("You chose", ShownText());
        Assert.IsFalse(card.ShowRecheckResult(r, null, null, () => continued++), "the same second try reported twice");
        Continue().onClick.Invoke();
        Assert.AreEqual(1, continued);
        Assert.IsFalse(card.OnScreen);
    }

    /// <summary>The event's sounds are made in code: each must be heard, must not distort, stay short and end without a click.</summary>
    [Test]
    public void EverySoundOfTheEvent_IsClean([Values(
        FurnitureSounds.Kind.Impact, FurnitureSounds.Kind.SignalTear, FurnitureSounds.Kind.DataBreak, FurnitureSounds.Kind.PaperTear,
        FurnitureSounds.Kind.Tape, FurnitureSounds.Kind.Marker, FurnitureSounds.Kind.StringTaut, FurnitureSounds.Kind.Whoosh,
        FurnitureSounds.Kind.Resolve, FurnitureSounds.Kind.Pop)] FurnitureSounds.Kind kind)
    {
        var clip = FurnitureSounds.Clip(kind);
        var data = new float[clip.samples * clip.channels];
        clip.GetData(data, 0);
        float peak = data.Max(Mathf.Abs), start = Mathf.Abs(data[0]), end = data.Skip(data.Length - 40).Max(Mathf.Abs);
        Assert.That(data.Any(float.IsNaN), Is.False);
        Assert.That(peak, Is.InRange(0.08f, 1f), "peak");
        Assert.That(clip.length, Is.InRange(0.03f, 2.5f), "length");
        Assert.That(start, Is.LessThan(0.2f), "start");
        Assert.That(end, Is.LessThan(0.05f), "end");
        Assert.That(data.Count(v => Mathf.Abs(v) >= 0.999f), Is.LessThan(10), "clipped samples");
    }
}
