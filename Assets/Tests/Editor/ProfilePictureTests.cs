using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Profile pictures: cropping and scaling, JPG size limit, rotation, initials, the local store (one picture per save
/// profile), which side wins a cloud sync, leaderboard id checks, and the Supabase migration's safety rules.
/// The local store tests use a temporary folder and their own profile ids, and delete them afterwards.
/// </summary>
public class ProfilePictureTests
{
    const string ProfileA = "test-avatar-profile-a";
    const string ProfileB = "test-avatar-profile-b";
    string tempRoot;

    [SetUp]
    public void SetUp()
    {
        tempRoot = Path.Combine(Path.GetTempPath(), "ScamSenseAvatarTests_" + System.Guid.NewGuid().ToString("N"));
        ProfilePicture.RootOverride = tempRoot;
    }

    [TearDown]
    public void TearDown()
    {
        ProfilePicture.Delete(ProfileA);
        ProfilePicture.Delete(ProfileB);
        ProfilePicture.RootOverride = null;
        try { if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, true); } catch { }
    }

    static Color32[] Solid(int w, int h, Color32 c)
    {
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = c;
        return px;
    }

    static readonly Color32 Red = new Color32(255, 0, 0, 255), Blue = new Color32(0, 0, 255, 255), Green = new Color32(0, 255, 0, 255);

    static bool Near(Color32 a, Color32 b, int tol = 24) =>
        Mathf.Abs(a.r - b.r) <= tol && Mathf.Abs(a.g - b.g) <= tol && Mathf.Abs(a.b - b.b) <= tol;

    static byte[] SmallJpg()
    {
        var px = Solid(ProfilePicture.Size, ProfilePicture.Size, Red);
        return ProfilePicture.EncodeJpg(px);
    }

    // ---------- Cropping and scaling ----------

    [Test]
    public void CenterSquare_WideAndTall()
    {
        Assert.AreEqual(new RectInt(100, 0, 200, 200), ProfilePicture.CenterSquare(400, 200));
        Assert.AreEqual(new RectInt(0, 150, 300, 300), ProfilePicture.CenterSquare(300, 600));
        Assert.AreEqual(new RectInt(0, 0, 50, 50), ProfilePicture.CenterSquare(50, 50));
    }

    [Test]
    public void CropAndScale_WidePhoto_KeepsTheMiddle()
    {
        // 400 x 200: x 0-99 green, 100-199 red, 200-299 blue, 300-399 green. The square is x 100-299.
        int w = 400, h = 200;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                px[y * w + x] = x < 100 || x >= 300 ? Green : x < 200 ? Red : Blue;

        var outPx = ProfilePicture.CropAndScale(px, w, h);
        int s = ProfilePicture.Size;
        Assert.AreEqual(s * s, outPx.Length);
        Assert.IsTrue(Near(outPx[(s / 2) * s + 10], Red), "left of the square is the red band");
        Assert.IsTrue(Near(outPx[(s / 2) * s + s - 10], Blue), "right of the square is the blue band");
        foreach (var c in outPx) Assert.IsFalse(Near(c, Green, 10), "the cropped-off sides never show");
    }

    [Test]
    public void CropAndScale_TallAndSmallPhotos_Become256Square()
    {
        Assert.AreEqual(256 * 256, ProfilePicture.CropAndScale(Solid(300, 900, Blue), 300, 900).Length);
        var up = ProfilePicture.CropAndScale(Solid(64, 64, Red), 64, 64);
        Assert.AreEqual(256 * 256, up.Length);
        Assert.IsTrue(Near(up[0], Red) && Near(up[up.Length - 1], Red), "a small photo is scaled up, not left empty");
    }

    [Test]
    public void Rotate_QuarterTurnClockwise_AndFullTurnIsUnchanged()
    {
        int s = 4;
        var px = Solid(s, s, Blue);
        px[(s - 1) * s + 0] = Red;   // top-left (row 0 is the bottom)
        var once = ProfilePicture.Rotate(px, s, 1);
        Assert.AreEqual(Red, once[(s - 1) * s + (s - 1)], "top-left moves to top-right");
        var four = ProfilePicture.Rotate(px, s, 4);
        CollectionAssert.AreEqual(px, four);
        CollectionAssert.AreEqual(ProfilePicture.Rotate(px, s, 3), ProfilePicture.Rotate(px, s, -1));
    }

    // ---------- Encoding and checking files ----------

    [Test]
    public void EncodeJpg_NoisyPhoto_StaysUnderTheLimit()
    {
        int s = ProfilePicture.Size;
        var rng = new System.Random(7);
        var px = new Color32[s * s];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)rng.Next(256), (byte)rng.Next(256), (byte)rng.Next(256), 255);
        var jpg = ProfilePicture.EncodeJpg(px);
        Assert.LessOrEqual(jpg.Length, ProfilePicture.MaxBytes);
        Assert.IsTrue(ProfilePicture.LooksLikeImage(jpg));
        Assert.AreEqual(0xFF, jpg[0]); Assert.AreEqual(0xD8, jpg[1]);

        var tex = ProfilePicture.ToTexture(jpg);
        Assert.AreEqual(s, tex.width); Assert.AreEqual(s, tex.height);
        Object.DestroyImmediate(tex);
    }

    [Test]
    public void EncodeJpg_TransparentPartsBecomeWhite()
    {
        var px = Solid(ProfilePicture.Size, ProfilePicture.Size, new Color32(0, 0, 0, 0));
        var tex = ProfilePicture.ToTexture(ProfilePicture.EncodeJpg(px));
        Assert.IsTrue(Near(tex.GetPixel(10, 10), Color.white));
        Object.DestroyImmediate(tex);
    }

    [Test]
    public void Decode_RefusesFilesThatAreNotPhotos()
    {
        Assert.IsNull(ProfilePicture.Decode(null, out var e1)); StringAssert.Contains("empty", e1);
        Assert.IsNull(ProfilePicture.Decode(System.Text.Encoding.UTF8.GetBytes("MZ not a picture"), out var e2)); StringAssert.Contains("JPG or PNG", e2);

        var tiny = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        var png = tiny.EncodeToPNG();
        Object.DestroyImmediate(tiny);
        Assert.IsNull(ProfilePicture.Decode(png, out var e3)); StringAssert.Contains("too small", e3);
    }

    [Test]
    public void Decode_PngPhoto_BecomesSquarePixels()
    {
        var tex = new Texture2D(640, 480, TextureFormat.RGBA32, false);
        tex.SetPixels32(Solid(640, 480, Blue));
        tex.Apply();
        var png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);

        var px = ProfilePicture.Decode(png, out var error);
        Assert.IsNull(error);
        Assert.AreEqual(ProfilePicture.Size * ProfilePicture.Size, px.Length);
        Assert.IsTrue(Near(px[100], Blue));
    }

    // ---------- Placeholder ----------

    [Test]
    public void Initials_FromNames()
    {
        Assert.AreEqual("MS", ProfilePicture.Initials("Maria Santos"));
        Assert.AreEqual("JD", ProfilePicture.Initials("  juan  dela cruz "));
        Assert.AreEqual("M", ProfilePicture.Initials("maria"));
        Assert.AreEqual("G", ProfilePicture.Initials("Guest"));
        Assert.AreEqual("AB", ProfilePicture.Initials("anna_bell"));
        Assert.AreEqual("?", ProfilePicture.Initials(""));
        Assert.AreEqual("?", ProfilePicture.Initials("   "));
        Assert.AreEqual("?", ProfilePicture.Initials(null));
        Assert.AreEqual("?", ProfilePicture.Initials("!!! ???"));
    }

    [Test]
    public void PlaceholderColor_IsSteadyPerPlayer()
    {
        Assert.AreEqual(ProfilePicture.PlaceholderColor("abc"), ProfilePicture.PlaceholderColor("abc"));
        Assert.AreEqual(1f, ProfilePicture.PlaceholderColor(null).a);
    }

    // ---------- Local store ----------

    [Test]
    public void FileKey_NeverLeavesTheFolder()
    {
        Assert.AreEqual("local", ProfilePicture.FileKey(null));
        Assert.AreEqual("______etc_passwd", ProfilePicture.FileKey("../../etc/passwd"));
        Assert.AreEqual("6f1c2d3e-aaaa-bbbb-cccc-0123456789ab", ProfilePicture.FileKey("6f1c2d3e-aaaa-bbbb-cccc-0123456789ab"));
        StringAssert.StartsWith(tempRoot, ProfilePicture.PathFor("..\\..\\x"));
    }

    [Test]
    public void Save_KeepsOnePicturePerProfile()
    {
        ProfilePicture.Save(ProfileA, SmallJpg());
        var a = ProfilePicture.GetMeta(ProfileA);
        Assert.IsTrue(a.hasPicture);
        Assert.IsTrue(a.pending, "a change made on this PC waits for upload");
        Assert.IsFalse(a.showOnLeaderboard, "never shared until the player turns it on");
        Assert.IsTrue(File.Exists(ProfilePicture.PathFor(ProfileA)));
        Assert.IsNotNull(ProfilePicture.Load(ProfileA));

        Assert.IsFalse(ProfilePicture.GetMeta(ProfileB).hasPicture, "another profile on the same PC has no picture");
        Assert.IsNull(ProfilePicture.Load(ProfileB));
    }

    [Test]
    public void Save_RefusesOversizedFiles()
    {
        Assert.Throws<System.ArgumentException>(() => ProfilePicture.Save(ProfileA, new byte[ProfilePicture.MaxBytes + 1]));
        Assert.Throws<System.ArgumentException>(() => ProfilePicture.Save(ProfileA, null));
    }

    [Test]
    public void Remove_DeletesTheFileAndStopsSharing()
    {
        ProfilePicture.Save(ProfileA, SmallJpg());
        ProfilePicture.SetShowOnLeaderboard(ProfileA, true);
        Assert.IsTrue(ProfilePicture.GetMeta(ProfileA).showOnLeaderboard);

        ProfilePicture.Remove(ProfileA);
        var m = ProfilePicture.GetMeta(ProfileA);
        Assert.IsFalse(m.hasPicture);
        Assert.IsFalse(m.showOnLeaderboard, "a new photo starts private again");
        Assert.IsTrue(m.pending, "the cloud copy is deleted at the next sync");
        Assert.IsFalse(File.Exists(ProfilePicture.PathFor(ProfileA)));
        Assert.IsNull(ProfilePicture.Load(ProfileA));
    }

    [Test]
    public void FromCloud_IsNotUploadedAgain()
    {
        ProfilePicture.Save(ProfileA, SmallJpg(), fromCloud: true, updatedUtc: 1234);
        var m = ProfilePicture.GetMeta(ProfileA);
        Assert.IsFalse(m.pending);
        Assert.AreEqual(1234, m.updatedUtc);
    }

    [Test]
    public void ChangedEvent_NamesTheProfile()
    {
        string got = null;
        System.Action<string> h = id => got = id;
        ProfilePicture.Changed += h;
        try { ProfilePicture.Save(ProfileB, SmallJpg()); }
        finally { ProfilePicture.Changed -= h; }
        Assert.AreEqual(ProfileB, got);
    }

    // ---------- Cloud sync decision ----------

    static ProfilePicture.Meta Local(bool has, long utc, bool pending) => new ProfilePicture.Meta { hasPicture = has, updatedUtc = utc, pending = pending };
    static AvatarCloudStore.RemoteState Remote(bool has, long utc) => new AvatarCloudStore.RemoteState { has_avatar = has, avatar_updated_utc = utc };

    [Test]
    public void Decide_NewerSideWins()
    {
        Assert.AreEqual(AvatarCloudStore.SyncStep.None, AvatarCloudStore.Decide(Local(false, 0, false), Remote(false, 0)), "new account, no picture anywhere");
        Assert.AreEqual(AvatarCloudStore.SyncStep.Upload, AvatarCloudStore.Decide(Local(true, 50, true), Remote(false, 0)), "guest's picture after creating an account");
        Assert.AreEqual(AvatarCloudStore.SyncStep.Upload, AvatarCloudStore.Decide(Local(true, 50, true), Remote(true, 50)), "a tie keeps the local change");
        Assert.AreEqual(AvatarCloudStore.SyncStep.DeleteRemote, AvatarCloudStore.Decide(Local(false, 90, true), Remote(true, 50)), "removed on this PC");
        Assert.AreEqual(AvatarCloudStore.SyncStep.Download, AvatarCloudStore.Decide(Local(false, 0, false), Remote(true, 50)), "a new PC gets the account's picture");
        Assert.AreEqual(AvatarCloudStore.SyncStep.Download, AvatarCloudStore.Decide(Local(true, 40, true), Remote(true, 50)), "a later change on another PC wins");
        Assert.AreEqual(AvatarCloudStore.SyncStep.RemoveLocal, AvatarCloudStore.Decide(Local(true, 40, false), Remote(false, 50)), "removed on another PC");
        Assert.AreEqual(AvatarCloudStore.SyncStep.None, AvatarCloudStore.Decide(Local(true, 50, false), Remote(true, 50)), "already the same");
        Assert.AreEqual(AvatarCloudStore.SyncStep.None, AvatarCloudStore.Decide(null, null));
    }

    // ---------- Leaderboard requests ----------

    [Test]
    public void VersionsArgs_SendsOnlyValidUniqueIds()
    {
        const string id = "6F1C2D3E-AAAA-BBBB-CCCC-0123456789AB";
        Assert.IsTrue(AvatarCloudStore.IsUserId(id));
        Assert.IsFalse(AvatarCloudStore.IsUserId("local"));
        Assert.IsFalse(AvatarCloudStore.IsUserId("6f1c2d3e-aaaa-bbbb-cccc-0123456789a\""));
        Assert.AreEqual("{\"p_ids\":[\"6f1c2d3e-aaaa-bbbb-cccc-0123456789ab\"]}",
                        AvatarCloudStore.VersionsArgs(new[] { id, id.ToLowerInvariant(), "\"); drop table x; --", null }));
        Assert.AreEqual("{\"p_ids\":[]}", AvatarCloudStore.VersionsArgs(new string[0]));
        Assert.AreEqual("6f1c2d3e-aaaa-bbbb-cccc-0123456789ab/avatar.jpg", AvatarCloudStore.ObjectPath("6f1c2d3e-aaaa-bbbb-cccc-0123456789ab"));
    }

    // ---------- Migration ----------

    [Test]
    public void Migration_PrivateBucketAndOwnFolderOnly()
    {
        string path = Path.Combine(Application.dataPath, "..", "supabase", "migrations", "20261216120000_profile_avatars.sql");
        Assert.IsTrue(File.Exists(path), "the avatars migration exists");
        string sql = File.ReadAllText(path);

        StringAssert.Contains("values ('avatars', 'avatars', false, 153600, array['image/jpeg'])", sql, "private bucket, 150 KB JPGs");
        StringAssert.Contains("set public = false", sql, "re-running keeps the bucket private");
        Assert.AreEqual(ProfilePicture.MaxBytes, 153600, "the game's limit matches the bucket's");

        // Writes: only the account's own file, never guests.
        foreach (var policy in new[] { "avatars: account uploads own", "avatars: account replaces own", "avatars: account deletes own" })
        {
            int at = sql.IndexOf("create policy \"" + policy + "\"", System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(at, 0, policy);
            int end = sql.IndexOf(';', at);
            string body = sql.Substring(at, end - at);
            StringAssert.Contains("name = (select auth.uid())::text || '/avatar.jpg'", body, policy + ": own file only");
            StringAssert.Contains("'is_anonymous') = 'false'", body, policy + ": accounts only");
        }

        // Reads: own file, or a picture its owner shares and that isn't blocked.
        StringAssert.Contains("p.has_avatar and p.avatar_public and not p.avatar_blocked", sql);
        StringAssert.Contains("avatar_public boolean not null default false", sql, "sharing is off by default");
        StringAssert.Contains("new.avatar_blocked := old.avatar_blocked", sql, "the game can't unblock a picture");
        StringAssert.Contains("revoke execute on function public.avatar_versions(uuid[]) from public, anon", sql);
        StringAssert.Contains("cardinality(p_ids) <= 200", sql);
        Assert.AreEqual(200, AvatarCloudStore.MaxIdsPerCall);
    }
}
