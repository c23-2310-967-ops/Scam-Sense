using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Plays CutsceneDefinition assets. Created on demand, so no scene needs a cutscene object.
///   CutsceneDirector.Play(CutsceneTrigger.LevelIntro, "level_1", then);
/// "then" runs exactly once: at once if there is nothing to play, otherwise after the cutscene ends, is skipped
/// (hold Space) or fails. Everything changed for the film is put back in one place (Restore).
///
/// While playing it holds the InteractionGate (no moving, looking or interacting), films with its own camera, hides
/// the other screen UI and the player's first-person parts, and QuizManager holds back new messages.
/// It runs on scaled time, so the pause menu (Esc) pauses it.
/// </summary>
[DefaultExecutionOrder(200)]   // after everything else that drives lights
public class CutsceneDirector : MonoBehaviour
{
    const int SortingOrder = 90;   // above the game UI, below the pause menu (100) and loading screen (999)
    const float SkipHold = 0.5f, SkipFadeSeconds = 0.25f, BarHeight = 130f, PhoneLift = 0.6f;
    const float ActorHideDistance = 0.75f;   // the character disappears as the camera moves into their head

    static CutsceneDirector current;
    public static bool IsPlaying => current != null && current.film != null;

    // ---------- Starting ----------

    /// <summary>The cutscene for this moment, or null. Seen ones are left out unless they play every time.</summary>
    public static CutsceneDefinition Find(CutsceneTrigger trigger, string levelId, string elementId = null)
    {
        foreach (var d in Resources.LoadAll<CutsceneDefinition>("Cutscenes"))
        {
            if (d.trigger != trigger || d.levelId != levelId || d.shots.Count == 0) continue;
            if (trigger == CutsceneTrigger.Discovery && d.elementId != elementId) continue;
            if (d.playEveryTime || !CutsceneSave.Seen(d.id)) return d;
        }
        return null;
    }

    public static void Play(CutsceneTrigger trigger, string levelId, Action then) => Play(Find(trigger, levelId), null, then);

    /// <param name="open">Opens the furniture at the film's "open at" time (or on skip). Runs exactly once.</param>
    public static void Play(CutsceneDefinition definition, Action open, Action then)
    {
        if (definition == null || definition.shots.Count == 0 || IsPlaying || Camera.main == null || Benchmarking)
        {
            open?.Invoke();
            then?.Invoke();
            return;
        }
        current = new GameObject("CutsceneDirector").AddComponent<CutsceneDirector>();
        current.Begin(definition, open, then);
    }

    /// <summary>The performance benchmark walks the levels by script: no films.</summary>
    static bool Benchmarking => Array.IndexOf(Environment.GetCommandLineArgs(), "-perfprobe") >= 0;

    // ---------- State ----------

    CutsceneDefinition film;
    Action onOpen, onDone;
    int shotIndex, nextSound, feedShown;
    float shotTime, filmTime, skipHeld, skipFade = -1f;
    bool skipArmed, changed, audioPaused;

    Camera view, main;
    int mainMask;
    Transform actor, armUpper, armLower, phone;
    Animator actorAnimator;   // the investigator (null = the old body, posed by its arm bones)
    Light glow;
    LineRenderer redLine;
    RectTransform feedRoot;
    AudioSource sfx, drone;
    float volume = 0.8f;
    CanvasGroup captionGroup;
    TMP_Text caption;
    Image black, skipFill;

    struct LightState { public Light light; public float intensity; public Color color; }
    readonly List<LightState> lights = new List<LightState>();
    readonly List<Canvas> hiddenUi = new List<Canvas>();
    readonly List<Renderer> hiddenPlayer = new List<Renderer>();
    readonly List<Material> made = new List<Material>();
    AtmosphereDirector atmosphere;
    Color sky, equator, ground, flat;
    float ambient, reflections;

    CutsceneDefinition.Shot Shot => film.shots[shotIndex];

    void Begin(CutsceneDefinition definition, Action open, Action then)
    {
        film = definition;
        onOpen = open;
        onDone = then;
        try
        {
            InteractionGate.Acquire(this);
            InteractionGate.PushEscapeHandler(this, () => { if (PauseMenu.Instance != null) PauseMenu.Instance.Pause(); return true; });
            Capture();
            BuildScreen();
            BuildAudio();
            StartShot(0);
            Show();
        }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Remembers the room as it is and hides what must not be in the film.</summary>
    void Capture()
    {
        // Wrong-answer mood lighting puts the room's own lights back when it is switched off.
        atmosphere = FindFirstObjectByType<AtmosphereDirector>();
        if (atmosphere != null) atmosphere.enabled = false;

        main = Camera.main;
        mainMask = main.cullingMask;
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            lights.Add(new LightState { light = l, intensity = l.intensity, color = l.color });
        sky = RenderSettings.ambientSkyColor; equator = RenderSettings.ambientEquatorColor; ground = RenderSettings.ambientGroundColor;
        flat = RenderSettings.ambientLight; ambient = RenderSettings.ambientIntensity; reflections = RenderSettings.reflectionIntensity;
        changed = true;

        // The player's camera stays on (other scripts use Camera.main) but draws nothing.
        view = new GameObject("CutsceneCamera").AddComponent<Camera>();
        view.transform.SetParent(transform, false);
        view.CopyFrom(main);
        view.depth = main.depth + 1f;
        view.nearClipPlane = 0.05f;
        main.cullingMask = 0;

        BuildActor();
        foreach (var r in main.transform.root.GetComponentsInChildren<Renderer>())
            if (r.enabled) { r.enabled = false; hiddenPlayer.Add(r); }
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.enabled && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay && c.sortingOrder < SortingOrder)
            {
                c.enabled = false;
                hiddenUi.Add(c);
            }
    }

    // ---------- Per frame ----------

    void Update()
    {
        if (film == null) return;
        bool paused = PauseMenu.IsPaused;
        UpdateAudio(paused);
        if (paused) return;
        if (!TouchMode.On) Cursor.visible = false;
        if (SceneLoader.Busy) return;   // wait on the first frame until the loading screen has gone

        try
        {
            if (TickSkip()) return;
            shotTime += Time.deltaTime;
            filmTime += Time.deltaTime;
            if (onOpen != null && filmTime >= film.openAt) OpenNow();
            PlayDueSounds();
            if (shotTime < Shot.duration) return;
            if (shotIndex + 1 >= film.shots.Count) { Finish(); return; }
            float over = shotTime - Shot.duration;
            StartShot(shotIndex + 1);
            shotTime = over;
        }
        catch (Exception e) { Fail(e); }
    }

    void LateUpdate()
    {
        if (film == null || PauseMenu.IsPaused) return;
        try { Show(); }
        catch (Exception e) { Fail(e); }
    }

    /// <summary>Hold Space to skip. Returns true while the skip is fading out.</summary>
    bool TickSkip()
    {
        bool held = (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) || (TouchMode.On && TouchMode.PointerHeld);
        if (skipFade >= 0f)
        {
            // Fade to black, then wait for the key to come up so the player doesn't jump the moment they get control.
            skipFade += Time.unscaledDeltaTime;
            if (skipFade >= SkipFadeSeconds && (!held || skipFade > 1.5f)) Finish();
            return true;
        }
        if (!held) skipArmed = true;   // a key held since before the cutscene doesn't count
        skipHeld = held && skipArmed ? skipHeld + Time.unscaledDeltaTime : 0f;
        skipFill.fillAmount = skipHeld / SkipHold;
        if (skipHeld < SkipHold) return false;
        skipFade = 0f;
        return true;
    }

    void StartShot(int index)
    {
        shotIndex = index;
        shotTime = 0f;
        nextSound = feedShown = 0;
        var s = Shot;
        caption.text = string.IsNullOrEmpty(s.caption) ? "" : $"<color={UIKit.HexAccent}><b>CONTROL</b></color>    {s.caption}";

        if (actor != null)
        {
            var player = main.transform.root;
            actor.SetPositionAndRotation(s.actorAtPlayer ? player.position : s.actorPosition,
                                         Quaternion.Euler(0f, s.actorAtPlayer ? player.eulerAngles.y : s.actorYaw, 0f));
            actor.gameObject.SetActive(s.showActor);
        }
        if (feedRoot != null) { Destroy(feedRoot.gameObject); feedRoot = null; }
        if (s.feed.lines.Length > 0) BuildFeed(s.feed);
        if (redLine != null) redLine.enabled = false;
    }

    /// <summary>Puts everything where it belongs at the current time.</summary>
    void Show()
    {
        var s = Shot;
        float ease = Mathf.SmoothStep(0f, 1f, shotTime / Mathf.Max(0.1f, s.duration));

        Vector3 from = s.fromPlayerView ? main.transform.position : s.from;
        Vector3 to = s.toPlayerView ? main.transform.position : s.to;
        Quaternion fromRot = s.fromPlayerView ? main.transform.rotation : Look(s.fromLookAt - s.from);
        Quaternion toRot = s.toPlayerView ? main.transform.rotation : Look(s.toLookAt - s.to);
        view.transform.SetPositionAndRotation(Vector3.Lerp(from, to, ease), Quaternion.Slerp(fromRot, toRot, ease));
        view.fieldOfView = Mathf.Lerp(s.fromPlayerView ? main.fieldOfView : s.fromFov, s.toPlayerView ? main.fieldOfView : s.toFov, ease);

        float level = Mathf.Lerp(s.fromLight, s.toLight, ease);
        Color tint = Color.Lerp(Color.white, s.tint, Mathf.Clamp01(1.2f - level));   // a bright room keeps its own colours
        foreach (var l in lights)
            if (l.light != null) { l.light.intensity = l.intensity * level; l.light.color = l.color * tint; }
        SetAmbient(level, tint);
        glow.transform.position = s.glowPosition;
        glow.color = s.glowColor;
        glow.range = s.glowRange;
        glow.intensity = Mathf.Lerp(s.glowFrom, s.glowTo, ease);
        glow.enabled = glow.intensity > 0.001f;

        if (actor != null && s.showActor)
        {
            Vector3 head = actor.position + Vector3.up * 0.55f;
            actor.gameObject.SetActive((view.transform.position - head).sqrMagnitude > ActorHideDistance * ActorHideDistance);
            float lift = s.phoneAt < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (shotTime - s.phoneAt) / PhoneLift);
            if (actorAnimator != null && actorAnimator.isActiveAndEnabled) actorAnimator.SetBool("Phone", lift > 0f);
            if (armUpper != null) armUpper.localRotation = Quaternion.Euler(-25f * lift, 0f, -4f);
            if (armLower != null) armLower.localRotation = Quaternion.Euler(-6f - 80f * lift, 0f, 0f);
            if (phone != null) phone.gameObject.SetActive(lift > 0.05f);
        }

        if (feedRoot != null)
            for (; feedShown < feedRoot.childCount && shotTime >= feedShown * s.feed.interval; feedShown++)
                feedRoot.GetChild(feedShown).gameObject.SetActive(true);
        ShowString(s.redString);

        float shade = 0f;
        if (s.fadeIn > 0f) shade = Mathf.Max(shade, 1f - shotTime / s.fadeIn);
        if (s.fadeOut > 0f) shade = Mathf.Max(shade, 1f - (s.duration - shotTime) / s.fadeOut);
        if (skipFade >= 0f) shade = Mathf.Max(shade, skipFade / SkipFadeSeconds);
        black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(shade));
        captionGroup.alpha = Mathf.Min(Mathf.Clamp01((shotTime - s.captionAt) / 0.4f), Mathf.Clamp01((s.duration - shotTime) / 0.3f));
    }

    static Quaternion Look(Vector3 direction) => direction.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(direction) : Quaternion.identity;

    void SetAmbient(float level, Color tint)
    {
        RenderSettings.ambientSkyColor = sky * tint * level;
        RenderSettings.ambientEquatorColor = equator * tint * level;
        RenderSettings.ambientGroundColor = ground * tint * level;
        RenderSettings.ambientLight = flat * tint * level;
        RenderSettings.ambientIntensity = ambient * level;
        RenderSettings.reflectionIntensity = Mathf.Clamp01(reflections * level);
    }

    // ---------- Ending ----------

    void OpenNow()
    {
        var open = onOpen;
        onOpen = null;
        open?.Invoke();
    }

    void Fail(Exception e)
    {
        Debug.LogException(e, this);
        Finish();
    }

    /// <summary>The one way out (end, skip or error): put the room back, hand over control, then let the game carry on.</summary>
    void Finish()
    {
        if (film == null) return;
        CutsceneSave.MarkSeen(film.id);
        Restore();
        gameObject.SetActive(false);   // everything built for the film is a child of this object
        Destroy(gameObject);
        var then = onDone;
        onDone = null;
        try { OpenNow(); }
        catch (Exception e) { Debug.LogException(e); }
        then?.Invoke();
    }

    /// <summary>Also runs if the scene is left mid-film (then the film isn't marked as seen).</summary>
    void Restore()
    {
        film = null;
        if (current == this) current = null;
        if (changed)
        {
            foreach (var l in lights)
                if (l.light != null) { l.light.intensity = l.intensity; l.light.color = l.color; }
            RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = ground;
            RenderSettings.ambientLight = flat; RenderSettings.ambientIntensity = ambient; RenderSettings.reflectionIntensity = reflections;
            if (main != null) main.cullingMask = mainMask;
        }
        foreach (var r in hiddenPlayer) if (r != null) r.enabled = true;
        foreach (var c in hiddenUi) if (c != null) c.enabled = true;
        if (atmosphere != null) atmosphere.enabled = true;
        if (actor != null) Destroy(actor.gameObject);
        foreach (var m in made) Destroy(m);
        InteractionGate.RemoveEscapeHandler(this);
        InteractionGate.Release(this);
        if (InteractionGate.UIOpen) MouseLook.SetCursorLocked(false);   // another panel (briefing, results) is waiting
    }

    void OnDestroy()
    {
        if (film != null) Restore();
    }

    // ---------- Building ----------

    void BuildScreen()
    {
        var root = UIKit.CreateCanvas(transform, "Cutscene Canvas", SortingOrder);
        var shade = UIKit.Rect("Black", root);
        UIKit.Stretch(shade);
        black = UIKit.AddImage(shade, Color.black);

        foreach (float edge in new[] { 0f, 1f })
        {
            var bar = UIKit.Rect(edge > 0f ? "TopBar" : "BottomBar", root);
            bar.anchorMin = new Vector2(0f, edge); bar.anchorMax = new Vector2(1f, edge); bar.pivot = new Vector2(0.5f, edge);
            bar.sizeDelta = new Vector2(0f, BarHeight);
            bar.anchoredPosition = Vector2.zero;
            UIKit.AddImage(bar, Color.black);
        }

        caption = UIKit.Text(root, "Caption", "", 34, UIKit.TextPrimary, TextAlignmentOptions.Center);
        var c = caption.rectTransform;
        c.anchorMin = Vector2.zero; c.anchorMax = new Vector2(1f, 0f); c.pivot = new Vector2(0.5f, 0f);
        c.anchoredPosition = new Vector2(0f, 18f);
        c.sizeDelta = new Vector2(-80f, BarHeight - 36f);
        captionGroup = caption.gameObject.AddComponent<CanvasGroup>();

        // The skip hint sits in the top bar, away from the captions.
        var skip = UIKit.Text(root, "Skip", TouchMode.Pick($"Hold {UIKit.Key("Space")} to skip", "Hold the screen to skip"), 24, UIKit.TextSecondary, TextAlignmentOptions.Right);
        UIKit.Place(skip.rectTransform, Vector2.one, Vector2.one, new Vector2(-48f, -44f), new Vector2(420f, 36f));
        var fill = UIKit.Rect("SkipFill", root);
        UIKit.Place(fill, Vector2.one, Vector2.one, new Vector2(-48f, -88f), new Vector2(230f, 4f));
        skipFill = UIKit.AddImage(fill, UIKit.Accent, UIKit.SweepSprite);   // a filled image needs a sprite
        skipFill.type = Image.Type.Filled;
        skipFill.fillMethod = Image.FillMethod.Horizontal;
        skipFill.fillAmount = 0f;

        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.type = LightType.Point;
        glow.shadows = LightShadows.None;
    }

    /// <summary>A full copy of the player's character (the player's own body is mostly shadow-only).</summary>
    void BuildActor()
    {
        var avatar = main.transform.root.GetComponentInChildren<PlayerAvatar>(true);
        if (avatar != null) { BuildInvestigator(avatar); return; }
        var body = main.transform.root.GetComponentInChildren<PlayerBody>(true);
        if (body == null) return;
        var copy = Instantiate(body.gameObject);
        copy.name = "CutsceneActor";
        copy.GetComponent<PlayerBody>().enabled = false;
        actor = copy.transform;
        foreach (var t in copy.GetComponentsInChildren<Transform>(true))
        {
            // Stand straight, whatever the player was doing.
            if (t.name == "Visual") t.localPosition = new Vector3(t.localPosition.x, 0f, t.localPosition.z);
            else if (t.name.StartsWith("Leg_") || t.name.StartsWith("Knee_")) t.localRotation = Quaternion.identity;
            else if (t.name == "Shoulder_L") t.localRotation = Quaternion.Euler(0f, 0f, 4f);
            else if (t.name == "Elbow_L") t.localRotation = Quaternion.Euler(-6f, 0f, 0f);
            else if (t.name == "Shoulder_R") armUpper = t;
            else if (t.name == "Elbow_R") armLower = t;
        }
        foreach (var r in copy.GetComponentsInChildren<Renderer>(true))
        {
            r.enabled = true;
            r.shadowCastingMode = ShadowCastingMode.On;
        }
        if (armLower == null) return;
        MakePhone();
        phone.SetParent(armLower, false);
        phone.localPosition = new Vector3(0f, -0.36f, 0.05f);
    }

    void BuildInvestigator(PlayerAvatar avatar)
    {
        actor = new GameObject("CutsceneActor").transform;
        var copy = Instantiate(avatar, actor);
        copy.transform.SetLocalPositionAndRotation(new Vector3(0f, avatar.transform.localPosition.y, 0f), Quaternion.identity);
        copy.SetThirdPerson(true);
        actorAnimator = copy.Animator;
        actorAnimator.Rebind();   // stand, whatever the player was doing
        actorAnimator.keepAnimatorStateOnDisable = true;
        MakePhone();
        var hand = actorAnimator.GetBoneTransform(HumanBodyBones.LeftHand);   // its Y runs along the fingers, Z out of the back of the hand
        phone.SetPositionAndRotation(hand.position + hand.up * 0.1f - hand.forward * 0.035f, hand.rotation);
        phone.SetParent(hand, true);
    }

    void MakePhone()
    {
        phone = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
        phone.name = "Phone";
        Destroy(phone.GetComponent<Collider>());
        phone.localScale = new Vector3(0.075f, 0.15f, 0.012f);
        phone.GetComponent<Renderer>().sharedMaterial = Unlit(new Color(0.7f, 0.9f, 1f));
        phone.gameObject.SetActive(false);
    }

    Material Unlit(Color color)
    {
        var m = new Material(Shader.Find("Sprites/Default")) { color = color };
        made.Add(m);
        return m;
    }

    void BuildFeed(CutsceneDefinition.Feed feed)
    {
        const float unitsPerMetre = 800f;
        var go = new GameObject("Feed", typeof(RectTransform), typeof(Canvas));
        go.transform.SetParent(transform, false);
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        feedRoot = (RectTransform)go.transform;
        feedRoot.sizeDelta = feed.size * unitsPerMetre;
        feedRoot.localScale = Vector3.one / unitsPerMetre;
        feedRoot.SetPositionAndRotation(feed.position, Quaternion.Euler(feed.euler));

        var back = UIKit.Rect("Back", feedRoot);
        UIKit.Stretch(back);
        UIKit.AddImage(back, new Color(0.02f, 0.04f, 0.08f, 1f));
        float row = feedRoot.sizeDelta.y / feed.lines.Length;
        for (int i = 0; i < feed.lines.Length; i++)
        {
            var line = UIKit.Rect("Line", feedRoot);
            line.anchorMin = new Vector2(0f, 1f); line.anchorMax = Vector2.one; line.pivot = new Vector2(0.5f, 1f);
            line.anchoredPosition = new Vector2(0f, -row * (i + 0.08f));
            line.sizeDelta = new Vector2(-40f, row * 0.84f);
            UIKit.AddImage(line, UIKit.PanelRaised);
            var text = UIKit.Text(line, "Text", feed.lines[i], row * 0.42f, i % 2 == 0 ? UIKit.TextPrimary : UIKit.Warning,
                                  TextAlignmentOptions.MidlineLeft, bold: true);
            UIKit.Stretch(text.rectTransform);
            text.margin = new Vector4(28f, 0f, 10f, 0f);
            line.gameObject.SetActive(false);   // Show() turns them on one by one (child 0 is the background)
        }
    }

    void ShowString(CutsceneDefinition.RedString s)
    {
        if (s.points.Length < 2 || shotTime < s.startAt) return;
        if (redLine == null)
        {
            redLine = new GameObject("RedString").AddComponent<LineRenderer>();
            redLine.transform.SetParent(transform, false);
            redLine.sharedMaterial = Unlit(Color.white);
            redLine.startColor = redLine.endColor = new Color(0.9f, 0.16f, 0.14f);
            redLine.widthMultiplier = 0.007f;
            redLine.numCornerVertices = 2;
            redLine.shadowCastingMode = ShadowCastingMode.Off;
        }
        redLine.enabled = true;
        float along = Mathf.Clamp01((shotTime - s.startAt) / s.seconds) * (s.points.Length - 1);
        int full = Mathf.Min((int)along, s.points.Length - 2);
        redLine.positionCount = full + 2;
        for (int i = 0; i <= full; i++) redLine.SetPosition(i, s.points[i]);
        redLine.SetPosition(full + 1, Vector3.Lerp(s.points[full], s.points[full + 1], along - full));
    }

    // ---------- Sound ----------

    void BuildAudio()
    {
        var level = FindFirstObjectByType<LevelAudio>();
        if (level != null) volume = level.SfxVolume;
        AudioSource Source()
        {
            var a = gameObject.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 0f;
            if (level != null) a.outputAudioMixerGroup = level.SfxGroup;
            return a;
        }
        sfx = Source();
        drone = Source();
        drone.clip = CutsceneSounds.Clip(CutsceneSounds.Kind.Drone);
        drone.loop = true;
        drone.volume = 0f;
        if (film.drone > 0f) drone.Play();
    }

    void UpdateAudio(bool paused)
    {
        if (sfx == null) return;
        float edge = skipFade >= 0f ? 1f - skipFade / SkipFadeSeconds : Mathf.Min(filmTime, film.Duration - filmTime) / 1.5f;
        drone.volume = film.drone * volume * Mathf.Clamp01(edge);
        if (paused == audioPaused) return;
        audioPaused = paused;
        foreach (var a in new[] { sfx, drone })
            if (paused) a.Pause(); else a.UnPause();
    }

    void PlayDueSounds()
    {
        var sounds = Shot.sounds;
        for (; nextSound < sounds.Count && sounds[nextSound].at <= shotTime; nextSound++)
        {
            var s = sounds[nextSound];
            sfx.PlayOneShot(s.clip != null ? s.clip : CutsceneSounds.Clip(s.kind), s.volume * volume);
        }
    }
}
