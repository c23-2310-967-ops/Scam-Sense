using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A round profile picture: the photo, or the player's initials on a coloured disc when there is none.
///
///   - <see cref="ShowOwn"/>: the player's own picture (career card, career panel, account chip). Follows sign-in
///     changes and new photos by itself.
///   - <see cref="ShowPlayer"/>: anyone's picture, for leaderboards. Pass the version from
///     AvatarCloudStore.GetSharedVersionsAsync (0 = no shared picture, initials only).
///
/// Built in code like the rest of the menu: <c>ProfilePictureView.Create(parent, 64)</c>, then place its RectTransform.
/// </summary>
public class ProfilePictureView : MonoBehaviour
{
    Image disc;
    RawImage photo;
    TMP_Text initials;
    bool own;
    string playerId, playerName;
    long version;
    int loadToken;

    public RectTransform Rect => (RectTransform)transform;
    /// <summary>True while a photo (not the initials) is shown.</summary>
    public bool ShowsPhoto => photo != null && photo.enabled && photo.texture != null;
    public string InitialsText => initials != null ? initials.text : "";

    /// <summary>Creates a round picture of <paramref name="size"/> px under <paramref name="parent"/>.</summary>
    public static ProfilePictureView Create(Transform parent, float size, string name = "ProfilePicture")
    {
        var r = UIKit.Rect(name, parent);
        r.sizeDelta = new Vector2(size, size);
        var v = r.gameObject.AddComponent<ProfilePictureView>();
        v.Build(size);
        return v;
    }

    /// <summary>
    /// The player's own picture at a fixed spot of <paramref name="parent"/>, created on first call (safe to call
    /// on every refresh). Used by the career card and the account chip.
    /// </summary>
    public static ProfilePictureView EnsureOwn(RectTransform parent, string name, Vector2 anchor, Vector2 position, float size)
    {
        if (parent == null) return null;
        var existing = parent.Find(name);
        var v = existing != null ? existing.GetComponent<ProfilePictureView>() : null;
        if (v == null)
        {
            v = Create(parent, size, name);
            UIKit.Place(v.Rect, anchor, anchor, position, new Vector2(size, size));
            v.ShowOwn();
        }
        return v;
    }

    void Build(float size)
    {
        disc = UIKit.AddImage(Rect, ProfilePicture.PlaceholderColor(null), UIKit.CircleSprite);
        disc.raycastTarget = false;
        var mask = gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;

        var p = UIKit.Rect("Photo", Rect);
        UIKit.Stretch(p);
        photo = p.gameObject.AddComponent<RawImage>();
        photo.raycastTarget = false;
        photo.enabled = false;

        initials = UIKit.Text(Rect, "Initials", "?", Mathf.Max(14f, size * 0.4f), Color.white, TextAlignmentOptions.Center, bold: true);
        UIKit.Stretch(initials.rectTransform);
        initials.textWrappingMode = TextWrappingModes.NoWrap;

        var ring = UIKit.Rect("Ring", Rect);
        UIKit.Stretch(ring);
        UIKit.AddImage(ring, new Color(UIKit.Accent.r, UIKit.Accent.g, UIKit.Accent.b, 0.85f), UIKit.RingSprite).raycastTarget = false;
    }

    // ---------- Own picture ----------

    /// <summary>Shows the player's own picture from now on (and keeps it current).</summary>
    public void ShowOwn()
    {
        own = true;
        AvatarCloudStore.Attach();
        Refresh();
    }

    void OnEnable()
    {
        ProfilePicture.Changed += OnPictureChanged;
        if (CloudAccountService.Exists) CloudAccountService.Instance.StateChanged += OnAccountChanged;
        if (own) Refresh();
    }

    void OnDisable()
    {
        ProfilePicture.Changed -= OnPictureChanged;
        if (CloudAccountService.Exists) CloudAccountService.Instance.StateChanged -= OnAccountChanged;
    }

    void OnPictureChanged(string profileId)
    {
        if (this == null) return;
        if (own) Refresh();
        else if (profileId == playerId) SetPlayerVisuals(ProfilePicture.Load(profileId));
    }

    void OnAccountChanged() { if (this != null && own) Refresh(); }

    /// <summary>Re-reads the own picture and name (also called by the menu after the save profile changes).</summary>
    public void Refresh()
    {
        if (!own || disc == null) return;
        string profile = ProfilePicture.CurrentProfile;
        disc.color = ProfilePicture.PlaceholderColor(profile);
        initials.text = ProfilePicture.Initials(OwnName());
        SetPhoto(ProfilePicture.Load(profile));
    }

    /// <summary>The name the initials come from: the account's name, else "Guest" / the offline save's name.</summary>
    public static string OwnName()
    {
        if (!CloudAccountService.Exists) return "Player";
        var svc = CloudAccountService.Instance;
        if (svc.CurrentMode == CloudAccountService.Mode.Player && !string.IsNullOrEmpty(svc.Username)) return svc.Username;
        if (svc.CurrentMode == CloudAccountService.Mode.Guest) return "Guest";
        string n = svc.DisplayName;
        return string.IsNullOrEmpty(n) || n == "OFFLINE PLAYER" ? "Player" : n;
    }

    // ---------- Anyone's picture (leaderboards) ----------

    /// <summary>
    /// Shows a player: initials right away, then their photo once it has loaded (only if they share it:
    /// <paramref name="sharedVersion"/> &gt; 0 from AvatarCloudStore.GetSharedVersionsAsync).
    /// </summary>
    public void ShowPlayer(string userId, string displayName, long sharedVersion)
    {
        own = false;
        playerId = userId;
        playerName = displayName;
        version = sharedVersion;
        disc.color = ProfilePicture.PlaceholderColor(userId);
        initials.text = ProfilePicture.Initials(displayName);
        SetPhoto(null);
        if (sharedVersion > 0) _ = LoadPlayerAsync(++loadToken);
    }

    async Task LoadPlayerAsync(int token)
    {
        var tex = await AvatarCloudStore.LoadSharedAsync(playerId, version);
        if (this == null || token != loadToken || own) return;   // reused for another row meanwhile
        SetPlayerVisuals(tex);
    }

    void SetPlayerVisuals(Texture2D tex)
    {
        disc.color = ProfilePicture.PlaceholderColor(playerId);
        initials.text = ProfilePicture.Initials(playerName);
        SetPhoto(tex);
    }

    // ---------- Shared ----------

    /// <summary>Shows <paramref name="tex"/> (null = initials). The dialog uses it for its unsaved preview.</summary>
    public void SetPhoto(Texture tex)
    {
        if (photo == null) return;
        photo.texture = tex;
        photo.enabled = tex != null;
        initials.gameObject.SetActive(tex == null);
    }
}
