using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Builds the opening cinematic prototype in the open scene: the blockout sets, the live
/// camera, the cutscene screen, the black room the player watches from, and a pedestal
/// that plays it. Everything comes from
/// EwCine01Build, which Tools/cine/bake.py writes, so running this again after a bake
/// replaces the old objects with the new ones.
///
///   EwCine01                       the pedestal, with EwCinePlayer on it
///     Pedestal
///     Screen                       a world-space canvas, 4 m wide
///       Picture, Fade, Card, CardSub, Speaker, Line, Note, Slate, Hint
///     Stage                        the hidden set, 500 m below, switched off until play
///       Camera
///       Sets/[set]/...
///     Room                         the black room, 250 m above, switched off until play
///       Floor, Ceiling, four walls, Seat, ScreenSpot
///       SkipButton                 a low post with a button, with EwCineSkipButton on it
///     Blind                        the fade: a black sphere that follows the player's head
///
/// The room sits above the pedestal and not beside the stage, because VRChat respawns a
/// player who goes below the scene descriptor's respawn height. Move the Room object to
/// suit the world: the player uses wherever it stands as the first room, and raises it for
/// each further player. Keep the space above it empty, and keep it out of the stage
/// camera's sight: Tools/cine/check_room.py checks that for the place it is built in.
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
    private const float StageDepth = 500f;         // how far below the pedestal the hidden set is built
    private const float RoomHeight = 250f;         // how far above the pedestal the black room is built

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
        GameObject skipButton = BuildRoom(root.transform, font);
        BuildBlind(root.transform);

        root.transform.SetPositionAndRotation(at, facing);

        string added = "EwCinePlayer is on " + RootName + " and EwCineSkipButton is on Room/SkipButton.";
        try
        {
            EwProgramAssets.Ensure(typeof(EwCinePlayer));
            EwProgramAssets.Ensure(typeof(EwCineSkipButton));
            EwCinePlayer player = root.AddUdonSharpComponent<EwCinePlayer>();
            EwCineSkipButton button = skipButton.AddUdonSharpComponent<EwCineSkipButton>();
            button.player = player;
            EditorUtility.SetDirty(button);
            // the class jumps leave jump alone while the cinematic plays, so it only skips
            EwMotion motion = Object.FindObjectOfType<EwMotion>();
            if (motion != null)
            {
                motion.cine = player;
                EditorUtility.SetDirty(motion);
            }
        }
        catch (System.Exception e)
        {
            added = "The scripts could not be added automatically (" + e.Message + "). Select " + RootName
                + " and add EwCinePlayer by hand, then add EwCineSkipButton to Room/SkipButton and drag " + RootName
                + " into its Player field.";
            Debug.LogWarning("[Edenward] " + added);
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Edenward] Opening cinematic prototype built: " + objects + " objects in " + EwCine01Data.SetNames().Length
            + " sets, " + mats.Length + " materials, and the black room " + RoomHeight + " m above the pedestal, with its Skip button and the fade. " + added
            + " Press Play and interact with the pedestal.");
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
        stage.transform.localPosition = new Vector3(0f, -StageDepth, 0f);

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

    // ---- the black room --------------------------------------------------------
    /// <summary>
    /// A closed, unlit black box with a floor to stand on. EwCinePlayer sends the player to Seat,
    /// facing ScreenSpot, and moves the screen to ScreenSpot while the cinematic plays.
    /// Inside it is 12 m wide, 14 m long and 6 m high. The parts keep their colliders.
    /// Returns the Skip button, which still needs its script.
    /// </summary>
    private static GameObject BuildRoom(Transform root, Font font)
    {
        string path = Folder + "/Cine_Room.mat";
        Material black = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Unlit/Color");
        if (black == null)
        {
            black = new Material(shader);
            AssetDatabase.CreateAsset(black, path);
        }
        black.shader = shader;
        black.color = Color.black;
        EditorUtility.SetDirty(black);

        GameObject room = new GameObject("Room");
        room.transform.SetParent(root, false);
        room.transform.localPosition = new Vector3(0f, RoomHeight, 0f);

        RoomPart("Floor", room.transform, black, new Vector3(0f, -0.5f, 1f), new Vector3(12.4f, 1f, 14.4f));
        RoomPart("Ceiling", room.transform, black, new Vector3(0f, 6.5f, 1f), new Vector3(12.4f, 1f, 14.4f));
        RoomPart("WallFront", room.transform, black, new Vector3(0f, 3f, 8.1f), new Vector3(12.4f, 6f, 0.2f));
        RoomPart("WallBack", room.transform, black, new Vector3(0f, 3f, -6.1f), new Vector3(12.4f, 6f, 0.2f));
        RoomPart("WallLeft", room.transform, black, new Vector3(-6.1f, 3f, 1f), new Vector3(0.2f, 6f, 14.4f));
        RoomPart("WallRight", room.transform, black, new Vector3(6.1f, 3f, 1f), new Vector3(0.2f, 6f, 14.4f));

        // where the player stands, facing the screen, and where the screen goes: the same 3.4 m apart as at the pedestal
        GameObject seat = new GameObject("Seat");
        seat.transform.SetParent(room.transform, false);
        GameObject spot = new GameObject("ScreenSpot");
        spot.transform.SetParent(room.transform, false);
        spot.transform.localPosition = new Vector3(0f, 1.9f, 3.4f);

        GameObject skipButton = BuildSkipButton(room.transform, font);

        room.SetActive(false);
        return skipButton;
    }

    /// <summary>
    /// The Skip button: a low post to the right of where the player stands, 1.2 m away, with a
    /// dim button on top and the word SKIP. It is kept dark so that the screen stays the only
    /// bright thing in the room, and it sits below the line of sight to the screen.
    /// </summary>
    private static GameObject BuildSkipButton(Transform room, Font font)
    {
        Material post = FlatMaterial("Cine_SkipPost", new Color(0.05f, 0.05f, 0.06f));
        Material cap = FlatMaterial("Cine_SkipCap", new Color(0.55f, 0.2f, 0.1f));

        GameObject button = new GameObject("SkipButton");
        button.transform.SetParent(room, false);
        button.transform.localPosition = new Vector3(0.8f, 0f, 0.9f);
        button.transform.localRotation = Quaternion.Euler(0f, 222f, 0f);     // its front faces the player
        BoxCollider box = button.AddComponent<BoxCollider>();                // what the player points at and clicks
        box.center = new Vector3(0f, 0.5f, 0f);
        box.size = new Vector3(0.34f, 1.0f, 0.34f);

        GameObject postGo = Primitive(PrimitiveType.Cube, "Post", button.transform, post);
        postGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
        postGo.transform.localScale = new Vector3(0.3f, 0.9f, 0.3f);
        GameObject capGo = Primitive(PrimitiveType.Cylinder, "Cap", button.transform, cap);
        capGo.transform.localPosition = new Vector3(0f, 0.92f, 0f);
        capGo.transform.localScale = new Vector3(0.2f, 0.02f, 0.2f);

        GameObject label = new GameObject("Label");
        label.transform.SetParent(button.transform, false);
        label.transform.localPosition = new Vector3(0f, 0.72f, 0.155f);
        label.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);      // 3D text reads from behind its forward axis
        Words(label, font, "SKIP", new Color(0.8f, 0.42f, 0.28f), 0.07f);
        return button;
    }

    /// <summary>
    /// The fade. A sphere that EwCinePlayer keeps around the player's head and turns from clear
    /// to black. It uses Unity's own text shader, which draws over everything, takes its
    /// transparency from the colour, and is seen from inside as well as outside.
    /// </summary>
    private static void BuildBlind(Transform root)
    {
        string path = Folder + "/Cine_Blind.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("GUI/Text Shader");
        if (shader == null)
        {
            Debug.LogWarning("[Edenward] Unity's text shader was not found, so the Blind was not built and the cinematic will cut without fades.");
            return;
        }
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.color = new Color(0f, 0f, 0f, 0f);
        m.renderQueue = 4900;                    // after everything else, the screen and its words included
        EditorUtility.SetDirty(m);

        GameObject blind = Primitive(PrimitiveType.Sphere, "Blind", root, m);
        blind.transform.localScale = new Vector3(2f, 2f, 2f);      // 1 m around the head
        blind.SetActive(false);
    }

    private static Material FlatMaterial(string name, Color colour)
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

    private static void RoomPart(string name, Transform under, Material material, Vector3 position, Vector3 size)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);      // keeps its box collider: the player stands on it
        go.name = name;
        go.transform.SetParent(under, false);
        go.transform.localPosition = position;
        go.transform.localScale = size;
        MeshRenderer r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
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
        Vector2 top = new Vector2(0.5f, 1f);
        Label("Hint", canvasRect, font, top, top, top, new Vector2(0f, -118f), new Vector2(900f, 40f), 28, FontStyle.Italic,
            TextAnchor.UpperCenter, new Color(0.85f, 0.85f, 0.85f), "");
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
