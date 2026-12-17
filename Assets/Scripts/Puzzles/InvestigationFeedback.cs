using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Investigation feedback that gives discoveries weight (2026-12-17 gameplay pass, plan items C1 and C2):
///   - Key evidence: a low sting, a short camera punch-in and a brief slow-down at the moment the furniture opens,
///     then a "KEY EVIDENCE" banner once the player is back in the room.
///   - Objectives: when a room objective completes, a banner strikes it through and slides in the next one.
///   - Arrivals: "something new is waiting" is announced by the device (see QuizManager / ComputerTerminal) and a
///     short banner naming where to go, instead of a plain toast.
/// Banners wait while any panel is open (InteractionGate), so nothing stacks on top of the reader or a message.
/// Added by PuzzleDirector at runtime; a room without puzzles never creates one.
/// </summary>
public class InvestigationFeedback : MonoBehaviour
{
    public enum BannerKind { KeyEvidence, Objective, Arrival }

    public static InvestigationFeedback Current { get; private set; }

    struct Banner { public BannerKind kind; public string title, line; }

    readonly Queue<Banner> queue = new Queue<Banner>();
    readonly HashSet<string> doneObjectives = new HashSet<string>();
    PuzzleDirector director;
    RectTransform root, card;
    CanvasGroup group;
    TMP_Text label, title, line;
    UnityEngine.UI.Image strip;
    Coroutine showing, punch;
    float fovApplied;
    bool bound;

    void Awake() => Current = this;
    void OnDestroy() { if (Current == this) Current = null; if (director != null) director.Progressed -= OnProgress; }

    public void Bind(PuzzleDirector d)
    {
        director = d;
        if (director == null || bound) return;
        bound = true;
        director.Progressed += OnProgress;
        SnapshotObjectives(false);
    }

    // ---------- Public API ----------

    /// <summary>Queues a banner (shown once no panel is open).</summary>
    public static void Show(BannerKind kind, string title, string line = "")
    {
        if (Current == null || string.IsNullOrEmpty(title)) return;
        Current.queue.Enqueue(new Banner { kind = kind, title = title, line = line ?? "" });
    }

    /// <summary>The moment a key piece of evidence comes into view: sting, punch-in, short slow-down.</summary>
    public static void KeyMoment()
    {
        FurnitureSounds.Play2D(FurnitureSounds.Kind.KeySting, 0.9f);
        if (Current == null) return;
        if (Current.punch != null) { Current.StopCoroutine(Current.punch); if (Camera.main != null) Camera.main.fieldOfView -= Current.fovApplied; Current.fovApplied = 0f; }
        Current.punch = Current.StartCoroutine(Current.Punch());
    }

    /// <summary>
    /// A device announces itself in the room: a soft light pulses twice at it and a sound plays there, so the player
    /// hears and sees where to go (a computer with new mail, a ringing desk phone).
    /// </summary>
    public static void DeviceCue(Vector3 at, Color color, FurnitureSounds.Kind sound, float volume = 0.8f)
    {
        FurnitureSounds.Play(sound, at, volume);
        if (Current != null) Current.StartCoroutine(Current.PulseLight(at, color));
    }

    /// <summary>The phone vibrates in the pocket (a buzz heard in the player's head).</summary>
    public static void PhoneBuzz()
    {
        FurnitureSounds.Play2D(FurnitureSounds.Kind.Buzz, 0.7f);
    }

    IEnumerator PulseLight(Vector3 at, Color color)
    {
        var go = new GameObject("DeviceCue");
        go.transform.position = at;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 1.6f;
        l.color = color;
        l.shadows = LightShadows.None;
        for (int i = 0; i < 2; i++)
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                l.intensity = Mathf.Sin(t / 0.9f * Mathf.PI) * 2.4f;
                yield return null;
            }
        Destroy(go);
    }

    // ---------- Objectives ----------

    void OnProgress() => SnapshotObjectives(true);

    void SnapshotObjectives(bool announce)
    {
        var engine = director != null ? director.Engine : null;
        var set = engine != null ? engine.Set : null;
        if (set == null || set.objectives == null) return;
        PuzzleObjective justDone = null;
        foreach (var o in set.objectives)
        {
            if (o == null || string.IsNullOrEmpty(o.id) || doneObjectives.Contains(o.id)) continue;
            if (!engine.AllMet(o.completeWhen)) continue;
            doneObjectives.Add(o.id);
            justDone = o;
        }
        if (!announce || justDone == null) return;
        var next = engine.CurrentObjective();
        bool all = doneObjectives.Count >= set.objectives.Count;
        Show(BannerKind.Objective, $"<s>{engine.Text(justDone.text)}</s>",
             all ? "Room fully searched." : next != null ? "Next: " + engine.Text(next.text) : "");
    }

    // ---------- Focus ease (2026-12-17, plan C4) ----------

    const float FocusFov = -7f;
    float focusApplied, focusTarget;
    bool focusRequested;

    /// <summary>
    /// A lock panel, item choice or device step opens at a piece of furniture: the view eases in a little while the
    /// panel is open and eases back when it closes. Relative to whatever FOV other scripts set (sitting, terminals).
    /// </summary>
    public static void FocusIn()
    {
        if (Current != null) Current.focusRequested = true;
    }

    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam == null) { focusApplied = 0f; return; }
        if (focusRequested && InteractionGate.UIOpen) { focusTarget = FocusFov; focusRequested = false; }
        else if (!InteractionGate.UIOpen) { focusTarget = 0f; focusRequested = false; }
        float next = Mathf.MoveTowards(focusApplied, focusTarget, Mathf.Abs(FocusFov) * Time.unscaledDeltaTime / 0.35f);
        if (!Mathf.Approximately(next, focusApplied)) { cam.fieldOfView += next - focusApplied; focusApplied = next; }
    }

    // ---------- Presentation ----------

    void Update()
    {
        if (showing != null || queue.Count == 0) return;
        if (InteractionGate.UIOpen || PauseMenu.IsPaused) return;
        if (root == null) Build();
        showing = StartCoroutine(Play(queue.Dequeue()));
    }

    IEnumerator Play(Banner b)
    {
        Color c = b.kind == BannerKind.KeyEvidence ? UIKit.ToneColor(UIKit.PopupTone.Warning)
                : b.kind == BannerKind.Objective ? UIKit.ToneColor(UIKit.PopupTone.Success)
                : UIKit.ToneColor(UIKit.PopupTone.Info);
        string hex = "#" + ColorUtility.ToHtmlStringRGB(c);
        label.text = b.kind == BannerKind.KeyEvidence ? $"<color={hex}><b>KEY EVIDENCE</b></color>"
                   : b.kind == BannerKind.Objective ? $"<color={hex}><b>✓  OBJECTIVE COMPLETE</b></color>"
                   : $"<color={hex}><b>NEW</b></color>";
        title.text = TouchMode.Words(b.title);
        line.text = TouchMode.Words(b.line);
        line.gameObject.SetActive(b.line.Length > 0);
        strip.color = c;
        if (b.kind == BannerKind.Objective) FurnitureSounds.Play2D(FurnitureSounds.Kind.Pin, 0.7f);
        else if (b.kind == BannerKind.Arrival) FurnitureSounds.Play2D(FurnitureSounds.Kind.Chime, 0.5f);

        root.gameObject.SetActive(true);
        Vector2 rest = new Vector2(0f, -110f), from = rest + new Vector2(0f, 120f);
        for (float t = 0f; t < 0.35f; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / 0.35f, 3f);
            card.anchoredPosition = Vector2.LerpUnclamped(from, rest, k);
            group.alpha = k;
            yield return null;
        }
        card.anchoredPosition = rest;
        group.alpha = 1f;
        float hold = b.kind == BannerKind.Objective ? 2.6f : 3.2f;
        for (float t = 0f; t < hold; t += Time.unscaledDeltaTime)
        {
            if (InteractionGate.UIOpen) break;   // a panel opened: get out of the way
            yield return null;
        }
        for (float t = 0f; t < 0.4f; t += Time.unscaledDeltaTime) { group.alpha = 1f - t / 0.4f; yield return null; }
        group.alpha = 0f;
        root.gameObject.SetActive(false);
        showing = null;
    }

    IEnumerator Punch()
    {
        var cam = Camera.main;
        fovApplied = 0f;   // relative: other scripts may ease the FOV at the same time (sitting, terminals)
        bool slow = Mathf.Approximately(Time.timeScale, 1f);
        if (slow) Time.timeScale = 0.45f;
        const float In = 0.22f, Out = 0.6f;
        for (float t = 0f; t < In + Out; t += Time.unscaledDeltaTime)
        {
            float k = t < In ? Mathf.SmoothStep(0f, 1f, t / In) : 1f - Mathf.SmoothStep(0f, 1f, (t - In) / Out);
            if (cam != null) { float want = -4.5f * k; cam.fieldOfView += want - fovApplied; fovApplied = want; }
            if (slow && t >= 0.3f && Mathf.Approximately(Time.timeScale, 0.45f)) { Time.timeScale = 1f; slow = false; }
            yield return null;
        }
        if (cam != null) cam.fieldOfView -= fovApplied;
        fovApplied = 0f;
        if (slow && Mathf.Approximately(Time.timeScale, 0.45f)) Time.timeScale = 1f;
        punch = null;
    }

    void OnDisable()
    {
        // Never leave the game slowed down or zoomed if the scene unloads mid-effect.
        if (punch != null && Mathf.Approximately(Time.timeScale, 0.45f)) Time.timeScale = 1f;
        if (Camera.main != null && focusApplied != 0f) { Camera.main.fieldOfView -= focusApplied; focusApplied = 0f; }
    }

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "InvestigationFeedback Canvas", 12);
        card = UIKit.Rect("Banner", root);
        UIKit.Place(card, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -110f), new Vector2(620f, 0f));
        UIKit.PanelImage(card).raycastTarget = false;
        var v = UIKit.Vertical(card, 16, 4, TextAnchor.UpperCenter);
        v.padding.left = 26;
        UIKit.FitHeight(card);
        UIKit.AccentStrip(card);
        var accent = card.Find("Accent");
        strip = accent != null ? accent.GetComponent<UnityEngine.UI.Image>() : card.GetComponent<UnityEngine.UI.Image>();
        group = card.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        label = UIKit.Text(card, "Label", "", 17, UIKit.TextSecondary, bold: true);
        label.characterSpacing = 3f;
        label.alignment = TextAlignmentOptions.Center;
        title = UIKit.Text(card, "Title", "", 24, UIKit.TextPrimary, bold: true);
        title.alignment = TextAlignmentOptions.Center;
        line = UIKit.Text(card, "Line", "", 19, UIKit.TextSecondary);
        line.alignment = TextAlignmentOptions.Center;
        root.gameObject.SetActive(false);
    }
}
