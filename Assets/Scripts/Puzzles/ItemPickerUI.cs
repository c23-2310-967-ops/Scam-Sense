using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// "Use which item?" (2026-12-17 gameplay pass, plan B1): at a lock that wants a deliberate choice, the player picks
/// one of the items they carry (buttons, or the number keys 1-6). The director checks the choice; a wrong item gets a
/// line saying why it doesn't fit, nothing is used up. Builds itself with UIKit, holds the InteractionGate while open,
/// Esc or CANCEL leaves.
/// </summary>
public class ItemPickerUI : MonoBehaviour
{
    const int SortingOrder = 39;
    static ItemPickerUI instance;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.gameObject.activeSelf;

    RectTransform root, list;
    TMP_Text titleText;
    readonly List<string> ids = new List<string>();
    Action<string> onPick;
    PopupAnimator anim;
    LevelHUD hud;

    /// <summary>items: (id, display name, description).</summary>
    public static bool Open(string title, IList<(string id, string name, string desc)> items, Action<string> pick)
    {
        if (items == null || items.Count == 0 || pick == null || InteractionGate.UIOpen || PauseMenu.IsPaused) return false;
        if (instance == null) instance = new GameObject("ItemPickerUI").AddComponent<ItemPickerUI>();
        instance.Show(title, items, pick);
        return true;
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        Build();
        root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
        InteractionGate.Release(this);
        InteractionGate.RemoveEscapeHandler(this);
    }

    void Show(string title, IList<(string id, string name, string desc)> items, Action<string> pick)
    {
        onPick = pick;
        titleText.text = title;
        ids.Clear();
        foreach (Transform c in list) Destroy(c.gameObject);
        for (int i = 0; i < items.Count && i < 6; i++)
        {
            var it = items[i];
            ids.Add(it.id);
            string id = it.id;
            string label = TouchMode.Pick($"<color={UIKit.HexAccent}><b>{i + 1}</b></color>   ", "") + $"<b>{Cap(it.name)}</b>" +
                           (string.IsNullOrEmpty(it.desc) ? "" : $"\n<size=78%><color={UIKit.HexSecondary}>{it.desc}</color></size>");
            var b = UIKit.HudButton(list, label, () => Choose(id), UIKit.HudVariant.Secondary, 22);
            UIKit.Size(b, 760f, 84f);
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null) { t.alignment = TextAlignmentOptions.MidlineLeft; t.margin = new Vector4(24, 0, 24, 0); }
        }
        root.gameObject.SetActive(true);
        if (anim != null) anim.Open();
        InteractionGate.Acquire(this);
        InteractionGate.PushEscapeHandler(this, () => { Close(); return true; });
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.SetVisible(false);
        FurnitureSounds.Play2D(FurnitureSounds.Kind.Pickup, 0.6f);
    }

    void Update()
    {
        if (!IsOpen) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        for (int i = 0; i < ids.Count; i++)
            if (kb[UnityEngine.InputSystem.Key.Digit1 + i].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.Numpad1 + i].wasPressedThisFrame) { Choose(ids[i]); return; }
    }

    void Choose(string id)
    {
        var cb = onPick;
        Close();
        cb?.Invoke(id);
    }

    void Close()
    {
        if (!IsOpen) return;
        root.gameObject.SetActive(false);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
        InteractionGate.ConsumeInteract();   // the closing click / key must not re-trigger the furniture
        if (hud != null) hud.SetVisible(true);
    }

    static string Cap(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "ItemPicker Canvas", SortingOrder);
        UIKit.Dimmer(root, 0.7f);
        var panel = UIKit.Rect("Panel", root);
        anim = panel.gameObject.AddComponent<PopupAnimator>();
        UIKit.Place(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(860, 0));
        UIKit.PanelImage(panel);
        UIKit.AccentStrip(panel, null, 8f);
        var v = UIKit.Vertical(panel, 40, 14);
        v.padding.left = 50;
        UIKit.FitHeight(panel);
        var kind = UIKit.Text(panel, "Kind", "USE AN ITEM", 20, UIKit.Accent, bold: true);
        kind.characterSpacing = 4f;
        titleText = UIKit.Text(panel, "Title", "", 34, UIKit.TextPrimary, bold: true);
        list = UIKit.Rect("Items", panel);
        UIKit.Vertical(list, 0, 10);
        UIKit.FitHeight(list);
        var cancel = UIKit.HudButton(panel, TouchMode.Pick("CANCEL   Esc", "CANCEL"), Close, UIKit.HudVariant.Secondary, 22);
        UIKit.Size(cancel, 260f, 60f);
    }
}
