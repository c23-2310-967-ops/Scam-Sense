using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Message investigation inside the normal gameplay. While a message with investigation data is open on its
/// presenter (phone pop-up or computer), the presenter's texts show clickable details (see <see cref="Bind"/> and
/// <see cref="Mark"/>). Inspecting a detail shows a finding card on screen and, if the detail is a key clue, counts
/// it as found. The verdict is given with the presenter's SCAM / LEGITIMATE buttons; QuizManager then calls
/// <see cref="Submit"/> and the presenter's feedback includes <see cref="FeedbackFor"/> (the key clues found and
/// missed). Scoring is unchanged.
///
/// Created by QuizManager at runtime (no Inspector setup). Messages without investigation data behave exactly
/// as before. Links are never opened.
/// </summary>
public class MessageInvestigation : MonoBehaviour
{
    public static MessageInvestigation Active { get; private set; }

    /// <summary>Response time pauses briefly after each newly inspected detail (reading the finding is free).</summary>
    public static bool PausesTimer => Active != null && Active.session != null && Time.time < Active.pauseUntil;
    const float ReadingAllowance = 6f;
    static readonly string DefaultHint = $"Click or tap the <color=#7DD3FC><u>highlighted details</u></color> to inspect them";

    const string HexLink = "#7DD3FC", HexClue = "#FBBF24", HexSeen = "#C9D4E3";
    static readonly Color Muted = new Color32(0xC9, 0xD4, 0xE3, 255);

    InvestigationSession session;
    IInvestigationDock dock;

    /// <summary>The open message's investigation (null when nothing is investigated). Read by the follow-up checklist.</summary>
    public InvestigationSession Session => session;
    float pauseUntil;
    readonly List<(TMP_Text text, Func<string> build)> binds = new List<(TMP_Text, Func<string>)>();

    RectTransform root, card, linkBox;
    TMP_Text hint, cardLabel, cardStatus, cardFinding, linkText;

    void Awake()
    {
        Active = this;
        Build();
        Hide();
    }

    void OnDestroy()
    {
        if (Active == this) Active = null;
        InteractionGate.RemoveEscapeHandler(this);
    }

    // ---------- Lifecycle (called by QuizManager) ----------

    /// <summary>
    /// A message is investigated when it carries investigation data: emails, web pages and texts with clickable
    /// details, interactive activities, and the Level 1 tutorial questions. Case-terminal reports never are.
    /// Messages without data behave exactly as before.
    /// </summary>
    public static bool Investigates(ScamMessage msg) =>
        msg != null && msg.HasInvestigation && msg.channel != MessageChannel.Case;

    /// <summary>The level being played (null outside a level).</summary>
    static LevelDefinition QuizLevel
    {
        get
        {
            if (cachedQuiz == null) cachedQuiz = FindFirstObjectByType<QuizManager>();
            return cachedQuiz != null ? cachedQuiz.Level : null;
        }
    }
    static QuizManager cachedQuiz;

    /// <summary>A message is being opened. Call before the presenter shows it, so its texts bind as clickable.</summary>
    public void Begin(ScamMessage msg, IInvestigationDock dockArea = null)
    {
        End();
        if (!Investigates(msg)) return;
        dock = dockArea;
        foreach (var p in InvestigationSession.Validate(msg)) Debug.LogWarning($"Investigation data of '{msg.id}': {p}");
        session = new InvestigationSession(msg);
        pauseUntil = 0f;
        root.gameObject.SetActive(true);
        hint.gameObject.SetActive(!msg.HasActivity);   // activities carry their own instruction
        ShowCard(false);
    }

    /// <summary>The player answered with the presenter's buttons: evaluate the clues once.</summary>
    public void Submit(ScamMessage msg, MessageVerdict verdict)
    {
        if (session == null || session.Message != msg || session.Submitted) return;
        session.Submit(verdict);
        ShowCard(false);
        hint.gameObject.SetActive(false);
    }

    /// <summary>The message is finished (feedback closed).</summary>
    public void End()
    {
        session = null;
        dock = null;
        binds.Clear();
        Hide();
    }

    void Hide()
    {
        if (root == null) return;
        root.gameObject.SetActive(false);
        InteractionGate.RemoveEscapeHandler(this);
    }

    // ---------- Layout: dock next to the presenter's content ----------

    void LateUpdate()
    {
        if (session == null || root == null || !root.gameObject.activeSelf) return;
        var canvas = root.GetComponent<Canvas>();
        float scale = canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        if (dock != null && dock.TryGetDockArea(out var area) && area.width / scale >= 320f && area.height / scale >= 300f)
            Layout(new Rect(area.x / scale, area.y / scale, area.width / scale, area.height / scale));
        else
            Layout(null);
        hint.enabled = !(dock is IPresenterTiming timing) || timing.TimerRunning;   // not while the case sheet or phone is still arriving
        // The computer keeps its hint off the inbox rows.
        if (dock != null && dock.TryGetHintArea(out var spot))
            Put(hint.rectTransform, spot.x / scale, spot.center.y / scale + 14f, spot.width / scale, 28f);
    }

    /// <summary>Places the hint and the finding card inside <paramref name="area"/> (canvas units), or on the right of the screen.</summary>
    void Layout(Rect? area)
    {
        if (area.HasValue)
        {
            var a = area.Value;
            float w = Mathf.Min(a.width, 540f), x = a.x + (a.width - w) * 0.5f, top = a.yMax;
            Put(hint.rectTransform, x, top, w, 28f);
            Put(card, x, top - 40f, w, -1f);
        }
        else
        {
            Dock(hint.rectTransform, new Vector2(-28, 190), new Vector2(520, 30), new Vector2(1, 0));
            Dock(card, new Vector2(-28, 170), new Vector2(520, card.sizeDelta.y), new Vector2(1, 1));
        }
    }

    static void Put(RectTransform r, float x, float top, float width, float height)
    {
        r.anchorMin = r.anchorMax = Vector2.zero;
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, top);
        r.sizeDelta = new Vector2(width, height >= 0f ? height : r.sizeDelta.y);
    }

    static void Dock(RectTransform r, Vector2 pos, Vector2 size, Vector2 pivot)
    {
        r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f);
        r.pivot = pivot;
        r.anchoredPosition = pos;
        r.sizeDelta = size;
    }

    /// <summary>Screen-pixel rectangle of a UI element (overlay or world-space canvas).</summary>
    public static bool ScreenRect(RectTransform rt, out Rect rect)
    {
        rect = default;
        var canvas = rt != null ? rt.GetComponentInParent<Canvas>() : null;
        if (canvas == null) return false;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;   // e.g. the 3D phone's screen has no camera assigned
        if (canvas.renderMode != RenderMode.ScreenSpaceOverlay && cam == null) return false;
        rt.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (var c in corners)
        {
            Vector2 s = RectTransformUtility.WorldToScreenPoint(cam, c);
            min = Vector2.Min(min, s); max = Vector2.Max(max, s);
        }
        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return rect.width > 0f && rect.height > 0f;
    }
    static readonly Vector3[] corners = new Vector3[4];

    // ---------- Text binding for presenters ----------

    /// <summary>
    /// Sets a presenter text from <paramref name="build"/>. While the message is being investigated, the text is
    /// rebuilt after every inspection (so inspected details change colour) and its links are clickable.
    /// </summary>
    public static void Bind(TMP_Text text, Func<string> build)
    {
        if (text == null || build == null) return;
        // The link colours are tuned for the dark panels. On a light screen (phone, mail app: dark ink text)
        // they would be pale on pale, so use darker shades of the same colours there.
        if (OnLightSurface(text)) { var raw = build; build = () => ForLightSurface(raw()); }
        text.text = build();
        var a = Active;
        if (a == null || a.session == null) return;
        a.binds.Add((text, build));
        var link = text.GetComponent<InvestigationLinkText>();
        if (link == null) link = text.gameObject.AddComponent<InvestigationLinkText>();
        link.clicked = id => { if (Active != null) Active.Inspect(id); };
        text.raycastTarget = true;
    }

    /// <summary>Dark text colour = the text sits on a light background.</summary>
    static bool OnLightSurface(TMP_Text text)
    {
        Color c = text.color;
        return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b < 0.35f;
    }

    /// <summary>Same meaning, readable on white: cyan → deep blue, gold → dark amber, greys → slate.</summary>
    static string ForLightSurface(string rich) => string.IsNullOrEmpty(rich) ? rich : rich
        .Replace("=" + HexLink, "=#0369A1")
        .Replace("=" + HexClue, "=#B45309")
        .Replace("=" + HexSeen, "=#475569")
        .Replace("=#94A3B8", "=#64748B");

    /// <summary>
    /// Rich text for one field of <paramref name="msg"/>: literal text (never parsed as tags), with the
    /// inspectable details of that field as underlined links when the message is being investigated.
    /// Not yet inspected = cyan; inspected clue = gold with ★; inspected neutral detail = grey with ✓.
    /// </summary>
    public static string Mark(ScamMessage msg, InspectField field, string text) => Mark(msg, field, null, text);

    /// <summary><see cref="Mark"/> for one item of an interactive activity (inspectables with that <c>part</c>).</summary>
    public static string MarkActivity(ScamMessage msg, ActivityItem item) =>
        item == null ? "" : Mark(msg, InspectField.Activity, item.key, item.text);

    static string Mark(ScamMessage msg, InspectField field, string partKey, string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var a = Active;
        var s = a != null && a.session != null && a.session.Message == msg ? a.session : null;
        if (s == null) return Literal(text);

        // Find each inspectable's span in this field (whole field when no match is given).
        var spans = new List<(int start, int length, MessageInspectable part)>();
        foreach (var p in msg.inspectables)
        {
            if (p.field != field || (field == InspectField.Activity && p.part != partKey)) continue;
            int start = string.IsNullOrEmpty(p.match) ? 0 : text.IndexOf(p.match, StringComparison.Ordinal);
            int length = string.IsNullOrEmpty(p.match) ? text.Length : p.match.Length;
            if (start < 0) continue;
            if (spans.Exists(o => start < o.start + o.length && o.start < start + length)) continue;   // no overlaps
            spans.Add((start, length, p));
        }
        spans.Sort((x, y) => x.start.CompareTo(y.start));

        var sb = new StringBuilder();
        int i = 0;
        foreach (var (start, length, part) in spans)
        {
            sb.Append(Literal(text.Substring(i, start - i)));
            bool seen = s.WasInspected(part.id);
            bool clue = seen && !string.IsNullOrEmpty(part.clueId);
            string color = !seen ? HexLink : clue ? HexClue : HexSeen;
            sb.Append($"<link=\"{part.id}\"><color={color}><u>{Literal(text.Substring(start, length))}</u></color></link>");
            if (seen) sb.Append(clue ? $"<color={HexClue}><size=75%> ★</size></color>" : "<color=#94A3B8><size=75%> ✓</size></color>");
            i = start + length;
        }
        sb.Append(Literal(text.Substring(i)));
        return sb.ToString();
    }

    /// <summary>
    /// Like <see cref="Mark"/>, for a field that is already rich text (case-question scenarios use &lt;b&gt; and
    /// &lt;noparse&gt;): the text is kept as written and only the inspectable phrases become underlined links.
    /// Match phrases must be plain words (not across tags); a match inside a tag is skipped.
    /// </summary>
    public static string MarkRich(ScamMessage msg, InspectField field, string richText)
    {
        if (string.IsNullOrEmpty(richText)) return "";
        var a = Active;
        var s = a != null && a.session != null && a.session.Message == msg ? a.session : null;
        if (s == null) return richText;

        var spans = new List<(int start, int length, MessageInspectable part)>();
        foreach (var p in msg.inspectables)
        {
            if (p.field != field || string.IsNullOrEmpty(p.match)) continue;
            int start = richText.IndexOf(p.match, StringComparison.Ordinal);
            if (start < 0 || InsideTag(richText, start)) continue;
            if (spans.Exists(o => start < o.start + o.length && o.start < start + p.match.Length)) continue;
            spans.Add((start, p.match.Length, p));
        }
        spans.Sort((x, y) => x.start.CompareTo(y.start));

        var sb = new StringBuilder();
        int i = 0;
        foreach (var (start, length, part) in spans)
        {
            sb.Append(richText, i, start - i);
            bool seen = s.WasInspected(part.id);
            bool clue = seen && !string.IsNullOrEmpty(part.clueId);
            string color = !seen ? HexLink : clue ? HexClue : HexSeen;
            sb.Append($"<link=\"{part.id}\"><color={color}><u>{richText.Substring(start, length)}</u></color></link>");
            if (seen) sb.Append(clue ? $"<color={HexClue}><size=75%> ★</size></color>" : "<color=#94A3B8><size=75%> ✓</size></color>");
            i = start + length;
        }
        sb.Append(richText, i, richText.Length - i);
        return sb.ToString();
    }

    /// <summary>True if position <paramref name="at"/> is inside a "&lt;...&gt;" tag.</summary>
    static bool InsideTag(string s, int at)
    {
        int open = s.LastIndexOf('<', at), close = s.LastIndexOf('>', at);
        return open > close && s.IndexOf('>', at) >= 0 && !s.Substring(open).StartsWith("<noparse><</noparse>");
    }

    static string Literal(string s) => string.IsNullOrEmpty(s) ? "" : "<noparse>" + s.Replace("</noparse>", "") + "</noparse>";

    /// <summary>Clue summary appended to the presenter's feedback explanation ("" if the message wasn't investigated).</summary>
    public static string FeedbackFor(ScamMessage msg)
    {
        var a = Active;
        var r = a != null && a.session != null && a.session.Message == msg ? a.session.Evaluation : null;
        if (r == null || r.KeyTotal == 0) return "";
        string Names(List<MessageEvidence> l) => string.Join(", ", l.ConvertAll(c => c.title));
        var sb = new StringBuilder();
        sb.Append($"\n\n<color={UIKit.HexAccent}><b>CLUES YOU FOUND</b></color>   <b>{r.found.Count} of {r.KeyTotal}</b> key clues");
        if (r.missed.Count > 0) sb.Append($"\n<color={UIKit.HexDanger}>✗ Missed:</color> {Names(r.missed)}");
        return sb.ToString();
    }

    // ---------- Inspecting ----------

    /// <summary>Inspects a detail by id (what clicking its underlined words does).</summary>
    public void Inspect(string id)
    {
        if (session == null) return;
        var outcome = session.Inspect(id, out var part, out var clue, out bool first);
        if (outcome == InvestigationSession.InspectOutcome.Unknown) return;
        if (first && !session.Submitted) pauseUntil = Time.time + ReadingAllowance;
        hint.gameObject.SetActive(false);   // the player has found the highlighted details; free the space for the card
        foreach (var (text, build) in binds) if (text != null) text.text = build();

        // Activities show the finding on their own evidence board.
        if (dock is IInvestigationInline inline && inline.ShowFinding(session.Message, part, clue, outcome))
        {
            ShowCard(false);
            return;
        }

        cardLabel.text = part.label;
        cardStatus.text =
            session.Submitted ? $"<color={HexSeen}>ANSWER GIVEN  ·  REVIEWING</color>" :
            outcome == InvestigationSession.InspectOutcome.NewClue ? $"<color={UIKit.HexSafe}>★ KEY CLUE FOUND</color>\n<b>{clue.title}</b>" :
            outcome == InvestigationSession.InspectOutcome.KnownClue ? $"<color={UIKit.HexAccent}>KEY CLUE  ·  ALREADY FOUND</color>  ·  {clue.title}" :
            $"<color={HexSeen}>✓ CHECKED  ·  NOT EVIDENCE ON ITS OWN</color>";
        cardFinding.text = part.finding;
        linkBox.gameObject.SetActive(part.IsLink);
        if (part.IsLink)
        {
            string address = !string.IsNullOrEmpty(part.linkAddress) ? part.linkAddress : session.Message.link;
            linkText.text = $"<b>SIMULATED LINK  ·  NOT OPENED</b>\n<color={HexLink}>{Literal(address)}</color>";
        }
        ShowCard(true);
    }

    void ShowCard(bool on)
    {
        card.gameObject.SetActive(on);
        InteractionGate.RemoveEscapeHandler(this);
        if (on) InteractionGate.PushEscapeHandler(this, OnEscape);
    }

    bool OnEscape()
    {
        if (!card.gameObject.activeSelf) return false;
        ShowCard(false);
        return true;
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "Investigation Canvas", 35);   // above the HUD and phone pop-up, below results

        hint = UIKit.Text(root, "Hint", DefaultHint, 19, Muted, TextAlignmentOptions.BottomRight);
        UIKit.Place(hint.rectTransform, new Vector2(1, 0.5f), new Vector2(1, 0f), new Vector2(-28, 190), new Vector2(520, 30));

        // Finding card: what the inspected detail shows (and, for links, where it really goes)
        card = UIKit.Rect("FindingCard", root);
        UIKit.Place(card, new Vector2(1, 0.5f), new Vector2(1, 1f), new Vector2(-28, 170), new Vector2(520, 0));
        UIKit.PanelImage(card);
        UIKit.AccentStrip(card, null, 6f);
        var cv = UIKit.Vertical(card, 22, 8);
        cv.padding.left = 30;
        cv.childForceExpandHeight = false;
        UIKit.FitHeight(card);
        var head = UIKit.Rect("Head", card);
        var hh = UIKit.Horizontal(head, 8, TextAnchor.MiddleLeft);
        hh.childForceExpandWidth = false;
        UIKit.Size(head, -1, 40);
        cardLabel = UIKit.Text(head, "Label", "", 26, UIKit.Accent, TextAlignmentOptions.MidlineLeft, bold: true);
        UIKit.Size(cardLabel, TouchMode.On ? 150 : 360, 40).flexibleWidth = 1f;
        var close = UIKit.Button(head, "×", () => ShowCard(false), UIKit.Secondary, 30);
        UIKit.Size(close, 44, 40);
        close.transform.Find("Accent")?.gameObject.SetActive(false);
        cardStatus = UIKit.Text(card, "Status", "", 19, UIKit.TextPrimary, bold: true);
        linkBox = UIKit.Rect("LinkBox", card);
        UIKit.AddImage(linkBox, new Color(0.02f, 0.05f, 0.09f, 1f), rounded: true).raycastTarget = false;
        UIKit.Vertical(linkBox, 14, 4).childForceExpandHeight = false;
        linkText = UIKit.Text(linkBox, "Address", "", 18, UIKit.TextPrimary);
        cardFinding = UIKit.Text(card, "Finding", "", 22, UIKit.TextPrimary);
        cardFinding.lineSpacing = 4f;
    }
}
