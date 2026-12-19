using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// The physical key a solved case leaves in the room (on a desk, on a shelf or in a locker). Hidden until
/// <see cref="Reward"/>: then the locker it lies in swings open, and the key appears with a soft glow and a chime.
/// Taking it (E, or a tap on its prompt) lifts it in front of the player, turns it once and sends it to the items
/// strip. Placed by Tools > Scam Sense > Escape Room > Build Exit Doors And Keys; used by <see cref="RoomExitDoor"/>.
/// </summary>
public class RoomKeyPickup : MonoBehaviour, IInteractable, IHighlightable
{
    [Tooltip("The visible key (hidden until the case is solved).")]
    public Transform model;
    [Tooltip("The coloured tag on the key: shows the colour set in the LevelDefinition.")]
    public Renderer tagRenderer;
    public Light glow;
    [Tooltip("Optional: the locker or cabinet the key lies in. It opens when the key is rewarded.")]
    public Openable container;
    [Tooltip("Optional: the locker's own look box. Switched off with the reward, so the key inside can be reached.")]
    public Collider containerBlocker;
    public float interactDistance = 2.6f;

    [Header("Animation (seconds)")]
    public float appearSeconds = 0.7f;
    public float liftSeconds = 0.45f, showSeconds = 1.1f, stowSeconds = 0.4f;

    public bool IsWaiting { get; private set; }
    public bool IsTaken { get; private set; }

    string keyName = RoomKeys.DefaultName;
    Action taken;
    Collider box;
    Vector3 restPosition, fullScale;
    Quaternion restRotation;
    float glowIntensity, bornAt;
    bool ready;

    public float InteractDistance => interactDistance;
    public bool CanFocus => IsWaiting && ready;
    public string PromptText => "Take the " + keyName;
    public string PromptSecondary => null;
    public Transform HighlightRoot => model;

    void Awake()
    {
        box = GetComponent<Collider>();
        if (model != null)
        {
            restPosition = model.localPosition;
            restRotation = model.localRotation;
            fullScale = model.localScale;
            model.gameObject.SetActive(false);
        }
        if (glow != null) { glowIntensity = glow.intensity; glow.enabled = false; }
        if (box != null) box.enabled = false;
    }

    /// <summary>Puts the key in the room. Ignored when it is already waiting or was taken, so it is never given twice.</summary>
    public bool Reward(string name, Color color, Action onTaken)
    {
        if (IsWaiting || IsTaken) return false;
        IsWaiting = true;
        keyName = name;
        taken = onTaken;
        if (tagRenderer != null) tagRenderer.material.color = color;
        if (containerBlocker != null) containerBlocker.enabled = false;
        if (container != null && !container.IsOpen) container.Open();
        StartCoroutine(Appear());
        return true;
    }

    IEnumerator Appear()
    {
        if (container != null) yield return new WaitForSeconds(container.OpenSeconds * 0.6f);
        bornAt = Time.time;
        if (model != null) model.gameObject.SetActive(true);
        if (glow != null) glow.enabled = true;
        FurnitureSounds.Play(FurnitureSounds.Kind.Chime, transform.position);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, appearSeconds))
        {
            float k = 1f + 1.7f * Mathf.Pow(t - 1f, 3f) + 0.7f * Mathf.Pow(t - 1f, 2f);   // settles with a tiny overshoot
            if (model != null) model.localScale = fullScale * Mathf.Max(0.01f, k);
            if (glow != null) glow.intensity = glowIntensity * t;
            yield return null;
        }
        if (model != null) model.localScale = fullScale;
        if (box != null) box.enabled = true;
        ready = true;
    }

    void Update()
    {
        if (!IsWaiting || model == null || !model.gameObject.activeSelf) return;
        float age = Time.time - bornAt;
        model.localPosition = restPosition + Vector3.up * (Mathf.Sin(age * 2f) * 0.008f);
        model.localRotation = Quaternion.Euler(0f, age * 45f, 0f) * restRotation;
        if (ready && glow != null) glow.intensity = glowIntensity * (0.8f + 0.2f * Mathf.Sin(age * 3f));
    }

    public void Interact()
    {
        if (!CanFocus) return;
        IsWaiting = false;   // from here on it can't be taken again
        IsTaken = true;
        ready = false;
        if (box != null) box.enabled = false;
        StartCoroutine(Take());
    }

    IEnumerator Take()
    {
        FurnitureSounds.Play(FurnitureSounds.Kind.Pickup, transform.position);
        var cam = Camera.main;
        if (model != null && cam != null)
        {
            // Follows the camera, so the player can keep walking.
            model.SetParent(cam.transform, true);
            Vector3 fromPos = model.localPosition, held = new Vector3(0f, -0.02f, 0.55f), strip = new Vector3(0.42f, 0.26f, 0.6f);
            Quaternion fromRot = model.localRotation, upright = Quaternion.Euler(0f, 0f, -18f);
            float light = glow != null ? glow.intensity : 0f;
            Vector3 size = model.localScale;
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, liftSeconds))
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                model.localPosition = Vector3.Lerp(fromPos, held, k);
                model.localRotation = Quaternion.Slerp(fromRot, upright, k);
                if (glow != null) glow.intensity = light * (1f - k);
                yield return null;
            }
            if (glow != null) glow.enabled = false;
            FurnitureSounds.Play2D(FurnitureSounds.Kind.KeySting);
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, showSeconds))
            {
                model.localPosition = held;
                model.localRotation = upright * Quaternion.Euler(0f, Mathf.SmoothStep(0f, 360f, t), 0f);
                yield return null;
            }
            for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.05f, stowSeconds))
            {
                float k = t * t;
                model.localPosition = Vector3.Lerp(held, strip, k);
                model.localScale = size * Mathf.Lerp(1f, 0.1f, k);
                yield return null;
            }
            Destroy(model.gameObject);
        }
        if (glow != null) glow.enabled = false;
        var done = taken;
        taken = null;
        done?.Invoke();
    }
}
