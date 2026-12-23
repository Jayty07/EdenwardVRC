using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// The part of Edenward > Build proving ground that puts the modelled weapons in the players' hands
/// (code drop 49). The models are made in Blender by Tools/art/make_weapons.py and come as one FBX and
/// one 128 px texture each in Assets/Edenward/Art/Weapons.
///
/// The models are not used as Unity imports them. Each carries empties that mark its own origin and
/// axes, and this file rebuilds every mesh from those: whatever an FBX exporter or importer did to the
/// axes, the scale or the handedness, the grip ends up at the origin with the muzzle along +Z. While it
/// is there it does three more things: gives every facet its own flat normal, works out the shared
/// normals the ink outline needs, and makes the mirrored copy for the other hand, so that a pair of
/// weapons is a pair and the odd part of each is on the outside.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const string WeaponArt = "Assets/Edenward/Art/Weapons/EwWeapon_";

    /// <summary>A model read back into the game's axes: its meshes by part name, their pivots, and its markers.</summary>
    private class WeaponModel
    {
        public Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        public Dictionary<string, Vector3> pivots = new Dictionary<string, Vector3>();
        public Dictionary<string, Vector3> marks = new Dictionary<string, Vector3>();
        public Material material;
    }

    private static Material WeaponMaterial(string model, string name, Color tint)
    {
        string path = WeaponArt + model + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) Debug.LogWarning("[Edenward] " + path + " was not found, so that weapon has no texture. Pull the repository again.");
        else if (importer.filterMode != FilterMode.Bilinear || importer.alphaIsTransparency || !importer.mipmapEnabled
            || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;            // alpha is what glows
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;       // the shader keeps the texels square and blends one pixel between them
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
        Shader shader = Shader.Find("Edenward/Inked");
        if (shader == null)
        {
            Debug.LogWarning("[Edenward] The shader Edenward/Inked was not found, so the weapons are plain. Pull the repository again.");
            shader = Shader.Find("Unlit/Texture");
        }
        string file = Folder + "/Weapon_" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(file);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, file);
        }
        m.shader = shader;
        m.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (m.HasProperty("_GlowTint")) m.SetColor("_GlowTint", tint);
        m.enableInstancing = true;                           // the chain's forty teeth are two meshes
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>Reads a weapon's FBX into the game's own axes. mirror makes the left-handed copy.</summary>
    private static WeaponModel LoadWeapon(string name, bool mirror)
    {
        WeaponModel w = new WeaponModel();
        w.material = WeaponMaterial(name, name, new Color(1f, 1f, 1f, 0f));
        string path = WeaponArt + name + ".fbx";
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError("[Edenward] " + path + " was not found, so the " + name + " is empty. Pull the repository again.");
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
        Matrix4x4 toWeapon = Matrix4x4.identity;
        if (found.ContainsKey("AxisO") && found.ContainsKey("AxisX") && found.ContainsKey("AxisY") && found.ContainsKey("AxisZ"))
        {
            Vector3 o = found["AxisO"];
            Matrix4x4 axes = Matrix4x4.identity;
            axes.SetColumn(0, (Vector4)(found["AxisX"] - o));
            axes.SetColumn(1, (Vector4)(found["AxisY"] - o));
            axes.SetColumn(2, (Vector4)(found["AxisZ"] - o));
            axes.SetColumn(3, new Vector4(o.x, o.y, o.z, 1f));
            toWeapon = axes.inverse;
        }
        else Debug.LogWarning("[Edenward] " + path + " has lost its axis markers, so the " + name + " may point the wrong way. Send this line to Claude.");
        Matrix4x4 flip = mirror ? Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)) : Matrix4x4.identity;
        foreach (KeyValuePair<string, Vector3> pair in found) w.marks[pair.Key] = flip.MultiplyPoint3x4(toWeapon.MultiplyPoint3x4(pair.Value));

        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh source = filter.sharedMesh;
            if (source == null || !filter.name.StartsWith(name + "_")) continue;
            string part = filter.name.Substring(name.Length + 1);
            Matrix4x4 place = flip * toWeapon * filter.transform.localToWorldMatrix;
            Vector3 pivot = place.MultiplyPoint3x4(Vector3.zero);
            string file = Folder + "/Weapon_" + name + "_" + part + (mirror ? "_Off" : "") + ".asset";
            w.meshes[part] = InkedMesh(source, place, pivot, file);
            w.pivots[part] = pivot;
        }
        if (!w.meshes.ContainsKey("Body")) Debug.LogError("[Edenward] " + path + " has no part called Body. Send this line to Claude.");
        return w;
    }

    /// <summary>
    /// A mesh moved into its weapon's axes round its pivot, with three corners to every triangle, flat
    /// normals, and in the fourth texture coordinate the average normal at each point for the outline.
    /// </summary>
    private static Mesh InkedMesh(Mesh source, Matrix4x4 place, Vector3 pivot, string file)
    {
        Vector3[] points = source.vertices;
        Vector2[] uv = source.uv;
        Color[] colours = source.colors;
        int[] corners = source.triangles;
        bool turned = place.determinant < 0f;                // a mirrored model is inside out until its triangles turn round
        int n = corners.Length;
        Vector3[] at = new Vector3[n];
        Vector2[] tex = new Vector2[n];
        Color[] paint = new Color[n];
        Vector3[] flat = new Vector3[n];
        int[] order = new int[n];
        Dictionary<Vector3Int, Vector3> shared = new Dictionary<Vector3Int, Vector3>();
        for (int t = 0; t < n; t += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int from = corners[t + (turned ? 2 - k : k)];
                at[t + k] = place.MultiplyPoint3x4(points[from]) - pivot;
                tex[t + k] = uv.Length > from ? uv[from] : Vector2.zero;
                paint[t + k] = colours.Length > from ? colours[from] : Color.white;
                order[t + k] = t + k;
            }
            // twice the triangle's area long, so a big face counts for more than a sliver
            Vector3 face = Vector3.Cross(at[t + 1] - at[t], at[t + 2] - at[t]);
            for (int k = 0; k < 3; k++)
            {
                flat[t + k] = face.normalized;
                Vector3Int key = PointKey(at[t + k]);
                Vector3 sum;
                shared.TryGetValue(key, out sum);
                shared[key] = sum + face * 1000f;
            }
        }
        List<Vector3> outward = new List<Vector3>(n);
        for (int i = 0; i < n; i++)
        {
            Vector3 sum = shared[PointKey(at[i])];
            outward.Add(sum.sqrMagnitude > 1e-12f ? sum.normalized : flat[i]);
        }
        // an asset that is already there is refilled, not replaced: the sword on the stand and the one in the
        // hand share it, and so does whatever is still in the scene from the last build
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(file);
        bool made = mesh == null;
        if (made) mesh = new Mesh();
        else mesh.Clear();
        mesh.name = System.IO.Path.GetFileNameWithoutExtension(file);
        mesh.vertices = at;
        mesh.uv = tex;
        mesh.colors = paint;
        mesh.normals = flat;
        mesh.SetUVs(3, outward);
        mesh.triangles = order;
        mesh.RecalculateBounds();
        if (made) AssetDatabase.CreateAsset(mesh, file);
        else EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>A corner's place to a twentieth of a millimetre, so corners that meet count as one.</summary>
    private static Vector3Int PointKey(Vector3 p)
    {
        return new Vector3Int(Mathf.RoundToInt(p.x * 20000f), Mathf.RoundToInt(p.y * 20000f), Mathf.RoundToInt(p.z * 20000f));
    }

    /// <summary>One part of a weapon in the scene, at its pivot. It has no collider and casts no shadow, as every held thing here.</summary>
    private static GameObject WeaponPart(WeaponModel w, string part, string name, Transform under)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        go.layer = BodyLayer;
        Vector3 pivot;
        if (w.pivots.TryGetValue(part, out pivot)) go.transform.localPosition = pivot;
        Mesh mesh;
        if (!w.meshes.TryGetValue(part, out mesh)) return go;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = w.material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.BlendProbes;
        return go;
    }

    /// <summary>An empty object at one of a model's markers. EwCombat looks for "Muzzle" to place its effects.</summary>
    private static Transform WeaponMark(WeaponModel w, string mark, Transform under)
    {
        GameObject go = new GameObject(mark);
        go.transform.SetParent(under, false);
        go.layer = BodyLayer;
        Vector3 at;
        if (w.marks.TryGetValue(mark, out at)) go.transform.localPosition = at;
        return go.transform;
    }

    /// <summary>
    /// The Gunslinger's spell revolver, held at the top of its grip and pointing along +Z. EwCombat moves
    /// it every frame, turns its cylinder one chamber for each shot, and grows the flash at the muzzle.
    /// </summary>
    private static Transform Revolver(Transform under, string name, bool offHand, Material flashMaterial, out Transform flash, out Transform drum)
    {
        WeaponModel w = LoadWeapon("Revolver", offHand);
        GameObject gun = new GameObject(name);
        gun.transform.SetParent(under, false);
        gun.layer = BodyLayer;
        WeaponPart(w, "Body", "Body", gun.transform);
        drum = WeaponPart(w, "Cylinder", "Cylinder", gun.transform).transform;
        GameObject flashObject = Body(PrimitiveType.Sphere, "Flash", gun.transform, flashMaterial);
        flashObject.transform.localPosition = w.marks.ContainsKey("Muzzle") ? w.marks["Muzzle"] : new Vector3(0f, 0.052f, 0.33f);
        flashObject.transform.localScale = Vector3.zero;
        flash = flashObject.transform;
        return gun.transform;
    }

    /// <summary>A later class's weapon that is one piece: put away until its class is in play, with its muzzle marked.</summary>
    private static GameObject HeldWeapon(string model, string name, Transform under, bool offHand)
    {
        WeaponModel w = LoadWeapon(model, offHand);
        GameObject root = GearRoot(name, under);
        WeaponPart(w, "Body", "Body", root.transform);
        WeaponMark(w, "Muzzle", root.transform);
        return root;
    }
}
