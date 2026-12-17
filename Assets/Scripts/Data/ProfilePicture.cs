using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The player's profile picture: turning a chosen photo into a small square JPG, and keeping it on this PC.
///
/// Processing (pure, no GPU): the centre of the photo is cropped to a square, scaled down to <see cref="Size"/> px by
/// averaging (no jagged edges), optionally turned by quarter turns, and saved as a JPG of at most <see cref="MaxBytes"/>.
/// Saving a new JPG also drops everything else the original file carried (camera details, GPS location).
///
/// Storage: one file per save profile (the same profiles LocalDataManager uses), in persistentDataPath/avatars, so a
/// guest and an account on the same PC never share a picture. Guests and offline play only ever use this copy.
/// For accounts, AvatarCloudStore copies it to Supabase Storage and back; <see cref="Meta"/> says which side is newer.
/// </summary>
public static class ProfilePicture
{
    public const int Size = 256;
    public const int MaxBytes = 150 * 1024;                 // the Supabase bucket refuses anything larger
    public const long MaxSourceBytes = 10L * 1024 * 1024;   // the photo the player picks
    public const int MaxSourcePixels = 40_000_000;          // about 7300 x 5500
    const string MetaPrefix = "scamsense_avatar_";

    /// <summary>What is known about a profile's picture (kept in PlayerPrefs next to the progress save).</summary>
    [Serializable]
    public class Meta
    {
        public bool hasPicture;
        /// <summary>Show it to other players on leaderboards (off until the player turns it on).</summary>
        public bool showOnLeaderboard;
        /// <summary>UTC ticks of the last change (new photo, removal or the leaderboard setting). Newer side wins.</summary>
        public long updatedUtc;
        /// <summary>Changed on this PC and not yet confirmed by the cloud (accounts only).</summary>
        public bool pending;
    }

    /// <summary>Raised with the profile id after its picture or setting changed (on this PC or from the cloud).</summary>
    public static event Action<string> Changed;

    /// <summary>Tests point this at a temporary folder.</summary>
    public static string RootOverride;
    static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

    // ---------- Checking and processing (pure) ----------

    /// <summary>True when the bytes start like a JPG or PNG file (what the picker allows).</summary>
    public static bool LooksLikeImage(byte[] b) =>
        b != null && b.Length >= 4 &&
        ((b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) ||
         (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47));

    /// <summary>The centred square of a <paramref name="w"/> x <paramref name="h"/> image: (x, y, side).</summary>
    public static RectInt CenterSquare(int w, int h)
    {
        int side = Mathf.Min(w, h);
        return new RectInt((w - side) / 2, (h - side) / 2, side, side);
    }

    /// <summary>
    /// Crops the centre square of <paramref name="src"/> (row 0 = bottom, as Unity stores it) and scales it to
    /// <paramref name="size"/> x <paramref name="size"/> by averaging every source pixel that falls in each output pixel.
    /// Small photos are scaled up the same way (each output pixel then takes its nearest source pixel).
    /// </summary>
    public static Color32[] CropAndScale(Color32[] src, int w, int h, int size = Size)
    {
        if (src == null || w <= 0 || h <= 0 || src.Length < w * h) throw new ArgumentException("Not a valid image.");
        var sq = CenterSquare(w, h);
        var dst = new Color32[size * size];
        float step = (float)sq.width / size;
        for (int y = 0; y < size; y++)
        {
            int y0 = sq.y + Mathf.FloorToInt(y * step), y1 = Mathf.Max(y0 + 1, sq.y + Mathf.FloorToInt((y + 1) * step));
            for (int x = 0; x < size; x++)
            {
                int x0 = sq.x + Mathf.FloorToInt(x * step), x1 = Mathf.Max(x0 + 1, sq.x + Mathf.FloorToInt((x + 1) * step));
                long r = 0, g = 0, b = 0, a = 0, n = 0;
                for (int sy = y0; sy < y1 && sy < h; sy++)
                {
                    int row = sy * w;
                    for (int sx = x0; sx < x1 && sx < w; sx++)
                    {
                        var c = src[row + sx];
                        r += c.r; g += c.g; b += c.b; a += c.a; n++;
                    }
                }
                if (n == 0) n = 1;
                dst[y * size + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
            }
        }
        return dst;
    }

    /// <summary>Turns a square image a quarter turn clockwise <paramref name="quarterTurns"/> times (phone photos are often sideways).</summary>
    public static Color32[] Rotate(Color32[] px, int size, int quarterTurns)
    {
        int turns = ((quarterTurns % 4) + 4) % 4;
        var cur = px;
        for (int t = 0; t < turns; t++)
        {
            var next = new Color32[size * size];
            // Clockwise on screen with row 0 at the bottom: (x, y) -> (y, size-1-x).
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    next[(size - 1 - x) * size + y] = cur[y * size + x];
            cur = next;
        }
        return turns == 0 ? (Color32[])px.Clone() : cur;
    }

    /// <summary>Encodes a square image as a JPG, lowering the quality until it fits in <see cref="MaxBytes"/>.</summary>
    public static byte[] EncodeJpg(Color32[] px, int size = Size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        try
        {
            // JPG has no transparency: put see-through parts of a PNG on white instead of black.
            var flat = new Color32[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                int a = c.a, k = 255 - a;
                flat[i] = new Color32((byte)((c.r * a + 255 * k) / 255), (byte)((c.g * a + 255 * k) / 255), (byte)((c.b * a + 255 * k) / 255), 255);
            }
            tex.SetPixels32(flat);
            tex.Apply();
            byte[] jpg = null;
            foreach (int q in new[] { 85, 75, 65, 55, 45, 35 })
            {
                jpg = tex.EncodeToJPG(q);
                if (jpg.Length <= MaxBytes) return jpg;
            }
            throw new InvalidOperationException("The picture couldn't be made small enough.");
        }
        finally { DestroyTexture(tex); }
    }

    /// <summary>
    /// Decodes a picked file into the square pixels used by the editor dialog. Returns null and an
    /// <paramref name="error"/> the player can read when the file can't be used.
    /// </summary>
    public static Color32[] Decode(byte[] file, out string error)
    {
        error = null;
        if (file == null || file.Length == 0) { error = "That file is empty."; return null; }
        if (file.Length > MaxSourceBytes) { error = "That photo is larger than 10 MB. Choose a smaller one."; return null; }
        if (!LooksLikeImage(file)) { error = "Choose a JPG or PNG photo."; return null; }
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!tex.LoadImage(file, false)) { error = "That photo couldn't be opened. Try another JPG or PNG."; return null; }
            if (tex.width < 32 || tex.height < 32) { error = "That picture is too small. Choose one at least 32 x 32 pixels."; return null; }
            if ((long)tex.width * tex.height > MaxSourcePixels) { error = "That photo has too many pixels. Choose a smaller one."; return null; }
            return CropAndScale(tex.GetPixels32(), tex.width, tex.height);
        }
        finally { DestroyTexture(tex); }
    }

    /// <summary>A texture to show (bilinear, clamped). The caller owns it.</summary>
    public static Texture2D ToTexture(byte[] jpgOrPng)
    {
        if (jpgOrPng == null || jpgOrPng.Length == 0) return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGB24, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        if (tex.LoadImage(jpgOrPng, false)) return tex;
        DestroyTexture(tex);
        return null;
    }

    public static Texture2D ToTexture(Color32[] px, int size = Size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.SetPixels32(px);
        tex.Apply(false, true);
        return tex;
    }

    // ---------- Placeholder ----------

    /// <summary>Up to two letters for the placeholder: "Maria Santos" -> "MS", "maria" -> "M", nothing usable -> "?".</summary>
    public static string Initials(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "?";
        var words = name.Trim().Split(new[] { ' ', '\t', '_', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
        string s = "";
        foreach (var w in words)
        {
            foreach (char c in w)
                if (char.IsLetterOrDigit(c)) { s += char.ToUpperInvariant(c); break; }
            if (s.Length == 2) break;
        }
        // Only one word: just its first letter (two letters from one word read like a code).
        return s.Length == 0 ? "?" : s;
    }

    static readonly Color32[] Palette =
    {
        new Color32(0x0E, 0x74, 0x9E, 255), new Color32(0x15, 0x80, 0x3D, 255), new Color32(0x7C, 0x3A, 0xED, 255),
        new Color32(0xB4, 0x53, 0x09, 255), new Color32(0xBE, 0x18, 0x5D, 255), new Color32(0x0F, 0x76, 0x6E, 255),
        new Color32(0x43, 0x38, 0xCA, 255), new Color32(0x9A, 0x34, 0x12, 255),
    };

    /// <summary>A steady colour for a player's placeholder (white text on it passes contrast).</summary>
    public static Color PlaceholderColor(string key)
    {
        if (string.IsNullOrEmpty(key)) return Palette[0];
        unchecked
        {
            int h = 17;
            foreach (char c in key) h = h * 31 + c;
            return Palette[(h & 0x7FFFFFFF) % Palette.Length];
        }
    }

    // ---------- Local storage ----------

    /// <summary>The profile the menu shows: the active save (LocalDataManager), or "local" before anyone signed in.</summary>
    public static string CurrentProfile => string.IsNullOrEmpty(LocalDataManager.ProfileId) ? "local" : LocalDataManager.ProfileId;

    static string Root => RootOverride ?? Path.Combine(Application.persistentDataPath, "avatars");

    /// <summary>Folder-safe file name for a profile id (ids are UUIDs, but never trust a path piece).</summary>
    public static string FileKey(string profileId)
    {
        if (string.IsNullOrEmpty(profileId)) return "local";
        var chars = profileId.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
            if (!(char.IsLetterOrDigit(chars[i]) || chars[i] == '-')) chars[i] = '_';
        return new string(chars);
    }

    public static string PathFor(string profileId) => Path.Combine(Root, FileKey(profileId) + ".jpg");

    public static Meta GetMeta(string profileId)
    {
        string json = PlayerPrefs.GetString(MetaPrefix + FileKey(profileId), "");
        Meta m = null;
        if (json != "") { try { m = JsonUtility.FromJson<Meta>(json); } catch { m = null; } }
        m = m ?? new Meta();
        if (m.hasPicture && !File.Exists(PathFor(profileId))) m.hasPicture = false;   // file deleted by hand
        return m;
    }

    static void SetMeta(string profileId, Meta m)
    {
        PlayerPrefs.SetString(MetaPrefix + FileKey(profileId), JsonUtility.ToJson(m));
        PlayerPrefs.Save();
    }

    /// <summary>The saved JPG, or null.</summary>
    public static byte[] ReadBytes(string profileId)
    {
        string p = PathFor(profileId);
        try { return File.Exists(p) ? File.ReadAllBytes(p) : null; }
        catch (Exception e) { Debug.LogWarning("ProfilePicture: couldn't read the picture. " + e.Message); return null; }
    }

    /// <summary>The picture as a texture (cached; don't destroy it), or null for the placeholder.</summary>
    public static Texture2D Load(string profileId)
    {
        string key = FileKey(profileId);
        if (cache.TryGetValue(key, out var t) && t != null) return t;
        if (!GetMeta(profileId).hasPicture) return null;
        t = ToTexture(ReadBytes(profileId));
        if (t != null) cache[key] = t;
        return t;
    }

    /// <summary>Saves a new picture made by <see cref="EncodeJpg"/>. <paramref name="fromCloud"/>: came down from the account.</summary>
    public static void Save(string profileId, byte[] jpg, bool fromCloud = false, long updatedUtc = 0)
    {
        if (jpg == null || jpg.Length == 0 || jpg.Length > MaxBytes) throw new ArgumentException("Not a profile picture.");
        Directory.CreateDirectory(Root);
        string p = PathFor(profileId), tmp = p + ".tmp";
        File.WriteAllBytes(tmp, jpg);
        if (File.Exists(p)) File.Delete(p);
        File.Move(tmp, p);
        var m = GetMeta(profileId);
        m.hasPicture = true;
        m.updatedUtc = updatedUtc > 0 ? updatedUtc : DateTime.UtcNow.Ticks;
        m.pending = !fromCloud;
        SetMeta(profileId, m);
        Forget(profileId);
        Changed?.Invoke(profileId);
    }

    /// <summary>REMOVE PHOTO: deletes the file (the cloud copy follows at the next sync).</summary>
    public static void Remove(string profileId, bool fromCloud = false, long updatedUtc = 0)
    {
        string p = PathFor(profileId);
        try { if (File.Exists(p)) File.Delete(p); }
        catch (Exception e) { Debug.LogWarning("ProfilePicture: couldn't delete the picture. " + e.Message); }
        var m = GetMeta(profileId);
        m.hasPicture = false;
        if (!fromCloud) m.showOnLeaderboard = false;   // a new photo starts private again
        m.updatedUtc = updatedUtc > 0 ? updatedUtc : DateTime.UtcNow.Ticks;
        m.pending = !fromCloud;
        SetMeta(profileId, m);
        Forget(profileId);
        Changed?.Invoke(profileId);
    }

    public static void SetShowOnLeaderboard(string profileId, bool show)
    {
        var m = GetMeta(profileId);
        if (m.showOnLeaderboard == show) return;
        m.showOnLeaderboard = show;
        m.updatedUtc = DateTime.UtcNow.Ticks;
        m.pending = true;
        SetMeta(profileId, m);
        Changed?.Invoke(profileId);
    }

    /// <summary>The cloud confirmed this state (or sent a newer one): no upload pending.</summary>
    public static void MarkSynced(string profileId, long updatedUtc, bool showOnLeaderboard)
    {
        var m = GetMeta(profileId);
        m.pending = false;
        m.updatedUtc = updatedUtc;
        m.showOnLeaderboard = m.hasPicture && showOnLeaderboard;
        SetMeta(profileId, m);
        Changed?.Invoke(profileId);
    }

    /// <summary>Tests: forget a profile completely (file, setting and cached texture).</summary>
    public static void Delete(string profileId)
    {
        try { File.Delete(PathFor(profileId)); } catch { }
        PlayerPrefs.DeleteKey(MetaPrefix + FileKey(profileId));
        Forget(profileId);
    }

    static void Forget(string profileId)
    {
        string key = FileKey(profileId);
        if (cache.TryGetValue(key, out var t)) DestroyTexture(t);
        cache.Remove(key);
    }

    static void DestroyTexture(UnityEngine.Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) UnityEngine.Object.Destroy(o);
        else UnityEngine.Object.DestroyImmediate(o);
    }
}
