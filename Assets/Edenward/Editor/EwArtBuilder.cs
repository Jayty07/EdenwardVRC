using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The part of Edenward > Build proving ground that puts Blender's models in the scene (code drop 50).
///
/// Everything here is made by the scripts in Tools/art and comes as an FBX with one small texture:
///   Art/Weapons      a weapon each (make_weapons.py, drop 49)
///   Art/Wardens      an enemy each, and the dummies (make_wardens.py)
///   Art/People       someone to talk to, each (make_battlefield.py)
///   Art/Battlefield, Art/Bay, Art/Arenas      kits: many pieces that share one texture, so a whole place
///                    is one material and draws in a few batches
///   Art/Tiles        painted floors and ground, 128 px for 8 m (make_tiles.py)
///
/// Characters, enemies, weapons and things to use have the ink outline (Edenward/Inked). Scenery has its ink
/// painted into the texture and can be batched (Edenward/Scenery). That is the art style guide's rule.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const string ArtRoot = "Assets/Edenward/Art/";
    private static readonly Color NoTint = new Color(1f, 1f, 1f, 0f);
    private static Dictionary<string, WeaponModel> artRead = new Dictionary<string, WeaponModel>();       // what this build has read already
    private static Dictionary<string, Material> artPaint = new Dictionary<string, Material>();
    private static Mesh floorTile;

    /// <summary>Called at the start of a build, so that a model or texture that was pulled since the last one is read again.</summary>
    private static void ForgetArt()
    {
        artRead.Clear();
        artPaint.Clear();
        floorTile = null;
    }

    // =====================================================================================
    // reading
    // =====================================================================================

    /// <summary>Loads one of the art scripts' textures and sets how Unity imports it: exact 15-bit colours, mipmaps, and alpha that means glow.</summary>
    private static Texture2D ArtTexture(string path, TextureWrapMode wrap)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[Edenward] " + path + " was not found, so something has no texture. Pull the repository again.");
            return null;
        }
        if (importer.filterMode != FilterMode.Bilinear || importer.alphaIsTransparency || !importer.mipmapEnabled
            || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.wrapMode != wrap)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;            // alpha is what glows
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;       // the shader keeps the texels square and blends one pixel between them
            importer.wrapMode = wrap;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>A material asset with one of the two painted shaders. The tint colours what glows, as strongly as its alpha says.</summary>
    private static Material ArtMaterial(string name, string shaderName, Texture2D texture, Color tint)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogWarning("[Edenward] The shader " + shaderName + " was not found, so " + name + " is plain. Pull the repository again.");
            shader = Shader.Find("Unlit/Texture");
        }
        string file = Folder + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(file);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, file);
        }
        m.shader = shader;
        m.mainTexture = texture;
        if (m.HasProperty("_GlowTint")) m.SetColor("_GlowTint", tint);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>
    /// Reads an FBX into the game's own axes. Every model carries empties that mark its origin and its axes, and
    /// each mesh is rebuilt from those, so whatever an exporter or importer did to the axes, the scale or the
    /// handedness, the model stands the way it was made. mirror makes a left-handed copy; outlined adds the
    /// shared normals that the ink outline needs.
    /// </summary>
    private static WeaponModel ReadModel(string path, string name, string fileStem, bool mirror, bool outlined)
    {
        WeaponModel w = new WeaponModel();
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[Edenward] " + path + " was not found, so " + name + " is empty. Pull the repository again.");
            return w;
        }
        if (!importer.isReadable || importer.importAnimation || importer.materialImportMode != ModelImporterMaterialImportMode.None
            || importer.meshCompression != ModelImporterMeshCompression.Off || !importer.preserveHierarchy)
        {
            importer.isReadable = true;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.importCameras = false;
            importer.importLights = false;
            importer.preserveHierarchy = true;
            importer.SaveAndReimport();
        }
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (model == null)
        {
            Debug.LogError("[Edenward] " + path + " could not be read. Send this line to Claude.");
            return w;
        }

        // the markers give the model's own axes, wherever the import left them
        Dictionary<string, Vector3> found = new Dictionary<string, Vector3>();
        string mark = name + "_Mark_";
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith(mark)) found[t.name.Substring(mark.Length)] = t.position;
        }
        Matrix4x4 toModel = Matrix4x4.identity;
        if (found.ContainsKey("AxisO") && found.ContainsKey("AxisX") && found.ContainsKey("AxisY") && found.ContainsKey("AxisZ"))
        {
            Vector3 o = found["AxisO"];
            Matrix4x4 axes = Matrix4x4.identity;
            axes.SetColumn(0, (Vector4)(found["AxisX"] - o));
            axes.SetColumn(1, (Vector4)(found["AxisY"] - o));
            axes.SetColumn(2, (Vector4)(found["AxisZ"] - o));
            axes.SetColumn(3, new Vector4(o.x, o.y, o.z, 1f));
            toModel = axes.inverse;
        }
        else Debug.LogWarning("[Edenward] " + path + " has lost its axis markers, so " + name + " may point the wrong way. Send this line to Claude.");
        Matrix4x4 flip = mirror ? Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) : Matrix4x4.identity;
        foreach (KeyValuePair<string, Vector3> pair in found) w.marks[pair.Key] = flip.MultiplyPoint3x4(toModel.MultiplyPoint3x4(pair.Value));

        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh source = filter.sharedMesh;
            if (source == null || !filter.name.StartsWith(name + "_")) continue;
            string part = filter.name.Substring(name.Length + 1);
            Matrix4x4 place = flip * toModel * filter.transform.localToWorldMatrix;
            Vector3 pivot = place.MultiplyPoint3x4(Vector3.zero);
            w.meshes[part] = InkedMesh(source, place, pivot, Folder + "/" + fileStem + "_" + part + (mirror ? "_Off" : "") + ".asset", outlined);
            w.pivots[part] = pivot;
        }
        return w;
    }

    /// <summary>A character's model, with the ink outline: an enemy from Art/Wardens or a person from Art/People. Read once a build.</summary>
    private static WeaponModel Character(string folder, string prefix, string name, string skin)
    {
        string key = prefix + name + skin;
        WeaponModel w;
        if (artRead.TryGetValue(key, out w)) return w;
        // a skin is the same model with another painting of its texture
        WeaponModel plain;
        if (skin.Length > 0)
        {
            plain = Character(folder, prefix, name, "");
            w = new WeaponModel();
            w.meshes = plain.meshes;
            w.pivots = plain.pivots;
            w.marks = plain.marks;
        }
        else w = ReadModel(ArtRoot + folder + "/" + prefix + name + ".fbx", name, prefix + name, false, true);
        w.material = ArtMaterial(key, "Edenward/Inked", ArtTexture(ArtRoot + folder + "/" + prefix + name + (skin.Length > 0 ? "_" + skin : "") + ".png", TextureWrapMode.Clamp), NoTint);
        // a body 2 to 10 m tall, seen from across a field: a finer line for its size than a weapon in the hand
        if (w.material.HasProperty("_InkMax")) w.material.SetFloat("_InkMax", 0.03f);
        artRead[key] = w;
        return w;
    }

    /// <summary>Which folder a kit is in.</summary>
    private static string KitFolder(string kit)
    {
        if (kit == "Outlaw" || kit == "Ashcloak" || kit == "OldEden") return "Battlefield";
        if (kit == "BayYard" || kit == "Bay" || kit == "Landing" || kit == "Door" || kit == "Shapes") return "Bay";
        return "Arenas";
    }

    /// <summary>A kit: many pieces that share one texture. Read once a build.</summary>
    private static WeaponModel Kit(string kit)
    {
        WeaponModel w;
        if (artRead.TryGetValue("Kit_" + kit, out w)) return w;
        string stem = ArtRoot + KitFolder(kit) + "/EwKit_" + kit;
        // the Landing's posts and stations are things to use, so they carry the outline
        bool outlined = kit == "Landing";
        w = ReadModel(stem + ".fbx", kit, "Kit_" + kit, false, outlined);
        w.material = ArtMaterial("Kit_" + kit, outlined ? "Edenward/Inked" : "Edenward/Scenery", ArtTexture(stem + ".png", TextureWrapMode.Clamp), NoTint);
        artRead["Kit_" + kit] = w;
        return w;
    }

    /// <summary>A kit's material with its glow in another colour.</summary>
    private static Material Glow(string kit, string name, Color colour)
    {
        Material m;
        if (artPaint.TryGetValue(name, out m)) return m;
        Kit(kit);
        m = ArtMaterial(name, kit == "Landing" ? "Edenward/Inked" : "Edenward/Scenery", ArtTexture(ArtRoot + KitFolder(kit) + "/EwKit_" + kit + ".png", TextureWrapMode.Clamp), new Color(colour.r, colour.g, colour.b, 1f));
        artPaint[name] = m;
        return m;
    }

    /// <summary>A painted tile's material, for floors and the ground.</summary>
    private static Material Ground(string tile)
    {
        Material m;
        if (artPaint.TryGetValue("Tile_" + tile, out m)) return m;
        m = ArtMaterial("Tile_" + tile, "Edenward/Scenery", ArtTexture(ArtRoot + "Tiles/EwTile_" + tile + ".png", TextureWrapMode.Repeat), NoTint);
        artPaint["Tile_" + tile] = m;
        return m;
    }

    // =====================================================================================
    // placing
    // =====================================================================================

    private static GameObject Shown(Transform under, string name, Mesh mesh, Material material)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.layer = BodyLayer;
        if (mesh == null) return go;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    /// <summary>
    /// Puts one piece of a kit in the scene: where, turned how (degrees) and how big. It has no collider and casts
    /// no shadow. While partsStatic is on it is marked for static batching, which is right for all that never moves.
    /// </summary>
    private static GameObject Put(Transform under, string kit, string piece, string name, Vector3 at, Vector3 turn, Vector3 size)
    {
        WeaponModel k = Kit(kit);
        Mesh mesh;
        if (!k.meshes.TryGetValue(piece, out mesh)) Debug.LogWarning("[Edenward] The kit " + kit + " has no piece called " + piece + ". Send this line to Claude.");
        GameObject go = Shown(under, name, mesh, k.material);
        go.transform.localPosition = at;
        go.transform.localRotation = Quaternion.Euler(turn);
        go.transform.localScale = size;
        if (partsStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    private static GameObject Put(Transform under, string kit, string piece, string name, Vector3 at, float yaw, float size)
    {
        return Put(under, kit, piece, name, at, new Vector3(0f, yaw, 0f), new Vector3(size, size, size));
    }

    /// <summary>
    /// A piece in a round room, by the angle it stands at (from the north), how far out and how high. Its x lies
    /// along the wall and its z points outward, so a kit's props face the middle with their -z side.
    /// </summary>
    private static GameObject Prop(Transform arena, string kit, string piece, string name, float angle, float radius, float y, Vector3 size)
    {
        float rad = angle * Mathf.Deg2Rad;
        return Put(arena, kit, piece, name, new Vector3(Mathf.Sin(rad) * radius, y, Mathf.Cos(rad) * radius), new Vector3(0f, angle, 0f), size);
    }

    private static GameObject Prop(Transform arena, string kit, string piece, string name, float angle, float radius)
    {
        return Prop(arena, kit, piece, name, angle, radius, 0f, Vector3.one);
    }

    /// <summary>Sixteen of a kit's wall pieces close a round room. The seams between them stand at every 22.5 degrees from the north, so a door there has flat wall behind it.</summary>
    private static void RoundWall(Transform room, string kit, string piece)
    {
        for (int k = 0; k < 16; k++) Put(room, kit, piece, piece + "_" + k.ToString("00"), Vector3.zero, k * 22.5f + 11.25f, 1f);
    }

    /// <summary>
    /// A round room's floor: a slab to stand on, and 8 m painted tiles on the Default layer, which telegraphs are
    /// drawn on. A tile is laid if any of it is inside the wall. striped lays the two paintings in rows, as a
    /// field is furrowed; otherwise they lie like a chequerboard.
    /// </summary>
    private static void RoundFloor(Transform room, float radius, string tileA, string tileB, bool striped)
    {
        GameObject slab = new GameObject("FloorCollider");
        slab.transform.SetParent(room, false);
        slab.layer = 0;
        BoxCollider box = slab.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, -1f, 0f);
        box.size = new Vector3(radius * 2f + 24f, 2f, radius * 2f + 24f);
        GameObject floor = new GameObject("Floor");
        floor.transform.SetParent(room, false);
        int reach = Mathf.CeilToInt(radius / 8f);
        for (int iz = -reach; iz <= reach; iz++)
        {
            for (int ix = -reach; ix <= reach; ix++)
            {
                float nearX = Mathf.Max(Mathf.Abs(ix * 8f) - 4f, 0f);
                float nearZ = Mathf.Max(Mathf.Abs(iz * 8f) - 4f, 0f);
                if (nearX * nearX + nearZ * nearZ >= (radius + 0.6f) * (radius + 0.6f)) continue;
                bool first = striped ? (ix & 1) == 0 : ((ix + iz) & 1) == 0;
                FloorTile(floor.transform, "Tile_" + (ix + reach).ToString("00") + "_" + (iz + reach).ToString("00"), first ? tileA : tileB, new Vector3(ix * 8f, 0f, iz * 8f));
            }
        }
    }

    /// <summary>One 8 m floor tile that telegraphs are drawn on. It is not batched: a projector redraws a whole batch, and one tile is cheap.</summary>
    private static GameObject FloorTile(Transform under, string name, string tile, Vector3 at)
    {
        if (floorTile == null)
        {
            string path = Folder + "/FloorTile.asset";
            floorTile = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool made = floorTile == null;
            if (made) floorTile = new Mesh();
            else floorTile.Clear();
            floorTile.name = "FloorTile";
            floorTile.vertices = new Vector3[] { new Vector3(-4f, 0f, -4f), new Vector3(-4f, 0f, 4f), new Vector3(4f, 0f, 4f), new Vector3(4f, 0f, -4f) };
            floorTile.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
            floorTile.normals = new Vector3[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            floorTile.colors = new Color[] { Color.white, Color.white, Color.white, Color.white };
            floorTile.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            floorTile.RecalculateBounds();
            if (made) AssetDatabase.CreateAsset(floorTile, path);
            else EditorUtility.SetDirty(floorTile);
        }
        GameObject go = Shown(under, name, floorTile, Ground(tile));
        go.layer = 0;
        go.transform.localPosition = at;
        go.GetComponent<MeshRenderer>().receiveShadows = true;
        return go;
    }

    /// <summary>Keeps a mesh in the asset of the arena being built.</summary>
    private static void KeepMesh(Mesh mesh)
    {
        if (AssetDatabase.LoadMainAssetAtPath(ShellAsset) == null) AssetDatabase.CreateAsset(mesh, ShellAsset);
        else AssetDatabase.AddObjectToAsset(mesh, ShellAsset);
    }

    /// <summary>The unseen wall that keeps players in a round room, on the Default layer.</summary>
    private static void KeepIn(Transform room, string name, float radius, float top)
    {
        GameObject keep = new GameObject("WallCollider");
        keep.transform.SetParent(room, false);
        keep.layer = 0;
        Mesh mesh = Shell(name, radius, -1f, radius, top, 32);
        KeepMesh(mesh);
        keep.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    /// <summary>A muzzle flash: a comic-book burst, one metre across, in one flat colour. EwCombat and EwVanguard grow it from nothing.</summary>
    private static GameObject FlashShape(Transform under, Material material)
    {
        Mesh mesh;
        Kit("Shapes").meshes.TryGetValue("Burst", out mesh);
        return Shown(under, "Flash", mesh, material);
    }

    /// <summary>The lit pad where a player is reprinted.</summary>
    private static void ReprintPad(Transform post, float y)
    {
        Put(post, "Landing", "Pad", "Pad", new Vector3(0f, y, 0f), 0f, 1f);
    }

    /// <summary>A post to use, 1.1 m high: PostSwitch, PostReset, PostTablet or PostKey.</summary>
    private static void LandingPost(Transform under, string piece)
    {
        Put(under, "Landing", piece, "Post", Vector3.zero, 0f, 1f);
    }

    // =====================================================================================
    // enemies and people
    // =====================================================================================

    /// <summary>Which model a kind of enemy wears.</summary>
    private static string EnemyModel(int kind)
    {
        switch (kind)
        {
            case EwEnemyTable.MOWER: return "Mower";
            case EwEnemyTable.PRUNER: return "Pruner";
            case EwEnemyTable.SPRINKLER: return "Sprinkler";
            case EwEnemyTable.GROUNDSKEEPER: return "Groundskeeper";
            case EwEnemyTable.HARVESTER: return "Harvester";
            case EwEnemyTable.LEDGER: return "Ledger";
            case EwEnemyTable.LAPSE: return "Lapse";
            case EwEnemyTable.STEWARD_STONE: return "StewardStone";
            case EwEnemyTable.STEWARD_EMBER: return "StewardEmber";
            case EwEnemyTable.STEWARD_TIDE: return "StewardTide";
            case EwEnemyTable.STEWARD_GALE: return "StewardGale";
            case EwEnemyTable.STEWARD_BLOOM: return "StewardBloom";
            case EwEnemyTable.STEWARD_REASON: return "StewardReason";
            case EwEnemyTable.BLOOM_ESSENCE: return "BloomEssence";
            case EwEnemyTable.ROOTROT: return "Rootrot";
            case EwEnemyTable.ROT_PARASITE: return "RotParasite";
            case EwEnemyTable.ROT_RAVAGER: return "RotRavager";
            case EwEnemyTable.ROT_MAULER: return "RotMauler";
            case EwEnemyTable.FORECASTER: return "Forecaster";
            case EwEnemyTable.WEATHER_STATION: return "WeatherStation";
            case EwEnemyTable.UNFILING: return "Unfiling";
            case EwEnemyTable.FILING_PILLAR: return "FilingPillar";
            case EwEnemyTable.DATA_DEVOURER: return "DataDevourer";
            case EwEnemyTable.WELLKEEPER: return "Wellkeeper";
            case EwEnemyTable.SAND_REAPER: return "SandReaper";
            case EwEnemyTable.PROCTOR: return "Proctor";
            case EwEnemyTable.HOLO_HAND: return "HoloHand";
            case EwEnemyTable.DUNE_STALKER: return "DuneStalker";
            case EwEnemyTable.FROST_BOULDER: return "FrostBoulder";
            case EwEnemyTable.FROSTBINDER: return "Frostbinder";
            case EwEnemyTable.INDEXER: return "Indexer";
            case EwEnemyTable.REDACTOR: return "Redactor";
            case EwEnemyTable.GRAND_REDACTOR: return "GrandRedactor";
            case EwEnemyTable.SEED_HOUND: return "SeedHound";
            case EwEnemyTable.BROOD_MATRON: return "BroodMatron";
            case EwEnemyTable.TILT_CONSTRUCT: return "TiltConstruct";
            case EwEnemyTable.MEMORY_PROBE: return "MemoryProbe";
            case EwEnemyTable.DAMAGED_MOWER: return "DamagedMower";
            case EwEnemyTable.DAMAGED_PRUNER: return "DamagedPruner";
            case EwEnemyTable.DAMAGED_GROUNDSKEEPER: return "DamagedGroundskeeper";
            case EwEnemyTable.FIELD_WARDEN: return "FieldWarden";
        }
        return "Mower";
    }

    /// <summary>How much bigger than its model a kind stands, so that every body is the size its radius and reach were balanced on.</summary>
    private static float EnemySize(int kind)
    {
        switch (kind)
        {
            case EwEnemyTable.GROUNDSKEEPER: return 1.65f;
            case EwEnemyTable.DAMAGED_GROUNDSKEEPER: return 1.5f;
            case EwEnemyTable.HARVESTER: return 2.8f;
            case EwEnemyTable.ROOTROT: return 2.8f;
            case EwEnemyTable.WELLKEEPER: return 2.4f;
            case EwEnemyTable.GRAND_REDACTOR: return 1.9f;
            case EwEnemyTable.BROOD_MATRON: return 1.4f;
            case EwEnemyTable.REDACTOR: return 1.3f;
            case EwEnemyTable.TILT_CONSTRUCT: return 1.3f;
            case EwEnemyTable.HOLO_HAND: return 1.3f;
            case EwEnemyTable.FROST_BOULDER: return 1.15f;
            case EwEnemyTable.SAND_REAPER: return 1.1f;
            case EwEnemyTable.PROCTOR: return 1.5f;
            case EwEnemyTable.UNFILING: return 1.8f;
            case EwEnemyTable.FORECASTER: return 1.3f;
        }
        return 1f;
    }

    /// <summary>An enemy in the scene: its own object on the ground at (x, z), and under it a Body, which squashes when it is hit, with the model in it.</summary>
    private static GameObject EnemyBody(Transform under, string name, int kind, float x, float z)
    {
        Transform body = WardenRoot(under, name, x, z);
        float size = EnemySize(kind);
        body.localScale = new Vector3(size, size, size);
        WeaponModel w = Character("Wardens", "EwWarden_", EnemyModel(kind), "");
        Mesh mesh;
        w.meshes.TryGetValue("Body", out mesh);
        GameObject go = Shown(body, "Model", mesh, w.material);
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        if (r != null) r.lightProbeUsage = LightProbeUsage.BlendProbes;
        return body.parent.gameObject;
    }

    /// <summary>Someone to talk to, facing south, where the words over their head are read from.</summary>
    private static void PersonBody(Transform under, string who)
    {
        WeaponModel w = Character("People", "EwPerson_", who, "");
        Mesh mesh;
        w.meshes.TryGetValue("Body", out mesh);
        GameObject go = Shown(under, "Body", mesh, w.material);
        go.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
    }
}
