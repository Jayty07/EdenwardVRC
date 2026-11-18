using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Builds the first slice of the proving ground in the open scene: a grey-box field, the
/// telegraph pool with its projectors and materials, six training dummies, the display and
/// the combat manager.
///
///   EwProvingGround
///     Ground                 a low-poly field, 64 m by 64 m: flat on the west side, rolling on
///                            the east side, and a slope of exactly 45 degrees along the north
///     Dummies/...            each with EwDummy and a plate of words on a small canvas
///     Telegraphs             EwTelegraphs, and under it one object for each Projector
///     Hud                    a world-space canvas that EwCombat keeps in front of the player
///     Guns                   two placeholder revolvers that EwCombat keeps in the hands, or in view on desktop
///     Combat                 EwCombat
///
/// The ground uses the same formula as Tools/telegraph/tele.py, so the preview pictures and
/// the scene show the same hills and the same slope.
///
/// The projectors only draw on the Default and Environment layers. Players and avatars are on
/// other layers, and the dummies' bodies are put on the Walkthrough layer, so a telegraph is
/// never painted onto a body.
/// </summary>
public static class EwProvingGroundBuilder
{
    private const string RootName = "EwProvingGround";
    private const string Folder = "Assets/Edenward/Generated/ProvingGround";
    private const string Art = "Assets/Edenward/Art/Telegraphs";

    private const float Grid = 2f;                 // metres between the ground's vertices
    private const int CellsX0 = -16;               // the field runs from x = -32 ...
    private const int CellsX1 = 16;                // ... to x = 32
    private const int CellsZ0 = -12;               // and from z = -24 ...
    private const int CellsZ1 = 20;                // ... to z = 40

    private const float ProjectorHeight = 20f;     // how far above a telegraph its projector hangs
    private const int SmallCount = 40;
    private const float SmallReach = 6.2f;         // half the side of a small projector's square: shapes up to 12 m across
    private const int LargeCount = 24;
    private const float LargeReach = 16.2f;        // shapes up to 32 m across, such as a 30 m line
    private const int ReceivingLayers = (1 << 0) | (1 << 11);     // Default and Environment
    private const int BodyLayer = 17;              // Walkthrough: drawn as usual, never painted by a projector

    [MenuItem("Edenward/Build proving ground")]
    public static void Build()
    {
        Vector3 at = Vector3.zero;
        Quaternion facing = Quaternion.identity;
        GameObject old = GameObject.Find(RootName);
        if (old != null)
        {
            if (!EditorUtility.DisplayDialog("Edenward", "The scene already has " + RootName + ". Replace it with a fresh build?", "Replace", "Cancel"))
                return;
            at = old.transform.position;
            facing = old.transform.rotation;
            Undo.DestroyObjectImmediate(old);
        }

        Shader shader = Shader.Find("Edenward/Telegraph");
        if (shader == null)
        {
            EditorUtility.DisplayDialog("Edenward", "The shader Edenward/Telegraph was not found. Check the Console for a shader error in Assets/Edenward/Shaders/EwTelegraph.shader and send it to Claude.", "Close");
            return;
        }

        if (!AssetDatabase.IsValidFolder("Assets/Edenward/Generated")) AssetDatabase.CreateFolder("Assets/Edenward", "Generated");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Edenward/Generated", "ProvingGround");

        string[] sources = { "enemy", "own", "ally", "heal" };
        Texture[] edge = new Texture[4];
        Texture[] ground = new Texture[4];
        Texture[] fill = new Texture[4];
        for (int i = 0; i < 4; i++)
        {
            edge[i] = Tile(sources[i], "edge");
            ground[i] = Tile(sources[i], "ground");
            fill[i] = Tile(sources[i], "fill");
            if (edge[i] == null || ground[i] == null || fill[i] == null)
            {
                EditorUtility.DisplayDialog("Edenward", "A telegraph tile for " + sources[i] + " is missing from " + Art + ". Pull the repository again.", "Close");
                return;
            }
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build proving ground");
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        BuildGround(root.transform);

        // ---- the telegraph pool ----
        GameObject pool = new GameObject("Telegraphs");
        pool.transform.SetParent(root.transform, false);
        int count = SmallCount + LargeCount;
        Transform[] projectors = new Transform[count];
        Material[] materials = new Material[count];
        float[] reach = new float[count];
        for (int i = 0; i < count; i++)
        {
            float r = i < SmallCount ? SmallReach : LargeReach;
            string path = Folder + "/Telegraph_" + i.ToString("00") + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.SetTexture("_EdgeTex", edge[0]);
            m.SetTexture("_GroundTex", ground[0]);
            m.SetTexture("_FillTex", fill[0]);
            m.SetVector("_EwBox", new Vector4(r * 2f, r * 2f, 0f, 0f));
            EditorUtility.SetDirty(m);

            GameObject go = new GameObject("Projector_" + i.ToString("00") + (i < SmallCount ? "_small" : "_large"));
            go.transform.SetParent(pool.transform, false);
            go.transform.localPosition = new Vector3(0f, ProjectorHeight, 0f);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Projector p = go.AddComponent<Projector>();
            p.orthographic = true;
            p.orthographicSize = r;
            p.aspectRatio = 1f;
            p.nearClipPlane = 0.1f;
            p.farClipPlane = ProjectorHeight * 2f;
            p.ignoreLayers = ~ReceivingLayers;
            p.material = m;
            go.SetActive(false);

            projectors[i] = go.transform;
            materials[i] = m;
            reach[i] = r;
        }
        AssetDatabase.SaveAssets();

        // ---- the dummies ----
        GameObject dummyRoot = new GameObject("Dummies");
        dummyRoot.transform.SetParent(root.transform, false);
        Material foe = Flat("Dummy_Foe", new Color(0.55f, 0.5f, 0.48f));
        Material friend = Flat("Dummy_Friend", new Color(0.46f, 0.6f, 0.5f));
        Material wary = Flat("Dummy_Neutral", new Color(0.62f, 0.58f, 0.36f));
        GameObject[] dummyObjects = new GameObject[7];
        dummyObjects[0] = Dummy(dummyRoot.transform, font, wary, "Training dummy", -4f, 8f);
        dummyObjects[1] = Dummy(dummyRoot.transform, font, foe, "Sparring dummy", -12f, 12f);
        dummyObjects[2] = Dummy(dummyRoot.transform, font, foe, "Armoured dummy", -20f, 4f);
        dummyObjects[3] = Dummy(dummyRoot.transform, font, friend, "Wounded ally", -8f, 2f);
        dummyObjects[4] = Dummy(dummyRoot.transform, font, foe, "Sparring dummy on the hills", 14f, 10f);
        dummyObjects[5] = Dummy(dummyRoot.transform, font, foe, "Sparring dummy on the slope", -10f, 33f);
        dummyObjects[6] = Dummy(dummyRoot.transform, font, wary, "Wary dummy", -4f, 18f);

        // ---- the display ----
        Text barText;
        Text statusText;
        Text meterText;
        GameObject hud = BuildHud(root.transform, font, out barText, out statusText, out meterText);

        GameObject combatObject = new GameObject("Combat");
        combatObject.transform.SetParent(root.transform, false);

        // ---- the main arm switch ----
        Text switchWords;
        Transform switchPlate;
        GameObject switchObject = MainArmSwitch(root.transform, font, out switchWords, out switchPlate);

        // ---- the placeholder revolvers ----
        GameObject gunRoot = new GameObject("Guns");
        gunRoot.transform.SetParent(root.transform, false);
        Material metal = Flat("Gun_Metal", new Color(0.4f, 0.42f, 0.46f));
        Material trim = Flat("Gun_Trim", new Color(0.35f, 0.7f, 0.95f));
        Material wood = Flat("Gun_Grip", new Color(0.36f, 0.22f, 0.12f));
        Material flashMaterial = Unlit("Gun_Flash", new Color(1f, 0.93f, 0.62f));
        Transform[] guns = new Transform[2];
        Transform[] flashes = new Transform[2];
        Transform[] drums = new Transform[2];
        guns[0] = Gun(gunRoot.transform, "Revolver_Main", metal, trim, wood, flashMaterial, out flashes[0], out drums[0]);
        guns[1] = Gun(gunRoot.transform, "Revolver_Off", metal, trim, wood, flashMaterial, out flashes[1], out drums[1]);

        root.transform.SetPositionAndRotation(at, facing);

        // ---- the scripts ----
        string added = "The scripts are in place.";
        try
        {
            EwProgramAssets.Ensure(typeof(EwTelegraphs));
            EwProgramAssets.Ensure(typeof(EwDummy));
            EwProgramAssets.Ensure(typeof(EwCombat));
            EwProgramAssets.Ensure(typeof(EwMainArmSwitch));

            EwTelegraphs telegraphs = pool.AddUdonSharpComponent<EwTelegraphs>();
            telegraphs.projectors = projectors;
            telegraphs.materials = materials;
            telegraphs.reach = reach;
            telegraphs.height = ProjectorHeight;
            telegraphs.edgeTiles = edge;
            telegraphs.groundTiles = ground;
            telegraphs.fillTiles = fill;
            // the same numbers as LOOK in Tools/telegraph/tele.py: enemy, your own, ally, heal
            telegraphs.edgeWidth = new float[] { 3f, 2f, 2f, 6f };
            telegraphs.lineWidth = new float[] { 0f, 0f, 0f, 1f };
            telegraphs.lineColour = new Color[] { C15(31, 24, 6), C15(31, 31, 31), C15(12, 18, 26), C15(27, 31, 23) };
            telegraphs.frontColour = new Color[] { C15(31, 28, 16), C15(31, 31, 31), C15(14, 20, 28), C15(26, 31, 22) };
            telegraphs.flashColour = new Color[] { C15(31, 23, 11), C15(31, 31, 31), C15(20, 26, 31), C15(24, 31, 22) };
            telegraphs.bias = new float[] { -4f, -3f, -1f, -2f };      // enemy on top, then your own, heals, allies
            EditorUtility.SetDirty(telegraphs);

            EwDummy[] dummies = new EwDummy[dummyObjects.Length];
            for (int i = 0; i < dummyObjects.Length; i++)
            {
                EwDummy d = dummyObjects[i].AddUdonSharpComponent<EwDummy>();
                d.title = dummyObjects[i].name;
                d.plate = dummyObjects[i].GetComponentInChildren<Text>(true);
                d.body = dummyObjects[i].transform.Find("Body");
                dummies[i] = d;
            }
            // how each treats the player: the plates are red for hostile, yellow for neutral and green for friendly
            dummies[0].disposition = EwDummy.Neutral;           // never fights back: it has no attack
            dummies[1].attack = EwAbilityTable.DUMMY_SWEEP;
            dummies[2].attack = EwAbilityTable.DUMMY_SLAM;
            dummies[2].armorPips = 1;
            dummies[2].armor = 24f;
            dummies[2].maxHealth = 3000f;
            dummies[2].rank = 2;                                // an elite
            dummies[6].disposition = EwDummy.Neutral;           // leaves you alone until you hit it
            dummies[6].attack = EwAbilityTable.DUMMY_SWEEP;
            dummies[6].maxHealth = 1500f;
            dummies[3].disposition = EwDummy.Friendly;
            dummies[3].maxHealth = 600f;
            dummies[3].bleed = 0.03f;
            dummies[4].attack = EwAbilityTable.DUMMY_SWEEP;
            dummies[5].attack = EwAbilityTable.DUMMY_SLAM;
            for (int i = 0; i < dummies.Length; i++) EditorUtility.SetDirty(dummies[i]);

            EwCombat combat = combatObject.AddUdonSharpComponent<EwCombat>();
            combat.telegraphs = telegraphs;
            combat.dummies = dummies;
            combat.hud = hud.transform;
            combat.barText = barText;
            combat.statusText = statusText;
            combat.meterText = meterText;
            combat.groundLayers = ReceivingLayers;
            combat.guns = guns;
            combat.flashes = flashes;
            combat.drums = drums;
            EditorUtility.SetDirty(combat);

            EwMainArmSwitch mainArm = switchObject.AddUdonSharpComponent<EwMainArmSwitch>();
            mainArm.combat = combat;
            mainArm.label = switchWords;
            mainArm.plate = switchPlate;
            EditorUtility.SetDirty(mainArm);
        }
        catch (System.Exception e)
        {
            added = "The scripts could not be added automatically (" + e.Message + "). Send this line to Claude.";
            Debug.LogWarning("[Edenward] " + added);
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Edenward] Proving ground built: a 64 m field, " + count + " telegraph projectors (" + SmallCount + " small, " + LargeCount
            + " large), 7 dummies, two placeholder revolvers, the main arm switch and the display. " + added + " Press Play: the left mouse button fires Quick Draw.");
    }

    // ---- the ground ------------------------------------------------------------
    /// <summary>
    /// The height of the test ground before it is cut into flat triangles: flat for x below 0,
    /// rolling beyond x = 8, and a slope of exactly 45 degrees for z from 30 to 36.
    /// Tools/telegraph/tele.py has the same formula as ground_smooth.
    /// </summary>
    private static float Smooth(float x, float z)
    {
        float hills = 0.8f * Mathf.Sin(0.31f * x + 0.4f) * Mathf.Cos(0.27f * z - 0.3f)
            + 0.45f * Mathf.Sin(0.83f * x + 0.62f * z) + 0.3f * Mathf.Cos(0.5f * z - 1.1f * x);
        float u = Mathf.Clamp01(x / 8f);
        float blend = u * u * (3f - 2f * u);
        float ramp = Mathf.Clamp(z - 30f, 0f, 6f);
        return hills * blend + ramp;
    }

    /// <summary>The height of the ground's mesh at a point: the triangle under it.</summary>
    private static float Height(float x, float z)
    {
        float ix = Mathf.Floor(x / Grid);
        float iz = Mathf.Floor(z / Grid);
        float fx = x / Grid - ix;
        float fz = z / Grid - iz;
        float h00 = Smooth(ix * Grid, iz * Grid);
        float h10 = Smooth((ix + 1f) * Grid, iz * Grid);
        float h01 = Smooth(ix * Grid, (iz + 1f) * Grid);
        float h11 = Smooth((ix + 1f) * Grid, (iz + 1f) * Grid);
        if (fx >= fz) return h00 + (h10 - h00) * fx + (h11 - h10) * fz;
        return h00 + (h11 - h01) * fx + (h01 - h00) * fz;
    }

    private static void BuildGround(Transform root)
    {
        int cells = (CellsX1 - CellsX0) * (CellsZ1 - CellsZ0);
        Vector3[] vertices = new Vector3[cells * 6];
        int[] triangles = new int[cells * 6];
        int v = 0;
        for (int iz = CellsZ0; iz < CellsZ1; iz++)
        {
            for (int ix = CellsX0; ix < CellsX1; ix++)
            {
                float x0 = ix * Grid;
                float x1 = (ix + 1) * Grid;
                float z0 = iz * Grid;
                float z1 = (iz + 1) * Grid;
                Vector3 p00 = new Vector3(x0, Smooth(x0, z0), z0);
                Vector3 p10 = new Vector3(x1, Smooth(x1, z0), z0);
                Vector3 p01 = new Vector3(x0, Smooth(x0, z1), z1);
                Vector3 p11 = new Vector3(x1, Smooth(x1, z1), z1);
                // two flat triangles, cut along the diagonal from p00 to p11, each with corners of its own
                vertices[v] = p00; vertices[v + 1] = p11; vertices[v + 2] = p10;
                vertices[v + 3] = p00; vertices[v + 4] = p01; vertices[v + 5] = p11;
                for (int k = 0; k < 6; k++) triangles[v + k] = v + k;
                v += 6;
            }
        }
        string path = Folder + "/Ground.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        Mesh mesh = new Mesh();
        mesh.name = "ProvingGround";
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);

        string matPath = Folder + "/Ground.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Shader standard = Shader.Find("Standard");
        if (m == null)
        {
            m = new Material(standard);
            AssetDatabase.CreateAsset(m, matPath);
        }
        m.shader = standard;
        m.color = new Color(0.36f, 0.43f, 0.33f);
        m.SetFloat("_Glossiness", 0f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);

        GameObject go = new GameObject("Ground");
        go.transform.SetParent(root, false);
        go.layer = 0;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    // ---- assets ------------------------------------------------------------------
    /// <summary>
    /// Loads one telegraph tile and sets how Unity imports it: no compression, so the 15-bit
    /// colours stay exact; repeating; mipmaps for distance; and smooth filtering, which the
    /// shader needs to blend one pixel between texels. The shader keeps the texels crisp.
    /// </summary>
    private static Texture Tile(string source, string part)
    {
        string path = Art + "/EwTele_" + source + "_" + part + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        importer.textureType = TextureImporterType.Default;
        importer.sRGBTexture = true;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.anisoLevel = 8;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Flat(string name, Color colour)
    {
        string path = Folder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Standard");
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.color = colour;
        m.SetFloat("_Glossiness", 0f);
        m.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Unlit(string name, Color colour)
    {
        string path = Folder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Unlit/Color");
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.color = colour;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>
    /// A placeholder revolver made of blocks and cylinders, 28 cm long: a frame, a long barrel
    /// with a rod under it, a cylinder of six chambers that sticks out on both sides, a hammer
    /// and a wooden grip. Its origin is at the top of the grip, where the hand holds it, and
    /// it points along +Z. It has no collider and sits on the layer that telegraphs do not
    /// paint. EwCombat moves it every frame, turns the cylinder one chamber for each shot, and
    /// grows the flash at the muzzle for an instant.
    /// </summary>
    private static Transform Gun(Transform under, string name, Material metal, Material trim, Material wood, Material flashMaterial,
        out Transform flash, out Transform drum)
    {
        GameObject gun = new GameObject(name);
        gun.transform.SetParent(under, false);
        gun.layer = BodyLayer;

        GameObject frame = Body(PrimitiveType.Cube, "Frame", gun.transform, metal);
        frame.transform.localPosition = new Vector3(0f, 0.027f, 0.03f);
        frame.transform.localScale = new Vector3(0.028f, 0.056f, 0.12f);
        GameObject barrel = Body(PrimitiveType.Cylinder, "Barrel", gun.transform, metal);
        barrel.transform.localPosition = new Vector3(0f, 0.04f, 0.17f);
        barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        barrel.transform.localScale = new Vector3(0.022f, 0.08f, 0.022f);
        GameObject rod = Body(PrimitiveType.Cube, "Rod", gun.transform, metal);
        rod.transform.localPosition = new Vector3(0f, 0.02f, 0.15f);
        rod.transform.localScale = new Vector3(0.012f, 0.014f, 0.1f);
        GameObject grip = Body(PrimitiveType.Cube, "Grip", gun.transform, wood);
        grip.transform.localPosition = new Vector3(0f, -0.052f, -0.035f);
        grip.transform.localRotation = Quaternion.Euler(-22f, 0f, 0f);
        grip.transform.localScale = new Vector3(0.03f, 0.105f, 0.04f);
        GameObject hammer = Body(PrimitiveType.Cube, "Hammer", gun.transform, metal);
        hammer.transform.localPosition = new Vector3(0f, 0.066f, -0.028f);
        hammer.transform.localRotation = Quaternion.Euler(-35f, 0f, 0f);
        hammer.transform.localScale = new Vector3(0.009f, 0.03f, 0.012f);
        GameObject guard = Body(PrimitiveType.Cube, "Guard", gun.transform, metal);
        guard.transform.localPosition = new Vector3(0f, -0.012f, 0.03f);
        guard.transform.localScale = new Vector3(0.007f, 0.006f, 0.055f);
        GameObject sight = Body(PrimitiveType.Cube, "Sight", gun.transform, trim);
        sight.transform.localPosition = new Vector3(0f, 0.057f, 0.24f);
        sight.transform.localScale = new Vector3(0.006f, 0.012f, 0.014f);

        // The cylinder turns about the barrel's direction. It is an empty object, so that the
        // six flutes on it keep their shape while it turns.
        GameObject drumObject = new GameObject("Cylinder");
        drumObject.transform.SetParent(gun.transform, false);
        drumObject.transform.localPosition = new Vector3(0f, 0.036f, 0.04f);
        drumObject.layer = BodyLayer;
        GameObject shell = Body(PrimitiveType.Cylinder, "Shell", drumObject.transform, metal);
        shell.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        shell.transform.localScale = new Vector3(0.05f, 0.023f, 0.05f);
        for (int i = 0; i < 6; i++)
        {
            float angle = i * 60f;
            GameObject flute = Body(PrimitiveType.Cube, "Flute" + i, drumObject.transform, trim);
            flute.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            flute.transform.localPosition = Quaternion.Euler(0f, 0f, angle) * new Vector3(0f, 0.0245f, 0f);
            flute.transform.localScale = new Vector3(0.009f, 0.006f, 0.047f);
        }
        drum = drumObject.transform;

        GameObject flashObject = Body(PrimitiveType.Sphere, "Flash", gun.transform, flashMaterial);
        flashObject.transform.localPosition = new Vector3(0f, 0.04f, 0.27f);
        flashObject.transform.localScale = Vector3.zero;
        flash = flashObject.transform;
        return gun.transform;
    }

    /// <summary>A 15-bit colour, five bits a channel, as the tiles use.</summary>
    private static Color C15(int r, int g, int b)
    {
        return new Color(r / 31f, g / 31f, b / 31f, 1f);
    }

    // ---- a dummy -------------------------------------------------------------------
    /// <summary>A post with a head, standing on the ground at (x, z), with a plate of words above it. Its body has no collider.</summary>
    private static GameObject Dummy(Transform under, Font font, Material material, string name, float x, float z)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.transform.localPosition = new Vector3(x, Height(x, z), z);

        GameObject body = Body(PrimitiveType.Capsule, "Body", go.transform, material);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(1.1f, 0.9f, 1.1f);
        GameObject foot = Body(PrimitiveType.Cylinder, "Foot", go.transform, material);
        foot.transform.localPosition = new Vector3(0f, 0.05f, 0f);
        foot.transform.localScale = new Vector3(1.2f, 0.05f, 1.2f);

        // The plate is a UI Text on a small world-space canvas, 2.4 m wide, because Udon can write
        // to a UI Text and cannot write to a 3D TextMesh. Its lowest line sits 2.3 m up and more
        // lines grow upward. EwDummy turns the canvas to face the player.
        GameObject plate = new GameObject("Plate", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        plate.transform.SetParent(go.transform, false);
        plate.layer = BodyLayer;
        Canvas canvas = plate.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        plate.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform plateRect = plate.GetComponent<RectTransform>();
        plateRect.sizeDelta = new Vector2(600f, 300f);
        plateRect.pivot = new Vector2(0.5f, 0f);
        plateRect.localScale = new Vector3(0.004f, 0.004f, 0.004f);
        plateRect.localPosition = new Vector3(0f, 2.3f, 0f);

        Vector2 bottom = new Vector2(0.5f, 0f);
        Text words = Label("Words", plateRect, font, bottom, bottom, Vector2.zero, new Vector2(600f, 300f), 40, TextAnchor.LowerCenter);
        words.gameObject.layer = BodyLayer;
        words.text = name;
        return go;
    }

    // ---- the main arm switch ---------------------------------------------------------
    /// <summary>
    /// A post to the right of the start, 3 m away, with a lit cap and words above it. Using it
    /// swaps which arm is the main arm. Its box collider is what the player points at; the
    /// parts the player sees are on the layer no projector paints.
    /// </summary>
    private static GameObject MainArmSwitch(Transform under, Font font, out Text words, out Transform plateTransform)
    {
        const float x = 3f;
        const float z = 0f;
        GameObject go = new GameObject("MainArmSwitch");
        go.transform.SetParent(under, false);
        go.transform.localPosition = new Vector3(x, Height(x, z), z);
        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.55f, 0f);
        box.size = new Vector3(0.36f, 1.1f, 0.36f);

        GameObject post = Body(PrimitiveType.Cube, "Post", go.transform, Flat("Switch_Post", new Color(0.2f, 0.2f, 0.24f)));
        post.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        post.transform.localScale = new Vector3(0.3f, 1.0f, 0.3f);
        GameObject cap = Body(PrimitiveType.Cylinder, "Cap", go.transform, Unlit("Switch_Cap", new Color(0.96f, 0.93f, 0.86f)));
        cap.transform.localPosition = new Vector3(0f, 1.03f, 0f);
        cap.transform.localScale = new Vector3(0.22f, 0.03f, 0.22f);

        // the words: a UI Text on a small world-space canvas, 1.5 m wide, that EwMainArmSwitch turns to the player
        GameObject plate = new GameObject("Plate", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        plate.transform.SetParent(go.transform, false);
        plate.layer = BodyLayer;
        plate.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
        plate.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform plateRect = plate.GetComponent<RectTransform>();
        plateRect.sizeDelta = new Vector2(600f, 200f);
        plateRect.pivot = new Vector2(0.5f, 0f);
        plateRect.localScale = new Vector3(0.0025f, 0.0025f, 0.0025f);
        plateRect.localPosition = new Vector3(0f, 1.2f, 0f);
        Vector2 bottom = new Vector2(0.5f, 0f);
        words = Label("Words", plateRect, font, bottom, bottom, Vector2.zero, new Vector2(600f, 200f), 40, TextAnchor.LowerCenter);
        words.gameObject.layer = BodyLayer;
        words.text = "MAIN ARM: RIGHT\nUse this to switch";
        plateTransform = plate.transform;
        return go;
    }

    private static GameObject Body(PrimitiveType kind, string name, Transform under, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(kind);
        go.name = name;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
        go.transform.SetParent(under, false);
        go.layer = BodyLayer;
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    // ---- the display ---------------------------------------------------------------
    /// <summary>
    /// A world-space canvas, 1.5 m by 0.85 m, that EwCombat keeps in front of the player:
    /// the bars and the action set along the bottom, messages in the middle, the combat meter
    /// on the right. It is words only for now; the health arc and the icons come later.
    /// </summary>
    private static GameObject BuildHud(Transform root, Font font, out Text bar, out Text status, out Text meter)
    {
        GameObject hud = new GameObject("Hud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        hud.transform.SetParent(root, false);
        Canvas canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        hud.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform rect = hud.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1500f, 850f);
        rect.localScale = new Vector3(0.001f, 0.001f, 0.001f);
        rect.localPosition = new Vector3(0f, 1.5f, 1f);

        Vector2 bottom = new Vector2(0.5f, 0f);
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Vector2 right = new Vector2(1f, 0.5f);
        bar = Label("Bar", rect, font, bottom, bottom, new Vector2(0f, 24f), new Vector2(1440f, 120f), 24, TextAnchor.LowerCenter);
        status = Label("Status", rect, font, middle, middle, new Vector2(0f, -170f), new Vector2(1000f, 90f), 30, TextAnchor.MiddleCenter);
        meter = Label("Meter", rect, font, right, right, new Vector2(-20f, 40f), new Vector2(400f, 460f), 21, TextAnchor.UpperRight);
        return hud;
    }

    private static Text Label(string name, Transform parent, Font font, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size,
        int fontSize, TextAnchor alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        Text text = go.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.text = "";
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false;
        text.raycastTarget = false;
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2f, -2f);
        return text;
    }
}
