using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Makes &lt;link="id"&gt; parts of a TextMeshPro text clickable (mouse click or touch tap, through the EventSystem).
/// Used by Investigation Mode for inspectable words in a message. Nothing is ever opened - it only reports the id.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class InvestigationLinkText : MonoBehaviour, IPointerClickHandler
{
    public Action<string> clicked;
    TMP_Text text;

    void Awake()
    {
        text = GetComponent<TMP_Text>();
        text.raycastTarget = true;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (text == null || clicked == null) return;
        var canvas = text.canvas;
        // The camera that raycast this click (null for overlay canvases; Camera.main for world canvases without one).
        Camera cam = canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null
                   : eventData.pressEventCamera != null ? eventData.pressEventCamera
                   : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
        int index = TMP_TextUtilities.FindIntersectingLink(text, eventData.position, cam);
        if (index < 0 && TouchMode.On) index = NearestLink(eventData.position, cam);
        if (index < 0 || index >= text.textInfo.linkCount) return;
        clicked(text.textInfo.linkInfo[index].GetLinkID());
    }

    /// <summary>A fingertip is wider than a word is tall: the link within about 4 mm of the tap, or -1.</summary>
    int NearestLink(Vector2 tap, Camera cam)
    {
        float step = (Screen.dpi > 0f ? Screen.dpi : 400f) * 0.05f;
        for (int ring = 1; ring <= 3; ring++)
            for (int i = 0; i < 8; i++)
            {
                var offset = (Vector2)(Quaternion.Euler(0f, 0f, i * 45f) * Vector2.up) * (step * ring);
                int index = TMP_TextUtilities.FindIntersectingLink(text, tap + offset, cam);
                if (index >= 0) return index;
            }
        return -1;
    }
}
