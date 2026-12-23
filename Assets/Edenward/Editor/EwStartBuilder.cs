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
/// north end and the creation screen to the east. It is in the Driftborn's hand: mismatched plates,
/// crooked stacks, exposed gears that turn, pipes that go the long way round, one fuel pod strapped
/// on where no fuel pod should be. Its models are the kits BayYard and Bay (Tools/art/make_bay.py).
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

    private static void Spin(Transform part, Vector3 axis, float speed, float wobble)
    {
        spinParts.Add(part);
        spinAxes.Add(axis);
        spinSpeeds.Add(speed);
        spinWobbles.Add(wobble);
    }

    /// <summary>A gear that faces along its own forward and turns about it. The kit has one for each count of teeth from 6 to 10, 1 m in radius; meshed gears are given opposite speeds.</summary>
    private static Transform Gear(Transform under, string name, Vector3 at, Vector3 turn, float radius, int teeth, float thick, float speed)
    {
        bool was = partsStatic;
        partsStatic = false;
        GameObject gear = Put(under, "Bay", "Gear" + teeth, name, at, turn, new Vector3(radius, radius, thick / 0.3f));
        partsStatic = was;
        Spin(gear.transform, Vector3.forward, speed, radius > 1.2f ? 0.6f : 0f);
        return gear.transform;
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
    private static GameObject TitleButtonPart(Transform under, Font font, string name, Vector3 at, Vector2 size, string words, int fontSize, bool quiet, out Text label)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0f, -0.06f);
        box.size = new Vector3(size.x, size.y, 0.3f);
        bool was = partsStatic;
        partsStatic = false;
        // the models are 2 by 0.6 m, and 1.1 by 0.42 m for the quiet one
        if (quiet) Put(go.transform, "Bay", "ButtonQuiet", "Face", Vector3.zero, Vector3.zero, new Vector3(size.x / 1.1f, size.y / 0.42f, 1f));
        else Put(go.transform, "Bay", "ButtonGold", "Face", Vector3.zero, Vector3.zero, new Vector3(size.x / 2f, size.y / 0.6f, 1f));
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
        List<Vector2> uv = new List<Vector2>(nx * nz * 6);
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
                    // the painting lies flat over the hills and repeats every 12 m; a cliff takes it from the side, or it would smear
                    bool cliff = normal.y < 0.8f;
                    uv.Add(GroundUv(p, cliff));
                    uv.Add(GroundUv(q, cliff));
                    uv.Add(GroundUv(r, cliff));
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
        mesh.SetUVs(0, uv);
        mesh.SetColors(Whites(vertices.Count));
        mesh.subMeshCount = Kinds;
        for (int k = 0; k < Kinds; k++) mesh.SetTriangles(triangles[k], k);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        string path = Folder + "/StartField.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        // section 5's two sides at first sight: cold blue-grey slate to the west, dark low-saturation rust to the
        // east. Red and orange stay off the ground, where they mean an enemy's telegraph (section 6).
        Material[] materials = { Ground("OutlawGround"), Ground("OutlawPath"), Ground("OutlawRock"), Ground("AshGround"), Ground("AshPath"), Ground("AshRock"), Ground("Scorch") };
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

    private static Vector2 GroundUv(Vector3 p, bool cliff)
    {
        const float repeat = 12f;
        return cliff ? new Vector2((p.x + p.z) / repeat, p.y / repeat) : new Vector2(p.x / repeat, p.z / repeat);
    }

    /// <summary>The painted shaders multiply by the vertex colour, so a mesh made here is given white.</summary>
    private static List<Color> Whites(int count)
    {
        List<Color> white = new List<Color>(count);
        for (int i = 0; i < count; i++) white.Add(Color.white);
        return white;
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

    /// <summary>One of a side's own pieces, from its kit: Outlaw or Ashcloak. Both kits have the same list.</summary>
    private static GameObject Camp(Transform under, bool ashcloak, string piece, string name, Vector3 at, float yaw, float size)
    {
        return Put(under, ashcloak ? "Ashcloak" : "Outlaw", piece, name, at, yaw, size);
    }

    /// <summary>A banner: the first thing that says whose side this is. The model is 6 m tall.</summary>
    private static void StartBanner(Transform under, string name, Vector3 at, float yaw, float tall, bool ashcloak)
    {
        Camp(under, ashcloak, "Banner", name, at, yaw, tall / 6f);
    }

    /// <summary>Someone to talk to, with a name over them. who is a model in Art/People.</summary>
    private static GameObject StartPerson(Transform under, Font font, string name, string title, Vector3 at, float yaw, string who)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.95f, 0f);
        box.size = new Vector3(0.9f, 1.9f, 0.9f);
        PersonBody(go.transform, who);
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
        bool A = ashcloak;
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
            ReprintPad(stop.transform, -0.08f);
            stops.Add(stop.transform);
        }

        // ---- stop 1, the Arrival Crater: scorched ground, the wreck of the drop, one banner on the lip ----
        Camp(s, A, "WreckHull", "Wreck_Hull", StartAt(sign, StopA[0] + 6f, StopV[0] + 3f), 30f * face, 1f);
        Camp(s, A, "WreckDoor", "Wreck_Door", StartAt(sign, StopA[0] - 5f, StopV[0] + 6f), -40f * face, 1f);
        Camp(s, A, "WreckStrut", "Wreck_Strut", StartAt(sign, StopA[0] + 2f, StopV[0] - 7f), 20f * face, 1f);
        StartBanner(s, "Banner_Crater", StartAt(sign, StopA[0] + 12f, StopV[0] + 19f), 20f * face, 5.5f, A);
        Camp(s, A, "Crates", "Crates_Crater", StartAt(sign, StopA[0] - 9f, StopV[0] - 4f), 25f * face, 1f);

        // ---- stop 2, the Rally Camp: tents in a ring, a table, banners, a watch post ----
        float ra = StopA[1];
        float rv = StopV[1];
        Camp(s, A, "TentB", "Tent_Rally1", StartAt(sign, ra + 9f, rv + 6f), 20f * face, 1.5f);
        Camp(s, A, "Tent", "Tent_Rally2", StartAt(sign, ra + 11f, rv - 6f), -25f * face, 1.3f);
        Camp(s, A, "TentB", "Tent_Rally3", StartAt(sign, ra - 2f, rv + 13f), 80f * face, 1.7f);
        Camp(s, A, "Tent", "Tent_Rally4", StartAt(sign, ra - 12f, rv + 3f), 140f * face, 1.2f);
        StartBanner(s, "Banner_Rally1", StartAt(sign, ra - 8f, rv - 10f), 10f * face, 7f, A);
        StartBanner(s, "Banner_Rally2", StartAt(sign, ra + 6f, rv - 12f), -15f * face, 6f, A);
        StartBanner(s, "Banner_Rally3", StartAt(sign, ra + 2f, rv + 17f), 170f * face, 6.5f, A);
        Camp(s, A, "Barricade", "Barricade_Rally1", StartAt(sign, ra - 14f, rv - 8f), 60f * face, 1f);
        Camp(s, A, "Barricade", "Barricade_Rally2", StartAt(sign, ra - 10f, rv - 14f), 30f * face, 1f);
        Camp(s, A, "Crates", "Crates_Rally1", StartAt(sign, ra + 3f, rv + 7f), 12f * face, 1f);
        Camp(s, A, "Crates", "Crates_Rally2", StartAt(sign, ra - 6f, rv + 8f), 100f * face, 1f);
        Camp(s, A, "Table", "Rally_Table", StartAt(sign, ra - 1f, rv + 1f), 15f * face, 1f);
        Camp(s, A, "Watch", "Watch_Post", StartAt(sign, ra + 14f, rv + 14f), 0f, 1f);

        // ---- stop 3, the Training Ground: a firing line and a rack ----
        float ta = StopA[2];
        float tv = StopV[2];
        Camp(s, A, "Barricade", "Line_Training1", StartAt(sign, ta - 4f, tv - 4f), 90f * face, 1f);
        Camp(s, A, "Barricade", "Line_Training2", StartAt(sign, ta - 4f, tv + 3f), 90f * face, 1f);
        StartBanner(s, "Banner_Training", StartAt(sign, ta + 6f, tv - 12f), 0f, 5.5f, A);
        Camp(s, A, "Tent", "Tent_Training", StartAt(sign, ta + 10f, tv + 9f), 60f * face, 1.3f);
        Camp(s, A, "Crates", "Crates_Training", StartAt(sign, ta + 4f, tv + 11f), 40f * face, 1f);
        Camp(s, A, "Rack", "Rack", StartAt(sign, ta + 2f, tv - 9f), 0f, 1f);

        // ---- stop 4, the Shattered Front: what the blast left ----
        float fa = StopA[3];
        float fv = StopV[3];
        Camp(s, A, "Barricade", "Front_Barricade1", StartAt(sign, fa - 12f, fv - 14f), 20f * face, 1f);
        Camp(s, A, "Barricade", "Front_Barricade2", StartAt(sign, fa + 4f, fv - 18f), -12f * face, 1f);
        Camp(s, A, "Barricade", "Front_Barricade3", StartAt(sign, fa + 16f, fv - 12f), -40f * face, 1f);
        Camp(s, A, "FallenTower", "Front_FallenTower", StartAt(sign, fa - 14.5f, fv + 6f), 35f * face, 1f);
        Camp(s, A, "TornTent", "Front_TornTent", StartAt(sign, fa + 13f, fv + 2.5f), 60f * face, 1.1f);
        Put(s, "OldEden", "Scorch", "Front_Scorch", StartAt(sign, fa, fv) + new Vector3(0f, 0.04f, 0f), 0f, 1f);
        StartBanner(s, "Front_Banner", StartAt(sign, fa - 4f, fv - 8f), 30f * face, 5f, A);
        Camp(s, A, "Crates", "Front_Crates", StartAt(sign, fa + 8f, fv - 9f), 70f * face, 1f);

        // ---- stop 5, the Warden Fight: a banner and a barricade where the path meets the machine's ground, and
        // the ruins that ring it. The map draws the ground toward the ridge from the stop, inside a hazard ring ----
        float ba = StopA[4];
        float bv = StopV[4];
        Camp(s, A, "Barricade", "Fight_Barricade1", StartAt(sign, ba + 4f, bv - 12f), 30f * face, 1f);
        Camp(s, A, "Barricade", "Fight_Barricade2", StartAt(sign, ba + 9f, bv + 6f), 80f * face, 1f);
        StartBanner(s, "Fight_Banner", StartAt(sign, ba + 8f, bv - 4f), 0f, 6f, A);
        StartRuin(s, "Fight_Ruin1", StartAt(sign, ArenaA - 4f, ArenaV + ArenaFlat + 4f), 10f * face, 1.3f, 0);
        StartRuin(s, "Fight_Ruin2", StartAt(sign, ArenaA - ArenaFlat - 2f, ArenaV + 8f), 80f * face, 1.1f, 1);
        StartRuin(s, "Fight_Ruin3", StartAt(sign, ArenaA + 10f, ArenaV - ArenaFlat - 3f), -20f * face, 1.2f, 2);
        StartRuin(s, "Fight_Ruin4", StartAt(sign, ArenaA - 16f, ArenaV - 18f), 50f * face, 1f, 1);

        // ---- stop 6 and the gate to the Landing: a stone arch under two banners, as the map draws it, and the
        // Ashcloak's in a fortified wall. Its lit field is blue for the Outlaws and red for the Ashcloak, as the map paints them ----
        float ga = StopA[5];
        float gv = StopV[5];
        StartBanner(s, "Gate_BannerA", StartAt(sign, ga + 4f, gv + 13f), 0f, 8f, A);
        StartBanner(s, "Gate_BannerB", StartAt(sign, ga + 16f, gv + 13f), 180f, 8f, A);
        Camp(s, A, "Tent", "Tent_Gate", StartAt(sign, ga + 16f, gv - 6f), 30f * face, 1.3f);
        Camp(s, A, "Crates", "Crates_Gate", StartAt(sign, ga - 8f, gv + 2f), 15f * face, 1f);
        gate = new GameObject(who + "Gate");
        gate.transform.SetParent(s, false);
        gate.transform.localPosition = StartAt(sign, ga + 10f, gv + 11f);
        BoxCollider gateBox = gate.AddComponent<BoxCollider>();
        gateBox.center = new Vector3(0f, 2f, 0f);
        gateBox.size = new Vector3(3.6f, 4f, 0.8f);
        Camp(gate.transform, A, "Gate", "Gate", Vector3.zero, 0f, 1f);
        Sign(gate.transform, font, "GATE TO THE LANDING\nONE WAY", 8.6f, false);

        // ---- across the whole side: the ruins the map marks as cover, trees on the slate, works on the badlands ----
        float[] ruinA = { 150f, 196f, 120f, 176f, 134f, 100f, 92f, 86f, 84f, 110f, 70f, 66f };
        float[] ruinV = { -108f, -52f, -40f, 12f, 74f, 66f, -10f, -112f, -64f, 138f, 20f, -150f };
        for (int k = 0; k < ruinA.Length; k++)
        {
            StartRuin(s, "Ruin" + k, StartAt(sign, ruinA[k], ruinV[k]), (k * 47 % 180) * face, 0.9f + (k % 3) * 0.25f, k % 3);
        }
        if (!ashcloak)
        {
            // the slate ridge has trees on it; the map draws none on the badlands
            float[] treeA = { 232f, 214f, 240f, 196f, 222f, 236f, 205f, 186f, 228f, 172f, 140f, 122f, 208f, 190f, 160f, 104f, 138f, 226f, 244f, 118f, 96f, 180f };
            float[] treeV = { -150f, -118f, -92f, -128f, -44f, -8f, 10f, 82f, 44f, 118f, 132f, 66f, 96f, 140f, -150f, -116f, 22f, 132f, 78f, -78f, 28f, -100f };
            for (int k = 0; k < treeA.Length; k++)
            {
                float size = 0.95f + (k * 31 % 7) * 0.09f;
                Put(s, "OldEden", "Tree" + (k * 7 % 3), "Tree" + k, StartAt(sign, treeA[k], treeV[k]), k * 57f, size);
                // a rock or two at the foot of every third tree
                if (k % 3 == 0) Put(s, "OldEden", "Rock" + (k / 3 % 2), "TreeRock" + k, StartAt(sign, treeA[k] - 2.6f, treeV[k] + 1.4f), k * 80f, size);
            }
        }
        else
        {
            // "military works, fortified lines": runs of black wall with a tower, at the camp and behind the front
            float[] wallA = { ra + 22f, StopA[3] + 20f, StopA[4] + 26f };
            float[] wallV = { rv + 4f, StopV[3] + 10f, StopV[4] + 12f };
            for (int k = 0; k < wallA.Length; k++) Camp(s, true, "Works", "Works" + k, StartAt(sign, wallA[k], wallV[k]), (k - 1) * 12f, 1f);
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
            string person;
            if (keys[p].EndsWith("commander")) person = ashcloak ? "MarshalVoss" : "Rook";
            else if (keys[p].EndsWith("drill")) person = ashcloak ? "AshcloakSergeant" : "OutlawDrill";
            else person = ashcloak ? "AshcloakOfficer" : "OutlawWarden";
            places[p] = StartPerson(s, font, "Place_" + keys[p], names[p], at, 0f, person);
        }
    }

    /// <summary>A ruin of Warden stone, which the map marks as cover: an arch, an arch with one leg fallen, or a lone pillar.</summary>
    private static void StartRuin(Transform under, string name, Vector3 at, float yaw, float size, int kind)
    {
        Put(under, "OldEden", "Ruin" + kind, name, at, yaw, size);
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
        const string K = "OldEden";
        partsStatic = true;
        // the machine: rings set into the floor, each a little higher toward the middle, with its core and its beam
        Put(r, K, "RelicBase", "Machine", Vector3.zero, 0f, 1f);
        Put(r, K, "RelicCore", "Core", Vector3.zero, 0f, 1f);
        Put(r, K, "Beam", "Beam", Vector3.zero, 0f, 1f);
        // lines of light out across the crater floor
        for (int k = 0; k < 8; k++)
        {
            float angle = k * 45f + 11f;
            float rad = angle * Mathf.Deg2Rad;
            float far = 34f + (k * 13 % 5) * 3f;
            Vector3 middle = new Vector3(Mathf.Sin(rad) * (22f + far) * 0.5f, 0f, Mathf.Cos(rad) * (22f + far) * 0.5f);
            middle.y = StartHeight(middle.x, RelicV + middle.z) - relic.transform.localPosition.y + 0.12f;
            Put(r, K, "Line", "Line" + k, middle, new Vector3(0f, angle, 0f), new Vector3(1f, 1f, far - 22f));
        }
        // what is left of the curved wall round it: six lengths, two of them fallen
        for (int k = 0; k < 6; k++)
        {
            float angle = k * 60f + 24f;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 at = new Vector3(Mathf.Sin(rad) * 31f, 0f, Mathf.Cos(rad) * 31f);
            at.y = StartHeight(at.x, RelicV + at.z) - relic.transform.localPosition.y;
            bool fallen = k == 2 || k == 5;
            for (int piece = -1; piece <= 1; piece++)
            {
                float turn = angle + piece * 9f;
                float a2 = turn * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Sin(a2) * 31f, at.y - 0.4f, Mathf.Cos(a2) * 31f);
                // no two lengths broke off at the same height
                float tall = 0.85f + (k % 2) * 0.28f - Mathf.Abs(piece) * 0.12f + ((k + piece + 6) % 3) * 0.06f;
                if (fallen) Put(r, K, "RelicFallen", "Wall" + k + "_" + (piece + 1), p + new Vector3(0f, 0.4f, 0f), new Vector3(0f, turn, piece * 4f), Vector3.one);
                else Put(r, K, "RelicWall", "Wall" + k + "_" + (piece + 1), p, new Vector3(-6f + k, turn, piece * 2f), new Vector3(1f, tall, 1f));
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
            GameObject go = EnemyBody(holder.transform, name, kind, 0f, 0f);
            go.transform.localPosition = StartAt(sign, ea[i], ev[i]);
            go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);       // facing down the route, toward whoever climbs it
            // damaged: the models have lost plating, and they list to one side
            Transform body = go.transform.Find("Body");
            if (body != null) body.localRotation = Quaternion.Euler(0f, 0f, kind == F ? 2f : 5f);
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

    /// <summary>The Training Ground's targets: plates of Warden stone on posts. They never fight back.</summary>
    private static void BuildStartTargets(Transform zone, Font font, float sign, bool ashcloak, List<EwDummy> targets)
    {
        for (int k = 0; k < 4; k++)
        {
            GameObject go = new GameObject((ashcloak ? "Ashcloak" : "Outlaw") + " training target " + (k + 1));
            go.transform.SetParent(zone, false);
            go.transform.localPosition = StartAt(sign, StopA[2] - 9f - (k % 2) * 2f, StopV[2] - 6f + k * 4f);
            GameObject body = new GameObject("Body");
            body.transform.SetParent(go.transform, false);
            body.layer = BodyLayer;
            Camp(body.transform, ashcloak, "Target", "Model", Vector3.zero, k % 2 == 0 ? 6f : -8f, 1f);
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
                Camp(g, side == 1, "Gun", "Model", Vector3.zero, 0f, 1f);
                partsStatic = false;
                GameObject muzzle = new GameObject("Muzzle");
                muzzle.transform.SetParent(g, false);
                muzzle.transform.localPosition = new Vector3(0f, 6.2f, 3.8f);
                muzzles[side][k] = muzzle.transform;
                GameObject flash = Put(muzzle.transform, "Shapes", "Burst", "Flash", Vector3.zero, k * 40f, 3.6f);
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
            Put(shell.transform, "Shapes", side == 0 ? "ShellOutlaw" : "ShellAshcloak", "Slug", Vector3.zero, 0f, 1.1f);
            float[] back = { 2.6f, 5.2f, 8.4f, 12.2f, 16.6f };
            for (int t = 0; t < back.Length; t++)
            {
                float size = 1.5f - t * 0.24f;
                Put(shell.transform, "Shapes", "Smoke", "Smoke" + t, new Vector3((t % 2 == 0 ? 0.2f : -0.2f), (t % 3 - 1) * 0.2f, -back[t]), t * 70f, size);
            }
            shell.SetActive(false);
            shells[i] = shell.transform;
            GameObject burst = Put(h, "Shapes", "Burst", "Burst" + (i + 1), Vector3.zero, i * 30f, 1f);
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

        // ---- the floor: a round deck of plates, with a box under it to stand on and walls nobody sees ----
        partsStatic = true;
        Put(b, "BayYard", "Deck", "Deck", Vector3.zero, 0f, 1f).layer = 0;
        GameObject floor = new GameObject("FloorCollider");
        floor.transform.SetParent(b, false);
        floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
        floor.AddComponent<BoxCollider>().size = new Vector3(56f, 1f, 56f);
        StartWall(b, "Wall_N", new Vector3(0f, 10f, 24f), new Vector3(56f, 30f, 1f));
        StartWall(b, "Wall_S", new Vector3(0f, 10f, -24f), new Vector3(56f, 30f, 1f));
        StartWall(b, "Wall_E", new Vector3(24f, 10f, 0f), new Vector3(1f, 30f, 56f));
        StartWall(b, "Wall_W", new Vector3(-24f, 10f, 0f), new Vector3(1f, 30f, 56f));
        Put(b, "BayYard", "PrintPad", "PrintPad", new Vector3(0f, 0f, -6f), 0f, 1f);

        // ---- the fence of plates round the yard: five kinds of wreckage, every one a different height and lean. The models are 8 m tall ----
        string[] plates = { "FenceA", "FenceB", "FenceC", "FenceD", "FenceE" };
        int last = 0;
        for (int k = 0; k < 34; k++)
        {
            float angle = k * 360f / 34f;
            float tall = 0.66f + (float)random.NextDouble() * 0.95f;
            int kind = (last + 1 + random.Next(0, 4)) % 5;               // never the same plate twice in a row
            last = kind;
            Prop(b, "BayYard", plates[kind], "Fence" + k, angle, 25.4f, 0f, new Vector3(0.92f + (float)random.NextDouble() * 0.2f, tall, 1f)).transform.localRotation
                = Quaternion.Euler((float)random.NextDouble() * 5f - 2.5f, angle, (float)random.NextDouble() * 6f - 3f);
        }

        // ---- the Printer: a boiler in the north-west with bands, a porthole, stacks, a firebox, and the arm that prints a player ----
        Transform printer = new GameObject("Printer").transform;
        printer.SetParent(b, false);
        printer.localPosition = new Vector3(-13f, 0f, 11f);
        Put(printer, "Bay", "Printer", "Boiler", Vector3.zero, 0f, 1f);
        // a puff of steam turns over each of its three stacks, whose tops lean as the model's do
        float[] stackX = { -1.8f, 0.6f, 2.4f };
        float[] stackTall = { 5.5f, 7.5f, 4f };
        float[] stackLean = { -6f, 3f, 9f };
        for (int k = 0; k < 3; k++)
        {
            Vector3 foot = new Vector3(stackX[k], 9.4f, 0.8f - k * 0.9f);
            Vector3 top = foot + new Vector3(stackLean[k] * 0.03f * stackTall[k] + stackLean[k] * 0.01f, stackTall[k], 0f);
            partsStatic = false;
            Transform steam = new GameObject("Steam" + k).transform;
            steam.SetParent(printer, false);
            steam.localPosition = top + new Vector3(0f, 1.6f, 0f);
            Put(steam, "Shapes", "Puff", "PuffA", new Vector3(0.3f, 0f, 0f), 0f, 1.5f);
            Put(steam, "Shapes", "Puff", "PuffB", new Vector3(-0.5f, 0.8f, 0.3f), 70f, 1.15f);
            Put(steam, "Shapes", "Puff", "PuffC", new Vector3(0.2f, 1.5f, -0.4f), 150f, 0.8f);
            Spin(steam, Vector3.up, 14f + k * 5f, 2.5f);
            partsStatic = true;
        }
        // the works: gears on the side of the tank that drive nothing in particular
        Gear(printer, "GearBig", new Vector3(-0.8f, 2.6f, -3.95f), new Vector3(0f, 8f, 0f), 1.5f, 10, 0.3f, 22f);
        Gear(printer, "GearMid", new Vector3(1.55f, 1.55f, -3.9f), new Vector3(0f, -6f, 0f), 0.95f, 8, 0.28f, -34.7f);
        Gear(printer, "GearSmall", new Vector3(-2.75f, 4.1f, -3.5f), new Vector3(0f, 24f, 0f), 0.6f, 6, 0.24f, -55f);

        // ---- the fuel pod: strapped to the east fence on its side, because that is where it fitted. And the pipes along the ground ----
        Put(b, "Bay", "FuelPod", "FuelPod", new Vector3(17f, 6.2f, 13f), new Vector3(0f, 38f, 12f), Vector3.one);
        Put(b, "Bay", "Pipework", "Pipework", Vector3.zero, 0f, 1f);

        // ---- the title board at the north end: a gantry, a patchwork back, bulbs, and gears above it ----
        Transform board = new GameObject("TitleBoard").transform;
        board.SetParent(b, false);
        board.localPosition = new Vector3(0f, 0f, 6f);
        Put(board, "Bay", "TitleBoard", "Board", Vector3.zero, 0f, 1f);
        Gear(board, "TopGearA", new Vector3(-2.2f, 7.6f, 0.45f), new Vector3(0f, 0f, 0f), 1.15f, 9, 0.26f, 18f);
        Gear(board, "TopGearB", new Vector3(-0.35f, 7.95f, 0.5f), new Vector3(0f, 0f, 12f), 0.75f, 7, 0.24f, -23.1f);
        Gear(board, "TopGearC", new Vector3(1.4f, 7.5f, 0.45f), new Vector3(0f, 0f, 0f), 1.05f, 9, 0.26f, 18f);
        Gear(board, "TopGearD", new Vector3(3.05f, 7.9f, 0.5f), new Vector3(0f, 0f, 5f), 0.6f, 6, 0.22f, -27f);
        partsStatic = false;
        // a pressure gauge whose needle cannot make up its mind, and a fan in a ring on the other leg
        Spin(Put(board, "Bay", "Needle", "GaugeNeedle", new Vector3(-4.3f, 5.2f, 0.02f), 0f, 1f).transform, Vector3.forward, 7f, 9f);
        Spin(Put(board, "Bay", "Fan", "Fan", new Vector3(4.35f, 5.3f, 0.02f), 0f, 1f).transform, Vector3.forward, 140f, 0f);

        // the board's faces: one canvas a panel, each with its own buttons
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
        GameObject go = TitleButtonPart(tp.panelTitle.transform, font, "Continue", new Vector3(0f, 2.35f, 0.12f), new Vector2(2.4f, 0.7f), "CONTINUE", 92, false, out ignore);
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
            GameObject slotButton = TitleButtonPart(tp.panelSlots.transform, font, "Slot" + s, new Vector3(2.05f, y, 0.12f), new Vector2(2.0f, 0.62f), "PLAY", 44, false, out tp.slotActions[s]);
            TitleAdd(tp, slotButton, EwTitle.PressSlot + s, "Choose this save");
        }
        go = TitleButtonPart(tp.panelSlots.transform, font, "Back", new Vector3(-2.4f, 1.62f, 0.12f), new Vector2(1.1f, 0.4f), "BACK", 58, true, out ignore);
        TitleAdd(tp, go, EwTitle.PressBackToTitle, "Back to the title");

        tp.panelConfirm = new GameObject("PanelConfirm");
        tp.panelConfirm.transform.SetParent(board, false);
        RectTransform confirmCanvas = BoardCanvas(tp.panelConfirm.transform, "Canvas", 1200f, 760f, px, faceAt);
        tp.confirmText = Words("Words", confirmCanvas, font, 0f, 150f, 1200f, 220f, 62, TextAnchor.MiddleCenter, Cream);
        go = TitleButtonPart(tp.panelConfirm.transform, font, "Enter", new Vector3(-1.1f, 2.5f, 0.12f), new Vector2(1.9f, 0.66f), "ENTER THE WORLD", 46, false, out ignore);
        TitleAdd(tp, go, EwTitle.PressEnter, "Enter the world");
        go = TitleButtonPart(tp.panelConfirm.transform, font, "Back", new Vector3(1.35f, 2.5f, 0.12f), new Vector2(1.1f, 0.5f), "BACK", 58, true, out ignore);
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
        Put(kiosk, "Bay", "Kiosk", "Kiosk", Vector3.zero, 0f, 1f);
        Gear(kiosk, "KioskGear", new Vector3(4.55f, 5.6f, 0.1f), Vector3.zero, 0.8f, 7, 0.24f, -30f);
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
            Put(card.transform, "Bay", c == 0 ? "CardA" : (c == 1 ? "CardB" : "CardC"), "Plate", Vector3.zero, 0f, 1f);
            RectTransform cardCanvas = BoardCanvas(card.transform, "Canvas", 480f, 560f, px, new Vector3(0f, 0f, -0.06f));
            tp.cardCrests[c] = Box("Crest", cardCanvas, white, 180f, 16f, 120f, 120f, Color.white);
            tp.cardTitles[c] = Words("Title", cardCanvas, font, 0f, 146f, 480f, 56f, 40, TextAnchor.MiddleCenter, Cream);
            tp.cardWords[c] = Wrapped("Words", cardCanvas, body, 24f, 214f, 432f, 330f, 24, TextAnchor.UpperLeft, Cream);
            tp.cards[c] = card;
            TitleAdd(tp, card, EwTitle.PressCard + c, "Choose");
        }
        tp.gateButton = TitleButtonPart(tp.panelCreate.transform, font, "Gate", new Vector3(-0.9f, 0.82f, 0.12f), new Vector2(3.6f, 0.56f), "TAKE THE GATE TO THE BATTLEFIELD", 44, false, out tp.gateText);
        TitleAdd(tp, tp.gateButton, EwTitle.PressGate, "Create this character");
        tp.skipButton = TitleButtonPart(tp.panelCreate.transform, font, "Skip", new Vector3(2.6f, 0.82f, 0.12f), new Vector2(2.6f, 0.5f), "SKIP TO THE LANDING", 44, true, out ignore);
        TitleAdd(tp, tp.skipButton, EwTitle.PressSkip, "Create this character and skip the battlefield");
        go = TitleButtonPart(tp.panelCreate.transform, font, "Back", new Vector3(3.55f, 4.5f, 0.12f), new Vector2(1.0f, 0.38f), "BACK", 58, true, out ignore);
        TitleAdd(tp, go, EwTitle.PressCreateBack, "Back");

        GameObject createSpot = new GameObject("CreationSpot");
        createSpot.transform.SetParent(b, false);
        createSpot.transform.localPosition = new Vector3(7.5f, 0.08f, -4f);
        createSpot.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        tp.creationSpot = createSpot.transform;

        // ---- the rest of the yard: a crane, a workbench, scrap, and signs in a hurried hand ----
        partsStatic = true;
        Transform crane = Put(b, "Bay", "Crane", "Crane", new Vector3(-16f, 0f, -9f), 0f, 1f).transform;
        Gear(crane, "CraneGear", new Vector3(0.1f, 2.4f, -0.7f), new Vector3(0f, 20f, 0f), 1.1f, 8, 0.3f, 9f);
        Transform bench = Put(b, "Bay", "Bench", "Workbench", new Vector3(-10f, 0f, -15f), 35f, 1f).transform;
        Gear(bench, "SpareGear", new Vector3(2.9f, 0.62f, 0.5f), new Vector3(0f, 0f, 0f), 0.6f, 6, 0.2f, 0f);
        // scrap heaps
        Vector3[] heaps = { new Vector3(14f, 0f, -16f), new Vector3(-18f, 0f, 4f), new Vector3(8f, 0f, 18f), new Vector3(19f, 0f, 3f) };
        string[] scrap = { "ScrapA", "ScrapB", "ScrapC", "ScrapA" };
        for (int k = 0; k < heaps.Length; k++) Put(b, "Bay", scrap[k], "Scrap" + k, heaps[k], k * 110f, 1f + (k % 2) * 0.15f);
        // a water tank on stilts in the south-east, with a pipe that leaks into a barrel, and a vane on top
        Transform tower = Put(b, "Bay", "WaterTank", "WaterTank", new Vector3(15f, 0f, -17f), 0f, 1f).transform;
        partsStatic = false;
        Spin(Put(tower, "Bay", "Vane", "Vane", new Vector3(0f, 10.9f, 0f), 0f, 1f).transform, Vector3.up, 26f, 3f);

        // signs
        BaySign(b, font, false, "PRINTING BAY", new Vector3(-6.5f, 3.3f, -19.5f), 195f, 5f);
        BaySign(b, font, true, "PATTERNS IN\nPEOPLE OUT", new Vector3(-8.4f, 2.4f, 6.9f), 150f, -4f);
        BaySign(b, font, false, "NEW ARRIVALS  >", new Vector3(8.5f, 2.2f, -9.5f), 240f, 3f);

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
            lamp.renderMode = LightRenderMode.ForceVertex;          // the painted shader takes a lamp by the vertex, for the cost of none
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
    private static void BaySign(Transform under, Font font, bool cloth, string words, Vector3 at, float yaw, float lean)
    {
        GameObject go = new GameObject("Sign_" + words.Substring(0, Mathf.Min(8, words.Length)).Replace("\n", " "));
        go.transform.SetParent(under, false);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, lean);
        partsStatic = true;
        Put(go.transform, "Bay", cloth ? "SignCanvas" : "SignBoard", "Board", Vector3.zero, 0f, 1f);
        // the post reaches the ground from wherever the board hangs, and stands straight under a crooked board
        Put(go.transform, "Bay", "SignPost", "Post", new Vector3(0.4f, 0f, 0f), new Vector3(0f, 0f, -lean), new Vector3(1f, at.y / 3.1f, 1f));
        partsStatic = false;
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
        Put(test.transform, "Landing", "StationTest", "Post", Vector3.zero, 0f, 1f);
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
