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

    private static void BuildPatternStore(Transform yard, Font font, EwEnemies manager)
    {
        ShellAsset = Folder + "/PatternStore.asset";
        if (AssetDatabase.LoadMainAssetAtPath(ShellAsset) != null) AssetDatabase.DeleteAsset(ShellAsset);

        Material glass = DoorLight("Glass", new Color(0.6f, 0.92f, 1f));
        Material amber = DoorLight("Amber", new Color(1f, 0.77f, 0.18f));
        const string K = "Store";
        float wall = StoreRadius;

        GameObject hall = new GameObject("PatternStore");
        hall.transform.SetParent(yard, false);
        hall.transform.localPosition = new Vector3(StoreX, 0f, StoreZ);
        Transform a = hall.transform;
        partsStatic = true;

        // ---- the floor, laid like memory cells, the tracks round it, the core well in the middle, and a dais for each custodian ----
        RoundFloor(a, wall, "SlateA", "SlateB", false);
        Put(a, K, "Tracks", "Tracks", Vector3.zero, 0f, 1f).layer = 0;
        Put(a, K, "Well", "Well", Vector3.zero, 0f, 1f).layer = 0;
        Put(a, K, "DaisLedger", "Dais_Ledger", new Vector3(0f, 0f, StoreDais), 0f, 1f).layer = 0;
        Put(a, K, "DaisLapse", "Dais_Lapse", new Vector3(0f, 0f, -StoreDais), 0f, 1f).layer = 0;

        // ---- the walls: a drum of pattern racks with a light for every stored Arrival, a crown, the roof, and the glass spire above it ----
        RoundWall(a, K, "Wall");
        RoundWall(a, K, "Roof");
        Put(a, K, "Spire", "Spire", Vector3.zero, 0f, 1f);
        Put(a, K, "Outside", "Outside", Vector3.zero, 0f, 1f);
        KeepIn(a, "WallCollider", wall - 0.5f, 30f);

        // ---- the core: a shaft of light from the spire down to a point over the well, with three halos ----
        Put(a, K, "Core", "Core", Vector3.zero, 0f, 1f);

        // ---- sockets where the relays will rise: four to each custodian's side ----
        float[] sockets = { 20f, 50f, 310f, 340f, 130f, 160f, 200f, 230f };
        for (int k = 0; k < sockets.Length; k++) Prop(a, K, k < 4 ? "SocketLedger" : "SocketLapse", "Socket_" + k, sockets[k], wall * 0.81f).layer = 0;

        // ---- the Erasure gauge on the west wall: a tall tube that fills from the bottom, and its reading above it ----
        Prop(a, K, "Gauge", "Gauge", 270f, wall - 0.4f);
        partsStatic = false;
        GameObject fillPivot = new GameObject("Gauge_Fill");
        fillPivot.transform.SetParent(a, false);
        fillPivot.transform.localPosition = new Vector3(-(wall - 0.62f), 10f, 0f);
        fillPivot.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
        fillPivot.transform.localScale = new Vector3(1f, 0.001f, 1f);
        Put(fillPivot.transform, K, "GaugeBar", "Bar", Vector3.zero, 0f, 1f);       // its foot is at the pivot, so it grows upward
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
            for (int ix = -1; ix <= 1; ix++) FloorTile(p, "Tile_" + (ix + 1).ToString() + "_" + (iz + 4).ToString(), ((ix + iz) & 1) == 0 ? "SlateA" : "SlateB", new Vector3(ix * 8f, 0f, iz * 8f + 4f));
        }
        // walls and a ceiling to see, eight metres at a time, and four unseen walls to keep players in
        partsStatic = true;
        for (int k = 0; k < 8; k++)
        {
            float z = k * 8f - 28f;
            Put(p, K, "HallWall", "Wall_West_" + k, new Vector3(-12f, 0f, z), 270f, 1f);
            Put(p, K, "HallWall", "Wall_East_" + k, new Vector3(12f, 0f, z), 90f, 1f);
            Put(p, K, "Ceiling", "Ceiling_" + k, new Vector3(0f, 0f, z), 0f, 1f);
        }
        for (int k = -1; k <= 1; k++)
        {
            Put(p, K, "HallWall", "Wall_North_" + (k + 1), new Vector3(k * 8f, 0f, 32f), 0f, 1f);
            Put(p, K, "HallWall", "Wall_South_" + (k + 1), new Vector3(k * 8f, 0f, -32f), 180f, 1f);
        }
        Vector3[] wallAt = { new Vector3(-12.5f, 5f, 0f), new Vector3(12.5f, 5f, 0f), new Vector3(0f, 5f, 32.5f), new Vector3(0f, 5f, -32.5f) };
        Vector3[] wallSize = { new Vector3(1f, 10f, 66f), new Vector3(1f, 10f, 66f), new Vector3(26f, 10f, 1f), new Vector3(26f, 10f, 1f) };
        for (int k = 0; k < 4; k++)
        {
            GameObject block = new GameObject("WallCollider_" + k);
            block.transform.SetParent(p, false);
            block.layer = 0;
            block.transform.localPosition = wallAt[k];
            block.AddComponent<BoxCollider>().size = wallSize[k];
        }
        // twelve print cradles in two rows, like the pads of an outpost, each under a steel arch
        for (int k = 0; k < 12; k++)
        {
            Put(p, K, "Cradle", "Cradle_" + k.ToString("00"), new Vector3(k % 2 == 0 ? -8f : 8f, 0f, -22f + (k / 2) * 8f), 0f, 1f);
        }
        // the Reclaimer's mouth at the south end, where the carriers will take the raid's patterns
        Put(p, K, "Reclaimer", "Reclaimer", new Vector3(0f, 0f, -32f), 0f, 1f);
        partsStatic = false;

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
        partsStatic = true;
        Prop(a, K, "Landing", "Landing", 90f, wall - 3f).layer = 0;
        Prop(a, K, "Arch", "Arch", 90f, wall - 0.7f);
        partsStatic = false;
        float[] lifts = { 262f, 278f };
        for (int k = 0; k < lifts.Length; k++)
        {
            float rad = lifts[k] * Mathf.Deg2Rad;
            partsStatic = true;
            Prop(a, K, "Lift", "LiftFrame_" + k, lifts[k], wall - 0.7f);
            partsStatic = false;
            Doorway(a, "Lift_" + k, new Vector3(Mathf.Sin(rad) * (wall - 1.1f), 0f, Mathf.Cos(rad) * (wall - 1.1f)), lifts[k], amber, liftBottom.transform, "Take the lift down to the Print Floor");
        }
        Doorway(p, "LiftUp", new Vector3(0f, 0f, 31.6f), 0f, amber, liftTop.transform, "Take the lift up to the Pattern Store");

        // an outpost inside, by the way in
        GameObject post = new GameObject("StoreOutpost");
        post.transform.SetParent(a, false);
        post.transform.localPosition = new Vector3(wall - 3.5f, 0.1f, 3.5f);
        post.transform.localRotation = Quaternion.Euler(0f, 270f, 0f);
        ReprintPad(post.transform, 0f);
        StoreOutpost = post.transform;

        // ---- its gate at the end of the yard, beside the Granary's ----
        GameObject gate = new GameObject("PatternStoreGate");
        gate.transform.SetParent(yard, false);
        gate.transform.localPosition = new Vector3(StoreGateX, Height(StoreGateX, GateZ), GateZ);
        Transform g = gate.transform;
        partsStatic = true;
        Put(g, K, "Gate", "Gate", Vector3.zero, 0f, 1f);
        partsStatic = false;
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
