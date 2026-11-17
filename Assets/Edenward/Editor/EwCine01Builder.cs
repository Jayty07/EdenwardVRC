using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Builds the opening cinematic prototype in the open scene: the blockout sets, the live
/// camera, the cutscene screen and a pedestal that plays it. Everything comes from
/// EwCine01Build, which Tools/cine/bake.py writes, so running this again after a bake
/// replaces the old objects with the new ones.
///
///   EwCine01                       the pedestal, with EwCinePlayer on it
///     Pedestal
///     Screen                       a world-space canvas, 4 m wide
///       Picture, Fade, Card, CardSub, Speaker, Line, Note, Slate
///     Stage                        the hidden set, 500 m below, switched off until play
///       Camera
///       Sets/[set]/...
///
/// Most objects are Unity's own cube, sphere, cylinder and capsule. Words that stand in a
/// set, such as a sign or a stamp in the animated prologue, are 3D text. Unity draws 3D
/// text over everything else in the picture, and the shot list is written with that in mind.
/// </summary>
public static class EwCine01Builder
{
    private const string RootName = "EwCine01";
    private const string Folder = "Assets/Edenward/Generated/Cine01";
    private const int WordsFontSize = 96;          // large, so the lettering stays sharp close to the camera

    [MenuItem("Edenward/Build opening cinematic prototype")]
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

        if (!AssetDatabase.IsValidFolder("Assets/Edenward/Generated")) AssetDatabase.CreateFolder("Assets/Edenward", "Generated");
        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Edenward/Generated", "Cine01");

        Material[] mats = Materials();
        RenderTexture picture = Picture();

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build opening cinematic prototype");
        BoxCollider box = root.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.6f, 0f);
        box.size = new Vector3(0.7f, 1.2f, 0.7f);

        GameObject pedestal = Primitive(PrimitiveType.Cube, "Pedestal", root.transform, mats[MatIndex("stone")]);
        pedestal.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        pedestal.transform.localScale = new Vector3(0.7f, 1.2f, 0.7f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        BuildScreen(root.transform, picture, font);
        int objects = BuildStage(root.transform, mats, picture, font);

        root.transform.SetPositionAndRotation(at, facing);

        string added = "EwCinePlayer is on " + RootName + ".";
        try
        {
            EwProgramAssets.Ensure(typeof(EwCinePlayer));
            root.AddUdonSharpComponent<EwCinePlayer>();
        }
        catch (System.Exception e)
        {
            added = "EwCinePlayer could not be added automatically (" + e.Message + "). Select " + RootName
                + " and add the EwCinePlayer component by hand.";
            Debug.LogWarning("[Edenward] " + added);
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Edenward] Opening cinematic prototype built: " + objects + " objects in " + EwCine01Data.SetNames().Length
            + " sets, " + mats.Length + " materials. " + added + " Press Play and interact with the pedestal.");
    }

    // ---- assets ------------------------------------------------------------
    private static Material[] Materials()
    {
        string[] names = EwCine01Build.MatName();
        Color[] colours = EwCine01Build.MatColour();
        bool[] unlit = EwCine01Build.MatUnlit();
        Material[] mats = new Material[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            string path = Folder + "/Block_" + names[i] + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(unlit[i] ? "Unlit/Color" : "Standard");
            if (m == null)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            m.color = colours[i];
            if (!unlit[i])
            {
                m.SetFloat("_Glossiness", 0f);
                m.SetFloat("_Metallic", 0f);
            }
            EditorUtility.SetDirty(m);
            mats[i] = m;
        }
        AssetDatabase.SaveAssets();
        return mats;
    }

    private static int MatIndex(string name)
    {
        string[] names = EwCine01Build.MatName();
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i] == name) return i;
        }
        return 0;
    }

    private static RenderTexture Picture()
    {
        string path = Folder + "/CinePicture.renderTexture";
        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt == null)
        {
            rt = new RenderTexture(1280, 720, 24);
            rt.antiAliasing = 4;
            rt.name = "CinePicture";
            AssetDatabase.CreateAsset(rt, path);
        }
        return rt;
    }

    // ---- the hidden set ------------------------------------------------------
    private static int BuildStage(Transform root, Material[] mats, RenderTexture picture, Font font)
    {
        GameObject stage = new GameObject("Stage");
        stage.transform.SetParent(root, false);
        stage.transform.localPosition = new Vector3(0f, -500f, 0f);

        GameObject camGo = new GameObject("Camera");
        camGo.transform.SetParent(stage.transform, false);
        Camera cam = camGo.AddComponent<Camera>();
        cam.targetTexture = picture;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 4000f;
        cam.fieldOfView = 45f;
        cam.allowHDR = false;
        cam.enabled = false;

        GameObject sets = new GameObject("Sets");
        sets.transform.SetParent(stage.transform, false);

        string[] setNames = EwCine01Data.SetNames();
        GameObject[] setRoots = new GameObject[setNames.Length];
        for (int i = 0; i < setNames.Length; i++)
        {
            setRoots[i] = new GameObject(setNames[i]);
            setRoots[i].transform.SetParent(sets.transform, false);
        }

        string[] names = EwCine01Build.NodeName();
        int[] nodeSet = EwCine01Build.NodeSet();
        int[] parent = EwCine01Build.NodeParent();
        int[] prim = EwCine01Build.NodePrim();
        int[] mat = EwCine01Build.NodeMat();
        float[] trs = EwCine01Build.NodeTrs();
        int[] textNode = EwCine01Build.TextNode();
        string[] textWords = EwCine01Build.TextWords();
        Color[] textColour = EwCine01Build.TextColour();
        float[] textHeight = EwCine01Build.TextHeight();
        int nextText = 0;                              // the words are listed in the order of the objects
        PrimitiveType[] kinds = { PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Capsule };
        Transform[] made = new Transform[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            Transform under = parent[i] < 0 ? setRoots[nodeSet[i]].transform : made[parent[i]];
            GameObject go;
            if (prim[i] < 0)
            {
                go = new GameObject(names[i]);
                go.transform.SetParent(under, false);
            }
            else if (prim[i] == 4)
            {
                go = new GameObject(names[i]);
                go.transform.SetParent(under, false);
                if (nextText < textNode.Length && textNode[nextText] == i)
                {
                    Words(go, font, textWords[nextText], textColour[nextText], textHeight[nextText]);
                    nextText++;
                }
                else
                {
                    Debug.LogWarning("[Edenward] No words are listed for " + names[i] + ". Bake again with Tools/cine/bake.py.");
                }
            }
            else
            {
                go = Primitive(kinds[prim[i]], names[i], under, mats[mat[i]]);
            }
            int o = i * 9;
            go.transform.localPosition = new Vector3(trs[o], trs[o + 1], trs[o + 2]);
            go.transform.localRotation = Quaternion.Euler(trs[o + 3], trs[o + 4], trs[o + 5]);
            go.transform.localScale = new Vector3(trs[o + 6], trs[o + 7], trs[o + 8]);
            made[i] = go.transform;
        }

        for (int i = 0; i < setRoots.Length; i++) setRoots[i].SetActive(false);
        stage.SetActive(false);
        return names.Length;
    }

    private static GameObject Primitive(PrimitiveType kind, string name, Transform under, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(kind);
        go.name = name;
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
        go.transform.SetParent(under, false);
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return go;
    }

    /// <summary>
    /// Words standing in a set. The lettering is height metres tall, measured as the font's em:
    /// a 3D text is one tenth of a metre tall for each point of font size, times its character size.
    /// </summary>
    private static void Words(GameObject go, Font font, string words, Color colour, float height)
    {
        TextMesh text = go.AddComponent<TextMesh>();
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        if (r == null) r = go.AddComponent<MeshRenderer>();
        text.font = font;
        text.fontSize = WordsFontSize;
        text.fontStyle = FontStyle.Bold;
        text.characterSize = height * 10f / WordsFontSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = colour;
        text.richText = false;
        text.text = words;
        if (font != null) r.sharedMaterial = font.material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    // ---- the cutscene screen ---------------------------------------------------
    private static void BuildScreen(Transform root, RenderTexture picture, Font font)
    {
        GameObject screen = new GameObject("Screen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        screen.transform.SetParent(root, false);
        Canvas canvas = screen.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        screen.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform canvasRect = screen.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(1600f, 900f);
        canvasRect.localScale = new Vector3(0.0025f, 0.0025f, 0.0025f);      // 4 m by 2.25 m
        canvasRect.localPosition = new Vector3(0f, 1.9f, 3.4f);

        RectTransform pic = Rect("Picture", canvasRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        RawImage raw = pic.gameObject.AddComponent<RawImage>();
        raw.texture = picture;
        raw.raycastTarget = false;

        RectTransform fade = Rect("Fade", canvasRect, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        Image fadeImage = fade.gameObject.AddComponent<Image>();
        fadeImage.color = new Color(0f, 0f, 0f, 1f);
        fadeImage.raycastTarget = false;

        Vector2 mid = new Vector2(0.5f, 0.5f);
        Vector2 bottom = new Vector2(0.5f, 0f);
        Label("Card", canvasRect, font, mid, mid, mid, new Vector2(0f, 60f), new Vector2(1400f, 150f), 104, FontStyle.Bold,
            TextAnchor.MiddleCenter, Color.white, "EDENWARD");
        Label("CardSub", canvasRect, font, mid, mid, mid, new Vector2(0f, -60f), new Vector2(1400f, 70f), 44, FontStyle.Normal,
            TextAnchor.MiddleCenter, new Color(0.9f, 0.9f, 0.9f), "Opening cinematic, blockout. Use the pedestal to play.");
        Label("Speaker", canvasRect, font, bottom, bottom, bottom, new Vector2(0f, 158f), new Vector2(1400f, 44f), 30, FontStyle.Bold,
            TextAnchor.MiddleCenter, Color.white, "");
        Label("Line", canvasRect, font, bottom, bottom, bottom, new Vector2(0f, 30f), new Vector2(1460f, 126f), 40, FontStyle.Normal,
            TextAnchor.UpperCenter, Color.white, "");
        Label("Note", canvasRect, font, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(34f, -28f),
            new Vector2(900f, 44f), 28, FontStyle.Italic, TextAnchor.UpperLeft, new Color(0.92f, 0.88f, 0.74f), "");
        Label("Slate", canvasRect, font, Vector2.one, Vector2.one, Vector2.one, new Vector2(-34f, -28f), new Vector2(1200f, 84f), 26,
            FontStyle.Normal, TextAnchor.UpperRight, Color.white, "");
    }

    private static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    private static void Label(string name, Transform parent, Font font, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 position, Vector2 size, int fontSize, FontStyle style, TextAnchor anchor, Color colour, string words)
    {
        RectTransform rt = Rect(name, parent, anchorMin, anchorMax, pivot, position, size);
        Text text = rt.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = anchor;
        text.color = colour;
        text.text = words;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.supportRichText = false;
        text.raycastTarget = false;
        Outline outline = rt.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);
    }
}
