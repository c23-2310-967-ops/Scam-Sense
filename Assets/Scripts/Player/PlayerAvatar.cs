using UnityEngine;

/// <summary>
/// The player's full body (Investigator prefab, a child of the Player). It feeds the Animator from what the player is
/// really doing, so movement, seats, phone and computers need no changes. Visual only: no colliders.
/// In first person you see the legs and jacket when looking down; the head and arms only cast a shadow, because
/// FirstPersonArms draws the arms. ThirdPerson shows the whole body (cutscenes, a future third-person camera).
/// </summary>
[RequireComponent(typeof(Animator)), DefaultExecutionOrder(50)]
public class PlayerAvatar : MonoBehaviour
{
    [Tooltip("The complete character. Shadow only in first person.")]
    [SerializeField] private Renderer[] fullBody = new Renderer[0];
    [Tooltip("The jacket without arms: drawn in first person only.")]
    [SerializeField] private Renderer torso;
    [Tooltip("How far the body stands behind the eyes, so the chest doesn't block the view down.")]
    [SerializeField] private float behindEyes = 0.22f;
    [SerializeField] private float seatedBehindEyes = 0.14f;
    [Tooltip("From the neck joint up to the eyes.")]
    [SerializeField] private float eyesAboveHeadBone = 0.1f;

    static readonly int Speed = Animator.StringToHash("Speed"), Seated = Animator.StringToHash("Seated"), Grounded = Animator.StringToHash("Grounded"),
                        Typing = Animator.StringToHash("Typing"), Phone = Animator.StringToHash("Phone");

    public Animator Animator => animator != null ? animator : (animator = GetComponent<Animator>());

    Animator animator;
    CharacterController controller;
    Transform player, eyes, head;
    FloatingHand hands;
    PocketPhone phone;
    Vector3 lastPosition, seatedEyes;
    float speed, seatBlend, airTime;

    void Start()
    {
        controller = GetComponentInParent<CharacterController>();
        if (controller == null) { enabled = false; return; }   // a cutscene copy: the film moves it
        player = controller.transform;
        eyes = player.GetComponentInChildren<Camera>(true).transform;
        hands = eyes.GetComponent<FloatingHand>();
        head = Animator.GetBoneTransform(HumanBodyBones.Head);
        lastPosition = player.position;
        SetThirdPerson(false);
    }

    public void SetThirdPerson(bool on)
    {
        foreach (var r in fullBody)
            r.shadowCastingMode = on || r.name.EndsWith("Legs") || r.name.EndsWith("Feet")
                ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
        if (torso != null) torso.gameObject.SetActive(!on);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        Vector3 moved = player.position - lastPosition;
        lastPosition = player.position;
        moved.y = 0f;
        bool seated = SittableChair.PlayerSeated;
        float target = seated || moved.magnitude > 1f ? 0f : moved.magnitude / dt;   // a jump of over a metre is a teleport
        speed = Mathf.Lerp(speed, target, 1f - Mathf.Exp(-10f * dt));
        // Steps and stairs lift the player off the ground for a moment: that isn't a jump.
        airTime = seated || !controller.enabled || controller.isGrounded || InteractionGate.UIOpen ? 0f : airTime + dt;

        if (phone == null) phone = eyes.GetComponent<PocketPhone>();   // added on first use
        Animator.SetFloat(Speed, speed);
        Animator.SetBool(Seated, seated);
        Animator.SetBool(Grounded, airTime < 0.15f);
        Animator.SetBool(Phone, phone != null && phone.IsOut);
        Animator.SetBool(Typing, hands != null && hands.AllHidden);   // a computer is in use
    }

    void LateUpdate()
    {
        bool seated = SittableChair.PlayerSeated;
        seatBlend = Mathf.MoveTowards(seatBlend, seated ? 1f : 0f, 3f * Time.deltaTime);
        float feet = controller.center.y - controller.height * 0.5f - controller.skinWidth;
        transform.localPosition = new Vector3(0f, feet, -behindEyes);
        if (seatBlend <= 0f) return;
        // Seated: keep the head just behind the seated eyes. At a computer the camera leaves the head, so remember where it was.
        if (hands == null || !hands.AllHidden) seatedEyes = player.InverseTransformPoint(eyes.position);
        Vector3 target = player.TransformPoint(seatedEyes - new Vector3(0f, eyesAboveHeadBone, seatedBehindEyes));
        transform.position += (target - head.position) * Mathf.SmoothStep(0f, 1f, seatBlend);
    }
}
