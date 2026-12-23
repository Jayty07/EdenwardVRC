using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes the Warden yard, south of the dummies:
/// ten enemies in four packs, run by the instance master through one EwEnemies manager; the
/// outpost where a downed player is reprinted; a Reset post; a sign of test words; and the
/// PlayerObject template that VRChat copies for each player.
///
///   Yard
///     Enemies                EwEnemies, the one synced object for every enemy of the yard
///     Wardens/...            a view for each enemy: EwDummy with Net set, a body and a plate
///     Outpost                where a downed player returns
///     ResetPost              EwYardReset
///     Sign                   the manager's line of test words
///   PlayerState              a VRChat PlayerObject template with EwPlayerState
///
/// The Wardens are modelled in Blender by Tools/art/make_wardens.py: limestone, oxidised bronze, moss and
/// Lattice turquoise (code drop 50). Each is built facing +Z, and the manager turns and moves it.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const float YardGateZ = -34f;
    private const float GateZ = -172f;               // the gate at the end of the yard, which leads to the Granary
    private const float HarvesterZ = -420f;          // the middle of the Granary, the Harvester's arena, far beyond the field
    private const float ArenaRadius = 64f;           // to the inside of its wall: 128 m across, twice the first build, by the owner's rule for raid arenas
    private static readonly float[] ReserveAngles = { 67.5f, 112.5f, 157.5f, 202.5f, 247.5f, 292.5f };     // the machine bays, as angles from the north: each sits between two of the wall's ribs

    private static Transform WardenRoot(Transform under, string name, float x, float z)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = new Vector3(x, Height(x, z), z);
        GameObject body = new GameObject("Body");
        body.transform.SetParent(go.transform, false);
        body.layer = BodyLayer;
        return body.transform;
    }

    /// <summary>
    /// A band around the arena's middle, for the unseen walls that keep players in: a strip between a circle of radius
    /// r0 at height y0 and one of radius r1 at height y1, in flat panels. It is seen from inside:
    /// a wall (r0 = r1) faces the middle, a roof that narrows as it rises faces down and in, and a
    /// flat ring that widens (y0 = y1, r1 above r0) faces up.
    /// </summary>
    private static Mesh Shell(string name, float r0, float y0, float r1, float y1, int panels)
    {
        Vector3[] vertices = new Vector3[panels * 4];
        int[] triangles = new int[panels * 6];
        for (int k = 0; k < panels; k++)
        {
            float a0 = k * Mathf.PI * 2f / panels;
            float a1 = (k + 1) * Mathf.PI * 2f / panels;
            int v = k * 4;
            vertices[v] = new Vector3(Mathf.Sin(a0) * r0, y0, Mathf.Cos(a0) * r0);
            vertices[v + 1] = new Vector3(Mathf.Sin(a1) * r0, y0, Mathf.Cos(a1) * r0);
            vertices[v + 2] = new Vector3(Mathf.Sin(a1) * r1, y1, Mathf.Cos(a1) * r1);
            vertices[v + 3] = new Vector3(Mathf.Sin(a0) * r1, y1, Mathf.Cos(a0) * r1);
            int t = k * 6;
            triangles[t] = v; triangles[t + 1] = v + 2; triangles[t + 2] = v + 1;
            triangles[t + 3] = v; triangles[t + 4] = v + 3; triangles[t + 5] = v + 2;
        }
        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static string ShellAsset = Folder + "/Granary.asset";       // the mesh asset of the arena being built

    /// <summary>A doorway: a lit panel that carries a player who walks into it, or uses it, to the destination. light is one of DoorLight's.</summary>
    private static void Doorway(Transform under, string name, Vector3 at, float yaw, Material light, Transform destination, string words)
    {
        GameObject door = new GameObject(name);
        door.transform.SetParent(under, false);
        door.transform.localPosition = at;
        door.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        BoxCollider box = door.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 2.2f, 0f);
        box.size = new Vector3(5f, 4.4f, 1.2f);
        bool was = partsStatic;
        partsStatic = false;                         // a sealed door changes its material when it opens
        GameObject panel = Put(door.transform, "Door", "Panel", "Panel", new Vector3(0f, 2.2f, 0f), 0f, 1f);
        partsStatic = was;
        MeshRenderer face = panel.GetComponent<MeshRenderer>();
        if (face != null) face.sharedMaterial = light;
        EwTeleporter teleporter = door.AddUdonSharpComponent<EwTeleporter>();
        teleporter.destination = destination;
        teleporter.words = words;
        EditorUtility.SetDirty(teleporter);
    }

    /// <summary>The panel of a doorway in one colour.</summary>
    private static Material DoorLight(string name, Color colour)
    {
        return Glow("Door", "Door_" + name, colour);
    }

    /// <summary>
    /// The gate at the end of the Warden yard, and the Granary it leads to: the Harvester's arena.
    ///
    /// A raid boss's arena is built around the boss. The Harvester is a harvesting machine, so
    /// its arena is the inside of a colossal grain silo: a round threshing floor 64 m across,
    /// furrowed the way its lanes run, inside ribbed walls that narrow to a roof with an open eye.
    /// Every piece answers one of its attacks: six machine bays in the wall for Deploy, vent
    /// stacks for Exhaust Vent, stacked bales for Bale, seed hoppers and grain heaps for Scatter
    /// Seed, a repair gantry for Rebuild, and the great reel overhead for the lanes.
    ///
    /// The arena stands far beyond the field and is reached only through the gate. Telegraphs are
    /// drawn on its floor alone, which is laid in 8 m tiles like the field; the walls keep players
    /// in through an unseen collider; and every prop is on the Walkthrough layer without a
    /// collider, so nothing here costs a telegraph anything or gets in an enemy's way.
    /// Returns the outpost inside the arena.
    /// </summary>
    private static Transform BuildArena(Transform yard, Font font)
    {
        EwProgramAssets.Ensure(typeof(EwTeleporter));
        ShellAsset = Folder + "/Granary.asset";
        if (AssetDatabase.LoadMainAssetAtPath(ShellAsset) != null) AssetDatabase.DeleteAsset(ShellAsset);

        GameObject arena = new GameObject("Granary");
        arena.transform.SetParent(yard, false);
        arena.transform.localPosition = new Vector3(0f, 0f, HarvesterZ);
        Transform a = arena.transform;
        Material light = DoorLight("Lattice", new Color(0.35f, 0.95f, 0.85f));
        const string K = "Granary";
        float wall = ArenaRadius;
        partsStatic = true;

        // ---- the floor, striped the way a field is furrowed, the hub where the Harvester stands, and the line a few steps from the wall ----
        RoundFloor(a, wall, "EarthA", "EarthB", true);
        Put(a, K, "Hub", "Hub", Vector3.zero, 0f, 1f).layer = 0;
        Put(a, K, "Edge", "EdgeLine", Vector3.zero, 0f, 1f).layer = 0;

        // ---- the walls: a stone foot, the ribbed drum, a stone crown, and the roof up to its open eye ----
        RoundWall(a, K, "Wall");
        RoundWall(a, K, "Roof");
        KeepIn(a, "WallCollider", wall - 0.5f, 30f);
        Put(a, K, "Outside", "Outside", Vector3.zero, 0f, 1f);        // for anyone who sees it from the field

        // ---- Deploy: six machine bays set into the wall, one for each machine held in reserve ----
        for (int k = 0; k < ReserveAngles.Length; k++)
        {
            Prop(a, K, "Bay", "Bay_" + k, ReserveAngles[k], wall - 0.6f);
            Prop(a, K, "Ramp", "BayRamp_" + k, ReserveAngles[k], wall - 2.9f).layer = 0;
        }

        // ---- Exhaust Vent: eight stacks against the wall, each in front of a rib, each with a lit grille ----
        float[] ventAngles = { 33.75f, 101.25f, 123.75f, 146.25f, 213.75f, 236.25f, 258.75f, 326.25f };
        for (int k = 0; k < ventAngles.Length; k++) Prop(a, K, "Vent", "Vent_" + k, ventAngles[k], wall - 2.6f);

        // ---- Bale: stacked bales in the gaps the bays leave ----
        float[] baleAngles = { 22.5f, 90f, 270f, 337.5f };
        for (int k = 0; k < baleAngles.Length; k++) Prop(a, K, "Bales", "Bales_" + k, baleAngles[k], wall - 3f);

        // ---- Scatter Seed: four hoppers high on the wall, a chute from each, and a heap of grain under it ----
        for (int k = 0; k < 4; k++)
        {
            Prop(a, K, "Hopper", "Hopper_" + k, k * 90f + 45f, wall - 2.2f);
            Prop(a, K, "Heap", "Heap_" + k, k * 90f + 45f, wall - 6.6f);
        }

        // ---- Rebuild: the repair gantry on the south wall, with its lit claw reaching over the floor ----
        Prop(a, K, "Gantry", "Gantry", 180f, wall - 1.4f);

        // ---- the lanes: the great reel under the roof, turned a little so it never lines up with the walls ----
        float grown = wall / 32f;                    // it grows with the arena
        Put(a, K, "Reel", "Reel", new Vector3(0f, 25f + wall * 0.375f * 0.25f, 0f), 7f, grown);

        // ---- wheat along the foot of the wall, in sheaves between everything else ----
        for (int k = 0; k < 96; k++)
        {
            float angle = k * 3.75f + 1.875f;
            // none across the way in, the gantry or a bay
            bool clear = angle > 6f && angle < 354f && Mathf.Abs(angle - 180f) > 6f;
            for (int b = 0; b < ReserveAngles.Length; b++)
            {
                if (Mathf.Abs(angle - ReserveAngles[b]) < 5f) clear = false;
            }
            if (!clear) continue;
            float tall = 0.8f + 0.25f * Mathf.Abs(Mathf.Sin(k * 1.7f));
            Prop(a, K, k % 3 == 0 ? "WheatB" : "WheatA", "Wheat_" + k.ToString("00"), angle, wall - 1.5f - 0.3f * (k % 2), 0f, new Vector3(1.05f, tall, 1.05f));
        }

        // ---- the way in, on the north side: a stone landing, the doorway back to the yard, the name, and an outpost ----
        Prop(a, K, "Landing", "Landing", 0f, wall - 3f).layer = 0;
        Prop(a, K, "Arch", "Arch", 0f, wall - 0.7f);
        partsStatic = false;
        GameObject arrive = new GameObject("Arrive");
        arrive.transform.SetParent(a, false);
        arrive.transform.localPosition = new Vector3(0f, 0.1f, wall - 5f);
        arrive.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);            // facing the Harvester
        GameObject post = new GameObject("ArenaOutpost");
        post.transform.SetParent(a, false);
        post.transform.localPosition = new Vector3(3.5f, 0.1f, wall - 3.5f);
        post.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        ReprintPad(post.transform, 0f);

        // ---- the gate at the end of the yard ----
        GameObject gate = new GameObject("GranaryGate");
        gate.transform.SetParent(yard, false);
        gate.transform.localPosition = new Vector3(0f, Height(0f, GateZ), GateZ);
        Transform g = gate.transform;
        partsStatic = true;
        Put(g, K, "Gate", "Gate", Vector3.zero, 0f, 1f);
        partsStatic = false;
        GameObject returned = new GameObject("Return");
        returned.transform.SetParent(g, false);
        returned.transform.localPosition = new Vector3(0f, 0.1f, 5f);              // well clear of the doorway
        returned.transform.localRotation = Quaternion.identity;                    // facing back up the yard
        Doorway(g, "Doorway", new Vector3(0f, 0f, 0.2f), 0f, light, arrive.transform, "Enter the Granary: the Harvester, a raid boss");
        Doorway(a, "DoorwayBack", new Vector3(0f, 0f, wall - 0.9f), 0f, light, returned.transform, "Leave for the Warden yard");

        GameObject banner = new GameObject("GateSign", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        banner.transform.SetParent(g, false);
        banner.layer = BodyLayer;
        banner.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        banner.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform bannerRect = banner.GetComponent<RectTransform>();
        bannerRect.sizeDelta = new Vector2(1100f, 170f);
        bannerRect.pivot = new Vector2(0.5f, 0.5f);
        bannerRect.localScale = new Vector3(0.008f, 0.008f, 0.008f);
        bannerRect.localPosition = new Vector3(0f, 5.6f, 0.85f);                    // on the beam's north face
        bannerRect.localRotation = Quaternion.Euler(0f, 180f, 0f);                  // read by players coming down the yard
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Text bannerWords = Label("Words", bannerRect, font, centre, centre, Vector2.zero, new Vector2(1100f, 170f), 60, TextAnchor.MiddleCenter);
        bannerWords.gameObject.layer = BodyLayer;
        bannerWords.supportRichText = true;
        bannerWords.text = "THE GRANARY\n<size=34>THE HARVESTER  -  RAID BOSS  -  12 TO 20 PLAYERS</size>";

        AssetDatabase.SaveAssets();
        return post.transform;
    }

    private static EwEnemies BuildYard(Transform root, Font font, EwTelegraphs telegraphs, out EwDummy[] views, out Transform outpost, out Transform arenaOutpost)
    {
        EwProgramAssets.Ensure(typeof(EwEnemies));
        EwProgramAssets.Ensure(typeof(EwYardReset));

        GameObject yard = new GameObject("Yard");
        yard.transform.SetParent(root, false);
        // ---- the enemies, in five packs. Packs stand more than a notice range apart, so one can be fought at a time.
        // The last pack is the Harvester, a raid boss in an arena of its own at the far end, and the six machines it
        // holds in reserve: they are put away until it calls them ----
        GameObject wardens = new GameObject("Wardens");
        wardens.transform.SetParent(yard.transform, false);
        int[] kinds =
        {
            EwEnemyTable.MOWER, EwEnemyTable.MOWER, EwEnemyTable.MOWER, EwEnemyTable.MOWER,
            EwEnemyTable.PRUNER,
            EwEnemyTable.SPRINKLER, EwEnemyTable.PRUNER,
            EwEnemyTable.GROUNDSKEEPER, EwEnemyTable.MOWER, EwEnemyTable.MOWER,
            EwEnemyTable.HARVESTER, EwEnemyTable.MOWER, EwEnemyTable.MOWER, EwEnemyTable.MOWER, EwEnemyTable.MOWER,
            EwEnemyTable.PRUNER, EwEnemyTable.PRUNER,
            EwEnemyTable.LEDGER, EwEnemyTable.LAPSE
        };
        int[] packs = { 0, 0, 0, 0, 1, 2, 2, 3, 3, 3, 4, 4, 4, 4, 4, 4, 4, 5, 5 };
        bool[] reserve = { false, false, false, false, false, false, false, false, false, false, false, true, true, true, true, true, true, false, false };
        float[] xs = { -18f, -15f, -12f, -9f, 16f, 2f, 2f, 0f, -6f, 6f, 0f, 0f, 0f, 0f, 0f, 0f, 0f, StoreX, StoreX };
        float[] zs = { -60f, -62f, -60f, -62f, -64f, -96f, -90f, -130f, -127f, -127f, HarvesterZ, 0f, 0f, 0f, 0f, 0f, 0f, StoreZ + StoreDais, StoreZ - StoreDais };
        // the Harvester's reserves wait at the mouths of their bays: Mowers in the four side bays, Pruners in the two at the back
        int bayOf = 0;
        int[] bayOrder = { 0, 1, 4, 5, 2, 3 };
        for (int i = 0; i < kinds.Length; i++)
        {
            if (!reserve[i]) continue;
            float bayAngle = ReserveAngles[bayOrder[bayOf]] * Mathf.Deg2Rad;
            xs[i] = Mathf.Sin(bayAngle) * (ArenaRadius - 4.5f);
            zs[i] = HarvesterZ + Mathf.Cos(bayAngle) * (ArenaRadius - 4.5f);
            bayOf++;
        }
        int[] parties = EwEnemyTable.Party();
        string[] names = EwEnemyTable.Name();
        int[] ranks = EwEnemyTable.Rank();
        int[] levels = EwEnemyTable.Level();
        float[] healths = EwEnemyTable.Health();
        float[] armors = EwEnemyTable.Armor();
        float[] radii = EwEnemyTable.Radius();
        float[] notices = EwEnemyTable.Notice();
        int[] pips = EwEnemyTable.Pips();
        int[] phases = EwEnemyTable.Phases();

        GameObject managerObject = new GameObject("Enemies");
        managerObject.transform.SetParent(yard.transform, false);
        EwEnemies manager = managerObject.AddUdonSharpComponent<EwEnemies>();

        views = new EwDummy[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            int kind = kinds[i];
            string name = names[kind] + " " + (i + 1);
            GameObject go = EnemyBody(wardens.transform, name, kind, xs[i], zs[i]);
            EwDummy d = go.AddUdonSharpComponent<EwDummy>();
            d.title = names[kind];
            d.body = go.transform.Find("Body");
            d.disposition = EwDummy.Hostile;
            // built for a raid: the big bar at the top of the screen. Of the two custodians Ledger fills the first bar and Lapse the second
            d.rank = parties[kind] >= 10 ? 5 : ranks[kind];
            d.raidSlot = kind == EwEnemyTable.LAPSE ? 1 : 0;
            d.level = levels[kind];
            d.maxHealth = healths[kind];
            d.armor = armors[kind];
            d.radius = radii[kind];
            d.noticeRange = notices[kind];
            d.armorPips = pips[kind];
            d.phases = phases[kind];
            d.attack = 0;                       // a view never attacks on its own: the manager runs it
            d.net = manager;
            d.netIndex = i;
            BuildPlate(go, d, font);
            EditorUtility.SetDirty(d);
            views[i] = d;
        }

        // ---- the outpost: where a downed player who was not revived returns ----
        GameObject post = new GameObject("Outpost");
        post.transform.SetParent(yard.transform, false);
        post.transform.localPosition = new Vector3(0f, Height(0f, YardGateZ) + 0.05f, YardGateZ);
        post.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);            // facing into the yard
        ReprintPad(post.transform, 0f);
        outpost = post.transform;

        // ---- the Reset post ----
        GameObject reset = new GameObject("ResetPost");
        reset.transform.SetParent(yard.transform, false);
        reset.transform.localPosition = new Vector3(-4f, Height(-4f, YardGateZ), YardGateZ);
        BoxCollider box = reset.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.55f, 0f);
        box.size = new Vector3(0.36f, 1.1f, 0.36f);
        LandingPost(reset.transform, "PostReset");
        EwYardReset resetScript = reset.AddUdonSharpComponent<EwYardReset>();
        resetScript.enemies = manager;
        EditorUtility.SetDirty(resetScript);

        // ---- the sign: a line of test words that faces players coming from the dummies ----
        GameObject sign = new GameObject("Sign", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        sign.transform.SetParent(yard.transform, false);
        sign.layer = BodyLayer;
        sign.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        sign.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform signRect = sign.GetComponent<RectTransform>();
        signRect.sizeDelta = new Vector2(900f, 300f);
        signRect.pivot = new Vector2(0.5f, 0f);
        signRect.localScale = new Vector3(0.004f, 0.004f, 0.004f);
        signRect.localPosition = new Vector3(5f, Height(5f, YardGateZ) + 1.4f, YardGateZ);
        signRect.localRotation = Quaternion.Euler(0f, 180f, 0f);                   // a canvas reads from the side its forward points away from
        Vector2 bottom = new Vector2(0.5f, 0f);
        Text signWords = Label("Words", signRect, font, bottom, bottom, Vector2.zero, new Vector2(900f, 300f), 40, TextAnchor.LowerCenter);
        signWords.gameObject.layer = BodyLayer;
        signWords.text = "WARDEN YARD";

        arenaOutpost = BuildArena(yard.transform, font);
        BuildPatternStore(yard.transform, font, manager);

        manager.telegraphs = telegraphs;
        manager.views = views;
        manager.kinds = kinds;
        manager.packs = packs;
        manager.reserve = reserve;
        manager.debugText = signWords;
        manager.groundLayers = ReceivingLayers;
        EditorUtility.SetDirty(manager);
        return manager;
    }

    /// <summary>
    /// The PlayerObject template: VRChat makes a copy of it for every player who joins, owned by
    /// that player. It carries EwPlayerState, the marker shown over a downed player, and the box
    /// another player points at to revive them. Nothing in the scene may hold a reference to the
    /// template itself; each copy finds the combat manager through its own field.
    /// </summary>
    private static void BuildPlayerState(Transform root, Font font, EwCombat combat, EwTelegraphs telegraphs)
    {
        EwProgramAssets.Ensure(typeof(EwPlayerState));
        GameObject go = new GameObject("PlayerState");
        go.transform.SetParent(root, false);
        go.transform.localPosition = new Vector3(0f, -50f, 0f);          // out of sight until its player is downed
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.center = new Vector3(0f, 1f, 0f);
        box.size = new Vector3(0.9f, 2f, 0.9f);
        box.enabled = false;

        GameObject marker = new GameObject("Marker");
        marker.transform.SetParent(go.transform, false);
        marker.layer = BodyLayer;
        Put(marker.transform, "Landing", "Gem", "Gem", new Vector3(0f, 2.35f, 0f), 0f, 1f);
        GameObject plate = new GameObject("Plate", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        plate.transform.SetParent(marker.transform, false);
        plate.layer = BodyLayer;
        plate.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        plate.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform plateRect = plate.GetComponent<RectTransform>();
        plateRect.sizeDelta = new Vector2(600f, 120f);
        plateRect.pivot = new Vector2(0.5f, 0f);
        plateRect.localScale = new Vector3(0.0035f, 0.0035f, 0.0035f);
        plateRect.localPosition = new Vector3(0f, 2.6f, 0f);
        Vector2 bottom = new Vector2(0.5f, 0f);
        Text words = Label("Words", plateRect, font, bottom, bottom, Vector2.zero, new Vector2(600f, 120f), 44, TextAnchor.LowerCenter);
        words.gameObject.layer = BodyLayer;
        words.color = new Color(0.957f, 0.925f, 0.863f, 1f);
        words.text = "DOWNED";
        marker.SetActive(false);

        System.Type playerObject = FindType("VRC.SDK3.Components.VRCPlayerObject");
        if (playerObject != null) go.AddComponent(playerObject);
        else Debug.LogWarning("[Edenward] VRCPlayerObject was not found, so players will not see each other's state. It needs Worlds SDK 3.7.4 or newer.");

        EwPlayerState state = go.AddUdonSharpComponent<EwPlayerState>();
        state.combat = combat;
        state.telegraphs = telegraphs;
        state.marker = marker;
        state.markerPlate = plateRect;
        state.markerText = words;
        state.reviveBox = box;
        EditorUtility.SetDirty(state);
    }
}
