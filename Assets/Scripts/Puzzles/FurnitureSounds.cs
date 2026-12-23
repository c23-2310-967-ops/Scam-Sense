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
        KeySting, Match, Mismatch, Buzz, Pin, Beep, Chime,
        // Appended 2026-12-23: the wrong-answer event (MistakeScene).
        Impact, SignalTear, DataBreak, PaperTear, Tape, Marker, StringTaut, Whoosh, Resolve, Pop }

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
            case Kind.Impact:        return Impact("Impact", 0.95f, rng);
            case Kind.SignalTear:    return SignalTear("SignalTear", 0.66f, rng);
            case Kind.DataBreak:     return DataBreak("DataBreak", 0.8f, rng);
            case Kind.PaperTear:     return Tear("PaperTear", 0.34f, rng);
            case Kind.Tape:          return Swish("Tape", 0.16f, rng, 0.55f, 0.85f, t => Mathf.Exp(-t * 5f) * 0.5f);
            case Kind.Marker:        return Swish("Marker", 0.3f, rng, 0.3f, 0.42f, t => (0.35f + 0.65f * Mathf.Abs(Mathf.Sin(t * 5.5f))) * Mathf.Sin(t * Mathf.PI) * 0.26f);
            case Kind.StringTaut:    return Pluck("StringTaut", new[] { 146.8f, 220f }, 0.7f, rng, 0.42f);
            case Kind.Whoosh:        return Swish("Whoosh", 0.5f, rng, 0.02f, 0.2f, t => Mathf.Pow(Mathf.Sin(t * Mathf.PI), 2f) * 0.9f);
            case Kind.Resolve:       return Tones("Resolve", new[] { 392f, 587.3f, 784f }, new[] { 0f, 0.07f, 0.14f }, 1f, 0.12f);
            case Kind.Pop:           return Blip("Pop", 0.13f, 430f, 900f, 0.26f);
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

    // ---------- the wrong-answer event ----------

    /// <summary>A deep, soft hit: a falling low tone, a dull knock and a short breath of air. No crack, so it never startles.</summary>
    static AudioClip Impact(string name, float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float phase = 0f, air = 0f;
        for (int i = 0; i < n; i++)
        {
            float time = i / (float)Rate;
            phase += 2f * Mathf.PI * (38f + 34f * Mathf.Exp(-time * 14f)) / Rate;
            air += 0.12f * ((float)(rng.NextDouble() * 2 - 1) - air);
            float v = Mathf.Sin(phase) * 0.95f * Mathf.Exp(-time * 5.2f)
                    + Mathf.Sin(2f * Mathf.PI * 128f * time) * 0.4f * Mathf.Exp(-time * 34f)
                    + air * 1.6f * Mathf.Exp(-time * 26f);
            d[i] = Soft(v * Mathf.Min(1f, time * 500f)) * 0.8f;
        }
        return Create(name, d);
    }

    /// <summary>A phone losing its signal: three motor buzzes with broken, stepped digital noise falling apart over them.</summary>
    static AudioClip SignalTear(string name, float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float held = 0f, smooth = 0f;
        int hold = 0, gate = 0;
        bool open = true;
        for (int i = 0; i < n; i++)
        {
            float time = i / (float)Rate, t = i / (float)n;
            float beat = time % 0.21f;
            float motor = beat < 0.14f ? Soft(Mathf.Sin(2f * Mathf.PI * 158f * time) * 1.8f) * Mathf.Min(1f, beat * 60f) * Mathf.Min(1f, (0.14f - beat) * 60f) : 0f;
            if (--hold <= 0) { held = (float)(rng.NextDouble() * 2 - 1); hold = 6 + (int)(34 * t) + rng.Next(8); }   // the steps get longer: the pitch falls
            if (--gate <= 0) { open = rng.NextDouble() < 0.62; gate = (int)(Rate * (0.012 + 0.03 * rng.NextDouble())); }
            smooth += 0.4f * ((open ? held : 0f) - smooth);
            d[i] = motor * 0.3f * (1f - t) + smooth * 0.26f * Mathf.Pow(1f - t, 1.6f);
        }
        return Create(name, d);
    }

    /// <summary>An analysis breaking off: a run of short falling data blips, then the tone of a system winding down.</summary>
    static AudioClip DataBreak(string name, float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        for (int k = 0; k < 9; k++)
        {
            int s = (int)((0.012f + k * 0.036f) * Rate);
            float hz = 1750f * Mathf.Pow(0.82f, k) * (0.92f + 0.16f * (float)rng.NextDouble());
            for (int i = 0; i < (int)(0.05f * Rate) && s + i < n; i++)
            {
                float time = i / (float)Rate;
                d[s + i] += Soft(Mathf.Sin(2f * Mathf.PI * hz * time) * 2f) * Mathf.Min(1f, time * 600f) * Mathf.Exp(-time * 70f) * 0.15f;
            }
        }
        float phase = 0f;
        for (int i = (int)(0.28f * Rate); i < n; i++)
        {
            float t = (i / (float)Rate - 0.28f) / (seconds - 0.28f);
            phase += 2f * Mathf.PI * Mathf.Lerp(420f, 84f, Mathf.Sqrt(Mathf.Max(0f, t))) / Rate;
            d[i] += (Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2f)) * Mathf.Min(1f, t * 14f) * (1f - t) * 0.16f;
        }
        return Create(name, d);
    }

    /// <summary>Paper torn in one pull: bright noise made of many small fibres giving way, faster towards the end.</summary>
    static AudioClip Tear(string name, float seconds, System.Random rng)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float low = 0f, fibre = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            float white = (float)(rng.NextDouble() * 2 - 1);
            low += 0.22f * (white - low);
            if (rng.NextDouble() < 0.0022 + 0.005 * t) fibre = 0.5f + 0.5f * (float)rng.NextDouble();
            fibre *= 0.9965f;
            float shape = Mathf.Min(1f, t * 12f) * Mathf.Min(1f, (1f - t) * 9f);
            d[i] = (white - low) * (0.14f + 0.72f * fibre) * shape * 0.5f;
        }
        return Create(name, d);
    }

    /// <summary>A stroke of filtered noise whose brightness glides from one filter to the other.</summary>
    static AudioClip Swish(string name, float seconds, System.Random rng, float from, float to, System.Func<float, float> env)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float y = 0f, z = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n, k = Mathf.Lerp(from, to, Mathf.Sin(t * Mathf.PI));
            y += k * ((float)(rng.NextDouble() * 2 - 1) - y);
            z += 0.02f * (y - z);   // no rumble
            d[i] = (y - z) * env(t);
        }
        return Create(name, d);
    }

    /// <summary>A plucked string pulled tight: a burst of noise ringing in a short loop per note.</summary>
    static AudioClip Pluck(string name, float[] hz, float seconds, System.Random rng, float gain)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        foreach (var note in hz)
        {
            var loop = new float[Mathf.Max(2, (int)(Rate / note))];
            for (int i = 0; i < loop.Length; i++) loop[i] = (float)(rng.NextDouble() * 2 - 1);
            for (int i = 0; i < n; i++)
            {
                int p = i % loop.Length;
                d[i] += loop[p] * gain / hz.Length * Mathf.Min(1f, (n - i) / 2000f);
                loop[p] = (loop[p] + loop[(p + 1) % loop.Length]) * 0.4965f;
            }
        }
        return Create(name, d);
    }

    /// <summary>One small rounded blip that glides up.</summary>
    static AudioClip Blip(string name, float seconds, float from, float to, float gain)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)n;
            phase += 2f * Mathf.PI * Mathf.Lerp(from, to, t * t) / Rate;
            d[i] = Mathf.Sin(phase) * Mathf.Min(1f, t * 20f) * Mathf.Pow(1f - t, 2f) * gain;
        }
        return Create(name, d);
    }

    static float Soft(float v) => v / (1f + Mathf.Abs(v));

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
