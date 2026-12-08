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

    /// <summary>Creates the hidden view inside <paramref name="parent"/> (a vertical layout).</summary>
    public static QuestionSceneView Build(RectTransform parent)
    {
        var r = UIKit.Rect("Scene", parent);
        var v = r.gameObject.AddComponent<QuestionSceneView>();
        UIKit.AddImage(r, Frame, rounded: true).raycastTarget = false;
        UIKit.Vertical(r, 0, 0).childForceExpandHeight = false;

        var bar = UIKit.Rect("Bar", r);
        UIKit.AddImage(bar, Bar, rounded: true).raycastTarget = false;
        UIKit.Size(bar, -1, 48);
        v.icon = UIKit.Rect("Icon", bar);
        UIKit.Place(v.icon, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(60, 30));
        v.title = UIKit.Text(bar, "Title", "", 21, UIKit.Accent, TextAlignmentOptions.MidlineLeft, bold: true);
        UIKit.Stretch(v.title.rectTransform);
        v.title.margin = new Vector4(96, 0, 20, 0);

        var body = UIKit.Rect("Body", r);
        var layout = UIKit.Vertical(body, 22, 14);
        layout.childForceExpandHeight = false;
        layout.padding.left = layout.padding.right = 26;
        v.before = Paragraph(body, "Before");
        v.bubble = UIKit.Rect("Bubble", body);
        v.bubbleImage = UIKit.AddImage(v.bubble, Bar, rounded: true);
        v.bubbleImage.raycastTarget = false;
        UIKit.Vertical(v.bubble, 18, 0).padding.left = 24;
        v.quote = Paragraph(v.bubble, "Quote");
        v.after = Paragraph(body, "After");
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
        title.text = QuestionScenes.Title(kind).ToUpperInvariant();
        bubbleImage.color = kind == ActivityKind.Call ? new Color32(0x0F, 0x3D, 0x2E, 255)
                          : kind == ActivityKind.Files ? new Color32(0x4A, 0x16, 0x1C, 255) : new Color32(0x1B, 0x3A, 0x5C, 255);
        Set(before, m, parts.before);
        Set(quote, m, parts.quote);
        Set(after, m, parts.after);
        bubble.gameObject.SetActive(parts.quote.Length > 0);
        DrawIcon(kind);
    }

    public void Hide() => gameObject.SetActive(false);

    static void Set(TMP_Text text, ScamMessage m, string part)
    {
        text.gameObject.SetActive(part.Length > 0);
        if (part.Length > 0) MessageInvestigation.Bind(text, () => MessageInvestigation.MarkRich(m, InspectField.Body, part));
    }

    // ---------- Title-bar icon (simple shapes: the game font has no such symbols) ----------

    void DrawIcon(ActivityKind kind)
    {
        for (int i = icon.childCount - 1; i >= 0; i--) Destroy(icon.GetChild(i).gameObject);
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
        (round ? UIKit.AddImage(s, color, UIKit.CircleSprite) : UIKit.AddImage(s, color)).raycastTarget = false;
    }
}
