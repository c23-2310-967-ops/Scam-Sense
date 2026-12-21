using UnityEngine;

/// <summary>
/// Put this on the moving part of the door (the "door" object).
/// The door needs a Collider so the player's ray can hit it.
///
/// The door swings around its hinge with the shared <see cref="FurnitureMotion"/> curves: a short unlatch, then an
/// eased swing that settles with a tiny overshoot when opening; when closing it meets the frame with a latch sound and
/// rebounds very slightly. A swing takes at least about a second, because a door is heavy. It plays a soft creak, and
/// it ignores new presses while it is moving (<see cref="IsMoving"/>), so it can't be spammed.
/// </summary>
public class Door : MonoBehaviour
{
    [Header("Hinge")]
    [Tooltip("Empty object placed at the hinge edge of the door. If empty, the door's own pivot is used.")]
    [SerializeField] Transform hinge;

    [Header("Motion")]
    [SerializeField] float openAngle = 90f;
    [Tooltip("Average speed in degrees per second (the motion is eased, so it starts and ends gently).")]
    [SerializeField] float speed = 180f;
    [Tooltip("Tick this if the door swings the wrong way.")]
    [SerializeField] bool invertDirection = false;
    [SerializeField] bool startOpen = false;

    [Header("Sounds (optional - a quiet generated creak / latch is used when empty)")]
    [SerializeField] AudioClip openSound;
    [SerializeField] AudioClip closeSound;

    public bool IsOpen { get; private set; }
    /// <summary>True while the door is swinging; presses are ignored until it settles.</summary>
    public bool IsMoving => moving;

    float currentAngle;
    float startAngle, targetAngle, t, swingTime;
    bool moving, latched;
    const float MinSwingSeconds = 0.95f;
    AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    void Start()
    {
        if (startOpen)
        {
            IsOpen = true;
            float a = SignedOpenAngle();
            Rotate(a);
            currentAngle = targetAngle = a;
        }
    }

    void Update()
    {
        if (!moving) return;
        t = Mathf.Min(1f, t + FurnitureMotion.Step(swingTime));
        // Shared furniture curves: a short unlatch then a swing that settles with a tiny overshoot when opening; a push
        // shut that meets the frame and rebounds a little (toward open, never through the frame) when closing.
        float k = IsOpen ? FurnitureMotion.Open(t, 0.6f) : FurnitureMotion.Close(t);
        float next = SignedOpenAngle() * k;
        Rotate(next - currentAngle);
        currentAngle = next;
        if (!IsOpen && !latched && FurnitureMotion.HasClosed(t))
        {
            latched = true;
            Play(closeSound, FurnitureSounds.Kind.LidThump);   // the latch clicks shut as it meets the frame
        }
        if (t >= 1f)
        {
            Rotate(targetAngle - currentAngle);   // land exactly on the target
            currentAngle = targetAngle;
            moving = false;
            if (!IsOpen && !latched) Play(closeSound, FurnitureSounds.Kind.LidThump);
        }
    }

    public void Toggle()
    {
        if (moving) return;   // one swing at a time
        IsOpen = !IsOpen;
        startAngle = currentAngle;
        targetAngle = IsOpen ? SignedOpenAngle() : 0f;
        // A full-size door is heavy: never quicker than MinSwingSeconds (opening), closing a little quicker.
        float time = Mathf.Max(MinSwingSeconds, Mathf.Abs(targetAngle - startAngle) / Mathf.Max(1f, speed) * 1.4f);
        swingTime = IsOpen ? time : time * 0.9f;
        t = 0f;
        latched = false;
        moving = true;
        if (IsOpen) Play(openSound, FurnitureSounds.Kind.HingeCreak);
        else if (closeSound == null) FurnitureSounds.Play(FurnitureSounds.Kind.HingeCreak, transform.position, 0.5f);
    }

    void Play(AudioClip clip, FurnitureSounds.Kind fallback)
    {
        if (clip != null)
        {
            if (audioSource != null) audioSource.PlayOneShot(clip);
            else FurnitureSounds.Play(clip, transform.position);
            return;
        }
        FurnitureSounds.Play(fallback, transform.position, 0.6f);
    }

    float SignedOpenAngle() => invertDirection ? -openAngle : openAngle;

    void Rotate(float delta)
    {
        Vector3 pivot = hinge != null ? hinge.position : transform.position;
        transform.RotateAround(pivot, Vector3.up, delta);
    }
}
