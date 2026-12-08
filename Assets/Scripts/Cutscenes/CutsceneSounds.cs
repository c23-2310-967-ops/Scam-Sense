using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Generated cutscene sounds, so no audio files are needed. A shot can use a recorded clip instead.</summary>
public static class CutsceneSounds
{
    public enum Kind { PhoneBuzz, Alert, Rise, Pin, Hit, Drone }

    const int Rate = 44100;
    static readonly Dictionary<Kind, AudioClip> cache = new Dictionary<Kind, AudioClip>();

    public static AudioClip Clip(Kind kind)
    {
        if (cache.TryGetValue(kind, out var c) && c != null) return c;
        c = Make(kind);
        cache[kind] = c;
        return c;
    }

    static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);

    static AudioClip Make(Kind kind)
    {
        var rng = new System.Random(41 + (int)kind);
        float Noise() => (float)(rng.NextDouble() * 2 - 1);
        switch (kind)
        {
            // Two short vibrations of a phone on a desk.
            case Kind.PhoneBuzz:
                return Build(kind, 1.1f, t =>
                {
                    float p = t < 0.4f ? t / 0.4f : t > 0.6f && t < 1f ? (t - 0.6f) / 0.4f : -1f;
                    if (p < 0f) return 0f;
                    float env = Mathf.Clamp01(p * 12f) * Mathf.Clamp01((1f - p) * 12f);
                    return (Sin(155f, t) + 0.5f * Sin(310f, t) + 0.25f * Sin(465f, t)) * (0.75f + 0.25f * Sin(26f, t)) * env * 0.22f;
                });
            case Kind.Alert:
                return Build(kind, 0.5f, t => (Sin(1175f, t) + 0.3f * Sin(2350f, t)) * Mathf.Exp(-t * 11f) * Mathf.Clamp01(t * 300f) * 0.22f);
            // A warm chord that swells and lets go.
            case Kind.Rise:
                return Build(kind, 5f, t =>
                {
                    float env = Mathf.Pow(Mathf.Clamp01(t / 3.4f), 2f) * Mathf.Clamp01((5f - t) / 1.6f);
                    return (Sin(146.8f, t) + Sin(220f, t) + 0.7f * Sin(293.7f, t) + 0.5f * Sin(370f, t) + 0.3f * Sin(147.6f, t)) * env * 0.1f;
                });
            case Kind.Pin:
                return Build(kind, 0.2f, t => (Sin(210f, t) * 0.7f + Noise() * 0.3f * Mathf.Exp(-t * 90f)) * Mathf.Exp(-t * 35f) * 0.5f);
            // A deep, soft impact on a cut.
            case Kind.Hit:
                return Build(kind, 1.8f, t => (Sin(52f, t) + 0.4f * Sin(78f, t)) * Mathf.Exp(-t * 2.8f) * Mathf.Clamp01(t * 60f) * 0.5f);
            // Every partial fits a whole number of times into 8 s, so it loops without a click.
            case Kind.Drone:
                return Build(kind, 8f, t => (Sin(55f, t) + 0.6f * Sin(55.25f, t) + 0.45f * Sin(82.5f, t) + 0.15f * Sin(165f, t)) * (0.8f + 0.2f * Sin(0.25f, t)) * 0.16f);
            default: return null;
        }
    }

    static AudioClip Build(Kind kind, float seconds, Func<float, float> wave)
    {
        var d = new float[(int)(seconds * Rate)];
        for (int i = 0; i < d.Length; i++) d[i] = wave(i / (float)Rate);
        var clip = AudioClip.Create("Cutscene_" + kind, d.Length, 1, Rate, false);
        clip.SetData(d, 0);
        return clip;
    }
}
