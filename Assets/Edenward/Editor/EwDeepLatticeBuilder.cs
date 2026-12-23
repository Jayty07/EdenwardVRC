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
    private const float DeepStep = 280f;             // from one cell of the raid's grid to the next: far enough that what fills one room never reaches another
    private const float HallWide = 16f;              // half the width of a trash hall
    private const float HallLong = 56f;              // half its length
    private const float DeepGateX = -18f;            // its gate stands beside the Granary's, on the other side from the Pattern Store's
    private static List<Transform> DeepOutposts;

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
    /// A round room from its kit: painted floor tiles that take telegraphs, lit tracks, sixteen pieces of
    /// wall, a roof unless it is open to the sky, and an unseen wall that keeps players in. Returns the
    /// room; its middle is its own origin. high is the height of the wall in the kit's model.
    /// </summary>
    private static Transform DeepRoom(Transform under, string name, string kit, float x, float z, float radius, float high, bool roofed, string tileA, string tileB)
    {
        GameObject room = new GameObject(name);
        room.transform.SetParent(under, false);
        room.transform.localPosition = new Vector3(x, 0f, z);
        Transform a = room.transform;
        bool maze = name == "Maze";
        RoundFloor(a, radius, tileA, tileB, false);
        partsStatic = true;
        Put(a, kit, maze ? "MazeTracks" : "Tracks", "Tracks", Vector3.zero, 0f, 1f).layer = 0;
        RoundWall(a, kit, maze ? "MazeWall" : "Wall");
        if (roofed && !maze) RoundWall(a, kit, "Roof");
        partsStatic = false;
        KeepIn(a, "WallCollider_" + name, radius - 0.5f, high + 4f);
        return a;
    }

    /// <summary>The frame a doorway of the raid stands in.</summary>
    private static void Portal(Transform room, float angle, float radius, float wide = 1f)
    {
        bool was = partsStatic;
        partsStatic = true;
        Prop(room, "Exam", "Portal", "DoorFrame", angle, radius, 0f, new Vector3(wide, 1f, 1f));
        partsStatic = was;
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
        ReprintPad(post.transform, 0f);
        DeepOutposts.Add(post.transform);
        Portal(room, 180f, radius - 0.7f);
        Portal(room, 0f, radius - 0.7f);
        if (hubArrive != null) Doorway(room, "DoorwayBack", new Vector3(0f, 0f, -(radius - 0.9f)), 180f, glow, hubArrive, "Leave for the Index");
        return arrive.transform;
    }

    /// <summary>Builds the whole raid. Returns its enemy manager, with the views it runs and the outposts players may be reprinted at.</summary>
    private static EwEnemies[] BuildDeepLattice(Transform root, Font font, EwTelegraphs telegraphs, EwEnemies yard, out EwDummy[] views, out Transform[] outposts)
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

        // the doors' colours: open, sealed, and the way out
        Material cyan = DoorLight("Open", new Color(0.44f, 0.89f, 1f));
        Material tick = DoorLight("Sealed", new Color(0.94f, 0.3f, 0.26f));
        Material amber = DoorLight("Amber", new Color(1f, 0.77f, 0.18f));

        // ---- the Index: the hub. A small round reading room with a door to every room of the raid ----
        Transform hub = DeepRoom(d, "Index", "Index", 0f, 0f, 26f, 12f, true, "InkA", "InkB");
        GameObject hubArrive = new GameObject("Arrive");
        hubArrive.transform.SetParent(hub, false);
        hubArrive.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        hubArrive.transform.localRotation = Quaternion.identity;
        GameObject hubPost = new GameObject("Outpost");
        hubPost.transform.SetParent(hub, false);
        hubPost.transform.localPosition = new Vector3(4f, 0.1f, -4f);
        ReprintPad(hubPost.transform, -0.08f);
        DeepOutposts.Add(hubPost.transform);
        // a card catalogue round the wall, and the index desk in the middle
        partsStatic = true;
        for (int k = 0; k < 16; k++)
        {
            float angle = k * 22.5f + 11.25f;
            Prop(hub, "Index", "Catalogue", "Catalogue_" + k.ToString("00"), angle, 24.4f, 0f, new Vector3(0.8f, 1f, 1f));       // narrow enough to clear the doors' frames
        }
        Put(hub, "Index", "Desk", "Desk", Vector3.zero, 0f, 1f).layer = 0;
        partsStatic = false;

        // ---- the rooms: where each stands from the Index, and what its door says ----
        // the raid is laid out on a grid of cells, five by five, with the Index in the middle. Rooms and halls are
        // joined by doors that carry players, so where a cell lies only has to keep it clear of its neighbours
        string[] roomNames = { "VortexAlpha", "VortexBeta", "VortexDelta", "RottenHall", "WeatherOffice", "Unfiling", "DryGarden", "ExaminationHall" };
        float[] roomX = { -S, 2f * S, -2f * S, 0f, -2f * S, 2f * S, -2f * S, 2f * S };
        float[] roomZ = { S, 2f * S, -2f * S, -2f * S, 2f * S, 0f, 0f, -S };
        Transform[] rooms = new Transform[roomNames.Length];
        Transform[] arrives = new Transform[roomNames.Length];

        // every room is a kit of its own from Tools/art/make_arenas.py. Its props stand at the wall, none where the way in is
        // 0: Stone and Ember. Basalt and standing stones on Stone's side, braziers and a burnt floor on Ember's
        rooms[0] = DeepRoom(d, roomNames[0], "Ember", roomX[0], roomZ[0], R, 26f, true, "BasaltA", "BasaltB");
        partsStatic = true;
        for (int k = 0; k < 9; k++)
        {
            if (k == 4) continue;
            Prop(rooms[0], "Ember", "Menhir", "Stone_" + k, -70f + k * 17.5f, R - 9f - (k % 2) * 4f, 0f, new Vector3(1f, 0.8f + (k % 3) * 0.25f, 1f));
            Prop(rooms[0], "Ember", "Brazier", "Brazier_" + k, 110f + k * 17.5f, R - 8f);
        }
        Put(rooms[0], "Ember", "Hearth", "Hearth", new Vector3(0f, 0f, -24f), 0f, 1f).layer = 0;
        Put(rooms[0], "Ember", "Cairn", "Cairn", new Vector3(0f, 0f, 24f), 0f, 1f).layer = 0;

        // 1: Tide and Gale. A frozen pool, pillars of ice on Tide's side and wind vanes on Gale's
        rooms[1] = DeepRoom(d, roomNames[1], "Tide", roomX[1], roomZ[1], R, 26f, false, "IceA", "IceB");
        partsStatic = true;
        for (int k = 0; k < 9; k++)
        {
            if (k == 4) continue;
            Prop(rooms[1], "Tide", "IcePillar", "IcePillar_" + k, -70f + k * 17.5f, R - 7f - (k % 2) * 5f, 0f, new Vector3(1f, 0.9f + (k % 3) * 0.3f, 1f));
            Prop(rooms[1], "Tide", "Vane", "Vane_" + k, 110f + k * 17.5f, R - 6f);
        }

        // 2: Bloom and Reason. An orchard on Bloom's side and logic pylons on Reason's
        rooms[2] = DeepRoom(d, roomNames[2], "Bloom", roomX[2], roomZ[2], R, 26f, true, "TurfA", "TurfB");
        partsStatic = true;
        for (int k = 0; k < 9; k++)
        {
            if (k == 4) continue;
            Prop(rooms[2], "Bloom", "Tree", "Tree_" + k, -70f + k * 17.5f, R - 9f, 0f, new Vector3(1f, 0.92f + (k % 3) * 0.1f, 1f));
            Prop(rooms[2], "Bloom", "Pylon", "Pylon_" + k, 110f + k * 17.5f, R - 8f);
        }

        // 3: the Rotten Hall. Five rings, each with two seed cores, and rot creeping in from the door
        rooms[3] = DeepRoom(d, roomNames[3], "Rot", roomX[3], roomZ[3], R, 22f, true, "LoamA", "LoamB");
        partsStatic = true;
        Put(rooms[3], "Rot", "Rings", "Rings", Vector3.zero, 0f, 1f).layer = 0;
        for (int ring = 0; ring < 5; ring++)
        {
            for (int side = 0; side < 2; side++) Prop(rooms[3], "Rot", "SeedCore", "SeedCore_" + ring + "_" + side, 90f + side * 180f, 12f + ring * 11f);
        }
        for (int k = 0; k < 14; k++)
        {
            float grown = 0.85f + (k % 4) * 0.25f;
            // none across the door itself
            float angle = 150f + k * 4.6f;
            if (Mathf.Abs(angle - 180f) < 5f) continue;
            Prop(rooms[3], "Rot", "Growth", "Rot_" + k.ToString("00"), angle, R - 3f - (k % 3) * 2.5f, 0f, new Vector3(grown, grown, grown));
        }

        // 4: the Weather Office. Open to a storm: five round glass floors, weather vanes on the wall and a barometer as tall as it
        rooms[4] = DeepRoom(d, roomNames[4], "Weather", roomX[4], roomZ[4], R, 14f, false, "GlassA", "GlassB");
        partsStatic = true;
        Put(rooms[4], "Weather", "Dial", "Floor_Mid", Vector3.zero, 0f, 1f).layer = 0;
        for (int k = 0; k < 4; k++) Put(rooms[4], "Weather", "Dial", "Floor_" + k, new Vector3(Mathf.Sin(k * Mathf.PI * 0.5f + 0.785f) * 38f, 0f, Mathf.Cos(k * Mathf.PI * 0.5f + 0.785f) * 38f), 0f, 1f).layer = 0;
        for (int k = 0; k < 16; k++) Prop(rooms[4], "Weather", "Mast", "Vane_" + k.ToString("00"), k * 22.5f + 11.25f, R - 2.4f);
        Prop(rooms[4], "Weather", "Barometer", "Barometer", 45f, R - 1.4f);
        for (int k = 0; k < 10; k++) Prop(rooms[4], "Weather", "Cloud", "Cloud_" + k, k * 36f, R + 14f + (k % 3) * 9f, 30f + (k % 4) * 8f, Vector3.one * (0.9f + (k % 3) * 0.2f));

        // 5: the Unfiling. A floor of drawers over a dark well, filing cabinets round the wall and a shelter wall on the east side
        rooms[5] = DeepRoom(d, roomNames[5], "Files", roomX[5], roomZ[5], R, 24f, true, "PaperA", "PaperB");
        partsStatic = true;
        Put(rooms[5], "Files", "Well", "Well", Vector3.zero, 0f, 1f).layer = 0;
        for (int k = 0; k < 24; k++) Prop(rooms[5], "Files", "Cabinet", "Cabinet_" + k.ToString("00"), k * 15f + 7.5f, R - 2.2f, 0f, new Vector3(1f, 1f + (k % 2) * 0.4f, 1f));
        for (int k = -2; k <= 2; k++) Prop(rooms[5], "Files", "Shelter", "Shelter_" + (k + 2), 90f + k * 8.4f, R - 14f);

        // 6: the Dry Garden. Sand under a white sky, dead irrigation rings, dry wells, dunes and the mirage walls that hid the way
        rooms[6] = DeepRoom(d, roomNames[6], "Garden", roomX[6], roomZ[6], R, 10f, false, "SandA", "SandB");
        partsStatic = true;
        Put(rooms[6], "Garden", "Irrigation", "Irrigation", Vector3.zero, 0f, 1f).layer = 0;
        for (int k = 0; k < 6; k++)
        {
            Prop(rooms[6], "Garden", "Well", "Well_" + k, k * 60f + 30f, 32f);
            Prop(rooms[6], "Garden", "Mirage", "Mirage_" + k, k * 60f, 50f);
        }
        for (int k = 0; k < 12; k++) Prop(rooms[6], "Garden", "Dune", "Dune_" + k.ToString("00"), k * 30f + 15f, R - 5f, 0f, new Vector3(1f, 0.8f + (k % 3) * 0.35f, 1f));

        // 7: the Examination Hall. PROCTOR's round desk, rows of exam desks, a lamp over the middle and four sealed side rooms
        rooms[7] = DeepRoom(d, roomNames[7], "Exam", roomX[7], roomZ[7], R, 28f, true, "InkA", "InkB");
        partsStatic = true;
        for (int k = 0; k < 16; k++)
        {
            // the desk has a gap at the way in and at the way on, and one in front of each side room
            if (k % 8 == 0 || k == 2 || k == 6 || k == 10 || k == 14) continue;
            Put(rooms[7], "Exam", "RoundDesk", "RoundDesk_" + k.ToString("00"), Vector3.zero, k * 22.5f, 1f);
        }
        for (int k = 0; k < 24; k++) Prop(rooms[7], "Exam", "ExamDesk", "ExamDesk_" + k.ToString("00"), k * 15f + 7.5f, 44f);
        Put(rooms[7], "Exam", "Lamp", "Lamp", Vector3.zero, 0f, 1f);
        string[] seals = { "SealGreen", "SealBlue", "SealYellow", "SealRed" };
        float[] roomAt = { 45f, 135f, 225f, 315f };
        for (int k = 0; k < 4; k++) Prop(rooms[7], "Exam", seals[k], "SideRoom_" + k, roomAt[k], R - 0.9f);
        partsStatic = false;

        for (int k = 0; k < rooms.Length; k++) arrives[k] = RoomEntry(rooms[k], R, cyan, hubArrive.transform);

        // ---- the Maze: where PROCTOR's Phase Punch sends its target. A small dark room with one way back to the hall ----
        Transform maze = DeepRoom(d, "Maze", "Exam", 2f * S, -2f * S, 20f, 10f, true, "InkA", "InkB");
        partsStatic = true;
        for (int k = 0; k < 8; k++) Prop(maze, "Exam", "Baffle", "Baffle_" + k, k * 45f, 9f + (k % 2) * 5f);
        Portal(maze, 0f, 19.3f);
        partsStatic = false;
        GameObject mazeArrive = new GameObject("Arrive");
        mazeArrive.transform.SetParent(maze, false);
        mazeArrive.transform.localPosition = new Vector3(0f, 0.1f, 0f);
        Doorway(maze, "WayBack", new Vector3(0f, 0f, 19.1f), 0f, cyan, arrives[7], "Find the way back to the Examination Hall");
        DoorSign(maze, font, 0f, 19.2f, 5.6f, "THE WAY BACK");

        // ---- the halls: the wings between the rooms, where the trash stands. Each is a long hall dressed for its wing ----
        string[] hallNames = { "Dunes", "FrozenStacks", "Stormwalk", "CardRows", "CinderShelves", "SeedTerraces", "TiltedRooms", "UpperRing" };
        float[] hallX = { -S, -2f * S, -S, S, 2f * S, 0f, -S, S };
        float[] hallZ = { 0f, S, 2f * S, 0f, S, -S, -2f * S, -S };
        string[] hallKit = { "Garden", "Tide", "Weather", "Files", "Ember", "Bloom", "Exam", "Exam" };
        string[] hallTile = { "Sand", "Ice", "Glass", "Paper", "Basalt", "Turf", "Ink", "Ink" };
        string[] hallProp = { "HallProp", "HallProp", "HallProp", "HallProp", "HallProp", "HallProp", "HallTilt", "HallStack" };
        Transform[] halls = new Transform[hallNames.Length];
        Transform[] hallArrives = new Transform[hallNames.Length];
        for (int h = 0; h < halls.Length; h++)
        {
            halls[h] = DeepHall(d, hallNames[h], hallKit[h], hallX[h], hallZ[h], hallTile[h]);
            // what lines its walls: dunes, frozen shelves, storm coils, card cabinets, burnt shelves, planting beds, tilted frames, index stacks
            partsStatic = true;
            for (int k = 0; k < 7; k++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float tall = (3f + ((k + h) % 3) * 2.5f) / 5.5f;               // the model is 5.5 m tall
                    // the painted side of a west prop faces east, and an east one's is turned to face west
                    Vector3 turn = new Vector3(0f, side < 0 ? 0f : 180f, 0f);
                    if (h == 6) turn.z = -8f - k * 3f;                               // the Tilted Rooms: nothing stands straight
                    Put(halls[h], hallKit[h], hallProp[h], "Prop_" + k + (side < 0 ? "_West" : "_East"), new Vector3(side * (HallWide - 2.2f), h == 6 ? 0.4f : 0f, -48f + k * 16f), turn, new Vector3(1f, tall, 1f));
                }
            }
            partsStatic = false;
            hallArrives[h] = HallEntry(halls[h], cyan, hubArrive.transform);
        }

        // ---- the enemies: one manager for each wing and one for the core, so no fight pays for another's sync ----
        int ST = EwEnemyTable.STEWARD_STONE, EM = EwEnemyTable.STEWARD_EMBER, TI = EwEnemyTable.STEWARD_TIDE, GA = EwEnemyTable.STEWARD_GALE;
        int BL = EwEnemyTable.STEWARD_BLOOM, RE = EwEnemyTable.STEWARD_REASON, ES = EwEnemyTable.BLOOM_ESSENCE;
        int RO = EwEnemyTable.ROOTROT, PA = EwEnemyTable.ROT_PARASITE, RA = EwEnemyTable.ROT_RAVAGER, MA = EwEnemyTable.ROT_MAULER;
        int FO = EwEnemyTable.FORECASTER, WS = EwEnemyTable.WEATHER_STATION, UN = EwEnemyTable.UNFILING, FP = EwEnemyTable.FILING_PILLAR, DD = EwEnemyTable.DATA_DEVOURER;
        int WK = EwEnemyTable.WELLKEEPER, SR = EwEnemyTable.SAND_REAPER, PR = EwEnemyTable.PROCTOR, HH = EwEnemyTable.HOLO_HAND;
        int DS = EwEnemyTable.DUNE_STALKER, FB = EwEnemyTable.FROST_BOULDER, FR = EwEnemyTable.FROSTBINDER, IX = EwEnemyTable.INDEXER, RD = EwEnemyTable.REDACTOR;
        int GR = EwEnemyTable.GRAND_REDACTOR, SH = EwEnemyTable.SEED_HOUND, BM = EwEnemyTable.BROOD_MATRON, TC = EwEnemyTable.TILT_CONSTRUCT, MP = EwEnemyTable.MEMORY_PROBE;
        string[] wingNames = { "StoneWing", "TideWing", "BloomWing", "Core" };
        List<int>[] kindsOf = new List<int>[4];
        List<int>[] packsOf = new List<int>[4];
        List<float>[] xsOf = new List<float>[4];
        List<float>[] zsOf = new List<float>[4];
        int[] nextPack = new int[4];
        for (int w = 0; w < 4; w++)
        {
            kindsOf[w] = new List<int>();
            packsOf[w] = new List<int>();
            xsOf[w] = new List<float>();
            zsOf[w] = new List<float>();
        }
        // adds one pack to a wing: its kinds, and where each stands from the middle of its room or hall. Returns the pack's number
        System.Func<int, float, float, int[], float[], float[], int> pack = (w, cx, cz, ks, ox, oz) =>
        {
            int number = nextPack[w];
            nextPack[w] = number + 1;
            for (int k = 0; k < ks.Length; k++)
            {
                kindsOf[w].Add(ks[k]);
                packsOf[w].Add(number);
                xsOf[w].Add(cx + ox[k]);
                zsOf[w].Add(cz + oz[k]);
            }
            return number;
        };
        // three in a row across a hall, and where a hall's packs stand along it: far enough apart to be fought one at a time
        float[] row3 = { -5f, 0f, 5f };
        float[] flat3 = { 0f, 0f, 0f };
        // raid trash comes four and five to a pack (code drop 42): a pack is sized for twelve to twenty players
        float[] row4 = { -6f, -2f, 2f, 6f };
        float[] flat4 = { 0f, 0f, 0f, 0f };
        float[] row5 = { -6.4f, -3.2f, 0f, 3.2f, 6.4f };
        float[] flat5 = { 0f, 0f, 0f, 0f, 0f };
        float[] row2 = { -4f, 4f };
        float[] flat2 = { 0f, 0f };
        float[] one = { 0f };
        const float near = -14f, mid = 14f, far = 42f;

        // the Stone wing: the Dunes, the Dry Garden, the Frozen Stacks, the Weather Office, the Stormwalk, Stone and Ember
        int dunesA = pack(0, hallX[0], hallZ[0] + near, new int[] { DS, DS, DS, DS, DS }, row5, flat5);
        int dunesB = pack(0, hallX[0], hallZ[0] + far, new int[] { DS, DS, DS, DS }, row4, flat4);
        int wellkeeper = pack(0, roomX[6], roomZ[6], new int[] { WK, SR, SR, SR }, new float[] { 0f, 0f, 31f, -31f }, new float[] { 10f, 36f, -18f, -18f });
        int stacksA = pack(0, hallX[1], hallZ[1] + near, new int[] { FB, FB }, row2, flat2);
        int stacksB = pack(0, hallX[1], hallZ[1] + mid, new int[] { FB, FB }, row2, flat2);
        int frostbinder = pack(0, hallX[1], hallZ[1] + far, new int[] { FR }, one, one);
        int forecaster = pack(0, roomX[4], roomZ[4], new int[] { FO, WS, WS, WS }, new float[] { 0f, 0f, 34.6f, -34.6f }, new float[] { 0f, 40f, -20f, -20f });
        int stormwalk = pack(0, hallX[2], hallZ[2] + mid, new int[] { IX, IX, IX, IX }, row4, flat4);
        int stoneEmber = pack(0, roomX[0], roomZ[0], new int[] { ST, EM }, flat2, new float[] { 24f, -24f });

        // the Tide wing: the Card Rows, the Unfiling, the Cinder Shelves, Tide and Gale
        int cardsA = pack(1, hallX[3], hallZ[3] + near, new int[] { IX, IX, IX, IX }, row4, flat4);
        int cardsB = pack(1, hallX[3], hallZ[3] + far, new int[] { IX, RD, IX, IX }, row4, flat4);
        int unfiling = pack(1, roomX[5], roomZ[5], new int[] { UN, FP, FP, FP, FP, DD, DD, DD }, new float[] { 0f, 31f, 31f, -31f, -31f, 0f, 26f, -26f }, new float[] { 0f, 31f, -31f, 31f, -31f, 30f, -15f, -15f });
        int cinderA = pack(1, hallX[4], hallZ[4] + near, new int[] { IX, RD, RD, IX }, row4, flat4);
        int cinderB = pack(1, hallX[4], hallZ[4] + mid, new int[] { RD, IX, RD }, row3, flat3);
        int grandRedactor = pack(1, hallX[4], hallZ[4] + far, new int[] { GR }, one, one);
        int tideGale = pack(1, roomX[1], roomZ[1], new int[] { TI, GA }, flat2, new float[] { 24f, -24f });

        // the Bloom wing: the Seed Terraces, the Rotten Hall, the Tilted Rooms, Bloom and Reason
        int terracesA = pack(2, hallX[5], hallZ[5] + near, new int[] { SH, SH, SH, SH, SH }, row5, flat5);
        int terracesB = pack(2, hallX[5], hallZ[5] + mid, new int[] { SH, SH, SH, SH, SH }, row5, flat5);
        int broodMatron = pack(2, hallX[5], hallZ[5] + far, new int[] { SH, BM, SH }, row3, flat3);
        int rootrot = pack(2, roomX[3], roomZ[3], new int[] { RO, PA, PA, PA, RA, MA, MA }, new float[] { 0f, -30f, 0f, 30f, 0f, -44f, 44f }, new float[] { 20f, 40f, 50f, 40f, 44f, 20f, 20f });
        int tiltedA = pack(2, hallX[6], hallZ[6] + near, new int[] { TC, TC }, row2, flat2);
        int tiltedB = pack(2, hallX[6], hallZ[6] + far, new int[] { TC, TC }, row2, flat2);
        int bloomReason = pack(2, roomX[2], roomZ[2], new int[] { BL, RE, ES, ES }, new float[] { 0f, 0f, -12f, 12f }, new float[] { 24f, -24f, 40f, 40f });

        // the core: the Upper Ring and the Examination Hall
        int ringA = pack(3, hallX[7], hallZ[7] + near, new int[] { IX, RD, TC, IX }, row4, flat4);
        int memoryProbe = pack(3, hallX[7], hallZ[7] + far, new int[] { MP }, one, one);
        int proctor = pack(3, roomX[7], roomZ[7], new int[] { PR, HH, HH }, new float[] { 0f, -12f, 12f }, new float[] { 10f, 14f, 14f });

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
        // each Steward's own colours: shell and light
        EwEnemies[] managers = new EwEnemies[4];
        List<EwDummy> everyView = new List<EwDummy>();
        for (int w = 0; w < 4; w++)
        {
            GameObject wardens = new GameObject("Wardens_" + wingNames[w]);
            wardens.transform.SetParent(d, false);
            GameObject managerObject = new GameObject("Enemies_" + wingNames[w]);
            managerObject.transform.SetParent(d, false);
            EwEnemies manager = managerObject.AddUdonSharpComponent<EwEnemies>();
            int count = kindsOf[w].Count;
            int[] kinds = kindsOf[w].ToArray();
            int[] packs = packsOf[w].ToArray();
            bool[] reserve = new bool[count];
            EwDummy[] wingViews = new EwDummy[count];
            // a pack with a raid boss in it is that boss's fight: everything else in it waits for the boss's call
            bool[] bossPack = new bool[nextPack[w]];
            for (int i = 0; i < count; i++)
            {
                if (parties[kinds[i]] >= 10) bossPack[packs[i]] = true;
            }
            for (int i = 0; i < count; i++)
            {
                int kind = kinds[i];
                reserve[i] = bossPack[packs[i]] && parties[kind] < 10;
                float x = xsOf[w][i];
                float z = zsOf[w][i];
                string name = names[kind] + " " + (w + 1) + "-" + (i + 1);
                GameObject go = EnemyBody(wardens.transform, name, kind, x, z);
                go.transform.localPosition = new Vector3(x, 0f, z);

                EwDummy view = go.AddUdonSharpComponent<EwDummy>();
                view.title = names[kind];
                view.body = go.transform.Find("Body");
                view.disposition = EwDummy.Hostile;
                // only a boss built for a raid has the big bar: a mini-boss and the trash keep their plates
                view.rank = (ranks[kind] == EwEnemyTable.RANK_BOSS && parties[kind] >= 10) ? 5 : ranks[kind];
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
                wingViews[i] = view;
                everyView.Add(view);
            }
            manager.telegraphs = telegraphs;
            manager.views = wingViews;
            manager.kinds = kinds;
            manager.packs = packs;
            manager.reserve = reserve;
            manager.groundLayers = ReceivingLayers;
            // in a raid what is killed stays dead until the Reset post, and Feedback wears off so the breakers take turns
            manager.stayDead = true;
            manager.feedbackFades = 20f;
            if (w == 3) manager.banishPoint = mazeArrive.transform;
            EditorUtility.SetDirty(manager);
            managers[w] = manager;
        }

        // ---- the gate at the end of the yard, with the test key beside it ----
        GameObject gate = new GameObject("DeepLatticeGate");
        gate.transform.SetParent(root, false);
        gate.transform.localPosition = new Vector3(DeepGateX, Height(DeepGateX, GateZ), GateZ);
        Transform g = gate.transform;
        partsStatic = true;
        Put(g, "Exam", "Gate", "Gate", Vector3.zero, 0f, 1f);
        partsStatic = false;
        GameObject returned = new GameObject("Return");
        returned.transform.SetParent(g, false);
        returned.transform.localPosition = new Vector3(0f, 0.1f, 5f);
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
        Vector2 mid2 = new Vector2(0.5f, 0.5f);
        Text bannerWords = Label("Words", bannerRect, font, mid2, mid2, Vector2.zero, new Vector2(1080f, 170f), 60, TextAnchor.MiddleCenter);
        bannerWords.gameObject.layer = BodyLayer;
        bannerWords.supportRichText = true;
        bannerWords.text = "THE DEEP LATTICE\n<size=34>RAID  -  12 TO 20 PLAYERS  -  AFTER THE CUSTODIANS</size>";

        // the test key: a post beside the gate. Using it opens every sealed door of the raid for whoever used it
        GameObject keyPost = new GameObject("TestKey");
        keyPost.transform.SetParent(g, false);
        keyPost.transform.localPosition = new Vector3(-6.5f, 0f, 3f);
        BoxCollider keyBox = keyPost.AddComponent<BoxCollider>();
        keyBox.center = new Vector3(0f, 0.55f, 0f);
        keyBox.size = new Vector3(0.36f, 1.1f, 0.36f);
        LandingPost(keyPost.transform, "PostKey");
        EwTeleporter key = keyPost.AddUdonSharpComponent<EwTeleporter>();
        key.isKey = true;
        EditorUtility.SetDirty(key);

        // ---- the doors, in the raid's order. A sealed door is red until what it waits for is dead ----
        EwEnemies stone = managers[0], tide = managers[1], bloom = managers[2], core = managers[3];
        Vector3 hallOut = new Vector3(0f, 0f, HallLong - 0.9f);
        Vector3 roomOut = new Vector3(0f, 0f, R - 0.9f);
        string after = "Sealed until ";
        // into the raid: the custodians first, as the System Daemons were the Datascape's
        SealedDoor(g, font, "Doorway", new Vector3(0f, 0f, 0.2f), 0f, cyan, tick, hubArrive.transform, "Enter the Deep Lattice", after + "Ledger and Lapse are dead", "",
            0f, 0f, new EwEnemies[] { yard }, new int[] { 5 }, key);
        Doorway(hub, "DoorHome", new Vector3(Mathf.Sin(45f * Mathf.Deg2Rad) * 25.1f, 0f, Mathf.Cos(45f * Mathf.Deg2Rad) * 25.1f), 45f, amber, returned.transform, "Leave for the Warden yard");
        DoorSign(hub, font, 45f, 25.2f, 6.6f, "THE WAY OUT");
        // the Index: a door to each wing, and the door to PROCTOR that waits for all three pairs of Stewards
        for (int k = 0; k < 5; k++) Portal(hub, k < 4 ? k * 90f : 45f, 25.3f, 0.88f);
        SealedDoor(hub, font, "Door_StoneWing", new Vector3(-25.1f, 0f, 0f), 270f, cyan, tick, hallArrives[0], "Enter the Stone wing", "", "THE STONE WING\n<size=26>THE WELLKEEPER - THE FORECASTER - STONE AND EMBER</size>",
            270f, 25.2f, null, null, key);
        SealedDoor(hub, font, "Door_TideWing", new Vector3(25.1f, 0f, 0f), 90f, cyan, tick, hallArrives[3], "Enter the Tide wing", "", "THE TIDE WING\n<size=26>THE UNFILING - TIDE AND GALE</size>",
            90f, 25.2f, null, null, key);
        SealedDoor(hub, font, "Door_BloomWing", new Vector3(0f, 0f, -25.1f), 180f, cyan, tick, hallArrives[5], "Enter the Bloom wing", "", "THE BLOOM WING\n<size=26>ROOTROT - BLOOM AND REASON</size>",
            180f, 25.2f, null, null, key);
        SealedDoor(hub, font, "Door_Core", new Vector3(0f, 0f, 25.1f), 0f, cyan, tick, hallArrives[7], "Enter the Upper Ring", after + "all six Stewards are dead", "PROCTOR\n<size=26>SEALED UNTIL ALL SIX STEWARDS ARE DEAD</size>",
            0f, 25.2f, new EwEnemies[] { stone, tide, bloom }, new int[] { stoneEmber, tideGale, bloomReason }, key);

        // the Stone wing
        SealedDoor(halls[0], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[6], "Enter the Dry Garden: the Wellkeeper", after + "the Dunes are cleared", "THE DRY GARDEN", 0f, HallLong - 0.2f, new EwEnemies[] { stone, stone }, new int[] { dunesA, dunesB }, key);
        SealedDoor(rooms[6], font, "DoorOn", roomOut, 0f, cyan, tick, hallArrives[1], "Go on to the Frozen Stacks", after + "the Wellkeeper is dead", "THE FROZEN STACKS", 0f, R - 0.8f, new EwEnemies[] { stone }, new int[] { wellkeeper }, key);
        SealedDoor(halls[1], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[4], "Enter the Weather Office: the Forecaster", after + "the Frozen Stacks and the Frostbinder are cleared", "THE WEATHER OFFICE", 0f, HallLong - 0.2f, new EwEnemies[] { stone, stone, stone }, new int[] { stacksA, stacksB, frostbinder }, key);
        SealedDoor(rooms[4], font, "DoorOn", roomOut, 0f, cyan, tick, hallArrives[2], "Go on to the Stormwalk", after + "the Forecaster is dead", "THE STORMWALK", 0f, R - 0.8f, new EwEnemies[] { stone }, new int[] { forecaster }, key);
        SealedDoor(halls[2], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[0], "Enter the vortex: Stone and Ember", after + "the Stormwalk is cleared", "STONE AND EMBER", 0f, HallLong - 0.2f, new EwEnemies[] { stone }, new int[] { stormwalk }, key);
        SealedDoor(rooms[0], font, "DoorOn", roomOut, 0f, cyan, tick, hubArrive.transform, "Return to the Index: the Stone wing is done", after + "Stone and Ember are dead", "BACK TO THE INDEX", 0f, R - 0.8f, new EwEnemies[] { stone }, new int[] { stoneEmber }, key);
        // the Tide wing
        SealedDoor(halls[3], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[5], "Enter the Unfiling", after + "the Card Rows are cleared", "THE UNFILING", 0f, HallLong - 0.2f, new EwEnemies[] { tide, tide }, new int[] { cardsA, cardsB }, key);
        SealedDoor(rooms[5], font, "DoorOn", roomOut, 0f, cyan, tick, hallArrives[4], "Go on to the Cinder Shelves", after + "the Unfiling is dead", "THE CINDER SHELVES", 0f, R - 0.8f, new EwEnemies[] { tide }, new int[] { unfiling }, key);
        SealedDoor(halls[4], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[1], "Enter the vortex: Tide and Gale", after + "the Cinder Shelves and the Grand Redactor are cleared", "TIDE AND GALE", 0f, HallLong - 0.2f, new EwEnemies[] { tide, tide, tide }, new int[] { cinderA, cinderB, grandRedactor }, key);
        SealedDoor(rooms[1], font, "DoorOn", roomOut, 0f, cyan, tick, hubArrive.transform, "Return to the Index: the Tide wing is done", after + "Tide and Gale are dead", "BACK TO THE INDEX", 0f, R - 0.8f, new EwEnemies[] { tide }, new int[] { tideGale }, key);
        // the Bloom wing
        SealedDoor(halls[5], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[3], "Enter the Rotten Hall: Rootrot", after + "the Seed Terraces and the Brood Matron are cleared", "THE ROTTEN HALL", 0f, HallLong - 0.2f, new EwEnemies[] { bloom, bloom, bloom }, new int[] { terracesA, terracesB, broodMatron }, key);
        SealedDoor(rooms[3], font, "DoorOn", roomOut, 0f, cyan, tick, hallArrives[6], "Go on to the Tilted Rooms", after + "Rootrot is dead", "THE TILTED ROOMS", 0f, R - 0.8f, new EwEnemies[] { bloom }, new int[] { rootrot }, key);
        SealedDoor(halls[6], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[2], "Enter the vortex: Bloom and Reason", after + "the Tilted Rooms are cleared", "BLOOM AND REASON", 0f, HallLong - 0.2f, new EwEnemies[] { bloom, bloom }, new int[] { tiltedA, tiltedB }, key);
        SealedDoor(rooms[2], font, "DoorOn", roomOut, 0f, cyan, tick, hubArrive.transform, "Return to the Index: the Bloom wing is done", after + "Bloom and Reason are dead", "BACK TO THE INDEX", 0f, R - 0.8f, new EwEnemies[] { bloom }, new int[] { bloomReason }, key);
        // the core
        SealedDoor(halls[7], font, "DoorOn", hallOut, 0f, cyan, tick, arrives[7], "Enter the Examination Hall: PROCTOR", after + "the Upper Ring and the Memory Probe are cleared", "THE EXAMINATION HALL", 0f, HallLong - 0.2f, new EwEnemies[] { core, core }, new int[] { ringA, memoryProbe }, key);
        SealedDoor(rooms[7], font, "DoorOn", roomOut, 0f, cyan, tick, hubArrive.transform, "Return to the Index: the Deep Lattice is cleared", after + "PROCTOR is dead", "BACK TO THE INDEX", 0f, R - 0.8f, new EwEnemies[] { core }, new int[] { proctor }, key);

        // a Reset post in the Index, for testing: it sends every room and hall back to how it began
        GameObject reset = new GameObject("ResetPost");
        reset.transform.SetParent(hub, false);
        reset.transform.localPosition = new Vector3(-4f, 0f, -4f);
        BoxCollider resetBox = reset.AddComponent<BoxCollider>();
        resetBox.center = new Vector3(0f, 0.55f, 0f);
        resetBox.size = new Vector3(0.36f, 1.1f, 0.36f);
        LandingPost(reset.transform, "PostReset");
        EwYardReset resetScript = reset.AddUdonSharpComponent<EwYardReset>();
        resetScript.enemies = managers[0];
        resetScript.more = new EwEnemies[] { managers[1], managers[2], managers[3] };
        resetScript.words = "Reset the Deep Lattice";
        EditorUtility.SetDirty(resetScript);

        AssetDatabase.SaveAssets();
        views = everyView.ToArray();
        outposts = DeepOutposts.ToArray();
        return managers;
    }

    /// <summary>
    /// A trash hall: 32 m wide and 112 m long, running north. A slab to stand on, floor tiles that
    /// take telegraphs, four walls with unseen copies that keep players in, and a lit line along their
    /// foot. Its middle is its own origin.
    /// </summary>
    private static Transform DeepHall(Transform under, string name, string kit, float x, float z, string tile)
    {
        GameObject hall = new GameObject(name);
        hall.transform.SetParent(under, false);
        hall.transform.localPosition = new Vector3(x, 0f, z);
        Transform a = hall.transform;
        GameObject slab = new GameObject("FloorCollider");
        slab.transform.SetParent(a, false);
        slab.layer = 0;
        BoxCollider slabBox = slab.AddComponent<BoxCollider>();
        slabBox.center = new Vector3(0f, -1f, 0f);
        slabBox.size = new Vector3(HallWide * 2f + 8f, 2f, HallLong * 2f + 8f);
        GameObject floor = new GameObject("Floor");
        floor.transform.SetParent(a, false);
        for (int iz = -7; iz < 7; iz++)
        {
            for (int ix = -2; ix < 2; ix++) FloorTile(floor.transform, "Tile_" + (ix + 2) + "_" + (iz + 7).ToString("00"), tile + (((ix + iz) & 1) == 0 ? "A" : "B"), new Vector3(ix * 8f + 4f, 0f, iz * 8f + 4f));
        }
        // the walls: west, east, south, north. Each is pieces of eight metres to see, with a lit line along its foot, and an unseen box to stop at
        partsStatic = true;
        for (int k = 0; k < 14; k++)
        {
            float at = -HallLong + 4f + k * 8f;
            Put(a, kit, "HallWall", "Wall_West_" + k.ToString("00"), new Vector3(-HallWide, 0f, at), 270f, 1f);
            Put(a, kit, "HallWall", "Wall_East_" + k.ToString("00"), new Vector3(HallWide, 0f, at), 90f, 1f);
        }
        for (int k = 0; k < 4; k++)
        {
            float at = -HallWide + 4f + k * 8f;
            Put(a, kit, "HallWall", "Wall_South_" + k, new Vector3(at, 0f, -HallLong), 180f, 1f);
            Put(a, kit, "HallWall", "Wall_North_" + k, new Vector3(at, 0f, HallLong), 0f, 1f);
        }
        partsStatic = false;
        Vector3[] wallAt = { new Vector3(-(HallWide + 0.5f), 5f, 0f), new Vector3(HallWide + 0.5f, 5f, 0f), new Vector3(0f, 5f, -(HallLong + 0.5f)), new Vector3(0f, 5f, HallLong + 0.5f) };
        Vector3[] wallSize = { new Vector3(1f, 20f, HallLong * 2f + 2f), new Vector3(1f, 20f, HallLong * 2f + 2f), new Vector3(HallWide * 2f + 2f, 20f, 1f), new Vector3(HallWide * 2f + 2f, 20f, 1f) };
        string[] wallName = { "West", "East", "South", "North" };
        for (int k = 0; k < 4; k++)
        {
            GameObject keep = new GameObject("WallCollider_" + wallName[k]);
            keep.transform.SetParent(a, false);
            keep.layer = 0;
            keep.transform.localPosition = wallAt[k];
            keep.AddComponent<BoxCollider>().size = wallSize[k];
        }
        Portal(a, 180f, HallLong - 0.7f);
        Portal(a, 0f, HallLong - 0.7f);
        return a;
    }

    /// <summary>The way into a hall: where players arrive at its south end, an outpost beside it, and a door back to the Index.</summary>
    private static Transform HallEntry(Transform hall, Material glow, Transform hubArrive)
    {
        GameObject arrive = new GameObject("Arrive");
        arrive.transform.SetParent(hall, false);
        arrive.transform.localPosition = new Vector3(0f, 0.1f, -(HallLong - 6f));
        arrive.transform.localRotation = Quaternion.identity;
        GameObject post = new GameObject("Outpost");
        post.transform.SetParent(hall, false);
        post.transform.localPosition = new Vector3(5f, 0.1f, -(HallLong - 5f));
        ReprintPad(post.transform, 0f);
        DeepOutposts.Add(post.transform);
        Doorway(hall, "DoorwayBack", new Vector3(0f, 0f, -(HallLong - 0.9f)), 180f, glow, hubArrive, "Leave for the Index");
        return arrive.transform;
    }

    /// <summary>
    /// A doorway that is sealed until packs of enemies are dead, with a sign over it. With no packs
    /// it is an ordinary door. The key is the test switch that opens it regardless.
    /// </summary>
    private static void SealedDoor(Transform under, Font font, string name, Vector3 at, float yaw, Material openMaterial, Material sealedMaterial, Transform destination,
        string words, string sealedWords, string sign, float signAngle, float signRadius, EwEnemies[] nets, int[] packs, EwTeleporter key)
    {
        bool sealedNow = nets != null && nets.Length > 0;
        Doorway(under, name, at, yaw, sealedNow ? sealedMaterial : openMaterial, destination, words);
        Transform door = under.Find(name);
        EwTeleporter teleporter = door.GetComponent<EwTeleporter>();
        if (sealedNow)
        {
            teleporter.lockNets = nets;
            teleporter.lockPacks = packs;
            teleporter.lockedWords = sealedWords;
            teleporter.panel = door.Find("Panel").GetComponent<MeshRenderer>();
            teleporter.openMaterial = openMaterial;
            teleporter.lockedMaterial = sealedMaterial;
            teleporter.key = key;
            EditorUtility.SetDirty(teleporter);
        }
        if (sign.Length > 0 && signRadius > 0f) DoorSign(under, font, signAngle, signRadius, 6.6f, sign);
    }
}
