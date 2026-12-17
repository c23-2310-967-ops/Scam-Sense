using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The computer's desktop: Email, Chat and Web apps, each listing its own messages, and case questions answered on
/// the monitor. Level 1 (the tutorial) has no desktop: its computers open straight on the inbox, as its guide expects.
/// </summary>
public partial class ComputerTerminal : IChoicePresenter, IPresenterTiming, IInvestigationInline
{
    public event Action<int> ChoiceChosen;

    /// <summary>The response timer waits for a question's scene to appear.</summary>
    public bool TimerRunning => questionView == null || !questionView.Revealing;

    public bool ShowFinding(ScamMessage msg, MessageInspectable part, MessageEvidence clue, InvestigationSession.InspectOutcome outcome) =>
        questionView != null && questionView.ShowFinding(msg, part, clue, outcome);

    struct AppButton { public Button task; public GameObject badge; }

    ComputerQuestionView questionView;
    Button desktopButton;
    RectTransform home, taskApps;
    TMP_Text homeStatus, windowTitle, emptyText, mailLabel;
    readonly Dictionary<ComputerApp, AppButton> apps = new Dictionary<ComputerApp, AppButton>();
    ComputerApp app = ComputerApp.Email;
    bool atHome = true;

    bool HasDesktop => quiz != null && quiz.Level != null && !quiz.Level.tutorial;

    /// <summary>A message of this computer's quiz is open or showing its feedback: finish it first.</summary>
    bool Busy => answering || (quiz != null && quiz.OpenPresenter == (IMessagePresenter)this);

    /// <summary>Waiting or open on this computer right now.</summary>
    bool ShowsHere(ScamMessage m) => m != null && quiz.OpensOnComputer(m) && Serves(m);

    static string AppName(ComputerApp a) => a == ComputerApp.Chat ? "Chat" : a == ComputerApp.Web ? "Web" : "Email";

    static string PromptFor(ScamMessage m) =>
        m.HasChoices ? $"Check new {ComputerApps.Item(ComputerApps.For(m))}" : m.channel == MessageChannel.Website ? "Review web page" : "Read new email";

    // ---------- Moving between apps ----------

    void GoHome() => Go(true, app);
    void OpenApp(ComputerApp a) => Go(false, a);

    void Go(bool toHome, ComputerApp a)
    {
        if (Busy) return;
        atHome = toHome;
        app = a;
        shown = null;
        questionView.Close();
        ShowEmptyPane();
        Refresh();
    }

    /// <summary>Titles, "new" badges and the desktop's status line.</summary>
    void RefreshApps(ScamMessage pending)
    {
        bool desktop = HasDesktop;
        if (!desktop) { atHome = false; app = ComputerApp.Email; }
        home.gameObject.SetActive(atHome);
        taskApps.gameObject.SetActive(desktop);
        mailLabel.gameObject.SetActive(!desktop);
        windowTitle.text = app == ComputerApp.Chat ? "Chats" : app == ComputerApp.Web ? "Pages" : "Inbox";
        emptyText.text = rowCache.Count == 0 ? $"No {ComputerApps.Item(app)}s here yet."
                       : $"Select {(app == ComputerApp.Email ? "an" : "a")} {ComputerApps.Item(app)} on the left to read it.";
        if (!desktop) return;

        UIKit.SetInteractable(desktopButton, !Busy);
        var waiting = ShowsHere(pending) ? ComputerApps.For(pending) : ComputerApp.None;
        foreach (var kv in apps)
        {
            bool isNew = kv.Key == waiting;
            kv.Value.badge.SetActive(isNew);
            UIKit.SetInteractable(kv.Value.task, !Busy);
            UIKit.SetLabel(kv.Value.task, isNew ? $"{AppName(kv.Key)} <color={UIKit.HexWarning}>(1)</color>" : AppName(kv.Key));
        }
        homeStatus.text = waiting != ComputerApp.None ? $"New {ComputerApps.Item(waiting)} to check. {TouchMode.Pick("Click", "Tap")} <b>{AppName(waiting)}</b>."
                        : pending != null ? "Something new is waiting for you. " + TouchMode.Pick("Press <b>Esc</b>", "Tap <b>Exit computer</b>") + " to leave the computer."
                        : "Nothing new right now.";
    }

    // ---------- Case questions ----------

    void ShowQuestion(ScamMessage msg)
    {
        app = ComputerApps.For(msg);
        atHome = false;
        UIKit.SetInteractable(exitButton, false);
        questionView.Open(msg, quiz.ChoiceOrder(msg));
    }

    /// <summary>The button under a question's feedback: goes on with the case, or back to the list after a look back.</summary>
    void CloseQuestion()
    {
        if (Busy) ContinueClicked?.Invoke();
        else OpenApp(app);
    }

    /// <summary>Looks back at a question answered earlier.</summary>
    void ReviewQuestion(ScamMessage m)
    {
        shown = m;
        questionView.ShowResult(FindResult(m), quiz.ChoiceOrder(m), "", "Back");
    }

    // ---------- Build ----------

    void BuildApps(RectTransform root, RectTransform window, RectTransform taskbar)
    {
        questionView = ComputerQuestionView.Build(window, new Vector2(12, 12), new Vector2(-12, -60), () => quiz != null ? quiz.Scoring : null);
        questionView.ChoiceChosen += i => ChoiceChosen?.Invoke(i);
        questionView.Closed += CloseQuestion;

        taskApps = UIKit.Rect("Apps", taskbar);
        UIKit.Place(taskApps, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(520, 44));
        UIKit.Horizontal(taskApps, 8);
        desktopButton = UIKit.Button(taskApps, "Desktop", GoHome, UIKit.Secondary, 19);

        home = UIKit.Rect("Home", root);
        UIKit.Stretch(home);
        home.offsetMin = new Vector2(0, 56);   // above the taskbar
        UIKit.AddImage(home, UIKit.Background);
        var tiles = UIKit.Rect("Tiles", home);
        UIKit.Place(tiles, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(930, 270));
        UIKit.Horizontal(tiles, 30);
        foreach (var a in ComputerApps.All) apps[a] = BuildApp(a, tiles);
        homeStatus = UIKit.Text(home, "Status", "", 28, UIKit.TextPrimary, TextAlignmentOptions.Center);
        UIKit.Place(homeStatus.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -160), new Vector2(1100, 50));
        home.gameObject.SetActive(false);
    }

    AppButton BuildApp(ComputerApp a, RectTransform tiles)
    {
        var tile = UIKit.Button(tiles, AppName(a), () => OpenApp(a), UIKit.Secondary, 32);
        tile.name = AppName(a) + " App";
        var label = tile.GetComponentInChildren<TMP_Text>(true);
        label.alignment = TextAlignmentOptions.Bottom;
        label.margin = new Vector4(10, 0, 10, 24);
        var icon = UIKit.Rect("Icon", tile.transform);
        UIKit.Place(icon, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 28), new Vector2(150, 110));
        DrawIcon(a, icon);

        var badge = UIKit.Rect("Badge", tile.transform);
        UIKit.Place(badge, new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-26, -10), new Vector2(96, 44));
        UIKit.AddImage(badge, UIKit.DangerButton, rounded: true).raycastTarget = false;
        UIKit.Stretch(UIKit.Text(badge, "Text", "1 NEW", 21, Color.white, TextAlignmentOptions.Center, bold: true).rectTransform);

        var task = UIKit.Button(taskApps, AppName(a), () => OpenApp(a), UIKit.Secondary, 19);
        task.name = AppName(a) + " Task";
        return new AppButton { task = task, badge = badge.gameObject };
    }

    /// <summary>Simple shapes: an envelope, two speech bubbles, a browser window.</summary>
    static void DrawIcon(ComputerApp a, RectTransform icon)
    {
        void Shape(float x, float y, float w, float h, Color c, float turn = 0f, bool rounded = false)
        {
            var s = UIKit.Rect("Shape", icon);
            UIKit.Place(s, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(w, h));
            s.localRotation = Quaternion.Euler(0, 0, turn);
            UIKit.AddImage(s, c, rounded: rounded).raycastTarget = false;
        }
        Color dark = UIKit.Background;
        switch (a)
        {
            case ComputerApp.Chat:
                Shape(-16, 14, 104, 62, UIKit.Safe, rounded: true);
                for (int i = 0; i < 3; i++) Shape(-40 + i * 24, 14, 11, 11, dark);
                Shape(34, -28, 84, 44, UIKit.TextPrimary, rounded: true);
                Shape(34, -28, 50, 6, dark);
                break;
            case ComputerApp.Web:
                Shape(0, 0, 144, 104, UIKit.TextPrimary, rounded: true);
                Shape(0, 32, 124, 18, UIKit.Accent);
                Shape(0, -4, 112, 8, dark);
                Shape(-16, -24, 80, 8, dark);
                break;
            default:
                Shape(0, 0, 144, 96, UIKit.Accent, rounded: true);
                Shape(-32, 15, 80, 7, dark, -32f);
                Shape(32, 15, 80, 7, dark, 32f);
                break;
        }
    }
}
