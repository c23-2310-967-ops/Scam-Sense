using System;

/// <summary>
/// Anything that can show one message and collect the answer: the phone pop-up (MessagePopupUI)
/// or a computer screen (ComputerTerminal). QuizManager owns the timer and scoring; presenters only display.
/// </summary>
public interface IMessagePresenter
{
    event Action<MessageVerdict> AnswerChosen;
    event Action ContinueClicked;

    void ShowMessage(ScamMessage msg);
    /// <summary>
    /// Response timer: <paramref name="seconds"/> spent reading so far, the message's reading allowance
    /// (0 = this level has no time pressure: show time spent, no countdown) and what a correct answer earns now.
    /// </summary>
    void SetTimer(float seconds, float allowance, int pointsIfCorrect);
    void ShowFeedback(ScoringSystem.AnswerResult result, int score, int maxScore, int reviewed, int total);

    /// <summary>The player has finished with this message (feedback closed).</summary>
    void Hide();
}

/// <summary>
/// Optional: a presenter that needs a moment before the message is readable (e.g. the phone being
/// pulled out of a pocket). QuizManager only counts response time while <see cref="TimerRunning"/> is true.
/// </summary>
public interface IPresenterTiming
{
    bool TimerRunning { get; }
}

/// <summary>
/// Optional: a presenter that supports the follow-up re-check after a wrong answer (WrongAnswerConsequences).
/// The message is shown again with ShowMessage; the verdict buttons stay locked until the re-check tasks are done,
/// and <paramref name="status"/> replaces the response timer (re-checks are not timed).
/// </summary>
public interface IRecheckPresenter
{
    void SetRecheck(bool answersEnabled, string status);
}

/// <summary>
/// Optional: a presenter that can show a choice question (ScamMessage.HasChoices). It shows the choices in the order
/// QuizManager gives it (shuffled per attempt) and reports the picked choice by its ORIGINAL index, so the answer
/// check never depends on the order on screen.
/// </summary>
public interface IChoicePresenter
{
    event Action<int> ChoiceChosen;
}

/// <summary>What the Level 1 guide (TutorialCoach) points at on a presenter.</summary>
public enum TutorialFocus { Message, Hint, Answers, Feedback }

/// <summary>Optional: screen areas (pixels) the tutorial guide can frame. False if that part isn't showing.</summary>
public interface ITutorialTargets
{
    bool TryGetTutorialRect(TutorialFocus focus, out UnityEngine.Rect screenRect);
}

/// <summary>Where a question was judged. Each has its own wrong-answer event (MistakeScene).</summary>
public enum MistakeKind { Phone, Computer, CaseSheet }

/// <summary>Optional: a presenter whose own message takes part in the wrong-answer event.</summary>
public interface IMistakeStage
{
    MistakeKind Kind { get; }

    /// <summary>The part of the screen that shows the message (null = nothing on screen).</summary>
    UnityEngine.RectTransform Evidence { get; }

    /// <summary>The presenter's own feedback: hidden while the event is on screen, so only one explains the answer.</summary>
    UnityEngine.RectTransform FeedbackCard { get; }

    /// <summary>Called after ShowFeedback for a wrong answer: shows the message itself again, so its clues can be pointed out on it.</summary>
    void ShowEvidence();
}

/// <summary>
/// Optional: a screen area (pixels) where the investigation UI (hint and finding card) can sit
/// without covering the message or the answer buttons. Without it the UI docks on the right of the screen.
/// </summary>
public interface IInvestigationDock
{
    bool TryGetDockArea(out UnityEngine.Rect screenArea);

    /// <summary>A separate place (pixels) for the one-line hint. False = the hint sits at the top of the dock area.</summary>
    bool TryGetHintArea(out UnityEngine.Rect screenArea);
}

/// <summary>
/// A presenter that shows inspection results inside its own layout (the activity's evidence board) instead of the
/// floating finding card. Asked once per inspection; returning false falls back to the finding card.
/// </summary>
public interface IInvestigationInline
{
    bool ShowFinding(ScamMessage msg, MessageInspectable part, MessageEvidence clue, InvestigationSession.InspectOutcome outcome);
}
