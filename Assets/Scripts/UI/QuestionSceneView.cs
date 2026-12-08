using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Frames a case question's scenario as what it describes (<see cref="QuestionScenes"/>): a dark window with a title
/// bar, and a speech bubble for words that were said or posted. Underlined clues work as in any investigated text.
/// </summary>
public class QuestionSceneView : MonoBehaviour
{
    static readonly Color Frame = new Color32(0x0A, 0x14, 0x26, 255), Bar = new Color32(0x13, 0x22, 0x3A, 255);

    TMP_Text title, before, quote, after;
    RectTransform icon, bubble;
    Image bubbleImage;

    // Motion (CaseReviewAnimator drives the reveal)
    ActivityKind kind;
    RectTransform self, address, body, loadBar, dots;
    CanvasGroup selfFade, bodyFade, bubbleFade;
    readonly List<RectTransform> shapes = new List<RectTransform>();
    readonly List<float> shapeHeights = new List<float>();
    float reveal = 1f;

    /// <summary>Creates the hidden view inside <paramref name="parent"/> (a vertical layout).</summary>
    public static QuestionSceneView Build(RectTransform parent)
    {
        var r = UIKit.Rect("Scene", parent);
        var v = r.gameObject.AddComponent<QuestionSceneView>();
        v.self = r;
        v.selfFade = r.gameObject.AddComponent<CanvasGroup>();
        UIKit.AddImage(r, Frame, rounded: true).raycastTarget = false;
        UIKit.Vertical(r, 0, 0).childForceExpandHeight = false;

        var bar = UIKit.Rect("Bar", r);
        UIKit.AddImage(bar, Bar, rounded: true).raycastTarget = false;
        UIKit.Size(bar, -1, 48);
        v.icon = UIKit.Rect("Icon", bar);
        UIKit.Place(v.icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(60, 30));
        v.address = UIKit.Rect("Address", bar);   // web pages: the title sits in an address bar
        UIKit.Stretch(v.address);
        v.address.offsetMin = new Vector2(84, 7);
        v.address.offsetMax = new Vector2(-12, -7);
        UIKit.AddImage(v.address, Frame, rounded: true).raycastTarget = false;
        v.title = UIKit.Text(bar, "Title", "", 21, UIKit.Accent, TextAlignmentOptions.MidlineLeft, bold: true);
        UIKit.Stretch(v.title.rectTransform);
        v.title.margin = new Vector4(96, 0, 20, 0);

        var body = v.body = UIKit.Rect("Body", r);
        v.bodyFade = body.gameObject.AddComponent<CanvasGroup>();
        var layout = UIKit.Vertical(body, 22, 14);
        layout.childForceExpandHeight = false;
        layout.padding.left = layout.padding.right = 26;
        v.before = Paragraph(body, "Before");
        v.bubble = UIKit.Rect("Bubble", body);
        v.bubbleImage = UIKit.AddImage(v.bubble, Bar, rounded: true);
        v.bubbleImage.raycastTarget = false;
        UIKit.Vertical(v.bubble, 18, 0).padding.left = 24;
        v.bubbleFade = v.bubble.gameObject.AddComponent<CanvasGroup>();
        v.quote = Paragraph(v.bubble, "Quote");
        v.after = Paragraph(body, "After");
        v.BuildMotion(bar);
        r.gameObject.SetActive(false);
        return v;
    }

    static TMP_Text Paragraph(RectTransform parent, string name)
    {
        var t = UIKit.Text(parent, name, "", 26, UIKit.TextPrimary);
        t.lineSpacing = 8f;
        return t;
    }

    public void Show(ScamMessage m, ActivityKind kind, QuestionScenes.Parts parts)
    {
        gameObject.SetActive(true);
        this.kind = kind;
        title.text = QuestionScenes.Title(kind).ToUpperInvariant();
        address.gameObject.SetActive(kind == ActivityKind.Browser || kind == ActivityKind.Form);
        bubbleImage.color = kind == ActivityKind.Call ? new Color32(0x0F, 0x3D, 0x2E, 255)
                          : kind == ActivityKind.Files ? new Color32(0x4A, 0x16, 0x1C, 255) : new Color32(0x1B, 0x3A, 0x5C, 255);
        Set(before, m, parts.before);
        Set(quote, m, parts.quote);
        Set(after, m, parts.after);
        bubble.gameObject.SetActive(parts.quote.Length > 0);
        DrawIcon(kind);
        SetReveal(1f);
    }

    public void SetTextSize(float size) => before.fontSize = quote.fontSize = after.fontSize = size;

    public void Hide() => gameObject.SetActive(false);

    static void Set(TMP_Text text, ScamMessage m, string part)
    {
        text.gameObject.SetActive(part.Length > 0);
        if (part.Length > 0) MessageInvestigation.Bind(text, () => MessageInvestigation.MarkRich(m, InspectField.Body, part));
    }

    // ---------- Motion ----------

    void BuildMotion(RectTransform bar)
    {
        loadBar = UIKit.Rect("LoadBar", bar);   // page loading, under the title bar
        loadBar.anchorMin = loadBar.anchorMax = loadBar.pivot = Vector2.zero;
        UIKit.AddImage(loadBar, UIKit.Accent).raycastTarget = false;

        dots = UIKit.Rect("Typing", self);   // "someone is typing"
        dots.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        UIKit.Place(dots, new Vector2(0, 1), new Vector2(0, 1), new Vector2(26, -70), new Vector2(104, 48));
        UIKit.AddImage(dots, new Color32(0x1B, 0x3A, 0x5C, 255), rounded: true).raycastTarget = false;
        for (int i = 0; i < 3; i++)
        {
            var d = UIKit.Rect("Dot", dots);
            UIKit.Place(d, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28 + i * 24, 0), new Vector2(13, 13));
            UIKit.AddImage(d, UIKit.TextPrimary, UIKit.CircleSprite).raycastTarget = false;
        }
    }

    /// <summary>
    /// How far the scene has come to life (0-1), each kind in its own way: a call rings, a chat types, a page loads,
    /// Wi-Fi searches, a mail slides in, a computer screen flickers on. 1 = at rest.
    /// </summary>
    public void SetReveal(float k)
    {
        reveal = k = Mathf.Clamp01(k);
        bool chat = kind == ActivityKind.Chat || kind == ActivityKind.Social;
        bool page = kind == ActivityKind.Browser || kind == ActivityKind.Form;
        float frame = Mathf.Clamp01(k / 0.12f), tilt = 0f;
        float content = Out((k - 0.5f) / 0.35f);   // most kinds: something happens first, then the words
        var slide = Vector3.one;

        if (kind == ActivityKind.Call && k < 0.5f) tilt = Mathf.Sin(k * 110f) * 1.1f * Mathf.Clamp01((0.5f - k) * 8f);
        else if (kind == ActivityKind.Files && ((k > 0.2f && k < 0.28f) || (k > 0.42f && k < 0.48f))) frame = 0.35f;   // two soft flickers, never more: fast flashing is unsafe for some players
        else if (kind == ActivityKind.Email || kind == ActivityKind.Evidence)
        {
            content = Out((k - 0.15f) / 0.6f);
            slide = new Vector3(1f, Mathf.Lerp(0.2f, 1f, content), 1f);   // unfolds like a letter
        }

        selfFade.alpha = frame;
        self.localRotation = Quaternion.Euler(0f, 0f, tilt);
        bodyFade.alpha = content;
        body.localScale = slide;

        // Spoken or posted words pop out last, from the side of the person saying them.
        float pop = Mathf.Clamp01((k - 0.65f) / 0.35f);
        bubbleFade.alpha = Mathf.Clamp01(pop * 3f);
        bubble.localScale = Vector3.one * (pop >= 1f ? 1f : Mathf.Lerp(0.85f, 1f, pop) + Mathf.Sin(pop * Mathf.PI) * 0.04f);

        loadBar.gameObject.SetActive(page && k < 1f);
        if (page) loadBar.sizeDelta = new Vector2(((RectTransform)loadBar.parent).rect.width * Out(k / 0.6f), 5f);
        bool typing = chat && k > 0.05f && k < 0.5f;
        dots.gameObject.SetActive(typing);
        if (typing)
            for (int i = 0; i < 3; i++)
                ((RectTransform)dots.GetChild(i)).anchoredPosition = new Vector2(28 + i * 24, Mathf.Max(0f, Mathf.Sin(k * 30f - i * 0.9f)) * 9f);

        if (kind == ActivityKind.Network)
            for (int i = 0; i < shapes.Count; i++)
                shapes[i].localScale = new Vector3(1f, Out((k - 0.1f - i * 0.13f) / 0.15f), 1f);
    }

    static float Out(float k) => 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 3f);

    /// <summary>A call's sound wave keeps moving while the question is open.</summary>
    void Update()
    {
        if (kind != ActivityKind.Call || QualitySettings.GetQualityLevel() == 0) return;
        float speed = reveal < 1f ? 16f : 5f;
        for (int i = 0; i < shapes.Count; i++)
            shapes[i].sizeDelta = new Vector2(5f, shapeHeights[i] * (0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * speed + i * 1.7f)));
    }

    // ---------- Title-bar icon (simple shapes: the game font has no such symbols) ----------

    void DrawIcon(ActivityKind kind)
    {
        for (int i = icon.childCount - 1; i >= 0; i--) Destroy(icon.GetChild(i).gameObject);
        shapes.Clear();
        shapeHeights.Clear();
        switch (kind)
        {
            case ActivityKind.Call:   // sound wave
                float[] wave = { 10, 20, 30, 16, 24, 12 };
                for (int i = 0; i < wave.Length; i++) Shape(4 + i * 9, 0, 5, wave[i], UIKit.Safe);
                break;
            case ActivityKind.Browser:
            case ActivityKind.Form:   // window buttons
                Shape(6, 0, 13, 13, UIKit.Danger, true);
                Shape(25, 0, 13, 13, UIKit.Warning, true);
                Shape(44, 0, 13, 13, UIKit.Safe, true);
                break;
            case ActivityKind.Chat:
            case ActivityKind.Social:   // person and two lines
                Shape(4, 0, 24, 24, UIKit.Accent, true);
                Shape(34, 6, 24, 5, UIKit.TextPrimary);
                Shape(34, -6, 16, 5, UIKit.TextSecondary);
                break;
            case ActivityKind.Network:   // signal bars
                for (int i = 0; i < 4; i++) Shape(10 + i * 11, -13 + (7 + i * 6) * 0.5f, 7, 7 + i * 6, UIKit.Accent);
                break;
            default:   // a page with lines
                Shape(16, 0, 26, 30, UIKit.TextPrimary);
                for (int i = 0; i < 3; i++) Shape(20, 8 - i * 8, i == 2 ? 11 : 18, 3, Bar);
                break;
        }
    }

    void Shape(float x, float y, float w, float h, Color color, bool round = false)
    {
        var s = UIKit.Rect("Shape", icon);
        UIKit.Place(s, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(x, y), new Vector2(w, h));
        shapes.Add(s);
        shapeHeights.Add(h);
        (round ? UIKit.AddImage(s, color, UIKit.CircleSprite) : UIKit.AddImage(s, color)).raycastTarget = false;
    }
}
