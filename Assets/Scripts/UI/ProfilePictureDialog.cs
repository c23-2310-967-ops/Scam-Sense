using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PROFILE PICTURE pop-up (opened from the career panel): choose a photo, turn it, remove it, and decide whether
/// other players see it on leaderboards. Every change is saved at once (ProfilePicture) and, for accounts, uploaded
/// in the background (AvatarCloudStore). Built in code in the UIKit style, on its own canvas above the menu panels.
/// </summary>
public class ProfilePictureDialog : MonoBehaviour
{
    const float Width = 820f;

    static ProfilePictureDialog open;

    ProfilePictureView preview;
    TMP_Text message, shareNote;
    Button chooseButton, rotateButton, removeButton, shareButton;
    bool confirmRemove;

    public static bool IsOpen => open != null;

    /// <summary>
    /// Adds the player's picture and an EDIT PHOTO button at the right end of a horizontal layout row (the career
    /// panel's tab row). <paramref name="addFx"/> gives the button the menu's hover and click sounds.
    /// </summary>
    public static void AddToRow(RectTransform row, Action<Button> addFx = null)
    {
        if (row == null) return;
        var spacer = UIKit.Rect("ProfileSpacer", row);
        UIKit.Size(spacer, 0, 56).flexibleWidth = 1f;

        var holder = UIKit.Rect("ProfilePictureHolder", row);
        UIKit.Size(holder, 56, 56);
        var pic = ProfilePictureView.Create(holder, 56);
        UIKit.Place(pic.Rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
        pic.ShowOwn();

        var edit = UIKit.HudButton(row, "EDIT PHOTO", () => Open(row), UIKit.HudVariant.Secondary, 22);
        edit.name = "EditPhoto";
        UIKit.Size(edit, 230, 56);
        addFx?.Invoke(edit);
    }

    /// <summary>Opens the dialog above everything on <paramref name="anyUnderCanvas"/>'s canvas.</summary>
    public static ProfilePictureDialog Open(Transform anyUnderCanvas)
    {
        if (open != null) return open;
        var canvas = anyUnderCanvas != null ? anyUnderCanvas.GetComponentInParent<Canvas>() : null;
        if (canvas == null) return null;
        var root = canvas.rootCanvas.transform;

        var host = UIKit.Rect("ProfilePictureDialog", root);
        UIKit.Stretch(host);
        var c = host.gameObject.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = canvas.rootCanvas.sortingOrder + 50;
        host.gameObject.AddComponent<GraphicRaycaster>();

        open = host.gameObject.AddComponent<ProfilePictureDialog>();
        open.Build(host);
        return open;
    }

    void OnDestroy() { if (open == this) open = null; }

    void Update()
    {
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Close();
    }

    void Build(RectTransform host)
    {
        UIKit.Dimmer(host);

        var p = UIKit.Rect("Panel", host);
        UIKit.Place(p, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Width, 0));
        UIKit.PanelImage(p);
        UIKit.AccentStrip(p);
        var v = UIKit.Vertical(p, 40, 18, TextAnchor.UpperCenter);
        v.padding.left = v.padding.right = 52;
        UIKit.FitHeight(p);

        var title = UIKit.Text(p, "Title", "PROFILE PICTURE", UIKit.SizeH2, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        title.characterSpacing = 3f;

        // Preview (centred in a fixed-height row)
        var row = UIKit.Rect("PreviewRow", p);
        UIKit.Size(row, -1, 230);
        preview = ProfilePictureView.Create(row, 220, "Preview");
        UIKit.Place(preview.Rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(220, 220));
        preview.ShowOwn();

        message = UIKit.Text(p, "Message", "", UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.Center);

        var buttons = UIKit.Rect("Buttons", p);
        UIKit.Horizontal(buttons, 16);
        UIKit.Size(buttons, -1, 60);
        chooseButton = UIKit.HudButton(buttons, "CHOOSE PHOTO", ChoosePhoto, UIKit.HudVariant.Primary, 24);
        rotateButton = UIKit.HudButton(buttons, "ROTATE", RotatePhoto, UIKit.HudVariant.Secondary, 24);
        removeButton = UIKit.HudButton(buttons, "REMOVE", RemovePhoto, UIKit.HudVariant.Danger, 24);

        UIKit.Divider(p);

        var shareHead = UIKit.Header(p, "LEADERBOARDS");
        shareHead.alignment = TextAlignmentOptions.Left;
        shareButton = UIKit.HudButton(p, "SHOW MY PHOTO: OFF", ToggleShare, UIKit.HudVariant.Secondary, 24);
        UIKit.Size(shareButton, -1, 58);
        shareNote = UIKit.Text(p, "ShareNote", "", UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.Left);

        var privacy = UIKit.Text(p, "Privacy",
            "Leaderboards are seen by every Scam Sense player. Choose a photo you're happy for anyone to see, " +
            "and don't show your full name, school ID, address or anything private. Other players only see your initials until you turn this on.",
            UIKit.SizeSmall, UIKit.TextSecondary, TextAlignmentOptions.Left);
        privacy.fontStyle = FontStyles.Italic;

        var done = UIKit.HudButton(p, "DONE", Close, UIKit.HudVariant.Secondary, 26);
        UIKit.Size(done, 240, 58);

        if (!NativeFilePicker.IsSupported) chooseButton.gameObject.SetActive(false);
        RefreshState(NativeFilePicker.IsSupported ? null : "Choosing a photo isn't available on this device yet.");
    }

    // ---------- State ----------

    static string Profile => ProfilePicture.CurrentProfile;

    static bool IsAccount => CloudAccountService.Exists && CloudAccountService.Instance.IsAccount;

    void RefreshState(string note = null, bool error = false)
    {
        var meta = ProfilePicture.GetMeta(Profile);
        bool has = meta.hasPicture;
        UIKit.SetLabel(chooseButton, has ? "CHANGE PHOTO" : "CHOOSE PHOTO");
        rotateButton.gameObject.SetActive(has);
        removeButton.gameObject.SetActive(has);
        UIKit.SetLabel(removeButton, confirmRemove ? "CONFIRM REMOVE" : "REMOVE");

        bool canShare = has && IsAccount;
        UIKit.SetLabel(shareButton, meta.showOnLeaderboard && canShare ? "SHOW MY PHOTO: ON" : "SHOW MY PHOTO: OFF");
        UIKit.SetInteractable(shareButton, canShare);
        shareNote.text =
            !IsAccount ? "Only accounts can show a photo on leaderboards. Your photo stays on this computer. Create an account to share it." :
            !has ? "Choose a photo first." :
            meta.showOnLeaderboard ? "Other players see this photo next to your name." :
            "Other players see your initials, not your photo.";

        string sync = IsAccount && meta.pending && AvatarCloudStore.LastError != null ? "Not uploaded yet: it will upload when you're back online." : null;
        SetMessage(note ?? sync, error);
    }

    void SetMessage(string text, bool error)
    {
        message.text = text ?? "";
        message.color = error ? UIKit.Danger : UIKit.TextSecondary;
        message.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    // ---------- Actions ----------

    void ChoosePhoto()
    {
        confirmRemove = false;
        string path = NativeFilePicker.PickImage();
        if (string.IsNullOrEmpty(path)) { RefreshState(); return; }
        try
        {
            var info = new FileInfo(path);
            if (info.Length > ProfilePicture.MaxSourceBytes) { RefreshState("That photo is larger than 10 MB. Choose a smaller one.", true); return; }
            var pixels = ProfilePicture.Decode(File.ReadAllBytes(path), out string error);
            if (pixels == null) { RefreshState(error, true); return; }
            ProfilePicture.Save(Profile, ProfilePicture.EncodeJpg(pixels));
            RefreshState("Saved. Photo on its side? Press ROTATE.");
        }
        catch (Exception e)
        {
            Debug.LogWarning("ProfilePictureDialog: " + e.Message);
            RefreshState("That photo couldn't be used. Try another JPG or PNG.", true);
        }
    }

    void RotatePhoto()
    {
        confirmRemove = false;
        var bytes = ProfilePicture.ReadBytes(Profile);
        if (bytes == null) { RefreshState(); return; }
        var pixels = ProfilePicture.Decode(bytes, out string error);
        if (pixels == null) { RefreshState(error, true); return; }
        ProfilePicture.Save(Profile, ProfilePicture.EncodeJpg(ProfilePicture.Rotate(pixels, ProfilePicture.Size, 1)));
        RefreshState();
    }

    void RemovePhoto()
    {
        if (!confirmRemove)
        {
            confirmRemove = true;
            RefreshState(IsAccount ? "Press CONFIRM REMOVE to delete your photo from this computer and your account."
                                   : "Press CONFIRM REMOVE to delete your photo from this computer.");
            return;
        }
        confirmRemove = false;
        ProfilePicture.Remove(Profile);
        RefreshState("Photo removed. Your initials are shown instead.");
    }

    void ToggleShare()
    {
        confirmRemove = false;
        var meta = ProfilePicture.GetMeta(Profile);
        if (!meta.hasPicture || !IsAccount) { RefreshState(); return; }
        ProfilePicture.SetShowOnLeaderboard(Profile, !meta.showOnLeaderboard);
        RefreshState();
    }

    public void Close()
    {
        if (this != null) Destroy(gameObject);
    }
}
