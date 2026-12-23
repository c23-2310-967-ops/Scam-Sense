using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Presents a case question: the sheet drops onto the desk, its scene comes to life (<see cref="QuestionSceneView"/>)
/// or a scanner line reads it, then the question and the answers arrive one by one. After answering, a stamp lands
/// on the sheet. Runs on unscaled time; a click or E skips it; the lowest quality level (reduced effects) has no motion.
/// It only moves, tilts and fades what the layout already placed, and always puts it back.
/// </summary>
public class CaseReviewAnimator : MonoBehaviour
{
    const float Land = 0.3f, Settle = 0.55f, SceneStart = 0.42f, SceneTime = 0.8f, ScanTime = 0.55f, ChoiceGap = 0.08f, PartTime = 0.24f;

    /// <summary>One animated element. Its resting place is whatever the layout last gave it.</summary>
    public class Part
    {
        readonly RectTransform rt;
        readonly CanvasGroup fade;
        Vector2 rest, placed;

        public Part(RectTransform rt)
        {
            this.rt = rt;
            if (!rt.TryGetComponent(out fade)) fade = rt.gameObject.AddComponent<CanvasGroup>();
            rest = placed = rt.anchoredPosition;
        }

        public void Set(float alpha, Vector2 offset, float tilt = 0f, float scale = 1f)
        {
            if (rt == null) return;
            if (rt.anchoredPosition != placed) rest = rt.anchoredPosition;   // laid out again meanwhile
            rt.anchoredPosition = rest + offset;
            placed = rt.anchoredPosition;
            rt.localRotation = Quaternion.Euler(0f, 0f, tilt);
            rt.localScale = new Vector3(scale, scale, 1f);
            fade.alpha = alpha;
        }

        public void Reset() => Set(1f, Vector2.zero);
    }

    CanvasGroup screen;
    RectTransform sheetRect, cardRect, questionRect;
    QuestionSceneView scene;
    Part sheet, card, question;
    readonly List<Part> choices = new List<Part>();

    RectTransform scan, stamp;
    CanvasGroup stampFade;
    Image stampEdge;
    TMP_Text stampText;
    Coroutine intro, stamping, release;

    const float StampWait = 0.2f, StampFall = 0.16f;
    /// <summary>Seconds from <see cref="Stamp"/> until it hits the sheet.</summary>
    public const float StampLands = StampWait + StampFall;

    static bool ReducedEffects => QualitySettings.GetQualityLevel() == 0;

    /// <summary>True until the answers are on screen (the response timer waits for it).</summary>
    public bool Playing => intro != null;

    public void Init(CanvasGroup screen, RectTransform sheet, RectTransform question, QuestionSceneView scene, RectTransform card)
    {
        this.screen = screen;
        sheetRect = sheet;
        questionRect = question;
        this.scene = scene;
        cardRect = card;
        BuildScan();
        BuildStamp();
    }

    // ---------- Opening ----------

    /// <summary>Plays the opening. Call it once the question is laid out.</summary>
    public void Play(IEnumerable<RectTransform> answerButtons)
    {
        Finish();
        HideStamp();
        screen.alpha = 1f;
        if (ReducedEffects || !isActiveAndEnabled) return;

        sheet = new Part(sheetRect);
        card = new Part(cardRect);
        question = new Part(questionRect);
        choices.Clear();
        foreach (var b in answerButtons) choices.Add(new Part(b));
        screen.blocksRaycasts = false;   // a click now skips the opening; it must not also pick an answer
        Pose(0f);
        FurnitureSounds.Play(FurnitureSounds.Clip(FurnitureSounds.Kind.PaperRustle), Ear, 0.7f);
        intro = StartCoroutine(Intro());
    }

    /// <summary>Jumps to the end: everything at rest and readable.</summary>
    public void Finish()
    {
        if (intro == null) return;
        StopCoroutine(intro);
        intro = null;
        sheet.Reset();
        card.Reset();
        question.Reset();
        foreach (var c in choices) c.Reset();
        scan.gameObject.SetActive(false);
        scene.SetReveal(1f);
        if (release != null) StopCoroutine(release);
        release = null;
        if (isActiveAndEnabled) release = StartCoroutine(ReleaseClicks());
        else screen.blocksRaycasts = true;
    }

    void OnDisable()
    {
        Finish();
        HideStamp();
        release = null;
        if (screen != null) screen.blocksRaycasts = true;
    }

    /// <summary>Answers become clickable after the skipping click is over.</summary>
    IEnumerator ReleaseClicks()
    {
        do yield return null;
        while (TouchMode.PointerHeld);
        screen.blocksRaycasts = true;
        release = null;
    }

    bool HasScene => scene.gameObject.activeSelf;
    float SceneEnd => SceneStart + (HasScene ? SceneTime : ScanTime);
    float AnswersStart => SceneEnd - 0.1f;

    IEnumerator Intro()
    {
        float end = AnswersStart + 0.12f + choices.Count * ChoiceGap + PartTime;
        bool landed = false;
        for (float t = 0f; t < end; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            Pose(t);
            if (!landed && t >= Land)
            {
                landed = true;
                FurnitureSounds.Play(FurnitureSounds.Clip(FurnitureSounds.Kind.DrawerShut), Ear, 0.55f);
            }
            yield return null;
            if (t > 0.1f && SkipPressed()) break;   // not the press that opened the question
        }
        Finish();
    }

    static bool SkipPressed() =>
        TouchMode.PointerPressedThisFrame ||
        (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

    void Pose(float t)
    {
        // The sheet is tossed in from below, lands, and rocks once.
        float fall = EaseOut(t / Land);
        float rock = t < Land ? 0f : Mathf.Sin((t - Land) / (Settle - Land) * Mathf.PI) * Mathf.Clamp01((Settle - t) / (Settle - Land));
        sheet.Set(Mathf.Clamp01(t / 0.12f), new Vector2(-90f, -420f) * (1f - fall), Mathf.Lerp(-11f, 0f, fall) + rock * 1.4f,
                  Mathf.Lerp(1.18f, 1f, fall) - rock * 0.012f);

        float seen = Mathf.Clamp01((t - SceneStart) / (SceneEnd - SceneStart));
        if (HasScene) scene.SetReveal(seen);
        else PoseScan(seen);

        float q = HasScene ? EaseOut((t - SceneEnd + 0.25f) / PartTime) : EaseOut(seen * 1.4f);
        question.Set(q, new Vector2(0f, -14f * (1f - q)));

        float c = EaseOut((t - AnswersStart) / PartTime);
        card.Set(c, new Vector2(150f * (1f - c), 0f));
        for (int i = 0; i < choices.Count; i++)
        {
            float k = EaseOut((t - AnswersStart - 0.12f - i * ChoiceGap) / PartTime);
            choices[i].Set(k, new Vector2(70f * (1f - k), 0f));
        }
    }

    void PoseScan(float k)
    {
        bool on = k > 0f && k < 1f;
        if (scan.gameObject.activeSelf != on) scan.gameObject.SetActive(on);
        if (on) scan.anchoredPosition = new Vector2(0f, -Mathf.Lerp(62f, sheetRect.rect.height - 8f, k));
    }

    static float EaseOut(float k) => 1f - Mathf.Pow(1f - Mathf.Clamp01(k), 3f);
    static Vector3 Ear => Camera.main != null ? Camera.main.transform.position : Vector3.zero;

    // ---------- Stamp ----------

    /// <summary>Stamps the answered case.</summary>
    public void Stamp(bool solved)
    {
        Color ink = solved ? new Color32(0x15, 0x80, 0x3D, 255) : new Color32(0xB9, 0x1C, 0x1C, 255);
        stampEdge.color = stampText.color = ink;
        stampText.text = solved ? "CORRECT" : "INCORRECT";   // same words as the answer feedback popup
        HideStamp();
        stamp.gameObject.SetActive(true);
        stamp.SetAsLastSibling();
        if (ReducedEffects || !isActiveAndEnabled) { PoseStamp(1f); return; }
        PoseStamp(0f);
        stamping = StartCoroutine(StampDown());
    }

    public void HideStamp()
    {
        if (stamping != null) StopCoroutine(stamping);
        stamping = null;
        if (stamp != null) stamp.gameObject.SetActive(false);
    }

    IEnumerator StampDown()
    {
        for (float t = 0f; t < StampWait; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f)) yield return null;   // after the answer sound starts
        for (float t = 0f; t < StampFall; t += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
        {
            PoseStamp(t / StampFall);
            yield return null;
        }
        PoseStamp(1f);
        FurnitureSounds.Play(FurnitureSounds.Clip(FurnitureSounds.Kind.LidThump), Ear, 0.7f);
        stamping = null;
    }

    void PoseStamp(float k)
    {
        stampFade.alpha = Mathf.Clamp01(k * 1.5f);
        float s = Mathf.Lerp(2.4f, 1f, k * k);
        stamp.localScale = new Vector3(s, s, 1f);
        stamp.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-22f, -9f, k));
    }

    // ---------- Build ----------

    void BuildScan()
    {
        scan = Overlay("ScanLine");
        scan.anchorMin = new Vector2(0f, 1f);
        scan.anchorMax = new Vector2(1f, 1f);
        scan.sizeDelta = new Vector2(-12f, 5f);
        UIKit.AddImage(scan, UIKit.Accent).raycastTarget = false;
        for (int i = 1; i <= 3; i++)   // light trailing behind the line
        {
            var glow = UIKit.Rect("Glow", scan);
            UIKit.Place(glow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, i * 22f));
            glow.anchorMin = new Vector2(0f, 0.5f);
            glow.anchorMax = new Vector2(1f, 0.5f);
            glow.sizeDelta = new Vector2(0f, i * 22f);
            UIKit.AddImage(glow, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.1f)).raycastTarget = false;
        }
        scan.gameObject.SetActive(false);
    }

    void BuildStamp()
    {
        stamp = Overlay("Stamp");
        UIKit.Place(stamp, new Vector2(1f, 1f), new Vector2(0.5f, 0.5f), new Vector2(-118f, -66f), new Vector2(236f, 68f));
        stampFade = stamp.gameObject.AddComponent<CanvasGroup>();
        stampFade.blocksRaycasts = false;
        stampEdge = UIKit.AddImage(stamp, Color.white, rounded: true);
        var paper = UIKit.Rect("Paper", stamp);
        UIKit.Stretch(paper, 5f);
        UIKit.AddImage(paper, new Color32(0xFE, 0xFC, 0xF3, 255), rounded: true);
        stampText = UIKit.Text(stamp, "Text", "", 31, Color.white, TextAlignmentOptions.Center, bold: true);
        stampText.characterSpacing = 4f;
        stampText.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.Stretch(stampText.rectTransform);
        stamp.gameObject.SetActive(false);
    }

    RectTransform Overlay(string name)
    {
        var r = UIKit.Rect(name, sheetRect);
        r.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return r;
    }
}
