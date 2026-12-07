using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The tablet: the game's menu (design document, section 19). Eight pages on a board that opens
/// in front of the player and stays where it opened, so the player can look across it.
///
/// Four pages work. Abilities is laid out as on the design canvas: the twenty abilities as rows
/// in three columns, a hover card with a placeholder clip, and the two hands as dots at the
/// bottom. Dragging an ability onto a hand opens that hand's wheel, and dropping it on a place
/// puts it there. Grid is the passive grid: three lines of twelve nodes, bought in order, with a
/// split for each of four loadouts. Character reads the test character's numbers. Settings has
/// the settings that exist in the proving ground.
///
/// On desktop the pointer is the middle of the view, so this script works out for itself what
/// the pointer is on and reads the mouse button. That needs nothing from VRChat's interface
/// events. In VR, where the pointer is a laser from either hand, each button's Event Trigger
/// reports the pointer coming, going, pressing and letting go.
///
/// Desktop: I opens and closes it, P opens Abilities, M the map and L the quests. In VR a post in
/// the world opens it until the off-hand gesture is designed.
///
/// Everything it shows is built by Edenward > Build proving ground, which fills the lists below.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTablet : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwHud ui;
    public EwTelegraphs telegraphs;
    public EwMainArmSwitch mainArmSwitch;
    [Tooltip("The combat meter's panel on the display, for the setting that hides it.")]
    public GameObject meterPanel;
    [Tooltip("Edit mode for the display, which the Settings page opens.")]
    public EwHudEdit hudEdit;
    [Tooltip("The Inventory page: it draws itself and is told what is pointed at and clicked.")]
    public EwGearPage gear;
    [Tooltip("The pages added in code drop 45, each of which draws itself the same way: Supplies, the vendor, bank and postmaster, the quests, the map, and the character board with its kiosks.")]
    public EwSupplies supplies;
    public EwStorage storage;
    public EwQuests quests;
    public EwMapPage map;
    public EwCharacters characters;
    [HideInInspector] public int slot;         // the character in play, set by the character board: its tiers, grid and wheels have their own keys
    [Header("The hologram, set by the builder")]
    [Tooltip("The glass the board's pictures are drawn in, the text's own material, and the projector's light. With the photosensitivity setting on, nothing on them moves.")]
    public Material holoPanel;
    public Material holoText;
    public Material holoBeam;
    [Tooltip("How far the board leans, in degrees: x tips its top away, y turns one edge away. Borderlands 2's menus hang askew like this.")]
    public Vector2 holoTilt = new Vector2(3f, -6f);
    [Tooltip("Written by the builder. If it is not this script's own number, the proving ground was built by an older version.")]
    public int builtVersion;

    [Header("The board")]
    [Tooltip("The tablet's canvas. Shown while the tablet is open.")]
    public GameObject root;
    public Text title;
    [Tooltip("Health and Charge on the rail, since the display is put away while the tablet is open on desktop.")]
    public Text vitals;
    public GameObject[] pages;
    public Image[] tabFrames;
    public Text[] tabTexts;

    [Header("Effects page: a list of what is on the player, as Destiny 2 lists buffs and debuffs")]
    public GameObject[] effectRows;
    public Image[] effectFrames;
    public Image[] effectIcons;
    public Text[] effectNames;
    public Text[] effectTimes;
    public Text[] effectWords;
    public Text[] effectKinds;
    public Text effectsEmpty;
    [Tooltip("Each ability's icon, by its row in the ability table, for the Effects page.")]
    public Sprite[] abilityIcons;
    [Tooltip("The icon for an effect that no ability gave.")]
    public Sprite effectBlank;

    [Header("Everything that can be pointed at: its corner, its size, what it is and which one")]
    public Transform[] hotSpots;
    public Vector2[] hotSizes;
    public int[] hotKinds;
    public int[] hotValues;

    [Header("Abilities page: the twenty rows")]
    public Image[] rowFrames;
    [Tooltip("Each row's box, which lifts a little under the pointer to say it can be carried.")]
    public Transform[] rowLifts;
    public Image[] rowShadows;
    [Tooltip("What stays behind where a row was, while the row is carried.")]
    public Image[] rowHoles;
    [Tooltip("Four tier boxes for each row, row by row: the edge, the inside and the number.")]
    public Image[] tierFrames;
    public Image[] tierBacks;
    public Text[] tierNumbers;
    [Tooltip("Each row's button that buys its next tier.")]
    public Image[] buyFrames;
    public Image[] buyBacks;
    public Text[] buyTexts;
    [Tooltip("The chip at the top of the page that says how many tier points are left.")]
    public Image pointsFrame;
    public Image pointsBack;
    public Text pointsText;
    public Text classText;
    public GameObject[] rowKeyChips;
    [Tooltip("The Abilities page's rows of each class: 0 the Gunslinger's, 1 the Vanguard's. The page shows the class in play.")]
    public GameObject[] classRows;
    public Text[] rowKeyTexts;
    public Sprite[] rowIcons;
    public Color[] rowColours;

    [Header("Abilities page: the two hands, the main arm first")]
    [Tooltip("A hand at rest: its dot, its four small dots and its words.")]
    public GameObject[] handRoots;
    [Tooltip("Five small dots for each hand, lit for each place that is filled.")]
    public Image[] handMinis;
    public Text[] handLetters;
    public Text[] handSides;
    public Text[] handHints;
    [Tooltip("A hand's wheel, open: a disc with the four places.")]
    public GameObject[] wheelRoots;
    public Text[] wheelTitles;
    public Text[] wheelLetters;
    [Tooltip("The eight places: four on the main arm, then four on the off arm.")]
    public Image[] placeFrames;
    public Transform[] placeLifts;
    public Image[] placeShadows;
    public Image[] placeIcons;
    public Text[] placeNames;
    public GameObject backdrop;
    public Image takeOffFrame;
    public Text takeOffText;

    [Header("The hover card")]
    public GameObject card;
    public Text cardName;
    public Text cardDoes;
    public Text cardRole;
    public Text cardWords;
    public Text cardCooldown;
    public Text cardCharge;
    public Text cardShape;
    public Text cardTier;
    [Tooltip("The line at the foot of the card: what the next tier does.")]
    public Text cardNext;
    [Tooltip("Six placeholder clips: line, cone, circle round the player, placed circle, ring, no shape.")]
    public GameObject[] clipRoots;
    public Image[] clipOutlines;
    public Image[] clipFills;
    [Header("The shrunk row that follows the pointer during a drag, on desktop: icon, name and what it does")]
    public GameObject dragRow;
    public Image dragIcon;
    public Text dragName;
    public Text dragDoes;

    [Header("The comparison: the carried ability beside the one in the place the pointer is on")]
    public GameObject compareCard;
    public Image[] compareIcons;
    public Text[] compareNames;
    public Text[] compareDoes;
    public Text[] compareRoles;
    public Text[] compareCooldowns;
    public Text[] compareCharges;
    public Text[] compareShapes;
    public Text[] compareWords;
    public Text compareAction;

    [Header("Grid page: the hexagon of 45 nodes in six sections, as EwGridData numbers them")]
    [Tooltip("The gold ring round a node that can be bought now.")]
    public Image[] nodeRings;
    public Image[] nodeEdges;
    public Image[] nodeInners;
    [Tooltip("A stat node's ranks, or an AMP's cost.")]
    public Text[] nodeNumbers;
    [Tooltip("Each section's slice of the hexagon, tinted brighter as its tiers open.")]
    public Image[] wedges;
    public Text[] sectionNames;
    public Text[] sectionCounts;
    [Tooltip("Each section's three tier marks, T1, T2 and T3, section by section.")]
    public Image[] sectionTiers;
    public Color[] sectionColours;
    public Text gridCentreText;
    public Text gridCentreSub;
    public Image gridPointsFrame;
    public Image gridPointsBack;
    public Text gridPointsText;
    public Text gridClassText;
    public Image[] loadoutFrames;
    public Image[] loadoutBacks;
    public Text[] loadoutTexts;
    [Tooltip("What the stat nodes add up to, a line each.")]
    public Text gridSummaryText;
    [Tooltip("The AMPs owned, by name.")]
    public Text gridAmpsText;
    public Text gridRoleText;
    public Text gridTotalText;
    public Text gridSpentText;
    public Text gridLevelsText;
    public Text gridFoundText;
    public Image[] gridFoundPips;
    [Tooltip("The card that says what the node under the pointer gives.")]
    public Text tipTitle;
    public Text tipKind;
    public Text tipText;
    public Text tipState;
    [Header("Settings page: every drawn choice, its setting and its number")]
    public Image[] optionFrames;
    public Image[] optionBacks;
    public Text[] optionTexts;
    public int[] optionSetting;
    public int[] optionChoice;
    [Tooltip("For each setting that is a bar, its fill and its value; empty for the rest.")]
    public Image[] settingBars;
    public Text[] settingBarTexts;
    [Tooltip("Four chips that show the chosen telegraph colours: enemy, yours, ally, healing.")]
    public Image[] telegraphChips;
    [Tooltip("The canvas's colours for the chips, four a set: standard, red-green, blue-yellow.")]
    public Color[] telegraphPreview;
    [Tooltip("The reticle preview: dot, ring, and the cross's two bars.")]
    public Image[] reticlePreview;
    public RectTransform reticlePreviewScale;
    public Text editText;
    public Text editNote;
    [Header("Character page")]
    public Text charName;
    public Text charLevel;
    public Text charToLevel;
    public Text charClassLevel;
    [Tooltip("The Character page's class list, a row for each class in EwClassData's order: a click on a row changes to that class, as a gear set does in Final Fantasy XIV.")]
    public Image[] classRowFrames;
    public Image[] classRowBacks;
    public Text[] classRowNames;
    public Text[] classRowLevels;
    public GameObject[] classRowChips;
    public Text charClassName;
    public Image charClassIcon;
    public Sprite[] classIcons;
    public Color[] classColours;
    public Text charRowName;
    public Text charRowLine;
    [Tooltip("Power, precision, tempo, flow, guard, health, armor, shield.")]
    public Text[] statValues;
    [Tooltip("The line under the stats that says what the grid adds.")]
    public Text statGrid;

    [Header("Desktop keys")]
    public KeyCode openKey = KeyCode.I;
    public KeyCode abilitiesKey = KeyCode.P;
    public KeyCode mapKey = KeyCode.M;
    public KeyCode questsKey = KeyCode.L;

    // what can be pointed at
    public const int KindTab = 0;
    public const int KindRow = 1;
    public const int KindPlace = 2;
    public const int KindTakeOff = 3;
    public const int KindSetting = 4;
    public const int KindToggle = 5;
    public const int KindClose = 6;
    public const int KindHand = 7;
    public const int KindDisc = 8;
    public const int KindBuy = 9;
    public const int KindReset = 10;
    public const int KindNode = 11;
    public const int KindLoadout = 12;
    public const int KindGridReset = 13;
    public const int KindEdit = 14;
    public const int KindSettingsReset = 15;
    public const int KindClass = 16;
    public const int KindGearSlot = 17;       // the Inventory page: a worn slot, a tray place, a box place, a button
    public const int KindGearTray = 18;
    public const int KindGearBox = 19;
    public const int KindGearButton = 20;
    public const int KindSupply = 21;         // the Supplies page: a place, or 100 and 101 for the quick slots
    public const int KindSupplyButton = 22;
    public const int KindStore = 23;          // the vendor, bank and postmaster: a place or a row (EwStorage's bases)
    public const int KindStoreButton = 24;
    public const int KindQuest = 25;          // the Quests page: a row of the log
    public const int KindQuestButton = 26;
    public const int KindMap = 27;            // the Map page: a tab
    public const int KindChar = 28;           // the character board and the kiosks: a slot or a choice
    public const int KindCharButton = 29;
    public const int KindStation = 30;        // a post in the world that opens one of these pages: the value is the page

    public const int PageCharacter = 0;
    public const int PageAbilities = 1;
    public const int PageGrid = 2;
    public const int PageInventory = 3;
    public const int PageQuests = 4;
    public const int PageMap = 5;
    public const int PageGroup = 6;
    public const int PageSettings = 7;
    public const int PageEffects = 8;
    public const int PageSupplies = 9;        // the second page of Inventory, which keeps the Inventory tab lit
    public const int PageVendor = 10;         // these five open from posts in the world and have no tab
    public const int PageBank = 11;
    public const int PagePost = 12;
    public const int PageBoard = 13;
    public const int PageKiosk = 14;

    /// <summary>Raised whenever the builder has to make the tablet differently.</summary>
    public const int Version = 39;

    private const string KeyMainArm = "ew_main_arm_right";
    private const string KeyPhoto = "ew_photosensitive";
    private const string KeyMeterHidden = "ew_meter_hidden";
    private const string KeyNumbersOff = "ew_numbers_off";
    private const string KeyPlace = "ew_pg_place_";     // the proving ground's loadout, one number for each place
    private const string KeyPlaceVanguard = "ew_pg_vplace_";   // the Vanguard's loadout, the same way
    private const string KeyPlaceFour = "w4_";     // after the place key: the wheels saved four places an arm (older saves had five)
    private const int PerArm = 4;                   // places on one arm's wheel
    private const int Places = 8;                   // places on both
    private const string KeyTier = "ew_pg_tier_";       // the proving ground's tiers, one number for each ability, by its key
    // the grid: each class's loadout's ranks packed into three numbers of 15 nodes each, 2 bits a node:
    // ew_pg_amp_1_0_2 is the Vanguard's loadout 1, nodes 30 to 44. ew_pg_amp_lo_1 is the Vanguard's loadout in use
    private const string KeyAmp = "ew_pg_amp_";
    private const string KeyAmpLoadout = "ew_pg_amp_lo_";
    private const string KeySetting = "ew_set_";           // each setting's choice, by its key

    private VRCPlayerApi me;
    private bool inVR;
    private bool stale;                   // built by an older version: say so and do nothing else
    private bool open;
    [Tooltip("Levels: what each class's level opens (code drop 47).")]
    public EwLevels levels;
    [HideInInspector] public bool sealedShut;    // set by the title area (code drop 46)
    private int page = PageAbilities;
    private float refreshAt;
    private Vector3 baseScale;
    // the hologram is thrown up from a line when it opens and folds back to one when it closes
    private const float BootSeconds = 0.16f;
    private const float FoldSeconds = 0.1f;
    private Vector3 openScale;
    private float bootUntil;
    private bool folding;
    private float foldAt;

    // the pointer
    private int hoverKind = -1;
    private int hoverValue = -1;
    private float hoverSince;
    private bool pressed;
    private int pressKind = -1;
    private int pressValue = -1;
    private bool carrying;                // desktop: the pressed row has moved and is being carried
    private Vector3 pressPoint;
    private Vector3 grabOffset;           // where on the row it was taken, so the row moves with the pointer as it was held
    private float ghostScale = 1f;
    private float[] rowScale;
    private float[] placeScale;
    private float[] abCooldown;
    private Vector3[] hotAt;              // each hot spot's top left corner, measured on the board
    private Vector3 pointerAt;            // desktop: where the middle of the view meets the board

    // the Abilities page
    private int pick = -1;                // the row picked up, -1 for none
    private int pickBefore = -1;          // what was picked up when the press began
    private int openArm = -1;             // the hand whose wheel is open, -1 for none
    private float leftWheelAt;
    private int rows;
    private int[] rowAbility;             // each row's ability in EwAbilityTable, 0 when it is not in the game yet
    private int[] rowOfAbility;
    private string[] rowNames;
    private string[] rowDoes;
    private string[] rowRole;
    private string[] rowWords;
    private string[] rowCooldown;
    private string[] rowCharge;
    private string[] rowShape;
    private int[] rowLevel;
    private int[] rowClip;
    private int[] rowTier;                // each row's tier, 0 to 4
    private string[] rowKey;
    private string[] rowTier2;
    private string[] rowTier4;
    private int[] rowTierBuilt;
    private int[] rowGroup;
    private int[] rowClass;                  // 0 Gunslinger, 1 Vanguard
    private int[] rowArm;                    // 0 either wheel, 1 the main arm only, 2 the off arm only
    private int[] rowTierKind;               // what tiers 1 and 3 raise: EwAbilityTable's TIER_ constants
    private int shownClass = -1;             // the class whose rows the page shows
    private string notice = "";              // a refusal the page shows until the next pick
    private int clipShown = -1;

    private string[] names;
    private string[] pageNames;
    private Vector3 stationAt;              // where a station's page was opened: walking away closes it
    private int[] startPlaces;              // every class's wheels as the builder set them, for a new character
    private string[] placeKeys;
    private Color cream;
    private Color ink;
    private Color inkDeep;
    private Color ink3;
    private Color mute;
    private Color gold;
    private Color green;
    private const int EffectRows = 10;
    private string[] fxNames;
    private string[] fxWords;
    private float[] fxLeft;
    private bool[] fxBad;
    private int[] fxSource;
    // the grid: each class's four loadouts, each node's ranks in each, and each class's loadout in use
    private int[] ranks;
    private int[] loadouts;
    private int[] nodeSection;
    private int[] nodeTier;
    private string[] nodeName;
    private string[] nodeText;
    private string[] nodeStat;
    private float[] nodePer;
    private bool[] nodeBuilt;
    private string[] sectionNameWords;
    // settings: each one's choice, and what the data says about it
    private int[] choice;
    private int[] settingDefault;
    private string[] settingKeys;
    private bool[] settingBuilt;
    private bool[] settingBar;
    private int[] settingCount;
    private string[] settingOptions;
    private int[] settingWaits;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.122f, 0.106f, 0.133f, 1f);
        inkDeep = new Color(0.082f, 0.071f, 0.09f, 1f);
        ink3 = new Color(0.271f, 0.243f, 0.302f, 1f);
        mute = new Color(0.725f, 0.69f, 0.635f, 1f);
        gold = new Color(1f, 0.769f, 0.18f, 1f);
        green = new Color(0.482f, 0.894f, 0.541f, 1f);
        abCooldown = EwAbilityTable.Cooldown();
        names = EwAbilityTable.Name();
        pageNames = new string[] { "CHARACTER", "ABILITIES", "GRID", "INVENTORY", "QUESTS", "MAP", "GROUP", "SETTINGS", "EFFECTS",
            "SUPPLIES", "VENDOR", "BANK", "POSTMASTER", "CHARACTERS", "NEW CHARACTER" };
        fxNames = new string[EffectRows];
        fxWords = new string[EffectRows];
        fxLeft = new float[EffectRows];
        fxBad = new bool[EffectRows];
        fxSource = new int[EffectRows];
        placeKeys = new string[] { "1", "2", "3", "4", "5", "6", "7", "8" };
        ranks = new int[EwGridData.Classes * 4 * EwGridData.Count];
        loadouts = new int[EwGridData.Classes];
        nodeSection = EwGridData.Section();
        nodeTier = EwGridData.Tier();
        nodeName = EwGridData.Name();
        nodeText = EwGridData.Text();
        nodeStat = EwGridData.StatLine();
        nodePer = EwGridData.PerRank();
        nodeBuilt = EwGridData.Built();
        sectionNameWords = EwGridData.SectionName();
        settingDefault = EwSettingsData.Default();
        settingKeys = EwSettingsData.Key();
        settingBuilt = EwSettingsData.Built();
        settingBar = EwSettingsData.Bar();
        settingWaits = EwSettingsData.Unbuilt();
        string[] options = EwSettingsData.Options();
        settingCount = new int[EwSettingsData.COUNT];
        settingOptions = new string[EwSettingsData.COUNT];
        choice = new int[EwSettingsData.COUNT];
        for (int k = 0; k < EwSettingsData.COUNT; k++)
        {
            settingCount[k] = options[k].Split('|').Length;
            settingOptions[k] = options[k];
            choice[k] = settingDefault[k];
            // the main arm is set by the combat manager and the switch in the world
            if (k != EwSettingsData.MAIN_ARM) ApplySetting(k);
        }

        rows = EwAbilityPage.COUNT;
        rowNames = EwAbilityPage.Name();
        rowDoes = EwAbilityPage.Does();
        rowRole = EwAbilityPage.Role();
        rowWords = EwAbilityPage.Describe();
        rowCooldown = EwAbilityPage.Cooldown();
        rowCharge = EwAbilityPage.Charge();
        rowShape = EwAbilityPage.Shape();
        rowLevel = EwAbilityPage.Level();
        rowClip = EwAbilityPage.Clip();
        rowKey = EwAbilityPage.Key();
        rowTier2 = EwAbilityPage.Tier2();
        rowTier4 = EwAbilityPage.Tier4();
        rowTierBuilt = EwAbilityPage.TierBuilt();
        rowGroup = EwAbilityPage.Group();
        rowClass = EwAbilityPage.ClassOf();
        rowArm = EwAbilityPage.Arm();
        rowTierKind = EwAbilityPage.TierKind();
        rowTier = new int[rows];
        rowScale = new float[rows];
        for (int row = 0; row < rows; row++) rowScale[row] = 1f;
        placeScale = new float[Places];
        for (int i = 0; i < Places; i++) placeScale[i] = 1f;
        // match the page's rows to the game's abilities by name
        int[] slots = EwAbilityTable.Slot();
        rowAbility = new int[rows];
        rowOfAbility = new int[names.Length];
        for (int ab = 0; ab < names.Length; ab++) rowOfAbility[ab] = -1;
        for (int row = 0; row < rows; row++)
        {
            for (int ab = 1; ab < names.Length; ab++)
            {
                if (slots[ab] == EwAbilityTable.SLOT_WHEEL && names[ab].ToUpper() == rowNames[row])
                {
                    rowAbility[row] = ab;
                    rowOfAbility[ab] = row;
                }
            }
        }

        stale = builtVersion != Version;
        if (stale)
        {
            Debug.LogWarning("[EwTablet] This proving ground was built by an older version of the tablet. Choose Edenward > Build proving ground to build it again.");
        }
        if (root != null)
        {
            // where each thing that can be pointed at sits on the board, read once while the board is still shown
            Transform board = root.transform;
            int count = hotSpots != null ? hotSpots.Length : 0;
            hotAt = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                if (hotSpots[i] != null) hotAt[i] = board.InverseTransformPoint(hotSpots[i].position);
            }
            baseScale = board.localScale;
            root.SetActive(false);
        }
        if (card != null) card.SetActive(false);
        if (dragRow != null) dragRow.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        // both hands at rest, no wheel open
        for (int arm = 0; arm < 2; arm++)
        {
            if (wheelRoots != null && arm < wheelRoots.Length && wheelRoots[arm] != null) wheelRoots[arm].SetActive(false);
            if (handRoots != null && arm < handRoots.Length && handRoots[arm] != null) handRoots[arm].SetActive(true);
        }
        if (backdrop != null) backdrop.SetActive(false);
    }

    private void Update()
    {
        if (!Utilities.IsValid(me) || root == null) return;
        // a station's page closes when the player walks away from where it was opened
        if (open && page >= PageVendor && (me.GetPosition() - stationAt).sqrMagnitude > EwTuning.STATION_REACH * EwTuning.STATION_REACH) Close();
        if (folding)
        {
            float shut = (Time.time - foldAt) / FoldSeconds;
            if (shut >= 1f)
            {
                folding = false;
                root.SetActive(false);
            }
            else root.transform.localScale = new Vector3(openScale.x, openScale.y * Mathf.Max(0.03f, 1f - shut), openScale.z);
        }
        if (hudEdit != null && hudEdit._IsEditing()) return;
        if (!inVR)
        {
            if (Input.GetKeyDown(openKey)) Toggle();
            else if (Input.GetKeyDown(abilitiesKey)) KeyPage(PageAbilities);
            else if (Input.GetKeyDown(mapKey)) KeyPage(PageMap);
            else if (Input.GetKeyDown(questsKey)) KeyPage(PageQuests);
        }
        if (!open) return;
        if (bootUntil > 0f)
        {
            float up = 1f - (bootUntil - Time.time) / BootSeconds;
            if (up >= 1f)
            {
                bootUntil = 0f;
                root.transform.localScale = openScale;
            }
            else root.transform.localScale = new Vector3(openScale.x, openScale.y * (0.03f + 0.97f * up * (2f - up)), openScale.z);
        }
        // walking away puts it down
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 away = root.transform.position - head.position;
        if (away.sqrMagnitude > 9f)
        {
            Close();
            return;
        }
        if (stale) return;
        if (!inVR)
        {
            FindPointer(head.position, head.rotation * Vector3.forward);
            if (Input.GetMouseButtonDown(0)) Down(hoverKind, hoverValue);
            // a press on a row or a place becomes a carry once the pointer moves off it, or 10 pixels
            if (pressed && !carrying && pick >= 0 && page == PageAbilities && (pressKind == KindRow || pressKind == KindPlace))
            {
                Vector3 moved = pointerAt - pressPoint;
                if (moved.sqrMagnitude > 100f || hoverKind != pressKind || hoverValue != pressValue) StartCarry();
            }
            if (Input.GetMouseButtonUp(0)) Up();
            if (carrying) MoveGhost();
        }
        if (page == PageAbilities) AnimateLifts();
        // a wheel closes a moment after the pointer leaves it
        if (openArm >= 0)
        {
            bool onWheel = (hoverKind == KindDisc || hoverKind == KindHand) && hoverValue == openArm;
            if (hoverKind == KindPlace && hoverValue / PerArm == openArm) onWheel = true;
            if (onWheel) leftWheelAt = Time.time;
            else if (Time.time - leftWheelAt > 0.35f) SetWheel(-1);
        }
        if (Time.time >= refreshAt) Refresh();
        if (card != null && card.activeSelf) PlayClip();
    }

    // ---- opening and closing ----------------------------------------------------------------

    /// <summary>A page's own key: opens the tablet on that page, or closes it when that page is already showing.</summary>
    private void KeyPage(int which)
    {
        if (open && page == which) Close();
        else Open(which);
    }

    private void Toggle()
    {
        if (open) Close();
        else Open(page);
    }

    private void Open(int which)
    {
        if (sealedShut) return;                 // the title area: nothing opens until a character is in the world
        if (root == null || !Utilities.IsValid(me)) return;
        if (!open)
        {
            // it opens in front of the eyes and then stays there, so the player can look across it
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
            float far = inVR ? 0.9f : 1.05f;
            float size = inVR ? 0.6f : 1f;
            // a hologram hangs a little askew, as Borderlands 2's menus do
            Quaternion lean = facing * Quaternion.Euler(holoTilt.x, holoTilt.y, 0f);
            root.transform.SetPositionAndRotation(head.position + facing * new Vector3(0f, inVR ? -0.15f : 0f, far), lean);
            openScale = baseScale * size;
            // it is thrown up from a line: Update opens it over a moment
            root.transform.localScale = new Vector3(openScale.x, openScale.y * 0.03f, openScale.z);
            bootUntil = Time.time + BootSeconds;
            folding = false;
            root.SetActive(true);
            open = true;
            if (combat != null) combat.uiOpen = true;
            // on desktop the display would sit across the board, so it is put away until the tablet closes
            if (ui != null && !inVR) ui._Hide(true);
        }
        ShowPage(which);
    }

    private void Close()
    {
        open = false;
        pressed = false;
        EndCarry();
        pick = -1;
        hoverKind = -1;
        hoverValue = -1;
        SetWheel(-1);
        if (card != null) card.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        if (root != null && root.activeSelf)
        {
            // it folds to a line and goes out; before it has ever been opened there is nothing to fold
            bootUntil = 0f;
            if (openScale.x > 0f)
            {
                folding = true;
                foldAt = Time.time;
            }
            else root.SetActive(false);
        }
        if (combat != null) combat.uiOpen = false;
        if (ui != null && !inVR) ui._Hide(false);
    }

    private void ShowPage(int which)
    {
        if (which < 0 || which >= pageNames.Length) return;
        page = which;
        pressed = false;
        EndCarry();
        pick = -1;
        SetWheel(-1);
        if (card != null) card.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        if (pages != null)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null) pages[i].SetActive(i == which && !stale);
            }
        }
        if (title != null) title.text = stale ? "REBUILD NEEDED" : pageNames[which];
        int lit = which == PageSupplies ? PageInventory : which;
        if (tabFrames != null)
        {
            for (int i = 0; i < tabFrames.Length; i++)
            {
                if (tabFrames[i] != null) tabFrames[i].color = i == lit ? cream : inkDeep;
                if (tabTexts != null && i < tabTexts.Length && tabTexts[i] != null) tabTexts[i].color = i == lit ? ink : cream;
            }
        }
        if ((which == PageVendor || which == PageBank || which == PagePost) && storage != null) storage._Opened(which);
        if ((which == PageBoard || which == PageKiosk) && characters != null) characters._Opened(which);
        if (which == PageQuests && quests != null) quests._Opened();
        Refresh();
    }

    // ---- the pointer ------------------------------------------------------------------------

    /// <summary>
    /// Desktop: the pointer is the middle of the view. This finds where that meets the board and
    /// which thing it is on. Later things in the list lie over earlier ones, so the last match wins.
    /// </summary>
    private void FindPointer(Vector3 from, Vector3 look)
    {
        Transform board = root.transform;
        int kind = -1;
        int value = -1;
        float along = Vector3.Dot(look, board.forward);
        if (along > 0.001f && hotAt != null)
        {
            Vector3 hit = from + look * (Vector3.Dot(board.position - from, board.forward) / along);
            pointerAt = board.InverseTransformPoint(hit);
            for (int i = hotAt.Length - 1; i >= 0; i--)
            {
                if (hotSpots[i] == null || !hotSpots[i].gameObject.activeInHierarchy) continue;
                Vector3 corner = hotAt[i];
                Vector2 size = hotSizes[i];
                if (pointerAt.x < corner.x || pointerAt.x > corner.x + size.x) continue;
                if (pointerAt.y > corner.y || pointerAt.y < corner.y - size.y) continue;
                kind = hotKinds[i];
                value = hotValues[i];
                break;
            }
        }
        SetHover(kind, value);
    }

    private void SetHover(int kind, int value)
    {
        if (kind == hoverKind && value == hoverValue) return;
        hoverKind = kind;
        hoverValue = value;
        hoverSince = Time.time;
        // carrying an ability onto a hand opens that hand's wheel
        if (pressed && pick >= 0 && kind == KindHand) SetWheel(value);
        ShowCard();
        if (pick >= 0 && page == PageAbilities) ShowAbilities();      // the place under a carried ability lights at once
        if (page == PageGrid) ShowGridTip();
        if (page == PageInventory && gear != null) gear._Hover(kind, value);
        if (page == PageSupplies && supplies != null) supplies._Hover(kind, value);
        if ((page == PageVendor || page == PageBank || page == PagePost) && storage != null) storage._Hover(kind, value);
        if (page == PageQuests && quests != null) quests._Hover(kind, value);
        if ((page == PageBoard || page == PageKiosk) && characters != null) characters._Hover(kind, value);
    }

    /// <summary>VR: the laser came onto, or left, a button. VRChat can send each twice; a repeat changes nothing.</summary>
    public void _Hover(int kind, int value, bool on)
    {
        if (!inVR || !open || stale) return;
        if (on) SetHover(kind, value);
        else if (hoverKind == kind && hoverValue == value) SetHover(-1, -1);
    }

    /// <summary>VR: the trigger was pulled with the laser on a button.</summary>
    public void _Down(int kind, int value)
    {
        if (!inVR || !open || stale) return;
        SetHover(kind, value);
        Down(kind, value);
    }

    /// <summary>VR: the trigger was let go.</summary>
    public void _Up()
    {
        if (!inVR || !open || stale) return;
        Up();
    }

    /// <summary>The post in the world, used with the hand or the mouse.</summary>
    public void _Clicked(int kind, int value)
    {
        if (kind == KindToggle) Toggle();
        else if (kind == KindStation && value >= PageVendor && value <= PageKiosk && Utilities.IsValid(me))
        {
            stationAt = me.GetPosition();
            if (open && page == value) Close();
            else Open(value);
        }
    }

    /// <summary>Whether a button is held down with the pointer still on it: the character board's Delete is held for three seconds.</summary>
    public bool _Holding(int kind, int value)
    {
        return open && pressed && pressKind == kind && pressValue == value && hoverKind == kind && hoverValue == value;
    }

    /// <summary>Whether the tablet is open on that page: the page scripts draw only then.</summary>
    public bool _ShowingPage(int which)
    {
        return open && !stale && page == which;
    }

    /// <summary>Puts the tablet away, for a script that is about to move the player (code drop 46).</summary>
    public void _Close()
    {
        if (open) Close();
    }

    /// <summary>Whether the tablet is open.</summary>
    public bool _IsOpen()
    {
        return open;
    }

    /// <summary>A page script's button that goes to another page: Supplies and back to the gear, or the board to its kiosks.</summary>
    public void _OpenPage(int which)
    {
        if (which == PageBoard || which == PageKiosk)
        {
            if (Utilities.IsValid(me) && !open) stationAt = me.GetPosition();
        }
        Open(which);
    }

    /// <summary>A gear loadout switches its class's grid to the split of the same number.</summary>
    public void _SetGridLoadout(int cls, int which)
    {
        if (cls < 0 || cls >= EwGridData.Classes || which < 0 || which > 3) return;
        loadouts[cls] = which;
        PlayerData.SetInt(S(KeyAmpLoadout) + cls.ToString(), which);
        ApplyGridOf(cls);
        if (open) Refresh();
    }

    /// <summary>A key of the character in play: the first character keeps the old keys, the others put their number after ew_pg.</summary>
    private string S(string key)
    {
        return slot == 0 ? key : key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    /// <summary>The character board picked another character: its tiers, grid and wheels come back, or the starting ones.</summary>
    public void _LoadSlot()
    {
        if (!Utilities.IsValid(me)) return;
        LoadCharacter(me);
        if (open) Refresh();
    }

    private bool Locked()
    {
        return combat == null || combat._InFight();
    }

    /// <summary>The class in play: 0 the Gunslinger, 1 the Vanguard.</summary>
    private int ClassNow()
    {
        if (combat == null) return 0;
        return Mathf.Clamp(combat.playerClass, 0, EwClassData.Count - 1);
    }

    private string ClassName(int cls)
    {
        return EwClassData.Name()[Mathf.Clamp(cls, 0, EwClassData.Count - 1)];
    }

    /// <summary>
    /// A row of the class list: the player changes to that class, out of combat only, as the design
    /// document's class rule and Final Fantasy XIV's gear sets have it. Each class keeps its own
    /// action set, tiers and grid, so changing back finds them as they were.
    /// </summary>
    private void ClassClicked(int cls)
    {
        if (combat == null || cls < 0 || cls >= EwClassData.Count) return;
        if (Locked())
        {
            combat._Say("The class cannot change in combat");
            return;
        }
        // another class opens once any class reaches level 5; its trainer is not built, so this list teaches it
        string why = levels != null ? levels._WhyLocked(cls) : "";
        if (why.Length > 0)
        {
            combat._Say(ClassName(cls).Substring(0, 1) + ClassName(cls).Substring(1).ToLower() + ": " + why.Substring(0, 1) + why.Substring(1).ToLower());
            return;
        }
        combat._SetClass(cls);
        pick = -1;
    }

    /// <summary>The key a class's wheels are saved under: the first two keep their old keys.</summary>
    private string PlaceKey(int cls)
    {
        if (cls == 0) return KeyPlace;
        if (cls == 1) return KeyPlaceVanguard;
        return "ew_pg_place" + cls.ToString() + "_";
    }

    /// <summary>Whether a row may go on an arm's wheel: a sword ability only on the main arm, a cannon ability only on the off arm.</summary>
    private bool ArmAllows(int row, int arm)
    {
        if (row < 0 || row >= rows) return true;
        if (rowArm[row] == 1) return arm == 0;
        if (rowArm[row] == 2) return arm == 1;
        return true;
    }

    /// <summary>Whether an ability may go in a class's place, by the page's rows: right class, right arm, or nothing.</summary>
    private bool PlaceAllows(int cls, int place, int ab)
    {
        if (ab == 0) return true;
        if (ab < 0 || ab >= rowOfAbility.Length) return false;
        int row = rowOfAbility[ab];
        if (row < 0) return false;
        if (levels != null && !levels._Open() && rowLevel[row] > levels._LevelOfClass(cls)) return false;
        return rowClass[row] == cls && ArmAllows(row, place / PerArm);
    }

    /// <summary>Whether a row's ability is above the level of the class in play. Abilities are granted by level (section 11).</summary>
    private bool TooNew(int row)
    {
        if (levels == null || levels._Open() || combat == null || row < 0 || row >= rows) return false;
        return rowLevel[row] > combat.level;
    }

    /// <summary>A class's own level: each keeps its own (section 9).</summary>
    private int LevelOfClass(int cls)
    {
        if (levels != null) return levels._LevelOfClass(cls);
        return combat != null ? combat.level : 1;
    }

    /// <summary>
    /// From EwLevels, for the class in play: the wheels have this many places an arm, an ability above the
    /// level comes off them, and each ability granted since fromLevel goes into the first free place it may
    /// have, up on each arm first. An ability the player took off stays off: only new ones are placed.
    /// </summary>
    public void _FitToLevel(int level, int perArm, int fromLevel, bool say)
    {
        if (combat == null || combat.wheels == null || rowOfAbility == null) return;
        perArm = Mathf.Clamp(perArm, 1, PerArm);
        combat.slotsPerArm = perArm;
        int cls = ClassNow();
        bool changed = false;
        for (int i = 0; i < combat.wheels.Length && i < Places; i++)
        {
            int ab = combat.wheels[i];
            if (ab <= 0) continue;
            int row = ab < rowOfAbility.Length ? rowOfAbility[ab] : -1;
            bool keep = row >= 0 && rowClass[row] == cls && rowLevel[row] <= level && i % PerArm < perArm;
            if (keep) continue;
            combat._SetPlace(i, 0);
            changed = true;
        }
        string gained = "";
        for (int need = fromLevel + 1; need <= level; need++)
        {
            for (int row = 0; row < rows; row++)
            {
                if (rowClass[row] != cls || rowAbility[row] <= 0 || rowLevel[row] != need) continue;
                int ab = rowAbility[row];
                gained += (gained.Length > 0 ? ", " : "") + rowNames[row];
                if (PlaceOf(ab) >= 0) continue;
                int free = -1;
                for (int p = 0; p < perArm && free < 0; p++)
                {
                    for (int arm = 0; arm < 2 && free < 0; arm++)
                    {
                        int at = arm * PerArm + p;
                        if (at < combat.wheels.Length && combat.wheels[at] == 0 && ArmAllows(row, arm)) free = at;
                    }
                }
                if (free < 0) continue;
                combat._SetPlace(free, ab);
                changed = true;
            }
        }
        if (changed) SaveLoadout();
        if (say && gained.Length > 0) combat._Say("New: " + gained + ". The Abilities page has them");
        if (open) ShowPage(page);
    }

    /// <summary>The page changes to the class in play: its rows show, the other class's hide, and nothing stays picked up.</summary>
    private void ShowClass(int cls)
    {
        shownClass = cls;
        pick = -1;
        carrying = false;
        notice = "";
        if (classRows != null)
        {
            for (int c = 0; c < classRows.Length; c++)
            {
                if (classRows[c] != null) classRows[c].SetActive(c == cls);
            }
        }
        SetWheel(-1);
    }

    /// <summary>Which of the eight places holds an ability, -1 for none.</summary>
    private int PlaceOf(int ab)
    {
        if (combat == null || combat.wheels == null || ab <= 0) return -1;
        for (int i = 0; i < combat.wheels.Length; i++)
        {
            if (combat.wheels[i] == ab) return i;
        }
        return -1;
    }

    private int RowAt(int place)
    {
        if (combat == null || combat.wheels == null || place < 0 || place >= combat.wheels.Length) return -1;
        int ab = combat.wheels[place];
        if (ab <= 0 || ab >= rowOfAbility.Length) return -1;
        return rowOfAbility[ab];
    }

    /// <summary>The button went down. A row or a filled place is picked up, ready to carry.</summary>
    private void Down(int kind, int value)
    {
        pressed = true;
        carrying = false;
        pressKind = kind;
        pressValue = value;
        if (kind == KindCharButton && characters != null) characters._Pressed(kind, value);
        pickBefore = pick;
        pressPoint = pointerAt;
        grabOffset = Vector3.zero;
        if (page != PageAbilities) return;
        if (kind == KindRow && value >= 0 && value < rows && rowAbility[value] > 0)
        {
            pick = value;
            notice = "";
            // where on the row it was taken, kept inside the shrunk row that is carried, which is 264 by 76
            grabOffset = pointerAt - (SpotOf(KindRow, value) + new Vector3(212f, -38f, 0f));
            grabOffset.x = Mathf.Clamp(grabOffset.x, -120f, 120f);
            grabOffset.y = Mathf.Clamp(grabOffset.y, -30f, 30f);
        }
        else if (kind == KindPlace && pick < 0)
        {
            pick = RowAt(value);
        }
        Refresh();
    }

    // ---- carrying a row, on desktop ---------------------------------------------------------

    /// <summary>The row leaves its place in the list and follows the pointer. A gap stays where it was.</summary>
    private void StartCarry()
    {
        carrying = true;
        if (pressKind == KindRow && pick >= 0)
        {
            if (rowLifts != null && pick < rowLifts.Length && rowLifts[pick] != null) rowLifts[pick].gameObject.SetActive(false);
            if (rowHoles != null && pick < rowHoles.Length && rowHoles[pick] != null) rowHoles[pick].color = inkDeep;
        }
        if (dragRow != null && !inVR)
        {
            dragIcon.sprite = rowIcons[pick];
            dragIcon.color = rowColours[pick];
            dragName.text = rowNames[pick];
            dragDoes.text = rowDoes[pick];
            dragDoes.color = rowColours[pick];
            ghostScale = 1.04f;
            dragRow.SetActive(true);
            MoveGhost();
        }
        ShowCard();
    }

    /// <summary>The carry is over, dropped or not: every row is back in the list.</summary>
    private void EndCarry()
    {
        carrying = false;
        if (dragRow != null) dragRow.SetActive(false);
        if (rowLifts == null) return;
        for (int row = 0; row < rowLifts.Length; row++)
        {
            if (rowLifts[row] != null && !rowLifts[row].gameObject.activeSelf) rowLifts[row].gameObject.SetActive(true);
            if (rowHoles != null && row < rowHoles.Length && rowHoles[row] != null) rowHoles[row].color = new Color(0f, 0f, 0f, 0f);
        }
    }

    /// <summary>The carried row keeps the spot it was held by under the pointer. Over a place it shrinks, to show it will drop in.</summary>
    private void MoveGhost()
    {
        if (dragRow == null || !dragRow.activeSelf) return;
        float target = hoverKind == KindPlace ? 0.6f : 1.04f;
        ghostScale = Mathf.Lerp(ghostScale, target, 1f - Mathf.Exp(-Time.deltaTime * 16f));
        Vector3 centre = pointerAt - grabOffset * ghostScale;
        dragRow.transform.localPosition = new Vector3(centre.x, centre.y, 0f);
        dragRow.transform.localScale = new Vector3(ghostScale, ghostScale, 1f);
    }

    /// <summary>
    /// The row under the pointer lifts a little, with a shadow under it, to say it can be carried.
    /// A place on an open wheel lifts the same way when it holds an ability or one is being carried to it.
    /// </summary>
    private void AnimateLifts()
    {
        float k = 1f - Mathf.Exp(-Time.deltaTime * 18f);
        if (rowLifts != null)
        {
            for (int row = 0; row < rows && row < rowLifts.Length; row++)
            {
                bool up = rowAbility[row] > 0 && !carrying
                    && (((hoverKind == KindRow || hoverKind == KindBuy) && hoverValue == row) || (pressed && pressKind == KindRow && pressValue == row));
                float target = up ? 1.04f : 1f;
                if (Mathf.Abs(rowScale[row] - target) < 0.0005f) continue;
                rowScale[row] = Mathf.Lerp(rowScale[row], target, k);
                if (Mathf.Abs(rowScale[row] - target) < 0.0005f) rowScale[row] = target;
                if (rowLifts[row] != null) rowLifts[row].localScale = new Vector3(rowScale[row], rowScale[row], 1f);
                if (rowShadows != null && row < rowShadows.Length && rowShadows[row] != null) rowShadows[row].enabled = rowScale[row] > 1.005f;
            }
        }
        if (placeLifts != null)
        {
            for (int i = 0; i < Places && i < placeLifts.Length; i++)
            {
                bool up = openArm == i / PerArm && hoverKind == KindPlace && hoverValue == i && (RowAt(i) >= 0 || pick >= 0);
                float target = up ? 1.12f : 1f;
                if (Mathf.Abs(placeScale[i] - target) < 0.0005f) continue;
                placeScale[i] = Mathf.Lerp(placeScale[i], target, k);
                if (Mathf.Abs(placeScale[i] - target) < 0.0005f) placeScale[i] = target;
                if (placeLifts[i] != null) placeLifts[i].localScale = new Vector3(placeScale[i], placeScale[i], 1f);
                if (placeShadows != null && i < placeShadows.Length && placeShadows[i] != null) placeShadows[i].enabled = placeScale[i] > 1.005f;
            }
        }
    }

    /// <summary>
    /// The button came up. What happens depends on where the press began and where the pointer is now:
    /// let go on the same thing, it was a click; let go somewhere else, it was a drag and this is the drop.
    /// </summary>
    private void Up()
    {
        if (!pressed) return;
        pressed = false;
        EndCarry();
        int kind = hoverKind;
        int value = hoverValue;
        bool same = kind == pressKind && value == pressValue;

        if (page == PageAbilities && pressKind == KindRow)
        {
            if (same)
            {
                if (pickBefore == pressValue) pick = -1;      // a second click puts it down
            }
            else if (kind == KindPlace) Assign(value);
            else if (kind == KindTakeOff) TakeOff();
            else if (kind == KindHand) SetWheel(value);        // carried to a hand: its wheel opens and the ability stays picked up
            else if (kind != KindDisc) pick = -1;              // let go over nothing: put back
        }
        else if (page == PageAbilities && pressKind == KindPlace)
        {
            if (kind == KindPlace)
            {
                // a click on a place with something picked up puts it there; a click with nothing picked up just picks up
                if (!same || pickBefore >= 0) Assign(value);
            }
            else if (kind == KindTakeOff) TakeOff();
            else if (kind != KindDisc && kind != KindHand) pick = -1;
        }
        else if (page == PageAbilities && pressKind == KindHand)
        {
            if (same) SetWheel(openArm == value ? -1 : value);
        }
        else if (page == PageAbilities && pressKind == KindTakeOff)
        {
            if (same) TakeOff();
        }
        else if (same)
        {
            if (kind == KindTab) ShowPage(value);
            else if (kind == KindClose) Close();
            else if (kind == KindSetting) SettingClicked(value);
            else if (kind == KindEdit) EditClicked();
            else if (kind == KindSettingsReset) ResetSettings();
            else if (kind == KindBuy) BuyTier(value);
            else if (kind == KindReset) ResetTiers();
            else if (kind == KindNode) NodeClicked(value);
            else if (kind == KindLoadout) SetLoadout(value);
            else if (kind == KindGridReset) ResetGrid();
            else if (kind == KindClass) ClassClicked(value);
            else if (kind >= KindGearSlot && kind <= KindGearButton && gear != null) gear._Click(kind, value);
            else if ((kind == KindSupply || kind == KindSupplyButton) && supplies != null) supplies._Click(kind, value);
            else if ((kind == KindStore || kind == KindStoreButton) && storage != null) storage._Click(kind, value);
            else if ((kind == KindQuest || kind == KindQuestButton) && quests != null) quests._Click(kind, value);
            else if (kind == KindMap && map != null) map._Click(kind, value);
            else if ((kind == KindChar || kind == KindCharButton) && characters != null) characters._Click(kind, value);
        }
        if (open) Refresh();
    }

    // ---- the Abilities page -----------------------------------------------------------------

    private void SetWheel(int arm)
    {
        if (arm == openArm) return;
        openArm = arm;
        leftWheelAt = Time.time;
        for (int a = 0; a < 2; a++)
        {
            if (wheelRoots != null && a < wheelRoots.Length && wheelRoots[a] != null) wheelRoots[a].SetActive(a == arm);
            if (handRoots != null && a < handRoots.Length && handRoots[a] != null) handRoots[a].SetActive(a != arm);
        }
        if (backdrop != null) backdrop.SetActive(arm >= 0);
        if (open && page == PageAbilities) ShowAbilities();
    }

    /// <summary>
    /// The picked-up ability goes to a place. If it was in another place, the two swap. The
    /// wheel then closes, as on the design canvas.
    /// </summary>
    private void Assign(int place)
    {
        if (pick < 0 || combat == null || combat.wheels == null || place < 0 || place >= combat.wheels.Length) return;
        if (place % PerArm >= combat.slotsPerArm) return;
        if (!Locked())
        {
            int ab = rowAbility[pick];
            int held = combat.wheels[place];
            int from = PlaceOf(ab);
            if (TooNew(pick))
            {
                notice = rowNames[pick] + " UNLOCKS AT LEVEL " + rowLevel[pick].ToString() + ".";
            }
            else if (!ArmAllows(pick, place / PerArm))
            {
                // the Vanguard's sword abilities stay on the main arm and its cannon abilities on the off arm
                bool tinkerer = rowClass[pick] == EwClassData.TINKERER;
                if (rowArm[pick] == 1) notice = rowNames[pick] + (tinkerer ? " FIRES FROM THE RIFLE" : " IS A SWORD ABILITY") + ": IT GOES ON THE MAIN ARM.";
                else notice = rowNames[pick] + (tinkerer ? " IS A BOT COMMAND" : " FIRES FROM THE ARM CANNON") + ": IT GOES ON THE OFF ARM.";
            }
            else if (ab > 0 && from != place)
            {
                if (from >= 0) combat._SetPlace(from, PlaceAllows(ClassNow(), from, held) ? held : 0);
                combat._SetPlace(place, ab);
                SaveLoadout();
            }
        }
        pick = -1;
        SetWheel(-1);
    }

    private void TakeOff()
    {
        if (pick < 0) return;
        if (!Locked())
        {
            int from = PlaceOf(rowAbility[pick]);
            if (from >= 0)
            {
                combat._SetPlace(from, 0);
                SaveLoadout();
            }
        }
        pick = -1;
    }

    private void ShowAbilities()
    {
        if (combat == null || combat.wheels == null) return;
        int cls = ClassNow();
        if (cls != shownClass) ShowClass(cls);
        bool locked = Locked();
        int pickAb = pick >= 0 ? rowAbility[pick] : 0;
        int pickPlace = PlaceOf(pickAb);

        int left = PointsLeft();
        if (classText != null) classText.text = ClassName(cls) + ", LEVEL " + combat.level.ToString();
        if (pointsText != null)
        {
            pointsText.text = left.ToString() + (left == 1 ? " TIER POINT TO SPEND" : " TIER POINTS TO SPEND");
            pointsText.color = left > 0 ? ink : mute;
            if (pointsFrame != null) pointsFrame.color = left > 0 ? gold : ink3;
            if (pointsBack != null) pointsBack.color = left > 0 ? gold : ink;
        }
        for (int row = 0; row < rows; row++)
        {
            if (rowClass[row] != cls) continue;          // the other class's rows are hidden
            bool built = rowAbility[row] > 0;
            bool canBuy = CanBuy(row);
            for (int n = 1; n <= 4; n++)
            {
                int i = row * 4 + n - 1;
                if (tierFrames == null || i >= tierFrames.Length || tierFrames[i] == null) continue;
                bool bought = n <= rowTier[row];
                bool upNext = n == rowTier[row] + 1 && canBuy;
                tierFrames[i].color = bought ? cream : (upNext ? gold : ink3);
                tierBacks[i].color = bought ? cream : (built ? new Color(0.173f, 0.153f, 0.192f, 1f) : inkDeep);
                tierNumbers[i].color = bought ? ink : (upNext ? gold : mute);
            }
            if (buyFrames != null && row < buyFrames.Length && buyFrames[row] != null)
            {
                buyFrames[row].color = canBuy ? gold : ink3;
                buyBacks[row].color = canBuy ? gold : (built ? new Color(0.173f, 0.153f, 0.192f, 1f) : inkDeep);
                buyTexts[row].color = canBuy ? ink : new Color(0.725f, 0.69f, 0.635f, 0.45f);
            }
            int where = PlaceOf(rowAbility[row]);
            if (rowFrames != null && row < rowFrames.Length && rowFrames[row] != null) rowFrames[row].color = row == pick ? cream : ink3;
            if (rowKeyChips != null && row < rowKeyChips.Length && rowKeyChips[row] != null)
            {
                if (rowKeyChips[row].activeSelf != (where >= 0)) rowKeyChips[row].SetActive(where >= 0);
            }
            if (where >= 0 && rowKeyTexts != null && row < rowKeyTexts.Length && rowKeyTexts[row] != null) rowKeyTexts[row].text = placeKeys[where];
        }

        bool mainRight = combat._MainArmIsRight();
        for (int arm = 0; arm < 2; arm++)
        {
            bool right = (arm == 0) == mainRight;
            int filled = 0;
            for (int place = 0; place < PerArm; place++)
            {
                int i = arm * PerArm + place;
                int row = RowAt(i);
                if (row >= 0) filled += 1;
                if (handMinis != null && i < handMinis.Length && handMinis[i] != null) handMinis[i].color = row >= 0 ? cream : ink;
                if (placeIcons != null && i < placeIcons.Length && placeIcons[i] != null)
                {
                    bool has = row >= 0 && rowIcons != null && rowIcons[row] != null;
                    placeIcons[i].enabled = has;
                    if (has)
                    {
                        placeIcons[i].sprite = rowIcons[row];
                        placeIcons[i].color = rowColours[row];
                    }
                }
                if (placeFrames != null && i < placeFrames.Length && placeFrames[i] != null)
                {
                    bool marked = (pick >= 0 && row == pick) || (hoverKind == KindPlace && hoverValue == i && pick >= 0);
                    placeFrames[i].color = marked ? cream : ink3;
                }
                if (placeNames != null && i < placeNames.Length && placeNames[i] != null)
                {
                    placeNames[i].text = row >= 0 ? rowNames[row].Replace(" ", "\n") : "EMPTY";
                    placeNames[i].color = row >= 0 ? cream : mute;
                }
            }
            string letter = right ? "R" : "L";
            string side = right ? "RIGHT HAND" : "LEFT HAND";
            if (handLetters != null && arm < handLetters.Length && handLetters[arm] != null) handLetters[arm].text = letter;
            if (wheelLetters != null && arm < wheelLetters.Length && wheelLetters[arm] != null) wheelLetters[arm].text = letter;
            if (handSides != null && arm < handSides.Length && handSides[arm] != null) handSides[arm].text = side;
            if (wheelTitles != null && arm < wheelTitles.Length && wheelTitles[arm] != null) wheelTitles[arm].text = (arm == 0 ? "MAIN ARM, " : "OFF ARM, ") + side;
            if (handHints != null && arm < handHints.Length && handHints[arm] != null)
            {
                bool fits = pick < 0 || ArmAllows(pick, arm);
                if (locked) handHints[arm].text = "LOCKED IN COMBAT";
                else if (pick >= 0 && !fits) handHints[arm].text = arm == 0 ? "OFF ARM ONLY" : "MAIN ARM ONLY";
                else if (pick >= 0) handHints[arm].text = "DROP IT HERE";
                else handHints[arm].text = filled.ToString() + " OF " + PerArm.ToString() + " FILLED";
                handHints[arm].color = locked || (pick >= 0 && fits) ? gold : mute;
            }
        }

        if (takeOffText != null)
        {
            string words;
            Color colour = mute;
            Color edge = ink3;
            if (locked)
            {
                words = "IN COMBAT: THE ACTION SET IS LOCKED UNTIL THE FIGHT ENDS.";
                colour = gold;
                edge = gold;
            }
            else if (notice.Length > 0 && pick < 0)
            {
                words = notice;
                colour = gold;
            }
            else if (pick >= 0 && pickPlace >= 0)
            {
                words = "DROP HERE TO TAKE " + rowNames[pick] + " OFF ITS ARM.";
                colour = cream;
                edge = cream;
            }
            else if (pick >= 0)
            {
                words = rowNames[pick] + " IS PICKED UP.\nCARRY IT TO A HAND, THEN TO A PLACE ON ITS WHEEL.";
                colour = cream;
            }
            else
            {
                words = "DRAG AN ABILITY ONTO A HAND. ITS WHEEL OPENS: DROP THE ABILITY ON A PLACE.";
            }
            takeOffText.text = words;
            takeOffText.color = colour;
            if (takeOffFrame != null) takeOffFrame.color = edge;
        }
    }

    // ---- tiers (design document, section 9) --------------------------------------------------

    /// <summary>One tier point for each level. What is not spent is left to spend.</summary>
    private int PointsLeft()
    {
        int spent = 0;
        int cls = ClassNow();
        for (int row = 0; row < rows; row++)
        {
            if (rowClass[row] == cls) spent += rowTier[row];
        }
        int level = combat != null ? combat.level : 0;
        return level - spent;
    }

    private bool CanBuy(int row)
    {
        return row >= 0 && row < rows && rowClass[row] == ClassNow() && rowAbility[row] > 0 && rowTier[row] < 4 && PointsLeft() > 0 && !Locked() && !TooNew(row);
    }

    private void BuyTier(int row)
    {
        if (!CanBuy(row)) return;
        SetRowTier(row, rowTier[row] + 1);
        ShowCard();
    }

    /// <summary>Respecs are free out of combat: every tier back to 0 and every point back to spend.</summary>
    private void ResetTiers()
    {
        if (Locked()) return;
        int cls = ClassNow();
        for (int row = 0; row < rows; row++)
        {
            if (rowClass[row] == cls && rowTier[row] > 0) SetRowTier(row, 0);
        }
        ShowCard();
    }

    private void SetRowTier(int row, int tier)
    {
        rowTier[row] = tier;
        if (combat != null && rowAbility[row] > 0) combat._SetTier(rowAbility[row], tier);
        PlayerData.SetInt(S(KeyTier) + rowKey[row], tier);
    }

    /// <summary>The foot of the hover card: what the next tier does, or that all four are bought.</summary>
    private string NextTierWords(int row)
    {
        if (rowAbility[row] <= 0) return "Tiers 1 and 3: " + TierRaise(row) + " Tiers 2 and 4 change how it works.";
        int next = rowTier[row] + 1;
        if (next > 4) return "All four tiers bought.";
        string words;
        if (next == 1 || next == 3)
        {
            words = TierRaise(row);
        }
        else
        {
            words = next == 2 ? rowTier2[row] : rowTier4[row];
            if (words.Length == 0) return "Next, tier " + next.ToString() + ": not designed yet, so it adds nothing for now.";
            bool built = (rowTierBuilt[row] & (next == 2 ? 1 : 2)) != 0;
            words = words + "." + (built ? "" : " Not built yet.");
        }
        return "Next, tier " + next.ToString() + ": " + words;
    }

    /// <summary>What each of tiers 1 and 3 adds, in words: always 10% more of the ability's main number.</summary>
    private string TierRaise(int row)
    {
        int kind = rowTierKind[row];
        if (kind == EwAbilityTable.TIER_HEALING) return "10% more healing.";
        if (kind == EwAbilityTable.TIER_SHIELD) return "a 10% larger shield.";
        if (kind == EwAbilityTable.TIER_GUARD) return "a 10% stronger damage cut, so 40% becomes 44%.";
        if (kind == EwAbilityTable.TIER_DURATION) return "its effect lasts 10% longer.";
        if (kind == EwAbilityTable.TIER_COOLDOWN) return "10% shorter cooldown.";
        return "10% more damage.";
    }

    // ---- the hover card ---------------------------------------------------------------------

    private void ShowCard()
    {
        bool comparing = ShowCompare();
        if (card == null) return;
        int row = -1;
        Vector3 corner = Vector3.zero;
        if (open && !stale && page == PageAbilities && !carrying && !comparing)
        {
            if ((hoverKind == KindRow || hoverKind == KindBuy) && hoverValue >= 0 && hoverValue < rows) row = hoverValue;
            else if (hoverKind == KindPlace) row = RowAt(hoverValue);
            if (row >= 0) corner = hoverKind == KindPlace ? SpotOf(KindPlace, hoverValue) : SpotOf(KindRow, row);
        }
        bool show = row >= 0;
        if (card.activeSelf != show) card.SetActive(show);
        if (!show) return;

        // The card stands to the right of what it describes, or to the left when there is no room,
        // and keeps inside the board. The board is 1600 by 1000, measured here from its middle.
        float left = corner.x + (hoverKind == KindPlace ? 84f : 424f) + 12f;
        if (left + 356f > 788f) left = corner.x - 356f - 12f;
        float top = Mathf.Clamp(corner.y + 30f, -500f + 520f, 500f - 12f);
        card.transform.localPosition = new Vector3(left, top, 0f);

        Color colour = rowColours != null && row < rowColours.Length ? rowColours[row] : cream;
        if (cardName != null) cardName.text = rowNames[row];
        if (cardDoes != null)
        {
            cardDoes.text = rowDoes[row];
            cardDoes.color = colour;
        }
        if (cardRole != null) cardRole.text = rowRole[row] + ", LEVEL " + rowLevel[row].ToString();
        if (cardWords != null) cardWords.text = rowWords[row];
        if (cardCooldown != null) cardCooldown.text = rowCooldown[row];
        if (cardCharge != null) cardCharge.text = rowCharge[row];
        if (cardShape != null) cardShape.text = rowShape[row];
        if (cardTier != null) cardTier.text = rowAbility[row] > 0 ? rowTier[row].ToString() + " OF 4" : "NOT IN THE GAME YET";
        if (cardNext != null) cardNext.text = NextTierWords(row);

        int clip = rowClip[row];
        if (clipRoots != null)
        {
            for (int i = 0; i < clipRoots.Length; i++)
            {
                if (clipRoots[i] != null && clipRoots[i].activeSelf != (i == clip)) clipRoots[i].SetActive(i == clip);
            }
        }
        clipShown = clip;
        if (clipOutlines != null && clip < clipOutlines.Length && clipOutlines[clip] != null)
        {
            // no shape: the outline is the ability's own icon
            if (clip == 5 && rowIcons != null) clipOutlines[clip].sprite = rowIcons[row];
            clipOutlines[clip].color = new Color(colour.r, colour.g, colour.b, clip == 5 ? 1f : 0.22f);
        }
        if (clipFills != null && clip < clipFills.Length && clipFills[clip] != null) clipFills[clip].color = colour;
        PlayClip();
    }

    /// <summary>
    /// With an ability carried or picked up, the pointer on a place that holds a different one
    /// shows the two side by side, and what letting go will do. The card stands beside the wheel,
    /// away from the list, so it stays put as the pointer moves round the places.
    /// </summary>
    private bool ShowCompare()
    {
        if (compareCard == null || compareNames == null || compareNames.Length < 2) return false;
        int other = -1;
        if (open && !stale && page == PageAbilities && pick >= 0 && hoverKind == KindPlace) other = RowAt(hoverValue);
        bool show = other >= 0 && other != pick;
        if (compareCard.activeSelf != show) compareCard.SetActive(show);
        if (!show) return false;
        // the main arm's wheel is on the right, so its card goes to the wheel's left; the off arm's to its right
        compareCard.transform.localPosition = hoverValue / PerArm == 0 ? new Vector3(-190f, -90f, 0f) : new Vector3(-154f, -90f, 0f);
        FillCompare(0, pick);
        FillCompare(1, other);
        float mine = abCooldown[rowAbility[pick]];
        float theirs = abCooldown[rowAbility[other]];
        compareCooldowns[0].color = mine < theirs ? green : cream;
        compareCooldowns[1].color = theirs < mine ? green : cream;
        int from = PlaceOf(rowAbility[pick]);
        if (compareAction != null)
        {
            if (Locked())
            {
                compareAction.text = "LOCKED IN COMBAT: NOTHING CHANGES UNTIL THE FIGHT ENDS.";
                compareAction.color = gold;
            }
            else
            {
                compareAction.text = from >= 0 ? "LET GO TO SWAP THEM: " + rowNames[other] + " MOVES TO KEY " + placeKeys[from] + "."
                    : "LET GO TO PUT IT HERE: " + rowNames[other] + " COMES OFF THE ARM.";
                compareAction.color = cream;
            }
        }
        return true;
    }

    private void FillCompare(int side, int row)
    {
        if (compareIcons != null && side < compareIcons.Length && compareIcons[side] != null)
        {
            compareIcons[side].sprite = rowIcons[row];
            compareIcons[side].color = rowColours[row];
        }
        compareNames[side].text = rowNames[row];
        compareDoes[side].text = rowDoes[row];
        compareDoes[side].color = rowColours[row];
        compareRoles[side].text = rowRole[row];
        compareCooldowns[side].text = rowCooldown[row];
        compareCharges[side].text = rowCharge[row];
        compareShapes[side].text = rowShape[row];
        compareWords[side].text = rowWords[row];
    }

    /// <summary>Where a thing that can be pointed at sits on the board: its top left corner.</summary>
    private Vector3 SpotOf(int kind, int value)
    {
        if (hotAt == null) return Vector3.zero;
        for (int i = 0; i < hotAt.Length; i++)
        {
            if (hotKinds[i] == kind && hotValues[i] == value) return hotAt[i];
        }
        return Vector3.zero;
    }

    /// <summary>
    /// The card's placeholder clip: the ability's shape grows from where the ability starts, holds,
    /// fades, and starts again, every 2.6 seconds. An ability with no shape pulses its icon. The
    /// recorded clip of the real ability, with its effects, goes here later.
    /// </summary>
    private void PlayClip()
    {
        int clip = clipShown;
        if (clip < 0) return;
        float t = ((Time.time - hoverSince) % 2.6f) / 2.6f;
        if (clip == 5)
        {
            if (clipOutlines == null || clip >= clipOutlines.Length || clipOutlines[clip] == null) return;
            float pulse = 0.98f + 0.08f * Mathf.Sin(t * 6.2832f);
            clipOutlines[clip].transform.localScale = new Vector3(pulse, pulse, 1f);
            return;
        }
        if (clipFills == null || clip >= clipFills.Length || clipFills[clip] == null) return;
        Image fill = clipFills[clip];
        float grown = t < 0.55f ? Mathf.Lerp(0.02f, 1f, t / 0.55f) : 1f;
        fill.transform.localScale = clip == 0 ? new Vector3(1f, grown, 1f) : new Vector3(grown, grown, 1f);
        Color colour = fill.color;
        colour.a = t < 0.78f ? 0.85f : 0.85f * (1f - (t - 0.78f) / 0.22f);
        fill.color = colour;
    }

    // ---- the Grid page ----------------------------------------------------------------------

    /// <summary>Grid points: one a level, and one for each node found in the world.</summary>
    private int GridTotal()
    {
        if (combat == null) return 0;
        return combat.level + Mathf.Clamp(combat.gridFound, 0, 10);
    }

    /// <summary>Where a class's loadout starts in ranks.</summary>
    private int GridBase(int cls, int lo)
    {
        return (Mathf.Clamp(cls, 0, EwGridData.Classes - 1) * 4 + lo) * EwGridData.Count;
    }

    /// <summary>A node's ranks in the class in play's loadout in use.</summary>
    private int NodeHave(int n)
    {
        int cls = ClassNow();
        return ranks[GridBase(cls, loadouts[cls]) + n];
    }

    private int NodeMax(int n)
    {
        return EwGridData.Ranks(nodeTier[n]);
    }

    private int NodeCost(int n)
    {
        return EwGridData.Cost(nodeTier[n]);
    }

    /// <summary>Points spent in a section's tiers up to and including maxTier, in a loadout.</summary>
    private int SectionPoints(int at, int section, int maxTier)
    {
        int points = 0;
        for (int n = 0; n < EwGridData.Count; n++)
        {
            if (nodeSection[n] == section && nodeTier[n] <= maxTier) points += ranks[at + n] * NodeCost(n);
        }
        return points;
    }

    /// <summary>Whether a section's tier is open in a loadout: tier 2 after 3 points in tier 1, tier 3 after 9 in tiers 1 and 2.</summary>
    private bool TierOpen(int at, int section, int tier)
    {
        if (tier <= 1) return true;
        if (tier == 2) return SectionPoints(at, section, 1) >= EwGridData.TierTwoAt;
        return SectionPoints(at, section, 2) >= EwGridData.TierThreeAt;
    }

    /// <summary>Whether every bought node in a loadout still has its tier open, after a change.</summary>
    private bool GridValid(int at)
    {
        for (int n = 0; n < EwGridData.Count; n++)
        {
            if (ranks[at + n] > 0 && !TierOpen(at, nodeSection[n], nodeTier[n])) return false;
        }
        return true;
    }

    private int GridSpent(int at)
    {
        int spent = 0;
        for (int n = 0; n < EwGridData.Count; n++) spent += ranks[at + n] * NodeCost(n);
        return spent;
    }

    private int GridLeft()
    {
        int cls = ClassNow();
        return GridTotal() - GridSpent(GridBase(cls, loadouts[cls]));
    }

    /// <summary>Whether a click on a node would add a rank: its tier open, a rank to fill and the points for it.</summary>
    private bool CanAddNode(int n)
    {
        int cls = ClassNow();
        int at = GridBase(cls, loadouts[cls]);
        return ranks[at + n] < NodeMax(n) && TierOpen(at, nodeSection[n], nodeTier[n]) && GridLeft() >= NodeCost(n);
    }

    /// <summary>Whether a click on a node would take back all its points without leaving a bought node in a closed tier.</summary>
    private bool CanEmptyNode(int n)
    {
        int cls = ClassNow();
        int at = GridBase(cls, loadouts[cls]);
        int was = ranks[at + n];
        if (was <= 0) return false;
        ranks[at + n] = 0;
        bool ok = GridValid(at);
        ranks[at + n] = was;
        return ok;
    }

    /// <summary>
    /// A click on a node adds a rank when it can. On a node that is full, or with no points for its
    /// next rank, it takes back all of the node's points instead, unless a bought node further out
    /// needs them.
    /// </summary>
    private void NodeClicked(int value)
    {
        if (Locked() || value < 0 || value >= EwGridData.Count) return;
        int cls = ClassNow();
        int at = GridBase(cls, loadouts[cls]);
        if (CanAddNode(value)) ranks[at + value] += 1;
        else if (CanEmptyNode(value)) ranks[at + value] = 0;
        else return;
        SaveGrid(cls, loadouts[cls]);
        ApplyGrid();
    }

    /// <summary>Each class has four loadouts, each with its own grid.</summary>
    private void SetLoadout(int which)
    {
        if (Locked() || which < 0 || which > 3) return;
        int cls = ClassNow();
        loadouts[cls] = which;
        PlayerData.SetInt(S(KeyAmpLoadout) + cls.ToString(), which);
        ApplyGrid();
    }

    private void ResetGrid()
    {
        if (Locked()) return;
        int cls = ClassNow();
        int at = GridBase(cls, loadouts[cls]);
        for (int n = 0; n < EwGridData.Count; n++) ranks[at + n] = 0;
        SaveGrid(cls, loadouts[cls]);
        ApplyGrid();
    }

    /// <summary>A loadout's ranks as three saved numbers of 15 nodes, 2 bits a node.</summary>
    private void SaveGrid(int cls, int lo)
    {
        int at = GridBase(cls, lo);
        for (int k = 0; k < 3; k++)
        {
            int packed = 0;
            int place = 1;
            for (int i = 0; i < 15; i++)
            {
                packed += ranks[at + k * 15 + i] * place;
                place *= 4;
            }
            PlayerData.SetInt(S(KeyAmp) + cls.ToString() + "_" + lo.ToString() + "_" + k.ToString(), packed);
        }
    }

    /// <summary>A saved loadout, taken only if it fits the points this character has and every node's tier is open.</summary>
    private void LoadGrid(VRCPlayerApi player, int cls, int lo)
    {
        int at = GridBase(cls, lo);
        for (int k = 0; k < 3; k++)
        {
            int packed;
            if (!PlayerData.TryGetInt(player, S(KeyAmp) + cls.ToString() + "_" + lo.ToString() + "_" + k.ToString(), out packed)) packed = 0;
            for (int i = 0; i < 15; i++)
            {
                int n = k * 15 + i;
                int r = packed % 4;
                packed = packed / 4;
                ranks[at + n] = Mathf.Clamp(r, 0, NodeMax(n));
            }
        }
        if (GridSpent(at) > GridTotal() || !GridValid(at))
        {
            for (int n = 0; n < EwGridData.Count; n++) ranks[at + n] = 0;
        }
    }

    /// <summary>The class in play's grid goes to the combat manager.</summary>
    private void ApplyGrid()
    {
        ApplyGridOf(ClassNow());
    }

    /// <summary>A class's loadout in use goes to the combat manager, which keeps each class's grid.</summary>
    private void ApplyGridOf(int cls)
    {
        if (combat == null) return;
        int at = GridBase(cls, loadouts[cls]);
        int[] mine = new int[EwGridData.Count];
        for (int n = 0; n < EwGridData.Count; n++) mine[n] = ranks[at + n];
        combat._SetClassAmps(cls, mine);
    }

    private string Percent(float value)
    {
        return "+" + value.ToString("0.##") + "%";
    }

    /// <summary>
    /// The role the gate board will suggest: the heaviest of Assault, Support and Utility, with
    /// each hybrid section counting half to each of its two. -1 for none, 3 for an even spread.
    /// </summary>
    private int GridRole(int at)
    {
        float a = SectionPoints(at, EwGridData.ASSAULT, 3) + 0.5f * (SectionPoints(at, EwGridData.HYBRID_AS, 3) + SectionPoints(at, EwGridData.HYBRID_AU, 3));
        float s = SectionPoints(at, EwGridData.SUPPORT, 3) + 0.5f * (SectionPoints(at, EwGridData.HYBRID_AS, 3) + SectionPoints(at, EwGridData.HYBRID_SU, 3));
        float u = SectionPoints(at, EwGridData.UTILITY, 3) + 0.5f * (SectionPoints(at, EwGridData.HYBRID_SU, 3) + SectionPoints(at, EwGridData.HYBRID_AU, 3));
        if (a + s + u <= 0f) return -1;
        if (a > s && a > u) return 0;
        if (s > a && s > u) return 1;
        if (u > a && u > s) return 2;
        return 3;
    }

    private Color SectionColour(int section)
    {
        if (sectionColours != null && section >= 0 && section < sectionColours.Length) return sectionColours[section];
        return cream;
    }

    private void ShowGrid()
    {
        if (combat == null || ranks == null) return;
        int cls = ClassNow();
        int at = GridBase(cls, loadouts[cls]);
        int total = GridTotal();
        int spent = GridSpent(at);
        int left = total - spent;
        bool locked = Locked();
        for (int n = 0; n < EwGridData.Count; n++)
        {
            int have = ranks[at + n];
            int max = NodeMax(n);
            Color colour = SectionColour(nodeSection[n]);
            bool tierOpen = TierOpen(at, nodeSection[n], nodeTier[n]);
            bool canAdd = !locked && have < max && tierOpen && left >= NodeCost(n);
            bool full = have >= max;
            if (nodeEdges != null && n < nodeEdges.Length && nodeEdges[n] != null) nodeEdges[n].color = have > 0 ? colour : (canAdd ? gold : (tierOpen ? ink3 : inkDeep));
            if (nodeInners != null && n < nodeInners.Length && nodeInners[n] != null)
            {
                // a part-filled stat node is a darker shade of its colour; a full one the colour itself
                Color part = new Color(colour.r * 0.45f, colour.g * 0.45f, colour.b * 0.45f, 1f);
                nodeInners[n].color = full ? colour : (have > 0 ? part : inkDeep);
            }
            if (nodeNumbers != null && n < nodeNumbers.Length && nodeNumbers[n] != null)
            {
                nodeNumbers[n].text = nodeTier[n] == 1 ? have.ToString() + "/" + max.ToString() : NodeCost(n).ToString();
                nodeNumbers[n].color = full ? ink : (canAdd ? gold : (tierOpen ? cream : mute));
            }
            if (nodeRings != null && n < nodeRings.Length && nodeRings[n] != null) nodeRings[n].color = canAdd ? gold : new Color(0f, 0f, 0f, 0f);
        }
        for (int sec = 0; sec < EwGridData.Sections; sec++)
        {
            Color colour = SectionColour(sec);
            int opened = TierOpen(at, sec, 3) ? 3 : (TierOpen(at, sec, 2) ? 2 : 1);
            int points = SectionPoints(at, sec, 3);
            if (wedges != null && sec < wedges.Length && wedges[sec] != null) wedges[sec].color = new Color(colour.r, colour.g, colour.b, 0.05f + 0.05f * opened + (points > 0 ? 0.03f : 0f));
            if (sectionCounts != null && sec < sectionCounts.Length && sectionCounts[sec] != null)
            {
                sectionCounts[sec].text = points.ToString() + " PT";
                sectionCounts[sec].color = points > 0 ? cream : mute;
            }
            for (int t = 0; t < 3; t++)
            {
                int i = sec * 3 + t;
                if (sectionTiers != null && i < sectionTiers.Length && sectionTiers[i] != null) sectionTiers[i].color = t < opened ? colour : ink3;
            }
        }
        if (gridCentreText != null)
        {
            gridCentreText.text = left.ToString();
            gridCentreText.color = left > 0 ? gold : cream;
        }
        if (gridCentreSub != null) gridCentreSub.text = "OF " + total.ToString();
        if (gridClassText != null) gridClassText.text = ClassName(cls) + ", LEVEL " + combat.level.ToString();
        if (gridPointsText != null)
        {
            gridPointsText.text = left.ToString() + (left == 1 ? " GRID POINT TO SPEND" : " GRID POINTS TO SPEND");
            gridPointsText.color = left > 0 ? ink : mute;
        }
        if (gridPointsFrame != null) gridPointsFrame.color = left > 0 ? gold : ink3;
        if (gridPointsBack != null) gridPointsBack.color = left > 0 ? gold : ink;
        for (int b = 0; b < 4; b++)
        {
            bool on = b == loadouts[cls];
            bool used = GridSpent(GridBase(cls, b)) > 0;
            if (loadoutFrames != null && b < loadoutFrames.Length && loadoutFrames[b] != null) loadoutFrames[b].color = on ? cream : ink3;
            if (loadoutBacks != null && b < loadoutBacks.Length && loadoutBacks[b] != null) loadoutBacks[b].color = on ? cream : (used ? new Color(0.173f, 0.153f, 0.192f, 1f) : ink);
            if (loadoutTexts != null && b < loadoutTexts.Length && loadoutTexts[b] != null) loadoutTexts[b].color = on ? ink : (used ? cream : mute);
        }
        if (gridSummaryText != null)
        {
            // each stat node with a rank, as a total: +6% DAMAGE
            string lines = "";
            for (int n = 0; n < EwGridData.Count; n++)
            {
                if (nodeTier[n] != 1 || ranks[at + n] <= 0) continue;
                if (lines.Length > 0) lines += "\n";
                lines += Percent(nodePer[n] * ranks[at + n]) + nodeStat[n].Substring(1);
            }
            gridSummaryText.text = lines.Length > 0 ? lines : "NOTHING YET";
        }
        if (gridAmpsText != null)
        {
            string amps = "";
            for (int n = 0; n < EwGridData.Count; n++)
            {
                if (nodeTier[n] == 1 || ranks[at + n] <= 0) continue;
                if (amps.Length > 0) amps += ", ";
                amps += nodeName[n];
            }
            gridAmpsText.text = amps.Length > 0 ? amps : "NONE YET";
        }
        if (gridRoleText != null)
        {
            int role = GridRole(at);
            gridRoleText.text = role >= 0 ? EwGridData.RoleName(role, cls) : "NONE YET";
            int section = role == 0 ? EwGridData.ASSAULT : (role == 1 ? EwGridData.SUPPORT : EwGridData.UTILITY);
            gridRoleText.color = role >= 0 && role <= 2 ? SectionColour(section) : cream;
        }
        int found = Mathf.Clamp(combat.gridFound, 0, 10);
        if (gridTotalText != null) gridTotalText.text = total.ToString() + (total == 1 ? " POINT" : " POINTS");
        if (gridSpentText != null) gridSpentText.text = spent.ToString() + " SPENT, " + left.ToString() + " TO SPEND";
        if (gridLevelsText != null) gridLevelsText.text = combat.level.ToString() + " FROM LEVELS, ONE A LEVEL";
        if (gridFoundText != null) gridFoundText.text = found == 10 ? "ALL 10 WORLD NODES COUNT HERE" : found.ToString() + " OF 10 FOUND IN THE WORLD";
        if (gridFoundPips != null)
        {
            for (int k = 0; k < gridFoundPips.Length; k++)
            {
                if (gridFoundPips[k] != null) gridFoundPips[k].color = k < found ? cream : ink3;
            }
        }
        ShowGridTip();
    }

    /// <summary>The card beside the hexagon: what the node under the pointer gives and what a click on it does.</summary>
    private void ShowGridTip()
    {
        if (tipTitle == null) return;
        bool pointing = open && !stale && page == PageGrid && hoverKind == KindNode && hoverValue >= 0 && hoverValue < EwGridData.Count;
        if (!pointing)
        {
            tipTitle.text = "THE GRID";
            tipTitle.color = cream;
            if (tipKind != null) tipKind.text = "EVERY CLASS HAS THE SAME GRID";
            if (tipText != null) tipText.text = "Rest the pointer on a node to see what it gives. Tier 1 opens from the start, tier 2 after 3 points in a section's tier 1, and tier 3 after 9 points in its tiers 1 and 2.";
            if (tipState != null) tipState.text = "";
            return;
        }
        int n = hoverValue;
        int cls = ClassNow();
        int at = GridBase(cls, loadouts[cls]);
        int have = ranks[at + n];
        int max = NodeMax(n);
        int tier = nodeTier[n];
        int section = nodeSection[n];
        tipTitle.text = nodeName[n];
        tipTitle.color = SectionColour(section);
        if (tipKind != null)
        {
            string kind = sectionNameWords[section] + ", TIER " + tier.ToString() + ", ";
            kind += tier == 1 ? "RANK " + have.ToString() + " OF " + max.ToString() + ", 1 POINT A RANK" : "AMP, " + NodeCost(n).ToString() + " POINTS";
            if (!nodeBuilt[n]) kind += ", NOT BUILT YET";
            tipKind.text = kind;
        }
        if (tipText != null)
        {
            string words = nodeText[n];
            if (tier == 1 && have > 0) words += " Now " + Percent(nodePer[n] * have).Substring(1) + ".";
            tipText.text = words;
        }
        if (tipState != null)
        {
            string state;
            if (Locked()) state = "LOCKED IN COMBAT.";
            else if (CanAddNode(n)) state = tier == 1 && have > 0 ? "CLICK TO ADD RANK " + (have + 1).ToString() + "." : "CLICK TO SPEND " + NodeCost(n).ToString() + (NodeCost(n) == 1 ? " POINT." : " POINTS.");
            else if (have > 0 && CanEmptyNode(n)) state = "CLICK TO TAKE BACK ITS " + (have * NodeCost(n)).ToString() + (have * NodeCost(n) == 1 ? " POINT." : " POINTS.");
            else if (have > 0) state = "A NODE FURTHER OUT NEEDS THESE POINTS: TAKE THAT BACK FIRST.";
            else if (!TierOpen(at, section, tier)) state = tier == 2 ? "OPENS WITH 3 POINTS IN THIS SECTION'S TIER 1." : "OPENS WITH 9 POINTS IN THIS SECTION'S TIERS 1 AND 2.";
            else state = "NOT ENOUGH POINTS LEFT.";
            tipState.text = state;
        }
    }

    // ---- settings and saving ----------------------------------------------------------------

    /// <summary>A choice was clicked: value is the setting times 16 and the choice, or 14 for less and 15 for more on a bar.</summary>
    private void SettingClicked(int value)
    {
        int k = value / 16;
        int j = value % 16;
        if (k < 0 || k >= EwSettingsData.COUNT || !settingBuilt[k]) return;
        int now = SettingNow(k);
        int next = j;
        if (settingBar[k])
        {
            if (j == 14) next = now - 1;
            else if (j == 15) next = now + 1;
            else return;
        }
        if (next < 0 || next >= settingCount[k] || next == now) return;
        // a choice that waits for its system
        if (ChoiceWaits(k, next)) return;
        choice[k] = next;
        ApplySetting(k);
        SaveSetting(k);
    }

    /// <summary>A setting's choice as the game has it: the main arm and the VR layout can change elsewhere too.</summary>
    private int SettingNow(int k)
    {
        if (k == EwSettingsData.MAIN_ARM) return combat != null && !combat._MainArmIsRight() ? 1 : 0;
        if (k == EwSettingsData.LAYOUT) return combat != null && combat._VRLayout() == 2 ? 2 : 0;
        return choice[k];
    }

    /// <summary>Whether one choice of a setting waits for its system, such as the party meter.</summary>
    private bool ChoiceWaits(int k, int j)
    {
        if (settingWaits == null) return false;
        for (int i = 0; i < settingWaits.Length; i++)
        {
            if (settingWaits[i] == k * 8 + j) return true;
        }
        return false;
    }

    /// <summary>Makes the game follow one setting's choice.</summary>
    private void ApplySetting(int k)
    {
        int c = choice[k];
        if (k == EwSettingsData.MAIN_ARM)
        {
            if (combat == null) return;
            combat._SetMainArm(c == 0);
            if (mainArmSwitch != null) mainArmSwitch._Refresh();
        }
        else if (k == EwSettingsData.LAYOUT)
        {
            if (combat != null) combat._SetVRLayout(c == 2 ? 2 : 0);
        }
        else if (k == EwSettingsData.DASH)
        {
            if (combat != null) combat.smoothDash = c == 1;
        }
        else if (k == EwSettingsData.VIGNETTE)
        {
            if (combat != null && combat.motion != null) combat.motion.comfortOn = c == 0;
        }
        else if (k == EwSettingsData.NUMBERS)
        {
            if (ui != null) ui.showNumbers = c == 0;
        }
        else if (k == EwSettingsData.PHOTO) SetPhoto(c == 1);
        else if (k == EwSettingsData.QUALITY)
        {
            if (combat != null && combat.fx != null) combat.fx.quality = c;
        }
        else if (k == EwSettingsData.OTHERS_FX)
        {
            if (combat != null && combat.fx != null) combat.fx.othersFx = c;
        }
        else if (k == EwSettingsData.ALLY_TELEGRAPHS)
        {
            if (combat != null) combat.allyShapes = c == 0;
        }
        else if (k == EwSettingsData.TELEGRAPH_SET)
        {
            if (telegraphs != null) telegraphs.palette = c;
        }
        else if (k == EwSettingsData.PLATES)
        {
            float range = 5f + 5f * c;
            if (combat != null && combat.dummies != null)
            {
                for (int i = 0; i < combat.dummies.Length; i++)
                {
                    if (combat.dummies[i] != null) combat.dummies[i].plateRange = range;
                }
            }
        }
        else if (k == EwSettingsData.METER)
        {
            if (meterPanel != null) meterPanel.SetActive(c != 2);
        }
        else if (k == EwSettingsData.CROUCH)
        {
            if (combat != null) combat._SetCrouch(c);
        }
        else if (k == EwSettingsData.RETICLE_SHAPE || k == EwSettingsData.RETICLE_SIZE || k == EwSettingsData.RETICLE_COLOUR)
        {
            if (ui != null) ui._Reticle(choice[EwSettingsData.RETICLE_SHAPE], ReticleSize(), ReticleColour());
        }
    }

    private float ReticleSize()
    {
        int c = choice[EwSettingsData.RETICLE_SIZE];
        return c == 0 ? 0.7f : (c == 2 ? 1.3f : 1f);
    }

    private Color ReticleColour()
    {
        int c = choice[EwSettingsData.RETICLE_COLOUR];
        if (c == 1) return gold;
        if (c == 2) return new Color(0.561f, 0.816f, 1f, 1f);
        return cream;
    }

    private void SaveSetting(int k)
    {
        if (k == EwSettingsData.MAIN_ARM) PlayerData.SetBool(KeyMainArm, choice[k] == 0);       // the key the world switch uses too
        else PlayerData.SetInt(KeySetting + settingKeys[k], choice[k]);
    }

    /// <summary>Every setting back to where it starts, saved.</summary>
    private void ResetSettings()
    {
        for (int k = 0; k < EwSettingsData.COUNT; k++)
        {
            if (!settingBuilt[k]) continue;
            choice[k] = settingDefault[k];
            ApplySetting(k);
            SaveSetting(k);
        }
    }

    /// <summary>Edit mode works over the game, so the tablet goes away first.</summary>
    private void EditClicked()
    {
        if (hudEdit == null) return;
        Close();
        hudEdit._Begin();
    }

    private void SetPhoto(bool on)
    {
        if (telegraphs != null) telegraphs.photosensitive = on;
        if (ui != null) ui.photosensitive = on;
        if (combat != null && combat.fx != null) combat.fx.photosensitive = on;
        // the hologram's climbing band and the projector's bands stand still
        float motion = on ? 0f : 1f;
        if (holoPanel != null) holoPanel.SetFloat("_Motion", motion);
        if (holoText != null) holoText.SetFloat("_Motion", motion);
        if (holoBeam != null) holoBeam.SetFloat("_Motion", motion);
    }

    private void SaveLoadout()
    {
        if (combat == null || combat.wheels == null) return;
        string key = S(PlaceKey(ClassNow())) + KeyPlaceFour;
        for (int i = 0; i < combat.wheels.Length && i < Places; i++)
        {
            PlayerData.SetInt(key + i.ToString(), combat.wheels[i]);
        }
    }

    /// <summary>VRChat has loaded this player's saved data: take their settings and their loadout from an earlier visit.</summary>
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        // settings: each saved choice, or for the first four the older yes-or-no keys
        bool flag;
        if (PlayerData.TryGetBool(player, KeyPhoto, out flag)) choice[EwSettingsData.PHOTO] = flag ? 1 : 0;
        if (PlayerData.TryGetBool(player, KeyMeterHidden, out flag)) choice[EwSettingsData.METER] = flag ? 2 : 0;
        if (PlayerData.TryGetBool(player, KeyNumbersOff, out flag)) choice[EwSettingsData.NUMBERS] = flag ? 1 : 0;
        for (int k = 0; k < EwSettingsData.COUNT; k++)
        {
            if (k == EwSettingsData.MAIN_ARM || !settingBuilt[k]) continue;
            int stored;
            if (PlayerData.TryGetInt(player, KeySetting + settingKeys[k], out stored) && stored >= 0 && stored < settingCount[k]) choice[k] = stored;
            if (ChoiceWaits(k, choice[k])) choice[k] = settingDefault[k];
            ApplySetting(k);
        }
        LoadCharacter(player);
    }

    /// <summary>
    /// The character's own build: tiers, the grid's splits and every class's wheels, from the keys of
    /// the character in play. What has no saved key starts from nothing, and wheels from the builder's.
    /// </summary>
    private void LoadCharacter(VRCPlayerApi player)
    {
        if (combat != null && startPlaces == null)
        {
            startPlaces = new int[EwClassData.Count * Places];
            for (int c = 0; c < EwClassData.Count; c++)
            {
                for (int i = 0; i < Places; i++) startPlaces[c * Places + i] = combat._ClassPlace(c, i);
            }
        }
        else if (combat != null)
        {
            for (int c = 0; c < EwClassData.Count; c++)
            {
                for (int i = 0; i < Places; i++) combat._SetClassPlace(c, i, startPlaces[c * Places + i]);
            }
        }
        // tiers: each class's taken only if its saved total fits the points this character has
        int[] saved = new int[rows];
        int[] total = new int[EwClassData.Count];
        for (int row = 0; row < rows; row++)
        {
            int tier;
            if (rowAbility[row] > 0 && PlayerData.TryGetInt(player, S(KeyTier) + rowKey[row], out tier)) saved[row] = Mathf.Clamp(tier, 0, 4);
            total[rowClass[row]] += saved[row];
        }
        for (int row = 0; row < rows; row++)
        {
            bool fits = combat != null && total[rowClass[row]] <= LevelOfClass(rowClass[row]);
            rowTier[row] = fits ? saved[row] : 0;
            if (combat != null && rowAbility[row] > 0) combat._SetTier(rowAbility[row], rowTier[row]);
        }
        // the grid: each class's four loadouts, each taken only if it fits the points this character has
        for (int gc = 0; gc < EwGridData.Classes; gc++)
        {
            for (int lo = 0; lo < 4; lo++) LoadGrid(player, gc, lo);
            int savedLoadout;
            loadouts[gc] = 0;
            if (PlayerData.TryGetInt(player, S(KeyAmpLoadout) + gc.ToString(), out savedLoadout)) loadouts[gc] = Mathf.Clamp(savedLoadout, 0, 3);
            ApplyGridOf(gc);
        }
        if (combat != null && combat.wheels != null)
        {
            int[] slots = EwAbilityTable.Slot();
            for (int cls = 0; cls < EwClassData.Count; cls++)
            {
                string key = S(PlaceKey(cls));
                // the wheels are saved four places an arm; an older save of five an arm keeps its first four
                int probe;
                bool four = PlayerData.TryGetInt(player, key + KeyPlaceFour + "0", out probe);
                int count = four ? Places : 10;
                for (int i = 0; i < count; i++)
                {
                    int ab;
                    if (!PlayerData.TryGetInt(player, (four ? key + KeyPlaceFour : key) + i.ToString(), out ab)) continue;
                    int place = i;
                    if (!four)
                    {
                        if (i % 5 >= PerArm) continue;
                        place = (i / 5) * PerArm + i % 5;
                    }
                    // only an ability of that class that belongs on a wheel and on that arm, or nothing
                    if (ab < 0 || ab >= slots.Length) continue;
                    if (ab > 0 && slots[ab] != EwAbilityTable.SLOT_WHEEL) continue;
                    if (!PlaceAllows(cls, place, ab)) continue;
                    combat._SetClassPlace(cls, place, ab);
                }
            }
        }
        if (open) Refresh();
    }

    // ---- what the pages show ----------------------------------------------------------------

    private void Refresh()
    {
        refreshAt = Time.time + 0.25f;
        if (stale) return;
        if (vitals != null && combat != null)
        {
            vitals.text = "HEALTH " + Mathf.CeilToInt(combat._Health()).ToString() + " / " + Mathf.RoundToInt(combat.maxHealth).ToString()
                + "\n" + EwClassData.ResourceName()[ClassNow()] + " " + Mathf.FloorToInt(combat._Charge()).ToString();
        }
        if (page == PageAbilities)
        {
            ShowAbilities();
            ShowCard();
        }
        else if (page == PageGrid) ShowGrid();
        else if (page == PageCharacter) ShowCharacter();
        else if (page == PageSettings) ShowSettings();
        else if (page == PageEffects) ShowEffects();
        else if (page == PageInventory && gear != null) gear._Show();
        else if (page == PageSupplies && supplies != null) supplies._Show();
        else if ((page == PageVendor || page == PageBank || page == PagePost) && storage != null) storage._Show();
        else if (page == PageQuests && quests != null) quests._Show();
        else if (page == PageMap && map != null) map._Show();
        else if ((page == PageBoard || page == PageKiosk) && characters != null) characters._Show();
    }

    /// <summary>
    /// The Effects page: what is on the player now, one row each, debuffs first, as Destiny 2 lists
    /// buffs and debuffs. The time left sits before the name, as Destiny 2's does since The Final
    /// Shape. A debuff is framed red and says DEBUFF, so the colour is never the only cue.
    /// </summary>
    private void ShowEffects()
    {
        if (combat == null || effectRows == null) return;
        int n = combat._Effects(fxNames, fxWords, fxLeft, fxBad, fxSource);
        Color red = new Color(1f, 0.42f, 0.36f, 1f);
        for (int i = 0; i < effectRows.Length; i++)
        {
            bool on = i < n;
            if (effectRows[i] == null) continue;
            if (effectRows[i].activeSelf != on) effectRows[i].SetActive(on);
            if (!on) continue;
            bool bad = fxBad[i];
            if (effectFrames != null && i < effectFrames.Length && effectFrames[i] != null) effectFrames[i].color = bad ? red : ink3;
            if (effectNames != null && i < effectNames.Length && effectNames[i] != null) effectNames[i].text = fxNames[i];
            if (effectWords != null && i < effectWords.Length && effectWords[i] != null) effectWords[i].text = fxWords[i];
            if (effectKinds != null && i < effectKinds.Length && effectKinds[i] != null)
            {
                effectKinds[i].text = bad ? "DEBUFF" : "BUFF";
                effectKinds[i].color = bad ? red : green;
            }
            if (effectTimes != null && i < effectTimes.Length && effectTimes[i] != null)
            {
                float t = fxLeft[i];
                string words = "";
                if (t >= 60f) words = Mathf.FloorToInt(t / 60f).ToString() + ":" + Mathf.FloorToInt(t % 60f).ToString("00");
                else if (t >= 0f) words = t.ToString(t < 10f ? "0.0" : "0") + " S";
                effectTimes[i].text = words;
            }
            if (effectIcons != null && i < effectIcons.Length && effectIcons[i] != null)
            {
                int ab = fxSource[i];
                Sprite picture = (abilityIcons != null && ab > 0 && ab < abilityIcons.Length) ? abilityIcons[ab] : null;
                effectIcons[i].sprite = picture != null ? picture : effectBlank;
                effectIcons[i].color = bad ? red : cream;
            }
        }
        if (effectsEmpty != null) effectsEmpty.gameObject.SetActive(n == 0);
    }

    private void ShowCharacter()
    {
        if (combat == null) return;
        string name = Utilities.IsValid(me) ? me.displayName : "PLAYER ONE";
        if (charName != null) charName.text = name.ToUpper();
        if (charRowName != null) charRowName.text = name.ToUpper();
        string playingName = ClassName(ClassNow());
        if (charRowLine != null) charRowLine.text = playingName.Substring(0, 1) + playingName.Substring(1).ToLower() + " " + combat.level.ToString() + ", Driftborn";
        if (charLevel != null) charLevel.text = "LEVEL " + combat.level.ToString();
        int playing = ClassNow();
        string[] names = EwClassData.Name();
        if (charClassName != null) charClassName.text = names[playing];
        if (charClassIcon != null && classIcons != null && playing < classIcons.Length)
        {
            charClassIcon.sprite = classIcons[playing];
            if (classColours != null && playing < classColours.Length) charClassIcon.color = classColours[playing];
        }
        bool locked = Locked();
        for (int c = 0; c < EwClassData.Count; c++)
        {
            bool on = c == playing;
            // the proving ground teaches every class at the test character's level; class levels of their own come with experience
            if (classRowFrames != null && c < classRowFrames.Length && classRowFrames[c] != null) classRowFrames[c].color = on ? cream : ink3;
            if (classRowBacks != null && c < classRowBacks.Length && classRowBacks[c] != null) classRowBacks[c].color = on ? new Color(0.173f, 0.153f, 0.192f, 1f) : ink;
            if (classRowNames != null && c < classRowNames.Length && classRowNames[c] != null) classRowNames[c].color = on ? cream : (locked ? mute : cream);
            if (classRowLevels != null && c < classRowLevels.Length && classRowLevels[c] != null)
            {
                // each class keeps its own level; one not yet learned says what opens it, or the level it starts at
                string why = levels != null ? levels._WhyLocked(c) : "";
                bool learned = levels == null || levels._Learned(c);
                string own = why.Length > 0 ? why : ((learned ? "LEVEL " : "LEARN AT LEVEL ") + LevelOfClass(c).ToString());
                classRowLevels[c].text = on ? "" : (locked ? "IN COMBAT" : own);
                classRowLevels[c].color = (locked || why.Length > 0) ? mute : cream;
            }
            if (classRowChips != null && c < classRowChips.Length && classRowChips[c] != null && classRowChips[c].activeSelf != on) classRowChips[c].SetActive(on);
        }
        if (charClassLevel != null) charClassLevel.text = "LEVEL " + combat.level.ToString();
        if (charToLevel != null)
        {
            // experience into the level, and the rested pool under it
            string xp = levels != null ? levels._XpWords() : "TO LEVEL " + (combat.level + 1).ToString();
            string rested = levels != null ? levels._RestedWords() : "";
            charToLevel.text = rested.Length > 0 ? xp + "\n" + rested : xp;
        }
        if (statValues != null && statValues.Length >= 8)
        {
            // gear's numbers as typed in for the proving ground, with what tiers and the grid add; guard and shields are not built
            if (statValues[0] != null) statValues[0].text = Mathf.RoundToInt(combat.power).ToString();
            if (statValues[1] != null) statValues[1].text = Mathf.RoundToInt(combat.precision).ToString() + "%";
            if (statValues[2] != null) statValues[2].text = Mathf.RoundToInt(combat.tempo).ToString() + "%";
            if (statValues[3] != null) statValues[3].text = Mathf.RoundToInt(combat.flow).ToString() + "%";
            if (statValues[4] != null) statValues[4].text = "0%";
            if (statValues[5] != null) statValues[5].text = Mathf.RoundToInt(combat.maxHealth).ToString();
            if (statValues[6] != null) statValues[6].text = Mathf.RoundToInt(combat.armor).ToString();
            if (statValues[7] != null) statValues[7].text = "0";
        }
        if (statGrid != null)
        {
            int cls = ClassNow();
            int at = GridBase(cls, loadouts[cls]);
            int role = GridRole(at);
            statGrid.text = "THE GRID: " + GridSpent(at).ToString() + " OF " + GridTotal().ToString() + " POINTS SPENT, "
                + (role >= 0 ? EwGridData.RoleName(role, cls) : "NO ROLE YET");
        }
    }

    private void ShowSettings()
    {
        if (choice == null) return;
        if (optionFrames != null && optionSetting != null && optionChoice != null)
        {
            for (int i = 0; i < optionFrames.Length && i < optionSetting.Length && i < optionChoice.Length; i++)
            {
                int k = optionSetting[i];
                int now = SettingNow(k);
                bool on = now == optionChoice[i];
                bool waiting = ChoiceWaits(k, optionChoice[i]);
                if (optionFrames[i] != null) optionFrames[i].color = on ? cream : ink3;
                if (optionBacks != null && i < optionBacks.Length && optionBacks[i] != null) optionBacks[i].color = on ? cream : (waiting ? ink : new Color(0.173f, 0.153f, 0.192f, 1f));
                if (optionTexts != null && i < optionTexts.Length && optionTexts[i] != null) optionTexts[i].color = on ? ink : (waiting ? ink3 : cream);
            }
        }
        if (settingBars != null)
        {
            for (int k = 0; k < settingBars.Length && k < EwSettingsData.COUNT; k++)
            {
                if (settingBars[k] == null) continue;
                settingBars[k].fillAmount = settingCount[k] > 1 ? choice[k] / (float)(settingCount[k] - 1) : 0f;
                if (settingBarTexts != null && k < settingBarTexts.Length && settingBarTexts[k] != null)
                {
                    string[] values = settingOptions[k].Split('|');
                    settingBarTexts[k].text = values[choice[k]];
                }
            }
        }
        if (telegraphChips != null && telegraphPreview != null)
        {
            int set = choice[EwSettingsData.TELEGRAPH_SET];
            for (int t = 0; t < telegraphChips.Length && t < 4; t++)
            {
                if (telegraphChips[t] != null && set * 4 + t < telegraphPreview.Length) telegraphChips[t].color = telegraphPreview[set * 4 + t];
            }
        }
        if (reticlePreview != null)
        {
            int shape = choice[EwSettingsData.RETICLE_SHAPE];
            Color colour = ReticleColour();
            for (int r = 0; r < reticlePreview.Length; r++)
            {
                if (reticlePreview[r] == null) continue;
                int of = r < 2 ? r : 2;
                reticlePreview[r].gameObject.SetActive(of == shape);
                reticlePreview[r].color = colour;
            }
            float size = ReticleSize();
            if (reticlePreviewScale != null) reticlePreviewScale.localScale = new Vector3(size, size, 1f);
        }
        if (editText != null) editText.text = "EDIT INTERFACE";
        if (editNote != null) editNote.text = inVR
            ? "Move, resize and hide every part of the display with your main hand, and put the display on your body or your head."
            : "Move, resize and hide every part of the display, with three presets.";
    }
}
