using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The visible motion of furniture: a drawer sliding out, a cabinet door or chest lid swinging on its hinge, a frame
/// tilting off the wall, a box lid lifting. Only animation and sound - the puzzle rules live in the RoomPuzzleSet, so
/// one component serves every piece of furniture.
///
/// States: Closed -> Opening -> Open -> Closing -> Closed. While Opening / Closing the object is Busy and ignores new
/// requests (PuzzleNode hides its prompt meanwhile), so it can never be triggered twice mid-motion. Motion uses the
/// shared <see cref="FurnitureMotion"/> curves: a short unlatch, then an eased move (drawers stop against their runners,
/// lids and doors settle with a very small overshoot); closing ends with a small rebound off the frame. Opening time
/// follows the part's size (heavier parts move slower), closing is a little quicker than opening, and an optional
/// short delay lets a lock click before the door moves. Objects always return exactly to
/// the pose they had at start. Rattle() is the "it's locked" shake.
///
/// Pivots: hinges rotate around <see cref="pivot"/> (a point in the part's own space, default its origin), so a door
/// or lid can swing on its edge without re-parenting existing scene objects. <see cref="extraParts"/> follow the main
/// part exactly (a drawer front's handle, a locker's handle and label). With <see cref="axisInWorld"/> the axis and
/// distance are world directions and metres, which suits existing models with scaled parents.
/// Animation only changes transforms (never the physics of the player); colliders on the parts move with them.
/// </summary>
public class Openable : MonoBehaviour
{
    public enum Motion { None, Slide, Hinge, Lift }
    public enum State { Closed, Opening, Open, Closing }

    [Tooltip("The moving part (empty = this object).")]
    public Transform part;
    [Tooltip("Other objects that move exactly with the part (handles, labels, a drawer tray).")]
    public Transform[] extraParts = new Transform[0];
    public Motion motion = Motion.Slide;
    [Tooltip("Slide: direction to move. Hinge / Lift: axis to rotate around. Local to the part unless Axis In World.")]
    public Vector3 axis = Vector3.forward;
    [Tooltip("Axis and distance are world directions / metres (for models whose parents are scaled).")]
    public bool axisInWorld;
    [Tooltip("Hinge / Lift: the point the part rotates around, in the part's own space (its hinge edge).")]
    public Vector3 pivot = Vector3.zero;
    [Tooltip("Slide: metres. Lift: metres up.")]
    public float distance = 0.35f;
    [Tooltip("Hinge / Lift: degrees.")]
    public float angle = 95f;
    [Tooltip("Seconds to open (used when Size Timed is off).")]
    public float duration = 0.6f;
    [Tooltip("Seconds to close (0 = a little quicker than opening).")]
    public float closeDuration = 0f;
    [Tooltip("Pause before moving (e.g. after a lock clicks).")]
    public float startDelay = 0f;
    [Tooltip("The opening time follows the part's size, so heavier parts move slower: about 0.45 s for a small lid, " +
             "0.6 s for a drawer, 0.95 s for a full-height locker door. Untick to use Duration exactly as set.")]
    public bool sizeTimed = true;
    [Tooltip("A short unlatch before opening, and a small rebound off the frame after closing (see FurnitureMotion).")]
    public bool anticipate = true;

    [Header("Sound (optional - a quiet generated sound is used when empty)")]
    public AudioClip openSound;
    public AudioClip closeSound;
    public AudioClip lockedSound;
    [Range(0f, 1f)] public float volume = 0.7f;
    [Tooltip("Play no sound at all (e.g. a paper note).")]
    public bool silent;

    public State CurrentState { get; private set; } = State.Closed;
    public bool IsOpen => CurrentState == State.Open || CurrentState == State.Opening;
    /// <summary>Mid-motion (or waiting to start): new requests are ignored.</summary>
    public bool Busy => CurrentState == State.Opening || CurrentState == State.Closing || shaking;
    public float OpenSeconds { get { Capture(); return startDelay + OpenTime; } }
    /// <summary>The part's largest dimension in metres, measured from its renderers (and its extra parts) at start.</summary>
    public float Size { get { Capture(); return size; } }

    float OpenTime => sizeTimed && size > 0f ? FurnitureMotion.DurationForSize(size) : Mathf.Max(0.05f, duration);
    float CloseTime => closeDuration > 0f ? closeDuration : OpenTime * 0.85f;
    public event Action<State> StateChanged;

    Transform Part => part != null ? part : transform;

    struct Pose { public Vector3 pos; public Quaternion rot; }
    Pose closedPart;
    Pose[] closedExtras = new Pose[0];
    bool captured, shaking;
    float size;
    Coroutine running, shake;

    void Awake() => Capture();

    void Capture()
    {
        if (captured) return;
        var p = Part;
        closedPart = new Pose { pos = p.position, rot = p.rotation };
        closedExtras = new Pose[extraParts != null ? extraParts.Length : 0];
        for (int i = 0; i < closedExtras.Length; i++)
            if (extraParts[i] != null) closedExtras[i] = new Pose { pos = extraParts[i].position, rot = extraParts[i].rotation };
        size = MeasureSize();
        captured = true;
    }

    float MeasureSize()
    {
        bool any = false;
        var b = new Bounds();
        void Add(Transform t)
        {
            if (t == null) return;
            foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            {
                if (!any) { b = r.bounds; any = true; }
                else b.Encapsulate(r.bounds);
            }
        }
        Add(Part);
        if (extraParts != null) foreach (var e in extraParts) Add(e);
        return any ? Mathf.Max(b.size.x, b.size.y, b.size.z) : 0f;
    }

    // ---------- requests ----------

    /// <summary>Opens smoothly. Returns false if it is already open or mid-motion.</summary>
    public bool Open()
    {
        Capture();
        if (Busy || CurrentState == State.Open) return false;
        Run(true);
        return true;
    }

    /// <summary>Closes smoothly back to the starting pose. Returns false if already closed or mid-motion.</summary>
    public bool Close()
    {
        Capture();
        if (Busy || CurrentState == State.Closed) return false;
        Run(false);
        return true;
    }

    /// <summary>Jumps to the open or closed pose (restoring a saved room on load - never during play).</summary>
    public void SetOpenInstant(bool open)
    {
        Capture();
        if (running != null) { StopCoroutine(running); running = null; }
        if (shake != null) { StopCoroutine(shake); shake = null; }   // a shake would otherwise put back the pose it started from
        shaking = false;
        ApplyPose(open ? 1f : 0f, true);
        SetState(open ? State.Open : State.Closed);
    }

    void Run(bool open)
    {
        if (motion == Motion.None || !isActiveAndEnabled)
        {
            if (!silent) Sound(open ? openSound : closeSound, open ? DefaultOpen() : DefaultClose());
            ApplyPose(open ? 1f : 0f, open);
            SetState(open ? State.Open : State.Closed);
            return;
        }
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Animate(open));
    }

    IEnumerator Animate(bool open)
    {
        SetState(open ? State.Opening : State.Closing);
        if (open && startDelay > 0f) yield return new WaitForSeconds(startDelay);
        if (!silent) Sound(open ? openSound : closeSound, open ? DefaultOpen() : DefaultCloseStart());

        float time = open ? OpenTime : CloseTime;
        bool shut = false;
        for (float t = 0f; t < 1f; t += FurnitureMotion.Step(time))
        {
            ApplyPose(Ease(t, open), open);
            if (!open && !shut && FurnitureMotion.HasClosed(t, anticipate))
            {
                shut = true;   // it meets the frame now; the small rebound follows
                if (!silent) Sound(null, DefaultCloseEnd());
            }
            yield return null;
        }
        ApplyPose(open ? 1f : 0f, open);
        if (!silent && !open && !shut) Sound(null, DefaultCloseEnd());
        running = null;
        SetState(open ? State.Open : State.Closed);
    }

    void SetState(State s)
    {
        if (CurrentState == s) return;
        CurrentState = s;
        StateChanged?.Invoke(s);
    }

    // ---------- easing ----------

    /// <summary>Progress 0 (closed) .. 1 (open) at normalised time t.</summary>
    float Ease(float t, bool opening)
    {
        // Drawers glide out and stop against their runners (about 1 percent past, then back). Doors and lids swing
        // and settle with a very small overshoot (about 3 percent). A lifted lid rises without overshoot.
        // With anticipate, opening starts with a short unlatch and closing ends with a small rebound off the frame.
        if (!opening) return FurnitureMotion.Close(t, anticipate);
        float overshoot = motion == Motion.Slide ? 0.35f : motion == Motion.Hinge ? 0.7f : 0f;
        return FurnitureMotion.Open(t, overshoot, anticipate);
    }

    // ---------- pose ----------

    /// <summary>Places the part (and its extra parts) at progress k: 0 = the captured closed pose, 1 = open.</summary>
    void ApplyPose(float k, bool opening)
    {
        var p = Part;
        Quaternion delta = Quaternion.identity;
        Vector3 move = Vector3.zero;
        Vector3 dir = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.forward;

        switch (motion)
        {
            case Motion.Slide:
                move = WorldVector(dir) * (distance * k);
                break;
            case Motion.Hinge:
                delta = Quaternion.AngleAxis(angle * k, WorldAxis(dir));
                break;
            case Motion.Lift:
                move = Vector3.up * (distance * k);
                delta = Quaternion.AngleAxis(angle * k, WorldAxis(dir));
                break;
        }

        Vector3 pivotWorld = closedPart.pos + closedPart.rot * Vector3.Scale(p.lossyScale, pivot);
        p.SetPositionAndRotation(pivotWorld + delta * (closedPart.pos - pivotWorld) + move, delta * closedPart.rot);
        for (int i = 0; i < closedExtras.Length; i++)
        {
            var e = extraParts[i];
            if (e == null) continue;
            e.SetPositionAndRotation(pivotWorld + delta * (closedExtras[i].pos - pivotWorld) + move, delta * closedExtras[i].rot);
        }
    }

    /// <summary>A slide direction as a world vector in metres per unit.</summary>
    Vector3 WorldVector(Vector3 dir)
    {
        if (axisInWorld) return dir;
        var parent = Part.parent;
        // Parent-space direction (the original behaviour): distance is in the parent's units.
        return parent != null ? parent.TransformVector(dir) : dir;
    }

    /// <summary>A rotation axis in world space.</summary>
    Vector3 WorldAxis(Vector3 dir) => axisInWorld ? dir : closedPart.rot * dir;

    // ---------- feedback ----------

    /// <summary>A short shake and rattle: it's locked. Ignored mid-motion.</summary>
    public void Rattle()
    {
        if (Busy || !isActiveAndEnabled) return;
        if (!silent) Sound(lockedSound, FurnitureSounds.Kind.LockedRattle);
        shake = StartCoroutine(Shake());
    }

    /// <summary>
    /// The locked rattle: the part knocks against its latch a few times, only ever toward open, so it never pushes
    /// into its frame. A door or lid turns a fraction of a degree on its hinge; a drawer tugs along its runners; a
    /// lifted lid bumps up. Its extra parts (handle, label) move with it, and everything returns to where it was.
    /// </summary>
    IEnumerator Shake()
    {
        Capture();
        shaking = true;
        var p = Part;
        int n = extraParts != null ? extraParts.Length : 0;
        var start = new Pose { pos = p.position, rot = p.rotation };
        var extraStart = new Pose[n];
        for (int i = 0; i < n; i++) if (extraParts[i] != null) extraStart[i] = new Pose { pos = extraParts[i].position, rot = extraParts[i].rotation };

        Vector3 dir = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.forward;
        Vector3 hingeAxis = axisInWorld ? dir : p.rotation * dir;
        Vector3 pivotWorld = p.position + p.rotation * Vector3.Scale(p.lossyScale, pivot);
        Vector3 slide = motion == Motion.Slide ? WorldVector(dir).normalized * Mathf.Sign(distance) : Vector3.up;
        float sign = Mathf.Sign(angle);
        const float seconds = 0.34f;

        for (float t = 0f; t < seconds; t += Mathf.Min(Time.deltaTime, 0.05f))
        {
            float knock = Mathf.Abs(Mathf.Sin(t * 46f)) * (1f - t / seconds);
            Quaternion delta = motion == Motion.Hinge ? Quaternion.AngleAxis(sign * 0.9f * knock, hingeAxis) : Quaternion.identity;
            Vector3 move = motion == Motion.Hinge ? Vector3.zero : slide * (0.005f * knock);
            Place(p, start, delta, pivotWorld, move);
            for (int i = 0; i < n; i++) if (extraParts[i] != null) Place(extraParts[i], extraStart[i], delta, pivotWorld, move);
            yield return null;
        }
        p.SetPositionAndRotation(start.pos, start.rot);
        for (int i = 0; i < n; i++) if (extraParts[i] != null) extraParts[i].SetPositionAndRotation(extraStart[i].pos, extraStart[i].rot);
        shaking = false;
        shake = null;
    }

    static void Place(Transform t, Pose from, Quaternion delta, Vector3 pivotWorld, Vector3 move) =>
        t.SetPositionAndRotation(pivotWorld + delta * (from.pos - pivotWorld) + move, delta * from.rot);

    FurnitureSounds.Kind DefaultOpen() => motion == Motion.Slide ? FurnitureSounds.Kind.DrawerSlide
                                        : motion == Motion.Hinge ? FurnitureSounds.Kind.HingeCreak
                                        : motion == Motion.Lift ? FurnitureSounds.Kind.PaperRustle : FurnitureSounds.Kind.LockClick;
    FurnitureSounds.Kind DefaultCloseStart() => motion == Motion.Slide ? FurnitureSounds.Kind.DrawerSlide
                                              : motion == Motion.Hinge ? FurnitureSounds.Kind.HingeCreak : FurnitureSounds.Kind.PaperRustle;
    FurnitureSounds.Kind DefaultCloseEnd() => motion == Motion.Slide ? FurnitureSounds.Kind.DrawerShut
                                            : motion == Motion.Hinge ? FurnitureSounds.Kind.LidThump : FurnitureSounds.Kind.Pickup;
    FurnitureSounds.Kind DefaultClose() => DefaultCloseEnd();

    void Sound(AudioClip clip, FurnitureSounds.Kind fallback)
    {
        var at = Part.position;
        if (clip != null) FurnitureSounds.Play(clip, at, volume);
        else FurnitureSounds.Play(fallback, at, volume);
    }
}
