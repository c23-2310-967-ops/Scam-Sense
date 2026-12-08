using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A case question's scenario on the phone screen: a call (dark, with a moving sound wave) or a message, chat or
/// setting (light). Words that were said or sent get their own bubble. The question itself and its answers stay on
/// the decision card. Sits on top of the text-message layout and covers it while shown.
/// </summary>
public class PhoneQuestionView : MonoBehaviour
{
    static readonly Color Ink = new Color32(0x0F, 0x17, 0x2A, 255), Light = new Color32(0xF8, 0xFA, 0xFC, 255), Night = new Color32(0x0A, 0x1F, 0x1B, 255);
    static readonly float[] WaveHeights = { 14, 28, 44, 24, 36, 18, 30 };
    const float TextWidth = 424f, BiggestText = 35f, SmallestText = 20f;

    bool fitted = true;
    Image background, homeBar;
    TMP_Text clock, signal, title;
    RectTransform wave, body;
    readonly List<GameObject> blocks = new List<GameObject>();
    readonly List<TMP_Text> texts = new List<TMP_Text>();

    /// <summary>Creates the hidden view over <paramref name="screen"/>.</summary>
    public static PhoneQuestionView Build(RectTransform screen)
    {
        var r = UIKit.Rect("Question", screen);
        UIKit.Stretch(r);
        var v = r.gameObject.AddComponent<PhoneQuestionView>();
        v.background = UIKit.AddImage(r, Light, rounded: true);

        v.clock = UIKit.Text(r, "Status", "9:41", 20, Ink, bold: true);
        UIKit.Place(v.clock.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -14), new Vector2(120, 28));
        v.signal = UIKit.Text(r, "Signal", "", 18, Ink, TextAlignmentOptions.TopRight, bold: true);
        UIKit.Place(v.signal.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-30, -15), new Vector2(200, 28));

        v.title = UIKit.Text(r, "Title", "", 34, Ink, TextAlignmentOptions.Center, bold: true);
        UIKit.Place(v.title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -62), new Vector2(TextWidth, 46));
        v.wave = UIKit.Rect("Wave", r);
        UIKit.Place(v.wave, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -118), new Vector2(120, 50));
        for (int i = 0; i < WaveHeights.Length; i++)
        {
            var bar = UIKit.Rect("Bar", v.wave);
            UIKit.Place(bar, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 3) * 16, 0), new Vector2(8, WaveHeights[i]));
            UIKit.AddImage(bar, UIKit.Safe).raycastTarget = false;
        }

        v.body = UIKit.Rect("Body", r);
        v.body.anchorMin = v.body.anchorMax = v.body.pivot = new Vector2(0.5f, 1f);
        var layout = v.body.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14;
        layout.childControlWidth = layout.childControlHeight = layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var home = UIKit.Rect("HomeBar", r);
        UIKit.Place(home, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 16), new Vector2(150, 6));
        v.homeBar = UIKit.AddImage(home, Ink);
        r.gameObject.SetActive(false);
        return v;
    }

    public void Show(ScamMessage m, QuestionScenes.Scene scene, string scenario)
    {
        gameObject.SetActive(true);
        bool call = scene.Kind == ActivityKind.Call;
        Color ink = call ? UIKit.TextPrimary : Ink;
        background.color = call ? Night : Light;
        clock.color = signal.color = title.color = homeBar.color = ink;
        signal.text = scene.noSignal ? "No SIM" : "LTE  100%";
        title.text = QuestionScenes.PhoneTitle(scene);
        wave.gameObject.SetActive(call);

        foreach (var b in blocks) { b.SetActive(false); Destroy(b); }
        blocks.Clear();
        texts.Clear();
        foreach (var (text, said) in QuestionScenes.Segments(scenario, scene.quote)) AddBlock(m, text, said, ink, call);

        fitted = false;
    }

    /// <summary>Biggest text that fits. Done once the phone is on screen: layout is skipped on hidden objects.</summary>
    void Fit()
    {
        fitted = true;
        bool call = wave.gameObject.activeSelf;
        body.anchoredPosition = new Vector2(0, call ? -190f : -142f);
        body.sizeDelta = new Vector2(TextWidth, 0);
        float room = call ? 654f : 702f;   // down to the home bar
        for (float size = BiggestText; size >= SmallestText; size -= 1f)
        {
            foreach (var t in texts) t.fontSize = size;
            LayoutRebuilder.ForceRebuildLayoutImmediate(body);
            if (LayoutUtility.GetPreferredHeight(body) <= room) break;
        }
        body.sizeDelta = new Vector2(TextWidth, LayoutUtility.GetPreferredHeight(body));
    }

    public void Hide() => gameObject.SetActive(false);

    void AddBlock(ScamMessage m, string text, bool said, Color ink, bool call)
    {
        var parent = body;
        if (said)
        {
            parent = UIKit.Rect("Bubble", body);
            UIKit.AddImage(parent, call ? new Color32(0x14, 0x4D, 0x3A, 255) : new Color32(0xDB, 0xE4, 0xEF, 255), rounded: true).raycastTarget = false;
            UIKit.Vertical(parent, 18, 0);
            blocks.Add(parent.gameObject);
        }
        // Heavier face, like the phone's text messages: the phone is small and tilted in the hand.
        var t = UIKit.Text(parent, said ? "Said" : "Text", "", BiggestText, ink, bold: true);
        t.lineSpacing = 4f;
        MessageInvestigation.Bind(t, () => MessageInvestigation.MarkRich(m, InspectField.Body, text));
        texts.Add(t);
        if (!said) blocks.Add(t.gameObject);
    }

    void Update()
    {
        if (!fitted) Fit();
        if (!wave.gameObject.activeSelf || QualitySettings.GetQualityLevel() == 0) return;
        for (int i = 0; i < wave.childCount; i++)
            ((RectTransform)wave.GetChild(i)).sizeDelta = new Vector2(8f, WaveHeights[i] * (0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 5f + i * 1.7f)));
    }
}
