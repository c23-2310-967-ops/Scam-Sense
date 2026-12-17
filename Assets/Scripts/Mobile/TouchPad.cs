using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// An invisible touch area. As a look pad it adds up how far the finger moved; as a stick it reports the direction
/// from where the finger landed (the stick appears under the thumb).
/// </summary>
public class TouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IInitializePotentialDragHandler, IDragHandler
{
    public bool stick;
    /// <summary>The stick's base and knob (stick only).</summary>
    public RectTransform stickBase, knob;
    public float radius = 110f;

    /// <summary>Stick direction, length 0 to 1.</summary>
    public Vector2 Value { get; private set; }

    Vector2 moved, restPosition;
    int finger = int.MinValue;

    void Start()
    {
        if (stickBase != null) restPosition = stickBase.anchoredPosition;
    }

    /// <summary>How far the finger moved since the last call, as pixels of a 1080-high screen.</summary>
    public Vector2 TakeMoved()
    {
        var m = moved;
        moved = Vector2.zero;
        return m;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (finger != int.MinValue) return;   // the first finger keeps the pad
        finger = e.pointerId;
        if (!stick) return;
        if (LocalPoint(e, out var p)) stickBase.anchoredPosition = p;
        Value = Vector2.zero;
        knob.anchoredPosition = Vector2.zero;
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != finger) return;
        if (!stick) { moved += e.delta * (1080f / Mathf.Max(1, Screen.height)); return; }
        if (!LocalPoint(e, out var p)) return;
        var offset = Vector2.ClampMagnitude(p - stickBase.anchoredPosition, radius);
        knob.anchoredPosition = offset;
        Value = offset.magnitude < radius * 0.12f ? Vector2.zero : offset / radius;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId == finger) Release();
    }

    void OnDisable() => Release();

    void Release()
    {
        finger = int.MinValue;
        Value = moved = Vector2.zero;
        if (!stick || stickBase == null) return;
        if (restPosition != Vector2.zero) stickBase.anchoredPosition = restPosition;
        knob.anchoredPosition = Vector2.zero;
    }

    /// <summary>The finger in the pad's own space, measured from its bottom-left corner (where the stick is anchored).</summary>
    bool LocalPoint(PointerEventData e, out Vector2 p)
    {
        var r = (RectTransform)transform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out p)) return false;
        p -= r.rect.min;
        return true;
    }
}
