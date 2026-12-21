using System.Collections;
using UnityEngine;

/// <summary>
/// Marks a piece of furniture as part of the room's puzzles. It holds only an id: what it is, what locks it and
/// what it gives all come from the room's RoomPuzzleSet (via PuzzleDirector), so the same component serves desks,
/// drawers, chests, frames, clocks, books and lockers. Motion comes from an Openable on this object or a child.
/// Needs a non-trigger collider on this object or a child so the look ray can hit it.
///
/// While its Openable is moving (or a pickup is flying to the player) the node can't be focused, so an interaction
/// can never be triggered twice mid-animation.
/// </summary>
public class PuzzleNode : MonoBehaviour, IInteractable, IHighlightable
{
    [Tooltip("Must match an element id in the room's RoomPuzzleSet.")]
    public string nodeId = "";
    [Tooltip("How close the player must be (metres).")]
    public float interactDistance = 2.5f;
    [Tooltip("Animation for opening (empty = the first Openable on this object or its children).")]
    public Openable openable;
    [Tooltip("Pickup: what is taken (empty = this object). It glides to the player and is then put away.")]
    public GameObject hideWhenTaken;
    [Tooltip("Optional: the visible model to glow (empty = this object).")]
    public Transform highlightRoot;
    [Tooltip("Optional: a screen that wakes up (fades from dark to lit) when this device is used successfully.")]
    public Renderer screen;

    PuzzleDirector director;
    bool taking;

    public PuzzleElement Element => Director != null ? Director.ElementFor(this) : null;
    PuzzleDirector Director => director != null ? director : (director = PuzzleDirector.Current);

    public Openable Openable => openable != null ? openable : (openable = GetComponentInChildren<Openable>());
    public Transform HighlightRoot => highlightRoot != null ? highlightRoot : transform;
    /// <summary>Animating: ignore interactions until it settles.</summary>
    public bool Busy => taking || (Openable != null && Openable.Busy);

    void Awake()
    {
        if (GetComponentInChildren<Collider>() == null)
            Debug.LogWarning($"{name}: PuzzleNode needs a Collider (not a trigger) so the player can look at it.", this);
    }

    void OnEnable() { director = null; PuzzleDirector.Register(this); }
    void OnDisable()
    {
        PuzzleDirector.Unregister(this);
        EndNudge();   // a nudge cut short (the room unloads, the object is hidden) still leaves it at rest
    }

    // ---------- IInteractable ----------

    public float InteractDistance => interactDistance;
    // A computer behind a ComputerLock is handled by the lock (and, once unlocked, by the computer itself).
    public bool CanFocus => isActiveAndEnabled && !Busy && Element != null && GetComponent<ComputerLock>() == null && GetComponent<InvestigationStation>() == null && GetComponent<EvidenceBoard>() == null;
    public string PromptText => Director != null ? Director.PromptFor(this) : "";
    public string PromptSecondary => Director != null ? Director.SecondaryFor(this) : null;
    public void Interact()
    {
        if (Director == null || Busy) return;
        var e = Element;
        Director.Use(this);
        if (e != null && e.kind != PuzzleElementKind.Pickup && e.kind != PuzzleElementKind.Device && Openable == null) Nudge();
    }

    // ---------- the "handled" nudge for small props that don't open ----------

    const float NudgeMaxSize = 1.0f, NudgeSeconds = 0.34f, NudgeLift = 0.008f, NudgeTilt = 2f;
    int nudgeAllowed;   // 0 = not checked yet, 1 = yes, -1 = no
    bool nudging;

    /// <summary>
    /// A small prop with no moving part (a phone, a stamp, a photo, a form) gives a tiny physical reaction when it is
    /// searched: it lifts a few millimetres, tips slightly toward the player and settles back exactly where it was.
    /// Large furniture, screens and anything Unity has static-batched (which can't move on screen) are left alone.
    /// </summary>
    void Nudge()
    {
        if (nudging || !isActiveAndEnabled || screen != null) return;
        if (nudgeAllowed == 0) nudgeAllowed = CanNudge(HighlightRoot) ? 1 : -1;
        if (nudgeAllowed < 0) return;
        StartCoroutine(NudgeRoutine(HighlightRoot));
    }

    static bool CanNudge(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return false;
        var b = renderers[0].bounds;
        foreach (var r in renderers)
        {
            if (r.isPartOfStaticBatch) return false;
            b.Encapsulate(r.bounds);
        }
        return Mathf.Max(b.size.x, b.size.y, b.size.z) <= NudgeMaxSize;
    }

    Transform nudged;
    Vector3 restPos;
    Quaternion restRot;

    void EndNudge()
    {
        if (nudging && nudged != null) { nudged.localPosition = restPos; nudged.localRotation = restRot; }
        nudging = false;
        nudged = null;
    }

    IEnumerator NudgeRoutine(Transform t)
    {
        nudging = true;
        nudged = t;
        restPos = t.localPosition;
        restRot = t.localRotation;
        var renderers = t.GetComponentsInChildren<Renderer>();
        var b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        Vector3 pivot = new Vector3(b.center.x, b.min.y, b.center.z);   // it tips on its bottom edge
        var cam = Camera.main;
        Vector3 right = cam != null ? Vector3.ProjectOnPlane(cam.transform.right, Vector3.up).normalized : t.right;
        if (right.sqrMagnitude < 0.01f) right = t.right;
        FurnitureSounds.Play(FurnitureSounds.Kind.Pickup, t.position, 0.3f);

        for (float u = 0f; u < 1f; u += FurnitureMotion.Step(NudgeSeconds))
        {
            // One lift, then a smaller follow-through bump; never below its rest pose, so it never sinks into the desk.
            float h = u < 0.62f ? Mathf.Sin(Mathf.PI * u / 0.62f) : 0.28f * Mathf.Sin(Mathf.PI * (u - 0.62f) / 0.38f);
            t.localPosition = restPos;
            t.localRotation = restRot;
            t.RotateAround(pivot, right, -NudgeTilt * h);   // the top tips toward the player, away from any wall behind it
            t.position += Vector3.up * (NudgeLift * h);
            yield return null;
        }
        EndNudge();
    }


    /// <summary>Shows the opened (or taken) state: animated during play, instantly when a saved room is restored.</summary>
    public void ShowOpened(bool animate)
    {
        var e = Element;
        if (e != null && e.kind == PuzzleElementKind.Pickup)
        {
            var target = hideWhenTaken != null ? hideWhenTaken : gameObject;
            if (animate && isActiveAndEnabled && target.activeInHierarchy) StartCoroutine(TakeAway(target));
            else target.SetActive(false);
            return;
        }
        var o = Openable;
        if (o != null) { if (animate) o.Open(); else o.SetOpenInstant(true); }
        if (screen != null) { if (animate && isActiveAndEnabled) StartCoroutine(WakeScreen()); else SetScreen(1f); }
    }

    /// <summary>A picked-up item lifts, glides toward the player's hand and shrinks away (never just vanishes).</summary>
    IEnumerator TakeAway(GameObject target)
    {
        taking = true;
        var t = target.transform;
        var cam = Camera.main;
        foreach (var col in target.GetComponentsInChildren<Collider>()) col.enabled = false;   // the look ray passes through while it flies
        FurnitureSounds.Play(FurnitureSounds.Kind.Pickup, t.position, 0.7f);
        Vector3 from = t.position, scale = t.localScale;
        Quaternion rotFrom = t.rotation;
        Vector3 lift = from + Vector3.up * 0.12f;
        const float liftTime = 0.18f, flyTime = 0.38f;
        for (float a = 0f; a < 1f; a += Time.deltaTime / liftTime)
        {
            t.position = Vector3.Lerp(from, lift, Mathf.SmoothStep(0f, 1f, a));
            yield return null;
        }
        for (float a = 0f; a < 1f; a += Time.deltaTime / flyTime)
        {
            float k = a * a * (3f - 2f * a);
            Vector3 hand = cam != null ? cam.transform.position + cam.transform.forward * 0.35f - cam.transform.up * 0.22f + cam.transform.right * 0.12f : lift;
            t.position = Vector3.Lerp(lift, hand, k);
            t.rotation = Quaternion.Slerp(rotFrom, cam != null ? cam.transform.rotation : rotFrom, k * 0.6f);
            t.localScale = Vector3.Lerp(scale, scale * 0.15f, k);
            yield return null;
        }
        target.SetActive(false);
        t.localScale = scale;
        taking = false;
    }

    /// <summary>A device's screen fades up from dark with a soft hum.</summary>
    IEnumerator WakeScreen()
    {
        FurnitureSounds.Play(FurnitureSounds.Kind.PowerOn, screen.transform.position, 0.6f);
        for (float a = 0f; a < 1f; a += Time.deltaTime / 0.9f)
        {
            SetScreen(a < 0.15f ? a * 2f : Mathf.SmoothStep(0.3f, 1f, (a - 0.15f) / 0.85f));
            yield return null;
        }
        SetScreen(1f);
    }

    MaterialPropertyBlock block;

    void SetScreen(float k)
    {
        if (screen == null) return;
        block ??= new MaterialPropertyBlock();
        screen.GetPropertyBlock(block);
        Color lit = new Color(0.22f, 0.55f, 0.85f);
        block.SetColor("_Color", Color.Lerp(new Color(0.05f, 0.07f, 0.1f), lit, k));
        block.SetColor("_EmissionColor", lit * (k * 1.2f));
        screen.SetPropertyBlock(block);
    }
}
