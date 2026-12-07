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
///     Ground                 a low-poly field, 64 m wide: flat on the west side, rolling on
///                            the east side, and a slope of exactly 45 degrees along the north.
///                            South of the dummies it runs on, flat, as the Warden yard: 190 m in all
///     Yard, PlayerState      the enemies the master runs, and each player's synced state (EwEnemyBuilder)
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
public static partial class EwProvingGroundBuilder
{
    private const string RootName = "EwProvingGround";
    private const string Folder = "Assets/Edenward/Generated/ProvingGround";
    private const string Art = "Assets/Edenward/Art/Telegraphs";

    private const float Grid = 2f;                 // metres between the ground's vertices
    private const int CellsX0 = -16;               // the field runs from x = -32 ...
    private const int CellsX1 = 16;                // ... to x = 32
    private const int CellsZ0 = -95;               // and from z = -190, past the Granary's gate at the far end of the Warden yard ...
    private const int CellsZ1 = 20;                // ... to z = 40

    private const float ProjectorHeight = 20f;     // how far above a telegraph its projector hangs
    private const int GroundTile = 4;              // the ground is drawn in tiles this many cells on a side: 8 m.
                                                   // A projector redraws every tile it touches, whole, so small tiles keep a telegraph cheap
    private const int SmallCount = 40;
    private const float SmallReach = 6.2f;         // half the side of a small projector's square: shapes up to 12 m across
    private const int LaneCount = 24;
    private const float LaneReach = 20.2f;         // half the length of a lane projector: lines up to 40 m long ...
    private const float LaneSide = 3.2f;           // ... and half its width: up to 6 m wide
    private const int LargeCount = 16;
    private const float LargeReach = 16.2f;        // shapes up to 32 m across, such as a 16 m ring
    private const int ReceivingLayers = (1 << 0) | (1 << 11);     // Default and Environment
    private const float SideInset = 84f;           // how far each side of the display sits in from the screen's edge, in the layout's pixels
    private const int BodyLayer = 17;              // Walkthrough: drawn as usual, never painted by a projector

    [MenuItem("Edenward/Build proving ground")]
    public static void Build()
    {
        menu = null;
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
        Texture[] edge = new Texture[12];
        Texture[] ground = new Texture[12];
        Texture[] fill = new Texture[12];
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
        // the colour-blind sets: a source with no tinted tile of its own keeps the standard one
        string[] sets = { "rg", "by" };
        for (int set = 0; set < 2; set++)
        {
            for (int i = 0; i < 4; i++)
            {
                int slot = (set + 1) * 4 + i;
                edge[slot] = Tile(sources[i], "edge_" + sets[set]);
                ground[slot] = Tile(sources[i], "ground_" + sets[set]);
                fill[slot] = Tile(sources[i], "fill_" + sets[set]);
                if (edge[slot] == null) edge[slot] = edge[i];
                if (ground[slot] == null) ground[slot] = ground[i];
                if (fill[slot] == null) fill[slot] = fill[i];
            }
        }

        GameObject root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Build proving ground");
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        Font display = AssetDatabase.LoadAssetAtPath<Font>("Assets/Edenward/Art/Fonts/EdenwardDisplay-Regular.ttf");
        Font strike = AssetDatabase.LoadAssetAtPath<Font>("Assets/Edenward/Art/Fonts/EdenwardStrike-Regular.ttf");
        if (display != null) font = display;        // names, plates and the display use Edenward Display
        if (strike == null) strike = font;

        BuildGround(root.transform);

        // ---- the telegraph pool ----
        GameObject pool = new GameObject("Telegraphs");
        pool.transform.SetParent(root.transform, false);
        // smallest first: the pool hands out the first free projector that covers a shape
        int count = SmallCount + LaneCount + LargeCount;
        Transform[] projectors = new Transform[count];
        Material[] materials = new Material[count];
        float[] reach = new float[count];
        float[] reachSide = new float[count];
        for (int i = 0; i < count; i++)
        {
            bool lane = i >= SmallCount && i < SmallCount + LaneCount;
            float r = i < SmallCount ? SmallReach : (lane ? LaneReach : LargeReach);
            float side = lane ? LaneSide : r;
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
            m.SetVector("_EwBox", new Vector4(side * 2f, r * 2f, 0f, 0f));
            EditorUtility.SetDirty(m);

            GameObject go = new GameObject("Projector_" + i.ToString("00") + (i < SmallCount ? "_small" : (lane ? "_lane" : "_large")));
            go.transform.SetParent(pool.transform, false);
            go.transform.localPosition = new Vector3(0f, ProjectorHeight, 0f);
            go.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            Projector p = go.AddComponent<Projector>();
            p.orthographic = true;
            p.orthographicSize = r;
            p.aspectRatio = side / r;              // width over length: a lane projector is long and narrow
            p.nearClipPlane = 0.1f;
            p.farClipPlane = ProjectorHeight * 2f;
            p.ignoreLayers = ~ReceivingLayers;
            p.material = m;
            go.SetActive(false);

            projectors[i] = go.transform;
            materials[i] = m;
            reach[i] = r;
            reachSide[i] = side;
        }
        AssetDatabase.SaveAssets();

        // ---- the dummies ----
        GameObject dummyRoot = new GameObject("Dummies");
        dummyRoot.transform.SetParent(root.transform, false);
        Material foe = Flat("Dummy_Foe", new Color(0.55f, 0.5f, 0.48f));
        Material friend = Flat("Dummy_Friend", new Color(0.46f, 0.6f, 0.5f));
        Material wary = Flat("Dummy_Neutral", new Color(0.62f, 0.58f, 0.36f));
        GameObject[] dummyObjects = new GameObject[28];
        dummyObjects[0] = Dummy(dummyRoot.transform, font, wary, "Training dummy", -4f, 8f);
        dummyObjects[1] = Dummy(dummyRoot.transform, font, foe, "Sparring dummy", -12f, 12f);
        dummyObjects[2] = Dummy(dummyRoot.transform, font, foe, "Armoured dummy", -20f, 4f);
        dummyObjects[3] = Dummy(dummyRoot.transform, font, friend, "Wounded ally", -8f, 2f);
        dummyObjects[4] = Dummy(dummyRoot.transform, font, foe, "Sparring dummy on the hills", 14f, 10f);
        dummyObjects[5] = Dummy(dummyRoot.transform, font, foe, "Sparring dummy on the slope", -10f, 33f);
        dummyObjects[6] = Dummy(dummyRoot.transform, font, wary, "Wary dummy", -4f, 18f);
        dummyObjects[7] = Dummy(dummyRoot.transform, font, wary, "Champion dummy", -18f, 20f);
        dummyObjects[8] = Dummy(dummyRoot.transform, font, wary, "Boss dummy", -26f, 12f);
        dummyObjects[9] = Dummy(dummyRoot.transform, font, wary, "Raid boss dummy", -18f, -26f);
        // three more allies, who with the Wounded ally stand in for a party until parties are synced
        dummyObjects[10] = Dummy(dummyRoot.transform, font, friend, "Vanguard ally", -12f, -4f);
        dummyObjects[11] = Dummy(dummyRoot.transform, font, friend, "Mender ally", -16f, -1f);
        dummyObjects[12] = Dummy(dummyRoot.transform, font, friend, "Gunslinger ally", -6f, -6f);
        // fifteen recruits by the raid boss, who stand in for the rest of a raid
        for (int r = 0; r < 15; r++)
        {
            dummyObjects[13 + r] = Dummy(dummyRoot.transform, font, friend, "Recruit " + (r + 1), -10f + (r % 5) * 3f, -24f + (r / 5) * 3f);
        }
        // the raid boss stands two and a half times as tall as the rest
        foreach (string part in new[] { "Body", "Foot" })
        {
            Transform t = dummyObjects[9].transform.Find(part);
            t.localScale = Vector3.Scale(t.localScale, new Vector3(2.5f, 2.5f, 2.5f));
            t.localPosition = t.localPosition * 2.5f;
        }
        // the boss stands 70% taller and wider than the rest
        foreach (string part in new[] { "Body", "Foot" })
        {
            Transform t = dummyObjects[8].transform.Find(part);
            t.localScale = Vector3.Scale(t.localScale, new Vector3(1.7f, 1.7f, 1.7f));
            t.localPosition = t.localPosition * 1.7f;
        }

        // ---- the display ----
        Text barText;
        Text statusText;
        Text meterText;
        HudParts parts = new HudParts();
        GameObject hud = BuildHud(root.transform, font, strike, out barText, out statusText, out meterText, parts);
        BuildNumbers(root.transform, strike, parts);
        BuildWheels(root.transform, font, parts);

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

        TabletParts tabletParts = new TabletParts();
        Font body = AssetDatabase.LoadAssetAtPath<Font>("Assets/Edenward/Art/Fonts/EdenwardText-Regular.ttf");
        if (body == null) body = font;                // sentences on the tablet use Edenward Text
        GameObject tabletObject = BuildTablet(root.transform, font, body, tabletParts);
        GameObject tabletPost = TabletPost(root.transform);
        EwSwordStand swordStand = SwordStand(root.transform);
        EwVanguard vanguard = VanguardWeapons(root.transform);

        root.transform.SetPositionAndRotation(at, facing);

        // ---- the scripts ----
        string added = "The scripts are in place.";
        try
        {
            EwProgramAssets.Ensure(typeof(EwTelegraphs));
            EwProgramAssets.Ensure(typeof(EwDummy));
            EwProgramAssets.Ensure(typeof(EwCombat));
            EwProgramAssets.Ensure(typeof(EwMainArmSwitch));
            EwProgramAssets.Ensure(typeof(EwHud));

            EwTelegraphs telegraphs = pool.AddUdonSharpComponent<EwTelegraphs>();
            telegraphs.projectors = projectors;
            telegraphs.materials = materials;
            telegraphs.reach = reach;
            telegraphs.reachSide = reachSide;
            telegraphs.height = ProjectorHeight;
            telegraphs.edgeTiles = edge;
            telegraphs.groundTiles = ground;
            telegraphs.fillTiles = fill;
            // the same numbers as LOOK in Tools/telegraph/tele.py: enemy, your own, ally, heal
            telegraphs.edgeWidth = new float[] { 3f, 2f, 2f, 6f };
            telegraphs.lineWidth = new float[] { 0f, 0f, 0f, 1f };
            // standard, then the red-green and blue-yellow sets that tele.py's PALETTES turn the art toward
            telegraphs.lineColour = new Color[]
            {
                C15(31, 24, 6), C15(31, 31, 31), C15(12, 18, 26), C15(27, 31, 23),
                C15(31, 24, 6), C15(31, 31, 31), C15(31, 29, 11), C15(23, 31, 30),
                C15(31, 22, 10), C15(31, 31, 31), C15(29, 18, 25), C15(14, 25, 17)
            };
            telegraphs.frontColour = new Color[]
            {
                C15(31, 28, 16), C15(31, 31, 31), C15(14, 20, 28), C15(26, 31, 22),
                C15(31, 28, 16), C15(31, 31, 31), C15(31, 29, 12), C15(22, 31, 30),
                C15(31, 26, 18), C15(31, 31, 31), C15(31, 20, 27), C15(13, 25, 16)
            };
            telegraphs.flashColour = new Color[]
            {
                C15(31, 23, 11), C15(31, 31, 31), C15(20, 26, 31), C15(24, 31, 22),
                C15(31, 23, 11), C15(31, 31, 31), C15(31, 28, 18), C15(22, 30, 31),
                C15(31, 22, 14), C15(31, 31, 31), C15(31, 23, 29), C15(13, 25, 19)
            };
            telegraphs.bias = new float[] { -4f, -3f, -1f, -2f };      // enemy on top, then your own, heals, allies
            EditorUtility.SetDirty(telegraphs);

            EwDummy[] dummies = new EwDummy[dummyObjects.Length];
            for (int i = 0; i < dummyObjects.Length; i++)
            {
                EwDummy d = dummyObjects[i].AddUdonSharpComponent<EwDummy>();
                d.title = dummyObjects[i].name;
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
            dummies[4].rank = 0;                                // a minion
            dummies[7].disposition = EwDummy.Neutral;           // a champion that fights back once hit
            dummies[7].rank = 3;
            dummies[7].level = 7;
            dummies[7].attack = EwAbilityTable.DUMMY_SWEEP;
            dummies[7].armorPips = 2;
            dummies[7].armor = 24f;
            dummies[7].maxHealth = 4500f;
            dummies[8].disposition = EwDummy.Neutral;           // a boss that fights back once hit, so it does not chase the player at the start
            dummies[8].rank = 4;
            dummies[8].level = 8;
            dummies[8].attack = EwAbilityTable.DUMMY_SLAM;
            dummies[8].armorPips = 3;
            dummies[8].armor = 24f;
            dummies[8].maxHealth = 9000f;
            dummies[8].phases = 3;
            dummies[8].radius = 1f;
            dummies[9].disposition = EwDummy.Neutral;           // a raid boss that fights back once hit
            dummies[9].rank = 5;
            dummies[9].level = 10;
            dummies[9].attack = EwAbilityTable.DUMMY_SLAM;
            dummies[9].armorPips = 3;
            dummies[9].armor = 24f;
            dummies[9].maxHealth = 30000f;
            dummies[9].phases = 4;
            dummies[9].radius = 1.5f;
            dummies[9].raidRange = 25f;                         // its bar comes on the screen within 25 m, or while it fights
            // the party: each ally loses health at its own pace down to 40%, so the frames move and there is healing to do
            dummies[3].classLine = "GUNSLINGER 6";
            string[] lines = { "VANGUARD 6", "MENDER 6", "GUNSLINGER 5" };
            float[] bleeds = { 0.02f, 0.035f, 0.012f };
            float[] healths = { 700f, 500f, 450f };
            for (int i = 0; i < 3; i++)
            {
                EwDummy ally = dummies[10 + i];
                ally.disposition = EwDummy.Friendly;
                ally.maxHealth = healths[i];
                ally.bleed = bleeds[i];
                ally.classLine = lines[i];
                ally.faction = i == 1 ? 1 : 0;
            }
            for (int r = 0; r < 15; r++)
            {
                EwDummy recruit = dummies[13 + r];
                recruit.disposition = EwDummy.Friendly;
                recruit.rank = 0;                               // a minion's small plate, so fifteen plates do not crowd the view
                recruit.maxHealth = 400f;
                recruit.bleed = 0.005f + 0.0025f * r;
                recruit.classLine = "RECRUIT";
                recruit.faction = r % 3 == 0 ? 1 : 0;
            }
            dummies[5].attack = EwAbilityTable.DUMMY_SLAM;
            // each plate is built for its dummy's rank
            for (int i = 0; i < dummies.Length; i++) BuildPlate(dummyObjects[i], dummies[i], font);
            for (int i = 0; i < dummies.Length; i++) EditorUtility.SetDirty(dummies[i]);

            // the Warden yard: real enemies, run by the instance master. The combat manager sees each one as one more thing to hit
            EwDummy[] wardenViews;
            Transform outpost;
            Transform arenaOutpost;
            EwEnemies yard = BuildYard(root.transform, font, telegraphs, out wardenViews, out outpost, out arenaOutpost);
            // the Deep Lattice: a raid with an enemy manager for each wing. Their views join the yard's, so everything below treats them alike
            EwDummy[] deepViews;
            Transform[] deepOutposts;
            EwEnemies[] deepLattice = BuildDeepLattice(root.transform, font, telegraphs, yard, out deepViews, out deepOutposts);
            EwDummy[] everyView = new EwDummy[wardenViews.Length + deepViews.Length];
            for (int i = 0; i < wardenViews.Length; i++) everyView[i] = wardenViews[i];
            for (int i = 0; i < deepViews.Length; i++) everyView[wardenViews.Length + i] = deepViews[i];
            wardenViews = everyView;
            EwDummy[] targets = new EwDummy[dummies.Length + wardenViews.Length];
            for (int i = 0; i < dummies.Length; i++) targets[i] = dummies[i];
            for (int i = 0; i < wardenViews.Length; i++) targets[dummies.Length + i] = wardenViews[i];

            EwCombat combat = combatObject.AddUdonSharpComponent<EwCombat>();
            combat.telegraphs = telegraphs;
            combat.dummies = targets;
            combat.enemies = yard;
            combat.reprintPoint = outpost;
            Transform[] reprints = new Transform[3 + deepOutposts.Length];
            reprints[0] = outpost;
            reprints[1] = arenaOutpost;
            reprints[2] = StoreOutpost;
            for (int i = 0; i < deepOutposts.Length; i++) reprints[3 + i] = deepOutposts[i];
            combat.reprintPoints = reprints;
            yard.combat = combat;
            EditorUtility.SetDirty(yard);
            combat.raids = deepLattice;
            // frames of colour round the view for the buffs and debuffs that matter most
            combat.screenFx = BuildScreenFx(root.transform, telegraphs);
            // what every ability looks and sounds like: the particle looks and the voices
            combat.fx = BuildFx(root.transform, combat);
            // each class's jump in the air, the slide and landings (EwMotion, the movement pivot)
            EwProgramAssets.Ensure(typeof(EwMotion));
            GameObject motionObject = new GameObject("Motion");
            motionObject.transform.SetParent(root.transform, false);
            EwMotion motion = motionObject.AddUdonSharpComponent<EwMotion>();
            motion.combat = combat;
            motion.fx = combat.fx;
            motion.screenFx = combat.screenFx;
            motion.groundLayers = ReceivingLayers;
            motion.cine = Object.FindObjectOfType<EwCinePlayer>();
            EditorUtility.SetDirty(motion);
            combat.motion = motion;
            for (int i = 0; i < deepLattice.Length; i++)
            {
                deepLattice[i].combat = combat;
                EditorUtility.SetDirty(deepLattice[i]);
            }
            BuildPlayerState(root.transform, font, combat, telegraphs);
            combat.hud = hud.transform;
            combat.barText = barText;
            combat.statusText = statusText;
            combat.meterText = meterText;
            combat.groundLayers = ReceivingLayers;
            combat.guns = guns;
            combat.flashes = flashes;
            combat.drums = drums;

            // the drawn display: bars, the action bar and the floating numbers
            EwHud ui = hud.AddUdonSharpComponent<EwHud>();
            ui.healthFill = parts.healthFill;
            ui.buffRows = parts.buffRows;
            ui.buffNames = parts.buffNames;
            ui.buffTimes = parts.buffTimes;
            ui.debuffRows = parts.debuffRows;
            ui.debuffNames = parts.debuffNames;
            ui.debuffTimes = parts.debuffTimes;
            ui.xpFill = parts.xpFill;
            ui.xpLevel = parts.xpLevel;
            ui.xpNext = parts.xpNext;
            ui.leanLeft = parts.leanLeft;
            ui.leanRight = parts.leanRight;
            ui.healthLag = parts.healthLag;
            ui.chargeFill = parts.chargeFill;
            ui.healthText = parts.healthText;
            ui.shieldFill = parts.shieldFill;
            ui.meterHead = parts.meterHead;
            ui.threatRoot = parts.threatRoot;
            ui.threatFill = parts.threatFill;
            ui.threatText = parts.threatText;
            ui.shieldText = parts.shieldText;
            ui.shieldNotches = parts.shieldNotches;
            ui.chargeText = parts.chargeText;
            ui.dashPips = parts.dashPips;
            ui.sprintFill = parts.sprintFill;
            ui.raidRoot = parts.raidRoot;
            if (parts.twin != null)
            {
                ui.raidRoot2 = parts.twin.raidRoot;
                ui.raidName2 = parts.twin.raidName;
                ui.raidSubtitle2 = parts.twin.raidSubtitle;
                ui.raidFill2 = parts.twin.raidFill;
                ui.raidLag2 = parts.twin.raidLag;
                ui.raidCrest2 = parts.twin.raidCrest;
                ui.raidCastTrack2 = parts.twin.raidCastTrack;
                ui.raidCastFill2 = parts.twin.raidCastFill;
                ui.raidCastName2 = parts.twin.raidCastName;
                ui.raidPips2 = parts.twin.raidPips;
                ui.raidPercent2 = parts.twin.raidPercent;
                ui.raidMark2 = parts.twin.raidMark;
                ui.raidHealth2 = parts.twin.raidHealth;
            }
            ui.raidName = parts.raidName;
            ui.raidSubtitle = parts.raidSubtitle;
            ui.raidFill = parts.raidFill;
            ui.raidLag = parts.raidLag;
            ui.raidCrest = parts.raidCrest;
            ui.raidCastTrack = parts.raidCastTrack;
            ui.raidCastFill = parts.raidCastFill;
            ui.raidCastName = parts.raidCastName;
            ui.raidPips = parts.raidPips;
            ui.raidPercent = parts.raidPercent;
            ui.raidMark = parts.raidMark;
            ui.partyRoot = parts.partyRoot;
            ui.partyFrames = parts.partyFrames;
            ui.partyCrests = parts.partyCrests;
            ui.partyNames = parts.partyNames;
            ui.partyClasses = parts.partyClasses;
            ui.partyHealth = parts.partyHealth;
            ui.healthTicks = parts.healthTicks;
            ui.partyTicks = parts.partyTicks;
            ui.partyShield = parts.partyShield;
            ui.raidGridRoot = parts.raidGridRoot;
            ui.raidCells = parts.raidCells;
            ui.raidCellTracks = parts.raidCellTracks;
            ui.raidCellNames = parts.raidCellNames;
            ui.raidHealth = parts.raidHealth;
            ui.crests = new Sprite[] { UiSprite("EwUi_crest_outlaws"), UiSprite("EwUi_crest_ashcloak") };
            // stand-ins until parties are synced: the four friendly allies are the party, the recruits the rest of the raid
            ui.partyMembers = new EwDummy[] { dummies[3], dummies[10], dummies[11], dummies[12] };
            ui.raidMembers = new EwDummy[15];
            for (int i = 0; i < 15; i++) ui.raidMembers[i] = dummies[13 + i];
            ui.holdRoot = parts.holdRoot;
            ui.chargeLabel = parts.chargeLabel;
            ui.reticleRoot = parts.reticleRoot;
            ui.reticleScale = parts.reticleScale;
            ui.reticleDot = parts.reticleDot;
            ui.reticleRing = parts.reticleRing;
            ui.reticleCross = parts.reticleCross;
            ui.actionBar = parts.actionBar;
            ui.canvasRect = parts.canvasRect;
            ui.holdFill = parts.holdFill;
            ui.holdName = parts.holdName;
            ui.holdTime = parts.holdTime;
            ui.slotFrame = parts.slotFrame;
            ui.slotIcon = parts.slotIcon;
            ui.slotShade = parts.slotShade;
            ui.slotHold = parts.slotHold;
            ui.slotTime = parts.slotTime;
            ui.vrKeyChips = parts.vrKeyChips;
            ui.vrKeyTexts = parts.vrKeyTexts;
            ui.wheelRoots = parts.wheelRoots;
            ui.wheelCursors = parts.wheelCursors;
            ui.wheelSlotRects = parts.wheelSlotRects;
            ui.wheelLabels = parts.wheelLabels;
            ui.armedRoots = parts.armedRoots;
            ui.armedIcons = parts.armedIcons;
            ui.wheelMetresPerPixel = WheelMetresPerPixel;
            ui.numberRoots = parts.numberRoots;
            ui.numberTexts = parts.numberTexts;
            ui.takenRoots = parts.takenRoots;
            ui.takenTexts = parts.takenTexts;
            string[] names = EwAbilityTable.Name();
            ui.icons = new Sprite[names.Length];
            ui.iconColours = new Color[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                string key = names[i].ToLower().Replace(' ', '_');
                ui.icons[i] = UiSprite("EwIcon_" + key);
                ui.iconColours[i] = KindColour(key);
            }
            EditorUtility.SetDirty(ui);
            combat.ui = ui;
            EditorUtility.SetDirty(combat);

            EwMainArmSwitch mainArm = switchObject.AddUdonSharpComponent<EwMainArmSwitch>();
            mainArm.combat = combat;
            mainArm.label = switchWords;
            mainArm.plate = switchPlate;
            EditorUtility.SetDirty(mainArm);

            // the tablet, with a script on every button
            Transform meterPanel = hud.transform.Find("Right");
            EwHudEdit hudEdit = WireEdit(root.transform, parts, combat, ui);
            BuildWrist(root.transform, font, body, combat, ui);
            // the Vanguard: the stand changes the class, and its weapons answer to the combat manager
            combat.vanguard = vanguard;
            vanguard.combat = combat;
            ClassGear(root.transform, combat);               // the later classes' weapons
            swordStand.combat = combat;
            EditorUtility.SetDirty(vanguard);
            EditorUtility.SetDirty(swordStand);
            EditorUtility.SetDirty(combat);
            // the raid boss dummy shows its bar on the screen
            dummies[9].raidHud = ui;
            EditorUtility.SetDirty(dummies[9]);
            // and so does a real raid boss of the yard
            for (int i = 0; i < wardenViews.Length; i++)
            {
                if (wardenViews[i].rank != 5) continue;
                wardenViews[i].raidHud = ui;
                EditorUtility.SetDirty(wardenViews[i]);
            }
            WireTablet(tabletObject, tabletPost, tabletParts, combat, ui, telegraphs, mainArm, meterPanel != null ? meterPanel.gameObject : null, hudEdit);
            // the gear: the inventory with its starting kit, the loot beams, and the tablet's Inventory page
            EwInventory inventory = WireGear(root.transform, font, tabletParts, combat, yard, tabletObject.GetComponent<EwTablet>());
            // code drop 45: supplies, the vendor, bank and postmaster, quests, the map and the character board
            WireMenus(root.transform, font, tabletParts, tabletObject.GetComponent<EwTablet>(), combat, inventory, yard, deepLattice);
            for (int i = 0; i < deepLattice.Length; i++)
            {
                deepLattice[i].inventory = inventory;
                EditorUtility.SetDirty(deepLattice[i]);
            }
            // code drop 46: the printing bay with the title area, levels, and the starting battlefield
            BuildStartAreas(root.transform, font, body, telegraphs, combat, ui, inventory, tabletObject.GetComponent<EwTablet>(), yard);
        }
        catch (System.Exception e)
        {
            added = "The scripts could not be added automatically (" + e.Message + "). Send this line to Claude.";
            Debug.LogWarning("[Edenward] " + added);
        }

        EditorSceneManager.MarkSceneDirty(root.scene);
        Selection.activeGameObject = root;
        Debug.Log("[Edenward] Proving ground built: a 64 m by 230 m field in 8 m tiles, " + count + " telegraph projectors (" + SmallCount + " small, " + LaneCount + " lanes, " + LargeCount
            + " large), the dummies, the Warden yard with ten enemies, two placeholder revolvers, the main arm switch, the drawn display and 32 floating numbers. " + added + " Press Play: the left mouse button fires Quick Draw.");
    }

    // ---- the ground ------------------------------------------------------------
    /// <summary>
    /// The height of the test ground before it is cut into flat triangles: flat for x below 0,
    /// rolling beyond x = 8, and a slope of exactly 45 degrees for z from 30 to 36.
    /// Tools/telegraph/tele.py has the same formula as ground_smooth, for z from -24 up.
    /// South of that the hills die away over 6 m, and the Warden yard beyond z = -30 is flat.
    /// </summary>
    private static float Smooth(float x, float z)
    {
        float hills = 0.8f * Mathf.Sin(0.31f * x + 0.4f) * Mathf.Cos(0.27f * z - 0.3f)
            + 0.45f * Mathf.Sin(0.83f * x + 0.62f * z) + 0.3f * Mathf.Cos(0.5f * z - 1.1f * x);
        float u = Mathf.Clamp01(x / 8f);
        float blend = u * u * (3f - 2f * u);
        float ramp = Mathf.Clamp(z - 30f, 0f, 6f);
        float south = Mathf.Clamp01((z + 30f) / 6f);
        return hills * blend * south + ramp;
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

    /// <summary>The ground's triangles for the cells from (x0, z0) up to but not including (x1, z1): two flat triangles a cell, each with corners of its own.</summary>
    private static Mesh GroundMesh(string name, int x0, int x1, int z0, int z1)
    {
        int cells = (x1 - x0) * (z1 - z0);
        Vector3[] vertices = new Vector3[cells * 6];
        int[] triangles = new int[cells * 6];
        int v = 0;
        for (int iz = z0; iz < z1; iz++)
        {
            for (int ix = x0; ix < x1; ix++)
            {
                float ax = ix * Grid;
                float bx = (ix + 1) * Grid;
                float az = iz * Grid;
                float bz = (iz + 1) * Grid;
                Vector3 p00 = new Vector3(ax, Smooth(ax, az), az);
                Vector3 p10 = new Vector3(bx, Smooth(bx, az), az);
                Vector3 p01 = new Vector3(ax, Smooth(ax, bz), bz);
                Vector3 p11 = new Vector3(bx, Smooth(bx, bz), bz);
                // cut along the diagonal from p00 to p11
                vertices[v] = p00; vertices[v + 1] = p11; vertices[v + 2] = p10;
                vertices[v + 3] = p00; vertices[v + 4] = p01; vertices[v + 5] = p11;
                for (int k = 0; k < 6; k++) triangles[v + k] = v + k;
                v += 6;
            }
        }
        Mesh mesh = new Mesh();
        mesh.name = name;
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The ground: one mesh for the collider, and the same ground again in tiles for drawing.
    /// A Projector redraws every renderer it touches, whole. As one mesh, each telegraph redrew
    /// the entire field, and five lanes at once cost five more fields; in tiles a telegraph
    /// redraws only the few tiles under it.
    /// </summary>
    private static void BuildGround(Transform root)
    {
        string path = Folder + "/Ground.asset";
        if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
        Mesh whole = GroundMesh("ProvingGround", CellsX0, CellsX1, CellsZ0, CellsZ1);
        AssetDatabase.CreateAsset(whole, path);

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

        // the collider: nothing draws it
        GameObject go = new GameObject("Ground");
        go.transform.SetParent(root, false);
        go.layer = 0;
        go.AddComponent<MeshCollider>().sharedMesh = whole;

        // the tiles: every tile's mesh is kept in one asset
        string tilesPath = Folder + "/GroundTiles.asset";
        if (AssetDatabase.LoadMainAssetAtPath(tilesPath) != null) AssetDatabase.DeleteAsset(tilesPath);
        bool first = true;
        for (int tz = CellsZ0; tz < CellsZ1; tz += GroundTile)
        {
            for (int tx = CellsX0; tx < CellsX1; tx += GroundTile)
            {
                string name = "Tile_" + (tx - CellsX0).ToString("00") + "_" + (tz - CellsZ0).ToString("00");
                Mesh tile = GroundMesh(name, tx, Mathf.Min(tx + GroundTile, CellsX1), tz, Mathf.Min(tz + GroundTile, CellsZ1));
                if (first) AssetDatabase.CreateAsset(tile, tilesPath);
                else AssetDatabase.AddObjectToAsset(tile, tilesPath);
                first = false;

                GameObject t = new GameObject(name);
                t.transform.SetParent(go.transform, false);
                t.layer = 0;
                t.AddComponent<MeshFilter>().sharedMesh = tile;
                MeshRenderer r = t.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
            }
        }
        AssetDatabase.SaveAssets();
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

        // its plate is made later by BuildPlate, once its rank and how it treats the player are set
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
    /// <summary>The parts of the drawn display that EwHud needs, gathered while they are built.</summary>
    private class HudParts
    {
        public Image healthFill, healthLag, chargeFill, holdFill, sprintFill;
        public Text healthText, chargeText, holdName, holdTime, chargeLabel;
        public Image shieldFill;
        public Text shieldText;
        public Text meterHead, threatText;
        public GameObject threatRoot;
        public Image threatFill;
        public RectTransform[] shieldNotches = new RectTransform[4];
        public Image[] dashPips = new Image[2];
        public GameObject holdRoot, actionBar;
        // the reticle
        public GameObject reticleRoot;
        public Transform reticleScale;
        public Image reticleDot, reticleRing;
        public Image[] reticleCross = new Image[2];
        // edit mode
        public RectTransform[] editParts = new RectTransform[14];
        public Vector2[] editHalf = new Vector2[14];
        public string[] editNames = new string[14];
        public GameObject[] editFrames = new GameObject[14];
        public GameObject[] buffRows = new GameObject[6], debuffRows = new GameObject[6];
        public Text[] buffNames = new Text[6], buffTimes = new Text[6], debuffNames = new Text[6], debuffTimes = new Text[6];
        public Image xpFill;
        public Text xpLevel, xpNext;
        public RectTransform[] leanLeft, leanRight;
        public Image[] editEdges = new Image[56];
        public Text[] editLabels = new Text[14];
        // party and raid frames
        public GameObject partyRoot, raidGridRoot;
        public GameObject[] partyFrames = new GameObject[4];
        public Image[] partyCrests = new Image[4], partyHealth = new Image[4], partyShield = new Image[4];
        public EwHealthTicks healthTicks;
        public EwHealthTicks[] partyTicks = new EwHealthTicks[4];
        public Text[] partyNames = new Text[4], partyClasses = new Text[4];
        public Image[] raidCells = new Image[15], raidCellTracks = new Image[15];
        public Text[] raidCellNames = new Text[15];
        public Text raidHealth;
        // the raid bar
        public GameObject raidRoot;
        public HudParts twin;            // the parts of the second raid bar
        public Text raidName, raidSubtitle, raidCastName, raidPercent;
        public Image raidFill, raidLag, raidCrest, raidCastTrack, raidCastFill, raidMark;
        public Image[] raidPips = new Image[4];
        public GameObject editUi, editMenu;
        public RectTransform editRect;
        public System.Collections.Generic.List<RectTransform> editHot = new System.Collections.Generic.List<RectTransform>();
        public System.Collections.Generic.List<int> editKinds = new System.Collections.Generic.List<int>();
        public System.Collections.Generic.List<int> editValues = new System.Collections.Generic.List<int>();
        public Text editMenuTitle, editSizeText, editShownText, editHiddenText;
        public Image editShownBack, editHiddenBack, editSmallerBack, editLargerBack;
        public Image[] editPresetBacks = new Image[3];
        public Text[] editPresetTexts = new Text[3];
        public Text editHint;
        public RectTransform editPointerDot;
        public GameObject editLayoutButtons;
        public Image[] editLayoutBacks = new Image[2];
        public Text[] editLayoutTexts = new Text[2];
        public RectTransform canvasRect;
        // slots 0 to 13 are the action bar, 14 to 18 the main arm's wheel and 19 to 23 the off arm's
        public Image[] slotFrame = new Image[24], slotIcon = new Image[24], slotShade = new Image[24], slotHold = new Image[24];
        public Text[] slotTime = new Text[24];
        public RectTransform[] vrKeyChips = new RectTransform[2];
        public Text[] vrKeyTexts = new Text[2];
        public Transform[] wheelRoots = new Transform[2], armedRoots = new Transform[2];
        public RectTransform[] wheelCursors = new RectTransform[2], wheelSlotRects = new RectTransform[8];
        public Text[] wheelLabels = new Text[2];
        public Image[] armedIcons = new Image[2];
        public Transform[] numberRoots = new Transform[32];
        public Text[] numberTexts = new Text[32];
        public RectTransform[] takenRoots = new RectTransform[4];
        public Text[] takenTexts = new Text[4];
    }

    private const float WheelMetresPerPixel = 0.0008f;
    private static readonly Color Ink = new Color(0.122f, 0.106f, 0.133f, 1f);
    private static readonly Color InkDeep = new Color(0.082f, 0.071f, 0.09f, 1f);
    private static readonly Color Ink2 = new Color(0.173f, 0.153f, 0.192f, 1f);
    private static readonly Color Cream = new Color(0.957f, 0.925f, 0.863f, 1f);
    private static readonly Color HealthGreen = new Color(0.455f, 0.878f, 0.541f, 1f);
    private static readonly Color HealthRed = new Color(0.91f, 0.224f, 0.184f, 1f);          // the player's and the party's health, as in Borderlands 2
    private static readonly Color ShieldBlue = new Color(0.247f, 0.706f, 1f, 1f);            // shields
    private static readonly Color ChargeGold = new Color(1f, 0.769f, 0.18f, 1f);
    private static readonly Color HurtRed = new Color(0.941f, 0.376f, 0.302f, 1f);

    /// <summary>What an ability does, as the colour of its icon: damage rose, healing green, protection blue, control violet, Charge gold.</summary>
    private static Color KindColour(string key)
    {
        switch (key)
        {
            case "mending_rounds": case "field_dressing": case "adrenal_round": case "suture_spray": case "slow_drip": case "second_wind":
                return new Color(0.482f, 0.894f, 0.541f, 1f);
            case "kevlar_mist": case "smoke_shell":
                return new Color(0.561f, 0.816f, 1f, 1f);
            case "jolt_round": case "perimeter": case "bounty_mark":
                return new Color(0.765f, 0.627f, 1f, 1f);
            case "hot_reload": case "overdrive":
                return ChargeGold;
            case "quickstep":
                return Cream;
            // the Vanguard: the tank's guards blue, the cannon's control purple, Momentum gold, Ripcord cream
            case "hold_the_line": case "brace": case "grit": case "steel_curtain": case "unbroken": case "break_free":
                return new Color(0.561f, 0.816f, 1f, 1f);
            case "challenge_flare": case "concussion_round": case "tether_shot": case "marking_flare":
                return new Color(0.765f, 0.627f, 1f, 1f);
            case "prime_the_engine": case "redline":
                return ChargeGold;
            case "ripcord": case "phase_step": case "unravel": case "shadowstep": case "rocket_hop":
                return Cream;
            case "full_charge": case "tapestry": case "exo_surge":
                return ChargeGold;
            default:
                // the later classes' abilities take their colour from what the Abilities page says they do
                string[] pageKeys = EwAbilityPage.Key();
                string[] pageDoes = EwAbilityPage.Does();
                for (int i = 0; i < pageKeys.Length; i++)
                {
                    if (pageKeys[i] != key) continue;
                    if (pageDoes[i] == "HEALING") return new Color(0.482f, 0.894f, 0.541f, 1f);
                    if (pageDoes[i] == "PROTECTION") return new Color(0.561f, 0.816f, 1f, 1f);
                    if (pageDoes[i] == "CONTROL") return new Color(0.765f, 0.627f, 1f, 1f);
                    if (pageDoes[i] == "CHARGE" || pageDoes[i] == "MOMENTUM") return ChargeGold;
                    if (pageDoes[i] == "MOVEMENT") return Cream;
                }
                return new Color(1f, 0.478f, 0.659f, 1f);
        }
    }

    /// <summary>Each ability's key, as its icon's file name: its name in lower case with underscores.</summary>
    private static string[] AbilityKeys()
    {
        string[] names = EwAbilityTable.Name();
        string[] keys = new string[names.Length];
        for (int i = 0; i < names.Length; i++) keys[i] = names[i].ToLower().Replace(' ', '_');
        return keys;
    }

    /// <summary>A picture from Assets/Edenward/Art/UI as a sprite. Sets how Unity imports it the first time.</summary>
    private static Sprite UiSprite(string name)
    {
        string path = "Assets/Edenward/Art/UI/" + name + ".png";
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    /// <summary>An empty part of the display that holds to one edge or the middle of the canvas.</summary>
    private static RectTransform Group(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = position;
        rt.sizeDelta = size;
        return rt;
    }

    /// <summary>A picture placed as on the design canvas: x from the left and top from the top of its parent.</summary>
    private static Image Box(string name, Transform parent, Sprite sprite, float x, float top, float w, float h, Color colour)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -top);
        rt.sizeDelta = new Vector2(w, h);
        Image image = go.AddComponent<Image>();
        image.sprite = sprite;
        image.color = colour;
        image.raycastTarget = false;
        return image;
    }

    private static Image Fill(Image image, Image.FillMethod method, int origin)
    {
        image.type = Image.Type.Filled;
        image.fillMethod = method;
        image.fillOrigin = origin;
        image.fillAmount = 1f;
        return image;
    }

    /// <summary>Words placed as on the design canvas, with an ink edge.</summary>
    private static Text Words(string name, Transform parent, Font font, float x, float top, float w, float h, int size, TextAnchor alignment, Color colour)
    {
        Text text = Label(name, parent, font, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -top), new Vector2(w, h), size, alignment);
        text.color = colour;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        return text;
    }

    // ---- the display ---------------------------------------------------------------
    /// <summary>
    /// A world-space canvas, 1.5 m wide, that EwCombat keeps in front of the player. It is laid
    /// out as the "Combat display, desktop" artboard of the design canvas, on a 1920 by 1080
    /// grid: health, Charge and dash charges over the action bar, the hold bar under the
    /// reticle, messages in the middle and the combat meter on the right.
    /// </summary>
    private static GameObject BuildHud(Transform root, Font font, Font strike, out Text bar, out Text status, out Text meter, HudParts parts)
    {
        GameObject hud = new GameObject("Hud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        hud.transform.SetParent(root, false);
        Canvas canvas = hud.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        hud.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
        RectTransform rect = hud.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(1920f, 1080f);
        rect.localScale = new Vector3(0.00078125f, 0.00078125f, 0.00078125f);
        rect.localPosition = new Vector3(0f, 1.5f, 1f);

        Sprite white = UiSprite("EwUi_white");
        Sprite lean = UiSprite("EwUi_bar");
        // Three groups, so the display keeps its place on any screen shape: the bars and the action
        // bar hold to the bottom, the hold bar and messages to the middle, the meter to the right edge.
        // EwHud sizes the canvas to fill the screen on desktop.
        parts.canvasRect = rect;
        // Five parts that edit mode can move and size: each is a layer the size of the layout, held
        // to its edge, with its pivot moved to the part's middle so a change of size grows it in place.
        RectTransform v = Group("Vitals", rect, new Vector2(0f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform res = Group("Resource", rect, new Vector2(1f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform xpLayer = Group("Experience", rect, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform buffLayer = Group("Buffs", rect, new Vector2(1f, 1f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform debuffLayer = Group("Debuffs", rect, new Vector2(0f, 1f), Vector2.zero, new Vector2(1920f, 1080f));
        // code drop 45: the quick slots by the action bar and the quest tracker under the buffs
        RectTransform quickLayer = Group("QuickSlots", rect, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform questLayer = Group("QuestTracker", rect, new Vector2(1f, 1f), Vector2.zero, new Vector2(1920f, 1080f));
        MenuHud(quickLayer, questLayer, font, white);
        RectTransform actionRect = Group("ActionBar", rect, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform holdLayer = Group("HoldBar", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform messages = Group("Messages", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform right = Group("Right", rect, new Vector2(1f, 0.5f), new Vector2(-28f, 80f), new Vector2(300f, 320f));
        RectTransform raidLayer = Group("RaidBoss", rect, new Vector2(0.5f, 1f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform partyLayer = Group("PartyFrames", rect, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        RectTransform gridLayer = Group("RaidFrames", rect, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1920f, 1080f));
        BuildGroupFrames(partyLayer, gridLayer, font, white, lean, parts);
        Transform t = Group("Bottom", rect, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(1920f, 1080f));
        Transform centre = messages;
        BuildRaidBar(raidLayer, font, white, lean, parts);
        // a second bar for the second of two bosses fought together. It is put away until one is near
        parts.twin = new HudParts();
        BuildRaidBar(raidLayer, font, white, lean, parts.twin);
        parts.twin.raidRoot.name = "RaidBarTwin";
        parts.twin.raidRoot.SetActive(false);

        // ---- the vitals, bottom left: the shield over the health, as Borderlands 2 lays them out, with the numbers
        // at the bars' inner ends. A coloured tab names each bar so it never rests on colour alone: its place does too
        Box("ShieldTab", v, white, 44f, 944f, 30f, 30f, Ink);
        Box("ShieldTabCore", v, white, 50f, 950f, 18f, 18f, ShieldBlue);
        Box("ShieldFrame", v, lean, 82f, 945f, 242f, 28f, Ink);
        Box("ShieldTrack", v, lean, 88f, 950f, 230f, 18f, new Color(0.082f, 0.071f, 0.09f, 0.7f));
        // the worn shield fills it; a Segmented shield shows a notch between each of its segments
        parts.shieldFill = Fill(Box("ShieldFill", v, lean, 88f, 950f, 230f, 18f, ShieldBlue), Image.FillMethod.Horizontal, 0);
        parts.shieldFill.fillAmount = 0f;
        for (int i = 0; i < parts.shieldNotches.Length; i++)
        {
            Image notch = Box("ShieldNotch" + i, v, white, 88f, 950f, 3f, 18f, Ink);
            parts.shieldNotches[i] = notch.rectTransform;
            notch.gameObject.SetActive(false);
        }
        parts.shieldText = Words("ShieldText", v, font, 332f, 938f, 110f, 42f, 30, TextAnchor.MiddleLeft, ShieldBlue);
        parts.shieldText.text = "";
        Box("HealthTab", v, white, 40f, 980f, 38f, 38f, Ink);
        Box("HealthTabCore", v, white, 48f, 988f, 22f, 22f, HealthRed);
        // health, with the last hit draining behind it
        Box("HealthFrame", v, lean, 82f, 979f, 292f, 40f, Ink);
        Box("HealthTrack", v, lean, 88f, 984f, 280f, 30f, new Color(0.082f, 0.071f, 0.09f, 0.7f));
        parts.healthLag = Fill(Box("HealthLag", v, lean, 88f, 984f, 280f, 30f, Cream), Image.FillMethod.Horizontal, 0);
        parts.healthFill = Fill(Box("HealthFill", v, lean, 88f, 984f, 280f, 30f, HealthRed), Image.FillMethod.Horizontal, 0);
        parts.healthTicks = HealthTicks(v, 88f, 984f, 280f, 30f, 40, 4, 2f, 4f);
        parts.healthText = Words("HealthText", v, font, 382f, 972f, 130f, 54f, 44, TextAnchor.MiddleLeft, Cream);

        // ---- the resource, bottom right, where Borderlands 2 keeps ammunition: Charge, and over it the dashes and the
        // sprint. These bars empty toward the middle of the screen, as the health does on its side
        Box("ChargeTab", res, white, 1842f, 980f, 38f, 38f, Ink);
        Box("ChargeTabCore", res, white, 1850f, 988f, 22f, 22f, ChargeGold);
        Box("ChargeFrame", res, lean, 1546f, 979f, 292f, 40f, Ink);
        Box("ChargeTrack", res, lean, 1552f, 984f, 280f, 30f, new Color(0.082f, 0.071f, 0.09f, 0.7f));
        parts.chargeFill = Fill(Box("ChargeFill", res, lean, 1552f, 984f, 280f, 30f, ChargeGold), Image.FillMethod.Horizontal, 1);
        parts.chargeText = Words("ChargeText", res, font, 1408f, 972f, 130f, 54f, 44, TextAnchor.MiddleRight, ChargeGold);
        parts.chargeLabel = Words("ChargeLabel", res, font, 1552f, 1022f, 280f, 22f, 16, TextAnchor.MiddleRight, Cream);
        parts.chargeLabel.text = "CHARGE";
        Box("MoveTab", res, white, 1846f, 944f, 30f, 30f, Ink);
        Box("MoveTabCore", res, white, 1852f, 950f, 18f, 18f, Cream);
        for (int i = 0; i < 2; i++)
        {
            Box("DashFrame" + i, res, lean, 1584f + i * 46f, 946f, 44f, 26f, Ink);
            parts.dashPips[i] = Box("Dash" + i, res, lean, 1588f + i * 46f, 950f, 36f, 18f, Cream);
        }
        // the sprint bar beside the dash charges, so the two things that move the player sit together
        Box("SprintFrame", res, lean, 1678f, 945f, 162f, 28f, Ink);
        Box("SprintTrack", res, lean, 1684f, 950f, 150f, 18f, new Color(0.082f, 0.071f, 0.09f, 0.7f));
        parts.sprintFill = Fill(Box("SprintFill", res, lean, 1684f, 950f, 150f, 18f, Cream), Image.FillMethod.Horizontal, 1);

        // ---- the experience bar along the bottom, under the action set, with the level at its ends.
        // Experience is not earned yet, so the bar is in its place and empty
        Box("XpFrame", xpLayer, lean, 596f, 1056f, 728f, 16f, Ink);
        Box("XpTrack", xpLayer, lean, 600f, 1059f, 720f, 10f, new Color(0.082f, 0.071f, 0.09f, 0.7f));
        parts.xpFill = Fill(Box("XpFill", xpLayer, lean, 600f, 1059f, 720f, 10f, Cream), Image.FillMethod.Horizontal, 0);
        parts.xpFill.fillAmount = 0f;
        parts.xpLevel = Words("Level", xpLayer, font, 536f, 1050f, 52f, 28f, 22, TextAnchor.MiddleRight, Cream);
        parts.xpNext = Words("Next", xpLayer, font, 1332f, 1050f, 52f, 28f, 22, TextAnchor.MiddleLeft, new Color(0.725f, 0.69f, 0.635f, 1f));

        // ---- buffs at the top right and debuffs at the top left: six rows each, a name and the seconds left.
        // A cream edge marks a buff and a red one a debuff, and so does the side of the screen
        for (int side = 0; side < 2; side++)
        {
            RectTransform effects = side == 0 ? buffLayer : debuffLayer;
            float x0 = side == 0 ? 1590f : 30f;
            for (int i = 0; i < 6; i++)
            {
                Image back = Box("Row" + i, effects, white, x0, 40f + i * 33f, 300f, 30f, new Color(0.122f, 0.106f, 0.133f, 0.78f));
                Box("Edge", back.transform, white, 0f, 0f, 5f, 30f, side == 0 ? Cream : HurtRed);
                Text rowName = Words("Name", back.transform, font, 12f, 0f, 214f, 30f, 17, TextAnchor.MiddleLeft, Cream);
                Text rowTime = Words("Time", back.transform, font, 230f, 0f, 62f, 30f, 17, TextAnchor.MiddleRight, side == 0 ? Cream : HurtRed);
                if (side == 0)
                {
                    parts.buffRows[i] = back.gameObject;
                    parts.buffNames[i] = rowName;
                    parts.buffTimes[i] = rowTime;
                }
                else
                {
                    parts.debuffRows[i] = back.gameObject;
                    parts.debuffNames[i] = rowName;
                    parts.debuffTimes[i] = rowTime;
                }
                back.gameObject.SetActive(false);
            }
        }

        // the action bar: the high row is the main arm and the low row is the off arm
        // in VR EwHud hides the keyboard's slots one by one, so the action bar itself stays a part
        parts.actionBar = null;
        // slots 10 and 11 are not made: each arm has four places, on the keys 1 to 4 and 5 to 8
        string[] keys = { "LMB", "RMB", "1", "2", "3", "4", "5", "6", "7", "8", "", "", "SHIFT", "R" };
        for (int i = 0; i < 14; i++)
        {
            if (i == 10 || i == 11) continue;
            float size = i == 13 ? 84f : 68f;
            // keys 1 to 4 (the main arm) sit high, keys 5 to 8 (the off arm) low, with a gap between the two arms
            float x = i == 0 ? 480f : i == 1 ? 556f : i == 12 ? 1280f : i == 13 ? 1356f : 652f + (i - 2) * 76f + (i >= 6 ? 12f : 0f);
            float top = i == 13 ? 962f : (i == 12 || (i >= 2 && i <= 5)) ? 970f : 984f;
            Slot(parts, i, actionRect, white, x, top, size, font, keys[i]);
        }

        // the bar under the reticle that fills while a shot is held
        GameObject hold = new GameObject("Hold", typeof(RectTransform));
        RectTransform holdRect = hold.GetComponent<RectTransform>();
        holdRect.SetParent(holdLayer, false);
        holdRect.anchorMin = new Vector2(0f, 1f);
        holdRect.anchorMax = new Vector2(0f, 1f);
        holdRect.pivot = new Vector2(0f, 1f);
        holdRect.anchoredPosition = new Vector2(800f, -676f);
        holdRect.sizeDelta = new Vector2(320f, 50f);
        parts.holdRoot = hold;
        parts.holdName = Words("Name", holdRect, font, 0f, 0f, 200f, 26f, 22, TextAnchor.MiddleLeft, Cream);
        parts.holdTime = Words("Time", holdRect, font, 120f, 0f, 200f, 26f, 22, TextAnchor.MiddleRight, Cream);
        Box("Frame", holdRect, lean, 0f, 28f, 320f, 20f, Ink);
        Box("Track", holdRect, lean, 3f, 31f, 314f, 14f, InkDeep);
        parts.holdFill = Fill(Box("Fill", holdRect, lean, 3f, 31f, 314f, 14f, Cream), Image.FillMethod.Horizontal, 0);

        // the reticle at the middle of the screen: a ring by default, as on the design canvas's Settings page
        RectTransform reticle = Group("Reticle", rect, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
        RectTransform reticleScale = Group("Scale", reticle, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
        parts.reticleRoot = reticle.gameObject;
        parts.reticleScale = reticleScale;
        parts.reticleDot = Box("Dot", reticleScale, UiSprite("EwUi_disc"), 16f, 16f, 8f, 8f, Cream);
        parts.reticleRing = Box("Ring", reticleScale, UiSprite("EwUi_reticle_ring"), 8f, 8f, 24f, 24f, Cream);
        Sprite plain = UiSprite("EwUi_white");
        parts.reticleCross[0] = Box("CrossAcross", reticleScale, plain, 9f, 18f, 22f, 4f, Cream);
        parts.reticleCross[1] = Box("CrossDown", reticleScale, plain, 18f, 9f, 4f, 22f, Cream);
        parts.reticleDot.gameObject.SetActive(false);
        parts.reticleCross[0].gameObject.SetActive(false);
        parts.reticleCross[1].gameObject.SetActive(false);

        // damage you take: four numbers over the health bar
        for (int i = 0; i < 4; i++)
        {
            Text taken = Words("Taken" + i, v, strike, 60f + i * 96f, 872f, 140f, 60f, 50, TextAnchor.MiddleCenter, HurtRed);
            Material onTop = OnTop();
            if (onTop != null) taken.material = onTop;
            parts.takenRoots[i] = taken.rectTransform;
            parts.takenTexts[i] = taken;
        }

        // messages, the words for the VR wheels, and the combat meter in its panel
        status = Words("Status", centre, font, 460f, 730f, 1000f, 90f, 28, TextAnchor.MiddleCenter, Cream);
        bar = Words("Bar", t, font, 360f, 786f, 1200f, 100f, 20, TextAnchor.LowerCenter, Cream);
        Box("MeterPanel", right, white, 0f, 0f, 300f, 320f, new Color(0.122f, 0.106f, 0.133f, 0.88f));
        // the headline, damage and healing a second, with the threat bar under it and the breakdown under that
        parts.meterHead = Words("MeterHead", right, font, 16f, 8f, 268f, 34f, 26, TextAnchor.MiddleLeft, ChargeGold);
        parts.meterHead.text = "0 DPS   0 HPS";
        Image threatFrame = Box("Threat", right, white, 14f, 46f, 272f, 24f, Ink);
        parts.threatRoot = threatFrame.gameObject;
        Box("Track", threatFrame.transform, white, 2f, 2f, 268f, 20f, new Color(0.082f, 0.071f, 0.09f, 0.9f));
        parts.threatFill = Fill(Box("Fill", threatFrame.transform, white, 2f, 2f, 268f, 20f, ChargeGold), Image.FillMethod.Horizontal, 0);
        // a line at ten elevenths of the bar: where the player's threat equals the target's
        Box("Even", threatFrame.transform, white, 2f + 268f / 1.1f, 2f, 2f, 20f, Cream);
        parts.threatText = Words("Text", threatFrame.transform, font, 8f, 0f, 260f, 24f, 14, TextAnchor.MiddleLeft, Cream);
        threatFrame.gameObject.SetActive(false);
        meter = Words("Meter", right, font, 16f, 78f, 268f, 236f, 16, TextAnchor.UpperLeft, Cream);
        meter.horizontalOverflow = HorizontalWrapMode.Wrap;

        // the five parts, each with the box that edit mode outlines and the name on its chip
        // The parts keep their numbers, so a layout saved before a rebuild still fits; new parts go on the end
        RectTransform[] layers = { v, actionRect, holdLayer, messages, right, raidLayer, partyLayer, gridLayer, res, xpLayer, buffLayer, debuffLayer, quickLayer, questLayer };
        string[] names = { "VITALS", "ACTION BAR", "HOLD BAR", "MESSAGES", "COMBAT METER", "RAID BOSS", "PARTY FRAMES", "RAID FRAMES", "RESOURCE", "EXPERIENCE", "BUFFS", "DEBUFFS", "QUICK SLOTS", "QUEST TRACKER" };
        float[,] boxes = { { 36f, 866f, 484f, 160f }, { 396f, 948f, 1128f, 108f }, { 790f, 668f, 340f, 64f }, { 460f, 730f, 1000f, 90f }, { 0f, 0f, 300f, 320f },
            { 470f, 90f, 980f, 266f }, { 20f, 292f, 308f, 296f }, { 20f, 596f, 308f, 186f },
            { 1400f, 936f, 484f, 110f }, { 530f, 1046f, 860f, 30f }, { 1584f, 34f, 312f, 208f }, { 24f, 34f, 312f, 208f },
            { 1296f, 836f, 224f, 96f }, { 1584f, 250f, 312f, 170f } };
        for (int i = 0; i < layers.Length; i++)
        {
            RectTransform layer = layers[i];
            float bx = boxes[i, 0], by = boxes[i, 1], bw = boxes[i, 2], bh = boxes[i, 3];
            Vector2 size = layer.sizeDelta;
            Repivot(layer, new Vector2((bx + bw * 0.5f) / size.x, 1f - (by + bh * 0.5f) / size.y));
            EditFrame(parts, i, layer, font, white, bx, by, bw, bh, names[i]);
            parts.editParts[i] = layer;
            parts.editHalf[i] = new Vector2(bw * 0.5f, bh * 0.5f);
            parts.editNames[i] = names[i];
        }
        // The display is a projection in front of the player: the parts at the sides lean away toward the middle of
        // the view, as if it were wrapped around them. Each turns about its own middle, so edit mode moves it as before
        v.localRotation = Quaternion.Euler(0f, -14f, 0f);
        partyLayer.localRotation = Quaternion.Euler(0f, -10f, 0f);
        gridLayer.localRotation = Quaternion.Euler(0f, -10f, 0f);
        debuffLayer.localRotation = Quaternion.Euler(0f, -10f, 0f);
        res.localRotation = Quaternion.Euler(0f, 14f, 0f);
        right.localRotation = Quaternion.Euler(0f, 10f, 0f);
        buffLayer.localRotation = Quaternion.Euler(0f, 10f, 0f);
        questLayer.localRotation = Quaternion.Euler(0f, 10f, 0f);
        // the leaning wings come toward the eye at their outer edges, which pushed them off the screen: each side sits further in
        Vector2 inward = new Vector2(SideInset, 0f);
        v.anchoredPosition += inward;
        partyLayer.anchoredPosition += inward;
        gridLayer.anchoredPosition += inward;
        debuffLayer.anchoredPosition += inward;
        res.anchoredPosition -= inward;
        right.anchoredPosition -= inward;
        buffLayer.anchoredPosition -= inward;
        questLayer.anchoredPosition -= inward;
        parts.leanLeft = new RectTransform[] { v, partyLayer, gridLayer, debuffLayer };
        parts.leanRight = new RectTransform[] { res, right, buffLayer, questLayer };
        BuildEditUi(rect, font, white, parts);
        // the display draws over everything, so the sword, the revolvers or a wall never hide it
        Material hudOnTop = OnTop();
        if (hudOnTop != null)
        {
            foreach (Graphic g in hud.GetComponentsInChildren<Graphic>(true)) g.material = hudOnTop;
        }
        canvas.sortingOrder = 100;
        return hud;
    }

    /// <summary>
    /// One ability slot: frame, back, icon, the shade that drains on cooldown, the fill that rises
    /// while held, and the seconds. With a key, a small chip names it. The parts go into the
    /// arrays that EwHud reads, at this index.
    /// </summary>
    private static Image Slot(HudParts parts, int index, Transform parent, Sprite shape, float x, float top, float size, Font font, string key)
    {
        Image frame = Box("Slot" + index, parent, shape, x, top, size, size, Ink);
        Transform s = frame.transform;
        Box("Back", s, shape, 3f, 3f, size - 6f, size - 6f, Ink2);
        float iconSize = Mathf.Round(size * 0.6f);
        Image icon = Box("Icon", s, null, (size - iconSize) * 0.5f, (size - iconSize) * 0.5f, iconSize, iconSize, Cream);
        icon.preserveAspect = true;
        icon.enabled = false;
        Image shade = Fill(Box("Shade", s, shape, 3f, 3f, size - 6f, size - 6f, new Color(0.082f, 0.071f, 0.09f, 0.72f)), Image.FillMethod.Vertical, 1);
        shade.enabled = false;
        Image holdFill = Fill(Box("HoldFill", s, shape, 3f, 3f, size - 6f, size - 6f, new Color(0.957f, 0.925f, 0.863f, 0.3f)), Image.FillMethod.Vertical, 0);
        holdFill.enabled = false;
        Text time = Words("Time", s, font, 0f, 0f, size, size, Mathf.RoundToInt(size * 0.42f), TextAnchor.MiddleCenter, Cream);
        if (key != null)
        {
            float keyWidth = 14f + key.Length * 9f;
            Image chip = Box("Key", s, shape, -3f, -13f, keyWidth, 20f, Cream);
            Text keyText = Label("KeyText", chip.transform, font, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -1f), new Vector2(keyWidth, 20f), 15, TextAnchor.MiddleCenter);
            keyText.color = Ink;
            keyText.text = key;
            Outline edge = keyText.GetComponent<Outline>();
            if (edge != null) Object.DestroyImmediate(edge);
            if (index == 12 || index == 13)
            {
                // in VR these two say how the hands use them, so EwHud rewrites and widens them
                parts.vrKeyChips[index - 12] = chip.rectTransform;
                parts.vrKeyTexts[index - 12] = keyText;
            }
        }
        parts.slotFrame[index] = frame;
        parts.slotIcon[index] = icon;
        parts.slotShade[index] = shade;
        parts.slotHold[index] = holdFill;
        parts.slotTime[index] = time;
        return frame;
    }

    /// <summary>
    /// The two wheels of VR and the two badges that show what an arm has picked. A wheel is a
    /// small canvas, 34 cm across, that EwCombat holds where the grip closed: four round slots
    /// in a ring, a dot that follows the hand, and the name of the place the hand is over.
    /// Their slots are numbers 14 to 21 of the arrays, four for the main arm and then four
    /// for the off arm.
    /// </summary>
    private static void BuildWheels(Transform root, Font font, HudParts parts)
    {
        Sprite disc = UiSprite("EwUi_disc");
        Sprite quickDraw = UiSprite("EwIcon_quick_draw");
        GameObject holder = new GameObject("Wheels");
        holder.transform.SetParent(root, false);
        float[] degrees = { 0f, 90f, 270f, 180f };       // up, right, left, down
        for (int arm = 0; arm < 2; arm++)
        {
            GameObject go = new GameObject("Wheel" + arm, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(holder.transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(420f, 480f);
            rt.pivot = new Vector2(0.5f, 1f - 210f / 480f);      // the ring's middle is the canvas's own origin
            rt.localScale = new Vector3(WheelMetresPerPixel, WheelMetresPerPixel, WheelMetresPerPixel);

            Box("Ring", rt, disc, 20f, 20f, 380f, 380f, new Color(0.082f, 0.071f, 0.09f, 0.45f));
            // the middle is as wide as the dead zone of 6 cm: let go inside it for the weapon attack
            Box("Middle", rt, disc, 135f, 135f, 150f, 150f, new Color(0.173f, 0.153f, 0.192f, 0.9f));
            Image weapon = Box("Weapon", rt, quickDraw, 188f, 188f, 44f, 44f, new Color(0.725f, 0.69f, 0.635f, 1f));
            weapon.preserveAspect = true;
            for (int place = 0; place < 4; place++)
            {
                float a = degrees[place] * Mathf.Deg2Rad;
                float cx = 210f + 140f * Mathf.Sin(a);
                float cy = 210f - 140f * Mathf.Cos(a);
                Image frame = Slot(parts, EwHud.WheelSlots + arm * 4 + place, rt, disc, cx - 42f, cy - 42f, 84f, font, null);
                // turn about its own middle, so the picked slot can grow in place
                RectTransform slotRect = frame.rectTransform;
                slotRect.pivot = new Vector2(0.5f, 0.5f);
                slotRect.anchoredPosition = new Vector2(cx, -cy);
                parts.wheelSlotRects[arm * 4 + place] = slotRect;
            }
            Image cursor = Box("Cursor", rt, disc, 199f, 199f, 22f, 22f, Cream);
            cursor.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            cursor.rectTransform.anchoredPosition = new Vector2(210f, -210f);
            Text label = Words("Label", rt, font, 0f, 420f, 420f, 50f, 34, TextAnchor.MiddleCenter, Cream);
            parts.wheelRoots[arm] = go.transform;
            parts.wheelCursors[arm] = cursor.rectTransform;
            parts.wheelLabels[arm] = label;
            foreach (Transform child in go.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = BodyLayer;
            go.SetActive(false);

            GameObject badge = new GameObject("Armed" + arm, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            badge.transform.SetParent(holder.transform, false);
            badge.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            badge.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 3f;
            RectTransform badgeRect = badge.GetComponent<RectTransform>();
            badgeRect.sizeDelta = new Vector2(100f, 100f);
            badgeRect.localScale = new Vector3(WheelMetresPerPixel, WheelMetresPerPixel, WheelMetresPerPixel);
            Box("Frame", badgeRect, disc, 0f, 0f, 100f, 100f, Cream);
            Box("Back", badgeRect, disc, 5f, 5f, 90f, 90f, Ink2);
            Image armedIcon = Box("Icon", badgeRect, null, 22f, 22f, 56f, 56f, Cream);
            armedIcon.preserveAspect = true;
            parts.armedRoots[arm] = badge.transform;
            parts.armedIcons[arm] = armedIcon;
            foreach (Transform child in badge.GetComponentsInChildren<Transform>(true)) child.gameObject.layer = BodyLayer;
            badge.SetActive(false);
        }
    }

    /// <summary>
    /// The pool of floating combat text: 32 small canvases in the world, each with one Text in
    /// Edenward Strike. EwHud places, turns and fades them.
    /// </summary>
    /// <summary>
    /// The material for combat text: Edenward/UI On Top, which skips the depth test and draws after
    /// everything else, so a number is never hidden inside a large enemy or behind the ground.
    /// </summary>
    private static Material OnTop()
    {
        Shader shader = Shader.Find("Edenward/UI On Top");
        if (shader == null)
        {
            Debug.LogWarning("[Edenward] The shader Edenward/UI On Top was not found, so combat text can hide inside large enemies. Pull the repository again.");
            return null;
        }
        string path = Folder + "/UI_OnTop.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        m.renderQueue = 4000;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static void BuildNumbers(Transform root, Font strike, HudParts parts)
    {
        GameObject pool = new GameObject("CombatText");
        pool.transform.SetParent(root, false);
        Material onTop = OnTop();
        for (int i = 0; i < parts.numberRoots.Length; i++)
        {
            GameObject go = new GameObject("Number" + i, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(pool.transform, false);
            go.layer = BodyLayer;
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.GetComponent<Canvas>().sortingOrder = 50;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(600f, 140f);
            rt.localScale = new Vector3(0.002f, 0.002f, 0.002f);
            Vector2 middle = new Vector2(0.5f, 0.5f);
            Text text = Label("Text", rt, strike, middle, middle, Vector2.zero, new Vector2(600f, 140f), 96, TextAnchor.MiddleCenter);
            text.gameObject.layer = BodyLayer;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (onTop != null) text.material = onTop;
            Outline edge = text.GetComponent<Outline>();
            if (edge != null)
            {
                edge.effectColor = Ink;
                edge.effectDistance = new Vector2(5f, -5f);
            }
            parts.numberRoots[i] = go.transform;
            parts.numberTexts[i] = text;
            go.SetActive(false);
        }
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
