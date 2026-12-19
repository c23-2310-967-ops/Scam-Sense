using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Level lifecycle: briefing -> free exploration while QuizManager delivers messages -> results.
/// At the end it works out stars (reward only) and room unlocking (score only), saves progress
/// with LocalDataManager, and handles Continue / Replay / Main Menu through the existing SceneLoader.
/// </summary>
public class GameManager : MonoBehaviour
{
    public struct LevelResult
    {
        public int levelNumber;
        public string levelName;
        public int score, maxScore, bestScore;
        public int correct, incorrect, totalMessages;
        public float totalAnswerTime, averageAnswerTime;
        public string learningSummary;
        public int stars;
        public int requiredScore;
        public bool metRequirement;
        public bool hasNextRoom;
        public bool nextRoomUnlocked;
        /// <summary>The next room is behind a locked door in this room: the results send the player to its key or the door.</summary>
        public bool hasExitDoor;
        /// <summary>This run earned the key to the next room (it was not owned before).</summary>
        public bool keyEarned;
        public string keyName;
        public bool nextSceneAvailable;
        public string performanceMessage;
        public string unlockMessage;
        public string[] lessons;
        /// <summary>Case evaluation: grade A-F, first-answer accuracy, mistakes recovered, hints, key clues found, penalties.</summary>
        public string caseGrade;
        public float accuracy;
        public int recovered, hintsUsed, evidenceFound, penaltyPoints, recoveryPoints, missedRisks, falseAlarms;
        /// <summary>"Cite your evidence": questions with a citation this run, and how many the player cited correctly.</summary>
        public int citePossible, cited;
        /// <summary>The Case Report that closed the room (not played = total 0).</summary>
        public CaseReportOutcome caseReport;
        /// <summary>Career XP, rank and achievements for this run (CareerSystem).</summary>
        public CareerSystem.CaseCareer career;
    }

    [Header("Level")]
    [SerializeField] private LevelDefinition level;

    [Header("References (auto-found on this object if empty)")]
    [SerializeField] private QuizManager quiz;
    [SerializeField] private ScoringSystem scoring;
    [SerializeField] private LevelHUD hud;
    [SerializeField] private BriefingUI briefing;
    [SerializeField] private ResultsUI results;

    [Header("Scenes")]
    [SerializeField] private string mainMenuScene = "Menu";

    [Header("Timing")]
    [Tooltip("Pause after the last feedback before the results appear.")]
    [SerializeField] private float resultsDelay = 0.6f;

    /// <summary>The level being played: a runtime copy of the asset with the question bank's content applied.</summary>
    public LevelDefinition Level { get { EnsureContent(); return level; } }
    /// <summary>Where this level's questions came from (question bank source or the asset's built-in fallback).</summary>
    public ResolvedLevel Content { get { EnsureContent(); return content; } }

    private bool finished, leaving;
    private ResolvedLevel content;

    /// <summary>Swaps the authored asset for its content-applied copy once, before anything reads it.</summary>
    void EnsureContent()
    {
        if (content != null || level == null) return;
        content = LevelContentResolver.Resolve(level);
        foreach (var issue in content.issues)
            if (issue.IsError) Debug.LogWarning("Level content: " + issue, this);
        if (content.level != null) level = content.level;
    }

    void Awake()
    {
        EnsureContent();
        if (quiz == null) quiz = GetComponent<QuizManager>();
        if (scoring == null) scoring = GetComponent<ScoringSystem>();
        if (hud == null) hud = GetComponent<LevelHUD>();
        if (briefing == null) briefing = GetComponent<BriefingUI>();
        if (results == null) results = GetComponent<ResultsUI>();
        SceneLoader.RegisterLevel(level);   // Replay shows this room on the loading screen even when started from the editor
    }

    void OnEnable()
    {
        if (quiz != null) quiz.Completed += OnLevelCompleted;
        if (results != null)
        {
            results.ContinueClicked += LeaveResults;
            results.ReplayClicked += ReplayLevel;
            results.MenuClicked += ReturnToMainMenu;
        }
    }

    void OnDisable()
    {
        if (quiz != null) quiz.Completed -= OnLevelCompleted;
        if (results != null)
        {
            results.ContinueClicked -= LeaveResults;
            results.ReplayClicked -= ReplayLevel;
            results.MenuClicked -= ReturnToMainMenu;
        }
    }

    void Start()
    {
        if (level == null || quiz == null || scoring == null)
        {
            Debug.LogError("GameManager: assign a LevelDefinition and make sure QuizManager and ScoringSystem exist.", this);
            enabled = false;
            return;
        }

        Time.timeScale = 1f;
        finished = leaving = false;

        // No valid question anywhere (bank and built-in fallback): stop safely instead of starting an empty room.
        if (!content.Playable)
        {
            InteractionGate.Acquire(this);
            MouseLook.SetCursorLocked(false);
            var errors = content.issues.FindAll(i => i.IsError).ConvertAll(i => i.ToString());
            string details = string.Join("\n", errors.GetRange(0, Mathf.Min(3, errors.Count)));
            ContentErrorScreen.Show(transform, level.displayName, details, ReturnToMainMenu);
            return;
        }
        ProgressController.EnterRoom(level);   // a room you are standing in is always unlocked
        exitDoor = RoomKeys.HasKey(level) && CanLoad(level.nextSceneName) ? FindFirstObjectByType<RoomExitDoor>() : null;
        if (exitDoor != null) exitDoor.Setup(level, ContinueToNextRoom);
        else InventoryStrip.SetRoomKey(null, false);
        scoring.Configure(level);   // this level's points, reading time and penalties
        scoring.ResetRun();

        int max = scoring.MaxScoreFor(level.MessageCount);
        if (hud != null)
        {
            hud.Setup(level);
            hud.SetProgress(0, level.MessageCount, 0, max);
        }

        if (briefing != null)
        {
            InteractionGate.Acquire(this);
            CutsceneDirector.Play(CutsceneTrigger.LevelIntro, level.levelId, () => briefing.Show(level, max, BeginLevel));
        }
        else CutsceneDirector.Play(CutsceneTrigger.LevelIntro, level.levelId, BeginLevel);
    }

    void OnDestroy() => InteractionGate.Release(this);

    void BeginLevel()
    {
        InteractionGate.Release(this);
        quiz.Begin(level);
    }

    void OnLevelCompleted()
    {
        if (finished) return;   // completion is handled once per run
        finished = true;
        if (PuzzleDirector.Current != null) PuzzleDirector.Current.EndRun();   // a replay investigates the room again
        StartCoroutine(ShowResultsAfterDelay());
    }

    IEnumerator ShowResultsAfterDelay()
    {
        yield return new WaitForSecondsRealtime(resultsDelay);
        LevelResult r = EvaluateAndSave();
        InteractionGate.Acquire(this);
        // Progress is saved by now, so quitting during the report or the film loses nothing.
        // 2026-12-16: the Case Report comes first (the player names the incident from the evidence); it adds career XP only.
        bool reportDone = false;
        var report = default(CaseReportOutcome);
        var asked = new System.Collections.Generic.HashSet<string>();
        foreach (var m in level.messages) if (m != null) asked.Add(m.id);
        var set = PuzzleDirector.Current != null ? PuzzleDirector.Current.Set : null;
        void Filed(CaseReportOutcome o) { report = o; reportDone = true; }
        // A room with an investigation station (Level 1's upstairs computer) has the report filed there: the player
        // walks to it, so the room stays playable meanwhile. Elsewhere the report opens right away.
        var station = FindFirstObjectByType<InvestigationStation>();
        // 2026-12-17: rooms with an investigation board have the report filed at the board (same walk-to-it flow).
        var board = station == null ? EvidenceBoard.Current : null;
        if ((station != null && station.RequestReport(set, asked, Filed)) || (board != null && board.RequestReport(set, asked, Filed)))
        {
            InteractionGate.Release(this);
            while (!reportDone) yield return null;
            InteractionGate.Acquire(this);
        }
        else if (CaseReportUI.Open(set, asked, Filed))
            while (!reportDone) yield return null;
        r.caseReport = report;
        RecordCareer(r);
        if (r.metRequirement) CutsceneDirector.Play(CutsceneTrigger.CaseClosed, level.levelId, () => ShowResults(r));
        else ShowResults(r);
    }

    CareerSystem.Snapshot careerBefore;
    RoomExitDoor exitDoor;   // the locked way to the next room (null in the last room)
    bool keyIsNew;           // this run earned the key (not owned before)

    /// <summary>7) Career: the one place case XP is awarded (improvement over this case's best run only).</summary>
    void RecordCareer(LevelResult r)
    {
        var finalTerminal = FindFirstObjectByType<FinalCaseTerminal>();
        var evidenceTracker = FindFirstObjectByType<EvidenceTracker>();
        r.career = CareerSystem.RecordCase(level, careerBefore, scoring, r.metRequirement,
                                           finalTerminal != null ? finalTerminal.RequiredEvidence : null, evidenceTracker, r.caseReport);
    }

    void ShowResults(LevelResult r)
    {
        if (results != null) results.Show(r);
        else Debug.Log($"Level complete: {r.score}/{r.maxScore}, {r.stars} stars. {r.unlockMessage}", this);
    }

    /// <summary>Works out stars and unlocking from the final score, then saves progress.</summary>
    LevelResult EvaluateAndSave()
    {
        // 1) Every message must have been answered before the level counts as finished.
        if (scoring.Results.Count < level.MessageCount)
            Debug.LogError($"GameManager: only {scoring.Results.Count}/{level.MessageCount} messages were answered.", this);

        // 2) Score -> 3) stars (reward only) -> 4) unlock check (score only). Stars never unlock anything.
        int score = scoring.TotalScore;
        int stars = ScoringSystem.StarsFor(score, level);
        bool met = ScoringSystem.MeetsUnlockScore(score, level.minScoreToUnlockNext);
        bool hasNext = !string.IsNullOrEmpty(level.nextLevelId);

        // 5) Completed (finished the level) is saved separately from 6) the next-room unlock - ProgressController
        // handles both, plus the run history for the cloud.
        careerBefore = CareerSystem.TakeSnapshot(level.levelId);
        // The run's per-question results go with it (class records: weak topics, hardest questions).
        var answers = RunRecord.FromAnswers(scoring.Results, scoring.WasRecovered, scoring.HintUsedFor);
        var saved = ProgressController.SaveRun(level, score, scoring.MaxScoreFor(level.MessageCount), stars, met,
                                               scoring.CorrectCount, scoring.TotalAnswerTime,
                                               answers, scoring.Results.Count >= level.MessageCount);

        var r = new LevelResult
        {
            levelNumber = level.levelNumber,
            levelName = level.displayName,
            score = score,
            maxScore = scoring.MaxScoreFor(level.MessageCount),
            bestScore = saved.progress.bestScore,
            correct = scoring.CorrectCount,
            incorrect = scoring.IncorrectCount,
            totalMessages = level.MessageCount,
            totalAnswerTime = scoring.TotalAnswerTime,
            averageAnswerTime = scoring.Results.Count > 0 ? scoring.TotalAnswerTime / scoring.Results.Count : 0f,
            learningSummary = level.learningSummary,
            stars = stars,
            requiredScore = level.minScoreToUnlockNext,
            metRequirement = met,
            hasNextRoom = hasNext,
            nextRoomUnlocked = saved.nextUnlocked,
            nextSceneAvailable = CanLoad(level.nextSceneName),
            lessons = level.lessons,
            caseGrade = scoring.CaseGrade(scoring.MaxScoreFor(level.MessageCount)),
            accuracy = scoring.Accuracy,
            recovered = scoring.RecoveredCount,
            hintsUsed = scoring.HintsUsed,
            penaltyPoints = scoring.PenaltyPoints,
            recoveryPoints = scoring.RecoveryPointsEarned,
            missedRisks = scoring.MissedRisks,
            falseAlarms = scoring.FalseAlarms
        };
        keyIsNew = saved.nextUnlocked && !saved.nextWasUnlocked;
        r.hasExitDoor = exitDoor != null;
        r.keyEarned = keyIsNew;
        r.keyName = RoomKeys.NameOf(level);
        // 7) Career XP is recorded after the Case Report (RecordCareer).
        var evidenceTracker = FindFirstObjectByType<EvidenceTracker>();
        r.evidenceFound = scoring.EvidenceFound + (evidenceTracker != null ? evidenceTracker.Count : 0);   // key clues + records opened
        r.citePossible = EvidenceCitations.Possible;
        r.cited = EvidenceCitations.Cited;
        r.performanceMessage = PerformanceMessage(r.correct, level.MessageCount, level);
        r.unlockMessage = UnlockMessage(r, saved.nextWasUnlocked);
        return r;
    }

    static string PerformanceMessage(int correct, int total, LevelDefinition lvl)
    {
        if (total > 0 && correct >= total)
            return Or(lvl.performanceHigh, "Excellent! You identified every message correctly.");
        if (total > 0 && correct >= Mathf.CeilToInt(total * 0.6f))
            return Or(lvl.performanceModerate, "Good work! Review the warning signs to improve your judgment.");
        return Or(lvl.performanceLow, "Keep learning. Look carefully at the sender, message context, urgency, and links.");
    }

    static string Or(string preferred, string fallback) => string.IsNullOrEmpty(preferred) ? fallback : preferred;

    static string UnlockMessage(LevelResult r, bool wasUnlockedBefore)
    {
        if (!r.hasNextRoom)
            return r.metRequirement ? "This was the final case. Well done, investigator!"
                                    : $"You scored {r.score} points this run. The final case needs {r.requiredScore}.";

        if (r.metRequirement)
        {
            // Unlocking depends on the score only; stars are a separate reward.
            string msg = $"<b>Room unlocked!</b> You scored {r.score} points, meeting the required score of {r.requiredScore}.";
            if (r.hasExitDoor)
                return msg + (r.keyEarned ? $" You earned the <b>{r.keyName}</b>." : $" You already have the <b>{r.keyName}</b>.");
            return msg + (r.nextSceneAvailable
                ? " Continue to the next case."
                : " The next case isn't in this build yet - your unlock has been saved.");
        }

        if (wasUnlockedBefore)
            return $"You scored {r.score} points this run ({r.requiredScore} needed). " +
                   "The next room stays unlocked from an earlier run.";

        return $"<b>Room locked.</b> You scored {r.score} points, but you need {r.requiredScore} points " +
               "to unlock the next room. Replay this case to improve your score.";
    }

    // ---------- Navigation ----------

    public void ReplayLevel() => Load(SceneManager.GetActiveScene().name);

    public void ReturnToMainMenu() => Load(mainMenuScene);

    /// <summary>
    /// Leaving the results after a solved case: back into the room, where the key waits (or, on a replay, straight to
    /// the exit door). The unlock is already saved, so quitting here loses nothing.
    /// </summary>
    void LeaveResults()
    {
        if (level == null || !ProgressController.IsUnlocked(level.nextLevelId)) return;
        if (exitDoor == null || results == null) { ContinueToNextRoom(); return; }
        results.Hide();
        InteractionGate.Release(this);
        exitDoor.CaseFinished(keyIsNew);
    }

    public void ContinueToNextRoom()
    {
        if (level == null || !ProgressController.IsUnlocked(level.nextLevelId)) return;
        if (!CanLoad(level.nextSceneName))
        {
            Debug.LogWarning($"GameManager: next scene '{level.nextSceneName}' is not in the Build Profile scene list.", this);
            return;
        }
        Load(level.nextSceneName);
    }

    void Load(string sceneName)
    {
        if (leaving) return;
        if (!CanLoad(sceneName))
        {
            Debug.LogError($"GameManager: scene '{sceneName}' is not in the Build Profile scene list.", this);
            return;
        }
        leaving = true;
        Time.timeScale = 1f;
        InteractionGate.ResetAll();
        MouseLook.SetCursorLocked(false);   // menu needs a visible cursor; the game scene re-locks it

        if (SceneLoader.Instance != null) SceneLoader.LoadScene(sceneName);
        else SceneManager.LoadScene(sceneName);
    }

    static bool CanLoad(string sceneName) =>
        !string.IsNullOrEmpty(sceneName) && Application.CanStreamedLevelBeLoaded(sceneName);
}
