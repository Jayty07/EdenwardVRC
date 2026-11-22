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
    /// A band of wall, roof or floor around the arena's middle: a strip between a circle of radius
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

    /// <summary>Puts a Shell in the arena. Its mesh is kept in the arena's one mesh asset.</summary>
    private static GameObject ShellPart(Transform arena, string name, Material material, float r0, float y0, float r1, float y1, int panels)
    {
        Mesh mesh = Shell(name, r0, y0, r1, y1, panels);
        if (AssetDatabase.LoadMainAssetAtPath(ShellAsset) == null) AssetDatabase.CreateAsset(mesh, ShellAsset);
        else AssetDatabase.AddObjectToAsset(mesh, ShellAsset);
        GameObject go = new GameObject(name);
        go.transform.SetParent(arena, false);
        go.layer = BodyLayer;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    /// <summary>A box in the arena, by its middle, its size and the angle it is turned to around the arena's middle.</summary>
    private static GameObject Prop(Transform arena, string name, Material material, float angle, float radius, float y, Vector3 size)
    {
        float rad = angle * Mathf.Deg2Rad;
        GameObject go = Body(PrimitiveType.Cube, name, arena, material);
        go.transform.localPosition = new Vector3(Mathf.Sin(rad) * radius, y, Mathf.Cos(rad) * radius);
        go.transform.localRotation = Quaternion.Euler(0f, angle, 0f);          // its x lies along the wall and its z points outward
        go.transform.localScale = size;
        return go;
    }

    /// <summary>The angle, in degrees, that a length along a wall takes up at that radius: props beside one another keep their spacing whatever the arena's size.</summary>
    private static float Deg(float metres, float radius)
    {
        return metres / radius * Mathf.Rad2Deg;
    }

    /// <summary>A doorway: a lit panel that carries a player who walks into it, or uses it, to the destination.</summary>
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
        GameObject panel = Body(PrimitiveType.Cube, "Panel", door.transform, light);
        panel.transform.localPosition = new Vector3(0f, 2.2f, 0f);
        panel.transform.localScale = new Vector3(5f, 4.4f, 0.12f);
        EwTeleporter teleporter = door.AddUdonSharpComponent<EwTeleporter>();
        teleporter.destination = destination;
        teleporter.words = words;
        EditorUtility.SetDirty(teleporter);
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
    private static Transform BuildArena(Transform yard, Font font, Material stone, Material bronze, Material steel, Material light)
    {
        EwProgramAssets.Ensure(typeof(EwTeleporter));
        string meshes = Folder + "/Granary.asset";
        ShellAsset = meshes;
        if (AssetDatabase.LoadMainAssetAtPath(meshes) != null) AssetDatabase.DeleteAsset(meshes);

        GameObject arena = new GameObject("Granary");
        arena.transform.SetParent(yard, false);
        arena.transform.localPosition = new Vector3(0f, 0f, HarvesterZ);
        Transform a = arena.transform;
        Material earth = Flat("Granary_Earth", new Color(0.55f, 0.44f, 0.29f));
        Material furrow = Flat("Granary_Furrow", new Color(0.47f, 0.37f, 0.24f));
        Material straw = Flat("Granary_Straw", new Color(0.87f, 0.69f, 0.27f));
        Material grain = Flat("Granary_Grain", new Color(0.93f, 0.78f, 0.36f));
        Material rust = Flat("Granary_Rust", new Color(0.52f, 0.29f, 0.2f));
        Material dark = Flat("Granary_Dark", new Color(0.1f, 0.09f, 0.11f));
        Material sky = Unlit("Granary_Eye", new Color(0.75f, 0.9f, 0.95f));
        float wall = ArenaRadius;

        // ---- the floor: a slab to stand on, and 8 m tiles to draw telegraphs on, striped the way a field is furrowed ----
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
                // a tile is laid if any of it is inside the wall
                float nearX = Mathf.Max(Mathf.Abs(ix * 8f) - 4f, 0f);
                float nearZ = Mathf.Max(Mathf.Abs(iz * 8f) - 4f, 0f);
                if (nearX * nearX + nearZ * nearZ >= (wall + 0.6f) * (wall + 0.6f)) continue;
                GameObject tile = Body(PrimitiveType.Quad, "Tile_" + (ix + reach).ToString("00") + "_" + (iz + reach).ToString("00"), floor.transform, (ix & 1) == 0 ? earth : furrow);
                tile.layer = 0;                                                    // the Default layer: telegraphs are drawn on it
                tile.transform.localPosition = new Vector3(ix * 8f, 0f, iz * 8f);
                tile.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);      // a quad faces sideways until it is laid down
                tile.transform.localScale = new Vector3(8f, 8f, 1f);
            }
        }
        // the hub where the Harvester stands, and the line a few steps from the wall
        GameObject hub = ShellPart(a, "Hub", stone, 0f, 0.02f, 4.5f, 0.02f, 16);
        GameObject hubRim = ShellPart(a, "HubRim", light, 4.5f, 0.02f, 4.9f, 0.02f, 16);
        GameObject edge = ShellPart(a, "EdgeLine", straw, wall - 2.4f, 0.02f, wall - 2f, 0.02f, 48);
        hub.layer = 0;
        hubRim.layer = 0;
        edge.layer = 0;

        // ---- the walls: a stone foot, the ribbed drum, a stone crown, and the roof up to its open eye ----
        ShellPart(a, "WallFoot", stone, wall - 0.5f, 0f, wall - 0.5f, 4f, 32);
        ShellPart(a, "FootLedge", stone, wall - 0.5f, 4f, wall, 4f, 32);
        ShellPart(a, "WallDrum", bronze, wall, 4f, wall, 22f, 32);
        ShellPart(a, "WallBand", rust, wall - 0.15f, 12.4f, wall - 0.15f, 13.6f, 32);
        ShellPart(a, "WallCrown", stone, wall, 22f, wall, 25f, 32);
        float eye = wall * 0.28f;                    // the open eye of the roof, and how high it is
        float eyeY = 25f + wall * 0.375f;
        ShellPart(a, "Roof", rust, wall, 25f, eye, eyeY, 32);
        ShellPart(a, "EyeRim", steel, eye, eyeY, eye, eyeY + 2f, 16);
        ShellPart(a, "EyeLight", sky, eye + 0.4f, eyeY - 0.1f, eye - 0.8f, eyeY - 0.1f, 16);
        // the collider that keeps players in: the wall's shape again, unseen, on the Default layer
        GameObject keep = new GameObject("WallCollider");
        keep.transform.SetParent(a, false);
        keep.layer = 0;
        Mesh keepMesh = Shell("WallCollider", wall - 0.5f, -1f, wall - 0.5f, 30f, 32);
        AssetDatabase.AddObjectToAsset(keepMesh, meshes);
        keep.AddComponent<MeshCollider>().sharedMesh = keepMesh;
        // the outside, for anyone who sees it from the field: a plain drum with a flat top
        GameObject outside = Body(PrimitiveType.Cylinder, "Outside", a, bronze);
        outside.transform.localPosition = new Vector3(0f, (eyeY + 3f) * 0.5f, 0f);
        outside.transform.localScale = new Vector3(wall * 2f + 3f, (eyeY + 3f) * 0.5f, wall * 2f + 3f);

        // sixteen steel ribs up the drum, and a bolt-plate where each meets the crown
        for (int k = 0; k < 16; k++)
        {
            float angle = k * 22.5f + 11.25f;
            Prop(a, "Rib_" + k.ToString("00"), steel, angle, wall - 0.45f, 13f, new Vector3(0.9f, 18f, 0.9f));
            Prop(a, "RibPlate_" + k.ToString("00"), rust, angle, wall - 0.5f, 22.4f, new Vector3(1.6f, 1.2f, 1.1f));
        }

        // ---- Deploy: six machine bays set into the wall, one for each machine held in reserve ----
        for (int k = 0; k < ReserveAngles.Length; k++)
        {
            float angle = ReserveAngles[k];
            Prop(a, "Bay_" + k + "_Dark", dark, angle, wall - 0.8f, 2.4f, new Vector3(5.2f, 4.8f, 0.5f));
            Prop(a, "Bay_" + k + "_PostL", stone, angle - Deg(3.07f, wall - 0.6f), wall - 0.6f, 2.7f, new Vector3(0.9f, 5.4f, 1.3f));
            Prop(a, "Bay_" + k + "_PostR", stone, angle + Deg(3.07f, wall - 0.6f), wall - 0.6f, 2.7f, new Vector3(0.9f, 5.4f, 1.3f));
            Prop(a, "Bay_" + k + "_Lintel", stone, angle, wall - 0.6f, 5.6f, new Vector3(7.2f, 0.9f, 1.4f));
            Prop(a, "Bay_" + k + "_Lamp", light, angle, wall - 1.25f, 5.6f, new Vector3(2.4f, 0.3f, 0.2f));
            Prop(a, "Bay_" + k + "_Ramp", steel, angle, wall - 2.6f, 0.06f, new Vector3(4.6f, 0.1f, 4.2f)).layer = 0;
        }

        // ---- Exhaust Vent: eight stacks against the wall, each in front of a rib, each with a lit grille ----
        float[] ventAngles = { 33.75f, 101.25f, 123.75f, 146.25f, 213.75f, 236.25f, 258.75f, 326.25f };
        for (int k = 0; k < ventAngles.Length; k++)
        {
            float angle = ventAngles[k];
            float rad = angle * Mathf.Deg2Rad;
            Vector3 foot = new Vector3(Mathf.Sin(rad) * (wall - 1.6f), 0f, Mathf.Cos(rad) * (wall - 1.6f));
            GameObject stack = Body(PrimitiveType.Cylinder, "Vent_" + k, a, steel);
            stack.transform.localPosition = foot + new Vector3(0f, 4.5f, 0f);
            stack.transform.localScale = new Vector3(2.2f, 4.5f, 2.2f);
            GameObject collar = Body(PrimitiveType.Cylinder, "VentCollar_" + k, a, rust);
            collar.transform.localPosition = foot + new Vector3(0f, 9.1f, 0f);
            collar.transform.localScale = new Vector3(2.8f, 0.25f, 2.8f);
            GameObject grille = Body(PrimitiveType.Cylinder, "VentGrille_" + k, a, light);
            grille.transform.localPosition = foot + new Vector3(0f, 9.4f, 0f);
            grille.transform.localScale = new Vector3(1.8f, 0.08f, 1.8f);
        }

        // ---- Bale: stacked bales in the gaps the bays leave ----
        float[] baleAngles = { 22.5f, 90f, 270f, 337.5f };
        for (int k = 0; k < baleAngles.Length; k++)
        {
            for (int b = 0; b < 5; b++)
            {
                // three on the ground and two on top, each a drum on its side
                float along = b < 3 ? (b - 1) * 2.3f : (b - 3.5f) * 2.3f;
                float rad = (baleAngles[k] + along * 57.3f / (wall - 3f)) * Mathf.Deg2Rad;
                GameObject bale = Body(PrimitiveType.Cylinder, "Bale_" + k + "_" + b, a, b % 2 == 0 ? straw : grain);
                bale.transform.localPosition = new Vector3(Mathf.Sin(rad) * (wall - 3f), b < 3 ? 1.05f : 2.95f, Mathf.Cos(rad) * (wall - 3f));
                bale.transform.localRotation = Quaternion.Euler(90f, baleAngles[k], 0f);       // on its side, its round end toward the middle
                bale.transform.localScale = new Vector3(2.1f, 1.0f, 2.1f);
            }
        }

        // ---- Scatter Seed: four hoppers high on the wall, a chute from each, and a heap of grain under it ----
        for (int k = 0; k < 4; k++)
        {
            float angle = k * 90f + 45f;
            Prop(a, "Hopper_" + k, rust, angle, wall - 1.8f, 16f, new Vector3(4.2f, 3.6f, 3.2f));
            Prop(a, "HopperBand_" + k, steel, angle, wall - 1.8f, 17.9f, new Vector3(4.6f, 0.4f, 3.6f));
            GameObject chute = Prop(a, "Chute_" + k, steel, angle, wall - 4.4f, 9.4f, new Vector3(1.3f, 0.4f, 11.5f));
            chute.transform.localRotation = Quaternion.Euler(-62f, angle, 0f);       // from the hopper down toward the floor
            float rad = angle * Mathf.Deg2Rad;
            GameObject heap = Body(PrimitiveType.Sphere, "Heap_" + k, a, grain);
            heap.transform.localPosition = new Vector3(Mathf.Sin(rad) * (wall - 6.6f), 0f, Mathf.Cos(rad) * (wall - 6.6f));
            heap.transform.localScale = new Vector3(5.6f, 2.2f, 5.6f);
        }

        // ---- Rebuild: the repair gantry on the south wall, with its lit arm reaching over the floor ----
        Prop(a, "Gantry_PostL", steel, 180f - Deg(4.3f, wall - 1.2f), wall - 1.2f, 7f, new Vector3(0.8f, 14f, 0.8f));
        Prop(a, "Gantry_PostR", steel, 180f + Deg(4.3f, wall - 1.2f), wall - 1.2f, 7f, new Vector3(0.8f, 14f, 0.8f));
        Prop(a, "Gantry_Beam", steel, 180f, wall - 1.2f, 14.2f, new Vector3(10f, 0.9f, 1.2f));
        Prop(a, "Gantry_Arm", rust, 180f, wall - 6.5f, 14.2f, new Vector3(0.9f, 0.7f, 11f));
        Prop(a, "Gantry_Claw", light, 180f, wall - 11.6f, 13.2f, new Vector3(1.6f, 1.6f, 1.6f));

        // ---- the lanes: the great reel under the roof, twelve blades on a ring, turned a little so it never lines up with the walls ----
        GameObject reel = new GameObject("Reel");
        reel.transform.SetParent(a, false);
        reel.transform.localPosition = new Vector3(0f, 25f + (eyeY - 25f) * 0.25f, 0f);
        reel.transform.localRotation = Quaternion.Euler(0f, 7f, 0f);
        reel.transform.localScale = new Vector3(wall / 32f, wall / 32f, wall / 32f);          // it grows with the arena
        ShellPart(reel.transform, "ReelRing", steel, 13f, -0.6f, 13f, 0.6f, 24);
        ShellPart(reel.transform, "ReelRingOut", steel, 13.4f, 0.6f, 13.4f, -0.6f, 24);        // top to bottom, so this one faces outward
        for (int k = 0; k < 12; k++)
        {
            Prop(reel.transform, "Blade_" + k.ToString("00"), rust, k * 30f, 16.5f, -1.2f, new Vector3(0.5f, 3.2f, 7.5f)).transform.localRotation = Quaternion.Euler(0f, k * 30f, 24f);
        }
        for (int k = 0; k < 3; k++)
        {
            Prop(reel.transform, "Spoke_" + k, steel, k * 60f, 0f, 0f, new Vector3(0.6f, 0.6f, 26f));
        }
        GameObject axle = Body(PrimitiveType.Cylinder, "Axle", reel.transform, bronze);
        axle.transform.localPosition = new Vector3(0f, 5f, 0f);
        axle.transform.localScale = new Vector3(1.6f, 5.6f, 1.6f);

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
            float tall = 1.6f + 0.5f * Mathf.Abs(Mathf.Sin(k * 1.7f));
            Prop(a, "Wheat_" + k.ToString("00"), k % 3 == 0 ? grain : straw, angle, wall - 0.9f - 0.3f * (k % 2), tall * 0.5f, new Vector3(1.5f, tall, 0.35f));
        }

        // ---- the way in, on the north side: a stone landing, the doorway back to the yard, the name, and an outpost ----
        Prop(a, "Landing", stone, 0f, wall - 3f, 0.05f, new Vector3(12f, 0.1f, 6f)).layer = 0;
        Prop(a, "Arch_PostL", stone, -Deg(3.8f, wall - 0.7f), wall - 0.7f, 3.5f, new Vector3(1.4f, 7f, 1.6f));
        Prop(a, "Arch_PostR", stone, Deg(3.8f, wall - 0.7f), wall - 0.7f, 3.5f, new Vector3(1.4f, 7f, 1.6f));
        Prop(a, "Arch_Beam", stone, 0f, wall - 0.7f, 7.4f, new Vector3(9.4f, 1.2f, 1.8f));
        GameObject arrive = new GameObject("Arrive");
        arrive.transform.SetParent(a, false);
        arrive.transform.localPosition = new Vector3(0f, 0.1f, wall - 5f);
        arrive.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);            // facing the Harvester
        GameObject post = new GameObject("ArenaOutpost");
        post.transform.SetParent(a, false);
        post.transform.localPosition = new Vector3(3.5f, 0.1f, wall - 3.5f);
        post.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        GameObject pad = Body(PrimitiveType.Cylinder, "Pad", post.transform, Unlit("Outpost_Pad", new Color(0.35f, 0.95f, 0.85f)));
        pad.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        pad.transform.localScale = new Vector3(1.6f, 0.02f, 1.6f);

        // ---- the gate at the end of the yard ----
        GameObject gate = new GameObject("GranaryGate");
        gate.transform.SetParent(yard, false);
        gate.transform.localPosition = new Vector3(0f, Height(0f, GateZ), GateZ);
        Transform g = gate.transform;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject pillar = Body(PrimitiveType.Cube, side < 0 ? "Pillar_West" : "Pillar_East", g, stone);
            pillar.transform.localPosition = new Vector3(side * 3.6f, 3.2f, 0f);
            pillar.transform.localScale = new Vector3(1.8f, 6.4f, 1.8f);
            GameObject sheaf = Body(PrimitiveType.Cube, side < 0 ? "Sheaf_West" : "Sheaf_East", g, straw);
            sheaf.transform.localPosition = new Vector3(side * 5.2f, 1.1f, 0.3f);
            sheaf.transform.localScale = new Vector3(1.2f, 2.2f, 1.2f);
            GameObject lamp = Body(PrimitiveType.Cube, side < 0 ? "Lamp_West" : "Lamp_East", g, light);
            lamp.transform.localPosition = new Vector3(side * 3.6f, 6.6f, 0f);
            lamp.transform.localScale = new Vector3(0.9f, 0.4f, 0.9f);
        }
        GameObject beam = Body(PrimitiveType.Cube, "Beam", g, stone);
        beam.transform.localPosition = new Vector3(0f, 5.6f, 0f);
        beam.transform.localScale = new Vector3(9f, 1.4f, 1.6f);
        GameObject back = Body(PrimitiveType.Cube, "Back", g, bronze);
        back.transform.localPosition = new Vector3(0f, 2.5f, -0.6f);
        back.transform.localScale = new Vector3(5.4f, 5f, 0.3f);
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
            GameObject go;
            if (kind == EwEnemyTable.MOWER) go = MowerBody(wardens.transform, name, xs[i], zs[i], stone, bronze, steel, light);
            else if (kind == EwEnemyTable.SPRINKLER) go = SprinklerBody(wardens.transform, name, xs[i], zs[i], stone, bronze, steel, light);
            else if (kind == EwEnemyTable.LEDGER) go = CustodianBody(wardens.transform, name, xs[i], zs[i], Flat("Store_Dark", new Color(0.05f, 0.06f, 0.09f)), steel, Unlit("Store_Amber", new Color(1f, 0.77f, 0.18f)));
            else if (kind == EwEnemyTable.LAPSE) go = CustodianBody(wardens.transform, name, xs[i], zs[i], Flat("Store_Dark", new Color(0.05f, 0.06f, 0.09f)), steel, Unlit("Store_Red", new Color(0.94f, 0.38f, 0.3f)));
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

        arenaOutpost = BuildArena(yard.transform, font, stone, bronze, steel, light);
        BuildPatternStore(yard.transform, font, manager, stone, steel, light);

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
