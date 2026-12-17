using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Puts an existing ComputerTerminal behind a password or PIN from the room's puzzles. Add it, together with a
/// PuzzleNode whose element is the computer's lock (kind Device, Code or Password lock), to the terminal object.
/// While the element is not opened, the monitor shows a lock screen, looking at the computer shows
/// "[E] Unlock computer" and E opens the keypad / password panel instead of the computer. When it is solved the
/// screen starts up (a short boot with a progress bar and a soft hum, then the desktop fades in) and the computer
/// works exactly as before. Runs before ComputerTerminal (-90) and after QuizManager (-100), and consumes the E press
/// when it handles it.
///
/// Rule for room content (checked by the room tests): every email / web page this computer serves must be gated
/// behind its unlock, so a message can never be waiting on a computer the player can't open yet.
/// </summary>
[DefaultExecutionOrder(-95)]
[RequireComponent(typeof(PuzzleNode))]
public class ComputerLock : MonoBehaviour, IHighlightable
{
    [SerializeField] private Key useKey = Key.E;
    [SerializeField] private float interactDistance = 2.5f;
    [Tooltip("Seconds of the start-up sequence after unlocking.")]
    [SerializeField] private float bootSeconds = 1.4f;

    PuzzleNode node;
    ComputerTerminal terminal;
    Camera cam;
    Transform player;
    RectTransform lockScreen;
    CanvasGroup lockGroup;
    TMP_Text lockTitle, lockSub;
    Image bar;
    bool wasLocked, booting;
    QuizManager quiz;

    public string ElementId => Node != null ? Node.nodeId : "";
    PuzzleNode Node => node != null ? node : (node = GetComponent<PuzzleNode>());

    /// <summary>True while the room's puzzles keep this computer locked (or it is still starting up).</summary>
    public bool IsLocked
    {
        get
        {
            var d = PuzzleDirector.Current;
            return (d != null && Node != null && Node.Element != null && !d.State.IsOpened(Node.nodeId)) || booting;
        }
    }

    public Transform HighlightRoot => terminal != null ? terminal.HighlightRoot : transform;

    void Awake()
    {
        terminal = GetComponent<ComputerTerminal>();
        if (terminal == null) terminal = GetComponentInParent<ComputerTerminal>();
    }

    void Start()
    {
        wasLocked = IsLocked;
        if (wasLocked) BuildLockScreen();
    }

    void Update()
    {
        // The computer fills its screen after this script starts (and may add panels later): keep the lock screen on top.
        if (lockScreen != null && lockScreen.GetSiblingIndex() != lockScreen.parent.childCount - 1) lockScreen.SetAsLastSibling();

        // Just solved: play the start-up on the monitor (the computer stays unusable until it finishes).
        var dir = PuzzleDirector.Current;
        bool puzzleLocked = dir != null && Node.Element != null && !dir.State.IsOpened(Node.nodeId);
        if (wasLocked && !puzzleLocked && !booting)
        {
            wasLocked = false;
            if (lockScreen != null && isActiveAndEnabled) StartCoroutine(Boot());
        }

        if (!IsLocked) { UpdateHostedTask(dir); return; }
        if (InteractionGate.UIOpen || PauseMenu.IsPaused) { InteractionPrompt.Clear(this); return; }
        if (cam == null) { cam = Camera.main; if (cam != null) player = cam.transform.root; }
        if (cam == null) return;

        bool looked = LookRaycast.TryGetFirstHit(cam, player, interactDistance, out RaycastHit hit) && hit.transform.IsChildOf(transform);
        if (!looked) { InteractionPrompt.Clear(this); return; }
        var kb = Keyboard.current;
        bool pressed = kb != null && kb[useKey].wasPressedThisFrame && !InteractionGate.InteractBlocked;
        if (booting)
        {
            InteractionPrompt.Set(this, "", "Starting up...", priority: 5);
            if (pressed) InteractionGate.ConsumeInteract();   // wait for the desktop
            return;
        }

        InteractionPrompt.Set(this, InteractionPrompt.KeyName(useKey), "Unlock computer", priority: 5, secondary: dir.SecondaryFor(Node));
        if (pressed)
        {
            InteractionGate.ConsumeInteract();   // the computer itself ignores this press
            dir.Use(Node);
        }
    }


    /// <summary>
    /// Unlocked: a step that happens on this computer (2026-12-17, e.g. checking Dana's sign-in log) runs on E before
    /// the desktop opens - unless a message is waiting on this computer, which always comes first.
    /// </summary>
    void UpdateHostedTask(PuzzleDirector dir)
    {
        if (dir == null || InteractionGate.UIOpen || PauseMenu.IsPaused || !dir.HostedTask(Node.nodeId, out var task)) { InteractionPrompt.Clear(this); return; }
        if (quiz == null) quiz = FindFirstObjectByType<QuizManager>();
        var pending = quiz != null ? quiz.PendingMessage : null;
        if (pending != null && terminal != null && terminal.Serves(pending) && quiz.OpensOnComputer(pending)) { InteractionPrompt.Clear(this); return; }
        if (quiz != null && quiz.OpenMessage != null) { InteractionPrompt.Clear(this); return; }
        if (cam == null) { cam = Camera.main; if (cam != null) player = cam.transform.root; }
        if (cam == null) return;
        bool looked = LookRaycast.TryGetFirstHit(cam, player, interactDistance, out RaycastHit hit) && hit.transform.IsChildOf(transform);
        if (!looked) { InteractionPrompt.Clear(this); return; }
        string label = !string.IsNullOrEmpty(task.prompt) ? task.prompt : $"Check {task.displayName}";
        InteractionPrompt.Set(this, InteractionPrompt.KeyName(useKey), label, priority: 5, secondary: "Then the desktop opens as usual");
        var kb = Keyboard.current;
        if (kb != null && kb[useKey].wasPressedThisFrame && !InteractionGate.InteractBlocked)
        {
            InteractionGate.ConsumeInteract();   // the computer itself ignores this press
            dir.UseHosted(Node, task);
        }
    }
    void OnDisable() => InteractionPrompt.Clear(this);

    // ---------- Lock screen and start-up ----------

    void BuildLockScreen()
    {
        var canvas = terminal != null ? terminal.ScreenCanvas : null;
        if (canvas == null) return;
        lockScreen = UIKit.Rect("LockScreen", canvas.transform);
        UIKit.Stretch(lockScreen);
        lockScreen.SetAsLastSibling();
        UIKit.AddImage(lockScreen, new Color(0.04f, 0.07f, 0.12f, 1f));
        lockGroup = lockScreen.gameObject.AddComponent<CanvasGroup>();
        lockGroup.blocksRaycasts = true;

        lockTitle = UIKit.Text(lockScreen, "Title", "LOCKED", 40, UIKit.TextPrimary, TextAlignmentOptions.Center, bold: true);
        lockTitle.rectTransform.anchorMin = new Vector2(0.1f, 0.5f); lockTitle.rectTransform.anchorMax = new Vector2(0.9f, 0.72f);
        lockTitle.rectTransform.offsetMin = lockTitle.rectTransform.offsetMax = Vector2.zero;
        lockTitle.enableAutoSizing = true; lockTitle.fontSizeMin = 8; lockTitle.fontSizeMax = 60;
        lockSub = UIKit.Text(lockScreen, "Sub", "Sign in to continue", 24, UIKit.TextSecondary, TextAlignmentOptions.Center);
        lockSub.rectTransform.anchorMin = new Vector2(0.1f, 0.34f); lockSub.rectTransform.anchorMax = new Vector2(0.9f, 0.48f);
        lockSub.rectTransform.offsetMin = lockSub.rectTransform.offsetMax = Vector2.zero;
        lockSub.enableAutoSizing = true; lockSub.fontSizeMin = 6; lockSub.fontSizeMax = 30;

        var track = UIKit.Rect("BarTrack", lockScreen);
        track.anchorMin = new Vector2(0.25f, 0.24f); track.anchorMax = new Vector2(0.75f, 0.27f);
        track.offsetMin = track.offsetMax = Vector2.zero;
        UIKit.AddImage(track, new Color(1f, 1f, 1f, 0.12f));
        var fill = UIKit.Rect("BarFill", track);
        UIKit.Stretch(fill);
        bar = UIKit.AddImage(fill, UIKit.Accent);
        bar.type = Image.Type.Filled;
        bar.fillMethod = Image.FillMethod.Horizontal;
        bar.fillAmount = 0f;
        track.gameObject.SetActive(false);
    }

    IEnumerator Boot()
    {
        booting = true;
        FurnitureSounds.Play(FurnitureSounds.Kind.PowerOn, HighlightRoot.position, 0.7f);
        lockTitle.text = "Starting up";
        lockSub.text = "Signing in...";
        var track = bar.transform.parent.gameObject;
        track.SetActive(true);
        for (float t = 0f; t < 1f; t += Time.deltaTime / Mathf.Max(0.3f, bootSeconds))
        {
            bar.fillAmount = Mathf.SmoothStep(0f, 1f, t);
            lockTitle.alpha = 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(t * 6f));
            yield return null;
        }
        bar.fillAmount = 1f;
        lockTitle.text = "Welcome";
        lockTitle.alpha = 1f;
        yield return new WaitForSeconds(0.25f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            lockGroup.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
            yield return null;
        }
        Destroy(lockScreen.gameObject);
        lockScreen = null;
        booting = false;
    }
}
