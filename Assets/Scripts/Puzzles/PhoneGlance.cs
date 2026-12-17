using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A text message held up on the player's phone without stopping play (2026-12-17 gameplay pass, plan A3.1): the
/// Level 3 one-time code. The phone slides up in the lower-left corner with the message and a bar showing how long
/// the code stays valid, so the player walks to the locker and reads the code off the phone at the keypad. It stays
/// visible over the code lock panel and hides while any other panel (a message, a call, the reader) is open; the
/// countdown pauses then too. When it runs out the code is marked expired and the reader can be scanned again.
/// Built in code with UIKit; no scene setup.
/// </summary>
public class PhoneGlance : MonoBehaviour
{
    static PhoneGlance instance;

    RectTransform root, phone;
    CanvasGroup group;
    TMP_Text sender, body, status;
    RectTransform barFill;
    float seconds, left;
    bool running, expired;
    Action onExpired;
    float shown;   // 0 hidden .. 1 shown (eased)

    /// <summary>The code on screen has run out.</summary>
    public static bool Expired => instance != null && instance.expired;
    public static bool Active => instance != null && (instance.running || instance.expired);

    /// <summary>Shows a text on the phone. <paramref name="validFor"/> 0 = no expiry.</summary>
    public static void Show(string from, string text, float validFor, Action expiredCallback = null)
    {
        if (instance == null) instance = new GameObject("PhoneGlance").AddComponent<PhoneGlance>();
        instance.Begin(from, text, validFor, expiredCallback);
    }

    /// <summary>Puts the phone away (the code was used).</summary>
    public static void Hide()
    {
        if (instance == null) return;
        instance.running = false;
        instance.expired = false;
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void Begin(string from, string text, float validFor, Action expiredCallback)
    {
        if (root == null) Build();
        sender.text = $"<b>{from}</b>   <color={UIKit.HexSecondary}><size=80%>now</size></color>";
        body.text = text;
        seconds = left = validFor;
        running = true;
        expired = false;
        onExpired = expiredCallback;
        barFill.parent.gameObject.SetActive(validFor > 0f);
        Refresh();
        FurnitureSounds.Play2D(FurnitureSounds.Kind.Buzz, 0.7f);
    }

    void Update()
    {
        if (root == null) return;
        // Visible over the code lock (you read the code off it); hidden while a message, call or reader is open.
        bool otherPanel = InteractionGate.UIOpen && !CodeLockUI.IsOpen;
        bool want = (running || expired) && !otherPanel && !PauseMenu.IsPaused;
        shown = Mathf.MoveTowards(shown, want ? 1f : 0f, Time.unscaledDeltaTime / 0.3f);
        float e = 1f - Mathf.Pow(1f - shown, 3f);
        phone.anchoredPosition = new Vector2(40f, Mathf.Lerp(-560f, 40f, e));
        group.alpha = e;
        root.gameObject.SetActive(shown > 0.001f);

        if (running && seconds > 0f && !otherPanel && !PauseMenu.IsPaused)
        {
            left -= Time.deltaTime;
            if (left <= 0f)
            {
                left = 0f;
                running = false;
                expired = true;
                FurnitureSounds.Play2D(FurnitureSounds.Kind.Mismatch, 0.6f);
                onExpired?.Invoke();
            }
            Refresh();
        }
    }

    void Refresh()
    {
        float k = seconds > 0f ? Mathf.Clamp01(left / seconds) : 1f;
        barFill.anchorMax = new Vector2(k, 1f);
        barFill.GetComponent<Image>().color = k > 0.33f ? UIKit.Accent : UIKit.ToneColor(UIKit.PopupTone.Warning);
        status.text = expired
            ? $"<color={UIKit.HexDanger}><b>Code expired.</b></color> Scan your badge again for a new one."
            : seconds > 0f ? $"Valid for <b>{Mathf.CeilToInt(left)} s</b>" : "";
    }

    void Build()
    {
        root = UIKit.CreateCanvas(transform, "PhoneGlance Canvas", 60);
        phone = UIKit.Rect("Phone", root);
        UIKit.Place(phone, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(40f, -560f), new Vector2(380f, 300f));
        UIKit.AddImage(phone, new Color(0.06f, 0.07f, 0.09f, 0.97f), rounded: true).raycastTarget = false;
        group = phone.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;

        var screen = UIKit.Rect("Screen", phone);
        screen.anchorMin = Vector2.zero; screen.anchorMax = Vector2.one;
        screen.offsetMin = new Vector2(14f, 14f); screen.offsetMax = new Vector2(-14f, -26f);
        UIKit.AddImage(screen, new Color(0.11f, 0.13f, 0.17f, 1f), rounded: true).raycastTarget = false;
        var v = UIKit.Vertical(screen, 16, 8);

        var title = UIKit.Text(screen, "App", $"<color={UIKit.HexAccent}><b>MESSAGES</b></color>", 15, UIKit.TextSecondary, bold: true);
        title.characterSpacing = 3f;
        sender = UIKit.Text(screen, "Sender", "", 20, UIKit.TextPrimary);
        var bubble = UIKit.Rect("Bubble", screen);
        UIKit.AddImage(bubble, new Color(0.2f, 0.24f, 0.31f, 1f), rounded: true).raycastTarget = false;
        UIKit.Vertical(bubble, 12, 0);
        UIKit.FitHeight(bubble);
        body = UIKit.Text(bubble, "Body", "", 21, UIKit.TextPrimary);
        body.lineSpacing = 4f;

        var track = UIKit.Rect("Expiry", screen);
        UIKit.Size(track, -1, 6);
        UIKit.AddImage(track, UIKit.Border, rounded: true).raycastTarget = false;
        barFill = UIKit.Rect("Fill", track);
        barFill.anchorMin = Vector2.zero; barFill.anchorMax = Vector2.one;
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
        UIKit.AddImage(barFill, UIKit.Accent, rounded: true).raycastTarget = false;
        status = UIKit.Text(screen, "Status", "", 17, UIKit.TextSecondary);
        root.gameObject.SetActive(false);
    }
}
