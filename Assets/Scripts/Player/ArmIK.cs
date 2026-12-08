using UnityEngine;

/// <summary>Finds the elbow for a two-bone arm.</summary>
public static class ArmIK
{
    /// <summary>The wrist is pulled in if it is out of reach. <paramref name="pole"/> is the way the elbow points.</summary>
    public static void Solve(Vector3 shoulder, ref Vector3 wrist, float upper, float lower, Vector3 pole, out Vector3 elbow)
    {
        Vector3 to = wrist - shoulder;
        Vector3 dir = to.sqrMagnitude > 0.0001f ? to.normalized : Vector3.forward;
        float length = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.01f, upper + lower - 0.002f);
        wrist = shoulder + dir * length;
        float along = (upper * upper - lower * lower + length * length) / (2f * length);
        float side = Mathf.Sqrt(Mathf.Max(0f, upper * upper - along * along));
        elbow = shoulder + dir * along + Vector3.ProjectOnPlane(pole, dir).normalized * side;
    }
}
