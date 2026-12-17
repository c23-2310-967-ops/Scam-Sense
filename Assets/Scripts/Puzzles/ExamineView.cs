using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Examine mode (2026-12-17 gameplay pass, plan A2): a small piece of evidence (a photo, a flyer, a note, a list) is
/// taken in the hand and held in front of the camera instead of opening a full-screen panel. The player turns it
/// (drag, A/D, arrow keys) or flips it (F, or the FLIP button); what is written on the back is only revealed once the
/// back has really been seen, which is when the room's puzzle counts it as found (see PuzzleDirector).
/// R (READ) puts it down and opens the full-size reader instead; E, Esc or PUT BACK returns it to the room.
///
/// The object is a generated card (no art needed) drawn by a small overlay camera on its own layer, so it can never
/// clip into a wall or the desk. The room behind it dims a little. While open it holds the InteractionGate, so the
/// player is frozen and the cursor is free, like every other panel.
/// </summary>
public class ExamineView : MonoBehaviour
{
    public struct Request
    {
        public string title;
        /// <summary>Text on the front (rich text).</summary>
        public string front;
        /// <summary>Text on the back; empty = the back is blank.</summary>
        public string back;
        /// <summary>Draw a photo on the front (the text becomes its caption).</summary>
        public bool photo;
        /// <summary>Where the object lies in the room (it is lifted from there and put back there).</summary>
        public Vector3 from;
        /// <summary>Called once, the first time the back faces the player.</summary>
        public Action onBackSeen;
        /// <summary>Called when the object has been put back (readInFull: the player asked for the full-size reader).</summary>
        public Action<bool> onClosed;
    }

    public const int Layer = 31;   // unnamed in the TagManager; used only while something is examined
    const float HoldDistance = 0.46f;
    static ExamineView instance;

    public static bool IsOpen => instance != null && instance.open;

    Request req;
    bool open, backSeen, closing, readInFull;
    Camera main, overlay;
    int mainMask;
    Transform card, pivot;
    RectTransform ui;
    TMP_Text hintText;
    CanvasGroup dim;
    float yaw, pitch, targetYaw, targetPitch, backFacingFor, openedAt;

    /// <summary>Takes the object in hand. Returns false if another panel is open.</summary>
    public static bool Open(Request r)
    {
        if (InteractionGate.UIOpen) return false;
        var cam = Camera.main;
        if (cam == null) return false;
        if (instance == null) instance = new GameObject("ExamineView").AddComponent<ExamineView>();
        instance.Begin(r, cam);
        return true;
    }

    void OnDestroy()
    {
        if (open) Restore();
        if (instance == this) instance = null;
    }

    void Begin(Request r, Camera cam)
    {
        req = r;
        main = cam;
        open = true;
        backSeen = closing = readInFull = false;
        openedAt = Time.unscaledTime;
        backFacingFor = 0f;
        yaw = targetYaw = 0f;
        pitch = targetPitch = 0f;
        InteractionGate.Acquire(this);
        InteractionGate.PushEscapeHandler(this, () => { Close(false); return true; });

        // Overlay camera: renders only the examined object, on top of the room, with its own near plane.
        if (overlay == null)
        {
            var go = new GameObject("ExamineCamera");
            overlay = go.AddComponent<Camera>();
            overlay.clearFlags = CameraClearFlags.Depth;
            overlay.cullingMask = 1 << Layer;
            overlay.nearClipPlane = 0.05f;
            overlay.farClipPlane = 5f;
        }
        overlay.transform.SetParent(main.transform, false);
        overlay.transform.localPosition = Vector3.zero;
        overlay.transform.localRotation = Quaternion.identity;
        overlay.fieldOfView = main.fieldOfView;
        overlay.depth = main.depth + 1f;
        overlay.gameObject.SetActive(true);
        mainMask = main.cullingMask;
        main.cullingMask &= ~(1 << Layer);

        BuildCard();
        BuildUI();
        FurnitureSounds.Play2D(FurnitureSounds.Kind.PaperRustle, 0.7f);
        StartCoroutine(Lift(true));
    }

    // ---------- Update ----------

    void Update()
    {
        if (!open || closing || card == null) return;
        if (Time.unscaledTime - openedAt < 0.25f) return;   // the E press that picked it up must not put it straight back
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        if (kb != null)
        {
            if (kb.fKey.wasPressedThisFrame) Flip();
            if (kb.rKey.wasPressedThisFrame) { Close(true); return; }
            if (kb.eKey.wasPressedThisFrame) { Close(false); return; }
            float turn = (kb.dKey.isPressed || kb.rightArrowKey.isPressed ? 1f : 0f) - (kb.aKey.isPressed || kb.leftArrowKey.isPressed ? 1f : 0f);
            float tilt = (kb.wKey.isPressed || kb.upArrowKey.isPressed ? 1f : 0f) - (kb.sKey.isPressed || kb.downArrowKey.isPressed ? 1f : 0f);
            targetYaw += turn * 140f * Time.unscaledDeltaTime;
            targetPitch = Mathf.Clamp(targetPitch + tilt * 90f * Time.unscaledDeltaTime, -55f, 55f);
        }
        // Drag to turn (mouse or touch). Clicks on the buttons don't turn it.
        Vector2 drag = Vector2.zero;
        if (mouse != null && mouse.leftButton.isPressed && !OverButton()) drag = mouse.delta.ReadValue();
        else if (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed) drag = Touchscreen.current.primaryTouch.delta.ReadValue();
        targetYaw += drag.x * 0.35f;
        targetPitch = Mathf.Clamp(targetPitch - drag.y * 0.25f, -55f, 55f);

        float k = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
        yaw = Mathf.Lerp(yaw, targetYaw, k);
        pitch = Mathf.Lerp(pitch, targetPitch, k);
        pivot.localRotation = Quaternion.Euler(pitch, yaw, 0f);

        // The back faces the player: count it as seen after a short look.
        bool backFacing = Vector3.Dot(card.forward, overlay.transform.forward) < -0.55f;   // front normal is -forward
        backFacingFor = backFacing ? backFacingFor + Time.unscaledDeltaTime : 0f;
        if (!backSeen && backFacingFor > 0.35f && !string.IsNullOrEmpty(req.back))
        {
            backSeen = true;
            FurnitureSounds.Play2D(FurnitureSounds.Kind.PaperRustle, 0.5f);
            req.onBackSeen?.Invoke();
            UpdateHint();
        }
    }

    static bool OverButton() =>
        UnityEngine.EventSystems.EventSystem.current != null && UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject();

    void Flip()
    {
        targetYaw = Mathf.Round(targetYaw / 180f) * 180f + 180f;
        targetPitch = 0f;
        FurnitureSounds.Play2D(FurnitureSounds.Kind.PaperRustle, 0.45f);
    }

    void Close(bool full)
    {
        if (!open || closing) return;
        closing = true;
        readInFull = full;
        StartCoroutine(Lift(false));
    }

    // ---------- Motion ----------

    Vector3 HoldPoint => new Vector3(0f, -0.015f, HoldDistance);

    IEnumerator Lift(bool up)
    {
        Vector3 roomLocal = main.transform.InverseTransformPoint(req.from);
        if (roomLocal.z < 0.3f) roomLocal = new Vector3(roomLocal.x, -0.5f, 0.6f);   // behind the player: rise from below
        Vector3 a = up ? roomLocal : HoldPoint, b = up ? HoldPoint : roomLocal;
        Quaternion ra = up ? Quaternion.Euler(70f, 0f, 15f) : Quaternion.identity, rb = up ? Quaternion.identity : Quaternion.Euler(70f, 0f, -10f);
        float sa = up ? 0.3f : 1f, sb = up ? 1f : 0.3f;
        if (dim != null) dim.alpha = up ? 0f : 1f;
        const float T = 0.42f;
        for (float t = 0f; t < T; t += Time.unscaledDeltaTime)
        {
            float e = up ? 1f - Mathf.Pow(1f - t / T, 3f) : Mathf.Pow(t / T, 2f);
            card.parent.localPosition = Vector3.LerpUnclamped(a, b, e) + Vector3.up * Mathf.Sin(e * Mathf.PI) * 0.04f;
            card.parent.localRotation = Quaternion.Slerp(ra, rb, e);
            card.parent.localScale = Vector3.one * Mathf.Lerp(sa, sb, e);
            if (dim != null) dim.alpha = up ? e : 1f - e;
            yield return null;
        }
        card.parent.localPosition = b;
        card.parent.localRotation = rb;
        card.parent.localScale = Vector3.one * sb;
        if (!up) Finish();
    }

    void Finish()
    {
        Restore();
        var cb = req.onClosed;
        bool full = readInFull;
        req = default;
        cb?.Invoke(full);
    }

    void Restore()
    {
        open = false;
        closing = false;
        if (main != null) main.cullingMask = mainMask;
        if (overlay != null) overlay.gameObject.SetActive(false);
        if (pivot != null) Destroy(pivot.parent.gameObject);
        if (ui != null) Destroy(ui.gameObject);
        card = pivot = null;
        ui = null;
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
    }

    // ---------- Building ----------

    void BuildCard()
    {
        // holder (lift motion) > pivot (player's turning) > card (paper)
        var holder = new GameObject("ExaminedObject").transform;
        holder.SetParent(overlay.transform, false);
        pivot = new GameObject("Pivot").transform;
        pivot.SetParent(holder, false);
        float w = req.photo ? 0.2f : 0.21f, h = req.photo ? 0.15f : 0.28f;

        var paper = GameObject.CreatePrimitive(PrimitiveType.Cube);
        paper.name = "Card";
        Destroy(paper.GetComponent<Collider>());
        card = paper.transform;
        card.SetParent(pivot, false);
        card.localScale = new Vector3(w, h, 0.003f);
        // Front faces the camera: the card's -Z side (TMP text reads toward -Z by default).
        var mr = paper.GetComponent<MeshRenderer>();
        mr.sharedMaterial = PaperMaterial(req.photo ? new Color(0.96f, 0.95f, 0.92f) : new Color(0.97f, 0.96f, 0.91f));
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        float textTop = h * 0.5f - 0.012f;
        if (req.photo)
        {
            var img = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(img.GetComponent<Collider>());
            img.name = "Photo";
            img.transform.SetParent(pivot, false);
            img.transform.localPosition = new Vector3(0f, 0.012f, -0.0018f);
            img.transform.localScale = new Vector3(w - 0.02f, h - 0.05f, 0.0005f);
            img.GetComponent<MeshRenderer>().sharedMaterial = PaperMaterial(new Color(0.42f, 0.56f, 0.62f));
            var sun = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(sun.GetComponent<Collider>());
            sun.transform.SetParent(pivot, false);
            sun.transform.localPosition = new Vector3(0f, -0.012f, -0.0021f);
            sun.transform.localScale = new Vector3(w - 0.02f, (h - 0.05f) * 0.45f, 0.0005f);
            sun.GetComponent<MeshRenderer>().sharedMaterial = PaperMaterial(new Color(0.48f, 0.6f, 0.4f));
            textTop = -h * 0.5f + 0.024f;
        }
        AddText("FrontText", req.front, new Vector3(0f, textTop, -0.0026f), Quaternion.identity, w - 0.024f, req.photo ? 0.02f : h - 0.024f, req.photo);
        if (!string.IsNullOrEmpty(req.back))
            AddText("BackText", req.back, new Vector3(0f, h * 0.5f - 0.02f, 0.0026f), Quaternion.Euler(0f, 180f, 0f), w - 0.03f, h - 0.04f, false, handwritten: true);
        SetLayer(holder.gameObject);
    }

    void AddText(string name, string text, Vector3 pos, Quaternion rot, float width, float height, bool caption, bool handwritten = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(pivot, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        var t = go.AddComponent<TextMeshPro>();
        if (UIKit.BodyFont != null) t.font = UIKit.BodyFont;
        t.text = text ?? "";
        t.color = handwritten ? new Color(0.12f, 0.2f, 0.55f) : new Color(0.13f, 0.14f, 0.17f);
        t.fontStyle = handwritten ? FontStyles.Italic : FontStyles.Normal;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.05f;
        t.fontSizeMax = caption ? 0.13f : handwritten ? 0.2f : 0.11f;
        t.alignment = caption ? TextAlignmentOptions.Bottom : handwritten ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Truncate;
        var rt = t.rectTransform;
        rt.sizeDelta = new Vector2(width, height);
        rt.pivot = caption ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 1f);
    }

    static Material paperCache;
    static Material PaperMaterial(Color c)
    {
        if (paperCache == null)
        {
            var sh = Shader.Find("Standard");
            if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
            paperCache = new Material(sh) { name = "ExaminePaper" };
            if (paperCache.HasProperty("_Glossiness")) paperCache.SetFloat("_Glossiness", 0.15f);
        }
        var m = new Material(paperCache);
        m.color = c;
        return m;
    }

    static void SetLayer(GameObject go)
    {
        go.layer = Layer;
        foreach (Transform c in go.transform) SetLayer(c.gameObject);
    }

    void BuildUI()
    {
        ui = UIKit.CreateCanvas(transform, "Examine Canvas", 40);
        // Screen Space - Camera on the room camera: the dimmed room is drawn under the held object (overlay camera).
        var canvas = ui.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = main;
        canvas.planeDistance = main.nearClipPlane + 0.02f;
        ui.gameObject.layer = 0;

        var shade = UIKit.Rect("Dim", ui);
        shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one;
        shade.offsetMin = shade.offsetMax = Vector2.zero;
        UIKit.AddImage(shade, new Color(0.02f, 0.03f, 0.05f, 0.55f)).raycastTarget = false;
        dim = shade.gameObject.AddComponent<CanvasGroup>();
        dim.alpha = 0f;

        var title = UIKit.Text(ui, "Title", $"<b>{req.title}</b>", 30, UIKit.TextPrimary, TextAlignmentOptions.Center);
        UIKit.Place((RectTransform)title.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 50f));

        var bar = UIKit.Rect("Buttons", ui);
        UIKit.Place(bar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(900f, 64f));
        var hl = UIKit.Horizontal(bar, 18, TextAnchor.MiddleCenter);
        hl.childForceExpandWidth = false;
        Btn(bar, TouchMode.Pick("FLIP  [F]", "FLIP"), Flip, UIKit.HudVariant.Primary);
        Btn(bar, TouchMode.Pick("READ  [R]", "READ"), () => Close(true), UIKit.HudVariant.Secondary);
        Btn(bar, TouchMode.Pick("PUT BACK  [E]", "PUT BACK"), () => Close(false), UIKit.HudVariant.Secondary);

        hintText = UIKit.Text(ui, "Hint", "", 22, UIKit.TextSecondary, TextAlignmentOptions.Center);
        UIKit.Place((RectTransform)hintText.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 116f), new Vector2(1000f, 36f));
        UpdateHint();
    }

    void Btn(RectTransform bar, string label, UnityEngine.Events.UnityAction a, UIKit.HudVariant v)
    {
        var b = UIKit.HudButton(bar, label, a, v, 22f);
        UIKit.Size(b, 230f, 58f);
    }

    void UpdateHint()
    {
        if (hintText == null) return;
        bool hasBack = !string.IsNullOrEmpty(req.back);
        hintText.text = TouchMode.Words(hasBack && !backSeen
            ? TouchMode.Pick("Drag or use A / D to turn it. Is anything on the back?", "Drag to turn it. Is anything on the back?")
            : TouchMode.Pick("Drag or use A / D to turn it.", "Drag to turn it."));
    }
}
