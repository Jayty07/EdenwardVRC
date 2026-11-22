// Edenward - how enemy state is packed for the network, and the shapes of an enemy's cast
// (design document, sections 15 and 21, and the Network specification tab).
//
// The enemy manager syncs six whole numbers for each enemy. These functions pack them and take
// them apart again. They are pure: the same numbers in give the same numbers out on every
// client, and Tools/ew_reference.py holds the same functions in Python.
//
//   A        state (3 bits) | armor pips (2) | cast (4) | group size (6) | enrage steps (4) | cast yaw (12)
//   Health   health as a share of full (16 bits) | target player id + 1 (15)
//   Pos      where it stands: x and z from the manager's own position, in steps of 2 cm (16 bits each)
//   Aim      where its cast is aimed, packed the same way
//   Start    the server time its cast began, in milliseconds
//   Exposed  the server time it stops being Exposed, in milliseconds. 0 when it is not
//
// Nothing here uses the sign bit of A or Health, so shifting them right is safe. Pos and Aim
// hold signed halves and are taken apart with a subtraction and a division instead.

using UnityEngine;

public static class EwNet
{
    public const float STEP = 0.02f;          // metres for each step of a packed position: +-655 m around the manager

    // What an enemy is doing.
    public const int IDLE = 0;                // standing guard at full health
    public const int COMBAT = 1;
    public const int RESET = 2;               // walking back to where it stands guard; it cannot be hurt
    public const int DEAD = 3;                // gone until it returns

    public static int PackA(int state, int pips, int cast, int group, int enrage, float yawDeg)
    {
        int yaw = Mathf.RoundToInt(Mathf.Repeat(yawDeg, 360f) / 360f * 4096f) & 4095;
        return (state & 7) | ((pips & 3) << 3) | ((cast & 15) << 5) | ((group & 63) << 9) | ((enrage & 15) << 15) | (yaw << 19);
    }

    public static int State(int a) { return a & 7; }
    public static int Pips(int a) { return (a >> 3) & 3; }
    public static int Cast(int a) { return (a >> 5) & 15; }            // 0 for no cast; otherwise the attack's place among its kind's, plus 1
    public static int Group(int a) { return (a >> 9) & 63; }           // how many players a boss's health was set for
    public static int Enrage(int a) { return (a >> 15) & 15; }
    public static float Yaw(int a) { return ((a >> 19) & 4095) * 360f / 4096f; }

    public static int PackHealth(float share, int targetId)
    {
        int h = Mathf.RoundToInt(Mathf.Clamp01(share) * 65535f);
        int t = targetId < 0 ? 0 : targetId + 1;
        if (t > 32767) t = 32767;
        return h | (t << 16);
    }

    public static float Health(int v) { return (v & 65535) / 65535f; }
    public static int Target(int v) { return ((v >> 16) & 32767) - 1; }   // a player id, or -1 for none

    public static int PackPoint(float x, float z)
    {
        int ix = Mathf.Clamp(Mathf.RoundToInt(x / STEP), -32768, 32767);
        int iz = Mathf.Clamp(Mathf.RoundToInt(z / STEP), -32768, 32767);
        return (ix & 65535) + iz * 65536;
    }

    public static float PointX(int v)
    {
        int low = v & 65535;
        if (low >= 32768) low -= 65536;
        return low * STEP;
    }

    public static float PointZ(int v)
    {
        int low = v & 65535;
        return ((v - low) / 65536) * STEP;
    }

    // ---- the shapes of one cast ----
    //
    // A cast draws `shapes` shapes from one aim point and one yaw. Shape k lands at cast + k * gap
    // seconds. Lanes (rectangles) lie side by side, `spread` metres from middle to middle; other
    // shapes lie around the first on a spiral, `spread` metres out at most.

    // Where shape k of a cast starts.
    public static Vector3 ShapeOrigin(int shape, int shapes, float spread, int flags, float a, int k, Vector3 aim, float yawDeg)
    {
        // reversed: the shapes keep their places and land in the opposite order across the ground
        if ((flags & EwEnemyTable.FLAG_REVERSE) != 0) k = shapes - 1 - k;
        if (shape == EwGeo.SHAPE_RECT)
        {
            Vector3 forward = EwGeo.Forward(yawDeg);
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            float side = (k - (shapes - 1) * 0.5f) * spread;
            if ((flags & EwEnemyTable.FLAG_OFFSET) != 0) side += spread * 0.5f;
            Vector3 at = aim + right * side;
            if ((flags & EwEnemyTable.FLAG_CENTRED) != 0) at -= forward * (a * 0.5f);
            return at;
        }
        if (k == 0 || shapes < 2) return aim;
        // the golden angle keeps the later shapes from lining up
        float turn = (yawDeg + k * 137.5f) * Mathf.Deg2Rad;
        float reach = spread * Mathf.Sqrt((float)k / (shapes - 1));
        return aim + new Vector3(Mathf.Sin(turn) * reach, 0f, Mathf.Cos(turn) * reach);
    }

    // Seconds from the start of a cast until its last shape has landed and any charge is over.
    public static float CastLength(float cast, int shapes, float gap, int flags)
    {
        float length = cast + (shapes - 1) * gap;
        if ((flags & EwEnemyTable.FLAG_CHARGE) != 0) length += EwTuning.ENEMY_CHARGE_SECONDS;
        return length;
    }

    // A boss's full health for a group: each player beyond the first adds a share.
    public static float GroupHealth(float health, int players)
    {
        if (players < 1) players = 1;
        return health * (1f + EwTuning.BOSS_HEALTH_PER_PLAYER * (players - 1));
    }

    // A cast that marks one player sends that player's id in place of its aim: as the aim's x, in
    // steps, so the id comes back whole from the same packing. Ids above 32,000 do not fit.
    public static float MarkX(int playerId)
    {
        return Mathf.Clamp(playerId, 0, 32000) * STEP;
    }

    public static int Mark(float x)
    {
        return Mathf.RoundToInt(x / STEP);
    }

    // A boss's interrupt armor for a group: one pip for each player beyond the first, up to its
    // own number. Every player carries one interrupt, so a lone player can always break a cast.
    public static int GroupPips(int pips, int players)
    {
        if (players < 1) players = 1;
        return Mathf.Min(pips, players - 1);
    }

    // The phase of a health bar marked in equal parts: 1 at full health.
    public static int Phase(float share, int phases)
    {
        if (phases < 2) return 1;
        int p = Mathf.FloorToInt((1f - Mathf.Clamp01(share)) * phases) + 1;
        return Mathf.Clamp(p, 1, phases);
    }
}
