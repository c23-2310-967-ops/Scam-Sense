using UnityEngine;

/// <summary>Phone-only: shrinks a centred panel that is taller than the screen until all of it shows.</summary>
public class FitToScreen : MonoBehaviour
{
    const float Margin = 16f;
    float lastHeight;

    public static void On(RectTransform panel)
    {
        if (TouchMode.On && panel != null && panel.GetComponent<FitToScreen>() == null) panel.gameObject.AddComponent<FitToScreen>();
    }

    void OnEnable() => lastHeight = 0f;

    void LateUpdate()
    {
        var r = (RectTransform)transform;
        float fit = Scale(r.rect.height, TouchMode.CanvasHeight);
        // Opening animations may scale the panel too: only ever make it smaller than they do, unless its size changed.
        if (Mathf.Abs(r.rect.height - lastHeight) > 1f || r.localScale.x > fit) r.localScale = Vector3.one * fit;
        lastHeight = r.rect.height;
    }

    public static float Scale(float height, float canvasHeight) =>
        height <= 0f ? 1f : Mathf.Min(1f, (canvasHeight - Margin * 2f) / height);
}
