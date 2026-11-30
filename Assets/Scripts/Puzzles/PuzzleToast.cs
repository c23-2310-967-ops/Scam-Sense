using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Fallback toast for scenes without a LevelHUD (the escape-room sandbox). Rooms with a LevelHUD use its toast.
/// </summary>
public class PuzzleToast : MonoBehaviour
{
    static PuzzleToast instance;
    RectTransform pill;
    TMP_Text text;
    Coroutine running;

    public static void Show(string message, float seconds = 3.5f)
    {
        if (string.IsNullOrEmpty(message)) return;
        if (instance == null) instance = new GameObject("PuzzleToast").AddComponent<PuzzleToast>();
        instance.Display(message, seconds);
    }

    void Awake()
    {
        var root = UIKit.CreateCanvas(transform, "Toast Canvas", 14);
        var raycaster = root.GetComponent<UnityEngine.UI.GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = false;
        pill = UIKit.Rect("Pill", root);
        UIKit.Place(pill, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 150), new Vector2(1100, 84));
        UIKit.PanelImage(pill, new Color(UIKit.Background.r, UIKit.Background.g, UIKit.Background.b, 0.92f)).raycastTarget = false;
        text = UIKit.Text(pill, "Text", "", 24, UIKit.TextPrimary, TextAlignmentOptions.Center);
        UIKit.Stretch(text.rectTransform, 14f);
        text.raycastTarget = false;
        pill.gameObject.SetActive(false);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Display(string message, float seconds)
    {
        text.text = message;
        pill.gameObject.SetActive(true);
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(Hide(seconds));
    }

    IEnumerator Hide(float seconds)
    {
        yield return new WaitForSecondsRealtime(seconds);
        pill.gameObject.SetActive(false);
        running = null;
    }
}
