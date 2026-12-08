using System;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// The main menu's music: an original slow, mysterious loop generated in code (no audio file, so nothing to license).
/// It only fills an empty Audio Source: to use a licensed track instead, assign it to the source's clip.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class MenuMusic : MonoBehaviour
{
    [SerializeField, Range(0f, 1f)] private float volume = 0.8f;
    [SerializeField] private float fadeInSeconds = 2.5f;

    async void Start()
    {
        var source = GetComponent<AudioSource>();
        if (source.clip != null) return;
        float[] data = await Task.Run(Samples);   // off the main thread, so the menu doesn't hitch
        if (this == null) return;                 // the menu was left meanwhile
        var clip = AudioClip.Create("Generated_MenuMusic", data.Length / 2, 2, Rate, false);
        clip.SetData(data, 0);
        source.clip = clip;
        source.loop = true;
        float shown = source.volume = 0f;
        source.Play();
        while (shown < volume)
        {
            await Task.Yield();
            // The menu fades the music out when a case starts: from then on the volume is the menu's.
            if (this == null || !Mathf.Approximately(source.volume, shown)) return;
            source.volume = shown = Mathf.MoveTowards(shown, volume, volume * Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeInSeconds));
        }
    }

    // ---------- The piece: 16 bars in A minor, 80 beats a minute, 48 seconds ----------

    public const int Rate = 22050;
    const int Bars = 16;
    const float Beat = 0.75f, Bar = Beat * 4f, Length = Bar * Bars;

    // Semitones from A3 (220 Hz): the bass note, then the chord. Two bars each.
    static readonly int[][] Chords =
    {
        new[] { -24, 0, 3, 7 },    // Am
        new[] { -28, -4, 0, 3 },   // F
        new[] { -19, -7, -4, 0 },  // Dm
        new[] { -17, -5, -1, 2 },  // E
        new[] { -24, 0, 3, 7 },    // Am
        new[] { -21, -5, 3, 7 },   // C
        new[] { -19, -4, 0, 5 },   // Dm
        new[] { -17, -5, -1, 5 },  // E7
    };

    // A sparse bell line: beat, semitones from A3.
    static readonly float[,] Bells =
    {
        { 16, 12 }, { 18, 15 }, { 19, 14 }, { 24, 11 },
        { 32, 12 }, { 34, 19 }, { 35, 17 }, { 36, 15 }, { 40, 15 }, { 42, 14 }, { 43, 12 },
        { 48, 17 }, { 50, 15 }, { 51, 12 }, { 56, 14 }, { 58, 11 },
    };

    /// <summary>Interleaved stereo samples. Everything wraps around the end, so the loop has no click or gap.</summary>
    public static float[] Samples()
    {
        int n = (int)(Length * Rate);
        var dry = new float[n];    // pads, bass and pulse stay centred
        var wet = new float[n];    // plucks and bells get an echo that moves from side to side

        for (int c = 0; c < Chords.Length; c++)
        {
            float start = c * 2 * Bar;
            for (int v = 1; v < Chords[c].Length; v++) Pad(dry, start, 2 * Bar, Hz(Chords[c][v]), 0.075f);
            for (int b = 0; b < 8; b++)
            {
                float at = start + b * Beat;
                Note(dry, at, Hz(Chords[c][0] + 12), 0.2f, 3.2f, 0.35f);
                if (b % 2 == 0) { Thump(dry, at, 0.3f); Thump(dry, at + Beat * 0.35f, 0.16f); }   // a slow heartbeat
            }
            for (int e = 0; e < 16; e++)   // plucked eighth notes, up and down the chord
            {
                int step = e % 4, v = step == 3 ? 2 : step + 1;
                if (e % 8 != 5) Note(wet, start + e * Beat * 0.5f, Hz(Chords[c][v] + 12), e % 4 == 0 ? 0.11f : 0.075f, 6f, 0.2f);
            }
        }
        for (int i = 0; i < Bells.GetLength(0); i++) Note(wet, Bells[i, 0] * Beat, Hz(Bells[i, 1] + 12), 0.14f, 1.8f, 0.3f);

        var outp = new float[n * 2];
        int delay = (int)(Beat * 0.75f * Rate);
        float max = 0f;
        for (int i = 0; i < n; i++)
        {
            float e1 = wet[Wrap(i - delay, n)] * 0.4f, e2 = wet[Wrap(i - 2 * delay, n)] * 0.22f, e3 = wet[Wrap(i - 3 * delay, n)] * 0.11f;
            float mid = dry[i] + wet[i];
            outp[i * 2] = (float)Math.Tanh(mid + e1 + e2 * 0.3f + e3);
            outp[i * 2 + 1] = (float)Math.Tanh(mid + e1 * 0.3f + e2 + e3 * 0.3f);
            max = Math.Max(max, Math.Max(Math.Abs(outp[i * 2]), Math.Abs(outp[i * 2 + 1])));
        }
        for (int i = 0; i < outp.Length; i++) outp[i] *= 0.8f / max;
        return outp;
    }

    static float Hz(float semitones) => 220f * (float)Math.Pow(2.0, semitones / 12.0);
    static float Sin(double cycles) => (float)Math.Sin(2.0 * Math.PI * cycles);
    static int Wrap(int i, int n) => (i % n + n) % n;

    /// <summary>A soft held tone that swells in and melts into the next chord.</summary>
    static void Pad(float[] d, float at, float length, float hz, float gain)
    {
        const float fade = 1.6f;
        int from = (int)(at * Rate), count = (int)((length + fade) * Rate);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate, k = Math.Min(1f, Math.Min(t, length + fade - t) / fade);
            d[Wrap(from + i, d.Length)] += (Sin(hz * t) + 0.7f * Sin(hz * 1.004 * t) + 0.18f * Sin(hz * 2.0 * t)) * k * k * (3f - 2f * k) * gain;
        }
    }

    /// <summary>A struck or plucked tone that fades away.</summary>
    static void Note(float[] d, float at, float hz, float gain, float decay, float bright)
    {
        int from = (int)(at * Rate), count = (int)(Rate * 7f / decay);
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate, env = (float)Math.Exp(-t * decay) * Math.Min(1f, t * 120f);
            d[Wrap(from + i, d.Length)] += (Sin(hz * t) + bright * (float)Math.Exp(-t * decay) * (Sin(hz * 2.0 * t) + 0.4f * Sin(hz * 3.0 * t))) * env * gain;
        }
    }

    /// <summary>A low, soft drum.</summary>
    static void Thump(float[] d, float at, float gain)
    {
        int from = (int)(at * Rate), count = (int)(Rate * 0.4f);
        double cycles = 0;
        for (int i = 0; i < count; i++)
        {
            float t = i / (float)Rate;
            cycles += (52f + 45f * Math.Exp(-t * 30f)) / Rate;
            d[Wrap(from + i, d.Length)] += Sin(cycles) * (float)Math.Exp(-t * 13f) * Math.Min(1f, t * 200f) * gain;
        }
    }
}
