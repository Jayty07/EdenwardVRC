using System.Collections.Generic;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The part of Edenward > Build proving ground that builds the ability effects (design document,
/// sections 18 and 20): every look in EwFxLookTable as real Unity particle systems, a few copies
/// of each, and the voices that play the ability sounds.
///
/// The looks are data (Tools/data/fx_looks.py, baked to EwFxLookTable.cs), and this file turns
/// one row of that data into one particle system. After a build the owner can open any look
/// under the Fx object and change it in the Inspector; a rebuild puts the table's version back,
/// so a change worth keeping goes into fx_looks.py.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const string FxArt = "Assets/Edenward/Art/Fx/";
    private const string FxAudio = "Assets/Edenward/Audio/Fx/";
    private const int FxVoices = 20;         // section 20: at most 24 spatial sources play at once
    private const int FxLoopVoices = 4;

    /// <summary>A particle texture. Its channels are masks, so it is read as plain numbers, with crisp texels.</summary>
    private static Texture2D FxTexture(string key)
    {
        string path = FxArt + "EwFx_" + key + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.sRGBTexture || importer.filterMode != FilterMode.Point || importer.alphaIsTransparency
            || importer.textureCompression != TextureImporterCompression.Uncompressed || importer.wrapMode != TextureWrapMode.Clamp)
        {
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// <summary>
    /// A particle material: one for each texture, each shader and each of two places in the draw
    /// order. Ground sprites draw before the telegraphs, so a telegraph is always on top of them;
    /// everything in the air draws after, so the shape on the ground never paints over a spark.
    /// </summary>
    private static Material FxMaterial(string key, int blend, bool ground, Dictionary<string, Material> made)
    {
        string name = "EwFx_" + key + (blend == 0 ? "_add" : "_cut") + (ground && blend == 0 ? "_ground" : "");
        Material material;
        if (made.TryGetValue(name, out material)) return material;
        Shader shader = Shader.Find(blend == 0 ? "Edenward/Particle Additive" : "Edenward/Particle Dithered");
        if (shader == null) return null;
        string path = Folder + "/" + name + ".mat";
        material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.mainTexture = FxTexture(key);
        material.SetColor("_Tint", Color.white);
        material.SetColor("_Core", Color.white);
        if (blend == 0) material.renderQueue = ground ? 2990 : 3010;
        else material.renderQueue = 2470;
        EditorUtility.SetDirty(material);
        made[name] = material;
        return material;
    }

    /// <summary>
    /// The four meshes a particle can be drawn as when it has to lie on the ground or run along
    /// a line: flat (1 m square, lying down, about its middle), lane (1 m wide, 1 m long, forward
    /// from its start), fan (2 m wide, 1 m long, forward from its start) and cross (two 1 m by
    /// 1 m quads along forward, one lying and one standing, so a beam shows from every side).
    /// </summary>
    private static Mesh FxMesh(string kind)
    {
        string path = Folder + "/EwFx_" + kind + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh();
            AssetDatabase.CreateAsset(mesh, path);
        }
        mesh.Clear();
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<int> tri = new List<int>();
        if (kind == "flat") FxQuad(v, uv, tri, new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f));
        else if (kind == "lane") FxQuad(v, uv, tri, new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 1f), new Vector3(0.5f, 0f, 1f));
        else if (kind == "fan") FxQuad(v, uv, tri, new Vector3(-1f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(-1f, 0f, 1f), new Vector3(1f, 0f, 1f));
        else
        {
            FxQuad(v, uv, tri, new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 1f), new Vector3(0.5f, 0f, 1f));
            FxQuad(v, uv, tri, new Vector3(0f, -0.5f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, -0.5f, 1f), new Vector3(0f, 0.5f, 1f));
        }
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        return mesh;
    }

    /// <summary>A quad from its near left, near right, far left and far right corners. The texture's bottom is the near edge.</summary>
    private static void FxQuad(List<Vector3> v, List<Vector2> uv, List<int> tri, Vector3 nearLeft, Vector3 nearRight, Vector3 farLeft, Vector3 farRight)
    {
        int at = v.Count;
        v.Add(nearLeft);
        v.Add(nearRight);
        v.Add(farLeft);
        v.Add(farRight);
        uv.Add(new Vector2(0f, 0f));
        uv.Add(new Vector2(1f, 0f));
        uv.Add(new Vector2(0f, 1f));
        uv.Add(new Vector2(1f, 1f));
        tri.Add(at);
        tri.Add(at + 2);
        tri.Add(at + 1);
        tri.Add(at + 1);
        tri.Add(at + 2);
        tri.Add(at + 3);
    }

    private static AnimationCurve FxSizeCurve(int kind)
    {
        // flat, grow, shrink, pop, swell, pulse
        if (kind == 1) return new AnimationCurve(new Keyframe(0f, 0.45f), new Keyframe(0.5f, 0.85f), new Keyframe(1f, 1f));
        if (kind == 2) return new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        if (kind == 3) return new AnimationCurve(new Keyframe(0f, 0.2f), new Keyframe(0.25f, 1f), new Keyframe(1f, 0.55f));
        if (kind == 4) return new AnimationCurve(new Keyframe(0f, 0.3f), new Keyframe(0.4f, 0.85f), new Keyframe(1f, 1f));
        if (kind == 5) return new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.5f, 1f), new Keyframe(1f, 0.7f));
        return AnimationCurve.Constant(0f, 1f, 1f);
    }

    /// <summary>A particle's colour over its life: its heat in the colour (white is hot) and its fade in the alpha.</summary>
    private static Gradient FxGradient(int kind, float heat0, float heat1, float gain)
    {
        // fade, flash, inout, hold, blink
        GradientAlphaKey[] alpha;
        if (kind == 1) alpha = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.55f, 0.3f), new GradientAlphaKey(0f, 1f) };
        else if (kind == 2) alpha = new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.65f), new GradientAlphaKey(0f, 1f) };
        else if (kind == 3) alpha = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.75f), new GradientAlphaKey(0f, 1f) };
        else if (kind == 4) alpha = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.25f, 0.3f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) };
        else alpha = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) };
        for (int i = 0; i < alpha.Length; i++) alpha[i].alpha *= Mathf.Clamp01(gain);
        Gradient g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(new Color(heat0, heat0, heat0), 0f), new GradientColorKey(new Color(heat1, heat1, heat1), 1f) }, alpha);
        return g;
    }

    /// <summary>One row of the look table as one particle system.</summary>
    private static ParticleSystem FxPart(Transform under, string name, EwFxLookTable.Part p, Dictionary<string, Material> materials, Mesh[] meshes)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = p.loop != 0;
        main.duration = p.loop != 0 ? 1f : Mathf.Max(0.25f, Mathf.Max(p.burstAt, p.burst2At) + 0.1f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(p.lifeMin, p.lifeMax);
        main.startSpeed = new ParticleSystem.MinMaxCurve(p.speedMin, p.speedMax);
        if (p.wide != 1f)
        {
            // a mesh that is wider and no longer: across and up take the width, forward keeps the length
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(p.sizeMin * p.wide);
            main.startSizeY = new ParticleSystem.MinMaxCurve(p.sizeMin * p.wide);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(p.sizeMin);
        }
        else main.startSize = new ParticleSystem.MinMaxCurve(p.sizeMin, p.sizeMax);
        main.startRotation = new ParticleSystem.MinMaxCurve(p.rotMin * Mathf.Deg2Rad, p.rotMax * Mathf.Deg2Rad);
        main.startColor = Color.white;
        main.gravityModifier = p.gravity;
        main.simulationSpace = p.space == 0 ? ParticleSystemSimulationSpace.Local : ParticleSystemSimulationSpace.World;
        main.scalingMode = p.scale == 0 ? ParticleSystemScalingMode.Hierarchy : ParticleSystemScalingMode.Shape;
        float most = p.burstMax + p.burst2Max + p.rate * p.lifeMax;
        main.maxParticles = Mathf.CeilToInt(most * 2f) + 8;

        ParticleSystem.EmissionModule emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = p.rate;
        List<ParticleSystem.Burst> bursts = new List<ParticleSystem.Burst>();
        if (p.burstMax > 0f) bursts.Add(new ParticleSystem.Burst(p.burstAt, (short)p.burstMin, (short)p.burstMax, 1, 0.01f));
        if (p.burst2Max > 0f) bursts.Add(new ParticleSystem.Burst(p.burst2At, (short)p.burst2Min, (short)p.burst2Max, 1, 0.01f));
        emission.SetBursts(bursts.ToArray());

        // point, sphere, hemi, cone, disc, edge, box
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.enabled = p.shape != 0;
        if (p.shape != 0)
        {
            float radius = Mathf.Max(0.0001f, p.radius);
            if (p.shape == 1) shape.shapeType = ParticleSystemShapeType.Sphere;
            else if (p.shape == 2) shape.shapeType = ParticleSystemShapeType.Hemisphere;
            else if (p.shape == 3)
            {
                shape.shapeType = p.length > 0f ? ParticleSystemShapeType.ConeVolume : ParticleSystemShapeType.Cone;
                shape.angle = p.angle;
                if (p.length > 0f) shape.length = p.length;
            }
            else if (p.shape == 4 || p.shape == 5)
            {
                shape.shapeType = ParticleSystemShapeType.Circle;
                shape.arc = 360f;
            }
            else shape.shapeType = ParticleSystemShapeType.Box;
            if (p.shape != 6)
            {
                shape.radius = radius;
                shape.radiusThickness = p.shape == 5 ? 0f : Mathf.Clamp01(p.thick);
                shape.scale = new Vector3(p.scaleX, p.scaleY, p.scaleZ);
            }
            else shape.scale = new Vector3(p.boxX, p.boxY, p.boxZ);
            shape.position = new Vector3(p.posX, p.posY, p.posZ);
            shape.rotation = new Vector3(p.rotX, p.rotY, p.rotZ);
            shape.randomDirectionAmount = Mathf.Clamp01(p.wild);
            shape.sphericalDirectionAmount = Mathf.Clamp01(p.spherize);
        }

        if (p.velX != 0f || p.velY != 0f || p.velZ != 0f || p.orbit != 0f || p.radial != 0f)
        {
            ParticleSystem.VelocityOverLifetimeModule velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(p.velX);
            velocity.y = new ParticleSystem.MinMaxCurve(p.velY);
            velocity.z = new ParticleSystem.MinMaxCurve(p.velZ);
            velocity.orbitalX = new ParticleSystem.MinMaxCurve(0f);
            velocity.orbitalY = new ParticleSystem.MinMaxCurve(p.orbit);
            velocity.orbitalZ = new ParticleSystem.MinMaxCurve(0f);
            velocity.radial = new ParticleSystem.MinMaxCurve(p.radial);
        }
        if (p.drag > 0f)
        {
            ParticleSystem.LimitVelocityOverLifetimeModule limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = new ParticleSystem.MinMaxCurve(1000f);
            limit.dampen = 0f;
            limit.drag = new ParticleSystem.MinMaxCurve(p.drag);
            limit.multiplyDragByParticleSize = false;
            limit.multiplyDragByParticleVelocity = false;
        }
        if (p.spinMin != 0f || p.spinMax != 0f)
        {
            ParticleSystem.RotationOverLifetimeModule spin = ps.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(p.spinMin * Mathf.Deg2Rad, p.spinMax * Mathf.Deg2Rad);
        }
        if (p.sizeCurve != 0)
        {
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            AnimationCurve curve = FxSizeCurve(p.sizeCurve);
            if (p.sizeAxes != 0)
            {
                // across and up change; forward keeps its length, so a beam thins and does not shorten
                size.separateAxes = true;
                size.x = new ParticleSystem.MinMaxCurve(1f, curve);
                size.y = new ParticleSystem.MinMaxCurve(1f, curve);
                size.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0f, 1f, 1f));
            }
            else size.size = new ParticleSystem.MinMaxCurve(1f, curve);
        }
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        colour.color = new ParticleSystem.MinMaxGradient(FxGradient(p.alphaCurve, p.heat0, p.heat1, p.gain <= 0f ? 1f : p.gain));

        if (p.tilesX * p.tilesY > 1)
        {
            // pick, play, first
            ParticleSystem.TextureSheetAnimationModule sheet = ps.textureSheetAnimation;
            sheet.enabled = true;
            sheet.mode = ParticleSystemAnimationMode.Grid;
            sheet.numTilesX = p.tilesX;
            sheet.numTilesY = p.tilesY;
            sheet.animation = ParticleSystemAnimationType.WholeSheet;
            sheet.cycleCount = 1;
            if (p.anim == 1)
            {
                sheet.startFrame = new ParticleSystem.MinMaxCurve(0f);
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.999f));
            }
            else
            {
                sheet.startFrame = p.anim == 0 ? new ParticleSystem.MinMaxCurve(0f, 0.999f) : new ParticleSystem.MinMaxCurve(0f);
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            }
        }

        // bill, stretch, up, flat, lane, fan, cross
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = FxMaterial(p.tex, p.blend, p.ground != 0, materials);
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        renderer.minParticleSize = 0f;
        renderer.maxParticleSize = 4f;
        renderer.pivot = new Vector3(p.pivotX, p.pivotY, p.pivotZ);
        if (p.render == 0) renderer.renderMode = ParticleSystemRenderMode.Billboard;
        else if (p.render == 1)
        {
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = p.stretchLength;
            renderer.velocityScale = p.stretchSpeed;
            renderer.cameraVelocityScale = 0f;
        }
        else if (p.render == 2) renderer.renderMode = ParticleSystemRenderMode.VerticalBillboard;
        else
        {
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = meshes[p.render - 3];
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.enableGPUInstancing = false;
        }
        return ps;
    }

    /// <summary>An ability sound, as Unity should hold it: mono, ready in memory, lightly packed.</summary>
    private static AudioClip FxClip(string name)
    {
        string path = FxAudio + "EwSfx_" + name + ".ogg";
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (importer == null) return null;
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (!importer.forceToMono || settings.loadType != AudioClipLoadType.DecompressOnLoad || settings.compressionFormat != AudioCompressionFormat.ADPCM)
        {
            importer.forceToMono = true;
            importer.loadInBackground = false;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.ADPCM;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
    }

    private static AudioSource FxVoice(Transform under, string name, bool loop)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(under, false);
        AudioSource voice = go.AddComponent<AudioSource>();
        voice.playOnAwake = false;
        voice.loop = loop;
        voice.spatialBlend = 1f;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.minDistance = 2f;
        voice.maxDistance = 45f;
        voice.dopplerLevel = 0f;
        voice.priority = loop ? 160 : 120;
        return voice;
    }

    /// <summary>
    /// Builds the Fx object: every copy of every look, the voices, and the EwFx behaviour that
    /// plays them. Returns null, with a warning, when a shader is missing.
    /// </summary>
    private static EwFx BuildFx(Transform root, EwCombat combat)
    {
        if (Shader.Find("Edenward/Particle Additive") == null || Shader.Find("Edenward/Particle Dithered") == null)
        {
            Debug.LogWarning("[Edenward] A particle shader was not found, so abilities have no effects. Check Assets/Edenward/Shaders/EwParticleAdd.shader and EwParticleCut.shader for an error and tell Claude.");
            return null;
        }
        EwProgramAssets.Ensure(typeof(EwFx));
        Dictionary<string, Material> materials = new Dictionary<string, Material>();
        Mesh[] meshes = { FxMesh("flat"), FxMesh("lane"), FxMesh("fan"), FxMesh("cross") };

        GameObject holder = new GameObject("Fx");
        holder.transform.SetParent(root, false);
        List<Transform> roots = new List<Transform>();
        List<ParticleSystem> systems = new List<ParticleSystem>();
        List<Renderer> renderers = new List<Renderer>();
        int row = 0;
        int missing = 0;
        for (int look = 0; look < EwFxLookTable.LookNames.Length; look++)
        {
            int parts = EwFxLookTable.LookParts[look];
            GameObject group = new GameObject(EwFxLookTable.LookNames[look]);
            group.transform.SetParent(holder.transform, false);
            for (int copy = 0; copy < EwFxLookTable.LookCopies[look]; copy++)
            {
                GameObject one = new GameObject(EwFxLookTable.LookNames[look] + "_" + copy.ToString());
                one.transform.SetParent(group.transform, false);
                roots.Add(one.transform);
                for (int k = 0; k < parts; k++)
                {
                    EwFxLookTable.Part p = EwFxLookTable.Parts[row + k];
                    ParticleSystem ps = FxPart(one.transform, k.ToString() + "_" + p.tex, p, materials, meshes);
                    systems.Add(ps);
                    ParticleSystemRenderer renderer = ps.GetComponent<ParticleSystemRenderer>();
                    if (renderer.sharedMaterial == null || renderer.sharedMaterial.mainTexture == null) missing++;
                    renderers.Add(renderer);
                }
            }
            row += parts;
        }
        if (missing > 0) Debug.LogWarning("[Edenward] " + missing.ToString() + " particle systems have no texture. Run python3 Tools/fx/make_textures.py, let Unity import Assets/Edenward/Art/Fx, and build again.");

        GameObject voiceHolder = new GameObject("Voices");
        voiceHolder.transform.SetParent(holder.transform, false);
        AudioSource[] voices = new AudioSource[FxVoices];
        for (int i = 0; i < FxVoices; i++) voices[i] = FxVoice(voiceHolder.transform, "Voice" + i.ToString(), false);
        AudioSource[] loopVoices = new AudioSource[FxLoopVoices];
        for (int i = 0; i < FxLoopVoices; i++) loopVoices[i] = FxVoice(voiceHolder.transform, "Loop" + i.ToString(), true);
        string[] names = EwFxTable.ClipName();
        AudioClip[] clips = new AudioClip[names.Length];
        int silent = 0;
        for (int i = 0; i < names.Length; i++)
        {
            clips[i] = FxClip(names[i]);
            if (clips[i] == null) silent++;
        }
        if (silent > 0) Debug.LogWarning("[Edenward] " + silent.ToString() + " ability sounds were not found. Run python3 Tools/fx/make_sounds.py, let Unity import Assets/Edenward/Audio/Fx, and build again.");

        EwFx fx = holder.AddUdonSharpComponent<EwFx>();
        fx.combat = combat;
        fx.roots = roots.ToArray();
        fx.systems = systems.ToArray();
        fx.renderers = renderers.ToArray();
        fx.voices = voices;
        fx.loopVoices = loopVoices;
        fx.clips = clips;
        fx.builtSystems = systems.Count;
        EditorUtility.SetDirty(fx);
        return fx;
    }
}
