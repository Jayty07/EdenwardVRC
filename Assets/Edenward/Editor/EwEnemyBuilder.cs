using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The part of Edenward > Build proving ground that makes the Warden yard, south of the dummies:
/// ten enemies in four packs, run by the instance master through one EwEnemies manager; the
/// outpost where a downed player is reprinted; a Reset post; a sign of test words; and the
/// PlayerObject template that VRChat copies for each player.
///
///   Yard
///     Enemies                EwEnemies, the one synced object for every enemy of the yard
///     Wardens/...            a view for each enemy: EwDummy with Net set, a body of blocks and a plate
///     Outpost                where a downed player returns
///     ResetPost              EwYardReset
///     Sign                   the manager's line of test words
///   PlayerState              a VRChat PlayerObject template with EwPlayerState
///
/// The Wardens are grey-box stand-ins in the art style guide's colours: limestone, oxidised
/// bronze, moss and Lattice turquoise. Each is built facing +Z, and the manager turns and moves it.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const float YardGateZ = -34f;
    private const float HarvesterZ = -205f;          // the middle of the raid boss's arena
    private const float ArenaRadius = 30f;           // to the inside of its hedge. The field is 32 m to either side
    private const int ArenaHedges = 32;              // lengths of hedge around it; the two at the north are left out for the gate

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

    /// <summary>A Mower: a low sled with a cutting drum across its front and one strip of light for an eye.</summary>
    private static GameObject MowerBody(Transform under, string name, float x, float z, Material stone, Material bronze, Material steel, Material light)
    {
        Transform b = WardenRoot(under, name, x, z);
        GearPart(PrimitiveType.Cube, "Chassis", b, stone, new Vector3(0f, 0.6f, -0.1f), new Vector3(1.3f, 0.6f, 1.6f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Skirt", b, bronze, new Vector3(0f, 0.3f, -0.1f), new Vector3(1.5f, 0.2f, 1.8f), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Drum", b, steel, new Vector3(0f, 0.35f, 0.95f), new Vector3(0.6f, 0.75f, 0.6f), new Vector3(0f, 0f, 90f));
        GearPart(PrimitiveType.Cube, "Eye", b, light, new Vector3(0f, 0.78f, 0.71f), new Vector3(0.7f, 0.1f, 0.04f), Vector3.zero);
        return b.parent.gameObject;
    }

    /// <summary>A Pruner: a walking frame with one long blade arm.</summary>
    private static GameObject PrunerBody(Transform under, string name, float x, float z, float scale, bool repairArm, Material stone, Material bronze, Material steel, Material light, Material moss)
    {
        Transform b = WardenRoot(under, name, x, z);
        b.localScale = new Vector3(scale, scale, scale);
        GearPart(PrimitiveType.Cube, "Legs", b, bronze, new Vector3(0f, 0.4f, 0f), new Vector3(0.6f, 0.8f, 0.45f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Torso", b, stone, new Vector3(0f, 1.2f, 0f), new Vector3(0.95f, 0.85f, 0.6f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Moss", b, moss, new Vector3(-0.2f, 1.64f, -0.05f), new Vector3(0.5f, 0.06f, 0.5f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Head", b, stone, new Vector3(0f, 1.82f, 0.04f), new Vector3(0.5f, 0.34f, 0.5f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Eye", b, light, new Vector3(0f, 1.83f, 0.3f), new Vector3(0.32f, 0.08f, 0.03f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "ArmLeft", b, bronze, new Vector3(-0.6f, 1.05f, 0f), new Vector3(0.16f, 0.9f, 0.16f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "ArmRight", b, bronze, new Vector3(0.6f, 1.2f, 0.25f), new Vector3(0.16f, 0.16f, 0.7f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Blade", b, steel, new Vector3(0.6f, 1.2f, 1.2f), new Vector3(0.05f, 0.4f, 1.3f), Vector3.zero);
        if (repairArm)
        {
            GearPart(PrimitiveType.Cube, "RepairBoom", b, bronze, new Vector3(-0.3f, 1.75f, 0.35f), new Vector3(0.1f, 0.1f, 0.6f), new Vector3(-30f, 0f, 0f));
            GearPart(PrimitiveType.Cube, "RepairNozzle", b, light, new Vector3(-0.3f, 1.93f, 0.66f), new Vector3(0.16f, 0.16f, 0.16f), Vector3.zero);
        }
        return b.parent.gameObject;
    }

    /// <summary>A Sprinkler: a dome on three legs with a nozzle on top. It never moves.</summary>
    private static GameObject SprinklerBody(Transform under, string name, float x, float z, Material stone, Material bronze, Material steel, Material light)
    {
        Transform b = WardenRoot(under, name, x, z);
        for (int k = 0; k < 3; k++)
        {
            float a = k * 120f * Mathf.Deg2Rad;
            GearPart(PrimitiveType.Cube, "Leg" + k, b, bronze, new Vector3(Mathf.Sin(a) * 0.55f, 0.4f, Mathf.Cos(a) * 0.55f), new Vector3(0.12f, 0.85f, 0.12f), new Vector3(Mathf.Cos(a) * 18f, 0f, -Mathf.Sin(a) * 18f));
        }
        GearPart(PrimitiveType.Sphere, "Dome", b, stone, new Vector3(0f, 1.05f, 0f), new Vector3(1.3f, 0.8f, 1.3f), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Nozzle", b, steel, new Vector3(0f, 1.6f, 0f), new Vector3(0.24f, 0.2f, 0.24f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Eye", b, light, new Vector3(0f, 1.1f, 0.64f), new Vector3(0.4f, 0.08f, 0.03f), Vector3.zero);
        return b.parent.gameObject;
    }

    /// <summary>Makes the yard and wires its scripts. Returns the manager, a view for each enemy, and the outpost.</summary>
    /// <summary>
    /// The Harvester's arena: a round garden 60 m across with a hedge around it, a gate on the
    /// north side toward the yard, a dais where the boss stands, a bay for each machine it holds
    /// in reserve, and an outpost outside the gate where the fallen return.
    ///
    /// Nothing here has a collider, so enemies stand on the ground alone and players can walk
    /// through the hedge: it is the boss's leash, not the hedge, that ends a fight carried
    /// outside. The hedge and the gate are on the Walkthrough layer and take no telegraphs; the
    /// dais and the bays lie flat on the ground and take them, as small pieces that cost a
    /// telegraph little. Returns the outpost.
    /// </summary>
    private static Transform BuildArena(Transform yard, Font font, Material stone, Material light, float[] xs, float[] zs, bool[] reserve)
    {
        GameObject arena = new GameObject("Arena");
        arena.transform.SetParent(yard, false);
        Material hedge = Flat("Arena_Hedge", new Color(0.2f, 0.36f, 0.2f));
        Material hedgeTop = Flat("Arena_HedgeTop", new Color(0.27f, 0.45f, 0.24f));

        // ---- the hedge ----
        float turn = 360f / ArenaHedges;
        float middle = ArenaRadius + 0.7f;                                           // the middle of a hedge 1.4 m thick
        float length = 2f * middle * Mathf.Tan(Mathf.PI / ArenaHedges) + 0.15f;      // a little long, so the lengths meet
        for (int k = 1; k < ArenaHedges - 1; k++)
        {
            float angle = (k + 0.5f) * turn;
            float rad = angle * Mathf.Deg2Rad;
            float x = Mathf.Sin(rad) * middle;
            float z = HarvesterZ + Mathf.Cos(rad) * middle;
            GameObject piece = Body(PrimitiveType.Cube, "Hedge_" + k.ToString("00"), arena.transform, hedge);
            piece.transform.localPosition = new Vector3(x, Height(x, z) + 1.1f, z);
            piece.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
            piece.transform.localScale = new Vector3(length, 2.2f, 1.4f);
            GameObject top = Body(PrimitiveType.Cube, "HedgeTop_" + k.ToString("00"), arena.transform, hedgeTop);
            top.transform.localPosition = new Vector3(x, Height(x, z) + 2.3f, z);
            top.transform.localRotation = Quaternion.Euler(0f, angle, 0f);
            top.transform.localScale = new Vector3(length, 0.25f, 1.0f);
        }

        // ---- the gate, on the north side: two pillars, a beam and the boss's name ----
        float gateZ = HarvesterZ + Mathf.Cos(turn * Mathf.Deg2Rad) * middle;
        float gateHalf = Mathf.Sin(turn * Mathf.Deg2Rad) * middle;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject pillar = Body(PrimitiveType.Cube, side < 0 ? "GatePillar_West" : "GatePillar_East", arena.transform, stone);
            pillar.transform.localPosition = new Vector3(side * gateHalf, Height(side * gateHalf, gateZ) + 3f, gateZ);
            pillar.transform.localScale = new Vector3(1.8f, 6f, 1.8f);
            GameObject lamp = Body(PrimitiveType.Cube, side < 0 ? "GateLamp_West" : "GateLamp_East", arena.transform, light);
            lamp.transform.localPosition = new Vector3(side * gateHalf, Height(side * gateHalf, gateZ) + 6.2f, gateZ);
            lamp.transform.localScale = new Vector3(0.9f, 0.4f, 0.9f);
        }
        GameObject beam = Body(PrimitiveType.Cube, "GateBeam", arena.transform, stone);
        beam.transform.localPosition = new Vector3(0f, Height(0f, gateZ) + 5.4f, gateZ);
        beam.transform.localScale = new Vector3(gateHalf * 2f + 1.8f, 1.2f, 1.4f);

        GameObject banner = new GameObject("GateSign", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        banner.transform.SetParent(arena.transform, false);
        banner.layer = BodyLayer;
        banner.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        banner.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform bannerRect = banner.GetComponent<RectTransform>();
        bannerRect.sizeDelta = new Vector2(1100f, 260f);
        bannerRect.pivot = new Vector2(0.5f, 0.5f);
        bannerRect.localScale = new Vector3(0.008f, 0.008f, 0.008f);
        bannerRect.localPosition = new Vector3(0f, Height(0f, gateZ) + 5.4f, gateZ + 0.75f);       // on the beam's north face
        bannerRect.localRotation = Quaternion.Euler(0f, 180f, 0f);                                  // read by players coming from the yard
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Text bannerWords = Label("Words", bannerRect, font, centre, centre, Vector2.zero, new Vector2(1100f, 260f), 64, TextAnchor.MiddleCenter);
        bannerWords.gameObject.layer = BodyLayer;
        bannerWords.text = "THE HARVESTER\n<size=36>RAID BOSS  -  12 TO 20 PLAYERS</size>";
        bannerWords.supportRichText = true;

        // ---- the dais under the boss, and a bay for each machine in reserve ----
        GameObject dais = Body(PrimitiveType.Cylinder, "Dais", arena.transform, stone);
        dais.transform.localPosition = new Vector3(0f, Height(0f, HarvesterZ) + 0.02f, HarvesterZ);
        dais.transform.localScale = new Vector3(9f, 0.02f, 9f);
        GameObject daisRing = Body(PrimitiveType.Cylinder, "DaisRing", arena.transform, light);
        daisRing.transform.localPosition = new Vector3(0f, Height(0f, HarvesterZ) + 0.01f, HarvesterZ);
        daisRing.transform.localScale = new Vector3(9.6f, 0.02f, 9.6f);
        // what lies flat on the ground takes telegraphs like the ground, or it would hide them: the Default layer
        dais.layer = 0;
        daisRing.layer = 0;
        for (int i = 0; i < reserve.Length; i++)
        {
            if (!reserve[i]) continue;
            GameObject bay = Body(PrimitiveType.Cylinder, "Bay_" + i.ToString("00"), arena.transform, stone);
            bay.transform.localPosition = new Vector3(xs[i], Height(xs[i], zs[i]) + 0.02f, zs[i]);
            bay.transform.localScale = new Vector3(3.2f, 0.02f, 3.2f);
            GameObject bayLight = Body(PrimitiveType.Cylinder, "BayLight_" + i.ToString("00"), arena.transform, light);
            bayLight.transform.localPosition = new Vector3(xs[i], Height(xs[i], zs[i]) + 0.04f, zs[i]);
            bayLight.transform.localScale = new Vector3(0.9f, 0.02f, 0.9f);
            bay.layer = 0;
            bayLight.layer = 0;
        }

        // ---- the outpost outside the gate: out of the boss's sight, a short walk from the fight ----
        float postZ = gateZ + 8f;
        GameObject post = new GameObject("ArenaOutpost");
        post.transform.SetParent(arena.transform, false);
        post.transform.localPosition = new Vector3(0f, Height(0f, postZ) + 0.05f, postZ);
        post.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);            // facing the gate
        GameObject pad = Body(PrimitiveType.Cylinder, "Pad", post.transform, Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f)));
        pad.transform.localPosition = new Vector3(0f, 0f, 0f);
        pad.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
        return post.transform;
    }

    private static EwEnemies BuildYard(Transform root, Font font, EwTelegraphs telegraphs, out EwDummy[] views, out Transform outpost, out Transform arenaOutpost)
    {
        EwProgramAssets.Ensure(typeof(EwEnemies));
        EwProgramAssets.Ensure(typeof(EwYardReset));

        GameObject yard = new GameObject("Yard");
        yard.transform.SetParent(root, false);
        Material stone = Flat("Warden_Stone", new Color(0.78f, 0.75f, 0.66f));
        Material bronze = Flat("Warden_Bronze", new Color(0.33f, 0.5f, 0.46f));
        Material moss = Flat("Warden_Moss", new Color(0.36f, 0.48f, 0.28f));
        Material steel = Flat("Warden_Steel", new Color(0.5f, 0.52f, 0.55f));
        Material light = Unlit("Warden_Lattice", new Color(0.35f, 0.95f, 0.85f));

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
            EwEnemyTable.PRUNER, EwEnemyTable.PRUNER
        };
        int[] packs = { 0, 0, 0, 0, 1, 2, 2, 3, 3, 3, 4, 4, 4, 4, 4, 4, 4 };
        bool[] reserve = { false, false, false, false, false, false, false, false, false, false, false, true, true, true, true, true, true };
        float[] xs = { -18f, -15f, -12f, -9f, 16f, 2f, 2f, 0f, -6f, 6f, 0f, -22f, 22f, -22f, 22f, -14f, 14f };
        float[] zs = { -60f, -62f, -60f, -62f, -64f, -96f, -90f, -130f, -127f, -127f, HarvesterZ, HarvesterZ + 10f, HarvesterZ + 10f, HarvesterZ - 10f, HarvesterZ - 10f, HarvesterZ - 23f, HarvesterZ - 23f };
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
            GameObject go;
            if (kind == EwEnemyTable.MOWER) go = MowerBody(wardens.transform, name, xs[i], zs[i], stone, bronze, steel, light);
            else if (kind == EwEnemyTable.SPRINKLER) go = SprinklerBody(wardens.transform, name, xs[i], zs[i], stone, bronze, steel, light);
            else
            {
                // the Groundskeeper and the Harvester are the Pruner's frame, larger, with a repair arm
                bool great = kind == EwEnemyTable.GROUNDSKEEPER || kind == EwEnemyTable.HARVESTER;
                float scale = kind == EwEnemyTable.HARVESTER ? 2.8f : (kind == EwEnemyTable.GROUNDSKEEPER ? 1.65f : 1f);
                go = PrunerBody(wardens.transform, name, xs[i], zs[i], scale, great, stone, bronze, steel, light, moss);
            }
            EwDummy d = go.AddUdonSharpComponent<EwDummy>();
            d.title = names[kind];
            d.body = go.transform.Find("Body");
            d.disposition = EwDummy.Hostile;
            d.rank = parties[kind] >= 10 ? 5 : ranks[kind];        // built for a raid: the big bar at the top of the screen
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
        GameObject pad = Body(PrimitiveType.Cylinder, "Pad", post.transform, Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f)));
        pad.transform.localPosition = new Vector3(0f, 0f, 0f);
        pad.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
        outpost = post.transform;

        // ---- the Reset post ----
        GameObject reset = new GameObject("ResetPost");
        reset.transform.SetParent(yard.transform, false);
        reset.transform.localPosition = new Vector3(-4f, Height(-4f, YardGateZ), YardGateZ);
        BoxCollider box = reset.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.55f, 0f);
        box.size = new Vector3(0.36f, 1.1f, 0.36f);
        GameObject resetPost = Body(PrimitiveType.Cube, "Post", reset.transform, Flat("Switch_Post", new Color(0.2f, 0.2f, 0.24f)));
        resetPost.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        resetPost.transform.localScale = new Vector3(0.3f, 1.0f, 0.3f);
        GameObject resetCap = Body(PrimitiveType.Cylinder, "Cap", reset.transform, Unlit("Reset_Cap", new Color(0.94f, 0.38f, 0.3f)));
        resetCap.transform.localPosition = new Vector3(0f, 1.03f, 0f);
        resetCap.transform.localScale = new Vector3(0.22f, 0.03f, 0.22f);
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

        arenaOutpost = BuildArena(yard.transform, font, stone, light, xs, zs, reserve);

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
        GameObject gem = Body(PrimitiveType.Cube, "Gem", marker.transform, Unlit("Downed_Gem", new Color(0.94f, 0.38f, 0.3f)));
        gem.transform.localPosition = new Vector3(0f, 2.35f, 0f);
        gem.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        gem.transform.localScale = new Vector3(0.22f, 0.22f, 0.22f);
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
