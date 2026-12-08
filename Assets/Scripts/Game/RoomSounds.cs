using System;
using UnityEngine;

/// <summary>What a room sounds like: its background, its quiet music and the floor underfoot.</summary>
public enum RoomSoundStyle { Home, Office, NightOffice, Lab, Classroom }

/// <summary>
/// Generated room audio (no audio files, so nothing to license): a background loop, a slow music loop and footsteps
/// for each style. The sample builders use no Unity objects, so LevelAudio runs the long ones on a worker thread.
/// Every loop repeats without a click.
/// </summary>
public static class RoomSounds
{
    public const int Rate = 22050;
    const float MusicSeconds = 32f, BackgroundSeconds = 16f;

    static float Sin(float hz, float t) => (float)Math.Sin(2.0 * Math.PI * hz * t);

    public static AudioClip ToClip(string name, float[] data)
    {
        var clip = AudioClip.Create("Generated_" + name, data.Length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static void Normalize(float[] d, float peak)
    {
        float max = 0f;
        foreach (float v in d) max = Math.Max(max, Math.Abs(v));
        if (max > 0f) for (int i = 0; i < d.Length; i++) d[i] *= peak / max;
    }

    // ---------- Music: four slow chords that melt into each other ----------

    /// <summary>Notes in semitones from A3 (220 Hz), four chords per style.</summary>
    static int[][] Chords(RoomSoundStyle s)
    {
        switch (s)
        {
            case RoomSoundStyle.Home:        return new[] { new[] { -9, 3, 7, 10 }, new[] { -12, 0, 3, 7 }, new[] { -4, 0, 3, 8 }, new[] { -2, 2, 5, 10 } };      // warm
            case RoomSoundStyle.Office:      return new[] { new[] { -7, 2, 5, 9 }, new[] { -12, 0, 4, 7 }, new[] { -10, 2, 5, 9 }, new[] { -12, 0, 3, 7 } };     // curious
            case RoomSoundStyle.NightOffice: return new[] { new[] { -12, 0, 3, 7 }, new[] { -16, -4, 0, 3 }, new[] { -14, -2, 2, 5 }, new[] { -17, -5, -1, 2 } };  // tense
            case RoomSoundStyle.Lab:         return new[] { new[] { -10, 2, 5, 9 }, new[] { -14, -2, 2, 5 }, new[] { -12, 0, 3, 7 }, new[] { -15, -3, 0, 4 } };    // focused
            default:                         return new[] { new[] { -9, 3, 7, 10 }, new[] { -4, 3, 8, 12 }, new[] { -2, 2, 5, 10 }, new[] { -9, 3, 7, 12 } };      // bright
        }
    }

    public static float[] Music(RoomSoundStyle style)
    {
        var chords = Chords(style);
        int n = (int)(MusicSeconds * Rate);
        var d = new float[n];
        float spacing = MusicSeconds / chords.Length, reach = spacing;   // each chord swells in and out over two spacings
        for (int c = 0; c < chords.Length; c++)
            foreach (int note in chords[c])
            {
                // Whole cycles per loop, so the end meets the start.
                float hz = Whole(220f * (float)Math.Pow(2.0, note / 12.0)), shimmer = hz + 8f / MusicSeconds;
                int from = (int)((c * spacing - reach) * Rate), to = (int)((c * spacing + reach) * Rate);
                for (int i = from; i < to; i++)
                {
                    int at = (i + n) % n;
                    float t = at / (float)Rate, w = 0.5f + 0.5f * Sin(0.5f / reach, i / (float)Rate - c * spacing + reach * 0.5f);
                    d[at] += (Sin(hz, t) + 0.6f * Sin(shimmer, t) + 0.12f * Sin(hz * 2f, t)) * w;
                }
            }
        Normalize(d, 0.6f);
        return d;
    }

    static float Whole(float hz) => (float)Math.Round(hz * MusicSeconds) / MusicSeconds;

    // ---------- Background ----------

    public static float[] Background(RoomSoundStyle style)
    {
        int n = (int)(BackgroundSeconds * Rate), fade = Rate / 2;
        var raw = new float[n + fade];
        var rng = new System.Random(7 + (int)style);
        // Air: home is nearly silent, the lab and classroom have fans and air conditioning.
        float air = style == RoomSoundStyle.Home ? 0.35f : style == RoomSoundStyle.Office ? 0.6f : style == RoomSoundStyle.Classroom ? 0.8f : 0.7f;
        float smooth = style == RoomSoundStyle.Lab || style == RoomSoundStyle.Classroom ? 0.06f : 0.03f, y = 0f, z = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            y += smooth * ((float)(rng.NextDouble() * 2 - 1) - y);
            z += 0.2f * (y - z);
            raw[i] = z * 5f * air;
        }
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float k = Math.Min(1f, i / (float)fade), t = i / (float)Rate;
            d[i] = raw[i] * k + (i < fade ? raw[n + i] * (1f - k) : 0f) + Sin(60f, t) * 0.12f * air;
        }

        switch (style)
        {
            case RoomSoundStyle.Home:   // a clock on the wall
                for (int s = 0; s < (int)BackgroundSeconds; s++) Tap(d, s, s % 2 == 0 ? 1900f : 1600f, 0.35f, 220f);
                break;
            case RoomSoundStyle.Office:
            case RoomSoundStyle.Classroom:   // someone typing far away
                foreach (float start in new[] { 2.3f, 9.1f })
                    for (float t = start; t < start + 1.8f; t += 0.11f + 0.12f * (float)rng.NextDouble())
                        Tap(d, t, 700f + 500f * (float)rng.NextDouble(), 0.12f + 0.08f * (float)rng.NextDouble(), 150f);
                break;
            default:   // equipment: a soft double blip
                Tap(d, 5f, 1047f, 0.14f, 14f);
                Tap(d, 5.25f, 1319f, 0.12f, 14f);
                break;
        }
        Normalize(d, 0.8f);
        return d;
    }

    /// <summary>One short fading tone added at a time (never near the loop's end).</summary>
    static void Tap(float[] d, float at, float hz, float gain, float decay)
    {
        int start = (int)(at * Rate), length = Math.Min((int)(Rate * 7f / decay), d.Length - start);
        for (int i = 0; i < length; i++)
        {
            float t = i / (float)Rate;
            d[start + i] += Sin(hz, t) * (float)Math.Exp(-t * decay) * Math.Min(1f, i / 20f) * gain;
        }
    }

    // ---------- Footsteps ----------

    public const int StepVariants = 5;

    /// <summary>Heel, then sole: soft on office carpet, hollow on the bedroom's boards, crisper on tiles.</summary>
    public static float[] Footstep(RoomSoundStyle style, int variant)
    {
        var rng = new System.Random(101 + variant * 17 + (int)style);
        bool carpet = style == RoomSoundStyle.Office, wood = style == RoomSoundStyle.Home;
        float body = (wood ? 105f : carpet ? 70f : 85f) * (0.92f + 0.04f * variant), tone = carpet ? 0.12f : wood ? 0.22f : 0.4f;
        float scuff = carpet ? 0.5f : wood ? 0.45f : 0.6f, y = 0f, heelToSole = 0.055f + 0.006f * variant;
        var d = new float[(int)(0.24f * Rate)];
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)Rate, t2 = t - heelToSole;
            y += tone * ((float)(rng.NextDouble() * 2 - 1) - y);
            float heel = (float)Math.Exp(-t * 45f) * Math.Min(1f, t * 500f), sole = t2 > 0f ? (float)Math.Exp(-t2 * 38f) * Math.Min(1f, t2 * 250f) : 0f;
            d[i] = (Sin(body, t) * heel + (y * 2f) * scuff * (heel + 0.6f * sole)) * Math.Min(1f, (d.Length - i) / 200f);
        }
        Normalize(d, 0.7f);
        return d;
    }

    // ---------- Phone ----------

    /// <summary>A gentle two-ring phone tone.</summary>
    public static float[] Ringtone()
    {
        var d = new float[(int)(2.6f * Rate)];
        float[] notes = { 784f, 988f, 1175f, 988f, 1175f, 1568f };
        for (int ring = 0; ring < 2; ring++)
            for (int i = 0; i < notes.Length; i++)
            {
                Tap(d, ring * 1.25f + i * 0.13f, notes[i], 0.5f, 12f);
                Tap(d, ring * 1.25f + i * 0.13f, notes[i] * 2f, 0.12f, 20f);
            }
        Normalize(d, 0.5f);
        return d;
    }
}
