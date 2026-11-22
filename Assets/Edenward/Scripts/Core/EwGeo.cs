// Edenward - telegraph shapes and their hit tests (design document, section 10).
//
// All tests work on the ground plane (X and Z) and ignore height.
// Yaw is in degrees, Unity style: 0 faces +Z and 90 faces +X.

using UnityEngine;

public static class EwGeo
{
    public const int SHAPE_CIRCLE = 0;   // a = radius
    public const int SHAPE_CONE = 1;     // a = radius, b = full angle in degrees
    public const int SHAPE_RECT = 2;     // a = length forward from the origin, b = width
    public const int SHAPE_RING = 3;     // a = inner radius, b = outer radius

    // True when `point` is inside the shape. `pad` grows the shape by that many metres,
    // which lets a caller count a player's body radius.
    public static bool Contains(int shape, Vector3 point, Vector3 origin, float yawDeg, float a, float b, float pad)
    {
        if (shape == SHAPE_CIRCLE) return InCircle(point, origin, a + pad);
        if (shape == SHAPE_CONE) return InCone(point, origin, yawDeg, a + pad, b);
        if (shape == SHAPE_RECT) return InRect(point, origin, yawDeg, a + pad, b + pad * 2f);
        if (shape == SHAPE_RING)
        {
            float inner = a - pad;
            if (inner < 0f) inner = 0f;
            return InRing(point, origin, inner, b + pad);
        }
        return false;
    }

    public static bool InCircle(Vector3 point, Vector3 origin, float radius)
    {
        float dx = point.x - origin.x;
        float dz = point.z - origin.z;
        return dx * dx + dz * dz <= radius * radius;
    }

    public static bool InRing(Vector3 point, Vector3 origin, float inner, float outer)
    {
        float dx = point.x - origin.x;
        float dz = point.z - origin.z;
        float d2 = dx * dx + dz * dz;
        return d2 >= inner * inner && d2 <= outer * outer;
    }

    public static bool InCone(Vector3 point, Vector3 origin, float yawDeg, float radius, float angleDeg)
    {
        float dx = point.x - origin.x;
        float dz = point.z - origin.z;
        float d2 = dx * dx + dz * dz;
        if (d2 > radius * radius) return false;
        if (d2 < 0.00000001f) return true;

        float yaw = yawDeg * Mathf.Deg2Rad;
        float fx = Mathf.Sin(yaw);
        float fz = Mathf.Cos(yaw);
        float d = Mathf.Sqrt(d2);
        float cosToPoint = (dx * fx + dz * fz) / d;
        return cosToPoint >= Mathf.Cos(angleDeg * 0.5f * Mathf.Deg2Rad);
    }

    // The origin sits at the middle of the near edge, and the rectangle runs forward from it.
    public static bool InRect(Vector3 point, Vector3 origin, float yawDeg, float length, float width)
    {
        float dx = point.x - origin.x;
        float dz = point.z - origin.z;
        float yaw = yawDeg * Mathf.Deg2Rad;
        float fx = Mathf.Sin(yaw);
        float fz = Mathf.Cos(yaw);
        float along = dx * fx + dz * fz;
        float side = dx * fz - dz * fx;
        return along >= 0f && along <= length && Mathf.Abs(side) <= width * 0.5f;
    }

    // The square that covers a shape, for the projector that draws it: half its side in metres.
    // The square is centred BoxForward metres in front of the shape's origin.
    public static float BoxReach(int shape, float a, float b)
    {
        if (shape == SHAPE_CONE)
        {
            if (b >= 180f) return a;
            float halfWidth = a * Mathf.Sin(b * 0.5f * Mathf.Deg2Rad);
            return Mathf.Max(halfWidth, a * 0.5f);
        }
        if (shape == SHAPE_RECT) return Mathf.Max(a, b) * 0.5f;
        if (shape == SHAPE_RING) return b;
        return a;
    }

    // Half the width of the smallest box that covers the shape, across the way it faces. A lane is
    // far narrower than it is long, and a projector no wider than the lane redraws far less ground.
    public static float BoxSide(int shape, float a, float b)
    {
        if (shape == SHAPE_RECT) return b * 0.5f;
        return BoxReach(shape, a, b);
    }

    // Half the length of that box, along the way the shape faces.
    public static float BoxLength(int shape, float a, float b)
    {
        if (shape == SHAPE_RECT) return a * 0.5f;
        return BoxReach(shape, a, b);
    }

    // How far in front of the shape's origin the middle of its covering square sits.
    public static float BoxForward(int shape, float a, float b)
    {
        if (shape == SHAPE_CONE && b < 180f) return a * 0.5f;
        if (shape == SHAPE_RECT) return a * 0.5f;
        return 0f;
    }

    // The yaw, in degrees, of a direction on the ground. Zero when the direction has no length on the ground.
    public static float YawOf(Vector3 direction)
    {
        if (direction.x * direction.x + direction.z * direction.z < 0.00000001f) return 0f;
        return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
    }

    // The unit direction on the ground for a yaw in degrees.
    public static Vector3 Forward(float yawDeg)
    {
        float yaw = yawDeg * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
    }

    // 0 to 1: how far a telegraph has filled. Times are in seconds on the same clock.
    public static float Fill(float now, float startTime, float castSeconds)
    {
        if (castSeconds <= 0f) return 1f;
        return Mathf.Clamp01((now - startTime) / castSeconds);
    }
}
