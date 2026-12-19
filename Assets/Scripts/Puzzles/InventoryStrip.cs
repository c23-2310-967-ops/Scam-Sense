using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// A small HUD line (top right) with the items the player carries and a reminder of the Notebook key. It pulses when
/// an item is added and hides while any panel is open. Created by PuzzleDirector; builds itself with UIKit.
/// </summary>
public class InventoryStrip : MonoBehaviour
{
    const int SortingOrder = 11;   // just above the HUD

    PuzzleDirector director;
    RectTransform root, pill;
    TMP_Text text;
    CanvasGroup group;
    int lastCount = -1;

    static InventoryStrip current;
    static string roomKey;   // the key to the next room (RoomExitDoor); null = not owned

    /// <summary>Shows the key to the next room in the strip (null = none); a new one makes the strip pulse.</summary>
    public static void SetRoomKey(string keyName, bool isNew)
    {
        roomKey = keyName;
        if (current == null) return;
        current.Refresh();
        if (isNew && current.isActiveAndEnabled) current.StartCoroutine(current.Pulse());
    }

    void Awake() => current = this;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { current = null; roomKey = null; }

    public void Bind(PuzzleDirector d)
    {
        if (director != null) director.State.Changed -= Refresh;
        director = d;
        if (root == null) Build();
        if (director != null) director.State.Changed += Refresh;
        Refresh();
    }

    void OnDestroy()
    {
        if (director != null && director.State != null) director.State.Changed -= Refresh;
        if (current == this) current = null;
    }

    void LateUpdate()
    {
        if (group != null) group.alpha = InteractionGate.UIOpen || PauseMenu.IsPaused ? 0f : 1f;
    }

    void Refresh()
    {
        if (text == null || director == null) return;
        var s = director.State;
        var sb = new StringBuilder();
        if (!string.IsNullOrEmpty(roomKey)) sb.Append($"<color={UIKit.HexWarning}>KEY</color>  <b>{roomKey}</b>     ");
        if (s.Items.Count > 0)
        {
            sb.Append($"<color={UIKit.HexSecondary}>ITEMS</color>  ");
            for (int i = 0; i < s.Items.Count; i++)
                sb.Append(i > 0 ? "  ·  " : "").Append(director.Engine.ItemName(s.Items[i]));
            sb.Append("     ");
        }
        sb.Append(TouchMode.Pick($"{UIKit.Key("N")} Notebook", "<b>NOTEBOOK</b>") + (s.Notes.Count > 0 ? $" ({s.Notes.Count})" : ""));
        text.text = sb.ToString();
        if (lastCount >= 0 && s.Items.Count > lastCount && isActiveAndEnabled) StartCoroutine(Pulse());
        lastCount = s.Items.Count;
    }

    IEnumerator Pulse()
    {
        for (float t = 0f; t < 0.5f; t += Time.unscaledDeltaTime)
        {
            float k = 1f + Mathf.Sin(t / 0.5f * Mathf.PI) * 0.12f;
            pill.localScale = new Vector3(k, k, 1f);
            yield return null;
        }
        pill.localScale = Vector3.one;
    }

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "Inventory Canvas", SortingOrder);
        var raycaster = root.GetComponent<UnityEngine.UI.GraphicRaycaster>();
        if (raycaster != null) raycaster.enabled = TouchMode.On;   // display only on a PC; on a phone, tap it for the notebook
        // Below the HUD's MENU button (top right), sized to its text so it never hides behind the button.
        pill = UIKit.Rect("Pill", root);
        UIKit.Place(pill, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -96), new Vector2(0, 46));
        UIKit.PanelImage(pill, new Color(UIKit.Background.r, UIKit.Background.g, UIKit.Background.b, 0.88f)).raycastTarget = false;
        group = pill.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = TouchMode.On;
        if (TouchMode.On)
        {
            pill.sizeDelta = new Vector2(0, 62);
            pill.anchoredPosition = new Vector2(-28, -104);
            pill.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            pill.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(() => TouchMode.Tap(UnityEngine.InputSystem.Key.N));
        }
        var h = pill.gameObject.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
        h.padding = new RectOffset(18, 18, 8, 8);
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        var fit = pill.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
        fit.horizontalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        text = UIKit.Text(pill, "Text", "", 22, UIKit.TextPrimary, TextAlignmentOptions.MidlineRight);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
    }
}
