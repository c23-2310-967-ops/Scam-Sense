using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Gentle help for a player who is stuck on the room's current investigation goal (PuzzleObjective). The timer runs
/// only while the player is free to move (not while reading a message or a panel) and restarts on any progress.
///   tier 1 (subtle):   a soft glint of light on the next thing to look at, no text;
///   tier 2 (nudge):    a tip with the element's nudge hint and "press H for a clue";
///   tier 3 (explicit): H shows the explicit hint (counted as a puzzle hint, never costs points);
///   skip:              if the room allows it, after a while H again skips that one step (its rewards are given).
/// Timings come from the room's RoomPuzzleSet (hints). Added by PuzzleDirector.
/// </summary>
public class PuzzleHintDirector : MonoBehaviour
{
    [SerializeField] private Key hintKey = Key.H;

    PuzzleDirector director;
    LevelHUD hud;
    string objectiveId;
    float idle, sinceExplicit;
    int tier;
    bool skipOffered;

    public int Tier => tier;

    public void Bind(PuzzleDirector d)
    {
        if (director != null) director.Progressed -= ResetTimer;
        director = d;
        if (director != null) director.Progressed += ResetTimer;
        ResetTimer();
    }

    void OnDestroy()
    {
        if (director != null) director.Progressed -= ResetTimer;
    }

    void ResetTimer()
    {
        idle = 0f;
        tier = 0;
        sinceExplicit = 0f;
        skipOffered = false;
    }

    void Update()
    {
        if (director == null || director.Set == null || director.Engine == null) return;
        var o = director.Engine.CurrentObjective();
        if (o == null) return;
        if (o.id != objectiveId) { objectiveId = o.id; ResetTimer(); }
        if (InteractionGate.UIOpen || PauseMenu.IsPaused) return;

        var tuning = director.Set.hints ?? new PuzzleHintTuning();
        idle += Time.deltaTime;
        if (tier >= 3) sinceExplicit += Time.deltaTime;

        var focus = director.Engine.NextFocus(o);
        if (tier < 1 && idle >= tuning.subtleSeconds) { tier = 1; Glint(focus); }
        if (tier < 2 && idle >= tuning.nudgeSeconds)
        {
            tier = 2;
            string nudge = HintText(focus, 1);
            Tip($"{(string.IsNullOrEmpty(nudge) ? director.Engine.Text(o.text) : nudge)}   Press {UIKit.Key("H")} for a clue.", 9f);
            Glint(focus);
        }
        if (tier >= 3 && tuning.allowSkip && !skipOffered && sinceExplicit >= tuning.skipAfterSeconds && focus != null && !focus.noSkip)
        {
            skipOffered = true;
            Tip($"Still stuck? Press {UIKit.Key("H")} again to skip this step.", 9f);
        }

        var kb = Keyboard.current;
        if (kb == null || !kb[hintKey].wasPressedThisFrame) return;
        if (skipOffered && focus != null && !focus.noSkip)
        {
            director.SkipStep(focus.id);
            return;
        }
        if (tier < 3)
        {
            tier = 3;
            sinceExplicit = 0f;
            director.State.CountHint();   // Changed -> saved; Progressed is not raised, so the timer keeps running
            string text = HintText(focus, 2);
            if (string.IsNullOrEmpty(text)) text = HintText(focus, 1);
            if (string.IsNullOrEmpty(text)) text = director.Engine.Text(o.text);
            Tip(text, 10f);
            Glint(focus);
        }
        else Tip(HintText(focus, 2) ?? director.Engine.Text(o.text), 10f);   // show the clue again
    }

    string HintText(PuzzleElement e, int i) =>
        e != null && e.hints != null && i < e.hints.Length && !string.IsNullOrEmpty(e.hints[i]) ? director.Engine.Text(e.hints[i]) : null;

    void Tip(string text, float seconds)
    {
        if (string.IsNullOrEmpty(text)) return;
        if (hud == null) hud = FindFirstObjectByType<LevelHUD>();
        if (hud != null) hud.ShowTip(text, seconds);
        else PuzzleToast.Show(text, seconds);
    }

    /// <summary>A short, soft pulse of light at the element's furniture.</summary>
    void Glint(PuzzleElement e)
    {
        // A hosted step (2026-12-17) glints the furniture it runs on.
        var node = e != null ? director.NodeOf(string.IsNullOrEmpty(e.hostElement) ? e.id : e.hostElement) : null;
        if (node == null || !node.isActiveAndEnabled) return;
        StartCoroutine(Pulse(Centre(node.HighlightRoot)));
    }

    static Vector3 Centre(Transform t)
    {
        bool any = false;
        var b = new Bounds(t.position, Vector3.zero);
        foreach (var r in t.GetComponentsInChildren<Renderer>())
        {
            if (r.GetComponentInParent<Canvas>() != null) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b.center;
    }

    static IEnumerator Pulse(Vector3 at)
    {
        var go = new GameObject("PuzzleHintGlint");
        go.transform.position = at;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 1.4f;
        l.color = UIKit.Accent;
        l.shadows = LightShadows.None;
        for (int i = 0; i < 2; i++)
            for (float t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                l.intensity = Mathf.Sin(t / 1.2f * Mathf.PI) * 2.2f;
                yield return null;
            }
        Object.Destroy(go);
    }
}
