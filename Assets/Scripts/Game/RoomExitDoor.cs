using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The locked door to the next room. Sits on the same object as the room's exit <see cref="Door"/> (which does the
/// swing and its sounds) and adds the lock: it opens only with the room's key, after this run's case is finished.
/// GameManager calls <see cref="Setup"/> when the room starts and <see cref="CaseFinished"/> when the player leaves the
/// results; walking through the open door calls back to load the next room.
/// Placed by Tools > Scam Sense > Escape Room > Build Exit Doors And Keys.
/// </summary>
[RequireComponent(typeof(Door))]
public class RoomExitDoor : MonoBehaviour, IInteractable
{
    public enum State { Locked, KeyWaiting, Ready, Unlocking, Open, Leaving }

    public RoomKeyPickup pickup;
    [Tooltip("The key as it sits in the lock (hidden until the door is unlocked).")]
    public Transform keyInLock;
    public Renderer keyInLockTag;
    [Tooltip("A fixed point in the middle of the doorway, at floor level; its forward points out of the room.")]
    public Transform threshold;
    [Tooltip("Optional status light beside the door: red while locked, green once unlocked.")]
    public Renderer lamp;
    public Material lampLocked, lampUnlocked;
    [Tooltip("Optional light in the hallway, switched on with the door.")]
    public Light hallLight;
    public float interactDistance = 2.6f;
    [Tooltip("How far past the doorway the player walks before the next room loads (metres).")]
    public float leaveDistance = 0.9f;
    [Tooltip("Seconds between reminders of where to go.")]
    public float remindSeconds = 25f;

    public const string LockedText = "This door is locked. Complete the investigation to obtain the key.";

    public State Current { get; private set; } = State.Locked;

    Door door;
    Collider box;
    LevelHUD hud;
    LevelDefinition level;
    Transform player;
    Action leave;
    bool owned;
    float nextReminder;

    string KeyName => RoomKeys.NameOf(level);

    void Awake()
    {
        door = GetComponent<Door>();
        box = GetComponent<Collider>();
        if (keyInLock != null) keyInLock.gameObject.SetActive(false);
        if (hallLight != null) hallLight.enabled = false;
        SetLamp(false);
    }

    /// <summary>The room starts. <paramref name="onLeave"/> loads the next room once the player walks out.</summary>
    public void Setup(LevelDefinition l, Action onLeave)
    {
        level = l;
        leave = onLeave;
        Current = State.Locked;
        owned = RoomKeys.Owns(l);
        if (keyInLockTag != null) keyInLockTag.material.color = l.exitKeyColor;
        InventoryStrip.SetRoomKey(owned ? KeyName : null, false);
    }

    /// <summary>
    /// The case is solved and the next room is unlocked (already saved). A key earned just now is waiting in the room;
    /// a player who already had it (a replay) can go straight to the door.
    /// </summary>
    public void CaseFinished(bool keyIsNew)
    {
        if (Current != State.Locked || !RoomKeys.Owns(level)) return;
        if (keyIsNew && pickup != null && pickup.Reward(KeyName, level.exitKeyColor, OnKeyTaken)) Current = State.KeyWaiting;
        else { owned = true; Current = State.Ready; InventoryStrip.SetRoomKey(KeyName, false); }
        Remind();
    }

    void OnKeyTaken()
    {
        owned = true;
        Current = State.Ready;
        InventoryStrip.SetRoomKey(KeyName, true);
        Remind($"<b>New key: {KeyName}</b>. It opens the door to the next room.");
    }

    void Remind(string toast = null)
    {
        nextReminder = Time.time + remindSeconds;
        string step = Current == State.KeyWaiting ? $"Case solved! Find the <b>{KeyName}</b>: {level.exitKeyPlace}."
                    : Current == State.Ready ? $"Use the <b>{KeyName}</b> on the {level.exitDoorName}."
                    : Current == State.Open ? $"The {level.exitDoorName} is open. Walk through it." : "";
        if (Hud == null) return;
        Hud.SetNextStep(step);
        if (!string.IsNullOrEmpty(toast ?? step)) Hud.ShowToast(toast ?? step, 5f);
    }

    void Update()
    {
        if (Current == State.Locked || Current == State.Leaving || Current == State.Unlocking) return;
        if (InteractionGate.UIOpen || PauseMenu.IsPaused) { nextReminder = Mathf.Max(nextReminder, Time.time + 3f); return; }
        if (Time.time >= nextReminder) Remind();
        if (Current != State.Open) return;
        if (player == null)
        {
            var cc = FindFirstObjectByType<CharacterController>();
            if (cc == null) return;
            player = cc.transform;
        }
        var at = threshold != null ? threshold : transform;
        Vector3 local = Quaternion.Inverse(at.rotation) * (player.position - at.position);
        if (local.z < leaveDistance || Mathf.Abs(local.x) > 1.5f) return;
        Current = State.Leaving;
        leave?.Invoke();
    }

    // ---------- Interaction (PlayerInteractor) ----------

    public float InteractDistance => interactDistance;
    public bool CanFocus => Current <= State.Ready && level != null;
    public string PromptText => Current == State.Ready ? "Unlock the door" : "Try the door";
    public string PromptSecondary => Current == State.Ready ? KeyName : "Locked";

    public void Interact()
    {
        switch (Current)
        {
            case State.Ready:
                Current = State.Unlocking;
                StartCoroutine(Unlock());
                break;
            case State.Locked:
                Refuse(owned ? $"You have the {KeyName}. Finish this investigation first, then the door opens." : LockedText);
                break;
            case State.KeyWaiting:
                Refuse($"This door is locked. First pick up the {KeyName}: {level.exitKeyPlace}.");
                break;
        }
    }

    void Refuse(string why)
    {
        FurnitureSounds.Play(FurnitureSounds.Kind.LockedRattle, transform.position);
        if (Hud != null) Hud.ShowToast(why, 4.5f);
    }

    IEnumerator Unlock()
    {
        if (keyInLock != null)
        {
            // The key slides into the lock and turns a quarter.
            keyInLock.gameObject.SetActive(true);
            Vector3 inside = keyInLock.localPosition, outside = inside + keyInLock.parent.InverseTransformVector(-Out * 0.14f);
            Quaternion straight = keyInLock.localRotation;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                keyInLock.localPosition = Vector3.Lerp(outside, inside, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            keyInLock.localPosition = inside;
            FurnitureSounds.Play(FurnitureSounds.Kind.LockClick, keyInLock.position);
            yield return new WaitForSeconds(0.12f);
            for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
            {
                keyInLock.localRotation = straight * Quaternion.Euler(0f, Mathf.SmoothStep(0f, 90f, t), 0f);   // around its shaft
                yield return null;
            }
        }
        FurnitureSounds.Play(FurnitureSounds.Kind.Unlock, transform.position);
        SetLamp(true);
        yield return new WaitForSeconds(0.35f);
        if (hallLight != null) hallLight.enabled = true;
        // Out of the player's way while it swings and once it is open (the doorway itself is what guides them).
        if (box != null) box.isTrigger = true;
        door.Toggle();
        while (door.IsMoving) yield return null;
        Current = State.Open;
        Remind();
    }

    Vector3 Out => threshold != null ? threshold.forward : transform.forward;

    void SetLamp(bool open)
    {
        var m = open ? lampUnlocked : lampLocked;
        if (lamp != null && m != null) lamp.sharedMaterial = m;
    }

    LevelHUD Hud => hud != null ? hud : (hud = FindFirstObjectByType<LevelHUD>());
}
