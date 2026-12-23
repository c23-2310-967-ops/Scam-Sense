using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>What one answer has to teach. WrongAnswerConsequences writes it; MistakeScene and MistakeDebrief only show it.</summary>
public class MistakeReport
{
    public class Clue
    {
        public string label = "", title = "", text = "";
        /// <summary>Its exact words in the message, so it can be pointed out there (none = it is only described).</summary>
        public readonly List<string> words = new List<string>();
    }

    /// <summary>Something for players who want to know more. Kept off the first page.</summary>
    public class Page { public string title = "", text = ""; }

    public UIKit.PopupTone tone = UIKit.PopupTone.Error;
    /// <summary>The second try was right: no impact, and everything turns green.</summary>
    public bool solved;
    public string headline = "", points = "";
    /// <summary>The answers. An empty one is left out.</summary>
    public string chosen = "", correct = "";
    /// <summary>Why, in a sentence or two.</summary>
    public string reason = "";
    public readonly List<Clue> clues = new List<Clue>();
    public readonly List<Page> more = new List<Page>();
}

/// <summary>
/// The card of the wrong-answer event: one card, made for a phone first. It says only what a player needs at once: that
/// the answer was wrong, the right one, the clue (tied by a string to its words in the message) and why, in one breath.
/// Tapping the clue shows the next one; MORE turns to the full explanation, page by page, so nothing has to be scrolled.
/// It is a chat card next to the phone, an analysis window next to a computer and a pinned note next to the case sheet.
/// On a touch screen all of it is scaled to real sizes: text of 15 dp and buttons of 48 dp, whatever the screen.
/// This class lays it out, dresses and poses it; MistakeScene decides when.
/// </summary>
public class MistakeDebrief
{
    /// <summary>Free space between the card and the right edge of the screen (layout units).</summary>
    public const float Side = 48f;
    const float MinWidth = 600f, WidthShare = 0.42f;         // of the screen
    const float BodySize = 25f, PressHeight = 80f;           // at scale 1; on a phone that is 15 and 48 dp
    const float TextDp = 15f, PhoneDp = 400f;                // the short side of a usual phone
    const float Edge = 26f, UnderMenu = 100f;                // free space above and below; the MENU button's own strip
    const float TurnTime = 0.24f;

    static readonly Color Bubble = new Color32(0x14, 0x20, 0x36, 255), Glass = new Color32(0x0B, 0x15, 0x27, 255), TitleBar = new Color32(0x17, 0x2A, 0x48, 255),
                          Paper = new Color32(0xFD, 0xFA, 0xF0, 255), Ink = new Color32(0x1B, 0x24, 0x38, 255), InkSoft = new Color32(0x47, 0x55, 0x69, 255),
                          PinRed = new Color32(0xDC, 0x26, 0x26, 255);
    const float NoteTilt = -0.6f;

    readonly RectTransform root, column, card, main, clue, book;
    readonly CanvasGroup fade, pageFade, clueFade;
    readonly VerticalLayoutGroup headPad, bodyPad;
    readonly LayoutElement middleSize, clueSize;
    readonly Image back, bar, frame, corner, pin, clueBack, clueEdge;
    readonly UISoftDepth depth;
    readonly PopupIcon icon;
    readonly TMP_Text headline, points, right, wrong, clueLabel, clueCount, quote, clueText, reason, pageTitle, pageText;
    readonly TMP_Text[] inked;
    readonly Button clueButton, more, secondary, primary;
    readonly List<MistakeReport.Page> pages = new List<MistakeReport.Page>();

    MistakeReport report;
    MistakeKind kind;
    float scale = 1f;
    int page, nextPage, nextClue;
    float turn = 1f;       // turning over to another clue or page (1 = at rest)
    bool turningPage;
    bool noteText;         // the texts were last dressed as ink on paper

    // ---------- What the scene needs to know ----------

    /// <summary>The clue on show.</summary>
    public int Selected { get; private set; }
    /// <summary>0 = the card itself, from 1 on the pages behind MORE.</summary>
    public int Page => page;
    public int PageCount => pages.Count;
    public RectTransform Column => column;
    public RectTransform Headline => headline.rectTransform;
    public Button ClueButton => clueButton;
    public Button MoreButton => more;
    public Button PrimaryButton => primary;
    public bool HasClue => report != null && report.clues.Count > 0;
    /// <summary>The clue can be seen, so the string has something to be tied to.</summary>
    public bool ShowsClue => HasClue && page == 0 && nextPage == 0;
    /// <summary>Where the string is tied to the clue (world position).</summary>
    public Vector3 Knot { get { var r = clue.rect; return clue.TransformPoint(new Vector3(r.xMin, r.center.y, 0f)); } }

    /// <summary>The widest the card gets, in layout units of <paramref name="root"/>.</summary>
    public static float FullWidth(RectTransform root) => Mathf.Max(MinWidth, root.rect.width * WidthShare);

    /// <summary>
    /// How much larger than on a PC everything is. Phones differ in pixels and shape but not in how large a finger or a
    /// readable letter is, so on a touch screen the size comes from the real size of the screen.
    /// </summary>
    static float WantedScale
    {
        get
        {
            if (!TouchMode.On) return 1.1f;
            float tall = Application.isMobilePlatform && Screen.dpi > 0f ? Mathf.Clamp(Screen.height * 160f / Screen.dpi, 340f, 800f) : PhoneDp;
            return Mathf.Clamp(TouchMode.CanvasHeight / tall * TextDp / BodySize, 1f, 1.7f);
        }
    }

    // ---------- Build ----------

    /// <summary><paramref name="click"/> gets true for the main button; <paramref name="chooseClue"/> the number of the next clue (0-based).</summary>
    public MistakeDebrief(RectTransform root, Action<bool> click, Action<int> chooseClue, Action turnPage)
    {
        this.root = root;
        column = UIKit.Rect("Debrief", root);
        UIKit.Place(column, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-Side, Edge), new Vector2(MinWidth, 0f));
        fade = column.gameObject.AddComponent<CanvasGroup>();
        UIKit.Vertical(column, 0, 0);
        UIKit.FitHeight(column);

        card = UIKit.Rect("Card", column);
        back = UIKit.AddImage(card, Color.white, rounded: true);
        back.raycastTarget = false;
        depth = card.gameObject.AddComponent<UISoftDepth>();
        UIKit.Vertical(card, 0, 0);
        corner = Loose("Corner", card, null);
        UIKit.Place(corner.rectTransform, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(26f, 26f));
        frame = Loose("Frame", card, UIKit.ChamferOutlineSprite);
        UIKit.Stretch(frame.rectTransform);

        var head = UIKit.Rect("Head", card);
        bar = UIKit.AddImage(head, Color.clear, UIKit.ChamferSprite);
        bar.raycastTarget = false;
        headPad = UIKit.Vertical(head, 0, 0);
        var titles = UIKit.IconHeader(head, UIKit.PopupTone.Error, out icon, 50f, 16f);
        headline = UIKit.Text(titles, "Headline", "", 38, UIKit.Danger, TextAlignmentOptions.MidlineLeft, bold: true);
        headline.enableAutoSizing = true;   // one line, whatever the width
        headline.fontSizeMin = 24;
        headline.fontSizeMax = 38;
        headline.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.Size(headline, -1f, 48f);
        points = UIKit.Text(titles.parent, "Points", "", 22, UIKit.TextSecondary, TextAlignmentOptions.MidlineRight, bold: true);
        points.textWrappingMode = TextWrappingModes.NoWrap;

        var body = UIKit.Rect("Body", card);
        bodyPad = UIKit.Vertical(body, 0, 18);
        var middle = UIKit.Rect("Middle", body);
        pageFade = middle.gameObject.AddComponent<CanvasGroup>();
        UIKit.Vertical(middle, 0, 0);
        middleSize = middle.gameObject.AddComponent<LayoutElement>();

        // The card itself
        main = UIKit.Rect("Main", middle);
        UIKit.Vertical(main, 0, 16);
        var answers = UIKit.Rect("Answers", main);
        UIKit.Vertical(answers, 0, 4);
        right = UIKit.Text(answers, "Correct", "", BodySize + 2f, UIKit.TextPrimary);
        wrong = UIKit.Text(answers, "Chosen", "", BodySize - 2f, UIKit.TextSecondary);

        clue = UIKit.Rect("Clue", main);
        clueBack = UIKit.AddImage(clue, Color.white, rounded: true);
        clueBack.pixelsPerUnitMultiplier = 3f;
        clueSize = clue.gameObject.AddComponent<LayoutElement>();
        clueButton = clue.gameObject.AddComponent<Button>();   // all of it: a large target
        clueButton.targetGraphic = clueBack;
        clueButton.onClick.AddListener(() => { if (report.clues.Count > 1) chooseClue((Selected + 1) % report.clues.Count); });
        var inside = UIKit.Vertical(clue, 0, 3);
        inside.padding = new RectOffset(22, 16, 11, 14);
        clueEdge = Loose("Edge", clue, null);
        var e = clueEdge.rectTransform;
        e.anchorMin = Vector2.zero;
        e.anchorMax = new Vector2(0f, 1f);
        e.pivot = new Vector2(0f, 0.5f);
        e.sizeDelta = new Vector2(5f, 0f);
        var line = UIKit.Horizontal(UIKit.Rect("Label", clue), 8, TextAnchor.MiddleLeft);
        line.childForceExpandWidth = line.childForceExpandHeight = false;
        clueLabel = UIKit.Text(line.transform, "Label", "", 19, UIKit.Danger, TextAlignmentOptions.MidlineLeft, bold: true);
        clueLabel.characterSpacing = 2f;
        clueLabel.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        clueCount = UIKit.Text(line.transform, "Count", "", 21, UIKit.Accent, TextAlignmentOptions.MidlineRight, bold: true);
        clueCount.textWrappingMode = TextWrappingModes.NoWrap;
        var words = UIKit.Rect("Words", clue);
        clueFade = words.gameObject.AddComponent<CanvasGroup>();
        UIKit.Vertical(words, 0, 3);
        quote = UIKit.Text(words, "Quote", "", BodySize + 1f, UIKit.Warning, bold: true);
        clueText = UIKit.Text(words, "Text", "", BodySize, UIKit.TextPrimary);

        reason = UIKit.Text(main, "Reason", "", BodySize, UIKit.TextPrimary);

        // Behind MORE
        book = UIKit.Rect("More", middle);
        UIKit.Vertical(book, 0, 8);
        pageTitle = UIKit.Text(book, "Title", "", 21, UIKit.Accent, bold: true);
        pageTitle.characterSpacing = 2f;
        pageText = UIKit.Text(book, "Text", "", BodySize, UIKit.TextPrimary);
        book.gameObject.SetActive(false);

        var row = UIKit.Horizontal(UIKit.Rect("Buttons", body), 14);
        row.childForceExpandWidth = false;
        UIKit.Size(row, -1f, PressHeight);
        more = UIKit.HudButton(row.transform, "MORE", () => turnPage(), UIKit.HudVariant.Secondary, 23);
        UIKit.Size(more, 148f);
        secondary = UIKit.HudButton(row.transform, "SKIP", () => click(false), UIKit.HudVariant.Secondary, 23);
        UIKit.Size(secondary, 138f);
        foreach (var b in new[] { more, secondary }) Solid(b);
        primary = UIKit.HudButton(row.transform, "CONTINUE", () => click(true), UIKit.HudVariant.Primary, 25);
        UIKit.Size(primary).flexibleWidth = 1f;
        Solid(primary);

        pin = Loose("Pin", card, UIKit.CircleSprite);
        pin.color = PinRed;
        UIKit.Place(pin.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -4f), new Vector2(24f, 24f));
        var shine = Loose("Shine", pin.rectTransform, UIKit.CircleSprite);
        shine.color = new Color(1f, 1f, 1f, 0.55f);
        UIKit.Place(shine.rectTransform, new Vector2(0.36f, 0.66f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(7f, 7f));

        inked = new[] { right, wrong, clueText, reason, pageText };
    }

    /// <summary>Buttons are slightly see-through, which looks washed out on paper.</summary>
    static void Solid(Button b)
    {
        var c = b.image.color;
        b.image.color = new Color(c.r, c.g, c.b, 1f);
    }

    static Image Loose(string name, Transform parent, Sprite sprite)
    {
        var r = UIKit.Rect(name, parent);
        r.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        var img = UIKit.AddImage(r, Color.white, sprite);
        img.raycastTarget = false;
        return img;
    }

    // ---------- Showing ----------

    /// <summary>
    /// Fills everything in and lays it out to the right of <paramref name="left"/> (layout units from the middle of the
    /// screen). Ends at rest: everything visible, readable and in place.
    /// </summary>
    public void Show(MistakeReport report, MistakeKind kind, float left)
    {
        this.report = report;
        this.kind = kind;
        page = nextPage = 0;
        turn = pageFade.alpha = clueFade.alpha = 1f;
        Dress();

        icon.SetTone(report.tone);
        headline.text = report.headline;
        SetText(points, report.points);
        KeepWidth(points);
        Color yes = On(UIKit.Safe), no = On(UIKit.Danger);
        SetText(right, report.correct.Length > 0 ? $"<color={Hex(yes)}><b>✓</b></color><indent=1.35em>Correct answer: <color={Hex(yes)}><b>{report.correct}</b></color></indent>" : "");
        SetText(wrong, report.chosen.Length > 0 ? $"<color={Hex(no)}><b>×</b></color><indent=1.48em>You chose {report.chosen}</indent>" : "");
        SetText(reason, report.reason);
        clue.gameObject.SetActive(HasClue);
        Fit(left);
        Rest();
    }

    /// <summary>The buttons. <paramref name="second"/> null = only one (MORE comes by itself when there is more).</summary>
    public void SetButtons(string primaryLabel, string second)
    {
        UIKit.SetLabel(primary, primaryLabel);
        secondary.gameObject.SetActive(second != null);
        if (second != null) UIKit.SetLabel(secondary, second);
    }

    /// <summary>The buttons and the clue can be pressed.</summary>
    public void SetLive(bool on) => fade.blocksRaycasts = on;

    /// <summary>On a narrow card the text next to it gives way.</summary>
    static void KeepWidth(TMP_Text t) => UIKit.Size(t, Mathf.Ceil(t.GetPreferredValues(t.text).x));

    static void SetText(TMP_Text t, string text)
    {
        t.gameObject.SetActive(text.Length > 0);
        t.text = text;
    }

    void FillClue(int i)
    {
        Selected = nextClue = i;
        var c = report.clues[i];
        clueLabel.text = c.label;
        SetText(clueCount, report.clues.Count > 1 ? $"{i + 1} / {report.clues.Count}  ›" : "");
        KeepWidth(clueCount);
        SetText(quote, c.words.Count > 0 ? "\u201C<noparse>" + c.words[0] + "</noparse>\u201D" : c.title);
        clueText.text = Rich(c.text);
    }

    void FillPage(int i)
    {
        page = nextPage = i;
        main.gameObject.SetActive(i == 0);
        book.gameObject.SetActive(i > 0);
        if (i > 0)
        {
            pageTitle.text = pages[i - 1].title;
            pageText.text = Rich(pages[i - 1].text);
        }
        UIKit.SetLabel(more, i == 0 ? "MORE" : i < pages.Count ? "NEXT" : "BACK");
    }

    // ---------- Size ----------

    /// <summary>
    /// Finds the size: as wide as the room next to the message allows, with letters and buttons at their full size, and a
    /// little smaller only if the text would not fit. Then cuts what is behind MORE into pages that fit as well.
    /// </summary>
    void Fit(float left)
    {
        float high = root.rect.height, limit = high - Edge * 2f, wide = FullWidth(root);
        float width = Mathf.Clamp(root.rect.width * 0.5f - Side - left, MinWidth, wide), wanted = WantedScale;
        pages.Clear();
        more.gameObject.SetActive(report.more.Count > 0);
        middleSize.minHeight = clueSize.minHeight = -1f;
        if (HasClue)
        {
            int longest = 0;
            for (int i = 1; i < report.clues.Count; i++) if (Length(report.clues[i]) > Length(report.clues[longest])) longest = i;
            FillClue(longest);   // the clue keeps this height, so nothing jumps when the player looks at another one
        }
        FillPage(0);
        for (scale = wanted; ; scale -= wanted * 0.04f)
        {
            column.sizeDelta = new Vector2(width / scale, column.sizeDelta.y);
            column.localScale = Vector3.one * scale;
            if (Height() <= limit || scale <= wanted * 0.68f) break;
        }
        if (HasClue)
        {
            clueSize.minHeight = clue.rect.height;
            FillClue(0);
        }

        middleSize.minHeight = main.rect.height;   // the buttons stay where they are when a page is short
        foreach (var p in report.more) AddPage(p.title, p.text, limit);
        FillPage(0);
        Stand();
    }

    static int Length(MistakeReport.Clue c) => c.text.Length + (c.words.Count > 0 ? c.words[0].Length : c.title.Length);

    float Height()
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(column);
        return column.rect.height * scale;
    }

    void AddPage(string title, string text, float limit)
    {
        text = text.Trim();
        if (text.Length == 0) return;
        pages.Add(new MistakeReport.Page { title = title, text = text });
        FillPage(pages.Count);
        if (Height() <= limit) return;
        int cut = MiddleSentence(text);
        if (cut <= 0) return;
        pages.RemoveAt(pages.Count - 1);
        AddPage(title, text.Substring(0, cut), limit);
        AddPage(title, text.Substring(cut), limit);
    }

    /// <summary>Where a sentence ends closest to the middle, outside of any bold or coloured part (0 = nowhere).</summary>
    static int MiddleSentence(string s)
    {
        int best = 0, open = 0;
        for (int i = 0; i < s.Length - 2; i++)
        {
            if (s[i] == '<') open += s[i + 1] == '/' ? -1 : 1;
            bool ends = open == 0 && (s[i] == '.' || s[i] == '?' || s[i] == '!') && char.IsWhiteSpace(s[i + 1]);
            if (ends && Mathf.Abs(i + 1 - s.Length / 2) < Mathf.Abs(best - s.Length / 2)) best = i + 1;
        }
        return best;
    }

    /// <summary>Puts the card in the middle of the free height: below the MENU button if it fits there.</summary>
    void Stand()
    {
        float high = root.rect.height, h = Height(), top = h <= high - Edge - UnderMenu ? UnderMenu : Edge;
        column.anchoredPosition = home = new Vector2(-Side, Mathf.Max(Edge, Edge + (high - Edge - top - h) * 0.5f));
    }
    Vector2 home;

    // ---------- Look ----------

    bool Note => kind == MistakeKind.CaseSheet;
    static string Hex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    /// <summary>A colour as it is on this card: bright on the dark ones, ink on paper.</summary>
    Color On(Color c) => Note ? OnPaper(c) : c;

    /// <summary>The same meaning in ink: the bright tones are made for dark panels.</summary>
    public static Color OnPaper(Color c) =>
        c == UIKit.Danger ? new Color32(0xC0, 0x1F, 0x1F, 255) : c == UIKit.Warning ? new Color32(0xB4, 0x53, 0x09, 255)
        : c == UIKit.Safe ? new Color32(0x15, 0x80, 0x3D, 255) : new Color32(0x03, 0x69, 0xA1, 255);

    string Rich(string s) => !Note ? s :
        s.Replace(UIKit.HexDanger, "#C01F1F").Replace(UIKit.HexWarning, "#B45309").Replace(UIKit.HexSafe, "#15803D")
         .Replace(UIKit.HexAccent, "#0369A1").Replace(UIKit.HexSecondary, "#475569");

    void Dress()
    {
        bool window = kind == MistakeKind.Computer, chat = kind == MistakeKind.Phone;
        Color tone = On(UIKit.ToneColor(report.tone));

        back.sprite = window ? UIKit.ChamferSprite : UIKit.RoundedSprite;
        back.pixelsPerUnitMultiplier = Note ? 4f : window ? 1f : 0.5f;
        back.color = Note ? Paper : window ? Glass : Bubble;
        if (Note) depth.Configure(1f, 0.96f, 4, 14f, -10f, 0.42f); else depth.Configure(1.06f, 0.94f, 3, 14f, -9f, 0.4f);
        corner.enabled = chat;                 // a chat bubble has one square corner: towards the message
        corner.color = back.color * new Color(0.95f, 0.95f, 0.95f, 1f);
        frame.enabled = window;
        frame.color = new Color(tone.r, tone.g, tone.b, 0.55f);
        pin.gameObject.SetActive(Note);
        bar.color = window ? TitleBar : Color.clear;
        headPad.padding = window ? new RectOffset(22, 24, 9, 9) : new RectOffset(26, 28, Note ? 26 : 20, 0);
        bodyPad.padding = new RectOffset(26, 26, window ? 16 : 14, 24);
        card.pivot = Note ? new Vector2(0.5f, 1f) : window ? new Vector2(0f, 1f) : Vector2.zero;

        headline.color = tone;
        points.color = Note ? InkSoft : UIKit.TextSecondary;
        clueLabel.color = tone;
        clueEdge.color = tone;
        clueBack.color = new Color(tone.r, tone.g, tone.b, Note ? 0.1f : 0.05f);   // a hint of the tone: the words must stand out, not the box
        clueCount.color = pageTitle.color = On(UIKit.Accent);
        quote.color = On(UIKit.Warning);
        foreach (var t in inked)
        {
            t.color = t == wrong ? (Note ? InkSoft : UIKit.TextSecondary) : Note ? Ink : UIKit.TextPrimary;
            if (Note || noteText) MessagePopupUI.SetInkWeight(t, Note ? 0.16f : 0f);
        }
        noteText = Note;
    }

    // ---------- Motion ----------

    /// <summary>The badge pops.</summary>
    public void PlayIcon() => icon.Play();

    /// <summary><paramref name="s"/>: seconds since the card started to arrive (below 0 = not there yet).</summary>
    public void Pose(float s)
    {
        float k, tilt = Note ? NoteTilt : 0f;
        Vector3 size;
        Vector2 off = Vector2.zero;
        switch (kind)
        {
            case MistakeKind.Phone:      // slides in from the message's side, growing out of its corner
                k = Mathf.Clamp01(s / 0.32f);
                size = Vector3.one * Mathf.LerpUnclamped(0.86f, 1f, FurnitureMotion.EaseOutBack(k, 1.1f));
                off.x = 46f * (1f - FurnitureMotion.EaseOutCubic(k));
                break;
            case MistakeKind.Computer:   // a line that opens into a window
                k = Mathf.Clamp01(s / 0.3f);
                size = new Vector3(1f, Mathf.Lerp(0.02f, 1f, FurnitureMotion.EaseOutCubic(k)), 1f);
                off.x = 30f * (1f - FurnitureMotion.EaseOutCubic(k));
                break;
            default:                     // dropped onto the board, then it swings from its pin once
                k = Mathf.Clamp01(s / 0.18f);
                size = Vector3.one * Mathf.Lerp(1.14f, 1f, k * k);
                tilt += s > 0.18f ? Mathf.Sin((s - 0.18f) * 15f) * Mathf.Exp((0.18f - s) * 7f) * 1.3f : Mathf.Lerp(4f, 0f, k);
                break;
        }
        fade.alpha = Mathf.Clamp01(k * 2.5f);
        card.localScale = size;
        card.localRotation = Quaternion.Euler(0f, 0f, tilt);
        column.anchoredPosition = home + off;
    }

    /// <summary>In place, readable and still.</summary>
    public void Rest() => Pose(10f);

    /// <summary>All of it goes: 0 = still there, 1 = gone.</summary>
    public void PoseLeave(float k)
    {
        fade.alpha = 1f - k * k;
        column.anchoredPosition = home + new Vector2(90f * k * k, 0f);
        if (Note) card.localRotation = Quaternion.Euler(0f, 0f, NoteTilt - 5f * k * k);
    }

    /// <summary>Turns over to another clue.</summary>
    public void TurnTo(int i)
    {
        EndTurn();
        nextClue = i;
        turningPage = false;
        turn = 0f;
    }

    /// <summary>MORE: on to the next page, and from the last one back to the card.</summary>
    public void TurnPage()
    {
        EndTurn();
        nextPage = page < pages.Count ? page + 1 : 0;
        turningPage = true;
        turn = 0f;
    }

    void EndTurn() { if (turn < 1f) StepTurn(1f); }

    /// <summary>Moves the turning on: the old text fades out, the new one in. True while it turns.</summary>
    public bool StepTurn(float seconds)
    {
        if (turn >= 1f) return false;
        turn = Mathf.Min(1f, turn + seconds / TurnTime);
        if (turn >= 0.5f)
        {
            if (nextClue != Selected && HasClue) FillClue(nextClue);
            if (nextPage != page) { FillPage(nextPage); Stand(); }
        }
        float seen = Mathf.Abs(turn * 2f - 1f);
        pageFade.alpha = turningPage ? seen : 1f;
        clueFade.alpha = turningPage ? 1f : seen;
        return true;
    }
}
