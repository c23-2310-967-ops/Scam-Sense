using UnityEngine;

/// <summary>
/// A small, physical camera reaction on top of whatever places the camera (walking, sitting, using a computer):
///   Kick - one recoil that springs back and settles
///   Lean - a slow move that stays until <see cref="Release"/> (e.g. the computer screen slides aside to make room)
/// The movement is added after every other camera script and taken off again once the frame is drawn, so no other script
/// ever sees it and the view always ends exactly where it was. Unscaled time; switches itself off when it is at rest.
/// </summary>
[DisallowMultipleComponent, DefaultExecutionOrder(10000)]
public class CameraReaction : MonoBehaviour
{
    const float Stiffness = 190f, Damping = 12.5f;   // settles in about half a second with one small overshoot
    const float PeakShare = 0.57f;                   // how much of an impulse shows at its peak, for these two numbers
    const float Step = 0.008f;

    Camera cam;
    Vector3 tilt, tiltSpeed;      // degrees
    float zoom, zoomSpeed;        // field of view

    Vector3 leanMove, leanTurn;   // camera space: metres, degrees
    float leanZoom, lean, leanFrom, leanTo, leanClock, leanTime = 1f;

    bool applied;
    Vector3 cleanPosition, shownPosition;
    Quaternion cleanRotation, shownRotation;
    float cleanView, shownView;

    /// <summary>The reaction on this camera, created on first use.</summary>
    public static CameraReaction For(Camera camera)
    {
        if (camera == null) return null;
        return camera.TryGetComponent(out CameraReaction r) ? r : camera.gameObject.AddComponent<CameraReaction>();
    }

    void Awake() => cam = GetComponent<Camera>();
    void OnEnable() => Camera.onPostRender += Drawn;

    void OnDisable()
    {
        Camera.onPostRender -= Drawn;
        TakeOff();
    }

    /// <summary>One recoil. <paramref name="degrees"/> (pitch, yaw, roll) and <paramref name="view"/> (field of view) are its peak.</summary>
    public void Kick(Vector3 degrees, float view)
    {
        float push = Mathf.Sqrt(Stiffness) / PeakShare;
        tiltSpeed += degrees * push;
        zoomSpeed += view * push;
        enabled = true;
    }

    /// <summary>Moves slowly to an offset (camera space: metres, degrees, field of view) and stays there.</summary>
    public void Lean(Vector3 move, Vector3 turn, float view, float seconds)
    {
        leanMove = move;
        leanTurn = turn;
        leanZoom = view;
        Ease(1f, seconds);
    }

    /// <summary>Moves back to where the camera belongs.</summary>
    public void Release(float seconds)
    {
        if (lean > 0f || leanTo > 0f) Ease(0f, seconds);
    }

    /// <summary>Back at once, with nothing left over.</summary>
    public void Stop()
    {
        TakeOff();
        tilt = tiltSpeed = Vector3.zero;
        zoom = zoomSpeed = lean = leanFrom = leanTo = 0f;
        enabled = false;
    }

    void Ease(float to, float seconds)
    {
        leanFrom = lean;
        leanTo = to;
        leanClock = 0f;
        leanTime = Mathf.Max(0.01f, seconds);
        enabled = true;
    }

    void LateUpdate()
    {
        TakeOff();   // only if the last frame was never drawn
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        for (float left = dt; left > 0f; left -= Step)
        {
            float d = Mathf.Min(left, Step);
            tiltSpeed += (-Stiffness * tilt - Damping * tiltSpeed) * d;
            tilt += tiltSpeed * d;
            zoomSpeed += (-Stiffness * zoom - Damping * zoomSpeed) * d;
            zoom += zoomSpeed * d;
        }
        leanClock += dt;
        lean = Mathf.Lerp(leanFrom, leanTo, Smoother(leanClock / leanTime));

        bool still = tilt.sqrMagnitude < 0.00002f && tiltSpeed.sqrMagnitude < 0.002f && Mathf.Abs(zoom) < 0.005f && Mathf.Abs(zoomSpeed) < 0.05f;
        if (still && lean <= 0f && leanTo <= 0f) { Stop(); return; }
        PutOn();
    }

    void PutOn()
    {
        if (cam == null) return;
        var t = cam.transform;
        cleanPosition = t.localPosition;
        cleanRotation = t.localRotation;
        cleanView = cam.fieldOfView;
        t.localPosition = shownPosition = cleanPosition + cleanRotation * (leanMove * lean);
        t.localRotation = shownRotation = cleanRotation * Quaternion.Euler(leanTurn * lean + tilt);
        cam.fieldOfView = shownView = Mathf.Clamp(cleanView + leanZoom * lean + zoom, 20f, 110f);
        applied = true;
    }

    /// <summary>Takes the movement off again. Anything another script has set meanwhile is left alone.</summary>
    void TakeOff()
    {
        if (!applied || cam == null) return;
        applied = false;
        var t = cam.transform;
        if (t.localPosition == shownPosition) t.localPosition = cleanPosition;
        if (t.localRotation == shownRotation) t.localRotation = cleanRotation;
        if (Mathf.Approximately(cam.fieldOfView, shownView)) cam.fieldOfView = cleanView;
    }

    void Drawn(Camera c)
    {
        if (c == cam) TakeOff();
    }

    static float Smoother(float k)
    {
        k = Mathf.Clamp01(k);
        return k * k * k * (k * (k * 6f - 15f) + 10f);
    }
}
