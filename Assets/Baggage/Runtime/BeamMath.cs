using UnityEngine;

namespace Baggage
{
    public static class BeamMath
    {
        public static float FollowAlpha(float deltaTime, float tau) =>
            1f - Mathf.Exp(-deltaTime / tau);

        public static Vector3 HeavyTarget(Vector3 left, Vector3 right, float capturedSpacing, float gain,
            Vector3 forward) =>
            (left + right) * 0.5f + (capturedSpacing - Vector3.Distance(left, right)) * gain * forward;

        public static Quaternion HandOrientation(Vector3 left, Vector3 right, Vector3 forward, Quaternion previous)
        {
            Vector3 across = right - left;
            if (across.sqrMagnitude < 0.0001f)
                return previous;
            Vector3 axis = across.normalized;
            Vector3 depth = Vector3.ProjectOnPlane(forward, axis);
            if (depth.sqrMagnitude < 0.001f)
                depth = Vector3.ProjectOnPlane(previous * Vector3.forward, axis);
            if (depth.sqrMagnitude < 0.001f)
                depth = Vector3.ProjectOnPlane(Vector3.up, axis);
            return Quaternion.LookRotation(depth.normalized, Vector3.Cross(depth, axis).normalized);
        }
    }
}
