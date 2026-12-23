using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Level sound effects. Assign your own clips in the Inspector; any empty slot uses a
/// small generated sound so the level works without extra audio assets.
/// </summary>
public class LevelAudio : MonoBehaviour
{
    [Header("Routing")]
    [Tooltip("SFX group of MainMixer: notifications, answers, clicks (Settings > Sound effects).")]
    [SerializeField] private AudioMixerGroup sfxGroup;
    [Tooltip("Music group of MainMixer: background music / ambience loop (Settings > Music).")]
    [SerializeField] private AudioMixerGroup musicGroup;

    [Header("Clips (optional - generated if empty)")]
    [SerializeField] private AudioClip smsNotification;
    [SerializeField] private AudioClip emailNotification;
    [SerializeField] private AudioClip correctAnswer;
    [SerializeField] private AudioClip wrongAnswer;
    [SerializeField] private AudioClip uiClick;
    [SerializeField] private AudioClip starReveal;
    [SerializeField] private AudioClip levelComplete;
    [SerializeField] private AudioClip roomUnlocked;
    [Tooltip("Short, soft alert under a wrong answer's investigation warning.")]
    [SerializeField] private AudioClip investigationWarning;

    [Tooltip("Played when a question arrives as a phone call.")]
    [SerializeField] private AudioClip ringtone;

    [Header("Background (Music group)")]
    [Tooltip("Generated background, music and footsteps that suit this room.")]
    [SerializeField] private RoomSoundStyle roomStyle = RoomSoundStyle.Home;
    [Tooltip("Optional quiet music loop. If empty and Generate Ambience is on, slow chords are generated.")]
    [SerializeField] private AudioClip musicLoop;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.18f;
    [Tooltip("Optional room-tone loop. If empty and Generate Ambience is on, one is generated for the room style.")]
    [SerializeField] private AudioClip ambienceLoop;
    [SerializeField] private bool generateAmbience = true;
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.06f;
    [SerializeField, Range(0f, 1f)] private float sfxVolume = 0.8f;

    private AudioSource sfx;
    private AudioSource ring, music, ambience;

    /// <summary>The SFX mixer group (room sounds such as furniture use it so Settings > Sound effects applies).</summary>
    public AudioMixerGroup SfxGroup => sfxGroup;
    public float SfxVolume => sfxVolume;

    void Awake()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;
        sfx.spatialBlend = 0f;
        sfx.outputAudioMixerGroup = sfxGroup;

        if (smsNotification == null) smsNotification = Chime("SMS", new[] { 1318.5f, 1760f }, 0.09f);
        if (emailNotification == null) emailNotification = Chime("Email", new[] { 880f, 1174.7f, 1568f }, 0.08f);
        if (correctAnswer == null) correctAnswer = Chime("Correct", new[] { 659.3f, 987.8f }, 0.11f);
        if (wrongAnswer == null) wrongAnswer = Chime("Wrong", new[] { 392f, 311.1f }, 0.14f);
        if (uiClick == null) uiClick = Chime("Click", new[] { 1200f }, 0.03f);
        if (starReveal == null) starReveal = Chime("Star", new[] { 1567.9f }, 0.12f);
        if (levelComplete == null) levelComplete = Chime("Complete", new[] { 523.3f, 659.3f, 784f }, 0.12f);           // calm C major arpeggio
        if (roomUnlocked == null) roomUnlocked = Chime("Unlocked", new[] { 784f, 987.8f, 1174.7f, 1568f }, 0.09f);   // brighter, rising
        if (investigationWarning == null) investigationWarning = Chime("Warning", new[] { 622.3f, 466.2f, 622.3f, 466.2f }, 0.07f);   // quiet two-tone alert

        if (ringtone == null) ringtone = RoomSounds.ToClip("Ringtone", RoomSounds.Ringtone());
        ring = gameObject.AddComponent<AudioSource>();
        ring.playOnAwake = false;
        ring.spatialBlend = 0f;
        ring.outputAudioMixerGroup = sfxGroup;
        ring.clip = ringtone;
    }

    async void Start()
    {
        var player = FindFirstObjectByType<PlayerMotor>();
        if (player != null && player.GetComponent<Footsteps>() == null) player.gameObject.AddComponent<Footsteps>().Init(roomStyle, sfxGroup);

        // The long loops take a moment to work out: do it off the main thread so the room doesn't hitch.
        float[] tone = null, chords = null;
        bool makeTone = ambienceLoop == null && generateAmbience, makeMusic = musicLoop == null && generateAmbience;
        var style = roomStyle;
        if (makeTone || makeMusic)
            await Task.Run(() =>
            {
                if (makeTone) tone = RoomSounds.Background(style);
                if (makeMusic) chords = RoomSounds.Music(style);
            });
        if (this == null) return;   // the room was left meanwhile
        if (tone != null) ambienceLoop = RoomSounds.ToClip("RoomTone", tone);
        if (chords != null) musicLoop = RoomSounds.ToClip("RoomMusic", chords);
        ambience = Loop(ambienceLoop);
        music = Loop(musicLoop);
    }

    /// <summary>Starts silent; Update fades it in.</summary>
    AudioSource Loop(AudioClip clip)
    {
        if (clip == null) return null;
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.volume = 0f;
        s.spatialBlend = 0f;
        s.outputAudioMixerGroup = musicGroup != null ? musicGroup : sfxGroup;
        s.Play();
        return s;
    }

    /// <summary>Music and room tone step back while the wrong-answer event plays, then return slowly.</summary>
    public bool Hushed { get; set; }

    void Update()
    {
        float level = CutsceneDirector.IsPlaying ? 0f : Hushed ? 0.22f : 1f;   // cutscenes have their own sound
        Fade(ambience, ambienceVolume, level);
        Fade(music, musicVolume, level);
    }

    static void Fade(AudioSource s, float volume, float level)
    {
        if (s == null) return;
        float seconds = s.volume <= volume * level ? 3f : level > 0f ? 0.25f : 0.6f;
        s.volume = Mathf.MoveTowards(s.volume, volume * level, volume * Time.unscaledDeltaTime / seconds);
    }

    /// <summary>A phone call: rings until it is answered or the tone ends.</summary>
    public void PlayRing()
    {
        ring.volume = sfxVolume * 0.7f;
        ring.Play();
    }

    public void StopRing() => ring.Stop();

    public void PlayNotification(MessageChannel channel) =>
        Play(MessageChannels.OnPhone(channel) ? smsNotification : emailNotification);
    public void PlayAnswer(bool correct) => Play(correct ? correctAnswer : wrongAnswer);
    public void PlayClick() => Play(uiClick);
    public void PlayStar() => Play(starReveal);
    public void PlayLevelComplete() => Play(levelComplete);
    public void PlayRoomUnlocked() => Play(roomUnlocked);
    public void PlayWarning() => Play(investigationWarning, 0.6f);

    void Play(AudioClip clip, float volumeScale = 1f)
    {
        if (sfx != null && clip != null) sfx.PlayOneShot(clip, sfxVolume * volumeScale);
    }

    // ---------- Generated sounds ----------

    /// <summary>A short sequence of soft sine "pings" (one per frequency).</summary>
    static AudioClip Chime(string name, float[] freqs, float noteLength)
    {
        const int rate = 44100;
        int noteSamples = Mathf.RoundToInt(noteLength * rate);
        int tail = Mathf.RoundToInt(0.25f * rate);
        int total = noteSamples * freqs.Length + tail;
        var data = new float[total];

        for (int n = 0; n < freqs.Length; n++)
        {
            int start = n * noteSamples;
            int len = noteSamples + tail;
            for (int i = 0; i < len && start + i < total; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Min(1f, i / 200f) * Mathf.Exp(-t * 9f);
                float v = Mathf.Sin(2f * Mathf.PI * freqs[n] * t) + 0.3f * Mathf.Sin(4f * Mathf.PI * freqs[n] * t);
                data[start + i] += v * env * 0.35f;
            }
        }

        var clip = AudioClip.Create("Generated_" + name, total, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

}
