using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The phone controls: a walking stick under the left thumb, drag anywhere else to look, and USE / JUMP / HINT
/// buttons under the right thumb. Shown only while the player can walk around; every open window (phone, computer,
/// question, pause menu, cutscene) hides them, so nothing covers what the player is reading.
/// Added by MobileRuntime in touch mode only.
/// </summary>
public class TouchControls : MonoBehaviour
{
    const int SortingOrder = 5;             // under the HUD (10), so its buttons stay tappable
    const float LookScale = 1.7f;           // finger travel compared with the mouse

    /// <summary>Walking direction from the stick (zero on a PC).</summary>
    public static Vector2 Move => instance != null && instance.Showing ? instance.movePad.Value : Vector2.zero;

    /// <summary>How far the player turned this frame, in mouse units.</summary>
    public static Vector2 LookDelta
    {
        get
        {
            if (instance == null) return Vector2.zero;
            if (instance.lookFrame != Time.frameCount)   // several scripts may ask in the same frame
            {
                instance.lookFrame = Time.frameCount;
                instance.look = instance.Showing ? instance.lookPad.TakeMoved() * LookScale : Vector2.zero;
            }
            return instance.look;
        }
    }

    static TouchControls instance;

    RectTransform root;
    TouchPad movePad, lookPad;
    Image useFill;
    TMP_Text jumpLabel;
    GameObject hintButton;
    InputManager player;
    Vector2 look;
    int lookFrame = -1;

    bool Showing => root != null && root.gameObject.activeSelf;

    void Awake()
    {
        instance = this;
        Build();
        root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void Update()
    {
        bool show = !InteractionGate.UIOpen && !PauseMenu.IsPaused && !SceneLoader.Busy && HasPlayer();
        if (show != root.gameObject.activeSelf) root.gameObject.SetActive(show);
        if (!show) return;

        // USE lights up when it would do something.
        useFill.color = Color.Lerp(useFill.color, InteractionPrompt.ActiveIsActionable ? new Color(0.08f, 0.55f, 0.78f, 0.92f)
                                                                                       : new Color(0.07f, 0.1f, 0.17f, 0.6f), Time.unscaledDeltaTime * 12f);
        string jump = SittableChair.PlayerSeated ? "STAND" : "JUMP";
        if (jumpLabel.text != jump) jumpLabel.text = jump;
        var puzzles = PuzzleDirector.Current;
        hintButton.SetActive(puzzles != null && puzzles.Set != null);
    }

    bool HasPlayer()
    {
        if (player == null && Time.frameCount % 10 == 0) player = FindFirstObjectByType<InputManager>(FindObjectsInactive.Exclude);
        return player != null;
    }

    // ---------- Build ----------

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "Touch Controls Canvas", SortingOrder);

        // Look: the whole screen, behind everything else.
        var lookRect = UIKit.Rect("LookArea", root);
        UIKit.Stretch(lookRect);
        UIKit.AddImage(lookRect, Color.clear);
        lookPad = lookRect.gameObject.AddComponent<TouchPad>();

        // Walk: the lower left part of the screen.
        var moveRect = UIKit.Rect("MoveArea", root);
        moveRect.anchorMin = Vector2.zero;
        moveRect.anchorMax = new Vector2(0.36f, 0.68f);
        moveRect.offsetMin = moveRect.offsetMax = Vector2.zero;
        UIKit.AddImage(moveRect, Color.clear);
        movePad = moveRect.gameObject.AddComponent<TouchPad>();
        movePad.stick = true;
        var ring = UIKit.Rect("Stick", moveRect);
        UIKit.Place(ring, Vector2.zero, new Vector2(0.5f, 0.5f), new Vector2(220f, 210f), new Vector2(260f, 260f));
        UIKit.AddImage(ring, new Color(0.05f, 0.1f, 0.18f, 0.45f), UIKit.CircleSprite).raycastTarget = false;
        var knob = UIKit.Rect("Knob", ring);
        UIKit.Place(knob, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(116f, 116f));
        UIKit.AddImage(knob, new Color(0.75f, 0.9f, 1f, 0.75f), UIKit.CircleSprite).raycastTarget = false;
        movePad.stickBase = ring;
        movePad.knob = knob;
        movePad.radius = 105f;

        // Buttons under the right thumb.
        useFill = RoundButton("USE", 188f, new Vector2(-56f, 56f), 38f, () => TouchMode.Tap(Key.E), out _);
        RoundButton("JUMP", 124f, new Vector2(-270f, 44f), 25f, () => TouchMode.Tap(Key.Space), out jumpLabel);
        hintButton = RoundButton("HINT", 112f, new Vector2(-94f, 268f), 25f, () => TouchMode.Tap(Key.H), out _).gameObject;
    }

    Image RoundButton(string label, float size, Vector2 position, float fontSize, System.Action press, out TMP_Text text)
    {
        var r = UIKit.Rect(label + " Touch", root);
        UIKit.Place(r, new Vector2(1f, 0f), new Vector2(1f, 0f), position, new Vector2(size, size));
        var img = UIKit.AddImage(r, new Color(0.07f, 0.1f, 0.17f, 0.6f), UIKit.CircleSprite);
        text = UIKit.Text(r, "Label", label, fontSize, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        UIKit.Stretch(text.rectTransform);
        r.gameObject.AddComponent<TouchButton>().pressed = press;
        return img;
    }
}

/// <summary>Acts the moment it is touched (an ordinary Button waits until the finger lifts, which feels slow for a control).</summary>
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public System.Action pressed;

    public void OnPointerDown(PointerEventData e)
    {
        transform.localScale = Vector3.one * 0.92f;
        pressed?.Invoke();
    }

    public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one;
    void OnDisable() => transform.localScale = Vector3.one;
}
