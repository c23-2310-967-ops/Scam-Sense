#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

/// <summary>
/// Development-only check of the phone version. Plays the whole game by itself with simulated finger touches and saves
/// a screenshot of every screen plus a log (tour.txt) of what worked. Compiled out of release builds.
/// Run by Tools > Scam Sense > Android > Build Touch Test (a separate "Scam Sense Tour" program, so real saves are
/// never touched): ScamSenseTour.exe -touch -tour C:\folder [-tourlevel 2] [-tourkeep] [-tourkeys | -tourfurniture | -tourfit | -tourwrong [-tourquestions 3] [-tourask B13] [-tourstill] [-tourmute]]
/// </summary>
public class TouchTour : MonoBehaviour
{
    public const string TestProduct = "Scam Sense Tour";
    static string folder;

    Touchscreen screen;
    int shot, errors, taps;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Create()
    {
        var args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-tour");
        if (i < 0 || i + 1 >= args.Length || Application.productName != TestProduct) return;
        folder = args[i + 1];
        Directory.CreateDirectory(folder);
        if (!args.Contains("-tourkeep")) PlayerPrefs.DeleteAll();   // a fresh player, unless testing a restart; this is the test program's own storage, never the real game's
        var go = new GameObject("TouchTour");
        DontDestroyOnLoad(go);
        go.AddComponent<TouchTour>();
    }

    void Log(string s)
    {
        File.AppendAllText(Path.Combine(folder, "tour.txt"), $"{Time.realtimeSinceStartup,7:0.0}  {s}\n");
        Debug.Log("[TOUR] " + s);
    }

    void OnLog(string message, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors++;
        File.AppendAllText(Path.Combine(folder, "tour.txt"), $"         {type}: {message}\n{stack}\n");
    }

    IEnumerator Start()
    {
        Application.logMessageReceived += OnLog;
        Application.runInBackground = true;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        // Like a phone: no mouse and no keyboard but the game's own (also keeps out whoever is using this PC meanwhile).
        foreach (var d in InputSystem.devices.Where(d => (d is Mouse || d is Keyboard || d is Pen) && d.name != "ScamSenseTouchKeys").ToList()) InputSystem.RemoveDevice(d);
        screen = InputSystem.AddDevice<Touchscreen>();
        yield return new WaitForSecondsRealtime(5f);
        Log($"Screen {Screen.width}x{Screen.height}, touch {TouchMode.On}");

        var args = Environment.GetCommandLineArgs();
        int only = Array.IndexOf(args, "-tourlevel");
        int level = only >= 0 ? int.Parse(args[only + 1]) : 0;
        bool only2 = !args.Contains("-touronward");
        var menu = FindFirstObjectByType<MainMenuUI>();
        var scenes = menu.Catalog.levels.Select(l => l.sceneName).ToList();
        if (args.Contains("-tourkeys")) { yield return KeysTour(scenes); yield break; }
        if (WrongOnly && !TouchMode.On) pcKeys = InputSystem.AddDevice<Keyboard>("TourKeys");   // the PC layout: Space skips the films
        if (args.Contains("-tourfurniture")) { yield return FurnitureTour(scenes, level); yield break; }
        if (level == 0) yield return TourMenu();

        for (int n = 0; n < scenes.Count; n++)
        {
            if (level > 0 && (n < level - 1 || (only2 && n > level - 1))) continue;
            int ask = Array.IndexOf(args, "-tourask");
            if (ask >= 0) AskOnly(args[ask + 1]);
            SceneLoader.LoadScene(scenes[n]);
            yield return new WaitForSecondsRealtime(1f);
            // Said every time: the program remembers the level of its last run. 0 = reduced effects.
            QualitySettings.SetQualityLevel(args.Contains("-tourstill") ? 0 : TouchMode.On ? AndroidQuality : QualitySettings.names.Length - 1, true);
            if (args.Contains("-tourfit")) { yield return FitCheck(); break; }
            yield return PlayLevel(n + 1);
        }
        Log($"DONE  errors={errors} taps={taps}");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    // ---------- Menu ----------

    IEnumerator TourMenu()
    {
        yield return Shot("menu");
        yield return TapLabel("PLAY");
        yield return new WaitForSecondsRealtime(1f);
        yield return Shot("account");
        FindFirstObjectByType<AccountUI>().PlayOffline();
        yield return new WaitForSecondsRealtime(1.5f);
        while (SceneLoader.Busy || SceneManager.GetActiveScene().name != "Menu")
        {
            // PLAY went straight on to Level 1, as it should: come back for the rest of the menu.
            yield return new WaitForSecondsRealtime(1f);
            if (SceneLoader.Busy) continue;
            Log("PLAY opened " + SceneManager.GetActiveScene().name);
            SceneLoader.LoadScene("Menu");
            yield return new WaitForSecondsRealtime(4f);
        }
        yield return new WaitForSecondsRealtime(3f);
        var menu = FindFirstObjectByType<MainMenuUI>();
        var tried = new HashSet<string>();
        foreach (var label in ButtonLabels().ToList())
        {
            string l = label.ToUpperInvariant();
            if (l.Contains("PLAY") || l.Contains("QUIT") || l.Contains("EXIT") || l.Contains("SYNC") || l.Contains("ONLINE") || l.Contains("SIGN") || !tried.Add(l)) continue;
            if (Find(label) == null) continue;
            yield return TapLabel(label);
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("menu_" + label);
            menu.ClosePanel();
            if (ClassroomUI.IsOpen) yield return TapFirst("CLOSE", "BACK", "×", "MAIN MENU");
            if (AccountUI.IsBlocking) FindFirstObjectByType<AccountUI>().Back();
            yield return new WaitForSecondsRealtime(0.8f);
        }
        foreach (var id in new[] { "settings", "quit", "resetprogress" })
        {
            menu.OpenPanel(id);
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("panel_" + id);
            menu.ClosePanel();
            yield return new WaitForSecondsRealtime(0.6f);
        }
    }

    // ---------- A level, from the opening film to the results ----------

    static readonly string[] Go =
    {
        "LET'S START", "GOT IT", "START", "BEGIN", "Finish case", "Back to desktop", "Back to inbox",
        "SKIP HINT", "SKIP FOLLOW-UP", "CONTINUE", "Continue", "NEXT", "SKIP CLUES", "CLOSE", "SEE RESULTS",
    };

    IEnumerator PlayLevel(int number)
    {
        string p = "L" + number + "_";
        float start = Time.realtimeSinceStartup;
        bool checkedControls = false, tried = false;
        int refused = 0;
        var seen = new HashSet<string>();
        int answered = 0;
        string lastQuestion = null;
        while (Time.realtimeSinceStartup - start < 420f)
        {
            yield return new WaitForSecondsRealtime(0.45f);
            if (SceneLoader.Busy) { if (seen.Add("loading")) yield return Shot(p + "loading"); continue; }

            if (CaseReportUI.IsOpen)
            {
                // The Case Report: one screenshot per screen, one step answered wrong to show that feedback too.
                string state = CaseReportUI.DevState;
                if (!seen.Add("report_" + state)) { if (++refused > 15) { Log(p + "REPORT STUCK at " + state); yield return Shot(p + "REPORT_STUCK"); yield break; } }
                yield return new WaitForSecondsRealtime(0.8f);
                yield return Shot(p + "report_" + state);
                if (state.StartsWith("step") && !state.EndsWith("_checked"))
                {
                    CaseReportUI.DevAnswer(state != "step2");
                    yield return new WaitForSecondsRealtime(0.5f);
                    yield return Shot(p + "report_" + state + "_answered");
                }
                string[] labels = { "CHECK", "NEXT", "FILE REPORT", "CONTINUE" };
                var b = labels.Select(Find).FirstOrDefault(x => x != null);
                if (b != null) yield return TapButton(b, Label(b));
                else Log(p + "report: no CHECK/NEXT button; visible: " + string.Join(" | ", ButtonLabels()));
                if (state == "filed") Log(p + "case report filed");
                continue;
            }

            if (CutsceneDirector.IsPlaying)
            {
                yield return new WaitForSecondsRealtime(1.5f);
                if (pcKeys != null) { yield return Press(Key.Space, 3f); continue; }
                yield return Shot(p + "film");
                yield return Hold(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 3f);
                Log(p + "film " + (CutsceneDirector.IsPlaying ? "is STILL PLAYING after holding the screen" : "skipped by holding the screen"));
                continue;
            }

            if (Find("REPLAY LEVEL") != null)
            {
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Shot(p + "results");
                Log($"{p} FINISHED in {Time.realtimeSinceStartup - start:0} s, {answered} answers, onward button: {new[] { "NEXT ROOM", "GET YOUR KEY", "GO TO THE DOOR" }.FirstOrDefault(x => Find(x) != null) ?? "none"}");
                if (!WrongOnly) yield return KeyAndDoor(p);
                yield break;
            }

            var quiz = FindFirstObjectByType<QuizManager>();
            if (quiz == null) continue;

            // The report waits at an investigation station (Level 1's upstairs computer). The tour can't climb stairs,
            // so it uses the station directly, as walking up and pressing E would.
            var station = InvestigationStation.DevWaiting();
            if (station != null && !InteractionGate.UIOpen && Go.Select(Find).All(x => x == null))
            {
                Log(p + "using the investigation station to file the report");
                station.Use();
                yield return new WaitForSecondsRealtime(1.2f);
                yield return Shot(p + "station");
                continue;
            }

            // Rooms 2-5 file the report at the investigation board: stand up, walk over and tap its prompt.
            var board = EvidenceBoard.Current;
            if (board != null && board.ReportPending && !InteractionGate.UIOpen && Go.Select(Find).All(x => x == null))
            {
                yield return StandUp(p);
                Log(p + "filing the report at the investigation board");
                yield return StandAndTap(p, board.GetComponentInChildren<Collider>().bounds.center, "board");
                if (!CaseReportUI.IsOpen && board.ReportPending) { Log(p + "BOARD TAP DID NOT OPEN THE REPORT; using it directly"); board.Use(); yield return new WaitForSecondsRealtime(1f); }
                continue;
            }

            if (quiz.IsAnswering)
            {
                var m = quiz.OpenMessage;
                yield return new WaitForSecondsRealtime(1.6f);
                if (lastQuestion != m.id)
                {
                    lastQuestion = m.id;
                    tried = false;
                    answered++;
                    yield return Shot($"{p}q{answered}_{quiz.OpenPresenter.GetType().Name}");
                    Log($"{p}question {m.id} opened on {quiz.OpenPresenter.GetType().Name}");
                    yield return TapLink(p);
                    yield return Shot($"{p}q{answered}_clue");
                }
                if (Find("SKIP CLUES") != null) { yield return TapLabel("SKIP CLUES"); continue; }
                bool wrong = (answered % 4 == 2 || WrongOnly) && !tried;   // some wrong answers, to see the wrong-answer card
                tried = true;
                string want = m.HasChoices ? UIKit.StripRichText(m.ChoiceText(wrong ? (m.correctChoice + 1) % m.choices.Length : m.correctChoice))
                                           : UIKit.VerdictWord(wrong ? (m.correctVerdict == MessageVerdict.Scam ? MessageVerdict.Legitimate : MessageVerdict.Scam) : m.correctVerdict);
                var b = Find(want);
                if (b != null)
                {
                    yield return TapButton(b, want);
                    if (wrong && WrongOnly)
                    {
                        yield return WrongAnswerFrames($"{p}q{answered}");
                        if (answered >= MaxQuestions) yield break;
                    }
                    yield return new WaitForSecondsRealtime(1.8f);
                    Log($"{p}answered {m.id} ({(wrong ? "wrong" : "right")}): {(quiz.IsAnswering ? "NOT ACCEPTED" : "accepted")}");
                    yield return Shot($"{p}q{answered}_feedback");
                    continue;
                }
                var next = Go.Select(Find).FirstOrDefault(x => x != null);
                if (next != null) yield return TapButton(next, Label(next));
                else if (++refused == 1) { Log(p + "answer button '" + want + "' not tappable; visible: " + string.Join(" | ", ButtonLabels())); yield return Shot(p + "REFUSED"); }
                else if (refused > 15) { Log(p + "STUCK"); yield return Shot(p + "STUCK"); yield break; }
                continue;
            }

            var any = Go.Select(Find).FirstOrDefault(x => x != null);
            if (any != null)
            {
                string text = Label(any);
                if (seen.Add("btn" + text + (quiz.OpenMessage != null ? quiz.OpenMessage.id : ""))) yield return Shot(p + "button_" + text);
                yield return TapButton(any, text);
                continue;
            }

            if ((quiz.PendingMessage == null || !quiz.OpensOnComputer(quiz.PendingMessage)) && Find("Exit computer") != null) { yield return TapLabel("Exit computer"); continue; }
            if (InteractionGate.UIOpen) continue;
            if (!checkedControls)
            {
                checkedControls = true;
                if (WrongOnly) continue;
                yield return LockedDoor(p);
                yield return CheckControls(p);
                continue;
            }

            if (quiz.PendingMessage != null)
            {
                yield return OpenMessage(p, quiz);
                continue;
            }

            // Nothing to do: move the room's investigation on, as the hint button's "skip this step" does.
            var puzzles = PuzzleDirector.Current;
            if (puzzles != null && puzzles.Engine != null)
            {
                var o = puzzles.Engine.CurrentObjective();
                var focus = o != null ? puzzles.Engine.NextFocus(o) : null;
                // A step done on an opened device (the sign-in log on a computer, the board's links) has no furniture of its own.
                PuzzleElement hosted = null;
                if (o != null && focus == null) foreach (var id in o.focusElements) if (puzzles.HostedTask(id, out hosted)) break;
                if (hosted != null)
                {
                    Log(p + "skipping the hosted step " + hosted.id);
                    if (hosted.noSkip) puzzles.Engine.Skip(hosted.id); else puzzles.SkipStep(hosted.id);
                    yield return new WaitForSecondsRealtime(0.6f);
                    continue;
                }
                if (focus != null) { puzzles.SkipStep(focus.id); yield return new WaitForSecondsRealtime(0.6f); continue; }
                if (seen.Add("stuck" + (o != null ? o.id : "none"))) Log(p + "nothing to skip; objective " + (o != null ? o.id : "none"));
            }
            // Still nothing: tap whatever prompt is showing (the prompt is the touch screen's USE).
            var pill = GameObject.Find("Prompt Pill");
            if (pill != null && pill.activeInHierarchy && seen.Add("pill" + Time.frameCount / 600))
            {
                Log(p + "tapping the prompt: " + string.Join(" ", pill.GetComponentsInChildren<TMP_Text>().Select(x => x.text)));
                if (Point((RectTransform)pill.transform, out var at) && EventSystem.current != null)
                {
                    var hits = new List<RaycastResult>();
                    EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = at }, hits);
                    Log(p + "under the finger at " + at + ": " + string.Join(" > ", hits.Select(h => h.gameObject.name)));
                }
                yield return TapNamed("Prompt Pill");
                yield return new WaitForSecondsRealtime(1f);
                Log(p + "after the tap: seated " + SittableChair.PlayerSeated + ", window open " + InteractionGate.UIOpen);
            }
        }
        yield return Shot(p + "TIMEOUT");
        Log(p + " TIMED OUT; visible buttons: " + string.Join(" | ", ButtonLabels()));
    }

    // ---------- Wrong answers (-tourwrong): every first answer is wrong, with frames of the event arriving and leaving.
    // Skips the walking and door checks. Without -touch it shows the PC layout. -tourquestions N: stop after N of them;
    // -tourstill: reduced effects; -tourmute: no sound. ----------

    /// <summary>What an Android phone starts with (Project Settings > Quality).</summary>
    const int AndroidQuality = 2;
    static bool WrongOnly => Environment.GetCommandLineArgs().Contains("-tourwrong");
    static readonly bool Muted = Environment.GetCommandLineArgs().Contains("-tourmute");

    static int MaxQuestions
    {
        get
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-tourquestions");
            return i >= 0 && i + 1 < args.Length ? int.Parse(args[i + 1]) : int.MaxValue;
        }
    }

    /// <summary>-tourask B13: the room asks only this question, after the tutorial's guided one (in memory only).</summary>
    static void AskOnly(string id)
    {
        var bank = QuestionBankRepository.Current;
        var wanted = bank.data.questions.First(q => q.questionId == id);
        string guided = bank.Level(wanted.levelId).firstQuestion;
        foreach (var q in bank.data.questions) if (q != wanted && q.levelId == wanted.levelId && q.questionId != guided) q.isActive = false;
    }

    void LateUpdate() { if (Muted) AudioListener.volume = 0f; }

    IEnumerator WrongAnswerFrames(string p)
    {
        var quiz = FindFirstObjectByType<QuizManager>();
        var card = FindFirstObjectByType<WrongAnswerConsequences>();
        var scene = card.Scene;
        var m = quiz.OpenMessage;
        string kind = quiz.OpenPresenter is IMistakeStage stage ? stage.Kind.ToString() : "none";
        int recorded = quiz.Scoring.Results.Count, seen = mistakes.TryGetValue(kind, out int n) ? n : 0;
        mistakes[kind] = seen + 1;
        Camera cam = Camera.main;
        float view = cam.fieldOfView;

        // First of its kind: a frame every sixth of a second. Second: skipped with a tap or E. Later ones: three frames.
        float next = -1f;
        bool skipped = false;
        if (Environment.GetCommandLineArgs().Contains("-tourtime")) yield return FrameTimes(p, scene);
        while (scene.Playing)
        {
            if (seen == 1 && scene.Elapsed > 0.45f && !skipped)
            {
                skipped = true;
                yield return Shot(p + "_before_skip");
                if (TouchMode.On) yield return Touch(new Vector2(Screen.width * 0.72f, Screen.height * 0.12f)); else yield return Press(Key.E, 0.05f);
                yield return null;
                Log($"{p} skipped ahead: {!scene.Playing}; still open {card.IsShowing}");
                break;
            }
            if (scene.Elapsed >= next)
            {
                next = Mathf.Max(0f, scene.Elapsed) + (seen == 0 ? 0.16f : 0.9f);
                yield return Shot($"{p}_wrong_{scene.Elapsed * 1000f:0000}");
            }
            else yield return null;
        }
        yield return new WaitForSecondsRealtime(0.5f);
        Log($"{p} {kind} {m.id}: open {card.IsShowing}; answers recorded {recorded} -> {quiz.Scoring.Results.Count}; score {quiz.Scoring.TotalScore}; " +
            $"clues {WrongAnswerConsequences.Clues(m, null).Count}, pointed out in the message {scene.CluesMarked}");
        yield return Shot(p + "_wrong_done");
        Measure(p, scene);
        if (WrongAnswerConsequences.Clues(m, null).Count > 1)
        {
            yield return TapButton(scene.Debrief.ClueButton, "next clue");
            yield return new WaitForSecondsRealtime(0.8f);
            Log($"{p} second clue on show: {scene.Debrief.Selected == 1}");
            yield return Shot(p + "_clue2");
        }
        for (int i = 1; i <= scene.Debrief.PageCount; i++)
        {
            yield return TapButton(scene.Debrief.MoreButton, "more");
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot($"{p}_more{i}");
            Measure($"{p} page {scene.Debrief.Page}/{scene.Debrief.PageCount}", scene);
        }
        if (scene.Debrief.PageCount > 0)
        {
            yield return TapButton(scene.Debrief.MoreButton, "back");
            yield return new WaitForSecondsRealtime(0.6f);
            Log($"{p} back on the card: {scene.Debrief.Page == 0}");
        }

        bool offered = Label(scene.Debrief.PrimaryButton).Contains("TRY AGAIN"), secondChance = offered && !reviewed;
        var go = offered && !secondChance ? Find("SKIP") : scene.Debrief.PrimaryButton;
        yield return TapButton(go, Label(go));
        for (int i = 0; i < (seen == 0 ? 6 : 2); i++) { yield return Shot($"{p}_leave{i}"); yield return new WaitForSecondsRealtime(0.04f); }
        yield return new WaitForSecondsRealtime(0.7f);
        Log($"{p} closed: {!card.IsShowing}; off the screen: {!card.OnScreen}; field of view {view:0.0} -> {cam.fieldOfView:0.0}");
        if (!secondChance) yield break;

        // The second chance, once: check the listed details, answer right, and see the result.
        reviewed = true;
        yield return new WaitForSecondsRealtime(1.5f);
        foreach (var part in WrongAnswerConsequences.RecheckParts(m)) if (MessageInvestigation.Active != null) MessageInvestigation.Active.Inspect(part.id);
        yield return new WaitForSecondsRealtime(1f);
        yield return Shot(p + "_recheck");
        var verdict = Find(UIKit.VerdictWord(m.correctVerdict));
        if (verdict == null) { Log(p + " SECOND CHANCE: no verdict button; visible: " + string.Join(" | ", ButtonLabels())); yield break; }
        yield return TapButton(verdict, Label(verdict));
        yield return Shot(p + "_second_0");
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Shot(p + "_second_1");
        yield return new WaitForSecondsRealtime(2.5f);
        Log($"{p} second chance open: {card.IsShowing}; recovered {quiz.Scoring.WasRecovered(m.id)}; score {quiz.Scoring.TotalScore}");
        yield return Shot(p + "_second_done");
        yield return TapButton(scene.Debrief.PrimaryButton, "continue");
    }

    /// <summary>Stands in for a message that ends at a given part of the screen.</summary>
    class FakeStage : IMessagePresenter, IMistakeStage
    {
        public event Action<MessageVerdict> AnswerChosen { add { } remove { } }
        public event Action ContinueClicked { add { } remove { } }
        public void ShowMessage(ScamMessage msg) { }
        public void SetTimer(float seconds, float allowance, int pointsIfCorrect) { }
        public void ShowFeedback(ScoringSystem.AnswerResult result, int score, int maxScore, int reviewed, int total) { }
        public void Hide() { }
        public MistakeKind Kind { get; set; }
        public RectTransform Evidence { get; set; }
        public RectTransform FeedbackCard => null;
        public void ShowEvidence() { }
    }

    /// <summary>
    /// -tourfit: every question of the bank on the wrong-answer card, with its longest wrong answer, in a wide and in the
    /// narrowest place. Logs what does not fit on this screen, and the smallest text and the longest first page.
    /// </summary>
    IEnumerator FitCheck()
    {
        WrongAnswerConsequences card = null;
        while (card == null || SceneLoader.Busy) { yield return null; card = FindFirstObjectByType<WrongAnswerConsequences>(); }
        yield return null;
        var canvas = new GameObject("Fit").AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var wide = UIKit.Rect("Wide", canvas.transform);
        wide.anchorMin = new Vector2(0.05f, 0.1f); wide.anchorMax = new Vector2(0.4f, 0.9f); wide.sizeDelta = Vector2.zero;
        var narrow = UIKit.Rect("Narrow", canvas.transform);
        narrow.anchorMin = new Vector2(0.05f, 0.1f); narrow.anchorMax = new Vector2(0.75f, 0.9f); narrow.sizeDelta = Vector2.zero;
        Canvas.ForceUpdateCanvases();
        var stages = new[]
        {
            ("phone wide", MistakeKind.Phone, wide), ("phone narrow", MistakeKind.Phone, narrow), ("computer", MistakeKind.Computer, null),
            ("sheet wide", MistakeKind.CaseSheet, wide), ("sheet narrow", MistakeKind.CaseSheet, narrow),
        };
        var c = new Vector3[4];
        int bad = 0;
        foreach (var (name, kind, evidence) in stages)
        {
            float small = 99f, tall = 0f; int most = 0, pages = 0, shrunk = 0, count = 0; string smallId = "", tallId = "", mostId = "";
            float full = 0f;
            foreach (var q in QuestionBankRepository.Current.data.questions)
            {
                var m = QuestionMapper.ToMessage(q, false);
                m.id = q.questionId + " " + name;
                int wrong = -1;
                if (m.HasChoices) for (int i = 0; i < m.choices.Length; i++) if (i != m.correctChoice && (wrong < 0 || m.ChoiceText(i).Length > m.ChoiceText(wrong).Length)) wrong = i;
                var r = new ScoringSystem.AnswerResult { message = m, chosenChoice = wrong, penalty = 10,
                                                         chosen = m.correctVerdict == MessageVerdict.Scam ? MessageVerdict.Legitimate : MessageVerdict.Scam };
                card.ShowMistake(r, new FakeStage { Kind = kind, Evidence = evidence }, null, !m.HasChoices, null, () => { });
                card.Scene.Finish();
                var d = card.Scene.Debrief;
                int words = 0;
                do
                {
                    Canvas.ForceUpdateCanvases();
                    if (d.Page == 0) words = d.Column.GetComponentsInChildren<TMP_Text>().Where(t => t.GetComponentInParent<Button>() != d.PrimaryButton && t.GetComponentInParent<Button>() != d.MoreButton)
                                                  .Sum(t => UIKit.StripRichText(t.text).Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Count(w => w.Any(char.IsLetterOrDigit)));
                    d.Column.GetWorldCorners(c);
                    float high = (c[2].y - c[0].y) / Screen.height;
                    if (high > tall) { tall = high; tallId = q.questionId; }
                    var cut = d.Column.GetComponentsInChildren<TMP_Text>().FirstOrDefault(t => t.preferredHeight > t.rectTransform.rect.height + 2f || (t.textWrappingMode == TextWrappingModes.NoWrap && !t.enableAutoSizing && t.preferredWidth > t.rectTransform.rect.width + 2f));
                    if (c[0].y < 0f || c[2].y > Screen.height || c[0].x < 0f || c[2].x > Screen.width || cut != null)
                    {
                        bad++;
                        Log($"FIT {name} {q.questionId} page {d.Page} DOES NOT FIT: {c[0].y:0}..{c[2].y:0} of {Screen.height}{(cut != null ? "; cut off: " + cut.name + " \"" + cut.text + "\"" : "")}");
                    }
                    if (d.PageCount == 0) break;
                    d.TurnPage();
                    d.StepTurn(9f);
                } while (d.Page > 0);
                pages = Mathf.Max(pages, d.PageCount);
                float body = 25f * d.Column.lossyScale.y * 400f / Screen.height;
                full = Mathf.Max(full, body);
                if (body < small) { small = body; smallId = q.questionId; }
                if (body < full - 0.1f) shrunk++;
                if (words > most) { most = words; mostId = q.questionId; }
                count++;
                card.Close();
                card.Scene.Stop();
                yield return null;
            }
            Log($"FIT {name} {Screen.width}x{Screen.height}: {count} questions; body text {full:0.0} dp, {shrunk} smaller, down to {small:0.0} ({smallId}); tallest {tall:P0} ({tallId}); most words {most} ({mostId}); up to {pages} pages behind MORE");
        }
        Log($"FIT all: {bad} pages do not fit");
        Destroy(canvas.gameObject);
    }

    /// <summary>
    /// How much the debrief asks of a small screen: its share of the screen, words, text and button sizes. The sizes are in dp
    /// (Android's unit; the short side of a phone is about 400 dp): text should have 12 or more, a button 48.
    /// </summary>
    void Measure(string p, MistakeScene scene)
    {
        var column = scene.Debrief.Column;
        var canvas = column.GetComponentInParent<Canvas>();
        float unit = canvas.scaleFactor, dp = 400f / Screen.height;
        var c = new Vector3[4];
        column.GetWorldCorners(c);
        var texts = column.GetComponentsInChildren<TMP_Text>().Where(t => t.text.Trim().Length > 0 && t.GetComponentInParent<Button>() == null).ToList();
        int words = texts.Sum(t => UIKit.StripRichText(t.text).Split(new[] { ' ', '\n' }, StringSplitOptions.RemoveEmptyEntries).Count(w => w.Any(char.IsLetterOrDigit)));
        string sizes = string.Join(", ", texts.GroupBy(t => Mathf.RoundToInt(t.fontSize * t.rectTransform.lossyScale.y * dp * 10f) / 10f).OrderBy(g => g.Key).Select(g => $"{g.Key:0.#} x{g.Count()}"));
        string buttons = string.Join(", ", column.GetComponentsInChildren<Button>().Select(b => { var r = (RectTransform)b.transform; return $"\"{Label(b)}\" {r.rect.width * r.lossyScale.x * dp:0} x {r.rect.height * r.lossyScale.y * dp:0}"; }));
        Log($"{p} MEASURE {Screen.width}x{Screen.height}: column {(c[2].x - c[0].x) / Screen.width:P0} wide, {(c[2].y - c[0].y) / Screen.height:P0} high; {texts.Count} texts, {words} words; text dp {sizes}; buttons dp {buttons}");
    }

    /// <summary>Frame times while the event arrives, next to the same screen afterwards when nothing moves. No pictures meanwhile.</summary>
    IEnumerator FrameTimes(string p, MistakeScene scene)
    {
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = -1;
        using var garbage = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
        List<float> busy = new List<float>(), calm = new List<float>();
        double bytes = 0, calmBytes = 0;
        yield return null;
        while (scene.Playing) { yield return null; busy.Add(Time.unscaledDeltaTime * 1000f); bytes += garbage.LastValue; }
        yield return new WaitForSecondsRealtime(0.5f);
        for (float end = Time.unscaledTime + 1.5f; Time.unscaledTime < end;) { yield return null; calm.Add(Time.unscaledDeltaTime * 1000f); calmBytes += garbage.LastValue; }
        string Line(List<float> f) { var s = f.OrderBy(x => x).ToList(); return $"middle {s[s.Count / 2]:0.00} ms, slow 5% {s[(int)(s.Count * 0.95f)]:0.00}, worst {s[s.Count - 1]:0.0}"; }
        Log($"{p} FRAMES arriving: {Line(busy)}, {bytes / busy.Count / 1024:0.0} KB garbage a frame | at rest: {Line(calm)}, {calmBytes / calm.Count / 1024:0.0} KB");
    }

    readonly Dictionary<string, int> mistakes = new Dictionary<string, int>();
    bool reviewed;

    // ---------- The key and the exit door ----------

    /// <summary>Before the case is solved: the door refuses, and the key is not in the room.</summary>
    IEnumerator LockedDoor(string p)
    {
        var exit = FindFirstObjectByType<RoomExitDoor>();
        if (exit == null) { Log(p + "no exit door (right for the last room only)"); yield break; }
        var motor = FindFirstObjectByType<PlayerMotor>();
        Vector3 home = motor.transform.position;
        Quaternion facing = motor.transform.rotation;
        Log($"{p}KEY CHECK key hidden before the case is solved: {!exit.pickup.model.gameObject.activeInHierarchy && !exit.pickup.CanFocus}");
        yield return StandAndTap(p, exit.GetComponent<Collider>().bounds.center, "locked_door");
        yield return Shot(p + "door_locked");
        Log($"{p}KEY CHECK door stays locked without the key: {exit.Current == RoomExitDoor.State.Locked && !exit.GetComponent<Door>().IsOpen}");
        Place(motor, home, facing);
        yield return new WaitForSecondsRealtime(0.4f);
    }

    /// <summary>After the results: take the key (first time) or go straight to the door (replay), open it and walk out.</summary>
    IEnumerator KeyAndDoor(string p)
    {
        var exit = FindFirstObjectByType<RoomExitDoor>();
        string button = Find("GET YOUR KEY") != null ? "GET YOUR KEY" : Find("GO TO THE DOOR") != null ? "GO TO THE DOOR" : null;
        if (exit == null || button == null) { Log($"{p}no key to take here (exit door {exit != null})"); yield break; }
        yield return TapLabel(button);
        yield return new WaitForSecondsRealtime(3f);
        yield return StandUp(p);
        yield return Shot(p + "key_waiting");
        Log($"{p}KEY CHECK {button}: door state {exit.Current}, window open {InteractionGate.UIOpen}");
        if (button == "GET YOUR KEY")
        {
            yield return StandAndTap(p, exit.GetComponent<Collider>().bounds.center, "door_before_key");
            Log($"{p}KEY CHECK door still locked until the key is picked up: {exit.Current == RoomExitDoor.State.KeyWaiting}");
            yield return StandAndTap(p, exit.pickup.transform.position, "key", 0.3f);
            yield return Shot(p + "key_in_view");
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Shot(p + "key_taken");
            Log($"{p}KEY CHECK key taken: {exit.pickup.IsTaken}; a second one is refused: {!exit.pickup.Reward("again", Color.white, null)}");
        }
        else Log($"{p}KEY CHECK no second key on a replay: {!exit.pickup.IsWaiting && !exit.pickup.IsTaken}");
        string from = SceneManager.GetActiveScene().name;
        yield return StandAndTap(p, exit.GetComponent<Collider>().bounds.center, "door", 0.6f);
        yield return Shot(p + "door_key_in_lock");
        yield return new WaitForSecondsRealtime(1.3f);
        yield return Shot(p + "door_swinging");
        yield return new WaitForSecondsRealtime(2.5f);
        yield return Shot(p + "door_open");
        Log($"{p}KEY CHECK door opened with the key: {exit.Current == RoomExitDoor.State.Open}");
        // Walk out on the stick, like a player: no teleport.
        var player = FindFirstObjectByType<PlayerMotor>().transform;
        Aim(player.position + Vector3.up + exit.threshold.forward * 4f);
        Vector2 stick = new Vector2(Screen.width * 0.12f, Screen.height * 0.24f);
        for (int i = 0; i < 6 && !SceneLoader.Busy; i++) yield return Drag(stick, stick + Vector2.up * Screen.height * 0.16f, 0.8f);
        Log($"{p}KEY CHECK walking out starts the next room: {SceneLoader.Busy}");
        for (float t = 0f; t < 25f && (SceneLoader.Busy || SceneManager.GetActiveScene().name == from); t += 0.5f) yield return new WaitForSecondsRealtime(0.5f);
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot(p + "next_room");
        Log($"{p}KEY CHECK arrived in {SceneManager.GetActiveScene().name}");
    }

    IEnumerator StandUp(string p)
    {
        if (!SittableChair.PlayerSeated) yield break;
        for (float t = 0f; t < 6f && GameObject.Find("STAND Touch") == null; t += 0.3f) yield return new WaitForSecondsRealtime(0.3f);   // the touch buttons return just after a window closes
        yield return TapNamed("STAND Touch");
        yield return new WaitForSecondsRealtime(1.5f);
        Log(p + "stood up: " + !SittableChair.PlayerSeated);
    }

    Keyboard pcKeys;

    IEnumerator Press(Key k, float seconds)
    {
        InputSystem.QueueStateEvent(pcKeys, new KeyboardState(k));
        yield return new WaitForSecondsRealtime(seconds);
        InputSystem.QueueStateEvent(pcKeys, new KeyboardState());
        yield return null;
    }

    /// <summary>PC controls: in Rooms 1-4, E on the locked door, E on the key, E to unlock, W to walk out.</summary>
    IEnumerator KeysTour(List<string> scenes)
    {
        pcKeys = InputSystem.AddDevice<Keyboard>("TourKeys");
        Log("PC controls, touch mode " + TouchMode.On);
        for (int n = 0; n < 4; n++)
        {
            string p = "K" + (n + 1) + "_";
            SceneLoader.LoadScene(scenes[n]);
            yield return new WaitForSecondsRealtime(1f);
            while (SceneLoader.Busy) yield return new WaitForSecondsRealtime(0.3f);
            float calm = 0f;
            for (float w = 0f; w < 90f && calm < 2f; w += 0.5f)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                var go = Go.Select(Find).FirstOrDefault(x => x != null);
                if (CutsceneDirector.IsPlaying) { calm = 0f; yield return Press(Key.Space, 2.5f); }
                else if (go != null) { calm = 0f; go.onClick.Invoke(); }
                else calm = InteractionGate.UIOpen ? 0f : calm + 0.5f;
            }
            var quiz = FindFirstObjectByType<QuizManager>();   // the case is skipped here, so no question may arrive and take E
            quiz.StopAllCoroutines();
            quiz.enabled = false;
            var exit = FindFirstObjectByType<RoomExitDoor>();
            Vector3 door = exit.GetComponent<Collider>().bounds.center;
            yield return StandAndTap(p, door, "locked_door");
            Log($"{p}KEY CHECK E on the door without the key keeps it locked: {exit.Current == RoomExitDoor.State.Locked}");
            LocalDataManager.Unlock("level_" + (n + 2));   // the case itself is played by the touch tour
            exit.CaseFinished(true);
            yield return new WaitForSecondsRealtime(3f);
            yield return StandAndTap(p, exit.pickup.transform.position, "key", 3f);
            Log($"{p}KEY CHECK E takes the key: {exit.pickup.IsTaken}");
            yield return StandAndTap(p, door, "door", 5f);
            Log($"{p}KEY CHECK E unlocks and opens the door: {exit.Current == RoomExitDoor.State.Open}");
            yield return Shot(p + "door_open");
            Aim(FindFirstObjectByType<PlayerMotor>().transform.position + Vector3.up + exit.threshold.forward * 4f);
            for (int i = 0; i < 6 && !SceneLoader.Busy; i++) yield return Press(Key.W, 0.8f);
            Log($"{p}KEY CHECK walking out with W starts the next room: {SceneLoader.Busy}");
            while (SceneLoader.Busy) yield return new WaitForSecondsRealtime(0.3f);
            Log($"{p}KEY CHECK arrived in {SceneManager.GetActiveScene().name}");
        }
        Log($"DONE  errors={errors}");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    // ---------- Furniture motion (-tourfurniture [-tourlevel N]) ----------

    /// <summary>
    /// Every moving furniture part in each room (or room N), in the real build: it isn't static-batched (which would
    /// freeze it on screen), it opens, it ignores presses while it moves, it closes back exactly to its rest pose,
    /// it survives quick repeated use and a locked rattle, and doors and small-prop nudges return to rest too.
    /// Calls the furniture directly (no puzzle rules), so the rooms' progress is untouched.
    /// </summary>
    IEnumerator FurnitureTour(List<string> scenes, int only)
    {
        int bad = 0;
        void Check(string p, string what, bool ok) { if (!ok) bad++; Log($"{p}FURNITURE {(ok ? "ok  " : "FAIL")} {what}"); }
        pcKeys = InputSystem.AddDevice<Keyboard>("TourKeys");   // only to hold Space through an opening film

        for (int n = 0; n < scenes.Count; n++)
        {
            if (only > 0 && n != only - 1) continue;
            string p = "F" + (n + 1) + "_";
            SceneLoader.LoadScene(scenes[n]);
            yield return new WaitForSecondsRealtime(1f);
            while (SceneLoader.Busy) yield return new WaitForSecondsRealtime(0.3f);
            float calm = 0f;
            for (float w = 0f; w < 90f && calm < 2f; w += 0.5f)
            {
                yield return new WaitForSecondsRealtime(0.5f);
                var go = Go.Select(Find).FirstOrDefault(x => x != null);
                if (CutsceneDirector.IsPlaying) { calm = 0f; yield return Press(Key.Space, 2.5f); }
                else if (go != null) { calm = 0f; go.onClick.Invoke(); }
                else calm = InteractionGate.UIOpen ? 0f : calm + 0.5f;
            }
            var quiz = FindFirstObjectByType<QuizManager>();   // no message may arrive and open a window over the furniture
            if (quiz != null) { quiz.StopAllCoroutines(); quiz.enabled = false; }

            foreach (var o in FindObjectsByType<Openable>(FindObjectsSortMode.None).OrderBy(x => x.name))
            {
                var part = o.part != null ? o.part : o.transform;
                var moving = new List<Transform> { part };
                moving.AddRange(o.extraParts.Where(e => e != null));
                var batched = moving.SelectMany(t => t.GetComponentsInChildren<Renderer>()).Where(r => r.isPartOfStaticBatch).Select(r => r.name).ToList();
                string id = o.name + " (" + o.motion + ")";
                Check(p, $"{id}: not static-batched {string.Join(",", batched)}", batched.Count == 0);
                if (o.IsOpen) { o.SetOpenInstant(false); yield return null; }

                var rest = moving.Select(t => (t.position, t.rotation)).ToList();
                var bounds = part.GetComponentInChildren<Renderer>()?.bounds ?? new Bounds(part.position, Vector3.one * 0.3f);
                if (StandNear(bounds.center + Vector3.up * 0.7f)) { yield return new WaitForSecondsRealtime(0.3f); Aim(bounds.center); }
                yield return new WaitForSecondsRealtime(0.4f);
                yield return Shot(p + o.name + "_closed");

                float started = Time.realtimeSinceStartup;
                bool opened = o.Open();
                bool refused = !o.Open() && !o.Close();
                yield return new WaitForSecondsRealtime(o.OpenSeconds * 0.45f);
                yield return Shot(p + o.name + "_opening");
                while (o.Busy && Time.realtimeSinceStartup - started < 5f) yield return null;
                float took = Time.realtimeSinceStartup - started;
                float moved = Vector3.Distance(rest[0].position, part.position) + Quaternion.Angle(rest[0].rotation, part.rotation) * 0.01f;
                var nowBounds = part.GetComponentInChildren<Renderer>()?.bounds ?? bounds;
                yield return Shot(p + o.name + "_open");
                Check(p, $"{id}: opens in {took:0.00}s (size {o.Size:0.00} m), moved {moved:0.000}, drawn bounds moved {Vector3.Distance(bounds.center, nowBounds.center):0.000}",
                      opened && o.CurrentState == Openable.State.Open && moved > 0.01f);
                Check(p, $"{id}: ignores presses while moving", refused);
                bool followed = true;
                for (int i = 1; i < moving.Count; i++)
                    followed &= Mathf.Abs(Vector3.Distance(moving[i].position, part.position) - Vector3.Distance(rest[i].position, rest[0].position)) < 0.002f;
                Check(p, $"{id}: {moving.Count - 1} extra part(s) move with it", followed);

                started = Time.realtimeSinceStartup;
                o.Close();
                while (o.Busy && Time.realtimeSinceStartup - started < 5f) yield return null;
                Check(p, $"{id}: closes in {Time.realtimeSinceStartup - started:0.00}s exactly to rest ({Drift(moving, rest)})", o.CurrentState == Openable.State.Closed && Drift(moving, rest) < 1e-3f);
                yield return Shot(p + o.name + "_closed_again");

                for (int i = 0; i < 3; i++)   // quick repeated use: open and close as soon as each motion allows
                {
                    while (!o.Open()) yield return null;
                    for (int f = 0; f < 3; f++) { o.Close(); yield return null; }   // pressed again mid-motion: ignored
                    while (!o.Close()) yield return null;
                }
                while (o.Busy) yield return null;
                o.Rattle();
                yield return new WaitForSecondsRealtime(0.5f);
                Check(p, $"{id}: rest after 3 quick open/close cycles and a locked rattle ({Drift(moving, rest)})", o.CurrentState == Openable.State.Closed && Drift(moving, rest) < 1e-3f);
            }

            foreach (var d in FindObjectsByType<Door>(FindObjectsSortMode.None).Where(d => d.GetComponent<RoomExitDoor>() == null))
            {
                var rest = new List<(Vector3, Quaternion)> { (d.transform.position, d.transform.rotation) };
                var list = new List<Transform> { d.transform };
                if (StandNear(d.GetComponentInChildren<Renderer>().bounds.center)) { yield return new WaitForSecondsRealtime(0.3f); Aim(d.GetComponentInChildren<Renderer>().bounds.center); }
                float started = Time.realtimeSinceStartup;
                d.Toggle();
                d.Toggle();   // ignored while it swings
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot(p + "door_" + d.transform.parent?.name + "_swinging");
                while (d.IsMoving) yield return null;
                Check(p, $"door {d.transform.parent?.name}: opens in {Time.realtimeSinceStartup - started:0.00}s", d.IsOpen);
                started = Time.realtimeSinceStartup;
                d.Toggle();
                while (d.IsMoving) yield return null;
                Check(p, $"door {d.transform.parent?.name}: closes in {Time.realtimeSinceStartup - started:0.00}s exactly to rest ({Drift(list, rest)})", !d.IsOpen && Drift(list, rest) < 1e-3f);
            }

            var nudge = typeof(PuzzleNode).GetMethod("Nudge", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            int nudged = 0;
            foreach (var node in FindObjectsByType<PuzzleNode>(FindObjectsSortMode.None).Where(x => x.Openable == null && x.screen == null))
            {
                var t = node.HighlightRoot;
                var rest = new List<(Vector3, Quaternion)> { (t.position, t.rotation) };
                var list = new List<Transform> { t };
                nudge?.Invoke(node, null);
                yield return new WaitForSecondsRealtime(0.12f);
                bool moved = Drift(list, rest) > 1e-4f;
                if (moved) { nudged++; yield return Shot(p + "nudge_" + node.nodeId); }
                yield return new WaitForSecondsRealtime(0.4f);
                Check(p, $"nudge {node.nodeId}: {(moved ? "moved" : "skipped (large, static or no renderer)")}, back at rest ({Drift(list, rest)})", Drift(list, rest) < 1e-4f);
            }
            Log($"{p}FURNITURE {nudged} small prop(s) nudge when searched");
        }
        Log($"DONE  furniture failures={bad} errors={errors}");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    static float Drift(List<Transform> parts, List<(Vector3 position, Quaternion rotation)> rest)
    {
        float worst = 0f;
        for (int i = 0; i < parts.Count; i++)
            worst = Mathf.Max(worst, Vector3.Distance(parts[i].position, rest[i].position) + Quaternion.Angle(parts[i].rotation, rest[i].rotation) * 0.001f);
        return worst;
    }

    static void Place(PlayerMotor motor, Vector3 at, Quaternion rot)
    {
        var cc = motor.GetComponent<CharacterController>();
        cc.enabled = false;
        motor.transform.SetPositionAndRotation(at, rot);
        cc.enabled = true;
    }

    static void Aim(Vector3 target)
    {
        var motor = FindFirstObjectByType<PlayerMotor>();
        var look = FindFirstObjectByType<MouseLook>();
        Vector3 flat = Vector3.ProjectOnPlane(target - motor.transform.position, Vector3.up);
        motor.transform.rotation = Quaternion.LookRotation(flat);
        Vector3 to = target - look.transform.position;
        float pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        typeof(MouseLook).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(look, pitch);
        look.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    /// <summary>Stands on free floor within reach of <paramref name="target"/> with a clear view of it, then taps its prompt.</summary>
    IEnumerator StandAndTap(string p, Vector3 target, string what, float after = 1f)
    {
        if (!StandNear(target)) { Log($"{p}KEY CHECK FAILED: nowhere to stand near the {what}"); yield break; }
        yield return new WaitForSecondsRealtime(0.3f);
        Aim(target);
        yield return new WaitForSecondsRealtime(0.6f);
        var pill = GameObject.Find("Prompt Pill");
        yield return Shot(p + "prompt_" + what);
        if (pill == null || !pill.activeInHierarchy) { Log($"{p}KEY CHECK FAILED: no prompt at the {what}"); yield break; }
        Log($"{p}prompt at the {what}: " + string.Join(" ", pill.GetComponentsInChildren<TMP_Text>().Select(x => x.text)));
        if (pcKeys != null) yield return Press(Key.E, 0.1f); else yield return TapNamed("Prompt Pill");
        yield return new WaitForSecondsRealtime(after);
    }

    /// <summary>Puts the player on free floor within reach of <paramref name="target"/> with a clear view of it.</summary>
    static bool StandNear(Vector3 target)
    {
        var motor = FindFirstObjectByType<PlayerMotor>();
        var cc = motor.GetComponent<CharacterController>();
        cc.enabled = false;
        bool found = false;
        Vector3 spot = default;
        foreach (float r in new[] { 1.3f, 1.6f, 1.0f, 1.9f })
        {
            for (int a = 0; a < 24 && !found; a++)
            {
                Vector3 at = target + Quaternion.Euler(0, a * 15f, 0) * Vector3.forward * r;
                if (!Physics.Raycast(new Vector3(at.x, target.y + 0.4f, at.z), Vector3.down, out var floor, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (target.y - floor.point.y < 0.6f) continue;   // on top of furniture
                Vector3 foot = floor.point + Vector3.up * (cc.radius + 0.08f), head = floor.point + Vector3.up * (cc.height - cc.radius);
                if (Physics.CheckCapsule(foot, head, cc.radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                Vector3 eye = floor.point + Vector3.up * 1.6f;
                if (Physics.Linecast(eye, Vector3.MoveTowards(target, eye, 0.25f), ~0, QueryTriggerInteraction.Ignore)) continue;
                spot = floor.point + Vector3.up * (cc.height / 2f - cc.center.y + cc.skinWidth);
                found = true;
            }
            if (found) break;
        }
        cc.enabled = true;
        if (!found) return false;
        Place(motor, spot, motor.transform.rotation);
        return true;
    }

    IEnumerator OpenMessage(string p, QuizManager quiz)
    {
        var m = quiz.PendingMessage;
        yield return Shot(p + "arrived_" + m.id);
        if (!quiz.OpensOnComputer(m))
        {
            // Tap the alert itself (there is no USE button).
            yield return new WaitForSecondsRealtime(0.8f);
            bool phoneAlert = GameObject.Find("PhoneBanner") != null;
            yield return TapNamed(phoneAlert ? "PhoneBanner" : "EmailToast");
            yield return new WaitForSecondsRealtime(1.5f);
            if (quiz.PendingMessage == m) { Log(p + "tapping the alert did not open " + m.id + "; opening directly"); quiz.OpenPending(FindFirstObjectByType<MessagePopupUI>()); }
            else Log(p + "tapping the alert opened " + m.id);
            yield break;
        }
        var t = FindObjectsByType<ComputerTerminal>(FindObjectsSortMode.None).FirstOrDefault(c => c.Serves(m));
        if (t == null) { Log(p + "NO COMPUTER for " + m.id); yield break; }
        // A locked computer: search the room first, as the player has to.
        var computerLock = t.GetComponentInChildren<ComputerLock>(true);
        if (computerLock != null && computerLock.IsLocked)
        {
            var engine = PuzzleDirector.Current.Engine;
            var o = engine.CurrentObjective();
            var focus = o != null ? engine.NextFocus(o) : null;
            PuzzleDirector.Current.SkipStep(focus != null ? focus.id : computerLock.ElementId);
            yield return new WaitForSecondsRealtime(1f);
            yield break;
        }
        // Stand in front of the screen and tap its prompt, as a player does (there is no USE button).
        yield return TapPromptAt(p, t.ScreenCanvas.transform, "computer");
        if (!t.AtScreen) { Log(p + "prompt tap did not open the computer; entering directly"); t.Enter(); }
        yield return new WaitForSecondsRealtime(1f);
        yield return Shot(p + "computer");
        var tile = On(t).FirstOrDefault(b => b.name.EndsWith(" App") && Label(b).Contains("1 NEW"));
        if (tile != null)
        {
            yield return TapButton(tile, "app");
            yield return new WaitForSecondsRealtime(0.8f);
            yield return Shot(p + "computer_app");
        }
        var row = On(t).FirstOrDefault(b => Label(b).Contains("NEW"));
        if (row != null) yield return TapButton(row, "new message row");
        yield return new WaitForSecondsRealtime(0.8f);
        if (quiz.PendingMessage == m) { Log(p + "row tap did not open " + m.id + "; opening directly. Visible: " + string.Join(" | ", ButtonLabels())); quiz.OpenPending(t); }
    }

    /// <summary>Puts the player in front of <paramref name="screen"/>, looking at it, then taps the interaction prompt that appears.</summary>
    IEnumerator TapPromptAt(string p, Transform screen, string what)
    {
        var motor = FindFirstObjectByType<PlayerMotor>();
        var look = FindFirstObjectByType<MouseLook>();
        if (motor == null || look == null) { Log(p + "no player to aim"); yield break; }
        Vector3 facing = Vector3.ProjectOnPlane(screen.forward, Vector3.up).normalized;   // a world canvas is read looking along its forward
        var cc = motor.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 camOffset = look.transform.position - motor.transform.position;
        Vector3 camAt = screen.position - facing * 1.3f;
        motor.transform.SetPositionAndRotation(new Vector3(camAt.x, motor.transform.position.y, camAt.z), Quaternion.LookRotation(facing));
        if (cc != null) cc.enabled = true;
        Vector3 toScreen = screen.position - look.transform.position;
        float pitch = -Mathf.Atan2(toScreen.y, new Vector2(toScreen.x, toScreen.z).magnitude) * Mathf.Rad2Deg;
        typeof(MouseLook).GetField("pitch", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.SetValue(look, pitch);
        look.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        yield return new WaitForSecondsRealtime(0.6f);
        var pill = GameObject.Find("Prompt Pill");
        yield return Shot(p + "prompt_" + what);
        if (pill == null || !pill.activeInHierarchy) { Log(p + "no prompt showed at the " + what); yield break; }
        Log(p + "prompt at the " + what + ": " + string.Join(" ", pill.GetComponentsInChildren<TMP_Text>().Select(x => x.text)));
        yield return TapNamed("Prompt Pill");
        yield return new WaitForSecondsRealtime(1.2f);
    }

    static List<Button> On(ComputerTerminal t) => Usable().Where(b => b.GetComponentInParent<Canvas>().rootCanvas == t.ScreenCanvas).ToList();

    IEnumerator CheckControls(string p)
    {
        yield return Shot(p + "walk");
        var player = FindFirstObjectByType<PlayerMotor>().transform;
        Vector3 pos = player.position;
        float yaw = player.eulerAngles.y;

        // Walk: push the stick in each direction until something moves.
        Vector2 stick = new Vector2(Screen.width * 0.12f, Screen.height * 0.24f);
        foreach (var d in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
        {
            yield return Drag(stick, stick + d * Screen.height * 0.16f, 0.7f);
            if (Vector3.Distance(pos, player.position) > 0.4f) break;
        }
        Log($"{p}stick moved the player {Vector3.Distance(pos, player.position):0.00} m");

        yaw = player.eulerAngles.y;
        yield return Drag(new Vector2(Screen.width * 0.6f, Screen.height * 0.6f), new Vector2(Screen.width * 0.75f, Screen.height * 0.62f), 0.5f);
        Log($"{p}dragging turned the player {Mathf.DeltaAngle(yaw, player.eulerAngles.y):0} degrees");
        yield return Drag(new Vector2(Screen.width * 0.75f, Screen.height * 0.6f), new Vector2(Screen.width * 0.6f, Screen.height * 0.58f), 0.5f);

        // No USE or JUMP buttons any more (2026-12-18): interactions are tapped on their prompt.
        Log($"{p}USE / JUMP buttons gone: {GameObject.Find("USE Touch") == null && GameObject.Find("JUMP Touch") == null}");
        yield return new WaitForSecondsRealtime(0.5f);

        yield return TapLabel("MENU");
        yield return new WaitForSecondsRealtime(0.5f);
        Log($"{p}pause opened: {PauseMenu.IsPaused} timeScale {Time.timeScale}");
        yield return Shot(p + "pause");
        yield return TapLabel("SETTINGS");
        yield return new WaitForSecondsRealtime(0.4f);
        yield return Shot(p + "pause_settings");
        yield return TapLabel("BACK");
        yield return new WaitForSecondsRealtime(0.3f);
        yield return TapLabel("RESUME GAME");
        yield return new WaitForSecondsRealtime(0.5f);
        Log($"{p}resumed: {!PauseMenu.IsPaused}");

        TouchMode.Tap(Key.Escape);   // what the phone's Back button sends
        yield return new WaitForSecondsRealtime(0.5f);
        Log($"{p}Back button pauses: {PauseMenu.IsPaused}");
        if (PauseMenu.IsPaused) PauseMenu.Instance.Resume();
        yield return new WaitForSecondsRealtime(0.4f);

        yield return TapNamed("HINT Touch");
        yield return new WaitForSecondsRealtime(0.6f);
        yield return Shot(p + "hint");
        yield return TapNamed("Pill", "Inventory Canvas");
        yield return new WaitForSecondsRealtime(0.8f);
        Log($"{p}notebook opened: {DocumentReaderUI.IsOpen}");
        yield return Shot(p + "notebook");
        if (DocumentReaderUI.IsOpen) yield return TapLabel("CLOSE");
        yield return new WaitForSecondsRealtime(0.5f);

        yield return TapLabel("SHOW TASKS");
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Shot(p + "tasks_shown");
        yield return TapNamed("ObjectivesCard");
        yield return new WaitForSecondsRealtime(0.8f);
        Log($"{p}task list shown and hidden again: {Find("SHOW TASKS") != null}");

        bool solved = false;
        CodeLockUI.Open(new CodeLockUI.Request { title = "Login", subtitle = "Test", password = true, maxLength = 12, submit = s => (s == "rex19", "ok"), onSolved = () => solved = true });
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Shot(p + "password");
        foreach (char c in "rex19") { yield return TapNamed(c + " Button", "CodeLock Canvas"); yield return new WaitForSecondsRealtime(0.1f); }
        yield return TapLabel("ENTER");
        yield return new WaitForSecondsRealtime(1.5f);
        Log($"{p}password typed by touch and accepted: {solved}");
        if (CodeLockUI.IsOpen) InteractionGate.TryHandleEscape();
        CodeLockUI.Open(new CodeLockUI.Request { title = "Locker", subtitle = "Test", maxLength = 4, submit = s => (true, "ok") });
        yield return new WaitForSecondsRealtime(0.8f);
        yield return Shot(p + "keypad");
        InteractionGate.TryHandleEscape();
        yield return new WaitForSecondsRealtime(0.5f);
    }

    // ---------- Finding things ----------

    static string Label(Button b) => string.Join(" ", b.GetComponentsInChildren<TMP_Text>().Select(t => UIKit.StripRichText(t.text)));

    static IEnumerable<Button> Usable() =>
        FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.isActiveAndEnabled && b.IsInteractable() && OnTop(b));

    /// <summary>The button really receives a tap in its middle (nothing covers it and its canvas takes taps).</summary>
    static bool OnTop(Button b)
    {
        if (EventSystem.current == null || !Point(b.transform as RectTransform, out var p)) return false;
        var hits = new List<RaycastResult>();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = p }, hits);
        return hits.Count > 0 && hits[0].gameObject.GetComponentInParent<Button>() == b;
    }

    static IEnumerable<string> ButtonLabels() => Usable().Select(Label);

    static Button Find(string label)
    {
        var all = Usable().ToList();
        return all.FirstOrDefault(b => Label(b).Trim() == label) ?? all.FirstOrDefault(b => Label(b).IndexOf(label, StringComparison.Ordinal) >= 0);
    }

    static Camera CameraOf(Canvas canvas) =>
        canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;

    static bool Point(RectTransform r, out Vector2 p)
    {
        p = default;
        var canvas = r != null ? r.GetComponentInParent<Canvas>() : null;
        if (canvas == null) return false;
        p = RectTransformUtility.WorldToScreenPoint(CameraOf(canvas.rootCanvas), r.TransformPoint(r.rect.center));
        return p.x > 0 && p.y > 0 && p.x < Screen.width && p.y < Screen.height;
    }

    // ---------- Fingers ----------

    IEnumerator TapFirst(params string[] labels)
    {
        foreach (var l in labels) if (Find(l) != null) { yield return TapLabel(l); yield break; }
    }

    IEnumerator TapLabel(string label)
    {
        var b = Find(label);
        if (b == null) { Log("NOT FOUND: button " + label + "   visible: " + string.Join(" | ", ButtonLabels())); yield break; }
        yield return TapButton(b, label);
    }

    IEnumerator TapNamed(string name, string canvas = null)
    {
        var t = FindObjectsByType<RectTransform>(FindObjectsSortMode.None)
            .FirstOrDefault(r => r.name == name && (canvas == null || r.GetComponentInParent<Canvas>()?.rootCanvas.name == canvas));
        if (t == null || !Point(t, out var p)) { Log("NOT FOUND: " + name); yield break; }
        yield return Touch(p);
    }

    IEnumerator TapButton(Button b, string label)
    {
        if (!Point((RectTransform)b.transform, out var p)) { Log("OFF SCREEN: " + label); yield break; }
        yield return Touch(p);
    }

    /// <summary>Taps an underlined clue, if the open message has one.</summary>
    IEnumerator TapLink(string p)
    {
        foreach (var link in FindObjectsByType<InvestigationLinkText>(FindObjectsSortMode.None))
        {
            var text = link.GetComponent<TMP_Text>();
            if (!link.isActiveAndEnabled || text.textInfo.linkCount == 0) continue;
            var ch = text.textInfo.characterInfo[text.textInfo.linkInfo[0].linkTextfirstCharacterIndex];
            yield return Touch(RectTransformUtility.WorldToScreenPoint(CameraOf(text.canvas.rootCanvas), text.transform.TransformPoint((ch.bottomLeft + ch.topRight) * 0.5f)));
            yield return new WaitForSecondsRealtime(0.5f);
            var s = MessageInvestigation.Active != null ? MessageInvestigation.Active.Session : null;
            Log($"{p}clue tapped, inspected so far: {(s != null ? s.InspectedIds.Count : 0)}");
            yield break;
        }
    }

    IEnumerator Touch(Vector2 p)
    {
        yield return Hold(p, 0.08f);
        yield return null;
    }

    IEnumerator Hold(Vector2 p, float seconds)
    {
        taps++;
        Send(p, p, TouchPhase.Began);
        float end = Time.realtimeSinceStartup + seconds;
        do yield return null; while (Time.realtimeSinceStartup < end);
        Send(p, p, TouchPhase.Ended);
        yield return null;
        yield return null;
    }

    IEnumerator Drag(Vector2 from, Vector2 to, float seconds)
    {
        taps++;
        Send(from, from, TouchPhase.Began);
        yield return null;
        yield return null;
        Vector2 last = from;
        for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
        {
            var now = Vector2.Lerp(from, to, Mathf.Clamp01(t / seconds * 2f));
            Send(now, last, TouchPhase.Moved);
            last = now;
            yield return null;
        }
        Send(to, last, TouchPhase.Ended);
        yield return null;
        yield return null;
    }

    void Send(Vector2 at, Vector2 last, TouchPhase phase) =>
        InputSystem.QueueStateEvent(screen, new TouchState { touchId = taps, position = at, delta = at - last, phase = phase, pressure = 1f });

    IEnumerator Shot(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        name = name.Replace(' ', '_');
        if (name.Length > 60) name = name.Substring(0, 60);
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{++shot:000}_{name}.png"));
        yield return null;
        yield return null;
    }
}
#endif
