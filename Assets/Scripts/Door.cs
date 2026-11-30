using UnityEngine;

/// <summary>
/// Put this on the moving part of the door (the "door" object).
/// The door needs a Collider so the player's ray can hit it.
///
/// The door swings around its hinge with an eased motion (it starts gently, slows into place and settles with a
/// tiny overshoot when opening), plays a soft creak and a latch sound when it closes, and ignores new presses while it
/// is moving (<see cref="IsMoving"/>), so it can't be spammed. The open angle and speed settings are unchanged.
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
    bool moving;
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
        t = Mathf.Min(1f, t + Time.deltaTime / swingTime);
        float k = IsOpen ? EaseOutBack(t) : EaseInOut(t);
        float next = Mathf.LerpUnclamped(startAngle, targetAngle, k);
        Rotate(next - currentAngle);
        currentAngle = next;
        if (t >= 1f)
        {
            Rotate(targetAngle - currentAngle);   // land exactly on the target
            currentAngle = targetAngle;
            moving = false;
            if (!IsOpen) Play(closeSound, FurnitureSounds.Kind.LidThump);   // the latch clicks shut
        }
    }

    public void Toggle()
    {
        if (moving) return;   // one swing at a time
        IsOpen = !IsOpen;
        startAngle = currentAngle;
        targetAngle = IsOpen ? SignedOpenAngle() : 0f;
        swingTime = Mathf.Max(0.35f, Mathf.Abs(targetAngle - startAngle) / Mathf.Max(1f, speed) * 1.4f);
        t = 0f;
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

    static float EaseInOut(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;

    static float EaseOutBack(float x)
    {
        const float s = 0.6f, c3 = s + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + s * Mathf.Pow(x - 1f, 2f);
    }

    float SignedOpenAngle() => invertDirection ? -openAngle : openAngle;

    void Rotate(float delta)
    {
        Vector3 pivot = hinge != null ? hinge.position : transform.position;
        transform.RotateAround(pivot, Vector3.up, delta);
    }
}
