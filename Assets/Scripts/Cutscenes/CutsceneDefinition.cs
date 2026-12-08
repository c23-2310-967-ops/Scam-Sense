using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>When a cutscene plays. The game scripts ask for a moment; they never name a cutscene.</summary>
public enum CutsceneTrigger
{
    /// <summary>The level has loaded, before its briefing.</summary>
    LevelIntro,
    /// <summary>The player opened the puzzle element named in <see cref="CutsceneDefinition.elementId"/>.</summary>
    Discovery,
    /// <summary>The level's unlock score was reached (already saved), before the results.</summary>
    CaseClosed,
}

/// <summary>
/// One cutscene: when it plays and its list of camera shots. Every asset in Assets/Resources/Cutscenes is picked up
/// automatically, so adding, editing or deleting a cutscene never needs a code change (no asset = the game simply
/// carries on). See Docs/Cutscenes.md.
/// </summary>
[CreateAssetMenu(menuName = "Scam Sense/Cutscene", fileName = "Cutscene")]
public class CutsceneDefinition : ScriptableObject
{
    [Tooltip("Unique and permanent: 'already seen' is saved under this id.")]
    public string id = "";
    public CutsceneTrigger trigger;
    [Tooltip("The level it belongs to, e.g. level_1.")]
    public string levelId = "";
    [Tooltip("Discovery only: the puzzle element (PuzzleNode id) that starts it.")]
    public string elementId = "";
    [Tooltip("Discovery only: seconds in when the furniture opens. Skipping opens it straight away.")]
    [Min(0f)] public float openAt = 0f;
    [Tooltip("Off = plays once per player profile.")]
    public bool playEveryTime;
    [Tooltip("Low background drone under the whole cutscene (0 = none).")]
    [Range(0f, 1f)] public float drone = 0.5f;
    public List<Shot> shots = new List<Shot>();

    public float Duration
    {
        get { float t = 0f; foreach (var s in shots) if (s != null) t += s.duration; return t; }
    }

    [Serializable]
    public class Shot
    {
        public string name = "Shot";
        [Min(0.1f)] public float duration = 5f;

        [Header("Camera (world space)")]
        [Tooltip("Start from what the player sees (ignores From).")]
        public bool fromPlayerView;
        [Tooltip("End on what the player sees, so the film flows into play (ignores To).")]
        public bool toPlayerView;
        public Vector3 from, to;
        public Vector3 fromLookAt, toLookAt;
        [Range(15f, 90f)] public float fromFov = 50f, toFov = 50f;

        [Header("Light: 1 = the room as it is, 0 = dark")]
        [Range(0f, 1.3f)] public float fromLight = 1f;
        [Range(0f, 1.3f)] public float toLight = 1f;
        public Color tint = Color.white;
        [Tooltip("An extra light without shadows (a screen glow). Intensity 0 = none.")]
        public Vector3 glowPosition;
        public Color glowColor = new Color(0.45f, 0.75f, 1f);
        public float glowFrom, glowTo;
        public float glowRange = 3f;

        [Header("Fade from / to black (seconds)")]
        [Min(0f)] public float fadeIn;
        [Min(0f)] public float fadeOut;

        [Header("Caption (one short line)")]
        public string caption = "";
        public float captionAt = 0.6f;

        [Header("The player's character")]
        public bool showActor;
        [Tooltip("Stand the character exactly where the player is (ignores Actor Position / Yaw).")]
        public bool actorAtPlayer;
        [Tooltip("Player origin: 0.83 m above the floor.")]
        public Vector3 actorPosition;
        public float actorYaw;
        [Tooltip("Seconds in when the character lifts a lit phone (negative = never).")]
        public float phoneAt = -1f;

        [Header("Extras")]
        public Feed feed = new Feed();
        public RedString redString = new RedString();
        [Tooltip("In time order.")]
        public List<Sound> sounds = new List<Sound>();
    }

    /// <summary>Lines that pop up one after another on a screen in the room.</summary>
    [Serializable]
    public class Feed
    {
        public Vector3 position, euler;
        [Tooltip("Width and height in metres.")]
        public Vector2 size = new Vector2(1.2f, 0.75f);
        [Min(0.05f)] public float interval = 0.7f;
        public string[] lines = new string[0];
    }

    /// <summary>A red string that draws itself from point to point (on a case board).</summary>
    [Serializable]
    public class RedString
    {
        public Vector3[] points = new Vector3[0];
        public float startAt = 0.4f;
        [Min(0.1f)] public float seconds = 1.5f;
    }

    [Serializable]
    public class Sound
    {
        public float at;
        public CutsceneSounds.Kind kind;
        [Tooltip("Optional recording to use instead of the generated sound.")]
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.7f;
    }
}
