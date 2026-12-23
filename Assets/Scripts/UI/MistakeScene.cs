using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// A wrong answer as a short scene: the evidence answers back, then one card explains. One thing happens at a time, and
/// nothing moves behind text that is there to be read.
///   Impact    one hit that camera, lights, lens, music and sound share
///   Incident  phone: it buzzes, its picture slips and bits of the message leak out
///             computer: the page breaks into tiles and the camera moves aside
///             case sheet: the stamp lands, the sheet tears in two and is taped together
///   Trace     it is whole again; the message is searched and the missed words are marked where they stand
///   Debrief   the card arrives (MistakeDebrief) and a string ties those words to it; other clues and pages can be opened
///   Leaving   the string turns green and reels in while the game already goes on
/// WrongAnswerConsequences decides what is said and what the buttons do. This class only shows it, never touches score or
/// answers, and puts everything it moves back. A click, a tap or E skips to the end. Unscaled time, stands still while
/// the game is paused. The lowest quality level (reduced effects) shows the end result without motion.
/// </summary>
[DefaultExecutionOrder(10100)]   // after CameraReaction and the phone, so marks sit where things really are in this frame
public class MistakeScene : MonoBehaviour
{
    enum State { Off, Entering, Open, Leaving }

    struct Cue
    {
        public float at;
        public Action run;
        public bool always;   // also when the player skips ahead
    }

    class Mark
    {
        public readonly List<EvidenceWords> words = new List<EvidenceWords>();
        public float at;                       // when the search reaches it
        public float drawn, strong;            // 0..1
        public bool found;
    }

    // Seconds after the hit
    const float RepairAt = 0.34f, TraceAt = 0.6f, ScanTime = 0.34f, CardAfter = 0.06f, ThreadTime = 0.24f;
    const float LeaveTime = 0.4f, Gap = 62f;
    const float Strength = 0.6f;   // of the camera's kick and the phone's buzz: felt, not shaken

    RectTransform root;
    Image block, scrim;
    EvidencePicture picture;
    VectorLayer marks, thread;
    MistakeDebrief debrief;
    LevelAudio levelAudio;
    AtmosphereDirector lights;

    State state;
    MistakeKind kind;
    MistakeReport report;
    RectTransform evidence;
    CanvasGroup sheet;              // the real sheet, hidden while its torn picture shows
    CameraReaction view;
    PocketPhone phone;
    Light glow;
    readonly List<Cue> cues = new List<Cue>();
    readonly List<Mark> found = new List<Mark>();
    int nextCue, plays;
    float clock, speed, hit, end, leave, leaveTime = LeaveTime;
    bool impact, waitForRelease;

    /// <summary>It moves and makes its own sounds (false: reduced effects).</summary>
    public static bool Moves => !Still;
    static bool Still => QualitySettings.GetQualityLevel() == 0 || !Application.isPlaying;

    /// <summary>The scene is still running: a press skips it, the buttons are not live yet.</summary>
    public bool Playing => state == State.Entering;
    /// <summary>Seconds since the hit (tests and captures).</summary>
    public float Elapsed => clock - hit;
    /// <summary>Anything of it is on screen, also while it is leaving.</summary>
    public bool Visible => state != State.Off;
    public MistakeDebrief Debrief => debrief;
    /// <summary>The MENU button can't be pressed under the event, and a tall card would cover half of it: it hides meanwhile.</summary>
    public static bool CoversMenu { get; private set; }

    // ---------- Build ----------

    public void Init(RectTransform root, Action<bool> click)
    {
        this.root = root;
        levelAudio = GetComponent<LevelAudio>();

        block = Full("Block", null);   // nothing behind it can be clicked
        scrim = Full("Scrim", ShadeSprite);
        picture = EvidencePicture.Create("Picture", root);
        marks = VectorLayer.Create("Marks", root);
        debrief = new MistakeDebrief(root, click, ChooseClue, TurnPage);
        thread = VectorLayer.Create("String", root);
        root.gameObject.SetActive(false);
    }

    Image Full(string name, Sprite sprite)
    {
        var r = UIKit.Rect(name, root);
        UIKit.Stretch(r);
        var img = UIKit.AddImage(r, Color.clear, sprite);
        img.raycastTarget = false;
        return img;
    }

    // ---------- Playing ----------

    /// <summary>
    /// Shows <paramref name="report"/> next to the presenter's message (null = without one). <paramref name="impact"/>
    /// false: no hit and nothing breaks (a second try).
    /// </summary>
    public void Play(MistakeReport report, IMistakeStage stage, bool impact)
    {
        Stop();
        this.report = report;
        this.impact = impact;
        kind = stage != null ? stage.Kind : MistakeKind.CaseSheet;
        block.color = Color.clear;
        block.raycastTarget = true;
        CoversMenu = true;
        evidence = stage != null ? stage.Evidence : null;
        root.gameObject.SetActive(true);
        Canvas.ForceUpdateCanvases();   // the message may have just been brought back: its words must have their places

        var cam = Camera.main;
        view = Still && kind != MistakeKind.Computer ? null : CameraReaction.For(cam);
        phone = kind == MistakeKind.Phone && cam != null ? cam.GetComponent<PocketPhone>() : null;
        float left = MakeRoom(cam);
        debrief.Show(report, kind, left);
        SetScrim(left);
        FindWords();

        if (Still) { Settle(); return; }
        state = State.Entering;
        clock = 0f;
        speed = plays++ == 0 ? 1f : 1.3f;   // later mistakes in the same room get to the point faster
        hit = !impact ? 0.05f : kind == MistakeKind.CaseSheet && evidence != null ? CaseReviewAnimator.StampLands : 0.14f;
        debrief.SetLive(false);
        Schedule();
        Pose();
        if (impact && evidence != null) StartCoroutine(TakePicture());
    }

    /// <summary>Skips ahead: everything in place, marked and readable.</summary>
    public void Finish()
    {
        if (state != State.Entering) return;
        for (; nextCue < cues.Count; nextCue++) if (cues[nextCue].always) cues[nextCue].run();
        Settle();
        debrief.SetLive(false);
        waitForRelease = true;   // the press that skipped must not also press a button
    }

    /// <summary>
    /// Clears the screen and runs <paramref name="then"/>. The game goes on at once; what is left fades over it. The case
    /// sheet is gone the moment the game goes on, so a last picture of it leaves in its place. <paramref name="quick"/>: the
    /// message stays open (second chance), so make room at once.
    /// </summary>
    public void Leave(Action then, bool quick = false)
    {
        leaveTime = quick ? 0.18f : LeaveTime;
        if (state == State.Open || state == State.Entering)
        {
            if (!Still && isActiveAndEnabled)
            {
                Settle();
                debrief.SetLive(false);
                if (kind == MistakeKind.CaseSheet && evidence != null) { StartCoroutine(LeaveWithSheet(then)); return; }
                StartLeaving();
            }
            else Stop();
        }
        then?.Invoke();
    }

    IEnumerator LeaveWithSheet(Action then)
    {
        yield return new WaitForEndOfFrame();
        if (picture.Take(evidence)) pieces.Add(Cut(EvidencePicture.Piece.Box(0f, 0f, 1f, 1f), new Vector2(0.5f, 1f), Color.white));
        StartLeaving();
        then?.Invoke();
    }

    void StartLeaving()
    {
        state = State.Leaving;
        leave = 0f;
        block.raycastTarget = false;   // clicks belong to the game again
        CoversMenu = false;
        if (view != null) view.Release(0.55f);
        if (levelAudio != null) levelAudio.Hushed = false;
        if (!report.solved) FurnitureSounds.Play2D(FurnitureSounds.Kind.Resolve, 0.4f);
    }

    /// <summary>Ends it at once and puts back everything that was moved.</summary>
    public void Stop()
    {
        StopAllCoroutines();
        Mend();
        state = State.Off;
        CoversMenu = false;
        cues.Clear();
        found.Clear();
        waitForRelease = false;
        if (view != null) view.Stop();
        view = null;
        if (glow != null) Remove(glow.gameObject);
        glow = null;
        if (levelAudio != null) levelAudio.Hushed = false;
        if (root != null) root.gameObject.SetActive(false);
    }

    void OnDisable() => Stop();

    static void Remove(GameObject go)
    {
        if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
    }

    /// <summary>The end of the entrance: all of it in place.</summary>
    void Settle()
    {
        state = State.Open;
        clock = end = hit + 60f;
        Mend();
        foreach (var m in found) { m.found = true; m.drawn = 1f; m.strong = 0f; }
        if (found.Count > 0) found[debrief.Selected].strong = 1f;
        wanted = tied = debrief.Selected;
        reach = debrief.ShowsClue ? 1f : 0f;
        pluck = 1f;
        debrief.Rest();
        debrief.SetLive(true);
        Pose();
    }

    /// <summary>The broken picture goes, the real message shows.</summary>
    void Mend()
    {
        if (picture != null) picture.Drop();
        pieces.Clear();
        bits.Clear();
        if (sheet != null) sheet.alpha = 1f;
        sheet = null;
    }

    static bool SkipPressed() =>
        TouchMode.PointerPressedThisFrame || (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame);

    void LateUpdate()
    {
        if (state == State.Off) return;
        float dt = PauseMenu.IsPaused ? 0f : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (state == State.Entering)
        {
            if (dt > 0f && clock > 0.35f && SkipPressed()) Finish();
            else
            {
                clock += dt * speed;
                for (; nextCue < cues.Count && cues[nextCue].at <= clock; nextCue++) cues[nextCue].run();
                if (clock >= end) Settle();
            }
        }
        else if (state == State.Leaving)
        {
            leave += dt / leaveTime;
            if (leave >= 1f) { view = null; Stop(); return; }   // the camera finds its own way back
        }
        else if (waitForRelease && !TouchMode.PointerHeld)
        {
            waitForRelease = false;
            debrief.SetLive(true);
        }
        Pose();
        StepMarks(dt);
        Draw();
    }

    // ---------- What happens when ----------

    void At(float time, Action run, bool always = false) => cues.Add(new Cue { at = time, run = run, always = always });
    void Sound(float time, FurnitureSounds.Kind sound, float volume) => At(time, () => FurnitureSounds.Play2D(sound, volume));

    /// <summary>Second tries skip the break, so everything after it comes sooner.</summary>
    float Trace => hit + (impact ? TraceAt : 0.1f);
    float CardAt => Trace + CardAfter;

    void Schedule()
    {
        cues.Clear();
        nextCue = 0;
        end = Trace + ScanTime + ThreadTime + 0.06f;
        bool onPhone = kind == MistakeKind.Phone, onComputer = kind == MistakeKind.Computer;
        float trace = Trace;

        if (levelAudio != null && impact) levelAudio.Hushed = true;
        At(CardAt + 0.08f, debrief.PlayIcon);
        if (impact)
        {
            At(hit, Hit);
            if (onPhone) Sound(hit + 0.03f, FurnitureSounds.Kind.SignalTear, 0.8f);
            else if (onComputer)
            {
                Sound(hit + 0.04f, FurnitureSounds.Kind.DataBreak, 0.8f);
                Sound(hit + RepairAt, FurnitureSounds.Kind.Whoosh, 0.3f);
            }
            else if (evidence != null)
            {
                Sound(hit + TearAt, FurnitureSounds.Kind.PaperTear, 0.75f);
                Sound(hit + TapeAt, FurnitureSounds.Kind.Tape, 0.6f);
            }
        }
        if (onComputer && view != null) At(hit + (impact ? 0.2f : 0f), () => view.Lean(leanMove, leanTurn, leanView, 0.6f), always: true);

        // The search: line by line on a screen, one marker loop after the other on paper.
        for (int i = 0; i < found.Count; i++)
        {
            var m = found[i];
            m.at = trace + (kind == MistakeKind.CaseSheet ? i * 0.12f : ScanTime * Mathf.Lerp(0.15f, 0.85f, found.Count == 1 ? 0.5f : i / (found.Count - 1f)));
            if (m.words.Count == 0) continue;
            Sound(m.at, kind == MistakeKind.CaseSheet ? FurnitureSounds.Kind.Marker : FurnitureSounds.Kind.Beep, i == 0 ? 0.5f : 0.3f);
        }
        if (debrief.HasClue)
        {
            At(trace + ScanTime, () => { tied = 0; reaching = true; });
            Sound(trace + ScanTime + ThreadTime * 0.8f, FurnitureSounds.Kind.StringTaut, kind == MistakeKind.CaseSheet ? 0.55f : 0.3f);
        }
        if (report.solved) Sound(trace + ScanTime, FurnitureSounds.Kind.Resolve, 0.5f);

        var arrive = onPhone ? FurnitureSounds.Kind.Pop : onComputer ? FurnitureSounds.Kind.Beep : FurnitureSounds.Kind.Pin;
        Sound(CardAt + (kind == MistakeKind.CaseSheet ? 0.15f : 0f), arrive, onComputer ? 0.2f : 0.36f);
        cues.Sort((a, b) => a.at.CompareTo(b.at));
    }

    void Hit()
    {
        FurnitureSounds.Play2D(FurnitureSounds.Kind.Impact, 0.9f);
        if (view != null) view.Kick((kind == MistakeKind.CaseSheet ? new Vector3(1.5f, 0f, -0.7f) : new Vector3(-1.1f, 0.5f, 0.8f)) * Strength, (kind == MistakeKind.Computer ? -1.6f : -2.4f) * Strength);
        if (phone != null) phone.Rattle(Strength);
        if (lights == null) lights = GetComponent<AtmosphereDirector>();
        if (lights != null) lights.Flinch();
        RoomPostFX.Shock(kind == MistakeKind.CaseSheet ? 0.4f : 0.65f, 0.35f);
        if (kind != MistakeKind.CaseSheet && evidence != null && evidence.GetComponentInParent<Canvas>().renderMode == RenderMode.WorldSpace) glow = MakeGlow();
    }

    /// <summary>The screen the player was reading throws its light into the room.</summary>
    Light MakeGlow()
    {
        var l = new GameObject("MistakeGlow").AddComponent<Light>();
        l.transform.position = evidence.position - evidence.forward * (kind == MistakeKind.Phone ? 0.14f : 0.35f);
        l.type = LightType.Point;
        l.range = 2.4f;
        l.color = UIKit.ToneColor(report.tone);
        l.intensity = 0f;
        return l;
    }

    // ---------- Room for the debrief ----------

    Vector3 leanMove, leanTurn;
    float leanView;
    static readonly Vector3[] corners = new Vector3[4];

    /// <summary>
    /// Where the message ends on the right (layout units from the middle of the screen). A computer's message fills the
    /// screen, so there the camera will move aside, just enough to leave room for the debrief.
    /// </summary>
    float MakeRoom(Camera cam)
    {
        float half = root.rect.width * 0.5f, scale = root.GetComponent<Canvas>().scaleFactor;
        if (evidence == null || !MessageInvestigation.ScreenRect(evidence, out var r)) return half - MistakeDebrief.Side - MistakeDebrief.FullWidth(root);
        float right = (r.xMax - Screen.width * 0.5f) / scale;
        if (kind != MistakeKind.Computer || cam == null) return right + Gap;

        const float Yaw = 6f;
        evidence.GetWorldCorners(corners);   // bottom left, top left, top right, bottom right
        for (int i = 0; i < 4; i++) corners[i] = cam.transform.InverseTransformPoint(corners[i]);
        // Room for the whole card if the message allows. A wide one leaves less and gets a slightly wider view, so its left edge stays on screen.
        float move, wider = 0f, tan, width = MistakeDebrief.FullWidth(root), least = Mathf.Min(width, 720f);
        while (true)
        {
            float limit = half - MistakeDebrief.Side - width - Gap;
            tan = Mathf.Tan((cam.fieldOfView + wider) * 0.5f * Mathf.Deg2Rad) * cam.aspect;
            float a = Yaw * Mathf.Deg2Rad + Mathf.Atan(limit / half * tan);
            move = Mathf.Max(0f, corners[2].x - corners[2].z * Mathf.Tan(a), corners[3].x - corners[3].z * Mathf.Tan(a));
            if (Mathf.Min(Across(corners[0], move, Yaw), Across(corners[1], move, Yaw)) / tan > -0.965f) break;
            if (width > least) width -= 20f;
            else if (wider < 20f) wider += 4f;
            else break;
        }
        leanMove = new Vector3(move, 0f, 0f);
        leanTurn = new Vector3(0f, Yaw, 0f);
        leanView = wider;
        if (Still && view != null) view.Lean(leanMove, leanTurn, leanView, 0.01f);
        return Mathf.Max(Across(corners[2], move, Yaw), Across(corners[3], move, Yaw)) / tan * half + Gap;
    }

    /// <summary>How far to the side a point is seen (as a slope) after the camera moved right and turned right.</summary>
    static float Across(Vector3 p, float move, float yaw)
    {
        float a = yaw * Mathf.Deg2Rad, x = p.x - move, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
        return (x * cos - p.z * sin) / Mathf.Max(0.01f, x * sin + p.z * cos);
    }

    void SetScrim(float left)
    {
        var r = scrim.rectTransform;
        r.anchorMin = new Vector2(0.5f, 0f);
        r.anchorMax = Vector2.one;
        r.offsetMin = new Vector2(left - Gap - 30f, 0f);
        r.offsetMax = Vector2.zero;
    }

    // ---------- The break ----------

    const int Strips = 10, Columns = 8, Rows = 6;
    const float TearAt = 0.08f, TapeAt = 0.52f;

    class Bit
    {
        public EvidencePicture.Piece piece;
        public Vector2 bend;
        public float at, time, spin, wait;
    }

    readonly List<EvidencePicture.Piece> pieces = new List<EvidencePicture.Piece>();
    readonly float[] loose = new float[Columns * Rows];   // computer: how far each tile has come off (0..1)
    EvidencePicture.Piece ground;   // the dark screen under the pieces
    readonly List<Bit> bits = new List<Bit>();
    readonly List<Vector2> crack = new List<Vector2>(), torn = new List<Vector2>();

    IEnumerator TakePicture()
    {
        yield return new WaitForEndOfFrame();   // the message as the player last saw it
        if (kind == MistakeKind.CaseSheet)
            while (state == State.Entering && clock < hit + 0.05f) yield return new WaitForEndOfFrame();   // with the stamp on it
        if (state != State.Entering || evidence == null || clock > hit + RepairAt || !picture.Take(evidence)) yield break;
        if (kind == MistakeKind.Phone) CutStrips();
        else if (kind == MistakeKind.Computer) CutBlocks();
        else CutSheet();
        Pose();
    }

    static float Rnd(float a, float b) => UnityEngine.Random.Range(a, b);

    /// <summary>Steady "random" number (-1..1) for a piece and a step.</summary>
    static float Noise(int piece, int step) => Mathf.Repeat(Mathf.Sin(piece * 12.9898f + step * 78.233f) * 43758.5453f, 1f) * 2f - 1f;

    EvidencePicture.Piece Cut(Vector2[] quads, Vector2 pivot, Color color) =>
        picture.Add(new EvidencePicture.Piece { quads = quads, pivot = pivot, color = color });

    void CutBits(int count, float x0, float x1, float y0, float y1, float width, float height, float from)
    {
        for (int i = 0; i < count; i++)
        {
            float x = Rnd(x0, x1 - width), y = Rnd(y0, y1 - height), w = width * Rnd(0.5f, 1.3f), h = height * Rnd(0.7f, 1.4f);
            bits.Add(new Bit
            {
                piece = Cut(EvidencePicture.Piece.Box(x, y, x + w, y + h), new Vector2(x + w * 0.5f, y + h * 0.5f), Color.clear),
                at = from + i * 0.008f, time = Rnd(0.3f, 0.42f), bend = new Vector2(Rnd(40f, 200f), Rnd(-160f, 220f)), spin = Rnd(-50f, 50f), wait = Rnd(0f, 1f),
            });
        }
    }

    void CutStrips()
    {
        ground = Cut(EvidencePicture.Piece.Box(0f, 0f, 1f, 1f), Vector2.one * 0.5f, new Color(0.05f, 0.06f, 0.1f, 1f));
        var heights = new float[Strips];
        float sum = 0f, y = 0f;
        for (int i = 0; i < Strips; i++) sum += heights[i] = Rnd(0.5f, 1.6f);
        for (int i = 0; i < Strips; i++)
        {
            var box = EvidencePicture.Piece.Box(0f, y, 1f, y + heights[i] / sum);
            var pivot = new Vector2(0.5f, y);
            pieces.Add(Cut(box, pivot, Color.clear));   // red and blue echoes, then the strip itself
            pieces.Add(Cut(box, pivot, Color.clear));
            pieces.Add(Cut(box, pivot, Color.white));
            y += heights[i] / sum;
        }
        CutBits(20, 0.08f, 0.95f, 0.2f, 0.66f, 0.16f, 0.02f, 0.08f);
    }

    void CutBlocks()
    {
        ground = Cut(EvidencePicture.Piece.Box(0f, 0f, 1f, 1f), Vector2.one * 0.5f, new Color(0.12f, 0.14f, 0.2f, 1f));
        for (int row = 0; row < Rows; row++)
            for (int col = 0; col < Columns; col++)
            {
                float x = col / (float)Columns, y = 1f - (row + 1f) / Rows;
                pieces.Add(Cut(EvidencePicture.Piece.Box(x, y, x + 1f / Columns, y + 1f / Rows), new Vector2(x + 0.5f / Columns, y + 0.5f / Rows), Color.white));
            }
        CutBits(18, 0.1f, 0.95f, 0.15f, 0.9f, 0.05f, 0.035f, 0.08f);
    }

    /// <summary>A jagged tear from the stamp down through the sheet, two halves, and a few scraps.</summary>
    void CutSheet()
    {
        const int Teeth = 13;
        crack.Clear();
        for (int i = 0; i <= Teeth; i++)
        {
            float y = i / (float)Teeth;
            crack.Add(new Vector2(Mathf.Lerp(0.56f, 0.83f, y) + (i % 2 == 0 ? -1f : 1f) * Rnd(0.006f, 0.024f), y));
        }
        Vector2[] a = new Vector2[Teeth * 4], b = new Vector2[Teeth * 4];
        for (int i = 0; i < Teeth; i++)
        {
            a[i * 4] = new Vector2(0f, crack[i].y); a[i * 4 + 1] = new Vector2(0f, crack[i + 1].y); a[i * 4 + 2] = crack[i + 1]; a[i * 4 + 3] = crack[i];
            b[i * 4] = crack[i]; b[i * 4 + 1] = crack[i + 1]; b[i * 4 + 2] = new Vector2(1f, crack[i + 1].y); b[i * 4 + 3] = new Vector2(1f, crack[i].y);
        }
        pieces.Add(Cut(a, new Vector2(0.3f, 0.5f), Color.white));
        pieces.Add(Cut(b, new Vector2(0.82f, 0.5f), Color.white));
        for (int i = 0; i < 14; i++)
        {
            var at = crack[1 + i % (Teeth - 1)];
            float w = Rnd(0.008f, 0.022f), h = Rnd(0.014f, 0.036f);
            bits.Add(new Bit
            {
                piece = Cut(new[] { at + new Vector2(-w, 0f), at + new Vector2(0f, h), at + new Vector2(w, h * 0.3f), at + new Vector2(w * 0.2f, -h * 0.6f) }, at, Color.clear),
                at = TearAt + Rnd(0f, 0.05f), time = Rnd(0.4f, 0.6f), bend = new Vector2(Rnd(-260f, 260f), Rnd(60f, 330f)), spin = Rnd(-420f, 420f),
            });
        }
        if (!evidence.TryGetComponent(out sheet)) sheet = evidence.gameObject.AddComponent<CanvasGroup>();
        sheet.alpha = 0f;
    }

    /// <summary>Moves the pieces to where they are <paramref name="t"/> seconds after the hit.</summary>
    void PosePicture(float t)
    {
        if (!picture.Ready) return;
        bool whole;
        if (kind == MistakeKind.Phone) whole = PoseStrips(t);
        else if (kind == MistakeKind.Computer) whole = PoseBlocks(t);
        else whole = PoseHalves(t);
        bool flying = kind == MistakeKind.CaseSheet ? DropScraps(t) : FlyBits(t);
        if (whole && !flying) Mend(); else picture.Show();
    }

    static readonly Color Gone = new Color(1f, 1f, 1f, 0f);

    bool PoseStrips(float t)
    {
        float back = Smooth((t - RepairAt) / 0.24f), broken = t < 0f ? 0f : 1f - back;
        int step = Mathf.Min(Mathf.FloorToInt(Mathf.Max(0f, t) / 0.08f), 3);   // jumps, does not slide
        float dark = t < 0f ? Mathf.Lerp(1f, 0.72f, Mathf.Clamp01((t + hit) / hit)) : 1f;   // the screen holds its breath
        for (int i = 0; i < Strips; i++)
        {
            float x = Noise(i, step) * Mathf.Lerp(72f, 34f, step / 3f) * broken;
            var red = pieces[i * 3];
            var blue = pieces[i * 3 + 1];
            var strip = pieces[i * 3 + 2];
            strip.offset = new Vector2(x, 0f);
            strip.color = new Color(dark, dark, dark, 1f);
            red.offset = new Vector2(x - 16f * broken, 0f);
            blue.offset = new Vector2(x + 16f * broken, 0f);
            red.color = new Color(1f, 0.25f, 0.3f, 0.75f * broken);
            blue.color = new Color(0.25f, 0.85f, 1f, 0.75f * broken);
        }
        return HideWhole(t, RepairAt + 0.25f);
    }

    bool PoseBlocks(float t)
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            float away = Vector2.Distance(pieces[i].pivot, new Vector2(0.62f, 0.55f));   // the break spreads from here
            float open = FurnitureMotion.EaseOutCubic(Mathf.Clamp01((t - away * 0.16f) / 0.16f));
            float shut = Smooth((t - RepairAt - i / (float)pieces.Count * 0.14f) / 0.14f);   // put back row by row, like a page being read again
            float k = loose[i] = open * (1f - shut);
            var p = pieces[i];
            p.scale = Vector2.one * Mathf.Lerp(1f, 0.8f + 0.1f * Noise(i, 3), k);
            p.angle = Noise(i, 1) * 17f * k;
            p.offset = (p.pivot - new Vector2(0.62f, 0.55f)) * (70f * k) + new Vector2(Noise(i, 4), Noise(i, 2)) * (15f * k);
            Color hurt = Noise(i, 5) > 0.5f ? new Color(1f, 0.42f, 0.42f, 1f) : new Color(0.8f, 0.9f, 1f, 1f);
            p.color = Color.Lerp(Color.white, hurt, k);
        }
        return HideWhole(t, RepairAt + 0.29f);
    }

    /// <summary>Once the pieces are back in place the real screen shows; bits may still be in the air.</summary>
    bool HideWhole(float t, float from)
    {
        if (t < from) return false;
        foreach (var p in pieces) p.color = Gone;
        ground.color = Gone;
        System.Array.Clear(loose, 0, loose.Length);
        return true;
    }

    bool PoseHalves(float t)
    {
        float apart = t < TearAt ? 0f : FurnitureMotion.EaseOutBack(Mathf.Clamp01((t - TearAt) / 0.18f), 1.6f);
        float together = FurnitureMotion.EaseInOutCubic(Mathf.Clamp01((t - RepairAt) / 0.18f));
        float k = apart * (1f - together);
        pieces[0].offset = new Vector2(-26f, -6f) * k;
        pieces[0].angle = 2.4f * k;
        pieces[1].offset = new Vector2(34f, -34f) * k;
        pieces[1].angle = -5.2f * k;
        if (t < RepairAt + 0.2f) return false;
        pieces[0].color = pieces[1].color = Gone;
        if (sheet != null) sheet.alpha = 1f;
        return true;
    }

    /// <summary>Bits of the message leak out towards the place where the card will explain them.</summary>
    bool FlyBits(float t)
    {
        bool any = false;
        var title = debrief.Headline;
        foreach (var b in bits)
        {
            float k = (t - b.at) / b.time;
            if (k < 1f) any = true;
            if (k <= 0f || k >= 1f) { b.piece.color = Gone; continue; }
            Vector2 from = picture.Place(b.piece.pivot);
            Vector2 to = VectorLayer.FromScreen(marks.canvas, title.TransformPoint(new Vector3(title.rect.xMin + title.rect.width * (0.05f + 0.8f * b.wait), 0f, 0f)));
            float e = k * k * (3f - 2f * k);
            Vector2 mid = Vector2.Lerp(from, to, 0.45f) + b.bend;
            b.piece.offset = Vector2.Lerp(Vector2.Lerp(from, mid, e), Vector2.Lerp(mid, to, e), e) - from;
            b.piece.angle = b.spin * k;
            b.piece.scale = Vector2.one * Mathf.Lerp(1.25f, 0.5f, k);
            b.piece.color = new Color(1f, Mathf.Lerp(1f, 0.55f, k), Mathf.Lerp(1f, 0.55f, k), Mathf.Min(1f, k * 8f, (1f - k) * 3f));
        }
        return any;
    }

    /// <summary>Scraps of paper jump off the tear and fall.</summary>
    bool DropScraps(float t)
    {
        bool any = false;
        foreach (var b in bits)
        {
            float s = t - b.at, k = s / b.time;
            if (k < 1f) any = true;
            if (k <= 0f || k >= 1f) { b.piece.color = Gone; continue; }
            b.piece.offset = new Vector2(b.bend.x * s, b.bend.y * s - 640f * s * s);
            b.piece.angle = b.spin * s;
            b.piece.color = new Color(1f, 1f, 1f, Mathf.Min(1f, (1f - k) * 3f));
        }
        return any;
    }

    // ---------- Pose ----------

    void Pose()
    {
        float t = clock - hit, gone = state == State.Leaving ? leave : 0f;
        scrim.color = new Color(0.02f, 0.035f, 0.07f, 0.72f * Smooth((clock - hit) / 0.4f) * (1f - gone));   // the card has its own background: the room stays visible

        Color c = UIKit.ToneColor(report.tone);
        if (glow != null)
        {
            float lit = state == State.Leaving ? 0.35f * (1f - gone) : state == State.Open ? 0.35f : Mathf.Lerp(0.35f, 1.7f, Mathf.Exp(-Mathf.Max(0f, t) * 3.2f));
            glow.intensity = lit;
            glow.color = state == State.Leaving ? UIKit.Safe : c;
        }

        if (state == State.Entering)
        {
            debrief.Pose(clock - CardAt);
            PosePicture(t);
        }
        else if (state == State.Leaving)
        {
            debrief.PoseLeave(gone);
            if (picture.Ready)   // the sheet is put away, together with the shade behind it
            {
                float k = gone * gone;
                pieces[0].offset = new Vector2(-50f, -230f) * k;
                pieces[0].angle = 5f * k;
                pieces[0].color = new Color(1f, 1f, 1f, 1f - k);
                block.color = new Color(UIKit.Dim.r, UIKit.Dim.g, UIKit.Dim.b, 0.8f * (1f - Smooth(gone)));
                picture.Show();
            }
        }
    }

    static float Smooth(float k) => Mathf.SmoothStep(0f, 1f, k);

    // ---------- Marks and string ----------

    readonly List<Rect> lines = new List<Rect>();
    readonly List<Vector2> path = new List<Vector2>();
    int wanted, tied;            // the clue the player looks at, and the one the string is tied to
    float reach, pluck = 1f;     // how far the string has come; how long it has been swinging (1 = still)
    bool reaching, wordsShown;
    Vector2 wordsEnd, evidenceEnd;   // where the string starts: at the words, or at the edge of the message

    void FindWords()
    {
        found.Clear();
        foreach (var c in report.clues)
        {
            var m = new Mark();
            foreach (var w in c.words)
            {
                var e = EvidenceWords.Find(evidence, w);
                if (e != null) m.words.Add(e);
            }
            found.Add(m);
        }
        wanted = tied = 0;
        reach = 0f;
        pluck = 1f;
        reaching = false;
        wordsEnd = evidenceEnd = Vector2.zero;
    }

    /// <summary>How many of the clues are pointed out in the message itself (for tests and captures).</summary>
    public int CluesMarked { get { int n = 0; foreach (var m in found) if (m.words.Count > 0) n++; return n; } }

    /// <summary>The player looks at another clue: its words are marked and the string moves over.</summary>
    void ChooseClue(int i)
    {
        if (state != State.Open || i == wanted || i >= found.Count) return;
        wanted = i;
        debrief.TurnTo(i);
        if (Still) { debrief.StepTurn(1f); tied = i; return; }
        found[i].drawn = 0f;
        reaching = false;   // it lets go first, then reaches for the new words
        FurnitureSounds.Play2D(kind == MistakeKind.CaseSheet ? FurnitureSounds.Kind.Marker : FurnitureSounds.Kind.Beep, 0.45f);
    }

    /// <summary>MORE: the card turns to its next page. The string lets go while the clue is not on show.</summary>
    void TurnPage()
    {
        if (state != State.Open) return;
        debrief.TurnPage();
        if (Still) { debrief.StepTurn(1f); reach = debrief.ShowsClue ? 1f : 0f; return; }
        reaching = false;
        FurnitureSounds.Play2D(FurnitureSounds.Kind.PaperRustle, 0.35f);
    }

    void StepMarks(float dt)
    {
        if (state == State.Entering)
            foreach (var m in found) if (clock >= m.at) m.found = true;
        int main = state == State.Open ? wanted : 0;
        for (int i = 0; i < found.Count; i++)
        {
            var m = found[i];
            if (!m.found) continue;
            m.drawn = Mathf.MoveTowards(m.drawn, 1f, dt / (kind == MistakeKind.CaseSheet ? 0.36f : 0.28f));
            m.strong = Mathf.MoveTowards(m.strong, i == main ? 1f : 0f, dt / 0.25f);
        }
        if (state != State.Open && state != State.Entering) return;
        if (state == State.Open) debrief.StepTurn(dt);
        if (state == State.Open && debrief.HasClue)
        {
            if (!debrief.ShowsClue) reaching = false;
            else if (tied == wanted) reaching = true;
            else if (reach <= 0f) tied = wanted;
        }
        float before = reach;
        reach = Mathf.MoveTowards(reach, reaching ? 1f : 0f, dt / (reaching ? ThreadTime : 0.14f));
        if (before < 1f && reach >= 1f)
        {
            pluck = 0f;
            if (state == State.Open) FurnitureSounds.Play2D(FurnitureSounds.Kind.StringTaut, kind == MistakeKind.CaseSheet ? 0.45f : 0.25f);
        }
        pluck = Mathf.Min(1f, pluck + dt / 0.7f);
    }

    void Draw()
    {
        marks.Clear();
        thread.Clear();
        float gone = state == State.Leaving ? leave : 0f, t = clock - hit;
        Color tone = state == State.Leaving && !report.solved ? Color.Lerp(UIKit.ToneColor(report.tone), UIKit.Safe, Mathf.Clamp01(gone * 4f)) : UIKit.ToneColor(report.tone);

        if (kind == MistakeKind.CaseSheet && impact && evidence != null && crack.Count > 0 && evidence.gameObject.activeInHierarchy) DrawTear(t, 1f - gone);
        if (state == State.Entering && kind == MistakeKind.Computer && picture.Ready) DrawTiles();
        if (state == State.Entering && evidence != null && kind != MistakeKind.CaseSheet) DrawScan((clock - Trace) / ScanTime, tone);
        wordsShown = false;
        for (int i = 0; i < found.Count; i++) DrawMark(found[i], i == tied, tone, 1f - gone);
        if (evidence != null && evidence.gameObject.activeInHierarchy) evidenceEnd = OnEvidence(1f, 0.55f);
        bool sheetLeaves = state == State.Leaving && picture.Ready;   // its picture has the string on it: it goes along
        if (debrief.HasClue && evidenceEnd != Vector2.zero && !sheetLeaves) DrawThread(tone, gone);
        marks.Show();
        thread.Show();
    }

    Vector2 OnEvidence(float x, float y) => VectorLayer.FromScreen(marks.canvas, EvidencePicture.Pixels(evidence, new Vector2(x, y)));

    static Color Fade(Color c, float alpha) => new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(alpha));

    /// <summary>The page as loose data: every tile that came off has a thin edge, some of them red.</summary>
    void DrawTiles()
    {
        for (int i = 0; i < pieces.Count; i++)
        {
            if (loose[i] < 0.02f) continue;
            path.Clear();
            for (int n = 0; n <= 4; n++) path.Add(picture.Place(pieces[i].quads[n % 4], pieces[i]));
            marks.Line(path, 1.8f, Fade(Noise(i, 5) > 0.5f ? UIKit.Danger : UIKit.Accent, 0.6f * loose[i]));
        }
    }

    /// <summary>A line of light searches the message: down the phone, across the monitor.</summary>
    void DrawScan(float k, Color tone)
    {
        if (k <= 0f || k >= 1f) return;
        bool down = kind == MistakeKind.Phone;
        float at = down ? 1f - Smooth(k) : Smooth(k), tail = down ? Mathf.Min(1f, at + 0.16f) : Mathf.Max(0f, at - 0.12f), show = Mathf.Min(1f, k * 8f, (1f - k) * 8f);
        Vector2 a = down ? OnEvidence(0f, at) : OnEvidence(at, 0f), b = down ? OnEvidence(1f, at) : OnEvidence(at, 1f);
        Vector2 c = down ? OnEvidence(1f, tail) : OnEvidence(tail, 1f), d = down ? OnEvidence(0f, tail) : OnEvidence(tail, 0f);
        Color light = UIKit.Accent, near = Fade(light, 0.34f * show), far = Fade(light, 0f);
        marks.Quad(a, b, c, d, near, near, far, far);
        path.Clear();
        path.Add(a);
        path.Add(b);
        marks.Line(path, 12f, Fade(light, 0.25f * show));
        marks.Line(path, 3.5f, Fade(Color.white, 0.95f * show));
    }

    void DrawMark(Mark m, bool main, Color tone, float alpha)
    {
        if (!m.found || m.words.Count == 0) return;
        bool ended = false;
        foreach (var words in m.words)
        {
            if (!words.TryGet(lines)) continue;
            Color ink = words.OnLight ? MistakeDebrief.OnPaper(tone) : tone;
            if (tone != UIKit.Danger && tone != UIKit.Warning && tone != UIKit.Safe) ink = tone;   // between two tones while leaving
            float a = alpha * Mathf.Lerp(0.42f, 1f, m.strong);
            for (int i = 0; i < lines.Count; i++)
            {
                Rect r = lines[i];
                Vector2 min = VectorLayer.FromScreen(marks.canvas, r.min), max = VectorLayer.FromScreen(marks.canvas, r.max);
                var box = Rect.MinMaxRect(min.x - 7f, min.y - 3f, max.x + 7f, max.y + 3f);
                if (main && !ended && i == lines.Count - 1)
                {
                    ended = wordsShown = true;
                    wordsEnd = kind == MistakeKind.CaseSheet ? new Vector2(box.xMax + 8f, box.center.y) : new Vector2(box.xMax, box.yMin + 1f);
                }
                float k = Mathf.Clamp01(m.drawn * lines.Count - i);   // line after line
                if (k <= 0f) continue;
                marks.Quad(new Vector2(box.xMin, box.yMin), new Vector2(box.xMin, box.yMax), new Vector2(Mathf.Lerp(box.xMin, box.xMax, k), box.yMax),
                           new Vector2(Mathf.Lerp(box.xMin, box.xMax, k), box.yMin), Fade(ink, (words.OnLight ? 0.13f : 0.05f) * a));
                if (kind == MistakeKind.Phone) Signal(box, k, Fade(ink, a));
                else if (kind == MistakeKind.Computer) Brackets(box, k, Fade(ink, a));
                else Loop(box, k, Fade(ink, 0.9f * a), i);
            }
        }
    }

    /// <summary>Phone: a rounded signal frame closes around the words and sends out one ping.</summary>
    void Signal(Rect r, float k, Color c)
    {
        Rounded(r, 9f);
        marks.Line(path, 3.4f, c, 0f, FurnitureMotion.EaseOutCubic(k));
        if (k >= 1f || k < 0.35f) return;
        float ping = (k - 0.35f) / 0.65f;
        Rounded(new Rect(r.x - 26f * ping, r.y - 26f * ping, r.width + 52f * ping, r.height + 52f * ping), 9f + 26f * ping);
        marks.Line(path, 3f, Fade(c, (1f - ping) * 0.7f));
    }

    void Rounded(Rect r, float radius)
    {
        path.Clear();
        radius = Mathf.Min(radius, r.height * 0.5f, r.width * 0.5f);
        for (int corner = 0; corner < 4; corner++)
        {
            var centre = new Vector2(corner == 0 || corner == 3 ? r.xMax - radius : r.xMin + radius, corner < 2 ? r.yMax - radius : r.yMin + radius);
            for (int i = 0; i <= 5; i++)
            {
                float a = (corner + i / 5f) * Mathf.PI * 0.5f;
                path.Add(centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }
        path.Add(path[0]);
    }

    /// <summary>Computer: a target frame locks on to the words.</summary>
    void Brackets(Rect r, float k, Color c)
    {
        float wide = Mathf.Lerp(46f, 0f, FurnitureMotion.EaseOutCubic(k)), arm = Mathf.Min(20f, r.width * 0.3f), up = Mathf.Min(13f, r.height * 0.4f);
        c = Fade(c, k * 3f);
        for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            {
                var corner = new Vector2(x < 0 ? r.xMin - wide : r.xMax + wide, y < 0 ? r.yMin - wide * 0.5f : r.yMax + wide * 0.5f);
                path.Clear();
                path.Add(corner - new Vector2(arm * x, 0f));
                path.Add(corner);
                path.Add(corner - new Vector2(0f, up * y));
                marks.Line(path, 3.6f, c);
            }
    }

    /// <summary>Paper: a felt marker circles the words by hand, a little more than once around.</summary>
    void Loop(Rect r, float k, Color c, int seed)
    {
        const int Steps = 64;
        path.Clear();
        float rx = r.width * 0.5f + 13f, ry = r.height * 0.5f + 7f;
        for (int i = 0; i <= Steps; i++)
        {
            float u = i / (float)Steps, a = 2.5f + u * Mathf.PI * 2.16f, cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            float hand = 1f + 0.03f * Mathf.Sin(a * 2f + seed * 1.7f) + Mathf.Lerp(0.05f, -0.05f, u);
            path.Add(r.center + new Vector2(Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 0.78f) * rx, Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 0.78f) * ry) * hand);
        }
        marks.Line(path, 4.6f, c, 0f, Smooth(k));
    }

    /// <summary>
    /// The string from the words to the clue. It is drawn from the words; when leaving it reels back into them, or into the
    /// clue if the message is already gone.
    /// </summary>
    void DrawThread(Color tone, float gone)
    {
        float far = state == State.Leaving ? 1f - Smooth(gone * 1.25f) : FurnitureMotion.EaseOutCubic(reach);
        if (far <= 0f) return;
        bool letGo = state == State.Leaving && !wordsShown;
        float from = letGo ? 1f - far : 0f, to = letGo ? 1f : far;
        bool onWords = tied < found.Count && found[tied].words.Count > 0 && wordsEnd != Vector2.zero;
        Vector2 a = onWords ? wordsEnd : evidenceEnd, b = VectorLayer.FromScreen(marks.canvas, debrief.Knot);
        float show = 1f - gone * gone;
        path.Clear();
        if (kind == MistakeKind.Phone)
        {
            float reachX = Mathf.Max(60f, (b.x - a.x) * 0.5f);
            for (int i = 0; i <= 32; i++)
            {
                float u = i / 32f, v = 1f - u;
                path.Add(v * v * v * a + 3f * v * v * u * (a + new Vector2(reachX, 0f)) + 3f * v * u * u * (b - new Vector2(reachX, 0f)) + u * u * u * b);
            }
            thread.Line(path, 13f, Fade(tone, 0.16f * show), from, to);
            thread.Line(path, 3.4f, Fade(tone, show), from, to);
        }
        else if (kind == MistakeKind.Computer)
        {
            // Along the line of text, up or down in the free gap, then across: it never runs over other words.
            float x = b.x - Gap * 0.45f, dy = b.y - a.y, cut = Mathf.Min(16f, Mathf.Abs(dy) * 0.5f), way = Mathf.Sign(dy);
            path.Add(a);
            if (x > a.x + cut)
            {
                path.Add(new Vector2(x - cut, a.y));
                path.Add(new Vector2(x, a.y + cut * way));
                path.Add(new Vector2(x, b.y - cut * way));
                path.Add(new Vector2(x + Mathf.Min(cut, Gap * 0.4f), b.y));
            }
            path.Add(b);
            thread.Line(path, 12f, Fade(tone, 0.14f * show), from, to);
            thread.Line(path, 3f, Fade(tone, show), from, to);
        }
        else
        {
            float swing = pluck < 1f ? Mathf.Sin(pluck * 26f) * (1f - pluck) * (1f - pluck) * 16f : 0f;
            float sag = Mathf.Clamp(Vector2.Distance(a, b) * 0.07f, 10f, 46f) + swing;
            for (int i = 0; i <= 28; i++)
            {
                float u = i / 28f;
                path.Add(Vector2.Lerp(a, b, u) - new Vector2(0f, 4f * u * (1f - u) * sag));
            }
            Color wool = tone == UIKit.Danger ? new Color(0.86f, 0.16f, 0.16f, 1f) : tone;
            for (int i = 0; i < path.Count; i++) path[i] += new Vector2(3f, -5f);
            thread.Line(path, 4f, new Color(0f, 0f, 0f, 0.35f * show), from, to);
            for (int i = 0; i < path.Count; i++) path[i] -= new Vector2(3f, -5f);
            thread.Line(path, 3.8f, Fade(wool, show), from, to);
        }
        if (!letGo) Knot(a, tone, show);
        if (letGo || far > 0.97f) Knot(b, tone, show);
    }

    void Knot(Vector2 at, Color tone, float show)
    {
        if (kind == MistakeKind.CaseSheet)
        {
            thread.Dot(at + new Vector2(2f, -4f), 9f, new Color(0f, 0f, 0f, 0.3f * show));
            thread.Dot(at, 9f, Fade(Color.Lerp(tone, Color.black, 0.18f), show));
            thread.Dot(at + new Vector2(-2.6f, 2.8f), 2.8f, new Color(1f, 1f, 1f, 0.7f * show));
            return;
        }
        thread.Dot(at, 7.5f, Fade(tone, show));
        thread.Dot(at, 3.4f, new Color(0.04f, 0.07f, 0.13f, show));
    }

    /// <summary>The raw edges of the tear while the halves are apart; afterwards a thin crack and two strips of tape.</summary>
    void DrawTear(float t, float show)
    {
        bool open = picture.Ready && pieces.Count == 2 && t < RepairAt + 0.2f && state == State.Entering;
        Color paper = new Color(0.97f, 0.96f, 0.92f, 1f);
        for (int half = 0; half < (open ? 2 : 1); half++)
        {
            torn.Clear();
            foreach (var p in crack) torn.Add(open ? picture.Place(p, pieces[half]) : OnEvidence(p.x, p.y));
            if (open) marks.Line(torn, 5f, paper, 1f - Mathf.Clamp01((t - TearAt + 0.06f) / 0.08f));   // runs down from the stamp
            else if (t > TearAt) marks.Line(torn, 1.8f, new Color(0.35f, 0.4f, 0.5f, 0.4f * show));
        }
        Tape(t - TapeAt, 0.93f, -7f, show);
        Tape(t - TapeAt - 0.08f, 0.07f, 9f, show);
    }

    void Tape(float s, float y, float angle, float show)
    {
        if (s <= 0f && state == State.Entering) return;
        float k = state == State.Entering ? Mathf.Clamp01(s / 0.12f) : 1f, size = Mathf.Lerp(1.5f, 1f, k * k), a = angle * Mathf.Deg2Rad;
        Vector2 centre = OnEvidence(Mathf.Lerp(0.56f, 0.83f, y), y), along = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (66f * size), up = new Vector2(-Mathf.Sin(a), Mathf.Cos(a)) * (17f * size);
        Color film = new Color(0.98f, 0.92f, 0.7f, 0.5f * Mathf.Clamp01(k * 2f) * show), edge = Fade(film, 0.72f);
        marks.Quad(centre - along - up, centre - along + up, centre + along + up, centre + along - up, edge, film, edge, film);
    }

    // ---------- Soft pictures ----------

    static Sprite shadeSprite;

    /// <summary>Clear on the left, full from a quarter of the way in.</summary>
    static Sprite ShadeSprite => shadeSprite != null ? shadeSprite : (shadeSprite = Soft("UI_Shade", 128, 4, (x, y) => Mathf.SmoothStep(0f, 1f, x / 32f)));

    static Sprite Soft(string name, int w, int h, Func<float, float, float> alpha)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = name };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha(x + 0.5f, y + 0.5f)));
        tex.Apply();
        var s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        s.name = name;
        return s;
    }
}
