using System.Collections.Generic;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using VRC.Udon;

/// <summary>
/// Code drop 46: the two places a player sees first.
///
/// The printing bay is where a player joins: a yard of cobbled machinery with the title board at its
/// north end and the creation screen to the east. It is built of the same primitives as everything
/// else, in the Driftborn's hand: mismatched plates, crooked stacks, exposed gears that turn, pipes
/// that go the long way round, one fuel pod strapped on where no fuel pod should be.
///
/// The starting battlefield follows the owner's paper map v0.1 as section 14 of the design document
/// records it: the Outlaw side to the west, the Ashcloak side to the east, a ridge between them, the
/// Old-Eden Relic in the crater at the centre, and on each side six stops that climb from the Arrival
/// Crater in the south to the gate in the north. Both sides share one layout, mirrored, and each wears
/// its own prop kit. The map's heights of +0 to +180 are scaled to a climb of 50 m, and the field is
/// 550 m by 350 m, the sizes section 14 suggests.
///
/// Both are part of the proving ground's root, far from the field: the bay 700 m to the west and the
/// battlefield 700 m to the north.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const float BayX = -700f;                // the printing bay's middle, in the root's coordinates
    private const float BayZ = 300f;
    private const float StartX = 0f;                 // the relic, the middle of the starting battlefield
    private const float StartZ = 700f;
    private const float StartHalfWide = 275f;
    private const float StartHalfDeep = 175f;
    private const float StartCell = 5f;              // metres between the field's vertices
    private const float StartRidgeWall = 42f;        // each side's invisible wall stands this far from the middle line
    private const float StartClimb = 40f;
    private const float RelicV = -64f;               // the relic lies south of the field's middle, level with the first three stops
    private const float RelicRim = 80f;              // the radius of its crater
    private const float ArenaA = 86f;                // the Warden Fight's ground: toward the ridge from the fifth stop, as the map rings it
    private const float ArenaV = 108f;
    private const float ArenaFlat = 22f;

    // the six stops of one side, as distance from the middle line (west for the Outlaws, east for the Ashcloak) and north
    // read off the owner's paper map v0.1 (7 December 2026): the route bows away from the ridge to the Training
    // Ground, then back toward it, and both sides' positions are averaged so that one layout serves both
    private static readonly float[] StopA = { 125f, 155f, 171f, 152f, 116f, 94f };
    private static readonly float[] StopV = { -140f, -84f, -24f, 46f, 100f, 150f };
    // the paper map's heights, +0 +30 +60 +120 +150 (its "+20" read as a slip) and +180, scaled to the climb
    private static readonly float[] StopH = { 0f, 6.67f, 13.33f, 26.67f, 33.33f, 40f };
    // how far from each stop's middle the ground is level: the Shattered Front and the breach are fought on
    private static readonly float[] StopFlat = { 14f, 14f, 12f, 18f, 16f, 12f };

    private static List<Transform> spinParts;
    private static List<Vector3> spinAxes;
    private static List<float> spinSpeeds;
    private static List<float> spinWobbles;
    private static bool partsStatic;

    // =====================================================================================
    // small helpers
    // =====================================================================================

    private static float Ease01(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * (3f - 2f * t);
    }

    /// <summary>A part of a prop. While partsStatic is on it is marked for static batching, which is most of the bay.</summary>
    private static GameObject StartPart(Transform under, PrimitiveType kind, string name, Material m, Vector3 at, Vector3 size, Vector3 turn)
    {
        GameObject go = GearPart(kind, name, under, m, at, size, turn);
        if (partsStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    /// <summary>A pipe from one point to another.</summary>
    private static GameObject Pipe(Transform under, string name, Material m, Vector3 a, Vector3 b, float radius)
    {
        Vector3 along = b - a;
        GameObject go = StartPart(under, PrimitiveType.Cylinder, name, m, (a + b) * 0.5f, new Vector3(radius * 2f, along.magnitude * 0.5f, radius * 2f), Vector3.zero);
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, along.normalized);
        return go;
    }

    /// <summary>A run of pipe through several points, with a ball at each bend, the way pipe is joined when nobody has the right elbow.</summary>
    private static void PipeRun(Transform under, string name, Material m, Material joint, float radius, params Vector3[] points)
    {
        for (int i = 0; i + 1 < points.Length; i++)
        {
            Pipe(under, name + "_" + i, m, points[i], points[i + 1], radius);
            if (i > 0) StartPart(under, PrimitiveType.Sphere, name + "_Joint" + i, joint, points[i], Vector3.one * radius * 2.9f, Vector3.zero);
        }
    }

    private static void Spin(Transform part, Vector3 axis, float speed, float wobble)
    {
        spinParts.Add(part);
        spinAxes.Add(axis);
        spinSpeeds.Add(speed);
        spinWobbles.Add(wobble);
    }

    /// <summary>
    /// A gear that faces along its own forward: a disc, chunky square teeth, a hub and two bolts that are
    /// not opposite each other. It turns about its forward; meshed gears are given opposite speeds.
    /// </summary>
    private static Transform Gear(Transform under, string name, Material metal, Material hub, Vector3 at, Vector3 turn, float radius, int teeth, float thick, float speed)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.transform.localPosition = at;
        root.transform.localRotation = Quaternion.Euler(turn);
        bool was = partsStatic;
        partsStatic = false;
        StartPart(root.transform, PrimitiveType.Cylinder, "Disc", metal, Vector3.zero, new Vector3(radius * 1.8f, thick * 0.5f, radius * 1.8f), new Vector3(90f, 0f, 0f));
        for (int t = 0; t < teeth; t++)
        {
            float angle = 360f * t / teeth;
            float rad = angle * Mathf.Deg2Rad;
            StartPart(root.transform, PrimitiveType.Cube, "Tooth" + t, metal, new Vector3(Mathf.Cos(rad) * radius * 0.95f, Mathf.Sin(rad) * radius * 0.95f, 0f),
                new Vector3(radius * 0.34f, radius * 2.2f / teeth + 0.06f, thick * 0.9f), new Vector3(0f, 0f, angle));
        }
        StartPart(root.transform, PrimitiveType.Cylinder, "Hub", hub, Vector3.zero, new Vector3(radius * 0.5f, thick * 0.7f, radius * 0.5f), new Vector3(90f, 0f, 0f));
        StartPart(root.transform, PrimitiveType.Cube, "BoltA", hub, new Vector3(radius * 0.52f, radius * 0.1f, -thick * 0.5f), Vector3.one * radius * 0.16f, new Vector3(0f, 0f, 20f));
        StartPart(root.transform, PrimitiveType.Cube, "BoltB", hub, new Vector3(-radius * 0.4f, -radius * 0.38f, -thick * 0.5f), Vector3.one * radius * 0.16f, new Vector3(0f, 0f, 55f));
        partsStatic = was;
        Spin(root.transform, Vector3.forward, speed, radius > 1.2f ? 0.6f : 0f);
        return root.transform;
    }

    /// <summary>A world canvas laid out in pixels from its top left, read from the side its forward points away from.</summary>
    private static RectTransform BoardCanvas(Transform under, string name, float widePixels, float highPixels, float metresPerPixel, Vector3 at)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        go.transform.SetParent(under, false);
        go.layer = BodyLayer;
        go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(widePixels, highPixels);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localScale = new Vector3(metresPerPixel, metresPerPixel, metresPerPixel);
        rect.localPosition = at;
        return rect;
    }

    /// <summary>
    /// A button of the title area: a block that sticks out of the board, with its words on its face and a
    /// box to point at. The words are returned so the script can change them.
    /// </summary>
    private static GameObject TitleButtonPart(Transform under, Font font, string name, Vector3 at, Vector2 size, string words, int fontSize, Material face, Material rim, out Text label)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, -0.06f);
        box.size = new Vector3(size.x, size.y, 0.3f);
        bool was = partsStatic;
        partsStatic = false;
        StartPart(go.transform, PrimitiveType.Cube, "Rim", rim, new Vector3(0f, 0f, 0.02f), new Vector3(size.x + 0.1f, size.y + 0.1f, 0.12f), new Vector3(0f, 0f, 0.8f));
        StartPart(go.transform, PrimitiveType.Cube, "Face", face, new Vector3(0f, 0f, -0.05f), new Vector3(size.x, size.y, 0.14f), Vector3.zero);
        partsStatic = was;
        RectTransform canvas = BoardCanvas(go.transform, "Label", size.x * 250f, size.y * 250f, 0.004f, new Vector3(0f, 0f, -0.125f));
        label = Words("Words", canvas, font, 0f, 0f, size.x * 250f, size.y * 250f, fontSize, TextAnchor.MiddleCenter, InkDeep);
        label.gameObject.layer = BodyLayer;
        label.text = words;
        return go;
    }

    private static void WireTitleButton(GameObject go, EwTitle title, int value, string useText, float reach)
    {
        EwTitleButton b = go.AddUdonSharpComponent<EwTitleButton>();
        b.title = title;
        b.value = value;
        b.useText = useText;
        EditorUtility.SetDirty(b);
        // the boards are read from several metres away, so their buttons answer from there too
        UdonBehaviour backing = UdonSharpEditorUtility.GetBackingUdonBehaviour(b);
        if (backing != null)
        {
            SerializedObject so = new SerializedObject(backing);
            SerializedProperty reachProperty = so.FindProperty("proximity");
            if (reachProperty != null)
            {
                reachProperty.floatValue = reach;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }

    // =====================================================================================
    // the starting battlefield's ground
    // =====================================================================================

    /// <summary>How far a point is from the route that joins the six stops. a is the distance from the middle line.</summary>
    private static float StartRouteAway(float a, float v)
    {
        float best = float.MaxValue;
        for (int i = 0; i + 1 < StopA.Length; i++)
        {
            Vector2 p = new Vector2(StopA[i], StopV[i]);
            Vector2 q = new Vector2(StopA[i + 1], StopV[i + 1]);
            Vector2 pq = q - p;
            float t = Mathf.Clamp01(Vector2.Dot(new Vector2(a, v) - p, pq) / pq.sqrMagnitude);
            float d = (new Vector2(a, v) - (p + pq * t)).magnitude;
            if (d < best) best = d;
        }
        return best;
    }

    /// <summary>
    /// The height the route gives a point: on each leg the ground is level for the stop's own radius at both
    /// ends and climbs between, and the legs are mixed by how near each is, so the ground does not step where
    /// the nearest leg changes. away is the distance to the nearest leg.
    /// </summary>
    private static float StartRouteHeight(float a, float v, out float away)
    {
        away = float.MaxValue;
        float weights = 0f;
        float sum = 0f;
        for (int i = 0; i + 1 < StopA.Length; i++)
        {
            Vector2 p = new Vector2(StopA[i], StopV[i]);
            Vector2 q = new Vector2(StopA[i + 1], StopV[i + 1]);
            Vector2 pq = q - p;
            float length = pq.magnitude;
            float t = Mathf.Clamp01(Vector2.Dot(new Vector2(a, v) - p, pq) / (length * length));
            float d = (new Vector2(a, v) - (p + pq * t)).magnitude;
            if (d < away) away = d;
            float u = Mathf.Clamp01((t * length - StopFlat[i]) / (length - StopFlat[i] - StopFlat[i + 1]));
            float height = Mathf.Lerp(StopH[i], StopH[i + 1], 0.75f * u + 0.25f * Ease01(u));
            float w = 1f / Mathf.Pow(d + 2f, 4f);
            weights += w;
            sum += w * height;
        }
        return sum / weights;
    }

    /// <summary>
    /// The height of the battlefield at a point, in its own coordinates: u east and v north of the field's
    /// middle. Both sides are the same ground, mirrored about the middle line. The numbers were fitted so
    /// that no leg of the route is steeper than 23 degrees but for the Arrival Crater's lip, and the fight
    /// grounds are level.
    /// </summary>
    private static float StartHeight(float u, float v)
    {
        float a = Mathf.Abs(u);
        // away from the route: terraces that climb to the north, rough ground, a fall toward the foot of the
        // ridge, and the whole field leaning toward the relic's crater
        float far = StopH[StopH.Length - 1];
        if (v <= StopV[0]) far = StopH[0];
        else
        {
            for (int i = 0; i + 1 < StopV.Length; i++)
            {
                if (v > StopV[i + 1]) continue;
                far = Mathf.Lerp(StopH[i], StopH[i + 1], Ease01((v - StopV[i]) / (StopV[i + 1] - StopV[i])));
                break;
            }
        }
        float away;
        float near = StartRouteHeight(a, v, out away);
        float fromRelic = Mathf.Sqrt(a * a + (v - RelicV) * (v - RelicV));
        float hills = 2.2f * Mathf.Sin(0.045f * a + 1.3f) * Mathf.Cos(0.05f * v) + 1.2f * Mathf.Sin(0.11f * a + 0.07f * v) + 0.6f * Mathf.Cos(0.23f * v - 0.17f * a);
        far += (hills + 3f) * Ease01((away - 14f) / 40f);
        far -= 12f * Ease01((150f - a) / 100f);
        far -= 10f * (1f - Ease01((fromRelic - RelicRim) / 110f));
        // within 24 m of the route the ground is the route's own, which is level round each stop
        float h = Mathf.Lerp(far, near, 1f - Ease01((away - 24f) / 30f));
        // the Warden Fight's ground, level with the fifth stop
        float fromArena = Mathf.Sqrt((a - ArenaA) * (a - ArenaA) + (v - ArenaV) * (v - ArenaV));
        float onArena = 1f - Ease01((fromArena - ArenaFlat) / 12f);
        if (onArena > 0f) h = Mathf.Lerp(h, StopH[4], onArena);
        // the Arrival Crater: a bowl with a raised lip
        float d0 = Mathf.Sqrt((a - StopA[0]) * (a - StopA[0]) + (v - StopV[0]) * (v - StopV[0]));
        h += -3.5f * (1f - Ease01(d0 / 16f)) + 1.2f * Mathf.Max(0f, 1f - Mathf.Abs(d0 - 19f) / 7f);
        // the ridge down the middle, which stops at the relic's crater to the north and the south of it
        float open = Ease01((fromRelic - (RelicRim - 2f)) / 30f);
        h += 46f * Ease01((52f - a) / 34f) * open;
        // the relic's crater: both sides slope into it
        h += -16f * (1f - Ease01(fromRelic / (RelicRim + 5f)));
        // the cliffs that wall the field
        float past = Mathf.Max(a - (StartHalfWide - 25f), Mathf.Abs(v) - (StartHalfDeep - 15f));
        h += 30f * Ease01(past / 22f);
        return h;
    }

    /// <summary>A point of the battlefield for one side: sign -1 for the Outlaws' west, +1 for the Ashcloak's east.</summary>
    private static Vector3 StartAt(float sign, float a, float v)
    {
        return new Vector3(sign * a, StartHeight(a, v), v);
    }

    private static void BuildStartGround(Transform zone)
    {
        int nx = Mathf.RoundToInt(StartHalfWide * 2f / StartCell);
        int nz = Mathf.RoundToInt(StartHalfDeep * 2f / StartCell);
        const int Kinds = 7;                 // ground, path and rock for each side, then the scorched crater
        List<Vector3> vertices = new List<Vector3>(nx * nz * 6);
        List<int>[] triangles = new List<int>[Kinds];
        for (int k = 0; k < Kinds; k++) triangles[k] = new List<int>();
        Vector3[] corner = new Vector3[4];
        for (int j = 0; j < nz; j++)
        {
            for (int i = 0; i < nx; i++)
            {
                float u0 = -StartHalfWide + i * StartCell;
                float v0 = -StartHalfDeep + j * StartCell;
                corner[0] = new Vector3(u0, StartHeight(u0, v0), v0);
                corner[1] = new Vector3(u0 + StartCell, StartHeight(u0 + StartCell, v0), v0);
                corner[2] = new Vector3(u0, StartHeight(u0, v0 + StartCell), v0 + StartCell);
                corner[3] = new Vector3(u0 + StartCell, StartHeight(u0 + StartCell, v0 + StartCell), v0 + StartCell);
                // two flat triangles a cell, each with its own corners, so every face is one flat colour
                for (int t = 0; t < 2; t++)
                {
                    Vector3 p = t == 0 ? corner[0] : corner[1];
                    Vector3 q = t == 0 ? corner[2] : corner[2];
                    Vector3 r = t == 0 ? corner[1] : corner[3];
                    Vector3 middle = (p + q + r) / 3f;
                    Vector3 normal = Vector3.Cross(q - p, r - p).normalized;
                    int kind;
                    float a = Mathf.Abs(middle.x);
                    if (Mathf.Sqrt(a * a + (middle.z - RelicV) * (middle.z - RelicV)) < RelicRim + 2f) kind = 6;
                    else
                    {
                        int side = middle.x < 0f ? 0 : 3;
                        if (normal.y < 0.8f) kind = side + 2;
                        else if (StartRouteAway(a, middle.z) < 4.5f) kind = side + 1;
                        else kind = side;
                    }
                    int at = vertices.Count;
                    vertices.Add(p);
                    vertices.Add(q);
                    vertices.Add(r);
                    triangles[kind].Add(at);
                    triangles[kind].Add(at + 1);
                    triangles[kind].Add(at + 2);
                }
            }
        }
        Mesh mesh = new Mesh();
        mesh.name = "StartField";
        mesh.indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.subMeshCount = Kinds;
        for (int k = 0; k < Kinds; k++) mesh.SetTriangles(triangles[k], k);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Folder + "/StartField.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        // section 5's two sides at first sight: cold blue-grey slate to the west, dark low-saturation rust to the
        // east. Red and orange stay off the ground, where they mean an enemy's telegraph (section 6).
        Material[] materials =
        {
            Flat("Start_OutlawGround", new Color(0.36f, 0.41f, 0.47f)),
            Flat("Start_OutlawPath", new Color(0.55f, 0.53f, 0.47f)),
            Flat("Start_OutlawRock", new Color(0.23f, 0.26f, 0.33f)),
            Flat("Start_AshGround", new Color(0.31f, 0.25f, 0.23f)),
            Flat("Start_AshPath", new Color(0.44f, 0.42f, 0.41f)),
            Flat("Start_AshRock", new Color(0.16f, 0.14f, 0.15f)),
            Flat("Start_Scorch", new Color(0.11f, 0.11f, 0.13f))
        };
        GameObject go = new GameObject("Field");
        go.transform.SetParent(zone, false);
        go.layer = 0;                        // the Default layer: telegraphs are drawn on it and enemies stand on it
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;

        // the walls nobody sees: one each side of the ridge and the relic's crater, and four round the field
        GameObject walls = new GameObject("Walls");
        walls.transform.SetParent(zone, false);
        // each side's wall runs straight along the ridge and bows out round the relic's crater, so both sides can
        // stand on its rim and see across, and neither can go down into it (section 14)
        const float rimWall = 76f;
        float reach = Mathf.Sqrt(rimWall * rimWall - StartRidgeWall * StartRidgeWall);     // where the rim wall meets the straight one
        float north = RelicV + reach;
        float south = RelicV - reach;
        float top = StartHalfDeep + 20f;
        for (int side = -1; side <= 1; side += 2)
        {
            string who = side < 0 ? "Outlaws" : "Ashcloak";
            StartWall(walls.transform, "RidgeWall_" + who + "_North", new Vector3(side * StartRidgeWall, 60f, (north + top) * 0.5f), new Vector3(2f, 320f, top - north + 2f));
            StartWall(walls.transform, "RidgeWall_" + who + "_South", new Vector3(side * StartRidgeWall, 60f, (south - top) * 0.5f), new Vector3(2f, 320f, south + top + 2f));
            float half = Mathf.Atan2(reach, StartRidgeWall);
            const int pieces = 10;
            for (int k = 0; k < pieces; k++)
            {
                float t0 = -half + 2f * half * k / pieces;
                float t1 = -half + 2f * half * (k + 1) / pieces;
                Vector3 from = new Vector3(side * rimWall * Mathf.Cos(t0), 60f, RelicV + rimWall * Mathf.Sin(t0));
                Vector3 to = new Vector3(side * rimWall * Mathf.Cos(t1), 60f, RelicV + rimWall * Mathf.Sin(t1));
                GameObject piece = new GameObject("RimWall_" + who + "_" + k);
                piece.transform.SetParent(walls.transform, false);
                piece.transform.localPosition = (from + to) * 0.5f;
                piece.transform.localRotation = Quaternion.LookRotation((to - from).normalized, Vector3.up);
                piece.layer = 0;
                piece.AddComponent<BoxCollider>().size = new Vector3(2f, 320f, (to - from).magnitude + 1.5f);
            }
        }
        StartWall(walls.transform, "Wall_West", new Vector3(-StartHalfWide - 1f, 60f, 0f), new Vector3(2f, 320f, StartHalfDeep * 2f + 40f));
        StartWall(walls.transform, "Wall_East", new Vector3(StartHalfWide + 1f, 60f, 0f), new Vector3(2f, 320f, StartHalfDeep * 2f + 40f));
        StartWall(walls.transform, "Wall_South", new Vector3(0f, 60f, -StartHalfDeep - 1f), new Vector3(StartHalfWide * 2f + 40f, 320f, 2f));
        StartWall(walls.transform, "Wall_North", new Vector3(0f, 60f, StartHalfDeep + 1f), new Vector3(StartHalfWide * 2f + 40f, 320f, 2f));
    }

    private static void StartWall(Transform under, string name, Vector3 at, Vector3 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        go.layer = 0;
        go.AddComponent<BoxCollider>().size = size;
    }

    // =====================================================================================
    // the starting battlefield's props
    // =====================================================================================

    /// <summary>A ridge tent: two sloped sheets on a pole, with a crooked guy post.</summary>
    private static void StartTent(Transform under, string name, Vector3 at, float yaw, float size, Material cloth, Material pole)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.transform.localPosition = at;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        StartPart(root.transform, PrimitiveType.Cube, "SheetA", cloth, new Vector3(-0.62f * size, 0.82f * size, 0f), new Vector3(1.75f * size, 0.06f, 3.2f * size), new Vector3(0f, 0f, 52f));
        StartPart(root.transform, PrimitiveType.Cube, "SheetB", cloth, new Vector3(0.62f * size, 0.82f * size, 0f), new Vector3(1.75f * size, 0.06f, 3.2f * size), new Vector3(0f, 0f, -52f));
        StartPart(root.transform, PrimitiveType.Cylinder, "PoleA", pole, new Vector3(0f, 0.85f * size, 1.55f * size), new Vector3(0.09f, 0.85f * size, 0.09f), new Vector3(3f, 0f, 2f));
        StartPart(root.transform, PrimitiveType.Cylinder, "PoleB", pole, new Vector3(0f, 0.85f * size, -1.55f * size), new Vector3(0.09f, 0.85f * size, 0.09f), new Vector3(-2f, 0f, -3f));
        StartPart(root.transform, PrimitiveType.Cube, "Ridge", pole, new Vector3(0f, 1.62f * size, 0f), new Vector3(0.1f, 0.1f, 3.4f * size), Vector3.zero);
    }

    /// <summary>A banner: the first thing that says whose side this is.</summary>
    private static void StartBanner(Transform under, string name, Vector3 at, float yaw, float tall, Material cloth, Material pole)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.transform.localPosition = at;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        StartPart(root.transform, PrimitiveType.Cylinder, "Pole", pole, new Vector3(0f, tall * 0.5f, 0f), new Vector3(0.12f, tall * 0.5f, 0.12f), new Vector3(0f, 0f, 1.5f));
        StartPart(root.transform, PrimitiveType.Cube, "Arm", pole, new Vector3(0.55f, tall - 0.2f, 0f), new Vector3(1.3f, 0.08f, 0.08f), Vector3.zero);
        StartPart(root.transform, PrimitiveType.Cube, "Cloth", cloth, new Vector3(0.6f, tall - 1.35f, 0f), new Vector3(1.05f, 2.2f, 0.04f), new Vector3(0f, 0f, -2f));
        StartPart(root.transform, PrimitiveType.Cube, "Tail", cloth, new Vector3(0.36f, tall - 2.65f, 0f), new Vector3(0.5f, 0.5f, 0.04f), new Vector3(0f, 0f, 45f));
    }

    /// <summary>A barricade: three uprights and planks that were never the same length.</summary>
    private static void StartBarricade(Transform under, string name, Vector3 at, float yaw, Material plank, Material brace)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.transform.localPosition = at;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        StartPart(root.transform, PrimitiveType.Cube, "PlankA", plank, new Vector3(0f, 0.95f, 0f), new Vector3(3.4f, 0.32f, 0.1f), new Vector3(0f, 0f, 3f));
        StartPart(root.transform, PrimitiveType.Cube, "PlankB", plank, new Vector3(0.2f, 0.52f, 0.02f), new Vector3(3.0f, 0.3f, 0.1f), new Vector3(0f, 0f, -4f));
        StartPart(root.transform, PrimitiveType.Cube, "PlankC", brace, new Vector3(-0.3f, 1.3f, -0.02f), new Vector3(2.2f, 0.22f, 0.08f), new Vector3(0f, 0f, 8f));
        StartPart(root.transform, PrimitiveType.Cube, "PostA", brace, new Vector3(-1.5f, 0.7f, 0.1f), new Vector3(0.18f, 1.5f, 0.18f), new Vector3(8f, 0f, 3f));
        StartPart(root.transform, PrimitiveType.Cube, "PostB", brace, new Vector3(0.1f, 0.75f, 0.1f), new Vector3(0.18f, 1.6f, 0.18f), new Vector3(-6f, 0f, -2f));
        StartPart(root.transform, PrimitiveType.Cube, "PostC", brace, new Vector3(1.5f, 0.65f, 0.1f), new Vector3(0.18f, 1.4f, 0.18f), new Vector3(10f, 0f, 4f));
    }

    private static void StartCrates(Transform under, string name, Vector3 at, float yaw, Material box, Material band)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.transform.localPosition = at;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        StartPart(root.transform, PrimitiveType.Cube, "A", box, new Vector3(0f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 0.9f), new Vector3(0f, 8f, 0f));
        StartPart(root.transform, PrimitiveType.Cube, "B", box, new Vector3(1.0f, 0.35f, 0.2f), new Vector3(0.7f, 0.7f, 0.7f), new Vector3(0f, -14f, 0f));
        StartPart(root.transform, PrimitiveType.Cube, "C", box, new Vector3(0.3f, 1.2f, 0.05f), new Vector3(0.6f, 0.6f, 0.6f), new Vector3(0f, 31f, 4f));
        StartPart(root.transform, PrimitiveType.Cube, "Band", band, new Vector3(0f, 0.45f, 0f), new Vector3(0.94f, 0.12f, 0.94f), new Vector3(0f, 8f, 0f));
    }

    /// <summary>Someone to talk to: a body in the faction's colours with a name over it.</summary>
    private static GameObject StartPerson(Transform under, Font font, string name, string title, Vector3 at, float yaw, Material coat, Material trim)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.95f, 0f);
        box.size = new Vector3(0.9f, 1.9f, 0.9f);
        bool was = partsStatic;
        partsStatic = false;
        StartPart(go.transform, PrimitiveType.Capsule, "Body", coat, new Vector3(0f, 0.95f, 0f), new Vector3(0.62f, 0.95f, 0.62f), Vector3.zero);
        StartPart(go.transform, PrimitiveType.Cube, "Sash", trim, new Vector3(0f, 1.15f, 0f), new Vector3(0.66f, 0.16f, 0.66f), new Vector3(0f, 0f, 18f));
        StartPart(go.transform, PrimitiveType.Sphere, "Head", trim, new Vector3(0f, 1.98f, 0f), new Vector3(0.4f, 0.4f, 0.4f), Vector3.zero);
        partsStatic = was;
        Sign(go.transform, font, title.ToUpper(), 2.5f, false);
        return go;
    }

    /// <summary>One side of the battlefield: its camps, its wreckage and its gate, in its own kit.</summary>
    private static void BuildStartSide(Transform zone, Font font, float sign, bool ashcloak, GameObject[] places, List<Transform> stops, out GameObject gate)
    {
        string who = ashcloak ? "Ashcloak" : "Outlaw";
        GameObject side = new GameObject(who + "Side");
        side.transform.SetParent(zone, false);
        Transform s = side.transform;
        // section 5's kits. Outlaws: indigo, canvas cream, weathered wood, rusted metal. Ashcloak: black iron, ash grey, crimson.
        Material cloth = ashcloak ? Flat("Start_AshCloth", new Color(0.4f, 0.39f, 0.39f)) : Flat("Start_OutlawCanvas", new Color(0.86f, 0.81f, 0.69f));
        Material colour = ashcloak ? Flat("Start_AshCrimson", new Color(0.6f, 0.1f, 0.13f)) : Flat("Start_OutlawIndigo", new Color(0.26f, 0.23f, 0.56f));
        Material frame = ashcloak ? Flat("Start_AshIron", new Color(0.13f, 0.13f, 0.15f)) : Flat("Start_OutlawWood", new Color(0.42f, 0.31f, 0.2f));
        Material scrap = ashcloak ? Flat("Start_AshSteel", new Color(0.3f, 0.3f, 0.32f)) : Flat("Start_OutlawRust", new Color(0.5f, 0.31f, 0.2f));
        Material pad = Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f));
        Material lamp = Unlit("Start_Lamp", new Color(1f, 0.9f, 0.68f));
        float face = ashcloak ? -1f : 1f;       // props are mirrored with the ground

        partsStatic = true;
        // ---- where a character comes back in at each stop: a small lit pad, facing the way on ----
        for (int i = 0; i < StopA.Length; i++)
        {
            GameObject stop = new GameObject(who + "Stop" + (i + 1));
            stop.transform.SetParent(s, false);
            // a little to the side of the stop's middle, so nobody arrives inside a prop
            float a = StopA[i] - 3f;
            float v = StopV[i] - 4f;
            stop.transform.localPosition = StartAt(sign, a, v) + new Vector3(0f, 0.1f, 0f);
            int next = Mathf.Min(i + 1, StopA.Length - 1);
            Vector3 ahead = i == next ? Vector3.forward : new Vector3(sign * (StopA[next] - a), 0f, StopV[next] - v);
            stop.transform.localRotation = Quaternion.LookRotation(ahead.normalized, Vector3.up);
            GameObject light = StartPart(stop.transform, PrimitiveType.Cylinder, "Pad", pad, new Vector3(0f, -0.08f, 0f), new Vector3(1.4f, 0.02f, 1.4f), Vector3.zero);
            light.layer = BodyLayer;
            stops.Add(stop.transform);
        }

        // ---- stop 1, the Arrival Crater: scorched ground, the wreck of the drop, one banner on the lip ----
        Vector3 c1 = StartAt(sign, StopA[0], StopV[0]);
        StartPart(s, PrimitiveType.Cube, "Wreck_Hull", scrap, StartAt(sign, StopA[0] + 6f, StopV[0] + 3f) + new Vector3(0f, 0.9f, 0f), new Vector3(3.6f, 1.8f, 2.2f), new Vector3(14f, 30f * face, -22f));
        StartPart(s, PrimitiveType.Cube, "Wreck_Door", frame, StartAt(sign, StopA[0] - 5f, StopV[0] + 6f) + new Vector3(0f, 0.3f, 0f), new Vector3(2.2f, 0.12f, 1.5f), new Vector3(8f, -40f * face, 12f));
        StartPart(s, PrimitiveType.Cylinder, "Wreck_Strut", scrap, StartAt(sign, StopA[0] + 2f, StopV[0] - 7f) + new Vector3(0f, 0.8f, 0f), new Vector3(0.3f, 1.8f, 0.3f), new Vector3(58f, 20f * face, 0f));
        StartBanner(s, "Banner_Crater", StartAt(sign, StopA[0] + 12f, StopV[0] + 19f), 20f * face, 5.5f, colour, frame);
        StartCrates(s, "Crates_Crater", StartAt(sign, StopA[0] - 9f, StopV[0] - 4f), 25f * face, frame, scrap);

        // ---- stop 2, the Rally Camp: tents in a ring, a table, banners, a watch post ----
        float ra = StopA[1];
        float rv = StopV[1];
        StartTent(s, "Tent_Rally1", StartAt(sign, ra + 9f, rv + 6f), 20f * face, 1.5f, colour, frame);
        StartTent(s, "Tent_Rally2", StartAt(sign, ra + 11f, rv - 6f), -25f * face, 1.3f, cloth, frame);
        StartTent(s, "Tent_Rally3", StartAt(sign, ra - 2f, rv + 13f), 80f * face, 1.7f, colour, frame);
        StartTent(s, "Tent_Rally4", StartAt(sign, ra - 12f, rv + 3f), 140f * face, 1.2f, cloth, frame);
        StartBanner(s, "Banner_Rally1", StartAt(sign, ra - 8f, rv - 10f), 10f * face, 7f, colour, frame);
        StartBanner(s, "Banner_Rally2", StartAt(sign, ra + 6f, rv - 12f), -15f * face, 6f, colour, frame);
        StartBanner(s, "Banner_Rally3", StartAt(sign, ra + 2f, rv + 17f), 170f * face, 6.5f, colour, frame);
        StartBarricade(s, "Barricade_Rally1", StartAt(sign, ra - 14f, rv - 8f), 60f * face, frame, scrap);
        StartBarricade(s, "Barricade_Rally2", StartAt(sign, ra - 10f, rv - 14f), 30f * face, frame, scrap);
        StartCrates(s, "Crates_Rally1", StartAt(sign, ra + 3f, rv + 7f), 12f * face, frame, scrap);
        StartCrates(s, "Crates_Rally2", StartAt(sign, ra - 6f, rv + 8f), 100f * face, frame, scrap);
        Vector3 table = StartAt(sign, ra - 1f, rv + 1f);
        StartPart(s, PrimitiveType.Cube, "Rally_Table", frame, table + new Vector3(0f, 0.8f, 0f), new Vector3(2.4f, 0.1f, 1.2f), new Vector3(0f, 15f * face, 2f));
        StartPart(s, PrimitiveType.Cube, "Rally_TableLegA", frame, table + new Vector3(-0.9f, 0.4f, 0f), new Vector3(0.12f, 0.8f, 1.0f), new Vector3(0f, 15f * face, 0f));
        StartPart(s, PrimitiveType.Cube, "Rally_TableLegB", frame, table + new Vector3(0.9f, 0.4f, 0f), new Vector3(0.12f, 0.8f, 1.0f), new Vector3(0f, 15f * face, 0f));
        StartPart(s, PrimitiveType.Cube, "Rally_Map", cloth, table + new Vector3(0f, 0.87f, 0f), new Vector3(1.5f, 0.02f, 0.9f), new Vector3(0f, 22f * face, 2f));
        StartPart(s, PrimitiveType.Sphere, "Rally_Lamp", lamp, table + new Vector3(0.8f, 1.15f, 0.2f), new Vector3(0.22f, 0.3f, 0.22f), Vector3.zero);
        // the watch post: four legs that do not agree, a deck and a rail
        Vector3 post = StartAt(sign, ra + 14f, rv + 14f);
        StartPart(s, PrimitiveType.Cube, "Watch_LegA", frame, post + new Vector3(-0.9f, 2.2f, -0.9f), new Vector3(0.2f, 4.5f, 0.2f), new Vector3(4f, 0f, -4f));
        StartPart(s, PrimitiveType.Cube, "Watch_LegB", frame, post + new Vector3(0.9f, 2.2f, -0.9f), new Vector3(0.2f, 4.5f, 0.2f), new Vector3(4f, 0f, 5f));
        StartPart(s, PrimitiveType.Cube, "Watch_LegC", frame, post + new Vector3(-0.9f, 2.2f, 0.9f), new Vector3(0.2f, 4.5f, 0.2f), new Vector3(-5f, 0f, -4f));
        StartPart(s, PrimitiveType.Cube, "Watch_LegD", frame, post + new Vector3(0.9f, 2.2f, 0.9f), new Vector3(0.2f, 4.5f, 0.2f), new Vector3(-4f, 0f, 4f));
        StartPart(s, PrimitiveType.Cube, "Watch_Deck", frame, post + new Vector3(0f, 4.4f, 0f), new Vector3(2.6f, 0.14f, 2.6f), new Vector3(0f, 6f, 1.5f));
        StartPart(s, PrimitiveType.Cube, "Watch_Roof", cloth, post + new Vector3(0f, 6.5f, 0f), new Vector3(3.1f, 0.08f, 3.1f), new Vector3(7f, 6f, -5f));
        StartPart(s, PrimitiveType.Cube, "Watch_Flag", colour, post + new Vector3(1.2f, 5.4f, 1.35f), new Vector3(0.9f, 1.3f, 0.04f), new Vector3(0f, 0f, -3f));

        // ---- stop 3, the Training Ground: a firing line and a rack ----
        float ta = StopA[2];
        float tv = StopV[2];
        StartBarricade(s, "Line_Training1", StartAt(sign, ta - 4f, tv - 4f), 90f * face, frame, scrap);
        StartBarricade(s, "Line_Training2", StartAt(sign, ta - 4f, tv + 3f), 90f * face, frame, scrap);
        StartBanner(s, "Banner_Training", StartAt(sign, ta + 6f, tv - 12f), 0f, 5.5f, colour, frame);
        StartTent(s, "Tent_Training", StartAt(sign, ta + 10f, tv + 9f), 60f * face, 1.3f, cloth, frame);
        StartCrates(s, "Crates_Training", StartAt(sign, ta + 4f, tv + 11f), 40f * face, frame, scrap);
        Vector3 rack = StartAt(sign, ta + 2f, tv - 9f);
        StartPart(s, PrimitiveType.Cube, "Rack_Bar", frame, rack + new Vector3(0f, 1.1f, 0f), new Vector3(2.6f, 0.1f, 0.1f), new Vector3(0f, 0f, 2f));
        StartPart(s, PrimitiveType.Cube, "Rack_LegA", frame, rack + new Vector3(-1.2f, 0.55f, 0f), new Vector3(0.12f, 1.2f, 0.5f), new Vector3(0f, 0f, 5f));
        StartPart(s, PrimitiveType.Cube, "Rack_LegB", frame, rack + new Vector3(1.2f, 0.55f, 0f), new Vector3(0.12f, 1.2f, 0.5f), new Vector3(0f, 0f, -4f));

        // ---- stop 4, the Shattered Front: what the blast left ----
        float fa = StopA[3];
        float fv = StopV[3];
        StartBarricade(s, "Front_Barricade1", StartAt(sign, fa - 12f, fv - 14f), 20f * face, frame, scrap);
        StartBarricade(s, "Front_Barricade2", StartAt(sign, fa + 4f, fv - 18f), -12f * face, frame, scrap);
        StartBarricade(s, "Front_Barricade3", StartAt(sign, fa + 16f, fv - 12f), -40f * face, frame, scrap);
        StartPart(s, PrimitiveType.Cube, "Front_FallenTowerA", frame, StartAt(sign, fa - 16f, fv + 4f) + new Vector3(0f, 0.9f, 0f), new Vector3(0.5f, 7f, 0.5f), new Vector3(78f, 35f * face, 0f));
        StartPart(s, PrimitiveType.Cube, "Front_FallenTowerB", frame, StartAt(sign, fa - 15f, fv + 6f) + new Vector3(0f, 0.6f, 0f), new Vector3(0.5f, 6f, 0.5f), new Vector3(84f, 48f * face, 0f));
        StartPart(s, PrimitiveType.Cube, "Front_FallenDeck", frame, StartAt(sign, fa - 12f, fv + 9f) + new Vector3(0f, 0.5f, 0f), new Vector3(2.6f, 0.14f, 2.6f), new Vector3(24f, 20f * face, 12f));
        StartPart(s, PrimitiveType.Cube, "Front_TornTentA", cloth, StartAt(sign, fa + 12f, fv + 2f) + new Vector3(0f, 0.5f, 0f), new Vector3(2.6f, 0.06f, 4f), new Vector3(0f, 70f * face, 24f));
        StartPart(s, PrimitiveType.Cube, "Front_TornTentB", cloth, StartAt(sign, fa + 14f, fv + 3f) + new Vector3(0f, 0.2f, 0f), new Vector3(2.2f, 0.06f, 3f), new Vector3(0f, 40f * face, -6f));
        StartPart(s, PrimitiveType.Cylinder, "Front_Scorch", Flat("Start_Scorch", new Color(0.11f, 0.11f, 0.13f)), StartAt(sign, fa, fv) + new Vector3(0f, 0.04f, 0f), new Vector3(15f, 0.02f, 15f), Vector3.zero);
        StartBanner(s, "Front_Banner", StartAt(sign, fa - 4f, fv - 8f), 30f * face, 5f, colour, frame);
        StartCrates(s, "Front_Crates", StartAt(sign, fa + 8f, fv - 9f), 70f * face, frame, scrap);

        // ---- stop 5, the Warden Fight: a banner and a barricade where the path meets the machine's ground, and
        // the ruins that ring it. The map draws the ground toward the ridge from the stop, inside a hazard ring ----
        float ba = StopA[4];
        float bv = StopV[4];
        Material stone = Flat("Warden_Stone", new Color(0.78f, 0.75f, 0.66f));
        Material moss = Flat("Warden_Moss", new Color(0.36f, 0.48f, 0.28f));
        StartBarricade(s, "Fight_Barricade1", StartAt(sign, ba + 4f, bv - 12f), 30f * face, frame, scrap);
        StartBarricade(s, "Fight_Barricade2", StartAt(sign, ba + 9f, bv + 6f), 80f * face, frame, scrap);
        StartBanner(s, "Fight_Banner", StartAt(sign, ba + 8f, bv - 4f), 0f, 6f, colour, frame);
        StartRuin(s, "Fight_Ruin1", StartAt(sign, ArenaA - 4f, ArenaV + ArenaFlat + 4f), 10f * face, 1.3f, 0, stone, moss);
        StartRuin(s, "Fight_Ruin2", StartAt(sign, ArenaA - ArenaFlat - 2f, ArenaV + 8f), 80f * face, 1.1f, 1, stone, moss);
        StartRuin(s, "Fight_Ruin3", StartAt(sign, ArenaA + 10f, ArenaV - ArenaFlat - 3f), -20f * face, 1.2f, 2, stone, moss);
        StartRuin(s, "Fight_Ruin4", StartAt(sign, ArenaA - 16f, ArenaV - 18f), 50f * face, 1f, 1, stone, moss);

        // ---- stop 6 and the gate to the Landing: a stone arch under two banners, as the map draws it ----
        float ga = StopA[5];
        float gv = StopV[5];
        StartBanner(s, "Gate_BannerA", StartAt(sign, ga + 4f, gv + 13f), 0f, 8f, colour, frame);
        StartBanner(s, "Gate_BannerB", StartAt(sign, ga + 16f, gv + 13f), 180f, 8f, colour, frame);
        StartTent(s, "Tent_Gate", StartAt(sign, ga + 16f, gv - 6f), 30f * face, 1.3f, cloth, frame);
        StartCrates(s, "Crates_Gate", StartAt(sign, ga - 8f, gv + 2f), 15f * face, frame, scrap);
        partsStatic = false;
        gate = new GameObject(who + "Gate");
        gate.transform.SetParent(s, false);
        gate.transform.localPosition = StartAt(sign, ga + 10f, gv + 11f);
        BoxCollider gateBox = gate.AddComponent<BoxCollider>();
        gateBox.center = new Vector3(0f, 2f, 0f);
        gateBox.size = new Vector3(3.6f, 4f, 0.8f);
        partsStatic = true;
        Material gateFrame = ashcloak ? frame : stone;
        StartPart(gate.transform, PrimitiveType.Cube, "PillarA", gateFrame, new Vector3(-2.4f, 2.6f, 0f), new Vector3(1f, 5.4f, 1.2f), new Vector3(0f, 0f, 1.5f));
        StartPart(gate.transform, PrimitiveType.Cube, "PillarB", gateFrame, new Vector3(2.4f, 2.6f, 0f), new Vector3(1f, 5.4f, 1.2f), new Vector3(0f, 0f, -1f));
        StartPart(gate.transform, PrimitiveType.Cube, "Lintel", gateFrame, new Vector3(0f, 5.5f, 0f), new Vector3(6.4f, 0.9f, 1.3f), new Vector3(0f, 0f, 0.8f));
        StartPart(gate.transform, PrimitiveType.Cube, "CapA", gateFrame, new Vector3(-2.4f, 6.3f, 0f), new Vector3(1.3f, 0.7f, 1.4f), Vector3.zero);
        StartPart(gate.transform, PrimitiveType.Cube, "CapB", gateFrame, new Vector3(2.4f, 6.3f, 0f), new Vector3(1.3f, 0.7f, 1.4f), Vector3.zero);
        StartPart(gate.transform, PrimitiveType.Cube, "Crest", colour, new Vector3(0f, 6.5f, -0.1f), new Vector3(1.2f, 0.9f, 0.3f), new Vector3(0f, 0f, 45f));
        // the lit field: blue for the Outlaws' gate and red for the Ashcloak's, as the map paints them
        Material gateField = ashcloak ? Unlit("Start_GateField_Ashcloak", new Color(0.95f, 0.3f, 0.26f)) : Unlit("Start_GateField_Outlaws", new Color(0.36f, 0.62f, 1f));
        StartPart(gate.transform, PrimitiveType.Cube, "Field", gateField, new Vector3(0f, 2.5f, 0f), new Vector3(3.8f, 5f, 0.08f), Vector3.zero);
        if (ashcloak)
        {
            // the Ashcloak's gate stands in a fortified wall
            StartPart(gate.transform, PrimitiveType.Cube, "WallA", frame, new Vector3(-7f, 2.2f, 0.2f), new Vector3(8f, 4.4f, 1f), Vector3.zero);
            StartPart(gate.transform, PrimitiveType.Cube, "WallB", frame, new Vector3(7f, 2.2f, 0.2f), new Vector3(8f, 4.4f, 1f), Vector3.zero);
            StartPart(gate.transform, PrimitiveType.Cube, "TowerA", frame, new Vector3(-11.5f, 4f, 0.2f), new Vector3(2.4f, 8f, 2.4f), Vector3.zero);
            StartPart(gate.transform, PrimitiveType.Cube, "TowerB", frame, new Vector3(11.5f, 4f, 0.2f), new Vector3(2.4f, 8f, 2.4f), Vector3.zero);
        }
        partsStatic = false;
        Sign(gate.transform, font, "GATE TO THE LANDING\nONE WAY", 7.4f, false);

        // ---- across the whole side: the ruins the map marks as cover, trees on the slate, works on the badlands ----
        partsStatic = true;
        float[] ruinA = { 150f, 196f, 120f, 176f, 134f, 100f, 92f, 86f, 84f, 110f, 70f, 66f };
        float[] ruinV = { -108f, -52f, -40f, 12f, 74f, 66f, -10f, -112f, -64f, 138f, 20f, -150f };
        for (int k = 0; k < ruinA.Length; k++)
        {
            Vector3 at = StartAt(sign, ruinA[k], ruinV[k]);
            StartRuin(s, "Ruin" + k, at, (k * 47 % 180) * face, 0.9f + (k % 3) * 0.25f, k % 3, stone, moss);
        }
        if (!ashcloak)
        {
            // the slate ridge has trees on it; the map draws none on the badlands
            Material trunk = Flat("Start_TreeTrunk", new Color(0.33f, 0.25f, 0.18f));
            Material leaf = Flat("Start_TreeLeaf", new Color(0.3f, 0.47f, 0.27f));
            float[] treeA = { 232f, 214f, 240f, 196f, 222f, 236f, 205f, 186f, 228f, 172f, 140f, 122f, 208f, 190f, 160f, 104f, 138f, 226f, 244f, 118f, 96f, 180f };
            float[] treeV = { -150f, -118f, -92f, -128f, -44f, -8f, 10f, 82f, 44f, 118f, 132f, 66f, 96f, 140f, -150f, -116f, 22f, 132f, 78f, -78f, 28f, -100f };
            for (int k = 0; k < treeA.Length; k++)
            {
                Vector3 at = StartAt(sign, treeA[k], treeV[k]);
                float tall = 2.6f + (k * 31 % 7) * 0.4f;
                StartPart(s, PrimitiveType.Cylinder, "Tree" + k + "_Trunk", trunk, at + new Vector3(0f, tall * 0.5f, 0f), new Vector3(0.36f, tall * 0.5f, 0.36f), new Vector3((k % 5 - 2) * 2f, 0f, (k % 3 - 1) * 3f));
                StartPart(s, PrimitiveType.Sphere, "Tree" + k + "_CrownA", leaf, at + new Vector3(0.1f, tall + 0.7f, 0f), new Vector3(2.6f, 2.2f, 2.6f), Vector3.zero);
                StartPart(s, PrimitiveType.Sphere, "Tree" + k + "_CrownB", leaf, at + new Vector3(-0.5f, tall + 1.9f, 0.3f), new Vector3(1.7f, 1.6f, 1.7f), Vector3.zero);
            }
        }
        else
        {
            // "military works, fortified lines": runs of black wall with a tower, at the camp and behind the front
            float[] wallA = { ra + 22f, StopA[3] + 20f, StopA[4] + 26f };
            float[] wallV = { rv + 4f, StopV[3] + 10f, StopV[4] + 12f };
            for (int k = 0; k < wallA.Length; k++)
            {
                Vector3 at = StartAt(sign, wallA[k], wallV[k]);
                StartPart(s, PrimitiveType.Cube, "Works" + k + "_Wall", frame, at + new Vector3(0f, 1.8f, 0f), new Vector3(1f, 3.8f, 16f), new Vector3(0f, (k - 1) * 12f, 0f));
                StartPart(s, PrimitiveType.Cube, "Works" + k + "_Tower", frame, at + new Vector3(0f, 3.4f, 9f), new Vector3(2.6f, 7f, 2.6f), Vector3.zero);
                StartPart(s, PrimitiveType.Cube, "Works" + k + "_Flag", colour, at + new Vector3(-1.4f, 5.4f, 9f), new Vector3(0.06f, 2.4f, 1.4f), Vector3.zero);
                StartPart(s, PrimitiveType.Cube, "Works" + k + "_Merlon", scrap, at + new Vector3(0f, 3.9f, -4f), new Vector3(1.1f, 0.5f, 2f), Vector3.zero);
            }
        }
        partsStatic = false;

        // ---- the people, at the places the quests name ----
        string prefix = ashcloak ? "a_" : "o_";
        string[] keys = EwQuestTable.PlaceKey();
        string[] names = EwQuestTable.PlaceName();
        float[] px = EwQuestTable.PlaceX();
        float[] pz = EwQuestTable.PlaceZ();
        int[] kinds = EwQuestTable.PlaceKind();
        for (int p = 0; p < EwQuestTable.PLACES; p++)
        {
            if (EwQuestTable.PlaceZone()[p] != 1 || !keys[p].StartsWith(prefix) || kinds[p] != EwQuestTable.PK_GIVER) continue;
            float u = px[p] - StartX;
            float v = pz[p] - StartZ;
            Vector3 at = new Vector3(u, StartHeight(Mathf.Abs(u), v), v);
            places[p] = StartPerson(s, font, "Place_" + keys[p], names[p], at, 0f, keys[p].EndsWith("commander") ? colour : cloth, keys[p].EndsWith("commander") ? cloth : colour);
        }
    }

    /// <summary>A ruin of Warden stone, which the map marks as cover: an arch, an arch with one leg fallen, or a lone pillar.</summary>
    private static void StartRuin(Transform under, string name, Vector3 at, float yaw, float size, int kind, Material stone, Material moss)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.transform.localPosition = at;
        root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Transform r = root.transform;
        StartPart(r, PrimitiveType.Cube, "PillarA", stone, new Vector3(-2f * size, 2.2f * size, 0f), new Vector3(1f * size, 4.6f * size, 1f * size), new Vector3(0f, 0f, 1.5f));
        StartPart(r, PrimitiveType.Cube, "FootA", stone, new Vector3(-2f * size, 0.25f * size, 0f), new Vector3(1.4f * size, 0.6f * size, 1.4f * size), Vector3.zero);
        if (kind == 0)
        {
            StartPart(r, PrimitiveType.Cube, "PillarB", stone, new Vector3(2f * size, 2.2f * size, 0f), new Vector3(1f * size, 4.6f * size, 1f * size), new Vector3(0f, 0f, -1f));
            StartPart(r, PrimitiveType.Cube, "Lintel", stone, new Vector3(0f, 4.8f * size, 0f), new Vector3(5.6f * size, 0.9f * size, 1.1f * size), new Vector3(0f, 0f, 0.8f));
            StartPart(r, PrimitiveType.Cube, "Moss", moss, new Vector3(0f, 5.3f * size, 0f), new Vector3(5.8f * size, 0.2f * size, 1.2f * size), new Vector3(0f, 0f, 0.8f));
        }
        else if (kind == 1)
        {
            // one leg stands with half the lintel; the other lies where it fell
            StartPart(r, PrimitiveType.Cube, "Lintel", stone, new Vector3(-0.7f * size, 4.8f * size, 0f), new Vector3(3.2f * size, 0.9f * size, 1.1f * size), new Vector3(0f, 0f, -6f));
            StartPart(r, PrimitiveType.Cube, "Fallen", stone, new Vector3(2.6f * size, 0.5f * size, 0.8f * size), new Vector3(1f * size, 4.2f * size, 1f * size), new Vector3(84f, 25f, 10f));
            StartPart(r, PrimitiveType.Cube, "Block", stone, new Vector3(1.2f * size, 0.4f * size, -1.4f * size), new Vector3(1.3f * size, 0.8f * size, 1f * size), new Vector3(8f, 40f, 12f));
            StartPart(r, PrimitiveType.Cube, "Moss", moss, new Vector3(2.6f * size, 1.05f * size, 0.8f * size), new Vector3(0.9f * size, 0.14f * size, 2.6f * size), new Vector3(-6f, 25f, 0f));
        }
        else
        {
            StartPart(r, PrimitiveType.Cube, "Cap", stone, new Vector3(-2f * size, 4.7f * size, 0f), new Vector3(1.5f * size, 0.5f * size, 1.5f * size), new Vector3(0f, 12f, 3f));
            StartPart(r, PrimitiveType.Cube, "Moss", moss, new Vector3(-2f * size, 5f * size, 0f), new Vector3(1.6f * size, 0.14f * size, 1.6f * size), new Vector3(0f, 12f, 3f));
            StartPart(r, PrimitiveType.Cube, "Block", stone, new Vector3(0.6f * size, 0.45f * size, 0.5f * size), new Vector3(1.6f * size, 0.9f * size, 1.1f * size), new Vector3(0f, 30f, 6f));
        }
    }

    /// <summary>
    /// The Old-Eden Relic, as the paper map draws it: a round machine of ringed stone in the floor of its crater,
    /// lit turquoise at its heart, with lines of light running out across the floor and broken lengths of a
    /// curved wall still standing round it. A thin column of the same light rises from its heart, so the relic
    /// can be found from either side's gate over the ridge. Nothing here flashes or moves.
    /// </summary>
    private static void BuildRelic(Transform zone)
    {
        GameObject relic = new GameObject("Relic");
        relic.transform.SetParent(zone, false);
        relic.transform.localPosition = new Vector3(0f, StartHeight(0f, RelicV), RelicV);
        Transform r = relic.transform;
        Material shell = Flat("Relic_Shell", new Color(0.82f, 0.8f, 0.72f));
        Material band = Flat("Warden_Bronze", new Color(0.33f, 0.5f, 0.46f));
        Material dark = Flat("Relic_Dark", new Color(0.07f, 0.08f, 0.1f));
        Material glow = Unlit("Warden_Lattice", new Color(0.35f, 0.95f, 0.85f));
        Material beam = Unlit("Relic_Beam", new Color(0.62f, 0.98f, 0.93f));
        partsStatic = true;
        // the machine: rings set into the floor, each a little higher toward the middle
        StartPart(r, PrimitiveType.Cylinder, "RingOuter", shell, new Vector3(0f, 0.3f, 0f), new Vector3(44f, 0.3f, 44f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "RingOuterLight", glow, new Vector3(0f, 0.62f, 0f), new Vector3(36f, 0.02f, 36f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "RingMid", band, new Vector3(0f, 0.7f, 0f), new Vector3(34f, 0.35f, 34f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "RingMidLight", glow, new Vector3(0f, 1.07f, 0f), new Vector3(24f, 0.02f, 24f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "RingInner", shell, new Vector3(0f, 1.2f, 0f), new Vector3(22f, 0.4f, 22f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "Heart", glow, new Vector3(0f, 1.65f, 0f), new Vector3(9f, 0.06f, 9f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "HeartRim", dark, new Vector3(0f, 1.62f, 0f), new Vector3(11f, 0.05f, 11f), Vector3.zero);
        StartPart(r, PrimitiveType.Sphere, "Core", glow, new Vector3(0f, 2.4f, 0f), new Vector3(2.4f, 2.4f, 2.4f), Vector3.zero);
        StartPart(r, PrimitiveType.Cylinder, "Beam", beam, new Vector3(0f, 92f, 0f), new Vector3(0.7f, 90f, 0.7f), Vector3.zero);
        // lines of light out across the crater floor
        for (int k = 0; k < 8; k++)
        {
            float angle = k * 45f + 11f;
            float rad = angle * Mathf.Deg2Rad;
            float far = 34f + (k * 13 % 5) * 3f;
            Vector3 middle = new Vector3(Mathf.Sin(rad) * (22f + far) * 0.5f, 0f, Mathf.Cos(rad) * (22f + far) * 0.5f);
            middle.y = StartHeight(middle.x, RelicV + middle.z) - relic.transform.localPosition.y + 0.12f;
            StartPart(r, PrimitiveType.Cube, "Line" + k, glow, middle, new Vector3(0.35f, 0.05f, far - 22f), new Vector3(0f, angle, 0f));
        }
        // what is left of the curved wall round it: six lengths, two of them fallen
        for (int k = 0; k < 6; k++)
        {
            float angle = k * 60f + 24f;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 at = new Vector3(Mathf.Sin(rad) * 31f, 0f, Mathf.Cos(rad) * 31f);
            at.y = StartHeight(at.x, RelicV + at.z) - relic.transform.localPosition.y;
            bool fallen = k == 2 || k == 5;
            float tall = fallen ? 3f : 9f + (k % 2) * 3f;
            for (int piece = -1; piece <= 1; piece++)
            {
                float a2 = (angle + piece * 9f) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a2) * 31f, at.y + tall * 0.5f - 0.4f, Mathf.Cos(a2) * 31f);
                Vector3 lean = fallen ? new Vector3(70f, angle + piece * 9f, piece * 8f) : new Vector3(-6f + k, angle + piece * 9f, piece * 2f);
                if (fallen) p.y = at.y + 0.9f;
                StartPart(r, PrimitiveType.Cube, "Wall" + k + "_" + (piece + 1), shell, p, new Vector3(5.2f, tall, 1.4f), lean);
                if (!fallen) StartPart(r, PrimitiveType.Cube, "Wall" + k + "_Band" + (piece + 1), glow, p + new Vector3(-Mathf.Sin(a2) * 0.72f, tall * 0.18f, -Mathf.Cos(a2) * 0.72f), new Vector3(4.4f, 0.22f, 0.06f), lean);
            }
        }
        partsStatic = false;
    }

    /// <summary>
    /// One side's enemies, on a manager of its own: ten machines, as the Warden yard has. The damaged Mower
    /// by the crater teaches the line. The Shattered Front has a pack of Mowers, a pair of Pruners for the
    /// cone, and a Groundskeeper whose Restore is the cast to interrupt. The Field Warden waits at the breach.
    /// </summary>
    private static EwEnemies BuildStartEnemies(Transform zone, Font font, EwTelegraphs telegraphs, float sign, bool ashcloak, List<EwDummy> views)
    {
        string who = ashcloak ? "Ashcloak" : "Outlaw";
        GameObject holder = new GameObject(who + "Wardens");
        holder.transform.SetParent(zone, false);
        Material stone = Flat("Warden_Stone", new Color(0.78f, 0.75f, 0.66f));
        Material bronze = Flat("Warden_Bronze", new Color(0.33f, 0.5f, 0.46f));
        Material moss = Flat("Warden_Moss", new Color(0.36f, 0.48f, 0.28f));
        Material steel = Flat("Warden_Steel", new Color(0.5f, 0.52f, 0.55f));
        Material light = Unlit("Warden_Lattice", new Color(0.35f, 0.95f, 0.85f));
        Material dent = Flat("Warden_Dent", new Color(0.2f, 0.19f, 0.18f));

        int M = EwEnemyTable.DAMAGED_MOWER;
        int P = EwEnemyTable.DAMAGED_PRUNER;
        int G = EwEnemyTable.DAMAGED_GROUNDSKEEPER;
        int F = EwEnemyTable.FIELD_WARDEN;
        int[] kinds = { M, M, M, M, P, P, G, M, M, F };
        int[] packs = { 0, 1, 1, 1, 2, 2, 3, 3, 3, 4 };
        bool[] reserve = new bool[kinds.Length];
        // the first stands on the way from the crater to the camp; packs stand more than a notice range apart
        float fa = StopA[3];
        float fv = StopV[3];
        float[] ea = { 141f, fa - 12f, fa - 7f, fa - 14f, fa + 14f, fa + 16f, fa, fa + 4f, fa - 4f, ArenaA };
        float[] ev = { -115f, fv - 10f, fv - 13f, fv - 5f, fv - 2f, fv - 8f, fv + 17f, fv + 14f, fv + 14f, ArenaV };

        string[] names = EwEnemyTable.Name();
        int[] ranks = EwEnemyTable.Rank();
        int[] levels = EwEnemyTable.Level();
        float[] healths = EwEnemyTable.Health();
        float[] armors = EwEnemyTable.Armor();
        float[] radii = EwEnemyTable.Radius();
        float[] notices = EwEnemyTable.Notice();
        int[] pips = EwEnemyTable.Pips();
        int[] phases = EwEnemyTable.Phases();

        GameObject managerObject = new GameObject(who + "Enemies");
        managerObject.transform.SetParent(zone, false);
        EwEnemies manager = managerObject.AddUdonSharpComponent<EwEnemies>();
        EwDummy[] mine = new EwDummy[kinds.Length];
        for (int i = 0; i < kinds.Length; i++)
        {
            int kind = kinds[i];
            string name = who + " " + names[kind] + " " + (i + 1);
            GameObject go;
            if (kind == M) go = MowerBody(holder.transform, name, 0f, 0f, stone, bronze, steel, light);
            else if (kind == F) go = WalkerBody(holder.transform, name, stone, bronze, steel, light);
            else go = PrunerBody(holder.transform, name, 0f, 0f, kind == G ? 1.5f : 1f, kind != P, stone, bronze, steel, light, moss);
            go.transform.localPosition = StartAt(sign, ea[i], ev[i]);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);       // facing down the route, toward whoever climbs it
            // damaged: a dark patch where the plating is gone, and a list to one side
            Transform body = go.transform.Find("Body");
            if (body != null)
            {
                float size = kind == G ? 1.5f : 1f;
                if (kind == F) GearPart(PrimitiveType.Cube, "Dent", body, dent, new Vector3(0.9f, 4.1f, -0.6f), new Vector3(1.2f, 0.7f, 1.3f), new Vector3(0f, 12f, 24f));
                else GearPart(PrimitiveType.Cube, "Dent", body, dent, new Vector3(0.42f * size, 0.72f * size, -0.2f * size), new Vector3(0.5f, 0.34f, 0.7f) * size, new Vector3(0f, 12f, 14f));
                body.localRotation = Quaternion.Euler(0f, 0f, kind == F ? 2f : 5f);
            }
            EwDummy d = go.AddUdonSharpComponent<EwDummy>();
            d.title = names[kind];
            d.body = body;
            d.disposition = EwDummy.Hostile;
            d.rank = ranks[kind];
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
            mine[i] = d;
            views.Add(d);
        }
        manager.telegraphs = telegraphs;
        manager.views = mine;
        manager.kinds = kinds;
        manager.packs = packs;
        manager.reserve = reserve;
        manager.groundLayers = ReceivingLayers;
        manager.noLoot = true;                  // section 14: the battlefield has no loot of its own
        EditorUtility.SetDirty(manager);
        return manager;
    }

    /// <summary>
    /// The Field Warden, as the map draws the machine at the Warden Fight: a domed body carried high on four
    /// jointed legs, with one eye. A stand-in built from blocks, like every other Warden here.
    /// </summary>
    private static GameObject WalkerBody(Transform under, string name, Material stone, Material bronze, Material steel, Material light)
    {
        Transform b = WardenRoot(under, name, 0f, 0f);
        GearPart(PrimitiveType.Sphere, "Dome", b, stone, new Vector3(0f, 3.5f, 0f), new Vector3(3.4f, 2.4f, 3.4f), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Skirt", b, bronze, new Vector3(0f, 3f, 0f), new Vector3(3.7f, 0.3f, 3.7f), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Belly", b, steel, new Vector3(0f, 2.5f, 0f), new Vector3(2.2f, 0.4f, 2.2f), Vector3.zero);
        GearPart(PrimitiveType.Sphere, "Eye", b, light, new Vector3(0f, 3.6f, 1.45f), new Vector3(0.9f, 0.9f, 0.5f), Vector3.zero);
        for (int k = 0; k < 4; k++)
        {
            float lx = k % 2 == 0 ? -1f : 1f;
            float lz = k < 2 ? 1f : -1f;
            GearPart(PrimitiveType.Sphere, "Hip" + k, b, bronze, new Vector3(lx * 1.5f, 2.9f, lz * 1.5f), new Vector3(0.9f, 0.9f, 0.9f), Vector3.zero);
            GearPart(PrimitiveType.Cube, "Thigh" + k, b, steel, new Vector3(lx * 2.2f, 3.3f, lz * 2.2f), new Vector3(0.45f, 2.2f, 0.45f), new Vector3(lz * 50f, 0f, -lx * 50f));
            GearPart(PrimitiveType.Sphere, "Knee" + k, b, bronze, new Vector3(lx * 2.9f, 3.9f, lz * 2.9f), new Vector3(0.8f, 0.8f, 0.8f), Vector3.zero);
            GearPart(PrimitiveType.Cube, "Shin" + k, b, stone, new Vector3(lx * 3.2f, 1.95f, lz * 3.2f), new Vector3(0.5f, 4f, 0.5f), new Vector3(-lz * 8f, 0f, lx * 8f));
            GearPart(PrimitiveType.Cylinder, "Foot" + k, b, steel, new Vector3(lx * 3.45f, 0.1f, lz * 3.45f), new Vector3(1.2f, 0.1f, 1.2f), Vector3.zero);
        }
        return b.parent.gameObject;
    }

    /// <summary>The Training Ground's targets: plates of Warden stone on posts. They never fight back.</summary>
    private static void BuildStartTargets(Transform zone, Font font, float sign, bool ashcloak, List<EwDummy> targets)
    {
        Material stone = Flat("Warden_Stone", new Color(0.78f, 0.75f, 0.66f));
        Material wood = ashcloak ? Flat("Start_AshIron", new Color(0.13f, 0.13f, 0.15f)) : Flat("Start_OutlawWood", new Color(0.42f, 0.31f, 0.2f));
        for (int k = 0; k < 4; k++)
        {
            GameObject go = new GameObject((ashcloak ? "Ashcloak" : "Outlaw") + " training target " + (k + 1));
            go.transform.SetParent(zone, false);
            go.transform.localPosition = StartAt(sign, StopA[2] - 9f - (k % 2) * 2f, StopV[2] - 6f + k * 4f);
            GameObject body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.layer = BodyLayer;
            GearPart(PrimitiveType.Cube, "Post", body.transform, wood, new Vector3(0f, 0.7f, 0f), new Vector3(0.16f, 1.4f, 0.16f), new Vector3(0f, 0f, k % 2 == 0 ? 3f : -4f));
            GearPart(PrimitiveType.Cylinder, "Plate", body.transform, stone, new Vector3(0f, 1.45f, 0f), new Vector3(1.1f, 0.07f, 1.1f), new Vector3(90f, 0f, 0f));
            GearPart(PrimitiveType.Cylinder, "Ring", body.transform, wood, new Vector3(0f, 1.45f, -0.03f), new Vector3(0.7f, 0.06f, 0.7f), new Vector3(90f, 0f, 0f));
            GearPart(PrimitiveType.Cylinder, "Bull", body.transform, stone, new Vector3(0f, 1.45f, -0.06f), new Vector3(0.3f, 0.06f, 0.3f), new Vector3(90f, 0f, 0f));
            GearPart(PrimitiveType.Cube, "Foot", body.transform, wood, new Vector3(0f, 0.06f, 0f), new Vector3(0.9f, 0.12f, 0.9f), new Vector3(0f, 20f, 0f));
            EwDummy d = go.AddUdonSharpComponent<EwDummy>();
            d.title = "Training target";
            d.body = body.transform;
            d.disposition = EwDummy.Neutral;       // never fights back: it has no attack
            d.rank = 0;
            d.level = 1;
            d.maxHealth = 400f;
            d.radius = 0.6f;
            BuildPlate(go, d, font);
            EditorUtility.SetDirty(d);
            targets.Add(d);
        }
    }

    /// <summary>
    /// The barrage (owner's direction, 7 December 2026): a battery of three guns on each side's outer cliff, the
    /// shells that cross overhead between them, and the script that flies them. The Outlaws' guns are cobbled
    /// from pipe and timber; the Ashcloak's are black iron mortars on steel beds.
    /// </summary>
    private static void BuildArtillery(Transform zone)
    {
        EwProgramAssets.Ensure(typeof(EwArtillery));
        GameObject holder = new GameObject("Barrage");
        holder.transform.SetParent(zone, false);
        Transform h = holder.transform;
        Material wood = Flat("Start_OutlawWood", new Color(0.42f, 0.31f, 0.2f));
        Material rust = Flat("Start_OutlawRust", new Color(0.5f, 0.31f, 0.2f));
        Material indigo = Flat("Start_OutlawIndigo", new Color(0.26f, 0.23f, 0.56f));
        Material iron = Flat("Start_AshIron", new Color(0.13f, 0.13f, 0.15f));
        Material steel = Flat("Start_AshSteel", new Color(0.3f, 0.3f, 0.32f));
        Material crimson = Flat("Start_AshCrimson", new Color(0.6f, 0.1f, 0.13f));
        Material flashMaterial = Unlit("Barrage_Flash", new Color(1f, 0.93f, 0.7f));
        Material smoke = Unlit("Barrage_Smoke", new Color(0.62f, 0.62f, 0.62f));
        Material[] shellMaterial = { Unlit("Barrage_ShellOutlaws", new Color(0.66f, 0.84f, 1f)), Unlit("Barrage_ShellAshcloak", new Color(1f, 0.56f, 0.36f)) };

        float[] gunV = { -104f, -8f, 86f };
        Transform[][] muzzles = { new Transform[gunV.Length], new Transform[gunV.Length] };
        Transform[] flashes = new Transform[gunV.Length * 2];
        for (int side = 0; side < 2; side++)
        {
            float sign = side == 0 ? -1f : 1f;
            for (int k = 0; k < gunV.Length; k++)
            {
                GameObject gun = new GameObject((side == 0 ? "OutlawGun" : "AshcloakGun") + (k + 1));
                gun.transform.SetParent(h, false);
                gun.transform.localPosition = StartAt(sign, 257f, gunV[k]);
                // a gun's forward is toward the other side
                gun.transform.localRotation = Quaternion.Euler(0f, side == 0 ? 90f : -90f, 0f);
                Transform g = gun.transform;
                partsStatic = true;
                if (side == 0)
                {
                    StartPart(g, PrimitiveType.Cube, "Bed", wood, new Vector3(0f, 0.5f, 0f), new Vector3(3.4f, 0.4f, 4.6f), new Vector3(0f, 6f, 2f));
                    StartPart(g, PrimitiveType.Cube, "CheekA", wood, new Vector3(-1.1f, 1.6f, 0.2f), new Vector3(0.4f, 2.2f, 2.8f), new Vector3(-18f, 0f, 3f));
                    StartPart(g, PrimitiveType.Cube, "CheekB", rust, new Vector3(1.1f, 1.5f, 0.2f), new Vector3(0.4f, 2f, 2.6f), new Vector3(-18f, 0f, -4f));
                    StartPart(g, PrimitiveType.Cylinder, "Barrel", rust, new Vector3(0f, 3.4f, 1.6f), new Vector3(1.3f, 3.4f, 1.3f), new Vector3(38f, 0f, 0f));
                    StartPart(g, PrimitiveType.Cylinder, "BarrelBandA", indigo, new Vector3(0f, 2.5f, 0.9f), new Vector3(1.5f, 0.2f, 1.5f), new Vector3(38f, 0f, 0f));
                    StartPart(g, PrimitiveType.Cylinder, "BarrelBandB", wood, new Vector3(0f, 4.6f, 2.55f), new Vector3(1.45f, 0.16f, 1.45f), new Vector3(38f, 0f, 0f));
                    StartPart(g, PrimitiveType.Cylinder, "WheelA", wood, new Vector3(-1.8f, 1.1f, -0.6f), new Vector3(2.2f, 0.15f, 2.2f), new Vector3(0f, 0f, 90f));
                    StartPart(g, PrimitiveType.Cylinder, "WheelB", wood, new Vector3(1.8f, 1.0f, -0.6f), new Vector3(2f, 0.15f, 2f), new Vector3(0f, 0f, 86f));
                }
                else
                {
                    StartPart(g, PrimitiveType.Cube, "Bed", steel, new Vector3(0f, 0.4f, 0f), new Vector3(4f, 0.8f, 4.4f), Vector3.zero);
                    StartPart(g, PrimitiveType.Cube, "Yoke", iron, new Vector3(0f, 1.6f, 0.2f), new Vector3(2.8f, 1.8f, 1.6f), Vector3.zero);
                    StartPart(g, PrimitiveType.Cylinder, "Barrel", iron, new Vector3(0f, 3.4f, 1.6f), new Vector3(1.7f, 3.2f, 1.7f), new Vector3(38f, 0f, 0f));
                    StartPart(g, PrimitiveType.Cylinder, "BarrelBand", crimson, new Vector3(0f, 4.8f, 2.7f), new Vector3(1.85f, 0.2f, 1.85f), new Vector3(38f, 0f, 0f));
                    StartPart(g, PrimitiveType.Cube, "Shield", iron, new Vector3(0f, 2.2f, 2.4f), new Vector3(4.2f, 2.6f, 0.2f), new Vector3(-12f, 0f, 0f));
                }
                partsStatic = false;
                GameObject muzzle = new GameObject("Muzzle");
                muzzle.transform.SetParent(g, false);
                muzzle.transform.localPosition = new Vector3(0f, 6.2f, 3.8f);
                muzzles[side][k] = muzzle.transform;
                GameObject flash = StartPart(muzzle.transform, PrimitiveType.Sphere, "Flash", flashMaterial, Vector3.zero, new Vector3(3.2f, 3.2f, 3.2f), Vector3.zero);
                flash.SetActive(false);
                flashes[side * gunV.Length + k] = flash.transform;
            }
        }

        // six shells a side: a bright slug with a tail of smoke that thins behind it
        const int perSide = 6;
        Transform[] shells = new Transform[perSide * 2];
        Transform[] bursts = new Transform[perSide * 2];
        for (int i = 0; i < shells.Length; i++)
        {
            int side = i / perSide;
            GameObject shell = new GameObject((side == 0 ? "OutlawShell" : "AshcloakShell") + (i % perSide + 1));
            shell.transform.SetParent(h, false);
            StartPart(shell.transform, PrimitiveType.Capsule, "Slug", shellMaterial[side], Vector3.zero, new Vector3(1f, 1.8f, 1f), new Vector3(90f, 0f, 0f));
            float[] back = { 2.6f, 5.2f, 8.4f, 12.2f, 16.6f };
            for (int t = 0; t < back.Length; t++)
            {
                float size = 1.5f - t * 0.24f;
                StartPart(shell.transform, PrimitiveType.Sphere, "Smoke" + t, smoke, new Vector3((t % 2 == 0 ? 0.2f : -0.2f), (t % 3 - 1) * 0.2f, -back[t]), new Vector3(size, size, size), Vector3.zero);
            }
            shell.SetActive(false);
            shells[i] = shell.transform;
            GameObject burst = StartPart(h, PrimitiveType.Sphere, "Burst" + (i + 1), flashMaterial, Vector3.zero, Vector3.one, Vector3.zero);
            burst.SetActive(false);
            bursts[i] = burst.transform;
        }

        // two voices: a gun's report where it fired, and the far thump where a shell came down
        AudioSource[] voices = new AudioSource[2];
        for (int v = 0; v < 2; v++)
        {
            GameObject voice = new GameObject(v == 0 ? "FireVoice" : "HitVoice");
            voice.transform.SetParent(h, false);
            AudioSource source = voice.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 60f;
            source.maxDistance = 800f;
            source.volume = v == 0 ? 0.55f : 0.45f;
            source.dopplerLevel = 0f;
            voices[v] = source;
        }

        GameObject centre = new GameObject("BarrageCentre");
        centre.transform.SetParent(h, false);
        EwArtillery script = holder.AddUdonSharpComponent<EwArtillery>();
        script.centre = centre.transform;
        script.outlawGuns = muzzles[0];
        script.ashcloakGuns = muzzles[1];
        script.shells = shells;
        script.bursts = bursts;
        script.flashes = flashes;
        script.fireVoice = voices[0];
        script.hitVoice = voices[1];
        script.fireClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Edenward/Audio/Ambient/EwAmb_artillery_fire.wav");
        script.hitClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Edenward/Audio/Ambient/EwAmb_artillery_hit.wav");
        if (script.fireClip == null || script.hitClip == null) Debug.LogWarning("[Edenward] The barrage's sounds were not found in Assets/Edenward/Audio/Ambient, so it is silent. Pull the repository again.");
        EditorUtility.SetDirty(script);
    }

    // =====================================================================================
    // the printing bay
    // =====================================================================================

    private class TitleParts
    {
        public Transform titleSpot;
        public Transform creationSpot;
        public GameObject blind;
        public GameObject panelTitle;
        public GameObject panelSlots;
        public GameObject panelConfirm;
        public GameObject panelCreate;
        public Text statusText;
        public Text versionText;
        public Text[] slotTitles = new Text[3];
        public Text[] slotLines = new Text[3];
        public Text[] slotActions = new Text[3];
        public Image[] slotCrests = new Image[3];
        public Text confirmText;
        public Text createStep;
        public Text createChoice;
        public GameObject[] cards = new GameObject[3];
        public Text[] cardTitles = new Text[3];
        public Text[] cardWords = new Text[3];
        public Image[] cardCrests = new Image[3];
        public GameObject gateButton;
        public GameObject skipButton;
        public Text gateText;
        public List<GameObject> buttons = new List<GameObject>();
        public List<int> buttonValues = new List<int>();
        public List<string> buttonUse = new List<string>();
        public EwSpin spinner;
    }

    private static void TitleAdd(TitleParts tp, GameObject button, int value, string use)
    {
        tp.buttons.Add(button);
        tp.buttonValues.Add(value);
        tp.buttonUse.Add(use);
    }

    /// <summary>
    /// The printing bay. Research for the look, 7 December 2026: World of Warcraft's goblin machines are known
    /// by their unnecessary rockets and by buildings that lean, and the first Ratchet &amp; Clank by a mechanical,
    /// cartoon world of visible gears and glowing canisters. Nothing here copies a design from either: it takes
    /// the habits (lean, mismatch, oversize, moving parts on show) and builds them from this game's own kit:
    /// rusted metal, weathered wood, canvas, indigo paint and cut-up Warden plating.
    /// </summary>
    private static TitleParts BuildPrintingBay(Transform root, Font font, Font body)
    {
        TitleParts tp = new TitleParts();
        spinParts = new List<Transform>();
        spinAxes = new List<Vector3>();
        spinSpeeds = new List<float>();
        spinWobbles = new List<float>();
        System.Random random = new System.Random(46);

        GameObject bay = new GameObject("PrintingBay");
        bay.transform.SetParent(root, false);
        bay.transform.localPosition = new Vector3(BayX, 0f, BayZ);
        Transform b = bay.transform;

        Material rust = Flat("Bay_Rust", new Color(0.55f, 0.33f, 0.2f));
        Material rustDark = Flat("Bay_RustDark", new Color(0.36f, 0.22f, 0.15f));
        Material steel = Flat("Bay_Steel", new Color(0.44f, 0.46f, 0.5f));
        Material wood = Flat("Bay_Wood", new Color(0.42f, 0.31f, 0.2f));
        Material canvas = Flat("Bay_Canvas", new Color(0.86f, 0.81f, 0.69f));
        Material indigo = Flat("Bay_Indigo", new Color(0.26f, 0.23f, 0.56f));
        Material stone = Flat("Warden_Stone", new Color(0.78f, 0.75f, 0.66f));
        Material bronze = Flat("Warden_Bronze", new Color(0.33f, 0.5f, 0.46f));
        Material hazard = Flat("Bay_Hazard", new Color(0.9f, 0.72f, 0.15f));
        Material brass = Flat("Bay_Brass", new Color(0.72f, 0.56f, 0.24f));
        Material floorMat = Flat("Bay_Floor", new Color(0.27f, 0.25f, 0.26f));
        Material bulb = Unlit("Bay_Bulb", new Color(1f, 0.86f, 0.55f));
        Material glass = Unlit("Bay_Glass", new Color(0.35f, 0.95f, 0.85f));
        Material puff = Unlit("Bay_Steam", new Color(0.8f, 0.8f, 0.78f));
        Material ink = Flat("Bay_Ink", new Color(0.09f, 0.08f, 0.1f));
        Material[] patch = { rust, rustDark, steel, wood, stone, bronze, indigo, canvas };

        // ---- the floor: a round deck of plates, with a box under it to stand on and walls nobody sees ----
        partsStatic = true;
        GameObject deck = StartPart(b, PrimitiveType.Cylinder, "Deck", floorMat, new Vector3(0f, -0.2f, 0f), new Vector3(52f, 0.2f, 52f), Vector3.zero);
        deck.layer = 0;
        GameObject floor = new GameObject("FloorCollider");
        floor.transform.SetParent(b, false);
        floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        floor.AddComponent<BoxCollider>().size = new Vector3(56f, 1f, 56f);
        StartWall(b, "Wall_N", new Vector3(0f, 10f, 24f), new Vector3(56f, 30f, 1f));
        StartWall(b, "Wall_S", new Vector3(0f, 10f, -24f), new Vector3(56f, 30f, 1f));
        StartWall(b, "Wall_E", new Vector3(24f, 10f, 0f), new Vector3(1f, 30f, 56f));
        StartWall(b, "Wall_W", new Vector3(-24f, 10f, 0f), new Vector3(1f, 30f, 56f));
        // floor plates that do not line up, and hazard stripes round the print pad
        for (int k = 0; k < 26; k++)
        {
            float angle = (float)random.NextDouble() * 360f;
            float far = 4f + (float)random.NextDouble() * 18f;
            Vector3 at = new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * far, 0.012f + k * 0.0006f, Mathf.Cos(angle * Mathf.Deg2Rad) * far);
            StartPart(b, PrimitiveType.Cube, "FloorPlate" + k, patch[random.Next(0, 5)], at, new Vector3(2f + (float)random.NextDouble() * 2.5f, 0.02f, 1.5f + (float)random.NextDouble() * 2f),
                new Vector3(0f, (float)random.NextDouble() * 90f, 0f));
        }
        StartPart(b, PrimitiveType.Cylinder, "PrintPad", stone, new Vector3(0f, 0.03f, -6f), new Vector3(4.4f, 0.03f, 4.4f), Vector3.zero);
        StartPart(b, PrimitiveType.Cylinder, "PrintPadRing", glass, new Vector3(0f, 0.035f, -6f), new Vector3(3.2f, 0.031f, 3.2f), Vector3.zero);
        StartPart(b, PrimitiveType.Cylinder, "PrintPadCore", stone, new Vector3(0f, 0.04f, -6f), new Vector3(2.9f, 0.032f, 2.9f), Vector3.zero);
        for (int k = 0; k < 8; k++)
        {
            float angle = k * 45f + 12f;
            StartPart(b, PrimitiveType.Cube, "PadStripe" + k, hazard, new Vector3(Mathf.Sin(angle * Mathf.Deg2Rad) * 2.9f, 0.045f, -6f + Mathf.Cos(angle * Mathf.Deg2Rad) * 2.9f),
                new Vector3(0.9f, 0.02f, 0.35f), new Vector3(0f, angle + 90f, 0f));
        }

        // ---- the fence of plates round the yard: every one a different height, lean and metal ----
        for (int k = 0; k < 34; k++)
        {
            float angle = k * 360f / 34f;
            float rad = angle * Mathf.Deg2Rad;
            float tall = 5f + (float)random.NextDouble() * 8f;
            float wide = 4.4f + (float)random.NextDouble() * 1.6f;
            Vector3 at = new Vector3(Mathf.Sin(rad) * 25.4f, tall * 0.5f - 0.3f, Mathf.Cos(rad) * 25.4f);
            StartPart(b, PrimitiveType.Cube, "Fence" + k, patch[random.Next(0, patch.Length)], at, new Vector3(wide, tall, 0.25f),
                new Vector3((float)random.NextDouble() * 6f - 3f, angle, (float)random.NextDouble() * 7f - 3.5f));
            if (k % 3 == 0)
            {
                // a brace, and a patch bolted over whatever was wrong with the plate
                StartPart(b, PrimitiveType.Cube, "FenceBrace" + k, wood, new Vector3(Mathf.Sin(rad) * 24.5f, tall * 0.35f, Mathf.Cos(rad) * 24.5f), new Vector3(0.25f, tall * 0.9f, 0.25f),
                    new Vector3(18f, angle, 6f));
                StartPart(b, PrimitiveType.Cube, "FencePatch" + k, patch[random.Next(0, patch.Length)], new Vector3(Mathf.Sin(rad) * 25.15f, tall * 0.55f, Mathf.Cos(rad) * 25.15f),
                    new Vector3(1.6f, 1.2f, 0.12f), new Vector3(0f, angle, (float)random.NextDouble() * 30f - 15f));
            }
        }

        // ---- the Printer: a boiler in the north-west with bands, a porthole, stacks and its works on show ----
        Transform printer = new GameObject("Printer").transform;
        printer.SetParent(b, false);
        printer.localPosition = new Vector3(-13f, 0f, 11f);
        StartPart(printer, PrimitiveType.Cylinder, "Tank", rust, new Vector3(0f, 4.4f, 0f), new Vector3(7.5f, 4.4f, 7.5f), new Vector3(0f, 0f, 2.5f));
        StartPart(printer, PrimitiveType.Sphere, "TankCap", rustDark, new Vector3(0.35f, 8.7f, 0f), new Vector3(7.4f, 3.2f, 7.4f), new Vector3(0f, 0f, 2.5f));
        StartPart(printer, PrimitiveType.Cylinder, "BandA", steel, new Vector3(0.08f, 2f, 0f), new Vector3(7.8f, 0.18f, 7.8f), new Vector3(0f, 0f, 2.5f));
        StartPart(printer, PrimitiveType.Cylinder, "BandB", brass, new Vector3(0.2f, 5.1f, 0f), new Vector3(7.8f, 0.14f, 7.8f), new Vector3(0f, 0f, 4f));
        StartPart(printer, PrimitiveType.Cylinder, "BandC", steel, new Vector3(0.3f, 7.6f, 0f), new Vector3(7.75f, 0.18f, 7.75f), new Vector3(0f, 0f, 1f));
        StartPart(printer, PrimitiveType.Cube, "PatchA", stone, new Vector3(2.6f, 3.4f, -2.75f), new Vector3(2.2f, 1.6f, 0.2f), new Vector3(0f, -43f, 7f));
        StartPart(printer, PrimitiveType.Cube, "PatchB", indigo, new Vector3(-1.2f, 6.2f, -3.6f), new Vector3(1.8f, 1.3f, 0.2f), new Vector3(0f, 18f, -9f));
        StartPart(printer, PrimitiveType.Cylinder, "PortholeRim", brass, new Vector3(1.1f, 4.2f, -3.62f), new Vector3(2.3f, 0.12f, 2.3f), new Vector3(90f, -17f, 0f));
        StartPart(printer, PrimitiveType.Cylinder, "Porthole", glass, new Vector3(1.12f, 4.2f, -3.7f), new Vector3(1.8f, 0.1f, 1.8f), new Vector3(90f, -17f, 0f));
        for (int k = 0; k < 6; k++)
        {
            float angle = k * 60f * Mathf.Deg2Rad;
            StartPart(printer, PrimitiveType.Sphere, "PortholeBolt" + k, steel, new Vector3(1.1f + Mathf.Cos(angle) * 1.05f, 4.2f + Mathf.Sin(angle) * 1.05f, -3.72f), Vector3.one * 0.2f, Vector3.zero);
        }
        // three stacks, none of them straight, each with a hat and a puff of steam that turns over it
        float[] stackX = { -1.8f, 0.6f, 2.4f };
        float[] stackTall = { 5.5f, 7.5f, 4f };
        float[] stackLean = { -6f, 3f, 9f };
        for (int k = 0; k < 3; k++)
        {
            Vector3 foot = new Vector3(stackX[k], 9.4f, 0.8f - k * 0.9f);
            StartPart(printer, PrimitiveType.Cylinder, "Stack" + k, k == 1 ? steel : rustDark, foot + new Vector3(stackLean[k] * 0.03f * stackTall[k], stackTall[k] * 0.5f, 0f),
                new Vector3(1.1f - k * 0.15f, stackTall[k] * 0.5f, 1.1f - k * 0.15f), new Vector3(0f, 0f, -stackLean[k]));
            Vector3 top = foot + new Vector3(stackLean[k] * 0.06f * stackTall[k] * 0.5f + stackLean[k] * 0.01f, stackTall[k], 0f);
            StartPart(printer, PrimitiveType.Cylinder, "StackHat" + k, brass, top + new Vector3(0f, 0.5f, 0f), new Vector3(1.7f - k * 0.15f, 0.08f, 1.7f - k * 0.15f), new Vector3(8f, 0f, -stackLean[k]));
            StartPart(printer, PrimitiveType.Cube, "StackHatLeg" + k, steel, top + new Vector3(0f, 0.25f, 0f), new Vector3(0.1f, 0.5f, 0.9f), Vector3.zero);
            partsStatic = false;
            Transform steam = new GameObject("Steam" + k).transform;
            steam.SetParent(printer, false);
            steam.localPosition = top + new Vector3(0f, 1.6f, 0f);
            StartPart(steam, PrimitiveType.Sphere, "PuffA", puff, new Vector3(0.3f, 0f, 0f), Vector3.one * 1.3f, Vector3.zero);
            StartPart(steam, PrimitiveType.Sphere, "PuffB", puff, new Vector3(-0.5f, 0.8f, 0.3f), Vector3.one * 1.0f, Vector3.zero);
            StartPart(steam, PrimitiveType.Sphere, "PuffC", puff, new Vector3(0.2f, 1.5f, -0.4f), Vector3.one * 0.7f, Vector3.zero);
            Spin(steam, Vector3.up, 14f + k * 5f, 2.5f);
            partsStatic = true;
        }
        // the works: gears on the side of the tank that drive nothing in particular
        Gear(printer, "GearBig", steel, brass, new Vector3(-0.8f, 2.6f, -3.95f), new Vector3(0f, 8f, 0f), 1.5f, 10, 0.3f, 22f);
        Gear(printer, "GearMid", brass, steel, new Vector3(1.55f, 1.55f, -3.9f), new Vector3(0f, -6f, 0f), 0.95f, 8, 0.28f, -34.7f);
        Gear(printer, "GearSmall", rustDark, brass, new Vector3(-2.75f, 4.1f, -3.5f), new Vector3(0f, 24f, 0f), 0.6f, 6, 0.24f, -55f);
        // the nozzle arm over the print pad, where a player is printed
        PipeRun(printer, "FeedPipe", brass, steel, 0.22f, new Vector3(3.2f, 6f, -2f), new Vector3(6.5f, 6.8f, -6f), new Vector3(11f, 6.2f, -13f), new Vector3(13f, 5.2f, -16.6f));
        StartPart(printer, PrimitiveType.Cylinder, "Nozzle", steel, new Vector3(13f, 4.5f, -16.9f), new Vector3(0.9f, 0.7f, 0.9f), new Vector3(0f, 0f, 4f));
        StartPart(printer, PrimitiveType.Cylinder, "NozzleTip", glass, new Vector3(13f, 3.72f, -16.95f), new Vector3(0.45f, 0.1f, 0.45f), Vector3.zero);
        StartPart(printer, PrimitiveType.Cube, "NozzleBrace", wood, new Vector3(9f, 3.3f, -12f), new Vector3(0.25f, 7f, 0.25f), new Vector3(24f, 30f, 0f));
        StartPart(printer, PrimitiveType.Cube, "NozzleBraceRope", canvas, new Vector3(11.4f, 5.9f, -14.5f), new Vector3(0.5f, 0.3f, 0.5f), new Vector3(10f, 30f, 20f));

        // ---- the fuel pod: strapped to the east fence on its side, because that is where it fitted ----
        Transform pod = new GameObject("FuelPod").transform;
        pod.SetParent(b, false);
        pod.localPosition = new Vector3(17f, 6.2f, 13f);
        pod.localRotation = Quaternion.Euler(0f, 38f, 12f);
        StartPart(pod, PrimitiveType.Capsule, "Body", canvas, Vector3.zero, new Vector3(3f, 4.6f, 3f), new Vector3(0f, 0f, 90f));
        StartPart(pod, PrimitiveType.Cylinder, "StripeA", indigo, new Vector3(-1.6f, 0f, 0f), new Vector3(3.08f, 0.35f, 3.08f), new Vector3(0f, 0f, 90f));
        StartPart(pod, PrimitiveType.Cylinder, "StripeB", hazard, new Vector3(1.9f, 0f, 0f), new Vector3(3.06f, 0.2f, 3.06f), new Vector3(0f, 0f, 90f));
        StartPart(pod, PrimitiveType.Cylinder, "Bell", rustDark, new Vector3(-4.7f, 0f, 0f), new Vector3(2.1f, 0.6f, 2.1f), new Vector3(0f, 0f, 90f));
        StartPart(pod, PrimitiveType.Cube, "FinA", rust, new Vector3(-3.4f, 1.7f, 0f), new Vector3(1.8f, 1.6f, 0.12f), new Vector3(0f, 0f, 25f));
        StartPart(pod, PrimitiveType.Cube, "FinB", rust, new Vector3(-3.4f, -1.1f, 1.4f), new Vector3(1.8f, 1.6f, 0.12f), new Vector3(55f, 0f, -25f));
        StartPart(pod, PrimitiveType.Cube, "FinC", steel, new Vector3(-3.4f, -1.1f, -1.4f), new Vector3(1.8f, 1.6f, 0.12f), new Vector3(-55f, 0f, -25f));
        StartPart(pod, PrimitiveType.Cube, "StrapA", wood, new Vector3(-1f, -2.6f, 0f), new Vector3(0.3f, 5.6f, 0.3f), new Vector3(0f, 0f, 8f));
        StartPart(pod, PrimitiveType.Cube, "StrapB", wood, new Vector3(2f, -2.8f, 0.3f), new Vector3(0.3f, 6f, 0.3f), new Vector3(6f, 0f, -14f));
        StartPart(pod, PrimitiveType.Cylinder, "BeltA", rustDark, new Vector3(-0.4f, 0f, 0f), new Vector3(3.14f, 0.12f, 3.14f), new Vector3(0f, 0f, 90f));
        PipeRun(b, "PodPipe", rustDark, brass, 0.16f, new Vector3(13.4f, 4.6f, 10.2f), new Vector3(11f, 3.2f, 8.5f), new Vector3(11f, 0.4f, 8.5f), new Vector3(5.5f, 0.3f, 9.6f), new Vector3(4.6f, 0.3f, 12f));

        // ---- the title board at the north end: a gantry, a patchwork back, bulbs, and gears above it ----
        Transform board = new GameObject("TitleBoard").transform;
        board.SetParent(b, false);
        board.localPosition = new Vector3(0f, 0f, 6f);
        StartPart(board, PrimitiveType.Cube, "LegA", wood, new Vector3(-4.3f, 3.4f, 0.5f), new Vector3(0.5f, 7f, 0.5f), new Vector3(0f, 0f, 3f));
        StartPart(board, PrimitiveType.Cube, "LegB", rustDark, new Vector3(4.3f, 3.3f, 0.5f), new Vector3(0.45f, 6.8f, 0.6f), new Vector3(0f, 0f, -2f));
        StartPart(board, PrimitiveType.Cube, "LegBraceA", wood, new Vector3(-5.4f, 1.6f, 0.9f), new Vector3(0.25f, 3.8f, 0.25f), new Vector3(0f, 0f, -34f));
        StartPart(board, PrimitiveType.Cube, "LegBraceB", steel, new Vector3(5.3f, 1.5f, 0.9f), new Vector3(0.2f, 3.6f, 0.2f), new Vector3(0f, 0f, 31f));
        StartPart(board, PrimitiveType.Cube, "Beam", rust, new Vector3(0f, 6.7f, 0.5f), new Vector3(9.6f, 0.5f, 0.6f), new Vector3(0f, 0f, 1.2f));
        // the back: five plates, no two the same
        StartPart(board, PrimitiveType.Cube, "BackA", ink, new Vector3(0f, 3.4f, 0.3f), new Vector3(6.6f, 4.2f, 0.2f), new Vector3(0f, 0f, 0.6f));
        StartPart(board, PrimitiveType.Cube, "BackB", rustDark, new Vector3(-3.3f, 3.2f, 0.36f), new Vector3(1.5f, 4.6f, 0.2f), new Vector3(0f, 0f, 2.5f));
        StartPart(board, PrimitiveType.Cube, "BackC", steel, new Vector3(3.35f, 3.5f, 0.36f), new Vector3(1.4f, 4.3f, 0.2f), new Vector3(0f, 0f, -3f));
        StartPart(board, PrimitiveType.Cube, "BackD", wood, new Vector3(0.3f, 5.75f, 0.34f), new Vector3(7.2f, 0.7f, 0.22f), new Vector3(0f, 0f, -1f));
        StartPart(board, PrimitiveType.Cube, "BackE", bronze, new Vector3(-0.2f, 1.05f, 0.34f), new Vector3(7f, 0.6f, 0.22f), new Vector3(0f, 0f, 1.4f));
        for (int k = 0; k < 9; k++)
        {
            // bulbs on a wire that sags, two of them a different size because those were the ones in the box
            float x = -3.6f + k * 0.9f;
            float sag = 0.12f * (16f - (k - 4f) * (k - 4f)) / 16f;
            StartPart(board, PrimitiveType.Sphere, "Bulb" + k, bulb, new Vector3(x, 6.25f - sag, 0.1f), Vector3.one * (k == 2 || k == 7 ? 0.34f : 0.24f), Vector3.zero);
        }
        StartPart(board, PrimitiveType.Cube, "BulbWire", ink, new Vector3(0f, 6.32f, 0.12f), new Vector3(7.6f, 0.03f, 0.03f), Vector3.zero);
        Gear(board, "TopGearA", brass, steel, new Vector3(-2.2f, 7.6f, 0.45f), new Vector3(0f, 0f, 0f), 1.15f, 9, 0.26f, 18f);
        Gear(board, "TopGearB", steel, rust, new Vector3(-0.35f, 7.95f, 0.5f), new Vector3(0f, 0f, 12f), 0.75f, 7, 0.24f, -23.1f);
        Gear(board, "TopGearC", rustDark, brass, new Vector3(1.4f, 7.5f, 0.45f), new Vector3(0f, 0f, 0f), 1.05f, 9, 0.26f, 18f);
        Gear(board, "TopGearD", brass, steel, new Vector3(3.05f, 7.9f, 0.5f), new Vector3(0f, 0f, 5f), 0.6f, 6, 0.22f, -27f);
        // a pressure gauge whose needle cannot make up its mind
        StartPart(board, PrimitiveType.Cylinder, "GaugeRim", brass, new Vector3(-4.3f, 5.2f, 0.12f), new Vector3(1f, 0.06f, 1f), new Vector3(90f, 0f, 0f));
        StartPart(board, PrimitiveType.Cylinder, "GaugeFace", canvas, new Vector3(-4.3f, 5.2f, 0.08f), new Vector3(0.84f, 0.05f, 0.84f), new Vector3(90f, 0f, 0f));
        partsStatic = false;
        Transform needle = new GameObject("GaugeNeedle").transform;
        needle.SetParent(board, false);
        needle.localPosition = new Vector3(-4.3f, 5.2f, 0.02f);
        StartPart(needle, PrimitiveType.Cube, "Needle", ink, new Vector3(0f, 0.16f, 0f), new Vector3(0.04f, 0.36f, 0.02f), Vector3.zero);
        Spin(needle, Vector3.forward, 7f, 9f);
        // a fan in a ring, on the other leg
        Transform fan = new GameObject("Fan").transform;
        fan.SetParent(board, false);
        fan.localPosition = new Vector3(4.35f, 5.3f, 0.1f);
        StartPart(fan, PrimitiveType.Cube, "BladeA", steel, Vector3.zero, new Vector3(1.1f, 0.2f, 0.04f), new Vector3(20f, 0f, 0f));
        StartPart(fan, PrimitiveType.Cube, "BladeB", steel, Vector3.zero, new Vector3(0.2f, 1.1f, 0.04f), new Vector3(0f, 20f, 0f));
        StartPart(fan, PrimitiveType.Sphere, "Boss", brass, Vector3.zero, Vector3.one * 0.22f, Vector3.zero);
        Spin(fan, Vector3.forward, 140f, 0f);
        partsStatic = true;
        StartPart(board, PrimitiveType.Cylinder, "FanRing", rustDark, new Vector3(4.35f, 5.3f, 0.2f), new Vector3(1.4f, 0.1f, 1.4f), new Vector3(90f, 0f, 0f));
        PipeRun(b, "BoardPipe", brass, steel, 0.14f, new Vector3(-9.6f, 3.2f, 8.4f), new Vector3(-7.2f, 3.2f, 6.7f), new Vector3(-7.2f, 7.4f, 6.7f), new Vector3(-4.6f, 7.2f, 6.6f));
        PipeRun(b, "BoardPipeLow", rustDark, brass, 0.2f, new Vector3(-9.2f, 0.7f, 8.6f), new Vector3(-6f, 0.5f, 7.4f), new Vector3(5.6f, 0.5f, 7.5f), new Vector3(6.4f, 2.6f, 7.2f));
        partsStatic = false;

        // the board's faces: one canvas a panel, each with its own buttons
        Material buttonFace = Flat("Bay_ButtonFace", new Color(1f, 0.77f, 0.18f));
        Material buttonRim = rustDark;
        Material buttonQuiet = Flat("Bay_ButtonQuiet", new Color(0.86f, 0.81f, 0.69f));
        const float px = 0.005f;                 // a pixel of a board canvas, in metres
        Vector3 faceAt = new Vector3(0f, 3.4f, 0.17f);
        Text ignore;

        tp.panelTitle = new GameObject("PanelTitle");
        tp.panelTitle.transform.SetParent(board, false);
        RectTransform titleCanvas = BoardCanvas(tp.panelTitle.transform, "Canvas", 1200f, 760f, px, faceAt);
        Text name = Words("Name", titleCanvas, font, 0f, 90f, 1200f, 240f, 210, TextAnchor.MiddleCenter, Cream);
        name.text = "EDENWARD";
        Text under = Words("Under", titleCanvas, body, 0f, 330f, 1200f, 50f, 34, TextAnchor.MiddleCenter, Mute);
        under.text = "A garden that was left running";
        tp.versionText = Words("Version", titleCanvas, body, 0f, 700f, 1180f, 40f, 24, TextAnchor.MiddleRight, Mute);
        GameObject go = TitleButtonPart(tp.panelTitle.transform, font, "Continue", new Vector3(0f, 2.35f, 0.12f), new Vector2(2.4f, 0.7f), "CONTINUE", 92, buttonFace, buttonRim, out ignore);
        TitleAdd(tp, go, EwTitle.PressContinue, "Continue");

        tp.panelSlots = new GameObject("PanelSlots");
        tp.panelSlots.transform.SetParent(board, false);
        RectTransform slotCanvas = BoardCanvas(tp.panelSlots.transform, "Canvas", 1200f, 760f, px, faceAt);
        Words("Head", slotCanvas, font, 40f, 16f, 800f, 60f, 46, TextAnchor.MiddleLeft, Cream).text = "CHOOSE A SAVE";
        Sprite white = UiSprite("EwUi_white");
        for (int s = 0; s < 3; s++)
        {
            float top = 100f + s * 190f;
            Box("SlotBack" + s, slotCanvas, white, 40f, top, 720f, 170f, Ink2);
            tp.slotCrests[s] = Box("Crest" + s, slotCanvas, white, 56f, top + 21f, 128f, 128f, Color.white);
            tp.slotTitles[s] = Words("Title" + s, slotCanvas, font, 204f, top + 22f, 540f, 60f, 40, TextAnchor.MiddleLeft, Cream);
            tp.slotLines[s] = Words("Line" + s, slotCanvas, body, 204f, top + 92f, 540f, 44f, 26, TextAnchor.MiddleLeft, Mute);
            // the canvas is 760 pixels of 5 mm about the face's middle: the button sits beside its row
            float y = faceAt.y + (380f - (top + 85f)) * px;
            GameObject slotButton = TitleButtonPart(tp.panelSlots.transform, font, "Slot" + s, new Vector3(2.05f, y, 0.12f), new Vector2(2.0f, 0.62f), "PLAY", 44, buttonFace, buttonRim, out tp.slotActions[s]);
            TitleAdd(tp, slotButton, EwTitle.PressSlot + s, "Choose this save");
        }
        go = TitleButtonPart(tp.panelSlots.transform, font, "Back", new Vector3(-2.4f, 1.62f, 0.12f), new Vector2(1.1f, 0.4f), "BACK", 58, buttonQuiet, buttonRim, out ignore);
        TitleAdd(tp, go, EwTitle.PressBackToTitle, "Back to the title");

        tp.panelConfirm = new GameObject("PanelConfirm");
        tp.panelConfirm.transform.SetParent(board, false);
        RectTransform confirmCanvas = BoardCanvas(tp.panelConfirm.transform, "Canvas", 1200f, 760f, px, faceAt);
        tp.confirmText = Words("Words", confirmCanvas, font, 0f, 150f, 1200f, 220f, 62, TextAnchor.MiddleCenter, Cream);
        go = TitleButtonPart(tp.panelConfirm.transform, font, "Enter", new Vector3(-1.1f, 2.5f, 0.12f), new Vector2(1.9f, 0.66f), "ENTER THE WORLD", 46, buttonFace, buttonRim, out ignore);
        TitleAdd(tp, go, EwTitle.PressEnter, "Enter the world");
        go = TitleButtonPart(tp.panelConfirm.transform, font, "Back", new Vector3(1.35f, 2.5f, 0.12f), new Vector2(1.1f, 0.5f), "BACK", 58, buttonQuiet, buttonRim, out ignore);
        TitleAdd(tp, go, EwTitle.PressBackToSlots, "Back to the saves");

        // one line under every panel
        RectTransform statusCanvas = BoardCanvas(board, "Status", 1400f, 60f, px, new Vector3(0f, 1.05f, 0.21f));
        tp.statusText = Words("Words", statusCanvas, body, 0f, 0f, 1400f, 60f, 30, TextAnchor.MiddleCenter, InkDeep);

        // where a joiner stands: on the print pad, facing the board
        GameObject spot = new GameObject("TitleSpawn");
        spot.transform.SetParent(b, false);
        spot.transform.localPosition = new Vector3(0f, 0.08f, -5f);
        tp.titleSpot = spot.transform;

        // ---- the creation screen, to the east: three kiosk cards under an awning ----
        Transform kiosk = new GameObject("CreationScreen").transform;
        kiosk.SetParent(b, false);
        kiosk.localPosition = new Vector3(15.5f, 0f, -4f);
        kiosk.localRotation = Quaternion.Euler(0f, 90f, 0f);          // read from the west
        partsStatic = true;
        StartPart(kiosk, PrimitiveType.Cube, "Back", ink, new Vector3(0f, 2.7f, 0.3f), new Vector3(8.6f, 4.4f, 0.2f), new Vector3(0f, 0f, -0.5f));
        StartPart(kiosk, PrimitiveType.Cube, "SideA", wood, new Vector3(-4.5f, 2.6f, 0.2f), new Vector3(0.5f, 5.4f, 0.6f), new Vector3(0f, 0f, 2f));
        StartPart(kiosk, PrimitiveType.Cube, "SideB", rust, new Vector3(4.5f, 2.5f, 0.2f), new Vector3(0.5f, 5.2f, 0.6f), new Vector3(0f, 0f, -3f));
        StartPart(kiosk, PrimitiveType.Cube, "Awning", canvas, new Vector3(0f, 5.4f, -1.1f), new Vector3(9.6f, 0.08f, 3.2f), new Vector3(-14f, 0f, 1.5f));
        StartPart(kiosk, PrimitiveType.Cube, "AwningStripe", indigo, new Vector3(0f, 5.1f, -2.55f), new Vector3(9.6f, 0.5f, 0.06f), new Vector3(-14f, 0f, 1.5f));
        StartPart(kiosk, PrimitiveType.Cylinder, "AwningPoleA", wood, new Vector3(-4.4f, 2.5f, -2.5f), new Vector3(0.14f, 2.5f, 0.14f), new Vector3(0f, 0f, 3f));
        StartPart(kiosk, PrimitiveType.Cylinder, "AwningPoleB", steel, new Vector3(4.4f, 2.45f, -2.5f), new Vector3(0.14f, 2.45f, 0.14f), new Vector3(0f, 0f, -4f));
        Gear(kiosk, "KioskGear", brass, steel, new Vector3(4.55f, 5.6f, 0.1f), Vector3.zero, 0.8f, 7, 0.24f, -30f);
        for (int k = 0; k < 5; k++)
            StartPart(kiosk, PrimitiveType.Sphere, "Bulb" + k, bulb, new Vector3(-3.4f + k * 1.7f, 5.05f, -0.2f), Vector3.one * (k == 3 ? 0.32f : 0.22f), Vector3.zero);
        partsStatic = false;

        tp.panelCreate = new GameObject("PanelCreate");
        tp.panelCreate.transform.SetParent(kiosk, false);
        Vector3 createAt = new Vector3(0f, 2.7f, 0.17f);
        RectTransform createCanvas = BoardCanvas(tp.panelCreate.transform, "Canvas", 1640f, 840f, px, createAt);
        tp.createStep = Words("Step", createCanvas, font, 40f, 14f, 900f, 60f, 48, TextAnchor.MiddleLeft, Cream);
        tp.createChoice = Words("Choice", createCanvas, body, 40f, 78f, 1560f, 44f, 30, TextAnchor.MiddleLeft, ChargeGold);
        for (int c = 0; c < 3; c++)
        {
            // a card is a plate with its own canvas, so the whole card can be put away with one switch
            float x = -2.7f + c * 2.7f;
            GameObject card = new GameObject("Card" + c);
            card.transform.SetParent(tp.panelCreate.transform, false);
            card.transform.localPosition = new Vector3(x, 2.55f, 0.12f);
            BoxCollider box = card.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, 0f, -0.05f);
            box.size = new Vector3(2.5f, 2.9f, 0.3f);
            StartPart(card.transform, PrimitiveType.Cube, "Plate", c == 1 ? rustDark : (c == 0 ? steel : wood), Vector3.zero, new Vector3(2.5f, 2.9f, 0.1f), new Vector3(0f, 0f, c == 0 ? 0.8f : (c == 1 ? -0.6f : 1.1f)));
            RectTransform cardCanvas = BoardCanvas(card.transform, "Canvas", 480f, 560f, px, new Vector3(0f, 0f, -0.06f));
            tp.cardCrests[c] = Box("Crest", cardCanvas, white, 180f, 16f, 120f, 120f, Color.white);
            tp.cardTitles[c] = Words("Title", cardCanvas, font, 0f, 146f, 480f, 56f, 40, TextAnchor.MiddleCenter, Cream);
            tp.cardWords[c] = Wrapped("Words", cardCanvas, body, 24f, 214f, 432f, 330f, 24, TextAnchor.UpperLeft, Cream);
            tp.cards[c] = card;
            TitleAdd(tp, card, EwTitle.PressCard + c, "Choose");
        }
        tp.gateButton = TitleButtonPart(tp.panelCreate.transform, font, "Gate", new Vector3(-0.9f, 0.82f, 0.12f), new Vector2(3.6f, 0.56f), "TAKE THE GATE TO THE BATTLEFIELD", 44, buttonFace, buttonRim, out tp.gateText);
        TitleAdd(tp, tp.gateButton, EwTitle.PressGate, "Create this character");
        tp.skipButton = TitleButtonPart(tp.panelCreate.transform, font, "Skip", new Vector3(2.6f, 0.82f, 0.12f), new Vector2(2.6f, 0.5f), "SKIP TO THE LANDING", 44, buttonQuiet, buttonRim, out ignore);
        TitleAdd(tp, tp.skipButton, EwTitle.PressSkip, "Create this character and skip the battlefield");
        go = TitleButtonPart(tp.panelCreate.transform, font, "Back", new Vector3(3.55f, 4.5f, 0.12f), new Vector2(1.0f, 0.38f), "BACK", 58, buttonQuiet, buttonRim, out ignore);
        TitleAdd(tp, go, EwTitle.PressCreateBack, "Back");

        GameObject createSpot = new GameObject("CreationSpot");
        createSpot.transform.SetParent(b, false);
        createSpot.transform.localPosition = new Vector3(7.5f, 0.08f, -4f);
        createSpot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        tp.creationSpot = createSpot.transform;

        // ---- the rest of the yard: a crane, a workbench, scrap, and signs in a hurried hand ----
        partsStatic = true;
        Transform crane = new GameObject("Crane").transform;
        crane.SetParent(b, false);
        crane.localPosition = new Vector3(-16f, 0f, -9f);
        StartPart(crane, PrimitiveType.Cube, "Mast", rust, new Vector3(0f, 5f, 0f), new Vector3(0.8f, 10f, 0.8f), new Vector3(0f, 20f, 3f));
        StartPart(crane, PrimitiveType.Cube, "Jib", steel, new Vector3(3.4f, 9.6f, 1.2f), new Vector3(9f, 0.5f, 0.5f), new Vector3(0f, -20f, 8f));
        StartPart(crane, PrimitiveType.Cube, "Counter", stone, new Vector3(-1.7f, 9.1f, -0.6f), new Vector3(1.6f, 1.4f, 1.4f), new Vector3(0f, 20f, 8f));
        StartPart(crane, PrimitiveType.Cube, "Cable", ink, new Vector3(7.1f, 7.6f, 2.55f), new Vector3(0.05f, 5.2f, 0.05f), Vector3.zero);
        StartPart(crane, PrimitiveType.Cube, "Load", wood, new Vector3(7.1f, 4.6f, 2.55f), new Vector3(1.5f, 1.2f, 1.5f), new Vector3(4f, 30f, -6f));
        StartPart(crane, PrimitiveType.Cube, "LoadBand", hazard, new Vector3(7.1f, 4.6f, 2.55f), new Vector3(1.56f, 0.2f, 1.56f), new Vector3(4f, 30f, -6f));
        Gear(crane, "CraneGear", rustDark, brass, new Vector3(0.1f, 2.4f, -0.6f), new Vector3(0f, 20f, 0f), 1.1f, 8, 0.3f, 9f);
        partsStatic = true;
        Transform bench = new GameObject("Workbench").transform;
        bench.SetParent(b, false);
        bench.localPosition = new Vector3(-10f, 0f, -15f);
        bench.localRotation = Quaternion.Euler(0f, 35f, 0f);
        StartPart(bench, PrimitiveType.Cube, "Top", wood, new Vector3(0f, 1f, 0f), new Vector3(4.4f, 0.16f, 1.6f), new Vector3(0f, 0f, 1.5f));
        StartPart(bench, PrimitiveType.Cube, "LegA", wood, new Vector3(-1.9f, 0.5f, 0f), new Vector3(0.2f, 1f, 1.4f), new Vector3(0f, 0f, 4f));
        StartPart(bench, PrimitiveType.Cylinder, "LegB", rustDark, new Vector3(1.9f, 0.5f, 0f), new Vector3(0.6f, 0.5f, 0.6f), Vector3.zero);
        StartPart(bench, PrimitiveType.Cube, "Vice", steel, new Vector3(-1.4f, 1.28f, 0.3f), new Vector3(0.5f, 0.4f, 0.4f), Vector3.zero);
        StartPart(bench, PrimitiveType.Cylinder, "Canister", glass, new Vector3(0.6f, 1.5f, -0.2f), new Vector3(0.36f, 0.42f, 0.36f), Vector3.zero);
        StartPart(bench, PrimitiveType.Cylinder, "CanisterCap", brass, new Vector3(0.6f, 1.95f, -0.2f), new Vector3(0.42f, 0.05f, 0.42f), Vector3.zero);
        StartPart(bench, PrimitiveType.Cube, "Blueprint", canvas, new Vector3(-0.3f, 1.09f, 0f), new Vector3(1.3f, 0.02f, 0.9f), new Vector3(0f, 12f, 1.5f));
        StartPart(bench, PrimitiveType.Cube, "Wrench", steel, new Vector3(1.4f, 1.11f, 0.3f), new Vector3(0.9f, 0.06f, 0.16f), new Vector3(0f, -30f, 1.5f));
        Gear(bench, "SpareGear", brass, steel, new Vector3(2.9f, 0.62f, 0.5f), new Vector3(0f, 0f, 0f), 0.6f, 6, 0.2f, 0f);
        partsStatic = true;
        // scrap heaps
        Vector3[] heaps = { new Vector3(14f, 0f, -16f), new Vector3(-18f, 0f, 4f), new Vector3(8f, 0f, 18f), new Vector3(19f, 0f, 3f) };
        for (int hI = 0; hI < heaps.Length; hI++)
        {
            for (int k = 0; k < 9; k++)
            {
                PrimitiveType kind = k % 4 == 0 ? PrimitiveType.Cylinder : PrimitiveType.Cube;
                Vector3 at = heaps[hI] + new Vector3((float)random.NextDouble() * 3.4f - 1.7f, 0.25f + (float)random.NextDouble() * (k < 4 ? 0.3f : 1.3f), (float)random.NextDouble() * 3.4f - 1.7f);
                Vector3 size = new Vector3(0.4f + (float)random.NextDouble() * 1.5f, 0.2f + (float)random.NextDouble() * 0.9f, 0.4f + (float)random.NextDouble() * 1.3f);
                StartPart(b, kind, "Scrap" + hI + "_" + k, patch[random.Next(0, 6)], at, size,
                    new Vector3((float)random.NextDouble() * 50f - 25f, (float)random.NextDouble() * 360f, (float)random.NextDouble() * 50f - 25f));
            }
        }
        // a water tank on stilts in the south-east, with a pipe that leaks into a barrel
        Transform tower = new GameObject("WaterTank").transform;
        tower.SetParent(b, false);
        tower.localPosition = new Vector3(15f, 0f, -17f);
        for (int k = 0; k < 4; k++)
        {
            float lx = k % 2 == 0 ? -1.3f : 1.3f;
            float lz = k < 2 ? -1.3f : 1.3f;
            StartPart(tower, PrimitiveType.Cube, "Stilt" + k, k == 2 ? steel : wood, new Vector3(lx, 3f, lz), new Vector3(0.26f, 6.2f, 0.26f), new Vector3(lz * 2.4f, 0f, -lx * 2.8f));
        }
        StartPart(tower, PrimitiveType.Cylinder, "Tank", bronze, new Vector3(0f, 7.6f, 0f), new Vector3(4.2f, 1.6f, 4.2f), new Vector3(0f, 0f, -3f));
        StartPart(tower, PrimitiveType.Cylinder, "TankLid", rust, new Vector3(-0.1f, 9.3f, 0f), new Vector3(4.6f, 0.1f, 4.6f), new Vector3(6f, 0f, -3f));
        StartPart(tower, PrimitiveType.Cylinder, "TankBand", brass, new Vector3(0f, 7.2f, 0f), new Vector3(4.3f, 0.12f, 4.3f), new Vector3(0f, 0f, -3f));
        PipeRun(tower, "Leak", steel, brass, 0.12f, new Vector3(-1.6f, 6.4f, 0.4f), new Vector3(-3f, 6f, 0.6f), new Vector3(-3f, 1.6f, 0.6f));
        StartPart(tower, PrimitiveType.Cylinder, "Barrel", wood, new Vector3(-3f, 0.6f, 0.6f), new Vector3(1.1f, 0.6f, 1.1f), new Vector3(0f, 0f, 2f));
        StartPart(tower, PrimitiveType.Cylinder, "BarrelWater", glass, new Vector3(-3f, 1.18f, 0.6f), new Vector3(0.9f, 0.02f, 0.9f), Vector3.zero);
        partsStatic = false;
        Transform vane = new GameObject("Vane").transform;
        vane.SetParent(tower, false);
        vane.localPosition = new Vector3(0f, 10.2f, 0f);
        StartPart(vane, PrimitiveType.Cube, "Arrow", brass, Vector3.zero, new Vector3(1.8f, 0.08f, 0.08f), Vector3.zero);
        StartPart(vane, PrimitiveType.Cube, "Tail", indigo, new Vector3(-0.8f, 0.2f, 0f), new Vector3(0.5f, 0.5f, 0.04f), Vector3.zero);
        StartPart(vane, PrimitiveType.Cylinder, "Mast", steel, new Vector3(0f, -0.5f, 0f), new Vector3(0.07f, 0.5f, 0.07f), Vector3.zero);
        Spin(vane, Vector3.up, 26f, 3f);

        // signs
        BaySign(b, font, wood, "PRINTING BAY", new Vector3(-6.5f, 3.3f, -19.5f), 195f, 5f);
        BaySign(b, font, canvas, "PATTERNS IN\nPEOPLE OUT", new Vector3(-8.4f, 2.4f, 6.9f), 150f, -4f);
        BaySign(b, font, wood, "NEW ARRIVALS  >", new Vector3(8.5f, 2.2f, -9.5f), 240f, 3f);

        // two warm lamps, so the yard reads at night as it does by day
        for (int k = 0; k < 2; k++)
        {
            GameObject lampObject = new GameObject("Lamp" + k);
            lampObject.transform.SetParent(b, false);
            lampObject.transform.localPosition = k == 0 ? new Vector3(0f, 6f, 5f) : new Vector3(11f, 5f, -4f);
            Light lamp = lampObject.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.color = new Color(1f, 0.84f, 0.6f);
            lamp.range = 16f;
            lamp.intensity = 1.1f;
            lamp.shadows = LightShadows.None;
        }

        // the darkness that fades the view
        Shader fade = Shader.Find("GUI/Text Shader");
        if (fade != null)
        {
            string path = Folder + "/Title_Blind.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(fade);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = fade;
            m.color = new Color(0f, 0f, 0f, 0f);
            m.renderQueue = 4950;               // after everything, the cinematic's own fade included
            EditorUtility.SetDirty(m);
            tp.blind = Body(PrimitiveType.Sphere, "TitleBlind", root, m);
            tp.blind.transform.localScale = new Vector3(2f, 2f, 2f);
            tp.blind.SetActive(false);
        }
        else Debug.LogWarning("[Edenward] Unity's text shader was not found, so the title area cuts without fades.");

        // one script turns every moving part
        EwProgramAssets.Ensure(typeof(EwSpin));
        tp.spinner = bay.AddUdonSharpComponent<EwSpin>();
        tp.spinner.parts = spinParts.ToArray();
        tp.spinner.axes = spinAxes.ToArray();
        tp.spinner.speeds = spinSpeeds.ToArray();
        tp.spinner.wobbles = spinWobbles.ToArray();
        EditorUtility.SetDirty(tp.spinner);
        return tp;
    }

    /// <summary>A board with words on it, nailed up at an angle.</summary>
    private static void BaySign(Transform under, Font font, Material board, string words, Vector3 at, float yaw, float lean)
    {
        GameObject go = new GameObject("Sign_" + words.Substring(0, Mathf.Min(8, words.Length)).Replace("\n", " "));
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, lean);
        StartPart(go.transform, PrimitiveType.Cube, "Board", board, new Vector3(0f, 0f, 0.05f), new Vector3(3.4f, 1.3f, 0.08f), Vector3.zero);
        StartPart(go.transform, PrimitiveType.Cube, "Post", board, new Vector3(0.4f, -1.6f, 0.1f), new Vector3(0.16f, 2.6f, 0.12f), new Vector3(0f, 0f, -lean));
        RectTransform canvas = BoardCanvas(go.transform, "Canvas", 680f, 260f, 0.005f, new Vector3(0f, 0f, 0f));
        Text text = Words("Words", canvas, font, 0f, 0f, 680f, 260f, 74, TextAnchor.MiddleCenter, InkDeep);
        text.gameObject.layer = BodyLayer;
        text.text = words;
    }

    // =====================================================================================
    // everything together
    // =====================================================================================

    /// <summary>
    /// Builds the printing bay and the starting battlefield and wires the title area, levels and the
    /// battlefield's own script into the proving ground's managers. Called at the end of the build.
    /// </summary>
    private static void BuildStartAreas(Transform root, Font font, Font body, EwTelegraphs telegraphs, EwCombat combat, EwHud ui, EwInventory inventory, EwTablet tablet, EwEnemies yard)
    {
        EwProgramAssets.Ensure(typeof(EwLevels));
        EwProgramAssets.Ensure(typeof(EwTitle));
        EwProgramAssets.Ensure(typeof(EwTitleButton));
        EwProgramAssets.Ensure(typeof(EwStartZone));
        EwProgramAssets.Ensure(typeof(EwStartGate));
        EwQuests quests = root.GetComponentInChildren<EwQuests>(true);
        EwCharacters characters = root.GetComponentInChildren<EwCharacters>(true);

        // ---- the battlefield ----
        GameObject zone = new GameObject("StartingBattlefield");
        zone.transform.SetParent(root, false);
        zone.transform.localPosition = new Vector3(StartX, 0f, StartZ);
        BuildStartGround(zone.transform);
        BuildRelic(zone.transform);
        BuildArtillery(zone.transform);
        GameObject[] places = new GameObject[EwQuestTable.PLACES];
        List<Transform> outlawStops = new List<Transform>();
        List<Transform> ashcloakStops = new List<Transform>();
        GameObject outlawGate;
        GameObject ashcloakGate;
        BuildStartSide(zone.transform, font, -1f, false, places, outlawStops, out outlawGate);
        BuildStartSide(zone.transform, font, 1f, true, places, ashcloakStops, out ashcloakGate);
        partsStatic = false;
        List<EwDummy> views = new List<EwDummy>();
        EwEnemies outlawEnemies = BuildStartEnemies(zone.transform, font, telegraphs, -1f, false, views);
        EwEnemies ashcloakEnemies = BuildStartEnemies(zone.transform, font, telegraphs, 1f, true, views);
        BuildStartTargets(zone.transform, font, -1f, false, views);
        BuildStartTargets(zone.transform, font, 1f, true, views);

        // ---- the bay ----
        TitleParts tp = BuildPrintingBay(root, font, body);

        // ---- levels ----
        GameObject holder = new GameObject("Start");
        holder.transform.SetParent(root, false);
        EwLevels levels = holder.AddUdonSharpComponent<EwLevels>();
        levels.combat = combat;
        levels.inventory = inventory;
        levels.tablet = tablet;
        levels.characters = characters;
        // the level-up stinger, heard by the player alone: Tools/fx/make_levelup.py writes the clip
        AudioSource stinger = holder.AddComponent<AudioSource>();
        stinger.playOnAwake = false;
        stinger.spatialBlend = 0f;
        stinger.volume = 0.7f;
        levels.stinger = stinger;
        levels.levelUpClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Edenward/Audio/Ui/EwUi_levelup.wav");
        if (levels.levelUpClip == null) Debug.LogWarning("[Edenward] Assets/Edenward/Audio/Ui/EwUi_levelup.wav was not found, so a level has no sound. Pull the repository again.");
        EditorUtility.SetDirty(levels);
        if (tablet != null)
        {
            tablet.levels = levels;
            EditorUtility.SetDirty(tablet);
        }

        // ---- the battlefield's script ----
        GameObject centre = new GameObject("Centre");
        centre.transform.SetParent(zone.transform, false);
        EwStartZone start = holder.AddUdonSharpComponent<EwStartZone>();
        start.characters = characters;
        start.combat = combat;
        start.quests = quests;
        start.levels = levels;
        start.inventory = inventory;
        start.centre = centre.transform;
        start.outlawStops = outlawStops.ToArray();
        start.ashcloakStops = ashcloakStops.ToArray();
        start.halfWide = StartHalfWide;
        start.halfDeep = StartHalfDeep;
        start.ridgeWall = StartRidgeWall;

        // ---- the title area's script ----
        // the proving ground stands in for the Landing: a finished character arrives where the field begins
        GameObject landing = new GameObject("LandingSpot");
        landing.transform.SetParent(root, false);
        landing.transform.localPosition = new Vector3(0f, Height(0f, -2f) + 0.1f, -2f);
        EwTitle title = holder.AddUdonSharpComponent<EwTitle>();
        title.characters = characters;
        title.combat = combat;
        title.ui = ui;
        title.tablet = tablet;
        title.levels = levels;
        title.inventory = inventory;
        title.start = start;
        title.cine = Object.FindObjectOfType<EwCinePlayer>();
        title.titleSpot = tp.titleSpot;
        title.creationSpot = tp.creationSpot;
        title.landingSpot = landing.transform;
        title.blind = tp.blind;
        title.panelTitle = tp.panelTitle;
        title.panelSlots = tp.panelSlots;
        title.panelConfirm = tp.panelConfirm;
        title.panelCreate = tp.panelCreate;
        title.statusText = tp.statusText;
        title.versionText = tp.versionText;
        title.slotTitles = tp.slotTitles;
        title.slotLines = tp.slotLines;
        title.slotActions = tp.slotActions;
        title.slotCrests = tp.slotCrests;
        title.crests = new Sprite[] { UiSprite("EwUi_crest_outlaws"), UiSprite("EwUi_crest_ashcloak") };
        title.confirmText = tp.confirmText;
        title.createStep = tp.createStep;
        title.createChoice = tp.createChoice;
        title.cards = tp.cards;
        title.cardTitles = tp.cardTitles;
        title.cardWords = tp.cardWords;
        title.cardCrests = tp.cardCrests;
        title.gateButton = tp.gateButton;
        title.skipButton = tp.skipButton;
        title.gateText = tp.gateText;
        EditorUtility.SetDirty(title);
        start.title = title;
        EditorUtility.SetDirty(start);
        for (int i = 0; i < tp.buttons.Count; i++) WireTitleButton(tp.buttons[i], title, tp.buttonValues[i], tp.buttonUse[i], 18f);
        tp.panelSlots.SetActive(false);
        tp.panelConfirm.SetActive(false);
        tp.panelCreate.SetActive(false);

        // the cinematic tells the title area when it starts and ends
        if (title.cine != null)
        {
            UdonBehaviour titleBacking = UdonSharpEditorUtility.GetBackingUdonBehaviour(title);
            List<UdonBehaviour> listeners = new List<UdonBehaviour>();
            if (title.cine.listeners != null)
            {
                for (int i = 0; i < title.cine.listeners.Length; i++)
                {
                    if (title.cine.listeners[i] != null && title.cine.listeners[i] != titleBacking) listeners.Add(title.cine.listeners[i]);
                }
            }
            if (titleBacking != null) listeners.Add(titleBacking);
            title.cine.listeners = listeners.ToArray();
            EditorUtility.SetDirty(title.cine);
        }
        else Debug.LogWarning("[Edenward] The opening cinematic is not in the scene, so creating a character goes straight to the creation screen. Run Edenward > Build opening cinematic prototype, then build the proving ground again.");

        // ---- the gates, and the proving ground's test post that leads in ----
        GameObject[] gates = { outlawGate, ashcloakGate };
        for (int g = 0; g < gates.Length; g++)
        {
            EwStartGate gate = gates[g].AddUdonSharpComponent<EwStartGate>();
            gate.zone = start;
            gate.leadsIn = false;
            gate.useText = "Take the gate to the Landing";
            EditorUtility.SetDirty(gate);
        }
        GameObject test = new GameObject("StartTestPost");
        test.transform.SetParent(root, false);
        test.transform.localPosition = new Vector3(20f, Height(20f, -6f), -6f);
        BoxCollider testBox = test.AddComponent<BoxCollider>();
        testBox.center = new Vector3(0f, 0.7f, 0f);
        testBox.size = new Vector3(0.9f, 1.4f, 0.5f);
        GameObject testBody = Body(PrimitiveType.Cube, "Post", test.transform, Flat("Station_Post", new Color(0.2f, 0.2f, 0.24f)));
        testBody.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        testBody.transform.localScale = new Vector3(0.8f, 1.3f, 0.4f);
        GameObject testCap = Body(PrimitiveType.Cube, "Cap", test.transform, Unlit("Start_GateField", new Color(0.62f, 0.45f, 0.95f)));
        testCap.transform.localPosition = new Vector3(0f, 1.32f, 0f);
        testCap.transform.localScale = new Vector3(0.84f, 0.04f, 0.44f);
        Sign(test.transform, font, "STARTING BATTLEFIELD\nTEST VISIT", 1.85f, true);
        EwStartGate testGate = test.AddUdonSharpComponent<EwStartGate>();
        testGate.zone = start;
        testGate.leadsIn = true;
        testGate.useText = "Visit the starting battlefield";
        EditorUtility.SetDirty(testGate);

        // ---- the people of the battlefield talk to the quests ----
        if (quests != null)
        {
            GameObject[] all = quests.placeObjects;
            if (all == null || all.Length != EwQuestTable.PLACES) all = new GameObject[EwQuestTable.PLACES];
            for (int p = 0; p < places.Length; p++)
            {
                if (places[p] == null) continue;
                all[p] = places[p];
                EwQuestPost post = places[p].AddUdonSharpComponent<EwQuestPost>();
                post.quests = quests;
                post.place = p;
                post.useText = "Talk to " + EwQuestTable.PlaceName()[p];
                EditorUtility.SetDirty(post);
            }
            quests.placeObjects = all;
            quests.levels = levels;
            EditorUtility.SetDirty(quests);
        }
        if (characters != null)
        {
            characters.levels = levels;
            characters.title = title;
            EditorUtility.SetDirty(characters);
        }

        // ---- the managers: the battlefield's two join the others, and every manager gives experience ----
        EwEnemies[] startNets = { outlawEnemies, ashcloakEnemies };
        List<EwEnemies> nets = new List<EwEnemies>();
        if (combat.raids != null) nets.AddRange(combat.raids);
        for (int i = 0; i < startNets.Length; i++)
        {
            startNets[i].combat = combat;
            startNets[i].inventory = inventory;
            startNets[i].quests = quests;
            nets.Add(startNets[i]);
        }
        combat.raids = nets.ToArray();
        if (yard != null)
        {
            yard.levels = levels;
            EditorUtility.SetDirty(yard);
        }
        for (int i = 0; i < combat.raids.Length; i++)
        {
            if (combat.raids[i] == null) continue;
            combat.raids[i].levels = levels;
            EditorUtility.SetDirty(combat.raids[i]);
        }
        // everything that can be hit
        List<EwDummy> targets = new List<EwDummy>();
        if (combat.dummies != null) targets.AddRange(combat.dummies);
        targets.AddRange(views);
        combat.dummies = targets.ToArray();
        // a downed Arrival is reprinted at the nearest stop of the battlefield
        List<Transform> reprints = new List<Transform>();
        if (combat.reprintPoints != null) reprints.AddRange(combat.reprintPoints);
        reprints.AddRange(outlawStops);
        reprints.AddRange(ashcloakStops);
        combat.reprintPoints = reprints.ToArray();
        EditorUtility.SetDirty(combat);

        // ---- the world's spawn is the title area ----
        VRC.SDKBase.VRC_SceneDescriptor descriptor = Object.FindObjectOfType<VRC.SDKBase.VRC_SceneDescriptor>();
        if (descriptor != null)
        {
            Undo.RecordObject(descriptor, "Spawn at the title area");
            descriptor.spawns = new Transform[] { tp.titleSpot };
            EditorUtility.SetDirty(descriptor);
            Debug.Log("[Edenward] The world's spawn is now PrintingBay/TitleSpawn, the title area.");
        }
        else Debug.LogWarning("[Edenward] No VRC Scene Descriptor was found. The title area moves a joiner to itself, but set the descriptor's spawn to PrintingBay/TitleSpawn when there is one.");
    }
}
