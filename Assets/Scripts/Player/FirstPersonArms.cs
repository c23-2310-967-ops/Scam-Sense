using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The investigator's arms as the player sees them (InvestigatorArms prefab, a child of the camera).
/// FloatingHand still decides where the hands go (idle, walking, looking around, reaching, the phone pocket); this
/// bends real arms to those places and adds what the fingers do: picking up, opening, typing and holding the phone.
/// Without it in the scene, FloatingHand and PocketPhone draw their own hands as before.
/// </summary>
[DefaultExecutionOrder(100)]   // after FloatingHand and PocketPhone have moved
public class FirstPersonArms : MonoBehaviour
{
    [System.Serializable]
    public class Arm
    {
        public Transform upper, lower, hand;
        [Tooltip("Three bones per finger, knuckle first.")]
        public Transform[] fingers = new Transform[0];
        public Transform[] thumb = new Transform[0];
        [System.NonSerialized] public Quaternion[] fingerRest, thumbRest;
        [System.NonSerialized] public float upperLength, lowerLength, curl, side;
    }

    [SerializeField] private Arm right = new Arm(), left = new Arm();
    [Tooltip("Shoulder position from the eyes (right arm; mirrored for the left).")]
    [SerializeField] private Vector3 shoulder = new Vector3(0.19f, -0.3f, -0.02f);
    [Tooltip("Hand poses from the eyes (right hand; mirrored for the left).")]
    [SerializeField] private Vector3 typingHand = new Vector3(0.1f, -0.205f, 0.32f);
    [Tooltip("Straight ahead from the eyes, not tilted: where the hands are when you look at your feet.")]
    [SerializeField] private Vector3 lookDownHand = new Vector3(0.2f, -0.42f, 0.14f);
    [SerializeField] private Vector3 hiddenHand = new Vector3(0.25f, -0.75f, 0.1f);
    [SerializeField] private float relaxedCurl = 22f, gripCurl = 62f, phoneCurl = 15f;

    enum Gesture { None, PickUp, Open }
    const float GestureSeconds = 0.9f, TypeSeconds = 0.8f, TypingReach = 1.4f;

    /// <summary>True when the player in this scene has the investigator's arms.</summary>
    public static bool Active { get; private set; }

    FloatingHand hands;
    PocketPhone phone;
    PlayerAvatar body;
    Gesture gesture;
    Vector3 gesturePoint;
    float gestureTime, hiddenTime, typing, away, tap, down;
    bool wasBusy, nearComputer;

    void OnEnable() => Active = true;
    void OnDisable() => Active = false;

    void Start()
    {
        hands = GetComponentInParent<FloatingHand>();
        body = transform.root.GetComponentInChildren<PlayerAvatar>();
        Prepare(right, 1f);
        Prepare(left, -1f);
        if (hands != null) hands.Reached += OnReached;
    }

    void OnDestroy()
    {
        if (hands != null) hands.Reached -= OnReached;
    }

    static void Prepare(Arm a, float side)
    {
        a.side = side;
        a.upperLength = Vector3.Distance(a.upper.position, a.lower.position);
        a.lowerLength = Vector3.Distance(a.lower.position, a.hand.position);
        a.fingerRest = System.Array.ConvertAll(a.fingers, t => t.localRotation);
        a.thumbRest = System.Array.ConvertAll(a.thumb, t => t.localRotation);
    }

    /// <summary>E was pressed on something: choose the hand movement that fits it.</summary>
    void OnReached(RaycastHit hit)
    {
        if (wasBusy) return;   // that E closed a panel
        var node = hit.collider.GetComponentInParent<PuzzleNode>();
        bool computer = hit.collider.GetComponentInParent<ComputerTerminal>() != null || hit.collider.GetComponentInParent<ComputerLock>() != null;
        nearComputer = computer && hit.distance <= TypingReach;
        if (computer || InteractionGate.UIOpen) return;   // E opened a question or a code panel instead
        bool moves = node != null && node.Openable != null && node.Openable.motion != Openable.Motion.None;
        var door = hit.collider.GetComponentInParent<Door>();
        if (hit.distance > 2.5f) return;
        if (moves || (door != null && door.IsMoving)) gesture = Gesture.Open;
        else if (node != null || hit.collider.GetComponentInParent<InspectableObject>() != null) gesture = Gesture.PickUp;
        else return;
        gesturePoint = hit.point;
        gestureTime = 0f;
        if (body != null) body.Animator.SetTrigger(gesture == Gesture.Open ? "Open" : "PickUp");
    }

    void LateUpdate()
    {
        if (hands == null) return;
        float dt = Time.deltaTime;
        if (phone == null) phone = hands.GetComponent<PocketPhone>();   // added on first use

        // At a computer: the hands type as the player leans in, then leave the view so they don't cover the screen.
        bool hidden = hands.AllHidden;
        hiddenTime = hidden ? hiddenTime + Time.unscaledDeltaTime : 0f;
        bool codePanel = CodeLockUI.IsOpen && nearComputer;
        typing = Mathf.MoveTowards(typing, codePanel || hidden ? 1f : 0f, dt * 4f);
        away = Mathf.MoveTowards(away, hidden && hiddenTime > TypeSeconds ? 1f : 0f, dt * 3f);
        bool pressing = !codePanel || (Keyboard.current != null && Keyboard.current.anyKey.isPressed);
        tap = Mathf.MoveTowards(tap, pressing ? 1f : 0f, dt * 8f);

        if (gesture != Gesture.None && (gestureTime += dt) >= GestureSeconds) gesture = Gesture.None;
        float pitch = -Mathf.Asin(Mathf.Clamp(transform.parent.forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        down = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(20f, 60f, pitch));
        Place(right);
        Place(left);
        wasBusy = InteractionGate.UIOpen;
    }

    void Place(Arm a)
    {
        Transform eye = transform.parent, rig = hands.HandRig(a.side);
        if (rig == null) return;
        Vector3 wrist = rig.localPosition;
        Quaternion turn = rig.localRotation;   // forward = fingers, up = back of the hand
        float curl = relaxedCurl;
        if (down > 0f)
        {
            // Looking down: the arms hang in front of the body instead of swinging back into the chest with the camera.
            Quaternion level = Quaternion.Inverse(eye.rotation) * Quaternion.Euler(0f, eye.eulerAngles.y, 0f);
            wrist = Vector3.Lerp(wrist, level * Mirror(lookDownHand, a.side), down);
            turn = Quaternion.Slerp(turn, level * Quaternion.Euler(25f, -18f * a.side, -50f * a.side), down);
        }

        if (gesture != Gesture.None && a.side > 0f)
        {
            float t = gestureTime / GestureSeconds;
            float weight = Mathf.SmoothStep(0f, 1f, t / 0.3f) * Mathf.SmoothStep(0f, 1f, (1f - t) / 0.3f);
            float close = Mathf.SmoothStep(0f, 1f, (t - 0.28f) / 0.12f), pull = Mathf.SmoothStep(0f, 1f, (t - 0.4f) / 0.35f);
            Vector3 aim = eye.InverseTransformPoint(gesturePoint);
            aim.z = Mathf.Max(0.1f, aim.z);
            Vector3 origin = Shoulder(a);
            Vector3 reach = origin + Vector3.ClampMagnitude(aim - aim.normalized * 0.2f - origin, (a.upperLength + a.lowerLength) * 0.97f);
            Vector3 back = gesture == Gesture.Open ? new Vector3(0.02f, -0.05f, -0.15f) : new Vector3(-0.06f, 0.03f, -0.12f);
            Quaternion point = Quaternion.LookRotation(aim - reach * 0.5f, gesture == Gesture.Open ? new Vector3(0.8f, 0.5f, 0f) : Vector3.up);
            wrist = Vector3.Lerp(wrist, reach + back * pull, weight);
            turn = Quaternion.Slerp(turn, point, weight);
            curl = Mathf.Lerp(curl, Mathf.Lerp(8f, gripCurl, close), weight);
        }

        float k = Mathf.SmoothStep(0f, 1f, typing);
        wrist = Vector3.Lerp(wrist, Mirror(typingHand, a.side), k);
        turn = Quaternion.Slerp(turn, Quaternion.Euler(12f, -12f * a.side, 0f), k);
        wrist = Vector3.Lerp(wrist, Mirror(hiddenHand, a.side), Mathf.SmoothStep(0f, 1f, away));

        bool holding = phone != null && phone.Grip != null && a.side == phone.Side && phone.Grip.gameObject.activeInHierarchy;
        if (holding)
        {
            wrist = eye.InverseTransformPoint(phone.Grip.position);
            turn = Quaternion.Inverse(eye.rotation) * phone.Grip.rotation;
            curl = phoneCurl;
        }
        a.curl = Mathf.Lerp(a.curl, curl, 1f - Mathf.Exp(-18f * Time.deltaTime));
        Bend(a, eye, wrist, turn);
        Curl(a, k * tap, holding);
    }

    /// <summary>From the eyes. Looking down, it is the body's own shoulder, so the sleeves join the jacket.</summary>
    Vector3 Shoulder(Arm a)
    {
        Vector3 unseen = Mirror(shoulder, a.side);
        if (down <= 0f || body == null) return unseen;
        var bone = body.Animator.GetBoneTransform(a.side > 0f ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        return Vector3.Lerp(unseen, transform.parent.InverseTransformPoint(bone.position), down);
    }

    static Vector3 Mirror(Vector3 v, float side) => new Vector3(v.x * side, v.y, v.z);

    void Bend(Arm a, Transform eye, Vector3 wristLocal, Quaternion turn)
    {
        Vector3 from = eye.TransformPoint(Shoulder(a)), wrist = eye.TransformPoint(wristLocal);
        // Out of reach: the (unseen) shoulder leans after the hand, so the hand is always where it should be.
        Vector3 to = wrist - from;
        float longest = (a.upperLength + a.lowerLength) * 0.98f;
        if (to.magnitude > longest) from = wrist - to.normalized * longest;
        ArmIK.Solve(from, ref wrist, a.upperLength, a.lowerLength, eye.TransformDirection(new Vector3(0.6f * a.side, -1f, -0.2f)), out Vector3 elbow);

        a.upper.position = from;
        a.upper.rotation = Along(eye, elbow - from);
        a.lower.position = elbow;
        a.lower.rotation = Along(eye, wrist - elbow);
        a.hand.position = wrist;
        Quaternion pose = eye.rotation * turn;
        a.hand.rotation = Quaternion.LookRotation(pose * Vector3.up, pose * Vector3.forward);   // bone: Y = fingers, Z = back of the hand
    }

    /// <summary>An arm bone (Y along the arm) pointing this way, without twisting the sleeve.</summary>
    static Quaternion Along(Transform eye, Vector3 direction) =>
        Quaternion.FromToRotation(eye.forward, direction) * Quaternion.LookRotation(eye.up, eye.forward);

    void Curl(Arm a, float typingAmount, bool holding)
    {
        for (int i = 0; i < a.fingers.Length; i++)
        {
            int finger = i / 3;
            float tapping = i % 3 == 0 ? Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 13f + finger * 2.1f + a.side)) * 16f * typingAmount : 0f;
            a.fingers[i].localRotation = a.fingerRest[i] * Quaternion.Euler(-(a.curl * (0.85f + 0.08f * finger) + tapping), 0f, 0f);
        }
        for (int i = 0; i < a.thumb.Length; i++)
            a.thumb[i].localRotation = a.thumbRest[i] * Quaternion.Euler(holding ? -6f : -a.curl * 0.35f, 0f, 0f);
    }
}
