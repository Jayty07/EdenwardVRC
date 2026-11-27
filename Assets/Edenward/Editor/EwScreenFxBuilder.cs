using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The part of Edenward > Build proving ground that makes the screen effects: two large quads
/// that follow the head, one for the harm that matters most and one for the boon, drawn by the
/// Edenward/Screen Effect shader.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const int PlayerLocalLayer = 10;       // VRChat's PlayerLocal: the player's own view draws it and mirrors do not

    private static MeshRenderer ScreenQuad(Transform under, string name, Material material, float away)
    {
        GameObject quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = name;
        Object.DestroyImmediate(quad.GetComponent<Collider>());
        quad.transform.SetParent(under, false);
        // far wider than any field of view: the shader draws by the pixel's place on the screen, not by the quad's shape
        quad.transform.localPosition = new Vector3(0f, 0f, away);
        quad.transform.localScale = new Vector3(8f, 8f, 1f);
        quad.layer = PlayerLocalLayer;
        MeshRenderer renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        renderer.enabled = false;
        return renderer;
    }

    private static EwScreenFx BuildScreenFx(Transform root, EwTelegraphs telegraphs)
    {
        Shader shader = Shader.Find("Edenward/Screen Effect");
        if (shader == null)
        {
            Debug.LogWarning("[Edenward] The Edenward/Screen Effect shader was not found, so there are no screen effects. Check Assets/Edenward/Shaders/EwScreenFx.shader for an error and tell Claude.");
            return null;
        }
        EwProgramAssets.Ensure(typeof(EwScreenFx));
        string path = Folder + "/EwScreenFx.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
        EditorUtility.SetDirty(material);

        GameObject holder = new GameObject("ScreenFx");
        holder.transform.SetParent(root, false);
        holder.layer = PlayerLocalLayer;
        EwScreenFx fx = holder.AddUdonSharpComponent<EwScreenFx>();
        // the harm layer lies a little further off, so the boon's thin rim is drawn over it
        fx.harmQuad = ScreenQuad(holder.transform, "Harm", material, 0.5f);
        fx.boonQuad = ScreenQuad(holder.transform, "Boon", material, 0.49f);
        // the comfort vignette lies furthest off, so every other frame is drawn over it
        fx.comfortQuad = ScreenQuad(holder.transform, "Comfort", material, 0.51f);
        fx.telegraphs = telegraphs;
        EditorUtility.SetDirty(fx);
        return fx;
    }
}
