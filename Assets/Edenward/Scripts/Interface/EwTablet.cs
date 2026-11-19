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
    [Tooltip("A hand at rest: its dot, its five small dots and its words.")]
    public GameObject[] handRoots;
    [Tooltip("Five small dots for each hand, lit for each place that is filled.")]
    public Image[] handMinis;
    public Text[] handLetters;
    public Text[] handSides;
    public Text[] handHints;
    [Tooltip("A hand's wheel, open: a disc with the five places.")]
    public GameObject[] wheelRoots;
    public Text[] wheelTitles;
    public Text[] wheelLetters;
    [Tooltip("The ten places: five on the main arm, then five on the off arm.")]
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

    [Header("Grid page: 36 nodes, path by path, and the nine keystones' names")]
    public Image[] nodeRings;
    public Image[] nodeEdges;
    public Image[] nodeInners;
    public Text[] nodeNumbers;
    public Text[] keyNames;
    public Text[] pathCounts;
    [Tooltip("The bought part of each path's line.")]
    public Image[] trackFills;
    [Tooltip("Each path's colour, the Gunslinger's three then the Vanguard's three.")]
    public Color[] pathColours;
    [Tooltip("Each path's name, role and rule, and the three stat names under THIS BUILD GIVES. The page rewrites them for the class in play.")]
    public Text[] pathNameTexts;
    public Text[] pathRoleTexts;
    public Text[] pathRuleTexts;
    public Text[] statNameTexts;
    public Image gridPointsFrame;
    public Image gridPointsBack;
    public Text gridPointsText;
    public Text gridClassText;
    public Image[] loadoutFrames;
    public Image[] loadoutBacks;
    public Text[] loadoutTexts;
    public Text gridDamageText;
    public Text gridHealingText;
    public Text gridHealthText;
    public Text gridKeysText;
    public Text gridRoleText;
    public Text gridTotalText;
    public Text gridSpentText;
    public Text gridLevelsText;
    public Text gridFoundText;
    public Image[] gridFoundPips;
    [Tooltip("The card that says what the node under the pointer gives.")]
    public RectTransform gridTip;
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

    public const int PageCharacter = 0;
    public const int PageAbilities = 1;
    public const int PageGrid = 2;
    public const int PageQuests = 4;
    public const int PageMap = 5;
    public const int PageSettings = 7;

    /// <summary>Raised whenever the builder has to make the tablet differently.</summary>
    public const int Version = 12;

    private const string KeyMainArm = "ew_main_arm_right";
    private const string KeyPhoto = "ew_photosensitive";
    private const string KeyMeterHidden = "ew_meter_hidden";
    private const string KeyNumbersOff = "ew_numbers_off";
    private const string KeyPlace = "ew_pg_place_";     // the proving ground's loadout, one number for each place
    private const string KeyPlaceVanguard = "ew_pg_vplace_";   // the Vanguard's loadout, the same way
    private const string KeyTier = "ew_pg_tier_";       // the proving ground's tiers, one number for each ability, by its key
    private const string KeyGrid = "ew_pg_grid_";       // nodes bought, by loadout and path: ew_pg_grid_0_2 is loadout 1's Versatile
    private const string KeyGridVanguard = "ew_pg_vgrid_";     // the Vanguard's, the same way
    private const string KeyGridLoadoutVanguard = "ew_pg_vgrid_loadout";
    private const string KeyGridLoadout = "ew_pg_grid_loadout";
    private const string KeySetting = "ew_set_";           // each setting's choice, by its key

    private VRCPlayerApi me;
    private bool inVR;
    private bool stale;                   // built by an older version: say so and do nothing else
    private bool open;
    private int page = PageAbilities;
    private float refreshAt;
    private Vector3 baseScale;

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
    private string[] placeKeys;
    private Color cream;
    private Color ink;
    private Color inkDeep;
    private Color ink3;
    private Color mute;
    private Color gold;
    private Color green;
    // the grid: each class's four loadouts' splits, three numbers each, and each class's loadout in use
    private int[] splits;
    private int[] loadouts;
    private int gridShownClass = -1;         // the class whose words the Grid page shows
    private string[] gridPathNames;
    private string[] gridSmall;
    private string[] gridKeyNames;
    private string[] gridKeyTexts;
    private bool[] gridKeyBuilt;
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
        pageNames = new string[] { "CHARACTER", "ABILITIES", "GRID", "INVENTORY", "QUESTS", "MAP", "GROUP", "SETTINGS" };
        placeKeys = new string[] { "1", "3", "5", "7", "9", "2", "4", "6", "8", "0" };
        splits = new int[EwGridData.Classes * 4 * EwGridData.Paths];
        loadouts = new int[EwGridData.Classes];
        gridPathNames = EwGridData.PathName(0);
        gridSmall = EwGridData.SmallText(0);
        gridKeyNames = EwGridData.KeyName(0);
        gridKeyTexts = EwGridData.KeyText(0);
        gridKeyBuilt = EwGridData.KeyBuilt(0);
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
        placeScale = new float[10];
        for (int i = 0; i < 10; i++) placeScale[i] = 1f;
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
        if (gridTip != null) gridTip.gameObject.SetActive(false);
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
        if (hudEdit != null && hudEdit._IsEditing()) return;
        if (!inVR)
        {
            if (Input.GetKeyDown(openKey)) Toggle();
            else if (Input.GetKeyDown(abilitiesKey)) KeyPage(PageAbilities);
            else if (Input.GetKeyDown(mapKey)) KeyPage(PageMap);
            else if (Input.GetKeyDown(questsKey)) KeyPage(PageQuests);
        }
        if (!open) return;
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
            if (hoverKind == KindPlace && hoverValue / 5 == openArm) onWheel = true;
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
        if (root == null || !Utilities.IsValid(me)) return;
        if (!open)
        {
            // it opens in front of the eyes and then stays there, so the player can look across it
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
            float far = inVR ? 0.9f : 1.05f;
            float size = inVR ? 0.6f : 1f;
            root.transform.SetPositionAndRotation(head.position + facing * new Vector3(0f, inVR ? -0.15f : 0f, far), facing);
            root.transform.localScale = baseScale * size;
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
        if (gridTip != null) gridTip.gameObject.SetActive(false);
        if (root != null) root.SetActive(false);
        if (combat != null) combat.uiOpen = false;
        if (ui != null && !inVR) ui._Hide(false);
    }

    private void ShowPage(int which)
    {
        if (which < 0 || which >= 8) return;
        page = which;
        pressed = false;
        EndCarry();
        pick = -1;
        SetWheel(-1);
        if (card != null) card.SetActive(false);
        if (compareCard != null) compareCard.SetActive(false);
        if (gridTip != null) gridTip.gameObject.SetActive(false);
        if (pages != null)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null) pages[i].SetActive(i == which && !stale);
            }
        }
        if (title != null) title.text = stale ? "REBUILD NEEDED" : pageNames[which];
        if (tabFrames != null)
        {
            for (int i = 0; i < tabFrames.Length; i++)
            {
                if (tabFrames[i] != null) tabFrames[i].color = i == which ? cream : inkDeep;
                if (tabTexts != null && i < tabTexts.Length && tabTexts[i] != null) tabTexts[i].color = i == which ? ink : cream;
            }
        }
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
    }

    private bool Locked()
    {
        return combat == null || combat._InFight();
    }

    /// <summary>The class in play: 0 the Gunslinger, 1 the Vanguard.</summary>
    private int ClassNow()
    {
        return combat != null && combat.playerClass == 1 ? 1 : 0;
    }

    private string ClassName(int cls)
    {
        return cls == 1 ? "VANGUARD" : "GUNSLINGER";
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
        return rowClass[row] == cls && ArmAllows(row, place / 5);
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

    /// <summary>Which of the ten places holds an ability, -1 for none.</summary>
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
            for (int i = 0; i < 10 && i < placeLifts.Length; i++)
            {
                bool up = openArm == i / 5 && hoverKind == KindPlace && hoverValue == i && (RowAt(i) >= 0 || pick >= 0);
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
        if (place % 5 >= combat.slotsPerArm) return;
        if (!Locked())
        {
            int ab = rowAbility[pick];
            int held = combat.wheels[place];
            int from = PlaceOf(ab);
            if (!ArmAllows(pick, place / 5))
            {
                // the Vanguard's sword abilities stay on the main arm and its cannon abilities on the off arm
                notice = rowArm[pick] == 1 ? rowNames[pick] + " IS A SWORD ABILITY: IT GOES ON THE MAIN ARM."
                    : rowNames[pick] + " FIRES FROM THE ARM CANNON: IT GOES ON THE OFF ARM.";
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
            for (int place = 0; place < 5; place++)
            {
                int i = arm * 5 + place;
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
                else if (pick >= 0 && !fits) handHints[arm].text = arm == 0 ? "CANNON: OFF ARM ONLY" : "SWORD: MAIN ARM ONLY";
                else if (pick >= 0) handHints[arm].text = "DROP IT HERE";
                else handHints[arm].text = filled.ToString() + " OF 5 FILLED";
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
        return row >= 0 && row < rows && rowClass[row] == ClassNow() && rowAbility[row] > 0 && rowTier[row] < 4 && PointsLeft() > 0 && !Locked();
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
        PlayerData.SetInt(KeyTier + rowKey[row], tier);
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
        compareCard.transform.localPosition = hoverValue / 5 == 0 ? new Vector3(-190f, -90f, 0f) : new Vector3(-154f, -90f, 0f);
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

    /// <summary>Grid points: one every two levels, and one for each node found in the world.</summary>
    private int GridTotal()
    {
        if (combat == null) return 0;
        return combat.level / 2 + Mathf.Clamp(combat.gridFound, 0, 10);
    }

    /// <summary>Where a class's loadout starts in splits.</summary>
    private int GridBase(int cls, int lo)
    {
        return ((cls == 1 ? 1 : 0) * 4 + lo) * EwGridData.Paths;
    }

    /// <summary>Nodes bought on a path, in the class in play's loadout in use.</summary>
    private int GridHave(int path)
    {
        int cls = ClassNow();
        return splits[GridBase(cls, loadouts[cls]) + path];
    }

    private string GridKeyOf(int cls)
    {
        return cls == 1 ? KeyGridVanguard : KeyGrid;
    }

    private int GridLeft()
    {
        int spent = 0;
        for (int p = 0; p < EwGridData.Paths; p++) spent += GridHave(p);
        return GridTotal() - spent;
    }

    /// <summary>A click on the next node in a line buys it; a click on the last bought node takes it back.</summary>
    private void NodeClicked(int value)
    {
        if (Locked() || value < 0 || value >= EwGridData.Paths * EwGridData.Nodes) return;
        int path = value / EwGridData.Nodes;
        int i = value % EwGridData.Nodes;
        int have = GridHave(path);
        if (i == have && GridLeft() > 0) have += 1;
        else if (i == have - 1) have -= 1;
        else return;
        int cls = ClassNow();
        splits[GridBase(cls, loadouts[cls]) + path] = have;
        PlayerData.SetInt(GridKeyOf(cls) + loadouts[cls].ToString() + "_" + path.ToString(), have);
        ApplyGrid();
    }

    /// <summary>Each loadout keeps its own split. For now only the grid follows the loadout.</summary>
    private void SetLoadout(int which)
    {
        if (Locked() || which < 0 || which > 3) return;
        int cls = ClassNow();
        loadouts[cls] = which;
        PlayerData.SetInt(cls == 1 ? KeyGridLoadoutVanguard : KeyGridLoadout, which);
        ApplyGrid();
    }

    private void ResetGrid()
    {
        if (Locked()) return;
        int cls = ClassNow();
        for (int p = 0; p < EwGridData.Paths; p++)
        {
            splits[GridBase(cls, loadouts[cls]) + p] = 0;
            PlayerData.SetInt(GridKeyOf(cls) + loadouts[cls].ToString() + "_" + p.ToString(), 0);
        }
        ApplyGrid();
    }

    /// <summary>The class in play's split goes to the combat manager.</summary>
    private void ApplyGrid()
    {
        ApplyGridOf(ClassNow());
    }

    /// <summary>A class's loadout in use goes to the combat manager, which keeps each class's grid.</summary>
    private void ApplyGridOf(int cls)
    {
        if (combat == null) return;
        int at = GridBase(cls, loadouts[cls]);
        combat._SetClassGrid(cls, splits[at], splits[at + 1], splits[at + 2]);
    }

    /// <summary>
    /// The Grid page's words change to the class in play: the second path is Remedy for the
    /// Gunslinger and Bulwark for the Vanguard, and a class that cannot heal shows no healing.
    /// </summary>
    private void ShowGridClass(int cls)
    {
        gridShownClass = cls;
        gridPathNames = EwGridData.PathName(cls);
        gridSmall = EwGridData.SmallText(cls);
        gridKeyNames = EwGridData.KeyName(cls);
        gridKeyTexts = EwGridData.KeyText(cls);
        gridKeyBuilt = EwGridData.KeyBuilt(cls);
        string[] roles = EwGridData.PathRole(cls);
        string[] rules = EwGridData.RuleText(cls);
        for (int p = 0; p < EwGridData.Paths; p++)
        {
            Color colour = PathColour(p);
            if (pathNameTexts != null && p < pathNameTexts.Length && pathNameTexts[p] != null)
            {
                pathNameTexts[p].text = gridPathNames[p];
                pathNameTexts[p].color = colour;
            }
            if (pathRoleTexts != null && p < pathRoleTexts.Length && pathRoleTexts[p] != null) pathRoleTexts[p].text = roles[p];
            if (pathRuleTexts != null && p < pathRuleTexts.Length && pathRuleTexts[p] != null) pathRuleTexts[p].text = rules[p];
            if (trackFills != null && p < trackFills.Length && trackFills[p] != null) trackFills[p].color = colour;
        }
        if (keyNames != null)
        {
            for (int k = 0; k < keyNames.Length && k < gridKeyNames.Length; k++)
            {
                if (keyNames[k] == null) continue;
                string name = gridKeyNames[k];
                int space = name.IndexOf(' ');
                keyNames[k].text = space > 0 ? name.Substring(0, space) + "\n" + name.Substring(space + 1) : name;
            }
        }
        // THIS BUILD GIVES: damage, healing and health, or for a class that cannot heal damage and health
        bool heals = EwGridData.Heals(cls);
        if (statNameTexts != null && statNameTexts.Length >= 3)
        {
            if (statNameTexts[0] != null) statNameTexts[0].text = "DAMAGE";
            if (statNameTexts[1] != null) statNameTexts[1].text = heals ? "HEALING" : "HEALTH";
            if (statNameTexts[2] != null) statNameTexts[2].text = heals ? "HEALTH" : "";
        }
        if (gridDamageText != null) gridDamageText.color = PathColour(0);
        if (gridHealingText != null) gridHealingText.color = PathColour(1);
        if (gridHealthText != null)
        {
            gridHealthText.color = cream;
            gridHealthText.enabled = heals;
        }
    }

    /// <summary>A path's colour for the class in play.</summary>
    private Color PathColour(int path)
    {
        int i = ClassNow() * EwGridData.Paths + path;
        if (pathColours != null && i < pathColours.Length) return pathColours[i];
        if (pathColours != null && path < pathColours.Length) return pathColours[path];
        return cream;
    }

    private string Percent(float value)
    {
        return "+" + value.ToString("0.##") + "%";
    }

    /// <summary>The role the gate board will suggest, from the heaviest path.</summary>
    private int GridRole()
    {
        int a = GridHave(0);
        int r = GridHave(1);
        int v = GridHave(2);
        if (a + r + v == 0) return -1;
        if (v > a && v > r) return 2;
        return a >= r ? 0 : 1;
    }

    private void ShowGrid()
    {
        if (combat == null || splits == null) return;
        int cls = ClassNow();
        if (cls != gridShownClass) ShowGridClass(cls);
        int left = GridLeft();
        bool locked = Locked();
        for (int p = 0; p < EwGridData.Paths; p++)
        {
            int have = GridHave(p);
            Color colour = PathColour(p);
            for (int i = 0; i < EwGridData.Nodes; i++)
            {
                int n = p * EwGridData.Nodes + i;
                bool bought = i < have;
                bool canBuy = i == have && left > 0 && !locked;
                if (nodeEdges != null && n < nodeEdges.Length && nodeEdges[n] != null) nodeEdges[n].color = bought ? colour : (canBuy ? gold : ink3);
                if (nodeInners != null && n < nodeInners.Length && nodeInners[n] != null) nodeInners[n].color = bought ? colour : inkDeep;
                if (nodeNumbers != null && n < nodeNumbers.Length && nodeNumbers[n] != null) nodeNumbers[n].color = bought ? ink : (canBuy ? gold : mute);
                if (nodeRings != null && n < nodeRings.Length && nodeRings[n] != null) nodeRings[n].color = canBuy ? gold : new Color(0f, 0f, 0f, 0f);
                if ((i + 1) % 4 == 0 && keyNames != null)
                {
                    int k = p * 3 + (i + 1) / 4 - 1;
                    if (k < keyNames.Length && keyNames[k] != null) keyNames[k].color = bought ? cream : mute;
                }
            }
            if (trackFills != null && p < trackFills.Length && trackFills[p] != null) trackFills[p].fillAmount = have > 1 ? (have - 1) / 11f : 0f;
            if (pathCounts != null && p < pathCounts.Length && pathCounts[p] != null) pathCounts[p].text = have.ToString() + " OF 12";
        }

        if (gridClassText != null) gridClassText.text = ClassName(ClassNow()) + ", LEVEL " + combat.level.ToString();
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
            int at = GridBase(cls, b);
            bool used = splits[at] + splits[at + 1] + splits[at + 2] > 0;
            if (loadoutFrames != null && b < loadoutFrames.Length && loadoutFrames[b] != null) loadoutFrames[b].color = on ? cream : ink3;
            if (loadoutBacks != null && b < loadoutBacks.Length && loadoutBacks[b] != null) loadoutBacks[b].color = on ? cream : (used ? new Color(0.173f, 0.153f, 0.192f, 1f) : ink);
            if (loadoutTexts != null && b < loadoutTexts.Length && loadoutTexts[b] != null) loadoutTexts[b].color = on ? ink : (used ? cream : mute);
        }

        bool heals = EwGridData.Heals(cls);
        if (gridDamageText != null) gridDamageText.text = Percent(combat._GridPercent(0));
        // a class that cannot heal shows health in the middle and nothing after it
        if (gridHealingText != null) gridHealingText.text = Percent(combat._GridPercent(heals ? 1 : 2));
        if (gridHealthText != null) gridHealthText.text = heals ? Percent(combat._GridPercent(2)) : "";
        if (gridKeysText != null)
        {
            string keys = "";
            for (int k = 0; k < gridKeyNames.Length; k++)
            {
                if (GridHave(k / 3) < 4 * (k % 3 + 1)) continue;
                if (keys.Length > 0) keys += ", ";
                keys += gridKeyNames[k];
            }
            gridKeysText.text = keys.Length > 0 ? keys : "NONE YET";
        }
        if (gridRoleText != null)
        {
            int role = GridRole();
            string[] roleNames = EwGridData.RoleName(cls);
            gridRoleText.text = role >= 0 ? roleNames[role] : "NONE YET";
            gridRoleText.color = role == 0 || role == 1 ? PathColour(role) : cream;
        }
        int found = Mathf.Clamp(combat.gridFound, 0, 10);
        int total = GridTotal();
        if (gridTotalText != null) gridTotalText.text = total.ToString() + (total == 1 ? " POINT" : " POINTS");
        if (gridSpentText != null) gridSpentText.text = (total - left).ToString() + " SPENT, " + left.ToString() + " TO SPEND";
        if (gridLevelsText != null) gridLevelsText.text = (combat.level / 2).ToString() + " FROM LEVELS, ONE EVERY TWO LEVELS";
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

    /// <summary>The card beside the node under the pointer: what it gives and whether it can be bought.</summary>
    private void ShowGridTip()
    {
        if (gridTip == null) return;
        bool show = open && !stale && page == PageGrid && hoverKind == KindNode && hoverValue >= 0 && hoverValue < EwGridData.Paths * EwGridData.Nodes;
        gridTip.gameObject.SetActive(show);
        if (!show) return;
        int path = hoverValue / EwGridData.Nodes;
        int i = hoverValue % EwGridData.Nodes;
        int have = GridHave(path);
        int left = GridLeft();
        bool key = (i + 1) % 4 == 0;
        // placed as on the canvas: under the first two lines, over the third
        float x = 520f + i * 90f;
        float cy = 160f + path * 186f + 78f;
        float tipLeft = Mathf.Clamp(x - 170f, 248f, 1560f - 340f);
        float tipTop = path < 2 ? cy + 84f : cy - 56f - 200f;
        gridTip.anchoredPosition = new Vector2(tipLeft, -tipTop);
        Color colour = PathColour(path);
        if (tipTitle != null) tipTitle.color = colour;
        if (key)
        {
            int k = path * 3 + (i + 1) / 4 - 1;
            if (tipTitle != null) tipTitle.text = gridKeyNames[k];
            if (tipKind != null) tipKind.text = "KEYSTONE AT " + (i + 1).ToString() + " POINTS" + (gridKeyBuilt[k] ? "" : ", NOT BUILT YET");
            if (tipText != null) tipText.text = gridKeyTexts[k];
        }
        else
        {
            if (tipTitle != null) tipTitle.text = gridPathNames[path] + ", NODE " + (i + 1).ToString();
            if (tipKind != null) tipKind.text = "SMALL NODE";
            if (tipText != null) tipText.text = gridSmall[path];
        }
        string state;
        Color stateColour = mute;
        if (i < have)
        {
            state = i == have - 1 ? "BOUGHT. CLICK IT TO TAKE THE POINT BACK." : "BOUGHT";
            stateColour = cream;
        }
        else if (i == have)
        {
            state = left > 0 ? "NEXT IN LINE. CLICK IT TO SPEND 1 POINT." : "NEXT IN LINE, BUT NO POINTS ARE LEFT.";
            stateColour = gold;
        }
        else state = "NEEDS THE NODES BEFORE IT";
        if (Locked() && i >= have - 1 && i <= have)
        {
            state = "IN A FIGHT. THE GRID CHANGES ONCE IT ENDS.";
            stateColour = mute;
        }
        if (tipState != null)
        {
            tipState.text = state;
            tipState.color = stateColour;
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
        else if (k == EwSettingsData.NUMBERS)
        {
            if (ui != null) ui.showNumbers = c == 0;
        }
        else if (k == EwSettingsData.PHOTO) SetPhoto(c == 1);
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
    }

    private void SaveLoadout()
    {
        if (combat == null || combat.wheels == null) return;
        string key = ClassNow() == 1 ? KeyPlaceVanguard : KeyPlace;
        for (int i = 0; i < combat.wheels.Length && i < 10; i++)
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
        // tiers: each class's taken only if its saved total fits the points this character has
        int[] saved = new int[rows];
        int[] total = new int[2];
        for (int row = 0; row < rows; row++)
        {
            int tier;
            if (rowAbility[row] > 0 && PlayerData.TryGetInt(player, KeyTier + rowKey[row], out tier)) saved[row] = Mathf.Clamp(tier, 0, 4);
            total[rowClass[row] == 1 ? 1 : 0] += saved[row];
        }
        for (int row = 0; row < rows; row++)
        {
            bool fits = combat != null && total[rowClass[row] == 1 ? 1 : 0] <= combat.level;
            rowTier[row] = fits ? saved[row] : 0;
            if (combat != null && rowAbility[row] > 0) combat._SetTier(rowAbility[row], rowTier[row]);
        }
        // the grid: each loadout's split, taken only if it fits the points this character has
        int points = GridTotal();
        for (int gc = 0; gc < EwGridData.Classes; gc++)
        {
            for (int lo = 0; lo < 4; lo++)
            {
                int used = 0;
                int at = GridBase(gc, lo);
                for (int p = 0; p < EwGridData.Paths; p++)
                {
                    int bought;
                    int have = 0;
                    if (PlayerData.TryGetInt(player, GridKeyOf(gc) + lo.ToString() + "_" + p.ToString(), out bought)) have = Mathf.Clamp(bought, 0, EwGridData.Nodes);
                    splits[at + p] = have;
                    used += have;
                }
                if (used > points)
                {
                    for (int p = 0; p < EwGridData.Paths; p++) splits[at + p] = 0;
                }
            }
            int savedLoadout;
            if (PlayerData.TryGetInt(player, gc == 1 ? KeyGridLoadoutVanguard : KeyGridLoadout, out savedLoadout)) loadouts[gc] = Mathf.Clamp(savedLoadout, 0, 3);
            ApplyGridOf(gc);
        }
        if (combat != null && combat.wheels != null)
        {
            int[] slots = EwAbilityTable.Slot();
            for (int cls = 0; cls < 2; cls++)
            {
                string key = cls == 1 ? KeyPlaceVanguard : KeyPlace;
                for (int i = 0; i < 10; i++)
                {
                    int ab;
                    if (!PlayerData.TryGetInt(player, key + i.ToString(), out ab)) continue;
                    // only an ability of that class that belongs on a wheel and on that arm, or nothing
                    if (ab < 0 || ab >= slots.Length) continue;
                    if (ab > 0 && slots[ab] != EwAbilityTable.SLOT_WHEEL) continue;
                    if (!PlaceAllows(cls, i, ab)) continue;
                    combat._SetClassPlace(cls, i, ab);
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
                + (ClassNow() == 1 ? "\nMOMENTUM " : "\nCHARGE ") + Mathf.FloorToInt(combat._Charge()).ToString();
        }
        if (page == PageAbilities)
        {
            ShowAbilities();
            ShowCard();
        }
        else if (page == PageGrid) ShowGrid();
        else if (page == PageCharacter) ShowCharacter();
        else if (page == PageSettings) ShowSettings();
    }

    private void ShowCharacter()
    {
        if (combat == null) return;
        string name = Utilities.IsValid(me) ? me.displayName : "PLAYER ONE";
        if (charName != null) charName.text = name.ToUpper();
        if (charRowName != null) charRowName.text = name.ToUpper();
        if (charRowLine != null) charRowLine.text = (ClassNow() == 1 ? "Vanguard " : "Gunslinger ") + combat.level.ToString() + ", Driftborn";
        if (charLevel != null) charLevel.text = "LEVEL " + combat.level.ToString();
        if (charClassLevel != null) charClassLevel.text = "LEVEL " + combat.level.ToString();
        if (charToLevel != null) charToLevel.text = "TO LEVEL " + (combat.level + 1).ToString();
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
            if (EwGridData.Heals(ClassNow()))
            {
                statGrid.text = "THE GRID ADDS " + Percent(combat._GridPercent(0)) + " DAMAGE, " + Percent(combat._GridPercent(1))
                    + " HEALING, " + Percent(combat._GridPercent(2)) + " HEALTH";
            }
            else statGrid.text = "THE GRID ADDS " + Percent(combat._GridPercent(0)) + " DAMAGE, " + Percent(combat._GridPercent(2)) + " HEALTH";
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
