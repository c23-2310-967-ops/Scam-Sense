using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// The player's footsteps: one for every stride walked on the ground, never the same one twice in a row.
/// LevelAudio adds it to the player, so no scene setup is needed. Follows Settings > Sound effects.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class Footsteps : MonoBehaviour
{
    [Tooltip("Metres walked per step.")]
    [SerializeField] private float stride = 2.1f;
    [SerializeField, Range(0f, 1f)] private float volume = 0.28f;

    CharacterController controller;
    AudioSource source;
    AudioClip[] clips;
    float walked;
    int last = -1;

    /// <summary>Steps played so far (tests and tools).</summary>
    public int Count { get; private set; }

    public void Init(RoomSoundStyle style, AudioMixerGroup group)
    {
        controller = GetComponent<CharacterController>();
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.outputAudioMixerGroup = group;
        clips = new AudioClip[RoomSounds.StepVariants];
        for (int i = 0; i < clips.Length; i++) clips[i] = RoomSounds.ToClip("Step" + i, RoomSounds.Footstep(style, i));
    }

    void Update()
    {
        if (clips == null || Time.timeScale == 0f || !controller.enabled || !controller.isGrounded) return;
        Vector3 v = controller.velocity;
        v.y = 0f;
        if (v.magnitude < 0.5f) { walked = stride * 0.6f; return; }   // the first step comes soon after setting off
        walked += v.magnitude * Time.deltaTime;
        if (walked < stride) return;
        walked = 0f;
        int pick = Random.Range(0, clips.Length - 1);
        if (pick >= last && last >= 0) pick++;
        last = pick;
        source.pitch = Random.Range(0.94f, 1.06f);
        source.PlayOneShot(clips[pick], volume * Random.Range(0.85f, 1f));
        Count++;
    }
}
