using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Deep Lattice: the raid after WildStar's Datascape (design document, "The Deep Lattice").
///
/// It has its own enemy manager, so its sync is apart from the yard's, and it stands far to the
/// east. A gate at the end of the yard leads to the Index, a hub with a door to every room:
/// the three Steward vortexes, Rootrot's hall, the Forecaster's weather office, the Unfiling,
/// the Dry Garden and PROCTOR's Examination Hall, with the Maze that PROCTOR punches players
/// into. Every boss room is a round arena 128 m across inside a cylindrical wall, reached by
/// teleport, and dressed for its boss, by the owner's rule.
///
/// Like the other arenas: telegraphs are drawn on the floor tiles alone, an unseen copy of the
/// wall keeps players in, and no prop has a collider. The rooms stand 300 m apart, so what hits
/// everyone in one never reaches the next.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const float DeepX = 900f;                // the Index, and the point the raid's enemies are measured from
    private const float DeepZ = -600f;
    private const float DeepRadius = 64f;            // 128 m across, as every raid arena
    private const float DeepStep = 300f;             // from one room's middle to the next
    private const float DeepGateX = -18f;            // its gate stands beside the Granary's, on the other side from the Pattern Store's
    private static List<Transform> DeepOutposts;

    /// <summary>A Steward: a tall column with a lit heart, a tilted halo and a crown. The six differ in colour.</summary>
    private static GameObject StewardBody(Transform under, string name, float x, float z, Material shell, Material trim, Material glow)
    {
        Transform b = WardenRoot(under, name, x, z);
        GearPart(PrimitiveType.Cube, "Column", b, shell, new Vector3(0f, 3.2f, 0f), new Vector3(1.7f, 5.4f, 1.7f), new Vector3(0f, 45f, 0f));
        GearPart(PrimitiveType.Cube, "Heart", b, glow, new Vector3(0f, 3.9f, 0f), new Vector3(1.9f, 1.3f, 1.9f), new Vector3(0f, 45f, 0f));
        GearPart(PrimitiveType.Cube, "Skirt", b, trim, new Vector3(0f, 0.8f, 0f), new Vector3(2.8f, 0.4f, 2.8f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Halo", b, trim, new Vector3(0f, 6.4f, 0f), new Vector3(3.6f, 0.18f, 3.6f), new Vector3(14f, 45f, 0f));
        GearPart(PrimitiveType.Cube, "Crown", b, glow, new Vector3(0f, 7.3f, 0f), new Vector3(0.8f, 0.8f, 0.8f), new Vector3(45f, 0f, 45f));
        b.parent.localPosition = new Vector3(x, 0f, z);
        return b.parent.gameObject;
    }

    /// <summary>An eye: a dark frame round a lit lens on a mast. PROCTOR, the Unfiling and the Forecaster are eyes of different sizes and colours.</summary>
    private static GameObject EyeBody(Transform under, string name, float x, float z, float scale, Material shell, Material trim, Material glow)
    {
        Transform b = WardenRoot(under, name, x, z);
        GearPart(PrimitiveType.Cube, "Mast", b, trim, new Vector3(0f, 1.6f, 0f), new Vector3(0.7f, 3.2f, 0.7f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Frame", b, shell, new Vector3(0f, 4.6f, 0f), new Vector3(4.2f, 4.2f, 1.0f), new Vector3(0f, 0f, 45f));
        GearPart(PrimitiveType.Cube, "Lens", b, glow, new Vector3(0f, 4.6f, 0.52f), new Vector3(2.0f, 2.0f, 0.1f), new Vector3(0f, 0f, 45f));
        GearPart(PrimitiveType.Cube, "LensBack", b, glow, new Vector3(0f, 4.6f, -0.52f), new Vector3(1.0f, 1.0f, 0.1f), new Vector3(0f, 0f, 45f));
        GearPart(PrimitiveType.Cube, "Brow", b, trim, new Vector3(0f, 7.4f, 0f), new Vector3(5.0f, 0.3f, 1.4f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Foot", b, glow, new Vector3(0f, 0.3f, 0f), new Vector3(1.8f, 0.12f, 1.8f), new Vector3(0f, 45f, 0f));
        b.localScale = new Vector3(scale, scale, scale);
        b.parent.localPosition = new Vector3(x, 0f, z);
        return b.parent.gameObject;
    }

    /// <summary>Words on the wall over a door, read from inside the room.</summary>
    private static void DoorSign(Transform under, Font font, float angle, float radius, float y, string words)
    {
        float rad = angle * Mathf.Deg2Rad;
        GameObject sign = new GameObject("Sign", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        sign.transform.SetParent(under, false);
        sign.layer = BodyLayer;
        sign.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        sign.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform rect = sign.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(900f, 220f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = new Vector3(0.007f, 0.007f, 0.007f);
        rect.localPosition = new Vector3(Mathf.Sin(rad) * radius, y, Mathf.Cos(rad) * radius);
        rect.localRotation = Quaternion.Euler(0f, angle, 0f);          // a canvas reads from the side its forward points away from: here, from the middle of the room
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Text text = Label("Words", rect, font, middle, middle, Vector2.zero, new Vector2(900f, 220f), 54, TextAnchor.MiddleCenter);
        text.gameObject.layer = BodyLayer;
        text.supportRichText = true;
        text.text = words;
    }

    /// <summary>
    /// A round room: a slab to stand on, 8 m floor tiles in two colours that take telegraphs, three
    /// lit tracks, a wall with a foot and a crown, a roof unless it is open to the sky, and an
    /// unseen wall that keeps players in. Returns the room; its middle is its own origin.
    /// </summary>
    private static Transform DeepRoom(Transform under, string name, float x, float z, float radius, float high, bool roofed,
        Material tileA, Material tileB, Material wallMat, Material footMat, Material roofMat, Material line)
    {
        GameObject room = new GameObject(name);
        room.transform.SetParent(under, false);
        room.transform.localPosition = new Vector3(x, 0f, z);
        Transform a = room.transform;

        GameObject slab = new GameObject("FloorCollider");
        slab.transform.SetParent(a, false);
        slab.layer = 0;
        BoxCollider slabBox = slab.AddComponent<BoxCollider>();
        slabBox.center = new Vector3(0f, -1f, 0f);
        slabBox.size = new Vector3(radius * 2f + 24f, 2f, radius * 2f + 24f);
        GameObject floor = new GameObject("Floor");
        floor.transform.SetParent(a, false);
        int reach = Mathf.CeilToInt(radius / 8f);
        for (int iz = -reach; iz <= reach; iz++)
        {
            for (int ix = -reach; ix <= reach; ix++)
            {
                float nearX = Mathf.Max(Mathf.Abs(ix * 8f) - 4f, 0f);
                float nearZ = Mathf.Max(Mathf.Abs(iz * 8f) - 4f, 0f);
                if (nearX * nearX + nearZ * nearZ >= (radius + 0.6f) * (radius + 0.6f)) continue;
                GameObject tile = Body(PrimitiveType.Quad, "Tile_" + (ix + reach).ToString("00") + "_" + (iz + reach).ToString("00"), floor.transform, ((ix + iz) & 1) == 0 ? tileA : tileB);
                tile.layer = 0;
                tile.transform.localPosition = new Vector3(ix * 8f, 0f, iz * 8f);
                tile.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tile.transform.localScale = new Vector3(8f, 8f, 1f);
            }
        }
        FloorMark(a, "Track_Inner", line, radius * 0.3f, radius * 0.3f + 0.25f, 32, 0f, 0f);
        FloorMark(a, "Track_Mid", line, radius * 0.7f, radius * 0.7f + 0.25f, 48, 0f, 0f);
        FloorMark(a, "Track_Outer", line, radius - 2.2f, radius - 1.95f, 48, 0f, 0f);

        ShellPart(a, "WallFoot", footMat, radius - 0.5f, 0f, radius - 0.5f, 2f, 32);
        ShellPart(a, "FootLedge", footMat, radius - 0.5f, 2f, radius, 2f, 32);
        ShellPart(a, "Wall", wallMat, radius, 2f, radius, high, 32);
        ShellPart(a, "Crown", footMat, radius, high, radius, high + 2f, 32);
        if (roofed) ShellPart(a, "Roof", roofMat, radius, high + 2f, radius * 0.12f, high + 2f + radius * 0.4f, 32);
        GameObject keep = new GameObject("WallCollider");
        keep.transform.SetParent(a, false);
        keep.layer = 0;
        Mesh keepMesh = Shell("WallCollider_" + name, radius - 0.5f, -1f, radius - 0.5f, high + 4f, 32);
        AssetDatabase.AddObjectToAsset(keepMesh, ShellAsset);
        keep.AddComponent<MeshCollider>().sharedMesh = keepMesh;
        return a;
    }

    /// <summary>The way into a room and out of it: where players arrive, an outpost beside it, and a door back to the Index on the south wall.</summary>
    private static Transform RoomEntry(Transform room, float radius, Material glow, Transform hubArrive)
    {
        GameObject arrive = new GameObject("Arrive");
        arrive.transform.SetParent(room, false);
        arrive.transform.localPosition = new Vector3(0f, 0.1f, -(radius - 7f));
        arrive.transform.localRotation = Quaternion.identity;                     // facing the middle
        GameObject post = new GameObject("Outpost");
        post.transform.SetParent(room, false);
        post.transform.localPosition = new Vector3(5f, 0.1f, -(radius - 5f));
        post.transform.localRotation = Quaternion.identity;
        GameObject pad = Body(PrimitiveType.Cylinder, "Pad", post.transform, Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f)));
        pad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        pad.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
        DeepOutposts.Add(post.transform);
        Prop(room, "DoorFrame", glow, 180f, radius - 0.7f, 5.2f, new Vector3(7f, 0.5f, 1.5f));
        if (hubArrive != null) Doorway(room, "DoorwayBack", new Vector3(0f, 0f, -(radius - 0.9f)), 180f, glow, hubArrive, "Leave for the Index");
        return arrive.transform;
    }

    /// <summary>Builds the whole raid. Returns its enemy manager, with the views it runs and the outposts players may be reprinted at.</summary>
    private static EwEnemies BuildDeepLattice(Transform root, Font font, EwTelegraphs telegraphs, out EwDummy[] views, out Transform[] outposts)
    {
        ShellAsset = Folder + "/DeepLattice.asset";
        if (AssetDatabase.LoadMainAssetAtPath(ShellAsset) != null) AssetDatabase.DeleteAsset(ShellAsset);
        DeepOutposts = new List<Transform>();

        GameObject deep = new GameObject("DeepLattice");
        deep.transform.SetParent(root, false);
        deep.transform.localPosition = new Vector3(DeepX, 0f, DeepZ);
        Transform d = deep.transform;
        float R = DeepRadius;
        float S = DeepStep;

        // the raid's own palette: ink, ledger paper and the Lattice's cyan, with one colour for each room
        Material ink = Flat("Deep_Ink", new Color(0.07f, 0.08f, 0.12f));
        Material ink2 = Flat("Deep_Ink2", new Color(0.11f, 0.13f, 0.19f));
        Material paper = Flat("Deep_Paper", new Color(0.86f, 0.82f, 0.72f));
        Material paper2 = Flat("Deep_Paper2", new Color(0.78f, 0.74f, 0.64f));
        Material steel = Flat("Warden_Steel", new Color(0.5f, 0.52f, 0.55f));
        Material cyan = Unlit("Deep_Cyan", new Color(0.44f, 0.89f, 1f));
        Material tick = Unlit("Deep_Tick", new Color(0.94f, 0.3f, 0.26f));
        Material amber = Unlit("Store_Amber", new Color(1f, 0.77f, 0.18f));

        // ---- the Index: the hub. A small round reading room with a door to every room of the raid ----
        Transform hub = DeepRoom(d, "Index", 0f, 0f, 26f, 12f, true, ink, ink2, ink2, steel, ink, cyan);
        GameObject hubArrive = new GameObject("Arrive");
        hubArrive.transform.SetParent(hub, false);
        hubArrive.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        hubArrive.transform.localRotation = Quaternion.identity;
        GameObject hubPost = new GameObject("Outpost");
        hubPost.transform.SetParent(hub, false);
        hubPost.transform.localPosition = new Vector3(4f, 0.1f, -4f);
        GameObject hubPad = Body(PrimitiveType.Cylinder, "Pad", hubPost.transform, Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f)));
        hubPad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        hubPad.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
        DeepOutposts.Add(hubPost.transform);
        // a card catalogue round the wall, and the index desk in the middle
        for (int k = 0; k < 16; k++) Prop(hub, "Catalogue_" + k.ToString("00"), k % 2 == 0 ? paper : paper2, k * 22.5f + 11.25f, 24.6f, 3.2f, new Vector3(4.2f, 5.6f, 1.2f));
        FloorMark(hub, "Desk", paper, 3f, 4.2f, 16, 0f, 0f);

        // ---- the rooms: where each stands from the Index, and what its door says ----
        string[] roomNames = { "VortexAlpha", "VortexBeta", "VortexDelta", "RottenHall", "WeatherOffice", "Unfiling", "DryGarden", "ExaminationHall" };
        string[] doorWords =
        {
            "STONE AND EMBER\n<size=30>TWO STEWARDS</size>", "TIDE AND GALE\n<size=30>TWO STEWARDS</size>", "BLOOM AND REASON\n<size=30>TWO STEWARDS</size>",
            "ROOTROT\n<size=30>THE ROTTEN HALL</size>", "THE FORECASTER\n<size=30>THE WEATHER OFFICE</size>", "THE UNFILING\n<size=30>A FLOOR OF DRAWERS</size>",
            "THE WELLKEEPER\n<size=30>THE DRY GARDEN</size>", "PROCTOR\n<size=30>THE EXAMINATION HALL</size>"
        };
        float[] roomX = { -S, 0f, S, -S, 0f, S, -S, S };
        float[] roomZ = { S, S, S, -S, -S, -S, 0f, 0f };
        float[] doorAngle = { 315f, 0f, 45f, 225f, 180f, 135f, 270f, 90f };       // each door faces the way its room lies
        Transform[] rooms = new Transform[roomNames.Length];
        Transform[] arrives = new Transform[roomNames.Length];

        // 0: Stone and Ember. Basalt and standing stones on Stone's side, braziers and a burnt floor on Ember's
        Material basalt = Flat("Deep_Basalt", new Color(0.2f, 0.19f, 0.2f));
        Material basalt2 = Flat("Deep_Basalt2", new Color(0.26f, 0.23f, 0.22f));
        Material emberGlow = Unlit("Deep_Ember", new Color(1f, 0.45f, 0.12f));
        rooms[0] = DeepRoom(d, roomNames[0], roomX[0], roomZ[0], R, 26f, true, basalt, basalt2, basalt, steel, ink, emberGlow);
        for (int k = 0; k < 9; k++) Prop(rooms[0], "Stone_" + k, basalt2, -70f + k * 17.5f, R - 9f - (k % 2) * 4f, 5f, new Vector3(3.4f, 10f + (k % 3) * 3f, 2.6f));
        for (int k = 0; k < 9; k++)
        {
            Prop(rooms[0], "Brazier_" + k, steel, 110f + k * 17.5f, R - 8f, 1.2f, new Vector3(2.2f, 2.4f, 2.2f));
            Prop(rooms[0], "Flame_" + k, emberGlow, 110f + k * 17.5f, R - 8f, 3.2f, new Vector3(1.4f, 1.8f, 1.4f));
        }
        FloorMark(rooms[0], "Hearth", emberGlow, 0f, 3f, 12, 0f, -24f);
        FloorMark(rooms[0], "Cairn", basalt2, 0f, 3f, 6, 0f, 24f);

        // 1: Tide and Gale. A frozen pool, pillars of ice on Tide's side and wind vanes on Gale's
        Material ice = Flat("Deep_Ice", new Color(0.62f, 0.78f, 0.88f));
        Material ice2 = Flat("Deep_Ice2", new Color(0.52f, 0.7f, 0.83f));
        Material frost = Unlit("Deep_Frost", new Color(0.8f, 0.95f, 1f));
        rooms[1] = DeepRoom(d, roomNames[1], roomX[1], roomZ[1], R, 26f, false, ice, ice2, ice2, steel, ink, frost);
        FloorMark(rooms[1], "Pool", frost, 8f, 8.4f, 24, 0f, 0f);
        for (int k = 0; k < 9; k++) Prop(rooms[1], "IcePillar_" + k, frost, -70f + k * 17.5f, R - 7f - (k % 2) * 5f, 6f, new Vector3(2.2f, 12f + (k % 3) * 4f, 2.2f));
        for (int k = 0; k < 9; k++)
        {
            Prop(rooms[1], "VanePole_" + k, steel, 110f + k * 17.5f, R - 6f, 6f, new Vector3(0.3f, 12f, 0.3f));
            Prop(rooms[1], "VaneArm_" + k, paper, 110f + k * 17.5f + 2f, R - 6f, 12.2f, new Vector3(3.6f, 0.25f, 0.8f));
        }

        // 2: Bloom and Reason. An orchard on Bloom's side and logic pylons on Reason's
        Material turf = Flat("Deep_Turf", new Color(0.2f, 0.34f, 0.2f));
        Material turf2 = Flat("Deep_Turf2", new Color(0.16f, 0.29f, 0.18f));
        Material leaf = Flat("Deep_Leaf", new Color(0.36f, 0.62f, 0.3f));
        Material bark = Flat("Deep_Bark", new Color(0.33f, 0.24f, 0.17f));
        Material bloomGlow = Unlit("Deep_Bloom", new Color(0.55f, 1f, 0.5f));
        rooms[2] = DeepRoom(d, roomNames[2], roomX[2], roomZ[2], R, 26f, true, turf, turf2, turf2, steel, ink, bloomGlow);
        for (int k = 0; k < 9; k++)
        {
            Prop(rooms[2], "Trunk_" + k, bark, -70f + k * 17.5f, R - 9f, 3.5f, new Vector3(1.2f, 7f, 1.2f));
            Prop(rooms[2], "Canopy_" + k, leaf, -70f + k * 17.5f, R - 9f, 8.5f, new Vector3(5.5f, 4.5f, 5.5f));
        }
        for (int k = 0; k < 9; k++)
        {
            Prop(rooms[2], "Pylon_" + k, ink, 110f + k * 17.5f, R - 8f, 6f, new Vector3(1.6f, 12f, 1.6f));
            Prop(rooms[2], "PylonLine_" + k, cyan, 110f + k * 17.5f, R - 8.85f, 6f, new Vector3(0.25f, 10f, 0.08f));
        }

        // 3: the Rotten Hall. Five rings, each with two seed cores, and rot creeping in from the door
        Material loam = Flat("Deep_Loam", new Color(0.21f, 0.17f, 0.14f));
        Material loam2 = Flat("Deep_Loam2", new Color(0.25f, 0.2f, 0.15f));
        Material rot = Flat("Deep_Rot", new Color(0.3f, 0.14f, 0.34f));
        Material rotGlow = Unlit("Deep_RotGlow", new Color(0.78f, 0.36f, 1f));
        rooms[3] = DeepRoom(d, roomNames[3], roomX[3], roomZ[3], R, 22f, true, loam, loam2, loam2, steel, rot, rotGlow);
        for (int ring = 0; ring < 5; ring++)
        {
            float rr = 12f + ring * 11f;
            FloorMark(rooms[3], "Ring_" + ring, bloomGlow, rr, rr + 0.3f, 48, 0f, 0f);
            for (int side = 0; side < 2; side++)
            {
                Prop(rooms[3], "SeedCore_" + ring + "_" + side, bloomGlow, 90f + side * 180f, rr, 1.1f, new Vector3(1.4f, 2.2f, 1.4f));
                Prop(rooms[3], "SeedBed_" + ring + "_" + side, bark, 90f + side * 180f, rr, 0.2f, new Vector3(3f, 0.4f, 3f));
            }
        }
        for (int k = 0; k < 14; k++) Prop(rooms[3], "Rot_" + k.ToString("00"), rot, 150f + k * 4.6f, R - 3f - (k % 3) * 2.5f, 1.5f + (k % 4), new Vector3(4f + (k % 3), 3f + (k % 4) * 2f, 3f));

        // 4: the Weather Office. Open to a storm: five round glass floors, weather vanes on the wall and a barometer as tall as it
        Material sky = Flat("Deep_Glass", new Color(0.5f, 0.6f, 0.72f));
        Material sky2 = Flat("Deep_Glass2", new Color(0.44f, 0.54f, 0.67f));
        Material cloud = Unlit("Deep_Cloud", new Color(0.86f, 0.9f, 0.96f));
        Material bolt = Unlit("Deep_Bolt", new Color(1f, 0.95f, 0.5f));
        rooms[4] = DeepRoom(d, roomNames[4], roomX[4], roomZ[4], R, 14f, false, sky, sky2, sky2, steel, ink, bolt);
        FloorMark(rooms[4], "Floor_Mid", cloud, 15.6f, 16f, 32, 0f, 0f);
        for (int k = 0; k < 4; k++) FloorMark(rooms[4], "Floor_" + k, cloud, 15.6f, 16f, 32, Mathf.Sin(k * Mathf.PI * 0.5f + 0.785f) * 38f, Mathf.Cos(k * Mathf.PI * 0.5f + 0.785f) * 38f);
        for (int k = 0; k < 16; k++)
        {
            Prop(rooms[4], "VanePole_" + k.ToString("00"), steel, k * 22.5f + 11.25f, R - 1.5f, 9f, new Vector3(0.35f, 18f, 0.35f));
            Prop(rooms[4], "VaneArm_" + k.ToString("00"), k % 2 == 0 ? bolt : paper, k * 22.5f + 12.5f, R - 1.5f, 18.4f, new Vector3(4f, 0.3f, 1f));
        }
        Prop(rooms[4], "Barometer", ink, 0f, R - 1.2f, 12f, new Vector3(5f, 24f, 1.2f));
        Prop(rooms[4], "BarometerGlass", cloud, 0f, R - 1.9f, 12f, new Vector3(1.2f, 20f, 0.2f));
        for (int k = 0; k < 10; k++) Prop(rooms[4], "Cloud_" + k, cloud, k * 36f, R + 14f + (k % 3) * 9f, 30f + (k % 4) * 8f, new Vector3(26f, 6f, 12f));

        // 5: the Unfiling. A floor of drawers over a dark well, filing cabinets round the wall and a shelter wall on the north side
        rooms[5] = DeepRoom(d, roomNames[5], roomX[5], roomZ[5], R, 24f, true, paper, paper2, ink2, steel, ink, cyan);
        FloorMark(rooms[5], "Well", ink, 0f, 6f, 16, 0f, 0f);
        FloorMark(rooms[5], "WellRim", tick, 6f, 6.4f, 16, 0f, 0f);
        for (int k = 0; k < 24; k++) Prop(rooms[5], "Cabinet_" + k.ToString("00"), k % 3 == 0 ? paper2 : ink2, k * 15f + 7.5f, R - 2.2f, 5f + (k % 2) * 2f, new Vector3(6f, 10f + (k % 2) * 4f, 3f));
        for (int k = -2; k <= 2; k++) Prop(rooms[5], "Shelter_" + (k + 2), steel, k * 7f, R - 14f, 3f, new Vector3(7f, 6f, 1f));

        // 6: the Dry Garden. Sand under a white sky, dead irrigation rings, dry wells, dunes and the mirage walls that hid the way
        Material sand = Flat("Deep_Sand", new Color(0.84f, 0.73f, 0.5f));
        Material sand2 = Flat("Deep_Sand2", new Color(0.79f, 0.67f, 0.44f));
        Material mirage = Unlit("Deep_Mirage", new Color(0.98f, 0.94f, 0.82f));
        rooms[6] = DeepRoom(d, roomNames[6], roomX[6], roomZ[6], R, 10f, false, sand, sand2, sand2, steel, ink, mirage);
        FloorMark(rooms[6], "Irrigation_1", steel, 22f, 22.5f, 40, 0f, 0f);
        FloorMark(rooms[6], "Irrigation_2", steel, 42f, 42.5f, 48, 0f, 0f);
        for (int k = 0; k < 6; k++)
        {
            Prop(rooms[6], "Well_" + k, steel, k * 60f + 30f, 32f, 0.6f, new Vector3(3f, 1.2f, 3f));
            Prop(rooms[6], "WellDry_" + k, ink, k * 60f + 30f, 32f, 1.22f, new Vector3(2.2f, 0.05f, 2.2f));
            Prop(rooms[6], "Mirage_" + k, mirage, k * 60f, 50f, 4f, new Vector3(14f, 8f, 0.2f));
        }
        for (int k = 0; k < 12; k++) Prop(rooms[6], "Dune_" + k.ToString("00"), sand2, k * 30f + 15f, R - 5f, 1.5f + (k % 3), new Vector3(16f, 3f + (k % 3) * 2f, 7f));

        // 7: the Examination Hall. PROCTOR's round desk, rows of exam desks, a lamp over the middle and four sealed side rooms
        rooms[7] = DeepRoom(d, roomNames[7], roomX[7], roomZ[7], R, 28f, true, ink, ink2, ink2, steel, ink, cyan);
        ShellPart(rooms[7], "RoundDesk", paper, R - 6f, 1.3f, R - 2f, 1.3f, 48);
        ShellPart(rooms[7], "RoundDeskFront", paper2, R - 6f, 0f, R - 6f, 1.3f, 48);
        for (int k = 0; k < 24; k++) Prop(rooms[7], "ExamDesk_" + k.ToString("00"), paper2, k * 15f + 7.5f, 44f, 0.5f, new Vector3(2.4f, 1f, 1.4f));
        Prop(rooms[7], "LampArm", steel, 0f, 0f, 44f, new Vector3(0.5f, 12f, 0.5f));
        Prop(rooms[7], "Lamp", amber, 0f, 0f, 37f, new Vector3(9f, 1f, 9f));
        Material[] roomGlow = { Unlit("Deep_RoomGreen", new Color(0.4f, 0.95f, 0.45f)), Unlit("Deep_RoomBlue", new Color(0.35f, 0.6f, 1f)), Unlit("Deep_RoomYellow", new Color(1f, 0.9f, 0.3f)), tick };
        float[] roomAt = { 45f, 135f, 225f, 315f };
        for (int k = 0; k < 4; k++)
        {
            Prop(rooms[7], "SideRoomFrame_" + k, ink, roomAt[k], R - 0.8f, 5f, new Vector3(9f, 10f, 1.2f));
            Prop(rooms[7], "SideRoomSeal_" + k, roomGlow[k], roomAt[k], R - 1.45f, 4.6f, new Vector3(6f, 8f, 0.12f));
        }

        // the doors: each room's way back, and the Index's eight doors with a sign over each
        for (int k = 0; k < rooms.Length; k++)
        {
            arrives[k] = RoomEntry(rooms[k], R, cyan, hubArrive.transform);
            float rad = doorAngle[k] * Mathf.Deg2Rad;
            Doorway(hub, "Door_" + roomNames[k], new Vector3(Mathf.Sin(rad) * 25.1f, 0f, Mathf.Cos(rad) * 25.1f), doorAngle[k], cyan, arrives[k], "Enter: " + doorWords[k].Substring(0, doorWords[k].IndexOf('\n')));
            DoorSign(hub, font, doorAngle[k], 25.2f, 6.6f, doorWords[k]);
        }

        // ---- the Maze: where PROCTOR's Phase Punch sends its target. A small dark room with one way back to the hall ----
        Transform maze = DeepRoom(d, "Maze", S + 260f, 0f, 20f, 10f, true, ink, ink2, ink, steel, ink, tick);
        for (int k = 0; k < 8; k++) Prop(maze, "Baffle_" + k, ink2, k * 45f, 9f + (k % 2) * 5f, 2.5f, new Vector3(7f, 5f, 0.6f));
        GameObject mazeArrive = new GameObject("Arrive");
        mazeArrive.transform.SetParent(maze, false);
        mazeArrive.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        Doorway(maze, "WayBack", new Vector3(0f, 0f, 19.1f), 0f, cyan, arrives[7], "Find the way back to the Examination Hall");
        DoorSign(maze, font, 0f, 19.2f, 5.6f, "THE WAY BACK");

        // ---- the gate at the end of the yard, and the door home from the Index ----
        GameObject gate = new GameObject("DeepLatticeGate");
        gate.transform.SetParent(root, false);
        gate.transform.localPosition = new Vector3(DeepGateX, Height(DeepGateX, GateZ), GateZ);
        Transform g = gate.transform;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject pillar = Body(PrimitiveType.Cube, side < 0 ? "Pillar_West" : "Pillar_East", g, ink);
            pillar.transform.localPosition = new Vector3(side * 3.6f, 3.2f, 0f);
            pillar.transform.localScale = new Vector3(1.6f, 6.4f, 1.6f);
            GameObject strip = Body(PrimitiveType.Cube, side < 0 ? "Strip_West" : "Strip_East", g, cyan);
            strip.transform.localPosition = new Vector3(side * 3.6f, 3.2f, 0.82f);
            strip.transform.localScale = new Vector3(0.2f, 5.6f, 0.06f);
        }
        GameObject beam = Body(PrimitiveType.Cube, "Beam", g, ink);
        beam.transform.localPosition = new Vector3(0f, 5.6f, 0f);
        beam.transform.localScale = new Vector3(8.8f, 1.4f, 1.6f);
        GameObject back = Body(PrimitiveType.Cube, "Back", g, paper);
        back.transform.localPosition = new Vector3(0f, 2.5f, -0.6f);
        back.transform.localScale = new Vector3(5.4f, 5f, 0.3f);
        GameObject returned = new GameObject("Return");
        returned.transform.SetParent(g, false);
        returned.transform.localPosition = new Vector3(0f, 0.1f, 5f);
        Doorway(g, "Doorway", new Vector3(0f, 0f, 0.2f), 0f, cyan, hubArrive.transform, "Enter the Deep Lattice: a raid of eight rooms");
        Doorway(hub, "DoorHome", new Vector3(Mathf.Sin(22.5f * Mathf.Deg2Rad) * 25.1f, 0f, Mathf.Cos(22.5f * Mathf.Deg2Rad) * 25.1f), 22.5f, amber, returned.transform, "Leave for the Warden yard");
        DoorSign(hub, font, 22.5f, 25.2f, 3.2f, "<size=30>THE WAY OUT</size>");
        GameObject banner = new GameObject("GateSign", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        banner.transform.SetParent(g, false);
        banner.layer = BodyLayer;
        banner.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        banner.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform bannerRect = banner.GetComponent<RectTransform>();
        bannerRect.sizeDelta = new Vector2(1080f, 170f);
        bannerRect.pivot = new Vector2(0.5f, 0.5f);
        bannerRect.localScale = new Vector3(0.008f, 0.008f, 0.008f);
        bannerRect.localPosition = new Vector3(0f, 5.6f, 0.85f);
        bannerRect.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Vector2 mid = new Vector2(0.5f, 0.5f);
        Text bannerWords = Label("Words", bannerRect, font, mid, mid, Vector2.zero, new Vector2(1080f, 170f), 60, TextAnchor.MiddleCenter);
        bannerWords.gameObject.layer = BodyLayer;
        bannerWords.supportRichText = true;
        bannerWords.text = "THE DEEP LATTICE\n<size=34>EIGHT ROOMS  -  RAID  -  12 TO 20 PLAYERS</size>";

        // ---- the enemies. Each room is one pack; what a boss calls is held in reserve until it does ----
        int ST = EwEnemyTable.STEWARD_STONE, EM = EwEnemyTable.STEWARD_EMBER, TI = EwEnemyTable.STEWARD_TIDE, GA = EwEnemyTable.STEWARD_GALE;
        int BL = EwEnemyTable.STEWARD_BLOOM, RE = EwEnemyTable.STEWARD_REASON, ES = EwEnemyTable.BLOOM_ESSENCE;
        int RO = EwEnemyTable.ROOTROT, PA = EwEnemyTable.ROT_PARASITE, RA = EwEnemyTable.ROT_RAVAGER, MA = EwEnemyTable.ROT_MAULER;
        int FO = EwEnemyTable.FORECASTER, WS = EwEnemyTable.WEATHER_STATION, UN = EwEnemyTable.UNFILING, FP = EwEnemyTable.FILING_PILLAR, DD = EwEnemyTable.DATA_DEVOURER;
        int WK = EwEnemyTable.WELLKEEPER, SR = EwEnemyTable.SAND_REAPER, PR = EwEnemyTable.PROCTOR, HH = EwEnemyTable.HOLO_HAND;
        int[] kinds = { ST, EM, TI, GA, BL, RE, ES, ES, RO, PA, PA, PA, RA, MA, MA, FO, WS, WS, WS, UN, FP, FP, FP, FP, DD, DD, DD, WK, SR, SR, SR, PR, HH, HH };
        int[] packs = { 0, 0, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 5, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7 };
        int[] roomOf = { 0, 0, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 5, 5, 5, 5, 6, 6, 6, 6, 7, 7, 7 };
        // where each stands in its room, as metres east and north of the room's middle
        float[] offX = { 0f, 0f, 0f, 0f, 0f, 0f, -12f, 12f, 0f, -30f, 0f, 30f, 0f, -44f, 44f, 0f, 0f, 34.6f, -34.6f, 0f, 31f, 31f, -31f, -31f, 0f, 26f, -26f, 0f, 0f, 31f, -31f, 0f, -12f, 12f };
        float[] offZ = { 24f, -24f, 24f, -24f, 24f, -24f, 40f, 40f, 20f, 40f, 50f, 40f, 44f, 20f, 20f, 0f, 40f, -20f, -20f, 0f, 31f, -31f, 31f, -31f, 30f, -15f, -15f, 10f, 36f, -18f, -18f, 10f, 14f, 14f };
        bool[] reserve = new bool[kinds.Length];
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

        GameObject wardens = new GameObject("Wardens");
        wardens.transform.SetParent(d, false);
        GameObject managerObject = new GameObject("Enemies");
        managerObject.transform.SetParent(d, false);
        EwEnemies manager = managerObject.AddUdonSharpComponent<EwEnemies>();

        // each Steward's own colours: shell and light
        Color[] stewardShell = { new Color(0.3f, 0.28f, 0.27f), new Color(0.3f, 0.12f, 0.08f), new Color(0.3f, 0.5f, 0.62f), new Color(0.8f, 0.84f, 0.88f), new Color(0.18f, 0.36f, 0.2f), new Color(0.1f, 0.12f, 0.2f) };
        Color[] stewardGlow = { new Color(0.85f, 0.8f, 0.7f), new Color(1f, 0.45f, 0.12f), new Color(0.5f, 0.85f, 1f), new Color(0.9f, 1f, 1f), new Color(0.55f, 1f, 0.5f), new Color(0.44f, 0.89f, 1f) };
        string[] stewardKey = { "Stone", "Ember", "Tide", "Gale", "Bloom", "Reason" };

        views = new EwDummy[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            int kind = kinds[i];
            // a boss built for a group stands ready; everything else in a raid room waits for its call
            reserve[i] = parties[kind] < 10;
            float x = roomX[roomOf[i]] + offX[i];
            float z = roomZ[roomOf[i]] + offZ[i];
            string name = names[kind] + " " + (i + 1);
            GameObject go;
            if (kind >= ST && kind <= RE)
            {
                int s = kind - ST;
                go = StewardBody(wardens.transform, name, x, z, Flat("Deep_Steward_" + stewardKey[s], stewardShell[s]), steel, Unlit("Deep_StewardGlow_" + stewardKey[s], stewardGlow[s]));
            }
            else if (kind == PR) go = EyeBody(wardens.transform, name, x, z, 1.5f, ink, paper, tick);
            else if (kind == UN) go = EyeBody(wardens.transform, name, x, z, 1.8f, ink, steel, cyan);
            else if (kind == FO) go = EyeBody(wardens.transform, name, x, z, 1.3f, sky2, steel, bolt);
            else if (kind == RO) go = PrunerBody(wardens.transform, name, x, z, 2.8f, true, rot, bark, steel, rotGlow, leaf);
            else if (kind == WK) go = PrunerBody(wardens.transform, name, x, z, 2.4f, true, sand2, steel, steel, mirage, sand);
            else if (kind == RA || kind == HH || kind == SR) go = PrunerBody(wardens.transform, name, x, z, 1.3f, false, kind == SR ? sand2 : ink2, steel, steel, kind == RA ? rotGlow : (kind == SR ? mirage : tick), kind == RA ? rot : ink);
            else if (kind == WS || kind == FP) go = SprinklerBody(wardens.transform, name, x, z, kind == WS ? sky2 : paper2, steel, steel, kind == WS ? bolt : tick);
            else go = MowerBody(wardens.transform, name, x, z, kind == ES ? leaf : (kind == DD ? ink2 : rot), steel, steel, kind == ES ? bloomGlow : (kind == DD ? cyan : rotGlow));
            go.transform.localPosition = new Vector3(x, 0f, z);

            EwDummy view = go.AddUdonSharpComponent<EwDummy>();
            view.title = names[kind];
            view.body = go.transform.Find("Body");
            view.disposition = EwDummy.Hostile;
            view.rank = parties[kind] >= 10 ? 5 : ranks[kind];
            // of two Stewards the first fills the first bar and its partner the second
            view.raidSlot = (kind == EM || kind == GA || kind == RE) ? 1 : 0;
            view.level = levels[kind];
            view.maxHealth = healths[kind];
            view.armor = armors[kind];
            view.radius = radii[kind];
            view.noticeRange = notices[kind];
            view.armorPips = pips[kind];
            view.phases = phases[kind];
            view.attack = 0;
            view.net = manager;
            view.netIndex = i;
            BuildPlate(go, view, font);
            EditorUtility.SetDirty(view);
            views[i] = view;
        }

        // a Reset post in the Index, for testing: it sends every room back to how it began
        GameObject reset = new GameObject("ResetPost");
        reset.transform.SetParent(hub, false);
        reset.transform.localPosition = new Vector3(-4f, 0f, -4f);
        BoxCollider resetBox = reset.AddComponent<BoxCollider>();
        resetBox.center = new Vector3(0f, 0.55f, 0f);
        resetBox.size = new Vector3(0.36f, 1.1f, 0.36f);
        GameObject resetPost = Body(PrimitiveType.Cube, "Post", reset.transform, Flat("Switch_Post", new Color(0.2f, 0.2f, 0.24f)));
        resetPost.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        resetPost.transform.localScale = new Vector3(0.3f, 1.0f, 0.3f);
        GameObject resetCap = Body(PrimitiveType.Cylinder, "Cap", reset.transform, tick);
        resetCap.transform.localPosition = new Vector3(0f, 1.03f, 0f);
        resetCap.transform.localScale = new Vector3(0.22f, 0.03f, 0.22f);
        EwYardReset resetScript = reset.AddUdonSharpComponent<EwYardReset>();
        resetScript.enemies = manager;
        EditorUtility.SetDirty(resetScript);

        manager.telegraphs = telegraphs;
        manager.views = views;
        manager.kinds = kinds;
        manager.packs = packs;
        manager.reserve = reserve;
        manager.groundLayers = ReceivingLayers;
        manager.banishPoint = mazeArrive.transform;
        // here Feedback wears off, so the players who break casts take turns; there is no Print Floor to clear it
        manager.feedbackFades = 20f;
        EditorUtility.SetDirty(manager);
        AssetDatabase.SaveAssets();

        outposts = DeepOutposts.ToArray();
        return manager;
    }
}
