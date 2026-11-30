using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The visible motion of furniture: a drawer sliding out, a cabinet door or chest lid swinging on its hinge, a frame
/// tilting off the wall, a box lid lifting. Only animation and sound - the puzzle rules live in the RoomPuzzleSet, so
/// one component serves every piece of furniture.
///
/// States: Closed -> Opening -> Open -> Closing -> Closed. While Opening / Closing the object is Busy and ignores new
/// requests (PuzzleNode hides its prompt meanwhile), so it can never be triggered twice mid-motion. Motion is eased
/// (drawers decelerate, lids and doors settle with a very small overshoot), closing is a little quicker than
/// opening, and an optional short delay lets a lock click before the door moves. Objects always return exactly to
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
    [Tooltip("Seconds to open.")]
    public float duration = 0.6f;
    [Tooltip("Seconds to close (0 = a little quicker than opening).")]
    public float closeDuration = 0f;
    [Tooltip("Pause before moving (e.g. after a lock clicks).")]
    public float startDelay = 0f;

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
    public float OpenSeconds => startDelay + Mathf.Max(0.05f, duration);
    public event Action<State> StateChanged;

    Transform Part => part != null ? part : transform;

    struct Pose { public Vector3 pos; public Quaternion rot; }
    Pose closedPart;
    Pose[] closedExtras = new Pose[0];
    bool captured, shaking;
    Coroutine running;

    void Awake() => Capture();

    void Capture()
    {
        if (captured) return;
        var p = Part;
        closedPart = new Pose { pos = p.position, rot = p.rotation };
        closedExtras = new Pose[extraParts != null ? extraParts.Length : 0];
        for (int i = 0; i < closedExtras.Length; i++)
            if (extraParts[i] != null) closedExtras[i] = new Pose { pos = extraParts[i].position, rot = extraParts[i].rotation };
        captured = true;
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

        float time = open ? Mathf.Max(0.05f, duration) : Mathf.Max(0.05f, closeDuration > 0f ? closeDuration : duration * 0.8f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / time)
        {
            ApplyPose(Ease(t, open), open);
            yield return null;
        }
        ApplyPose(open ? 1f : 0f, open);
        if (!silent && !open) Sound(null, DefaultCloseEnd());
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
        t = Mathf.Clamp01(t);
        switch (motion)
        {
            case Motion.Slide:
                // Drawers: start firmly, glide to a stop when opening; ease in and out when pushed shut.
                return opening ? 1f - Mathf.Pow(1f - t, 3f) : 1f - EaseInOut(t);
            case Motion.Hinge:
                // Doors and lids: a gentle swing that settles with a very small overshoot (about 3 percent).
                return opening ? EaseOutBack(t, 0.7f) : 1f - EaseInOut(t);
            default:
                return opening ? EaseInOut(t) : 1f - EaseInOut(t);
        }
    }

    static float EaseInOut(float t) => t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

    static float EaseOutBack(float t, float s)
    {
        float c3 = s + 1f;
        return 1f + c3 * Mathf.Pow(t - 1f, 3f) + s * Mathf.Pow(t - 1f, 2f);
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
        StartCoroutine(Shake());
    }

    IEnumerator Shake()
    {
        Capture();
        shaking = true;
        var p = Part;
        Vector3 start = p.position;
        Vector3 dir = motion == Motion.Slide ? WorldVector(axis.sqrMagnitude > 0f ? axis.normalized : Vector3.forward).normalized
                                             : Vector3.Cross(Vector3.up, p.forward).normalized;
        if (dir.sqrMagnitude < 0.01f) dir = p.right;
        for (float t = 0f; t < 0.32f; t += Time.deltaTime)
        {
            p.position = start + dir * (Mathf.Sin(t * 62f) * 0.005f * (1f - t / 0.32f));
            yield return null;
        }
        p.position = start;
        shaking = false;
    }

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
