using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Profile pictures in Supabase Storage (private bucket "avatars", see supabase/migrations/20261216120000_profile_avatars.sql).
///
///   - Own picture (accounts only): the local copy (ProfilePicture) and the account's copy are kept the same. Whichever
///     side changed last wins: a newer local change is uploaded (or the cloud file deleted), a newer cloud state is
///     downloaded. profiles.avatar_updated_utc is the cloud side's time. Guests and offline play stay local; a guest's
///     picture is uploaded once the guest becomes an account (same user id, so same local file).
///   - Other players' pictures (leaderboards): <see cref="GetSharedVersionsAsync"/> asks which players share a picture,
///     then <see cref="LoadSharedAsync"/> downloads it. Storage only hands out a picture its owner shares, so a picture
///     stops loading as soon as its owner hides or removes it.
/// </summary>
public static class AvatarCloudStore
{
    public const string Bucket = "avatars";
    public const int MaxIdsPerCall = 200;
    const float RetrySeconds = 30f;

    public static string ObjectPath(string userId) => userId + "/avatar.jpg";

    /// <summary>Why the last sync of the player's own picture failed (null after a good sync).</summary>
    public static string LastError { get; private set; }
    public static bool Syncing => running;

    /// <summary>The account's picture state as the profiles row stores it.</summary>
    [Serializable]
    public class RemoteState
    {
        public bool has_avatar;
        public long avatar_updated_utc;
        public bool avatar_public;
    }

    public enum SyncStep { None, Upload, DeleteRemote, Download, RemoveLocal }

    /// <summary>What one sync must do (pure; the newer side wins, a tie keeps a local change).</summary>
    public static SyncStep Decide(ProfilePicture.Meta local, RemoteState remote)
    {
        local = local ?? new ProfilePicture.Meta();
        remote = remote ?? new RemoteState();
        if (local.pending && local.updatedUtc >= remote.avatar_updated_utc)
            return local.hasPicture ? SyncStep.Upload : SyncStep.DeleteRemote;
        if (remote.avatar_updated_utc > local.updatedUtc)
            return remote.has_avatar ? SyncStep.Download : SyncStep.RemoveLocal;
        return SyncStep.None;
    }

    // ---------- Keeping the player's own picture in step ----------

    static bool attached, running, again;
    static string lastUid;
    static float lastAttempt = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        attached = running = again = false;
        lastUid = null;
        lastAttempt = -999f;
        LastError = null;
        sharedMemory.Clear();
        inFlight.Clear();
    }

    /// <summary>Starts syncing the signed-in account's picture (safe to call often; ProfilePictureView calls it).</summary>
    public static void Attach()
    {
        if (attached || !CloudAccountService.Exists) return;
        attached = true;
        CloudAccountService.Instance.StateChanged += OnAccountState;
        ProfilePicture.Changed += OnLocalChange;
        OnAccountState();
    }

    static void OnAccountState()
    {
        if (!CloudAccountService.Exists) return;
        var svc = CloudAccountService.Instance;
        string uid = svc.IsAccount && svc.SyncsActiveSave ? svc.UserId : null;
        if (uid != lastUid)
        {
            lastUid = uid;
            if (uid != null) _ = SyncAsync();
        }
        else if (uid != null && !running && Time.unscaledTime - lastAttempt > RetrySeconds && ProfilePicture.GetMeta(uid).pending)
            _ = SyncAsync();   // an earlier upload failed (offline): the account service's own retries wake this up
    }

    static void OnLocalChange(string profileId)
    {
        if (CloudAccountService.Exists && profileId == CloudAccountService.Instance.UserId) _ = SyncAsync();
    }

    /// <summary>Uploads or downloads the account's picture as needed. Never throws.</summary>
    public static async Task SyncAsync()
    {
        if (!CloudAccountService.Exists) return;
        var svc = CloudAccountService.Instance;
        if (!svc.IsAccount || !svc.SyncsActiveSave || svc.Client == null) return;
        if (running) { again = true; return; }
        running = true;
        try
        {
            int passes = 0;
            do
            {
                again = false;
                lastAttempt = Time.unscaledTime;
                await SyncOnceAsync(svc.Client, svc.UserId);
            } while (again && ++passes < 3);
            LastError = null;
        }
        catch (Exception e)
        {
            LastError = CloudAccountService.FriendlyError(e);
            Debug.LogWarning("AvatarCloudStore: couldn't sync the profile picture. " + e.Message);
        }
        finally { running = false; }
    }

    [Serializable] class ProfileAvatarUpdate { public bool has_avatar; public long avatar_updated_utc; public bool avatar_public; }

    static async Task SyncOnceAsync(SupabaseClient client, string uid)
    {
        var rows = SupabaseClient.ParseArray<RemoteState>(await client.SelectAsync($"profiles?id=eq.{uid}&select=has_avatar,avatar_updated_utc,avatar_public"));
        if (client.UserId != uid) return;
        var remote = rows.Count > 0 ? rows[0] : new RemoteState();
        var local = ProfilePicture.GetMeta(uid);

        switch (Decide(local, remote))
        {
            case SyncStep.Upload:
            {
                var bytes = ProfilePicture.ReadBytes(uid);
                if (bytes == null || bytes.Length > ProfilePicture.MaxBytes) { again = true; ProfilePicture.Remove(uid); return; }
                await client.UploadFileAsync(Bucket, ObjectPath(uid), bytes, "image/jpeg");
                await client.UpdateAsync($"profiles?id=eq.{uid}", JsonUtility.ToJson(new ProfileAvatarUpdate
                    { has_avatar = true, avatar_updated_utc = local.updatedUtc, avatar_public = local.showOnLeaderboard }));
                ConfirmIfUnchanged(uid, local);
                break;
            }
            case SyncStep.DeleteRemote:
                // Stop sharing first, so the file is hidden even if deleting it fails.
                await client.UpdateAsync($"profiles?id=eq.{uid}", JsonUtility.ToJson(new ProfileAvatarUpdate
                    { has_avatar = false, avatar_updated_utc = local.updatedUtc, avatar_public = false }));
                await client.DeleteFileAsync(Bucket, ObjectPath(uid));
                ConfirmIfUnchanged(uid, local);
                break;
            case SyncStep.Download:
            {
                var bytes = await client.DownloadFileAsync(Bucket, ObjectPath(uid));
                if (client.UserId != uid || ProfilePicture.GetMeta(uid).updatedUtc != local.updatedUtc) { again = true; return; }
                if (bytes == null || bytes.Length > ProfilePicture.MaxBytes || !ProfilePicture.LooksLikeImage(bytes))
                    ProfilePicture.Remove(uid, fromCloud: true, updatedUtc: remote.avatar_updated_utc);
                else
                    ProfilePicture.Save(uid, bytes, fromCloud: true, updatedUtc: remote.avatar_updated_utc);
                ProfilePicture.MarkSynced(uid, remote.avatar_updated_utc, remote.avatar_public);
                break;
            }
            case SyncStep.RemoveLocal:
                ProfilePicture.Remove(uid, fromCloud: true, updatedUtc: remote.avatar_updated_utc);
                ProfilePicture.MarkSynced(uid, remote.avatar_updated_utc, false);
                break;
        }
    }

    /// <summary>Clears "pending" unless the player changed the picture again while it was uploading (then sync again).</summary>
    static void ConfirmIfUnchanged(string uid, ProfilePicture.Meta sent)
    {
        var now = ProfilePicture.GetMeta(uid);
        if (now.updatedUtc != sent.updatedUtc) { again = true; return; }
        ProfilePicture.MarkSynced(uid, sent.updatedUtc, sent.showOnLeaderboard);
    }

    // ---------- Other players' pictures (leaderboards) ----------

    [Serializable] class VersionRow { public string user_id; public long avatar_updated_utc; }

    static readonly Dictionary<string, Texture2D> sharedMemory = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Task<Texture2D>> inFlight = new Dictionary<string, Task<Texture2D>>();

    /// <summary>True for a Supabase user id (a UUID). Anything else is never sent to the server.</summary>
    public static bool IsUserId(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Length != 36) return false;
        for (int i = 0; i < s.Length; i++)
        {
            char c = s[i];
            bool dash = i == 8 || i == 13 || i == 18 || i == 23;
            if (dash ? c != '-' : !Uri.IsHexDigit(c)) return false;
        }
        return true;
    }

    /// <summary>The JSON arguments for avatar_versions (only valid ids, duplicates removed).</summary>
    public static string VersionsArgs(IEnumerable<string> ids)
    {
        var sb = new StringBuilder("{\"p_ids\":[");
        var seen = new HashSet<string>();
        foreach (var id in ids)
        {
            if (!IsUserId(id) || !seen.Add(id.ToLowerInvariant())) continue;
            if (seen.Count > 1) sb.Append(',');
            sb.Append('"').Append(id.ToLowerInvariant()).Append('"');
        }
        return sb.Append("]}").ToString();
    }

    /// <summary>
    /// For a leaderboard: which of these players share a picture, and its version (user id -> avatar_updated_utc).
    /// Players missing from the result show their initials. Needs a signed-in player (guest or account).
    /// </summary>
    public static async Task<Dictionary<string, long>> GetSharedVersionsAsync(IList<string> userIds)
    {
        var result = new Dictionary<string, long>();
        if (userIds == null || userIds.Count == 0 || !CloudAccountService.Exists || !CloudAccountService.Instance.SignedIn) return result;
        var client = CloudAccountService.Instance.Client;
        for (int i = 0; i < userIds.Count; i += MaxIdsPerCall)
        {
            var chunk = new List<string>();
            for (int j = i; j < Math.Min(userIds.Count, i + MaxIdsPerCall); j++) chunk.Add(userIds[j]);
            string json = await client.RpcAsync("avatar_versions", VersionsArgs(chunk));
            foreach (var row in SupabaseClient.ParseArray<VersionRow>(json)) result[row.user_id] = row.avatar_updated_utc;
        }
        return result;
    }

    static string SharedFolder => Path.Combine(ProfilePicture.RootOverride ?? Path.Combine(Application.persistentDataPath, "avatars"), "shared");

    /// <summary>
    /// Another player's shared picture (or the player's own), or null. <paramref name="version"/> is the
    /// avatar_updated_utc from <see cref="GetSharedVersionsAsync"/>: a new version replaces the copy kept on this PC.
    /// Textures are cached and shared: don't destroy them.
    /// </summary>
    public static Task<Texture2D> LoadSharedAsync(string userId, long version)
    {
        if (!IsUserId(userId) || version <= 0) return Task.FromResult<Texture2D>(null);
        if (CloudAccountService.Exists && userId == CloudAccountService.Instance.UserId)
            return Task.FromResult(ProfilePicture.Load(userId));
        string key = userId.ToLowerInvariant() + "_" + version;
        if (sharedMemory.TryGetValue(key, out var t) && t != null) return Task.FromResult(t);
        if (inFlight.TryGetValue(key, out var running)) return running;
        var task = LoadSharedCoreAsync(userId.ToLowerInvariant(), key);
        inFlight[key] = task;
        return task;
    }

    static async Task<Texture2D> LoadSharedCoreAsync(string userId, string key)
    {
        try
        {
            string file = Path.Combine(SharedFolder, key + ".jpg");
            byte[] bytes = null;
            try { if (File.Exists(file)) bytes = File.ReadAllBytes(file); } catch { bytes = null; }
            if (bytes == null)
            {
                if (!CloudAccountService.Exists || !CloudAccountService.Instance.SignedIn) return null;
                bytes = await CloudAccountService.Instance.Client.DownloadFileAsync(Bucket, ObjectPath(userId));
                if (bytes == null || bytes.Length > ProfilePicture.MaxBytes || !ProfilePicture.LooksLikeImage(bytes)) return null;
                try
                {
                    Directory.CreateDirectory(SharedFolder);
                    foreach (var old in Directory.GetFiles(SharedFolder, userId + "_*.jpg")) File.Delete(old);   // older versions
                    File.WriteAllBytes(file, bytes);
                }
                catch (Exception e) { Debug.LogWarning("AvatarCloudStore: couldn't keep a copy of a picture. " + e.Message); }
            }
            var tex = ProfilePicture.ToTexture(bytes);
            if (tex != null) sharedMemory[key] = tex;
            return tex;
        }
        catch (Exception e)
        {
            Debug.LogWarning("AvatarCloudStore: couldn't load a player's picture. " + e.Message);
            return null;
        }
        finally { inFlight.Remove(key); }
    }
}
