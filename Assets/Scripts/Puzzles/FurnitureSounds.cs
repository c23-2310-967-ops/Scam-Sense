using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quiet, generated furniture sounds (no audio assets needed), played in 3D at the object and routed through the
/// level's SFX mixer group so Settings > Sound effects applies. An Openable or Door uses its own clips when assigned
/// and falls back to these. Each sound is short and soft: this is an investigation game, not an action game.
/// </summary>
public static class FurnitureSounds
{
    public enum Kind { DrawerSlide, DrawerShut, HingeCreak, LidThump, LockClick, Unlock, PaperRustle, Pickup, LockedRattle, PowerOn,
        // Appended 2026-12-17 (gameplay pass): investigation feedback.
        KeySting, Match, Mismatch, Buzz, Pin, Beep, Chime }

    const int Rate = 44100;
    static readonly Dictionary<Kind, AudioClip> cache = new Dictionary<Kind, AudioClip>();
    static LevelAudio levelAudio;
    static bool searched;

    public static void Play(Kind kind, Vector3 at, float volume = 1f) => Play(Clip(kind), at, volume);

    public static void Play(AudioClip clip, Vector3 at, float volume = 1f)
    {
        if (clip == null) return;
        if (!searched || levelAudio == null) { levelAudio = Object.FindFirstObjectByType<LevelAudio>(); searched = true; }
        var go = new GameObject("FurnitureSound");
        go.transform.position = at;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 0.85f;
        src.minDistance = 1.2f;
        src.maxDistance = 12f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.volume = Mathf.Clamp01(volume) * (levelAudio != null ? levelAudio.SfxVolume : 0.8f);
        if (levelAudio != null) src.outputAudioMixerGroup = levelAudio.SfxGroup;
        src.Play();
        Object.Destroy(go, clip.length + 0.1f);
    }

    /// <summary>A sound heard "in the player's head" (UI feedback, the phone in the hand): not placed in the room.</summary>
    public static void Play2D(Kind kind, float volume = 1f)
    {
        var clip = Clip(kind);
        if (clip == null) return;
        if (!searched || levelAudio == null) { levelAudio = Object.FindFirstObjectByType<LevelAudio>(); searched = true; }
        var go = new GameObject("FeedbackSound");
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.spatialBlend = 0f;
        src.volume = Mathf.Clamp01(volume) * (levelAudio != null ? levelAudio.SfxVolume : 0.8f);
        if (levelAudio != null) src.outputAudioMixerGroup = levelAudio.SfxGroup;
        src.Play();
        Object.Destroy(go, clip.length + 0.1f);
    }

    public static AudioClip Clip(Kind kind)
    {
        if (cache.TryGetValue(kind, out var c) && c != null) return c;
        c = Make(kind);
        cache[kind] = c;
        return c;
    }

    // ---------- generation ----------

    static AudioClip Make(Kind kind)
    {
        var rng = new System.Random((int)kind * 7919 + 17);
        switch (kind)
        {
            case Kind.DrawerSlide:   return Noise("DrawerSlide", 0.38f, rng, lowpass: 0.06f, env: t => Mathf.Sin(t * Mathf.PI) * 0.35f, rumbleHz: 38f);
            case Kind.DrawerShut:    return Thump("DrawerShut", 0.16f, 140f, rng, 0.5f);
            case Kind.HingeCreak:    return Creak("HingeCreak", 0.55f, rng);
            case Kind.LidThump:      return Thump("LidThump", 0.22f, 95f, rng, 0.6f);
            case Kind.LockClick:     return Clicks("LockClick", new[] { 0f, 0.05f }, rng, 0.55f);
            case Kind.Unlock:        return Clicks("Unlock", new[] { 0f, 0.07f, 0.16f }, rng, 0.6f);
            case Kind.PaperRustle:   return Noise("Paper", 0.32f, rng, lowpass: 0.5f, env: t => (0.5f + 0.5f * Mathf.Sin(t * 40f)) * Mathf.Sin(t * Mathf.PI) * 0.22f, rumbleHz: 0f);
            case Kind.Pickup:        return Noise("Pickup", 0.18f, rng, lowpass: 0.25f, env: t => Mathf.Exp(-t * 6f) * 0.3f, rumbleHz: 0f);
            case Kind.LockedRattle:  return Clicks("Rattle", new[] { 0f, 0.06f, 0.12f, 0.17f }, rng, 0.4f);
            case Kind.PowerOn:       return Hum("PowerOn", 0.7f);
            case Kind.KeySting:      return Tones("KeySting", new[] { 196f, 293.7f, 392f }, new[] { 0f, 0.09f, 0.18f }, 1.3f, 0.16f);
            case Kind.Match:         return Tones("Match", new[] { 659.3f, 987.8f }, new[] { 0f, 0.1f }, 0.5f, 0.13f);
            case Kind.Mismatch:      return Tones("Mismatch", new[] { 233f, 220f }, new[] { 0f, 0.12f }, 0.35f, 0.12f);
            case Kind.Buzz:          return Noise("Buzz", 0.5f, rng, lowpass: 0.02f, env: t => (Mathf.Sin(t * Mathf.PI * 4f) > -0.3f ? 0.5f : 0f), rumbleHz: 150f);
            case Kind.Pin:           return Clicks("Pin", new[] { 0f }, rng, 0.35f);
            case Kind.Beep:          return Tones("Beep", new[] { 1568f }, new[] { 0f }, 0.18f, 0.1f);
            case Kind.Chime:         return Tones("Chime", new[] { 880f, 1318.5f }, new[] { 0f, 0.13f }, 0.6f, 0.09f);
            default:                 return null;
        }
    }

    static AudioClip Create(string name, float[] data)
    {
        var clip = AudioClip.Create("Furniture_" + name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>Filtered noise with an envelope (sliding, rustling), optional low rumble under it.</summary>
    static AudioClip Noise(string name, float seconds, System.Random rng, float lowpass, System.Func<float, float> env, float rumbleHz)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float y = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float white = (float)(rng.NextDouble() * 2 - 1);
            y += lowpass * (white - y);
            float rumble = rumbleHz > 0f ? Mathf.Sin(2f * Mathf.PI * rumbleHz * i / Rate) * 0.25f : 0f;
            d[i] = (y * 2.2f + rumble) * env(t);
        }
        return Create(name, d);
    }

    /// <summary>A soft wooden knock: a decaying low sine plus a little noise.</summary>
    static AudioClip Thump(string name, float seconds, float hz, System.Random rng, float gain)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float time = i / (float)Rate;
            float decay = Mathf.Exp(-time * 28f);
            d[i] = (Mathf.Sin(2f * Mathf.PI * hz * time) * 0.8f + (float)(rng.NextDouble() * 2 - 1) * 0.2f * Mathf.Exp(-time * 90f)) * decay * gain;
        }
        return Create(name, d);
    }

    /// <summary>Metallic clicks at the given times (latches, locks).</summary>
    static AudioClip Clicks(string name, float[] at, System.Random rng, float gain)
    {
        int n = (int)((at[at.Length - 1] + 0.08f) * Rate);
        var d = new float[n];
        foreach (var start in at)
        {
            int s = (int)(start * Rate);
            float pitch = 2400f + (float)rng.NextDouble() * 900f;
            for (int i = 0; i < (int)(0.05f * Rate) && s + i < n; i++)
            {
                float time = i / (float)Rate;
                d[s + i] += (Mathf.Sin(2f * Mathf.PI * pitch * time) * 0.6f + (float)(rng.NextDouble() * 2 - 1) * 0.4f) * Mathf.Exp(-time * 160f) * gain;
            }
        }
        return Create(name, d);
    }

    /// <summary>A gentle hinge creak: a slowly wavering tone with a little grit.</summary>
    static AudioClip Creak(string name, float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float hz = 310f + 70f * Mathf.Sin(t * 9f) + 40f * t;
            phase += 2f * Mathf.PI * hz / Rate;
            float grit = (float)(rng.NextDouble() * 2 - 1) * 0.25f;
            float env = Mathf.Sin(t * Mathf.PI) * 0.12f;
            d[i] = (Mathf.Sin(phase) * 0.6f + Mathf.Sin(phase * 2.01f) * 0.25f + grit) * env;
        }
        return Create(name, d);
    }

    /// <summary>Soft bell tones starting at the given times (stings, chimes, beeps).</summary>
    static AudioClip Tones(string name, float[] hz, float[] at, float seconds, float gain)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        for (int k = 0; k < hz.Length; k++)
        {
            int s = (int)(at[k] * Rate);
            for (int i = s; i < n; i++)
            {
                float time = (i - s) / (float)Rate;
                float env = Mathf.Min(1f, time * 200f) * Mathf.Exp(-time * 3.2f);
                d[i] += (Mathf.Sin(2f * Mathf.PI * hz[k] * time) + 0.3f * Mathf.Sin(4f * Mathf.PI * hz[k] * time)) * env * gain;
            }
        }
        return Create(name, d);
    }

    /// <summary>A soft rising electronic hum (a screen waking up).</summary>
    static AudioClip Hum(string name, float seconds)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float hz = 220f + 440f * t * t;
            phase += 2f * Mathf.PI * hz / Rate;
            d[i] = Mathf.Sin(phase) * Mathf.Sin(t * Mathf.PI) * 0.08f;
        }
        return Create(name, d);
    }
}
