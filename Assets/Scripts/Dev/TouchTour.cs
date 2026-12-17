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
/// never touched): ScamSenseTour.exe -touch -tour C:\folder [-tourlevel 2]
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
        PlayerPrefs.DeleteAll();   // this is the test program's own storage, never the real game's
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
        if (level == 0) yield return TourMenu();

        for (int n = 0; n < scenes.Count; n++)
        {
            if (level > 0 && (n < level - 1 || (only2 && n > level - 1))) continue;
            SceneLoader.LoadScene(scenes[n]);
            yield return new WaitForSecondsRealtime(1f);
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
                yield return Shot(p + "film");
                yield return Hold(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), 3f);
                Log(p + "film " + (CutsceneDirector.IsPlaying ? "is STILL PLAYING after holding the screen" : "skipped by holding the screen"));
                continue;
            }

            if (Find("REPLAY LEVEL") != null)
            {
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Shot(p + "results");
                Log($"{p} FINISHED in {Time.realtimeSinceStartup - start:0} s, {answered} answers, next room button: {Find("NEXT ROOM") != null}");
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
                bool wrong = answered % 4 == 2 && !tried;   // some wrong answers, to see the wrong-answer card
                tried = true;
                string want = m.HasChoices ? UIKit.StripRichText(m.ChoiceText(wrong ? (m.correctChoice + 1) % m.choices.Length : m.correctChoice))
                                           : UIKit.VerdictWord(wrong ? (m.correctVerdict == MessageVerdict.Scam ? MessageVerdict.Legitimate : MessageVerdict.Scam) : m.correctVerdict);
                var b = Find(want);
                if (b != null)
                {
                    yield return TapButton(b, want);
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

            if (quiz.PendingMessage == null && Find("Exit computer") != null) { yield return TapLabel("Exit computer"); continue; }
            if (InteractionGate.UIOpen) continue;
            if (!checkedControls)
            {
                checkedControls = true;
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
                if (focus != null) { puzzles.SkipStep(focus.id); yield return new WaitForSecondsRealtime(0.6f); }
            }
        }
        yield return Shot(p + "TIMEOUT");
        Log(p + " TIMED OUT; visible buttons: " + string.Join(" | ", ButtonLabels()));
    }

    IEnumerator OpenMessage(string p, QuizManager quiz)
    {
        var m = quiz.PendingMessage;
        yield return Shot(p + "arrived_" + m.id);
        if (!quiz.OpensOnComputer(m))
        {
            yield return TapNamed("USE Touch");
            yield return new WaitForSecondsRealtime(1.5f);
            if (quiz.PendingMessage == m) { Log(p + "USE did not open " + m.id + "; opening directly"); quiz.OpenPending(FindFirstObjectByType<MessagePopupUI>()); }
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
        t.Enter();   // walking to it is the player's job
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

        float ground = player.position.y;
        yield return TapNamed("JUMP Touch");
        yield return new WaitForSecondsRealtime(0.2f);
        Log($"{p}jump height {player.position.y - ground:0.00}");
        yield return new WaitForSecondsRealtime(1f);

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
