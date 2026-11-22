using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The Pattern Store: the arena of Ledger and Lapse, the custodians (design document, section 15).
///
/// A raid boss's arena is built around its boss. The custodians are processes of the Lattice
/// that keep and erase the patterns Arrivals are reprinted from, so their arena is a round hall
/// of pattern racks inside a Lattice spire: a light for every stored Arrival around the wall, a
/// core hanging over a well in the middle, a dais for each custodian, sockets where relays will
/// rise, the Erasure gauge on the west wall, and two lifts down to the Print Floor, a long hall
/// of print cradles that ends at the Reclaimer's mouth.
///
/// It is built like the Granary: telegraphs are drawn on the floor tiles alone, an unseen copy
/// of the wall keeps players in, and no prop has a collider. The Print Floor stands 180 m to
/// the south, not underneath, so that what hits everyone in the hall does not reach it.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const float StoreX = -300f;              // the middle of the hall, far to the west of the Granary
    private const float StoreZ = -420f;
    private const float StoreRadius = 64f;            // 128 m across, twice the first plan, by the owner's rule for raid arenas
    private const float StoreDais = 32f;             // each custodian stands this far north or south of the middle
    private const float PrintZ = -600f;              // the middle of the Print Floor: more than 80 m beyond the hall's south wall
    private const float StoreGateX = 18f;            // its gate stands beside the Granary's at the end of the yard
    private static Transform StoreOutpost;

    /// <summary>A custodian: a tall slab of dark glass that hovers, with a lit core and two bands. They differ only in the colour of their light.</summary>
    private static GameObject CustodianBody(Transform under, string name, float x, float z, Material shell, Material trim, Material glow)
    {
        Transform b = WardenRoot(under, name, x, z);
        GearPart(PrimitiveType.Cube, "Slab", b, shell, new Vector3(0f, 3.4f, 0f), new Vector3(2.2f, 5.2f, 1.1f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Core", b, glow, new Vector3(0f, 3.8f, 0.52f), new Vector3(0.9f, 2.4f, 0.12f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "CoreBack", b, glow, new Vector3(0f, 3.8f, -0.52f), new Vector3(0.5f, 1.4f, 0.12f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "BandHigh", b, trim, new Vector3(0f, 5.5f, 0f), new Vector3(2.7f, 0.3f, 1.6f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "BandLow", b, trim, new Vector3(0f, 1.5f, 0f), new Vector3(2.7f, 0.3f, 1.6f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Foot", b, glow, new Vector3(0f, 0.45f, 0f), new Vector3(1.2f, 0.12f, 1.2f), new Vector3(0f, 45f, 0f));
        GearPart(PrimitiveType.Cube, "Crown", b, shell, new Vector3(0f, 6.6f, 0f), new Vector3(1.0f, 1.0f, 1.0f), new Vector3(45f, 0f, 45f));
        return b.parent.gameObject;
    }

    /// <summary>A flat disc or ring on the floor that takes telegraphs like the floor, moved to a place in the hall.</summary>
    private static void FloorMark(Transform hall, string name, Material material, float r0, float r1, int panels, float x, float z)
    {
        GameObject go = ShellPart(hall, name, material, r0, 0.02f, r1, 0.02f, panels);
        go.layer = 0;
        go.transform.localPosition = new Vector3(x, 0f, z);
    }

    private static void BuildPatternStore(Transform yard, Font font, EwEnemies manager, Material stone, Material steel, Material light)
    {
        ShellAsset = Folder + "/PatternStore.asset";
        if (AssetDatabase.LoadMainAssetAtPath(ShellAsset) != null) AssetDatabase.DeleteAsset(ShellAsset);

        Material slate = Flat("Store_Slate", new Color(0.13f, 0.15f, 0.2f));
        Material slate2 = Flat("Store_Slate2", new Color(0.17f, 0.2f, 0.26f));
        Material dark = Flat("Store_Dark", new Color(0.05f, 0.06f, 0.09f));
        Material rack = Flat("Store_Rack", new Color(0.09f, 0.11f, 0.16f));
        Material glass = Unlit("Store_Glass", new Color(0.6f, 0.92f, 1f));
        Material amber = Unlit("Store_Amber", new Color(1f, 0.77f, 0.18f));
        Material red = Unlit("Store_Red", new Color(0.94f, 0.38f, 0.3f));
        float wall = StoreRadius;

        GameObject hall = new GameObject("PatternStore");
        hall.transform.SetParent(yard, false);
        hall.transform.localPosition = new Vector3(StoreX, 0f, StoreZ);
        Transform a = hall.transform;

        // ---- the floor: a slab to stand on and 8 m tiles for telegraphs, laid like memory cells ----
        GameObject slab = new GameObject("FloorCollider");
        slab.transform.SetParent(a, false);
        slab.layer = 0;
        BoxCollider slabBox = slab.AddComponent<BoxCollider>();
        slabBox.center = new Vector3(0f, -1f, 0f);
        slabBox.size = new Vector3(wall * 2f + 24f, 2f, wall * 2f + 24f);
        GameObject floor = new GameObject("Floor");
        floor.transform.SetParent(a, false);
        int reach = Mathf.CeilToInt(wall / 8f);
        for (int iz = -reach; iz <= reach; iz++)
        {
            for (int ix = -reach; ix <= reach; ix++)
            {
                float nearX = Mathf.Max(Mathf.Abs(ix * 8f) - 4f, 0f);
                float nearZ = Mathf.Max(Mathf.Abs(iz * 8f) - 4f, 0f);
                if (nearX * nearX + nearZ * nearZ >= (wall + 0.6f) * (wall + 0.6f)) continue;
                GameObject tile = Body(PrimitiveType.Quad, "Tile_" + (ix + reach).ToString("00") + "_" + (iz + reach).ToString("00"), floor.transform, ((ix + iz) & 1) == 0 ? slate : slate2);
                tile.layer = 0;
                tile.transform.localPosition = new Vector3(ix * 8f, 0f, iz * 8f);
                tile.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tile.transform.localScale = new Vector3(8f, 8f, 1f);
            }
        }
        // the tracks that run round the hall, the core well in the middle, and a dais for each custodian
        FloorMark(a, "Track_Inner", light, wall * 0.3f, wall * 0.3f + 0.25f, 32, 0f, 0f);
        FloorMark(a, "Track_Mid", light, wall * 0.7f, wall * 0.7f + 0.25f, 48, 0f, 0f);
        FloorMark(a, "Track_Outer", light, wall - 2.2f, wall - 1.95f, 48, 0f, 0f);
        FloorMark(a, "Well", dark, 0f, 8f, 16, 0f, 0f);
        FloorMark(a, "WellRim", glass, 8f, 8.5f, 16, 0f, 0f);
        FloorMark(a, "Dais_Ledger", stone, 0f, 6f, 8, 0f, StoreDais);
        FloorMark(a, "DaisRim_Ledger", amber, 6f, 6.5f, 8, 0f, StoreDais);
        FloorMark(a, "Dais_Lapse", stone, 0f, 6f, 8, 0f, -StoreDais);
        FloorMark(a, "DaisRim_Lapse", red, 6f, 6.5f, 8, 0f, -StoreDais);

        // ---- the walls: a steel foot, the drum of pattern racks, a crown, the roof, and the glass spire above it ----
        ShellPart(a, "WallFoot", steel, wall - 0.5f, 0f, wall - 0.5f, 2f, 32);
        ShellPart(a, "FootLedge", steel, wall - 0.5f, 2f, wall, 2f, 32);
        ShellPart(a, "Racks", rack, wall, 2f, wall, 26f, 32);
        ShellPart(a, "Crown", stone, wall, 26f, wall, 28f, 32);
        ShellPart(a, "Roof", dark, wall, 28f, 10f, 56f, 32);
        ShellPart(a, "Spire", glass, 10f, 56f, 0.8f, 110f, 8);
        GameObject keep = new GameObject("WallCollider");
        keep.transform.SetParent(a, false);
        keep.layer = 0;
        Mesh keepMesh = Shell("WallCollider", wall - 0.5f, -1f, wall - 0.5f, 30f, 32);
        AssetDatabase.AddObjectToAsset(keepMesh, ShellAsset);
        keep.AddComponent<MeshCollider>().sharedMesh = keepMesh;
        GameObject outside = Body(PrimitiveType.Cylinder, "Outside", a, rack);
        outside.transform.localPosition = new Vector3(0f, 14f, 0f);
        outside.transform.localScale = new Vector3(wall * 2f + 3f, 14f, wall * 2f + 3f);

        // the racks: a divider between every two panels, and four rows of lights, one for each stored Arrival.
        // Most are the Lattice's own colour; a few are amber, kept by Ledger, and a few red, marked by Lapse
        for (int k = 0; k < 64; k++)
        {
            Prop(a, "Divider_" + k.ToString("00"), dark, k * 5.625f, wall - 0.25f, 14f, new Vector3(0.3f, 24f, 0.5f));
            float angle = (k + 0.5f) * 5.625f;
            for (int row = 0; row < 4; row++)
            {
                // none in the lowest row where the way in and the lifts stand
                if (row == 0 && (Mathf.Abs(angle - 90f) < 6f || Mathf.Abs(angle - 270f) < 22f)) continue;
                int pick = (k * 7 + row * 13) % 11;
                Prop(a, "Pattern_" + k.ToString("00") + "_" + row, pick == 0 ? red : (pick < 3 ? amber : light), angle, wall - 0.12f, 6f + row * 5f, new Vector3(2.4f, 0.35f, 0.15f));
            }
        }

        // ---- the core: a shaft of light from the spire down to a point over the well, with three halos ----
        GameObject core = Body(PrimitiveType.Cylinder, "Core", a, glass);
        core.transform.localPosition = new Vector3(0f, 36f, 0f);
        core.transform.localScale = new Vector3(2.2f, 20f, 2.2f);
        GameObject tip = Body(PrimitiveType.Cube, "CoreTip", a, glass);
        tip.transform.localPosition = new Vector3(0f, 15f, 0f);
        tip.transform.localRotation = Quaternion.Euler(45f, 0f, 45f);
        tip.transform.localScale = new Vector3(3f, 3f, 3f);
        for (int k = 0; k < 3; k++)
        {
            float y = 20f + k * 6f;
            float r = 6f + k * 2.4f;
            ShellPart(a, "Halo_" + k + "_In", k == 1 ? amber : light, r, y, r, y + 0.5f, 16);
            ShellPart(a, "Halo_" + k + "_Out", k == 1 ? amber : light, r + 0.2f, y + 0.5f, r + 0.2f, y, 16);
        }

        // ---- sockets where the relays will rise: four to each custodian's side ----
        float[] sockets = { 20f, 50f, 310f, 340f, 130f, 160f, 200f, 230f };
        for (int k = 0; k < sockets.Length; k++)
        {
            float rad = sockets[k] * Mathf.Deg2Rad;
            Vector3 at = new Vector3(Mathf.Sin(rad) * wall * 0.81f, 0f, Mathf.Cos(rad) * wall * 0.81f);
            GameObject plate = Body(PrimitiveType.Cylinder, "Socket_" + k, a, steel);
            plate.layer = 0;
            plate.transform.localPosition = at + new Vector3(0f, 0.04f, 0f);
            plate.transform.localScale = new Vector3(3.2f, 0.04f, 3.2f);
            GameObject eye = Body(PrimitiveType.Cylinder, "SocketEye_" + k, a, k < 4 ? amber : red);
            eye.layer = 0;
            eye.transform.localPosition = at + new Vector3(0f, 0.09f, 0f);
            eye.transform.localScale = new Vector3(1.0f, 0.02f, 1.0f);
        }

        // ---- the Erasure gauge on the west wall: a tall tube that fills from the bottom, and its reading above it ----
        Prop(a, "Gauge_Back", dark, 270f, wall - 0.4f, 17f, new Vector3(5.2f, 14.4f, 0.3f));
        Prop(a, "Gauge_Frame", steel, 270f, wall - 0.3f, 9.6f, new Vector3(6.4f, 0.5f, 0.6f));
        Prop(a, "Gauge_FrameTop", steel, 270f, wall - 0.3f, 24.4f, new Vector3(6.4f, 0.5f, 0.6f));
        GameObject fillPivot = new GameObject("Gauge_Fill");
        fillPivot.transform.SetParent(a, false);
        fillPivot.transform.localPosition = new Vector3(-(wall - 0.62f), 10f, 0f);
        fillPivot.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
        fillPivot.transform.localScale = new Vector3(1f, 0.001f, 1f);
        GameObject fillBar = Body(PrimitiveType.Cube, "Bar", fillPivot.transform, red);
        fillBar.transform.localPosition = new Vector3(0f, 7f, 0f);          // its foot is at the pivot, so it grows upward
        fillBar.transform.localScale = new Vector3(4.2f, 14f, 0.15f);
        GameObject reading = new GameObject("Gauge_Reading", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        reading.transform.SetParent(a, false);
        reading.layer = BodyLayer;
        reading.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        reading.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform readingRect = reading.GetComponent<RectTransform>();
        readingRect.sizeDelta = new Vector2(700f, 300f);
        readingRect.pivot = new Vector2(0.5f, 0.5f);
        readingRect.localScale = new Vector3(0.024f, 0.024f, 0.024f);
        readingRect.localPosition = new Vector3(-(wall - 0.7f), 31f, 0f);
        readingRect.localRotation = Quaternion.Euler(0f, 270f, 0f);           // read from the middle of the hall
        Vector2 centre = new Vector2(0.5f, 0.5f);
        Text readingWords = Label("Words", readingRect, font, centre, centre, Vector2.zero, new Vector2(700f, 300f), 110, TextAnchor.MiddleCenter);
        readingWords.gameObject.layer = BodyLayer;
        readingWords.text = "ERASURE\n0%";
        manager.meterText = readingWords;
        manager.meterFill = fillPivot.transform;

        // ---- the Print Floor: a long hall of print cradles that ends at the Reclaimer's mouth ----
        GameObject print = new GameObject("PrintFloor");
        print.transform.SetParent(yard, false);
        print.transform.localPosition = new Vector3(StoreX, 0f, PrintZ);
        Transform p = print.transform;
        GameObject printSlab = new GameObject("FloorCollider");
        printSlab.transform.SetParent(p, false);
        printSlab.layer = 0;
        BoxCollider printBox = printSlab.AddComponent<BoxCollider>();
        printBox.center = new Vector3(0f, -1f, 0f);
        printBox.size = new Vector3(40f, 2f, 84f);
        for (int iz = -4; iz < 4; iz++)
        {
            for (int ix = -1; ix <= 1; ix++)
            {
                GameObject tile = Body(PrimitiveType.Quad, "Tile_" + (ix + 1).ToString() + "_" + (iz + 4).ToString(), p, ((ix + iz) & 1) == 0 ? slate : slate2);
                tile.layer = 0;
                tile.transform.localPosition = new Vector3(ix * 8f, 0f, iz * 8f + 4f);
                tile.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                tile.transform.localScale = new Vector3(8f, 8f, 1f);
            }
        }
        // four walls and a ceiling to see, and four unseen walls to keep players in
        Vector3[] wallAt = { new Vector3(-12.5f, 5f, 0f), new Vector3(12.5f, 5f, 0f), new Vector3(0f, 5f, 32.5f), new Vector3(0f, 5f, -32.5f) };
        Vector3[] wallSize = { new Vector3(1f, 10f, 66f), new Vector3(1f, 10f, 66f), new Vector3(26f, 10f, 1f), new Vector3(26f, 10f, 1f) };
        for (int k = 0; k < 4; k++)
        {
            GameObject side = Body(PrimitiveType.Cube, "Wall_" + k, p, rack);
            side.transform.localPosition = wallAt[k];
            side.transform.localScale = wallSize[k];
            GameObject block = new GameObject("WallCollider_" + k);
            block.transform.SetParent(p, false);
            block.layer = 0;
            block.transform.localPosition = wallAt[k];
            block.AddComponent<BoxCollider>().size = wallSize[k];
        }
        GameObject ceiling = Body(PrimitiveType.Cube, "Ceiling", p, dark);
        ceiling.transform.localPosition = new Vector3(0f, 10.25f, 0f);
        ceiling.transform.localScale = new Vector3(26f, 0.5f, 66f);
        // twelve print cradles in two rows, like the pads of an outpost, each under a steel arch
        for (int k = 0; k < 12; k++)
        {
            float x = k % 2 == 0 ? -8f : 8f;
            float z = -22f + (k / 2) * 8f;
            GameObject cradle = Body(PrimitiveType.Cylinder, "Cradle_" + k.ToString("00"), p, light);
            cradle.layer = 0;
            cradle.transform.localPosition = new Vector3(x, 0.03f, z);
            cradle.transform.localScale = new Vector3(2.4f, 0.02f, 2.4f);
            GameObject postA = Body(PrimitiveType.Cube, "CradlePostA_" + k.ToString("00"), p, steel);
            postA.transform.localPosition = new Vector3(x, 2f, z - 1.5f);
            postA.transform.localScale = new Vector3(0.3f, 4f, 0.3f);
            GameObject postB = Body(PrimitiveType.Cube, "CradlePostB_" + k.ToString("00"), p, steel);
            postB.transform.localPosition = new Vector3(x, 2f, z + 1.5f);
            postB.transform.localScale = new Vector3(0.3f, 4f, 0.3f);
            GameObject head = Body(PrimitiveType.Cube, "CradleHead_" + k.ToString("00"), p, k % 5 == 0 ? red : glass);
            head.transform.localPosition = new Vector3(x, 4.1f, z);
            head.transform.localScale = new Vector3(0.5f, 0.3f, 3.4f);
        }
        // the Reclaimer's mouth at the south end, where the carriers will take the raid's patterns
        GameObject mouth = Body(PrimitiveType.Cube, "ReclaimerMouth", p, dark);
        mouth.transform.localPosition = new Vector3(0f, 3.5f, -31.8f);
        mouth.transform.localScale = new Vector3(10f, 7f, 0.6f);
        GameObject lip = Body(PrimitiveType.Cube, "ReclaimerLip", p, red);
        lip.transform.localPosition = new Vector3(0f, 7.2f, -31.5f);
        lip.transform.localScale = new Vector3(11f, 0.4f, 0.3f);
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject jaw = Body(PrimitiveType.Cube, side < 0 ? "ReclaimerJaw_West" : "ReclaimerJaw_East", p, red);
            jaw.transform.localPosition = new Vector3(side * 5.3f, 3.5f, -31.5f);
            jaw.transform.localScale = new Vector3(0.4f, 7f, 0.3f);
        }

        // ---- the points players are carried to ----
        GameObject arrive = new GameObject("Arrive");                     // from the yard: the east side of the hall, facing the middle
        arrive.transform.SetParent(a, false);
        arrive.transform.localPosition = new Vector3(wall - 5f, 0.1f, 0f);
        arrive.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
        GameObject liftTop = new GameObject("LiftTop");                   // from the Print Floor: the west side, between the lifts
        liftTop.transform.SetParent(a, false);
        liftTop.transform.localPosition = new Vector3(-(wall - 8f), 0.1f, 0f);
        liftTop.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        GameObject liftBottom = new GameObject("LiftBottom");             // from the hall, by lift or by Unlink: the north end of the Print Floor
        liftBottom.transform.SetParent(p, false);
        liftBottom.transform.localPosition = new Vector3(0f, 0.1f, 25f);
        liftBottom.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        manager.banishPoint = liftBottom.transform;
        manager.printFloor = p;
        manager.printFloorRadius = 45f;

        // ---- the way in on the east side, and the two lifts on the west ----
        Prop(a, "Landing", stone, 90f, wall - 3f, 0.05f, new Vector3(12f, 0.1f, 6f)).layer = 0;
        Prop(a, "Arch_PostL", steel, 90f - Deg(3.8f, wall - 0.7f), wall - 0.7f, 3.5f, new Vector3(1.4f, 7f, 1.6f));
        Prop(a, "Arch_PostR", steel, 90f + Deg(3.8f, wall - 0.7f), wall - 0.7f, 3.5f, new Vector3(1.4f, 7f, 1.6f));
        Prop(a, "Arch_Beam", light, 90f, wall - 0.7f, 7.3f, new Vector3(9.4f, 0.5f, 1.8f));
        float[] lifts = { 262f, 278f };
        for (int k = 0; k < lifts.Length; k++)
        {
            float rad = lifts[k] * Mathf.Deg2Rad;
            Prop(a, "Lift_" + k + "_PostL", steel, lifts[k] - Deg(3f, wall - 0.7f), wall - 0.7f, 3f, new Vector3(0.9f, 6f, 1.4f));
            Prop(a, "Lift_" + k + "_PostR", steel, lifts[k] + Deg(3f, wall - 0.7f), wall - 0.7f, 3f, new Vector3(0.9f, 6f, 1.4f));
            Prop(a, "Lift_" + k + "_Beam", amber, lifts[k], wall - 0.7f, 6.2f, new Vector3(7f, 0.5f, 1.5f));
            Doorway(a, "Lift_" + k, new Vector3(Mathf.Sin(rad) * (wall - 1.1f), 0f, Mathf.Cos(rad) * (wall - 1.1f)), lifts[k], amber, liftBottom.transform, "Take the lift down to the Print Floor");
        }
        Doorway(p, "LiftUp", new Vector3(0f, 0f, 31.6f), 0f, amber, liftTop.transform, "Take the lift up to the Pattern Store");

        // an outpost inside, by the way in
        GameObject post = new GameObject("StoreOutpost");
        post.transform.SetParent(a, false);
        post.transform.localPosition = new Vector3(wall - 3.5f, 0.1f, 3.5f);
        post.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
        GameObject pad = Body(PrimitiveType.Cylinder, "Pad", post.transform, Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f)));
        pad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        pad.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);
        StoreOutpost = post.transform;

        // ---- its gate at the end of the yard, beside the Granary's ----
        GameObject gate = new GameObject("PatternStoreGate");
        gate.transform.SetParent(yard, false);
        gate.transform.localPosition = new Vector3(StoreGateX, Height(StoreGateX, GateZ), GateZ);
        Transform g = gate.transform;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject pillar = Body(PrimitiveType.Cube, side < 0 ? "Pillar_West" : "Pillar_East", g, rack);
            pillar.transform.localPosition = new Vector3(side * 3.6f, 3.2f, 0f);
            pillar.transform.localScale = new Vector3(1.6f, 6.4f, 1.6f);
            GameObject strip = Body(PrimitiveType.Cube, side < 0 ? "Strip_West" : "Strip_East", g, light);
            strip.transform.localPosition = new Vector3(side * 3.6f, 3.2f, 0.82f);
            strip.transform.localScale = new Vector3(0.2f, 5.6f, 0.06f);
        }
        GameObject beam = Body(PrimitiveType.Cube, "Beam", g, rack);
        beam.transform.localPosition = new Vector3(0f, 5.6f, 0f);
        beam.transform.localScale = new Vector3(8.8f, 1.4f, 1.6f);
        GameObject back = Body(PrimitiveType.Cube, "Back", g, dark);
        back.transform.localPosition = new Vector3(0f, 2.5f, -0.6f);
        back.transform.localScale = new Vector3(5.4f, 5f, 0.3f);
        GameObject returned = new GameObject("Return");
        returned.transform.SetParent(g, false);
        returned.transform.localPosition = new Vector3(0f, 0.1f, 5f);
        returned.transform.localRotation = Quaternion.identity;
        Doorway(g, "Doorway", new Vector3(0f, 0f, 0.2f), 0f, glass, arrive.transform, "Enter the Pattern Store: Ledger and Lapse, a raid");
        Doorway(a, "DoorwayBack", new Vector3(wall - 0.9f, 0f, 0f), 90f, glass, returned.transform, "Leave for the Warden yard");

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
        Text bannerWords = Label("Words", bannerRect, font, centre, centre, Vector2.zero, new Vector2(1080f, 170f), 60, TextAnchor.MiddleCenter);
        bannerWords.gameObject.layer = BodyLayer;
        bannerWords.supportRichText = true;
        bannerWords.text = "THE PATTERN STORE\n<size=34>LEDGER AND LAPSE  -  RAID  -  12 TO 20 PLAYERS</size>";

        EditorUtility.SetDirty(manager);
        AssetDatabase.SaveAssets();
    }
}
