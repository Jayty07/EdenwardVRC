using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Rendering;
using VRC.Udon.Common;

/// <summary>
/// The combat manager of the proving ground (design document, sections 9, 10, 19 and 21).
///
/// This is the first slice of milestone 2: the action set, casting, telegraphs and hit
/// resolution against training dummies, and the personal combat meter. It runs the one frame
/// loop that section 21 asks for: the telegraphs and the dummies have no update of their own.
///
/// What it does for the local player:
///   - reads the inputs on desktop and in VR. Abilities are on both arms: each arm has a
///     wheel of four abilities, and an arm with nothing picked uses the weapon's own attack.
///     In VR an arm's grip opens its wheel, letting go over a place picks that ability, and
///     the arm's trigger then uses it once. On desktop the eight places are a hotbar on the keys
///     1 to 8 (1 to 4 the main arm, 5 to 8 the off arm), used at once, and the mouse buttons are the two arms' weapon attacks;
///   - runs the Gunslinger's abilities from the ability table: Quick Draw as the weapon
///     attack, eight wheel abilities, Quickstep and Overdrive;
///   - keeps health, Charge, cooldowns and dash charges. Every ability has a cooldown except
///     the weapon attack;
///   - draws every cast as a telegraph and works out what it hit, with EwGeo, on the map;
///   - tests the player's own position against the dummies' telegraphs as they land;
///   - counts damage, healing and damage taken for the current fight and the last one.
///
/// What is synced, since code drop 31: the enemies of the Warden yard are run by the instance
/// master through the enemy manager (EwEnemies), and this manager sends the local player's hits
/// to it; each player's health, downed state and longer casts go to the others through their
/// player object (EwPlayerState), which also carries heals and revives between players. The
/// training dummies stay local: every player has dummies of their own.
///
/// What it leaves for later steps: there are no sounds, parties are not synced, and the
/// weapons in a player's hands are seen only by that player.
///
/// Every number comes from Data/abilities.csv and Data/tuning.csv through the baked tables,
/// or from the test character's fields below.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCombat : UdonSharpBehaviour
{
    [Header("Parts")]
    public EwTelegraphs telegraphs;
    [Tooltip("Everything an ability can hit or heal: the training dummies, and the view of each enemy of the enemy manager.")]
    public EwDummy[] dummies;
    [Tooltip("The enemy manager of this zone, which the instance master runs. Empty for a scene with dummies only.")]
    public EwEnemies enemies;
    [Tooltip("More enemy managers, each with its own sync: the Deep Lattice has one for each wing. The combat manager asks them all wherever it asks about enemies.")]
    public EwEnemies[] raids;
    [Tooltip("The frames of colour round the view for the buffs and debuffs that matter most.")]
    public EwScreenFx screenFx;
    [Tooltip("What abilities look and sound like. Empty: abilities are telegraphs and numbers alone.")]
    public EwFx fx;
    [HideInInspector] public bool meleeBite;     // EwVanguard: the swing being landed is a later bite of the same swing
    [Tooltip("Class jumps, the slide and landings (EwMotion), built with the proving ground.")]
    public EwMotion motion;
    [Tooltip("The nearest outpost: where a downed player who was not revived is reprinted. Empty, and they stand up where they fell.")]
    public Transform reprintPoint;
    [Tooltip("Every outpost. A downed player who was not revived returns at the nearest one. Empty, and Reprint Point is used.")]
    public Transform[] reprintPoints;
    [HideInInspector] public bool allyShapes = true;      // the Settings page: other players' attacks are drawn as outlines
    [Tooltip("The display's root. It follows the view on desktop and sits in front of the chest in VR.")]
    public Transform hud;
    public Text barText;
    public Text statusText;
    public Text meterText;
    [Tooltip("The drawn display: bars, the action bar with icons, and floating combat text. Without it the words above carry everything.")]
    public EwHud ui;
    [Tooltip("The Vanguard's weapons: the chain-greatsword and the arm cannon.")]
    public EwVanguard vanguard;
    [Tooltip("The class in play: 0 Gunslinger, 1 Vanguard. The sword's stand changes it.")]
    public int playerClass = 0;
    [HideInInspector] public bool uiOpen;      // the tablet or edit mode is open: the triggers and the mouse buttons point at it and do not fire
    [HideInInspector] public bool locked;      // the title area and the fades: nothing fires and no weapon shows (code drop 46)
    [HideInInspector] public bool unarmed;     // the starting battlefield before the Rally Camp: empty hands, but the class's movement still works
    [HideInInspector] public bool unlockAll = true;   // the test character: every ability whatever the level. EwLevels turns it off for a character with levels of its own
    [HideInInspector] public float xpShare;    // how far through the level, 0 to 1, from EwLevels, for the display's bar
    [HideInInspector] public bool hudFrozen;   // edit mode: the display stays where it is, so the reticle can move across it
    [Tooltip("Each ability's tier, 0 to 4, by its number in the ability table. The tablet sets these.")]
    public int[] tiers;

    [Header("The test character: a level 6 Gunslinger in on-level Rare gear")]
    public int level = 6;
    [Tooltip("From the weapon: (10 + 2 x item level) x 1.1 for a Rare.")]
    public float weaponDamage = 24f;
    [Tooltip("Each point raises damage and healing by 1%.")]
    public float power = 15f;
    [Tooltip("The quests, told when an ability lands on a foe or an ally (design section 13, use an ability on a target).")]
    public EwQuests quests;
    [Tooltip("Critical hit chance, in percent.")]
    public float precision = 12f;
    [Tooltip("Shortens cooldowns, in percent.")]
    public float tempo = 6f;
    [Tooltip("Speeds up Charge, in percent.")]
    public float flow = 6f;
    public float maxHealth = 326f;
    [Tooltip("Grid nodes found in the world, of the ten. Grid points are one every two levels plus these. The proving ground counts all ten, as it opens all four wheel places.")]
    public int gridFound = 10;
    [Tooltip("The dash style from the Settings page: off blinks, on carries the player over DASH_SMOOTH_SECONDS.")]
    public bool smoothDash = false;
    [Tooltip("VR: where the display sits. 0 body and hands: in front of the chest, with the party on the off-hand's wrist. 2 head display: in front of the eyes, following the view, with the party on it.")]
    public int vrLayout = 0;
    public float armor = 24f;

    [Header("The action set: rows of the ability table")]
    [Tooltip("What each arm does with nothing picked: the weapon's own attack. Two entries: the main arm, then the off arm.")]
    public int[] weaponAttack;
    [Tooltip("The two wheels. Eight entries: the main arm's four places, then the off arm's four. 0 leaves a place empty. A wheel's places are, in order: up, right, left, down.")]
    public int[] wheels;
    [Tooltip("How many places on each arm's wheel are open, from 1 to 4. The design opens them with level; the proving ground opens all four.")]
    public int slotsPerArm = 4;
    [Tooltip("The mobility ability: two presses of jump in VR.")]
    public int mobility = EwAbilityTable.QUICKSTEP;
    [Tooltip("The signature ability: both grips together in VR.")]
    public int signature = EwAbilityTable.OVERDRIVE;
    [Tooltip("The later classes' weapons, one for each hand and class (EwClassData's numbers): held in the hand in VR and in the view's lower corners on desktop. The Gunslinger's revolvers and the Vanguard's sword have their own.")]
    public Transform[] classMainGear;
    public Transform[] classOffGear;
    [Tooltip("The Tinkerer's bots, made by Edenward > Build proving ground: the first two are the passive drones that always fly with a Tinkerer, the rest the summoned bots.")]
    public Transform[] tinkerBots;

    [Header("Desktop keys. The mouse buttons are the two arms' weapon attacks")]
    [Tooltip("The hotbar. Keys 1 to 4 are the main arm's four places and keys 5 to 8 the off arm's.")]
    public KeyCode hotbarKey1 = KeyCode.Alpha1;
    public KeyCode hotbarKey2 = KeyCode.Alpha2;
    public KeyCode hotbarKey3 = KeyCode.Alpha3;
    public KeyCode hotbarKey4 = KeyCode.Alpha4;
    public KeyCode hotbarKey5 = KeyCode.Alpha5;
    public KeyCode hotbarKey6 = KeyCode.Alpha6;
    public KeyCode hotbarKey7 = KeyCode.Alpha7;
    public KeyCode hotbarKey8 = KeyCode.Alpha8;
    public KeyCode mobilityKey = KeyCode.LeftShift;
    public KeyCode signatureKey = KeyCode.R;

    [Header("VR")]
    [Tooltip("Which hand is the main arm when a player first arrives: the right one. A player changes it at the Main arm switch, which remembers their choice, so treat this as the default and leave it ticked.")]
    public bool rightHanded = true;
    [Tooltip("Degrees added to a hand's rotation to get where its pistol points. Tune it until a shot's telegraph runs where the hand points.")]
    public Vector3 aimTilt = new Vector3(0f, 0f, 0f);
    [Tooltip("How far a hand has to move from where its grip closed, in metres, before its wheel picks a place.")]
    public float wheelDeadZone = 0.06f;

    [Header("Placeholder weapons")]
    [Tooltip("The two pistols: the main arm's, then the off arm's. They follow the hands in VR and sit at the lower corners of the view on desktop. Each points along +Z from its grip.")]
    public Transform[] guns;
    [Tooltip("The flash at each pistol's muzzle. It shows for an instant when the pistol fires.")]
    public Transform[] flashes;
    [Tooltip("Each revolver's cylinder. It turns one chamber, about its +Z, each time the revolver fires.")]
    public Transform[] drums;
    [Tooltip("Desktop: where the main pistol sits on the screen. X and Y are shares of half the view's height (1.42 right and 0.9 down puts it in the lower corner, clear of the bars); Z is metres ahead of the camera. The off pistol mirrors it.")]
    public Vector3 desktopGunPlace = new Vector3(1.42f, -0.9f, 0.45f);
    [Tooltip("VR: where a pistol's grip sits, in metres from the hand's tracked point, in the hand's own directions. Tune it until the grip sits in the palm.")]
    public Vector3 vrGunOffset = new Vector3(0f, 0f, 0f);

    [Header("Ground")]
    [Tooltip("The layers that count as ground when a shape is placed and when a dash lands. 2049 is Default and Environment.")]
    public int groundLayers = 2049;

    private const int Arms = 2;                // 0 the main arm, 1 the off arm
    private const int WheelSize = 4;           // places on one arm's wheel: eight abilities in all, besides the weapon attacks, mobility and signature
    private const int BtnHotbar = 2;           // buttons 0 and 1 are the two triggers; 2 to 9 are the hotbar keys (10 and 11 are spare)
    private const int BtnMobility = 12;
    private const int BtnSignature = 13;
    private const int Buttons = 14;
    private const int MaxCasts = 8;

    private VRCPlayerApi me;
    private bool inVR;
    private bool ready;
    private float now;

    // ---- the ability table ----
    private int abilities;
    private string[] abName;
    private int[] abShape;
    private float[] abA;
    private float[] abB;
    private float[] abRange;
    private float[] abCast;
    private float[] abHold;
    private float[] abRepeat;
    private float[] abCooldown;
    private float[] abCost;
    private float[] abGain;
    private float[] abGainFull;
    private float[] abPower;
    private float[] abPowerFull;
    private int[] abPulses;
    private float[] abPulseGap;
    private float[] abLinger;
    private float[] abExtra;
    private float[] abExtraSeconds;
    private int[] abHits;
    private int[] abFlags;
    private int[] abNeed;                  // the level each ability is granted at
    private int[] abTierKind;                 // what tiers 1 and 3 raise: EwAbilityTable's TIER_ constants
    private const int GroupAssault = 1;       // the ability table's groups
    private const int GroupSupport = 2;

    // ---- the player ----
    private float health;
    private float charge;
    private float gearPowerBase = -1f;          // Power from gear, before a Trail ration
    private float powerBoost = 1f;              // a Trail ration's share more Power
    private float dashCharges;
    private bool overdrive;
    private bool mending;
    // the Vanguard's own states
    private int[] allWheels;                  // every class's eight places, class by class; wheels is the class in play's copy
    private float[] resourceMax;
    private float[] resourceDrift;
    private bool[] driftInCombat;
    private float guardUntil = -10f;          // a guard ability such as Phase Shift: its cut, and which ability, for its tiers
    private float guardCut;
    private int guardAb;
    private int stanceAb;                     // the tank stance in use, of whichever class
    private float hasteUntil = -10f;          // party haste, and Burned Out after it
    private float burnedOutUntil = -10f;

    // ---- shields, cover, last stands, damage and healing over time, party marks (code drop 44) ----
    private float barrier;                    // what the barrier still absorbs
    private float barrierUntil = -10f;
    private int barrierAb;                    // the ability that gave it, for the Effects page
    private float floorUntil = -10f;          // a last stand: health cannot fall below 1
    private const int MaxFields = 6;          // cover fields: allies inside take less damage
    private Vector3[] fieldAt;
    private float[] fieldRadius;
    private float[] fieldCut;
    private float[] fieldUntil;
    private bool[] fieldOwn;                  // only the local player made it, and only for themselves
    private int[] fieldAb;
    private const int MaxDots = 12;           // damage over time on foes
    private EwDummy[] dotTarget;
    private int[] dotAb;
    private float[] dotSize;
    private float[] dotNext;
    private int[] dotLeft;
    private const int MaxHots = 12;           // healing over time on allies: a friendly dummy, another player or the caster
    private EwDummy[] hotDummy;
    private EwPlayerState[] hotOther;
    private bool[] hotSelf;
    private int[] hotAb;
    private float[] hotSize;
    private float[] hotNext;
    private int[] hotLeft;
    private bool ticking;                     // a tick over time is landing: it applies nothing new
    private bool stealthed;                   // the Shade, crouched or veiled
    private float crouchSince = -1f;
    private float vanishReadyAt = -10f;
    private float surgeUntil = -10f;          // a later class's signature
    private float overheatUntil = -10f;       // the Tinkerer at the top of Heat
    private bool overheated;
    private int pendingClass = -1;            // a class to change to once everything is set up
    private bool stance;                      // Hold the Line
    private float braceUntil = -10f;
    private float redlineUntil = -10f;
    private float ripcordUntil = -10f;
    // the passive grid (EwGridData): each node's ranks, and what the stat nodes add up to
    private int[] ampRanks;                   // both classes' grids: the Gunslinger's 45 nodes, then the Vanguard's
    private int[] amp;                        // the class in play's
    private float gridDamagePercent;
    private float gridHealingPercent;
    private float gridHealthPercent;
    private float gridDamage = 1f;            // Assault Power
    private float gridHealing = 1f;           // Support Power: healing, damage cuts and support abilities' damage
    private float gridCrit;                   // added to Precision, in percent
    private float gridSeverity;               // added to a critical hit's bonus
    private float gridDeflect;                // chance in percent that an enemy hit misses
    private float gridTaken = 1f;             // Toughness
    private float gridCooldown = 1f;
    private float gridDash = 1f;              // how fast dash charges return
    private float gridRegen = 1f;
    private float gridLifesteal;              // share of damage dealt that heals
    private float gridFlow;                   // added to Flow, in percent
    private float gridPierce;                 // share of a foe's Armor ignored
    private float gridOpportunist;            // more damage to Exposed foes
    private float gridExposure;               // share of EXPOSED_SECONDS added to a broken foe
    // the AMPs' timers
    private float assaultBoostUntil = -10f;   // Battle Trance, after a support ability
    private float supportBoostUntil = -10f;   // Battle Trance, after an assault ability
    private float openingUntil = -10f;
    private float hitRunUntil = -10f;
    private float guardianUntil = -10f;
    private int guardianStacks;
    private float steadfastAt = -10f;
    private float lastHitTakenAt = -100f;
    private float critMassAt = -10f;
    private bool unyieldingUsed;
    private float baseHealth;
    // from the gear: Guard, the shield and when the last dash was (for a house trait)
    private float gearGuard;               // percent of a hit that Guard removes, after Armor
    private int shieldKind;                // 0 none, 1 Energy, 2 Segmented
    private float shieldMax;
    private float shield;
    private int shieldSegments;
    private int shieldAugments = 255;      // EwItem's packing: 255 is none
    private float lastDashAt = -100f;
    private float headDps;                 // the meter's headline: this fight's, or the last one's
    private float headHps;
    private bool sureCrit;                 // Dead Centre: the shot being resolved always crits
    // a smooth dash under way
    private float dashUntil;
    private Vector3 dashVelocity;
    private bool dashFromDanger;
    private Vector3 dashAim;               // a set way for the next Quickstep, from a flick of the stick
    private bool dashAimSet;
    // VR: the movement stick, for a Quickstep by two flicks the same way
    private float stickX;
    private float stickY;
    private bool stickOut;                 // pushed past STICK_FLICK since it last came back to the middle
    private float flickAt = -10f;
    private Vector2 flickWay;
    private bool downed;
    private float downedUntil;
    private int raidHold = -1;             // downed in a raid encounter: its pack. Nobody in it is reprinted until it is over
    private Vector3 fellAt;                // where they fell, in case the game's own Respawn carries them off meanwhile
    private Quaternion fellFacing;
    private EwEnemies raidNet;             // the manager that encounter belongs to
    private float raidHeldAt;              // when the hold began: it gives way after RAID_HOLD_MAX, so a fight that never ends cannot strand anyone
    // every player's synced state, the local player's among them
    private EwPlayerState[] roster;
    private int rosterCount;
    private EwPlayerState myState;
    private float lastCombat = -100f;
    private float walkSpeed;
    private float runSpeed;
    private float strafeSpeed;
    private bool speedsSet;
    private bool slowed;
    private bool sprinting;
    private float sprintBar = 1f;     // 0 to 1; it drains only in combat
    private bool sprintSpent;         // in combat the bar ran dry: no sprint until it fills to SPRINT_RESUME
    private float forwardFor;         // seconds of moving forward without a break
    private float offForwardFor;      // seconds since the player stopped moving forward, so a glance away does not end a sprint
    private Vector3 lastFeet;         // where the player stood last frame, to measure movement from
    private bool haveLastFeet;
    private Vector3 moving;           // the player's ground speed and heading, smoothed, in metres a second

    // ---- input ----
    private bool[] held;              // per button
    private float[] readyAt;          // per ability: when its cooldown ends
    private float[] nextShot;         // per arm: the arm's weapon attack waits until this time after it used an ability
    private float[] kick;             // per arm: 1 as its pistol fires, falling to 0
    private float[] drumTurn;         // per arm: how far the revolver's cylinder should have turned, in degrees
    private float[] drumShown;        // per arm: how far it has turned
    private float lastShotAt = -100f; // when the weapon attack last fired, from either arm, on the shared beat
    private int lastShotArm = 1;      // which arm fired it
    private int[] armed;              // per arm: the ability picked from its wheel, 0 for none
    private int[] armPreview;         // per arm: the telegraph that shows the picked ability along the aim, -1 for none
    private bool[] grip;              // per arm
    private float[] gripAt;
    private bool[] wheelOpen;
    private Vector3[] wheelStart;     // where the hand was when the grip closed
    private int[] wheelPick;          // the place the hand is over, -1 for none
    private float signatureAt = -10f;

    // ---- a held shot ----
    private bool holding;
    private int holdButton;           // the button that is charging it
    private int holdArm;              // the arm it charges on: that arm's weapon attack waits
    private int holdAbility;
    private float holdStart;
    private int holdTelegraph = -1;
    private bool holdHeals;

    // ---- casts in flight ----
    private bool[] castUsed;
    private int[] castAbility;
    private int[] castTelegraph;
    private float[] castLandAt;
    private int[] castPulsesLeft;
    private bool[] castLanded;
    private bool[] castFollows;
    private bool[] castHeals;
    private int[] castHand;
    private float[] castSide;                  // which way its floating numbers drift
    private float armSide = 1f;                // the side of the arm that is starting a cast
    private float hitSide = 1f;                // the side of the hit being resolved
    private float resolveScale = 1f;           // a share of the usual hit, for an echo or a tier's last pulse
    private bool resolveEcho;                  // an echo builds no Charge
    private float[] castHeld;                  // per cast: how far its shot was held, 0 to 1
    private float[] castScale;                 // per cast: a share of the usual hit
    private int[] abGroup;
    private const float HudDistance = 0.8f;    // desktop: how far ahead of the camera the display is held
    private float viewTan = 0.577f;            // desktop: the tangent of half the camera's field of view
    private float viewAspect = 1.778f;         // desktop: the screen's width over its height
    private Vector3[] castOrigin;
    private float[] castYaw;
    private bool[] castMarked;                // a Tinkerer's bot that follows the marked foe
    private bool[] castSummon;                // a Tinkerer's summoned bot: each pulse lands at the mark or the nearest foe
    private bool echoHeals;                   // the next echo heals, and lands this many times
    private int echoPulses = 1;
    private int hasteAb;                      // the party haste last used, for the Effects page
    private float hudEffectsAt;               // when the display's buffs and debuffs are next filled
    private string[] hudFxNames;
    private string[] hudFxWords;
    private float[] hudFxLeft;
    private bool[] hudFxBad;
    private int[] hudFxSource;
    private int dodgeStreak;                  // the Shade: hits taken in its stance since it last dodged one
    private bool sureHit;                     // the hit being taken cannot be dodged or deflected
    private int comboStep;                    // desktop: the Shade's five-hit claw combo, and when its last hit landed
    private float comboAt = -10f;
    private float[] castSize;                 // how much a cast's line was amplified: its length, then its width, cast by cast
    private float resolveA = 1f;              // the landing cast's amplification, for Resolve
    private float resolveB = 1f;
    private float echoA = 1f;                 // the next echo's amplification
    private float echoB = 1f;
    private int amplifyLeft;                  // the Weaver's Amplify: lines still to be made bigger, and until when
    private float amplifyUntil = -10f;
    // the Shade's crouch, set on the Settings page
    private bool crouchOn = true;
    private float crouchShare = 0.7f;
    // the Tinkerer's off hand marks a foe for the bots
    private EwDummy markTarget;
    private float markUntil = -10f;
    private float lastMarkShotAt = -10f;
    private float reticleSpreadShown = 1f;
    // a stream, such as the Mender's Mending Emission: held, it lands again and again
    private int channelAb;
    private int channelButton = -1;
    private int channelHand;
    private float channelSide = 1f;
    private float channelUntil;
    private float channelNextTick;
    private int channelTelegraph = -1;
    private int[] emitTelegraph;              // the Mender's emitters: the cone each holds while its trigger is held

    // ---- the combat meter ----
    private bool inFight;
    private float fightStart;
    private float fightDamage;
    private float fightHealing;
    private float fightTaken;
    private float fightBlocked;
    private float[] damageBy;         // per ability
    private float[] healingBy;
    private string lastFight = "";

    // ---- the display ----
    private string note = "";
    private float noteUntil;
    private float hudAt;
    private float hudYaw;

    private void Start()
    {
        me = Networking.LocalPlayer;
        if (!Utilities.IsValid(me))
        {
            Debug.LogError("[EwCombat] There is no local player.");
            return;
        }
        if (telegraphs == null)
        {
            Debug.LogError("[EwCombat] Telegraphs is not set. Build the proving ground again from the Edenward menu.");
            return;
        }
        abilities = EwAbilityTable.COUNT;
        abName = EwAbilityTable.Name();
        abShape = EwAbilityTable.Shape();
        abA = EwAbilityTable.A();
        abB = EwAbilityTable.B();
        abRange = EwAbilityTable.Range();
        abCast = EwAbilityTable.Cast();
        abHold = EwAbilityTable.Hold();
        abRepeat = EwAbilityTable.Repeat();
        abCooldown = EwAbilityTable.Cooldown();
        abCost = EwAbilityTable.Cost();
        abGain = EwAbilityTable.Gain();
        abGainFull = EwAbilityTable.GainFull();
        abPower = EwAbilityTable.Power();
        abGroup = EwAbilityTable.Group();
        if (tiers == null || tiers.Length != EwAbilityTable.COUNT) tiers = new int[EwAbilityTable.COUNT];
        abPowerFull = EwAbilityTable.PowerFull();
        abPulses = EwAbilityTable.Pulses();
        abPulseGap = EwAbilityTable.PulseGap();
        abLinger = EwAbilityTable.Linger();
        abExtra = EwAbilityTable.Extra();
        abExtraSeconds = EwAbilityTable.ExtraSeconds();
        abHits = EwAbilityTable.Hits();
        abFlags = EwAbilityTable.Flags();
        abNeed = EwAbilityTable.Level();
        abTierKind = EwAbilityTable.TierKind();

        if (weaponAttack == null || weaponAttack.Length != Arms)
        {
            // the Gunslinger: a pistol in each hand
            weaponAttack = new int[Arms];
            weaponAttack[0] = EwAbilityTable.QUICK_DRAW;
            weaponAttack[1] = EwAbilityTable.QUICK_DRAW;
        }
        if (wheels == null || wheels.Length != Arms * WheelSize)
        {
            // The proving ground fills both wheels, whatever the level each ability unlocks at,
            // so that all eight places can be tried. The main arm has the damage, the off arm
            // the heavy shot, the interrupt and the heals.
            wheels = new int[Arms * WheelSize];
            wheels[0] = EwAbilityTable.SCATTER_SHOT;
            wheels[1] = EwAbilityTable.BARRAGE;
            wheels[2] = EwAbilityTable.FAN_FIRE;
            wheels[3] = EwAbilityTable.DEADEYE;
            wheels[4] = EwAbilityTable.LINE_SHOT;
            wheels[5] = EwAbilityTable.JOLT_ROUND;
            wheels[6] = EwAbilityTable.MENDING_ROUNDS;
            wheels[7] = EwAbilityTable.FIELD_DRESSING;
        }
        for (int w = 0; w < wheels.Length; w++)
        {
            if (wheels[w] < 0 || wheels[w] >= abilities) wheels[w] = 0;
        }
        ClassArrays();
        for (int w = 0; w < Arms * WheelSize; w++) allWheels[w] = wheels[w];        // the Gunslinger's, as built
        if (playerClass != 0)
        {
            // built as another class: start as the Gunslinger, and the class change below does the rest
            pendingClass = playerClass;
            playerClass = 0;
        }
        for (int w = 0; w < Arms; w++)
        {
            if (weaponAttack[w] < 0 || weaponAttack[w] >= abilities) weaponAttack[w] = 0;
        }
        if (mobility < 0 || mobility >= abilities) mobility = 0;
        if (signature < 0 || signature >= abilities) signature = 0;
        if (slotsPerArm < 1) slotsPerArm = 1;
        if (slotsPerArm > WheelSize) slotsPerArm = WheelSize;

        held = new bool[Buttons];
        nextShot = new float[Arms];
        kick = new float[Arms];
        drumTurn = new float[Arms];
        drumShown = new float[Arms];
        armed = new int[Arms];
        armPreview = new int[Arms];
        armPreview[0] = -1;
        armPreview[1] = -1;
        grip = new bool[Arms];
        gripAt = new float[Arms];
        gripAt[0] = -10f;
        gripAt[1] = -10f;
        wheelOpen = new bool[Arms];
        wheelStart = new Vector3[Arms];
        wheelPick = new int[Arms];
        wheelPick[0] = -1;
        wheelPick[1] = -1;
        readyAt = new float[abilities];
        damageBy = new float[abilities];
        healingBy = new float[abilities];
        castUsed = new bool[MaxCasts];
        castAbility = new int[MaxCasts];
        castTelegraph = new int[MaxCasts];
        castLandAt = new float[MaxCasts];
        castPulsesLeft = new int[MaxCasts];
        castLanded = new bool[MaxCasts];
        castFollows = new bool[MaxCasts];
        castHeals = new bool[MaxCasts];
        castHand = new int[MaxCasts];
        castSide = new float[MaxCasts];
        castHeld = new float[MaxCasts];
        castScale = new float[MaxCasts];
        castOrigin = new Vector3[MaxCasts];
        castYaw = new float[MaxCasts];
        castMarked = new bool[MaxCasts];
        castSummon = new bool[MaxCasts];
        castSize = new float[MaxCasts * 2];
        fieldAt = new Vector3[MaxFields];
        fieldRadius = new float[MaxFields];
        fieldCut = new float[MaxFields];
        fieldUntil = new float[MaxFields];
        fieldOwn = new bool[MaxFields];
        fieldAb = new int[MaxFields];
        for (int i = 0; i < MaxFields; i++) fieldUntil[i] = -10f;
        dotTarget = new EwDummy[MaxDots];
        dotAb = new int[MaxDots];
        dotSize = new float[MaxDots];
        dotNext = new float[MaxDots];
        dotLeft = new int[MaxDots];
        hotDummy = new EwDummy[MaxHots];
        hotOther = new EwPlayerState[MaxHots];
        hotSelf = new bool[MaxHots];
        hotAb = new int[MaxHots];
        hotSize = new float[MaxHots];
        hotNext = new float[MaxHots];
        hotLeft = new int[MaxHots];
        emitTelegraph = new int[Arms];
        emitTelegraph[0] = -1;
        emitTelegraph[1] = -1;

        inVR = me.IsUserInVR();
        GridArrays();
        if (baseHealth <= 0f) baseHealth = maxHealth;
        health = maxHealth;
        dashCharges = EwTuning.DASH_CHARGES;
        if (hud != null && inVR) hud.localScale = hud.localScale * 0.55f;
        if (ui != null) ui._SetVR(inVR);
        if (ui != null) ui._PartyOnDisplay(!inVR || vrLayout == 2);
        ready = true;
        if (pendingClass > 0)
        {
            int start = pendingClass;
            pendingClass = -1;
            _SetClass(start);
        }
        // the world sets the player's speeds as it loads, so read and raise them a moment later
        SendCustomEventDelayedSeconds("_ReadSpeeds", 1.5f);
        Debug.Log("[EwCombat] Ready. " + (inVR ? "VR" : "Desktop") + ", " + (dummies == null ? 0 : dummies.Length).ToString()
            + " dummies, one shot is " + EwCombatMath.HitSize(weaponDamage, power, 1f).ToString("0.0") + " damage.");
    }

    /// <summary>
    /// Reads the speeds the world gave the player and raises them by the game's own factor.
    /// VRChat's own speeds are 2 m a second walking and 4 running, so a factor of 1.75 gives 3.5
    /// and 7; sideways is a share of the run, 5.6. Every later change, such as Line Shot's slow,
    /// starts from these. Gravity is heavier than the world's and the jump is set in metres, so a
    /// jump of 1.6 m still lands in about a second (the movement pivot of 27 November 2026).
    /// </summary>
    public void _ReadSpeeds()
    {
        if (!Utilities.IsValid(me) || slowed || speedsSet) return;
        speedsSet = true;
        walkSpeed = me.GetWalkSpeed() * EwTuning.MOVE_SPEED;
        runSpeed = me.GetRunSpeed() * EwTuning.MOVE_SPEED;
        strafeSpeed = runSpeed * EwTuning.STRAFE_SPEED;
        ApplySpeeds();
        me.SetGravityStrength(EwTuning.GRAVITY);
        // a jump rises to v squared over 2g, so the speed it leaves the ground with is the root of 2gh
        float jump = Mathf.Sqrt(2f * 9.81f * EwTuning.GRAVITY * EwTuning.JUMP_METRES);
        me.SetJumpImpulse(jump);
        if (motion != null) motion._Speeds(runSpeed, runSpeed * EwTuning.SPRINT_SPEED, jump, 9.81f * EwTuning.GRAVITY);
        Debug.Log("[EwCombat] Movement speed: walk " + walkSpeed.ToString("0.0") + ", run " + runSpeed.ToString("0.0")
            + ", sideways " + strafeSpeed.ToString("0.0") + " m a second. Jump impulse " + me.GetJumpImpulse().ToString("0.0") + ".");
    }

    // =====================================================================================
    // the frame loop
    // =====================================================================================
    private void Update()
    {
        if (!ready) return;
        now = Time.time;
        float dt = Time.deltaTime;

        if (!inVR) ReadDesktop();
        TickPlayer(dt);
        if (motion != null) motion._Tick(dt);
        TickHeld();
        TickEmitters();
        TickChannel();
        TickCasts();
        TickAuras();
        TickDummies();
        if (enemies != null) enemies._Tick(dt);
        if (raids != null)
        {
            for (int r = 0; r < raids.Length; r++)
            {
                if (raids[r] != null) raids[r]._Tick(dt);
            }
        }
        TickRoster();
        TickWheels();
        telegraphs._Tick();
        if (fx != null) fx._Tick();
        if (ui != null) ui._Tick();
        if (ui != null && Time.time >= hudEffectsAt)
        {
            // the display's buffs, debuffs and experience bar, four times a second
            hudEffectsAt = Time.time + 0.25f;
            if (hudFxNames == null)
            {
                hudFxNames = new string[12];
                hudFxWords = new string[12];
                hudFxLeft = new float[12];
                hudFxBad = new bool[12];
                hudFxSource = new int[12];
            }
            int shown = _Effects(hudFxNames, hudFxWords, hudFxLeft, hudFxBad, hudFxSource);
            ui._Effects(shown, hudFxNames, hudFxLeft, hudFxBad);
            // the threat bar under the meter, and the meter's headline
            // whichever manager holds the enemy the player is nearest to pulling
            EwEnemies near = enemies;
            if (enemies != null) enemies._ThreatLook();
            if (raids != null)
            {
                for (int r = 0; r < raids.Length; r++)
                {
                    if (raids[r] == null) continue;
                    raids[r]._ThreatLook();
                    if (near == null || raids[r]._ThreatShare() > near._ThreatShare()) near = raids[r];
                }
            }
            if (near != null) ui._Threat(near._ThreatShare(), near._ThreatAggro(), near._ThreatName());
            if (inFight && now - fightStart > 0.5f)
            {
                headDps = fightDamage / (now - fightStart);
                headHps = fightHealing / (now - fightStart);
            }
            ui._MeterHead(headDps, headHps, inFight);
            FeedScreen();
            ui._Experience(xpShare, level);
        }
        TickMeter();
        if (now >= hudAt)
        {
            hudAt = now + 0.1f;
            ShowHud();
        }
    }

    // =====================================================================================
    // input
    // =====================================================================================
    private void ReadDesktop()
    {
        // holding a pickup, such as the chain-greatsword, the mouse buttons are the pickup's
        bool handsFull = HoldsPickup(true) || HoldsPickup(false);
        // the Vanguard reads its own mouse buttons; the number keys, Shift and R are the same for every class
        bool gun = playerClass != 1;
        Button(0, gun && !_HandsBusy() && !handsFull && Input.GetMouseButton(0));
        Button(1, gun && !_HandsBusy() && !handsFull && Input.GetMouseButton(1));
        Button(BtnHotbar, Input.GetKey(hotbarKey1));
        Button(BtnHotbar + 1, Input.GetKey(hotbarKey2));
        Button(BtnHotbar + 2, Input.GetKey(hotbarKey3));
        Button(BtnHotbar + 3, Input.GetKey(hotbarKey4));
        Button(BtnHotbar + 4, Input.GetKey(hotbarKey5));
        Button(BtnHotbar + 5, Input.GetKey(hotbarKey6));
        Button(BtnHotbar + 6, Input.GetKey(hotbarKey7));
        Button(BtnHotbar + 7, Input.GetKey(hotbarKey8));
        Button(BtnMobility, Input.GetKey(mobilityKey));
        Button(BtnSignature, Input.GetKey(signatureKey));
    }

    private void Button(int button, bool down)
    {
        // at the title nothing answers; with empty hands only the class's movement ability does
        if (down && (locked || (unarmed && button != BtnMobility))) down = false;
        if (down == held[button]) return;
        if (down) Press(button); else Release(button);
    }

    /// <summary>Whether the main arm is the right arm.</summary>
    /// <summary>VR: where the display sits, 0 body and hands or 2 head display. The party frames go where the layout puts them.</summary>
    public void _SetVRLayout(int layout)
    {
        vrLayout = layout == 2 ? 2 : 0;
        if (ui != null) ui._PartyOnDisplay(!inVR || vrLayout == 2);
    }

    public int _VRLayout()
    {
        return vrLayout;
    }

    /// <summary>Where an arm aims from and which way, for edit mode's pointer in VR.</summary>
    public Vector3 _AimFromArm(int arm)
    {
        return AimFrom(HandOfArm(arm));
    }

    public Vector3 _AimWayArm(int arm)
    {
        return AimRotation(HandOfArm(arm)) * Vector3.forward;
    }

    /// <summary>Whether an arm's grip is held: 0 the main arm, 1 the off arm.</summary>
    public bool _Gripping(int arm)
    {
        return grip != null && arm >= 0 && arm < grip.Length && grip[arm];
    }

    // =====================================================================================
    // the class in play, and what the Vanguard asks of the combat manager
    // =====================================================================================

    /// <summary>
    /// Changes the class in play: 0 Gunslinger, 1 Vanguard. The resource starts empty, anything
    /// picked or held is let go, and the weapons change.
    /// </summary>
    public void _SetClass(int c)
    {
        int next = c >= 0 && c < EwClassData.Count ? c : 0;
        if (next == playerClass || !ready) return;
        ClassArrays();
        CancelHold();
        CloseWheel(0, false);
        CloseWheel(1, false);
        Disarm(0);
        Disarm(1);
        if (overdrive) EndOverdrive();
        mending = false;
        stance = false;
        braceUntil = -10f;
        guardUntil = -10f;
        if (now < redlineUntil) EndRedline();
        if (now < surgeUntil) EndSurge();
        ripcordUntil = -10f;
        stealthed = false;
        overheated = false;
        held[0] = false;
        held[1] = false;
        // the class in play's wheels go back to their store, and the next class's come out
        for (int w = 0; w < Arms * WheelSize; w++) allWheels[playerClass * Arms * WheelSize + w] = wheels[w];
        playerClass = next;
        for (int w = 0; w < Arms * WheelSize; w++) wheels[w] = allWheels[next * Arms * WheelSize + w];
        // the action set: weapon attacks, mobility and signature all belong to the class
        int[] weapons = EwClassData.WeaponAttacks();
        weaponAttack[0] = weapons[next * 2];
        weaponAttack[1] = weapons[next * 2 + 1];
        mobility = EwClassData.Mobility()[next];
        signature = EwClassData.Signature()[next];
        charge = EwClassData.StartFull()[next] ? resourceMax[next] : 0f;
        if (vanguard != null) vanguard._Equip(next == EwClassData.VANGUARD && !locked && !unarmed);
        ApplyGrid();                                       // each class has its own grid
        float[] colours = EwClassData.ResourceColour();
        Color barColour = new Color(colours[next * 3], colours[next * 3 + 1], colours[next * 3 + 2], 1f);
        if (ui != null) ui._Resource(EwClassData.ResourceName()[next], barColour);
        string[] names = EwClassData.Name();
        Say(names[next].Substring(0, 1) + names[next].Substring(1).ToLower() + ": " + EwClassData.Weapon()[next].ToLower()
            + ". Jump in the air: " + EwClassData.JumpName()[next]);
        if (motion != null) motion._Cut();
    }

    // ---- for EwMotion ----

    /// <summary>Whether sprint is on now.</summary>
    public bool _Sprinting()
    {
        return sprinting;
    }

    /// <summary>Whether a smooth dash or a smooth movement ability is carrying the player.</summary>
    public bool _Dashing()
    {
        return dashUntil > 0f;
    }

    /// <summary>The Settings page's crouch detection as a share of standing eye height, or 0 when it is off.</summary>
    public float _CrouchShare()
    {
        return crouchOn ? crouchShare : 0f;
    }

    /// <summary>A class jump that costs a dash charge (CLASS_JUMP_COST above 0): true when there was one to spend.</summary>
    public bool _SpendDash(float cost)
    {
        if (cost <= 0f) return true;
        if (dashCharges < cost)
        {
            Say("No dash charge for a jump");
            return false;
        }
        dashCharges -= cost;
        return true;
    }

    /// <summary>A class jump, a slide or a heavy landing, for the other players to see and hear.</summary>
    public void _SendTravel(int move, bool on, Vector3 at, Vector3 to, float seconds)
    {
        if (myState != null) myState._FxTravel(move, on, at, to, seconds);
    }

    /// <summary>The class in play, by the save's numbers: 0 Gunslinger to 5 Tinkerer.</summary>
    public int _Class()
    {
        return playerClass;
    }

    /// <summary>Every class's stores, made once: their wheels, as the proving ground fills them, and their resources.</summary>
    private void ClassArrays()
    {
        if (resourceMax == null)
        {
            resourceMax = EwClassData.ResourceMax();
            resourceDrift = EwClassData.ResourceDrift();
            driftInCombat = EwClassData.DriftInCombat();
        }
        if (allWheels != null && allWheels.Length == EwClassData.Count * Arms * WheelSize) return;
        allWheels = EwClassData.Wheels();
    }

    /// <summary>The top of the class in play's resource.</summary>
    private float ResourceTop()
    {
        if (resourceMax == null || playerClass < 0 || playerClass >= resourceMax.Length) return EwTuning.CHARGE_MAX;
        return resourceMax[playerClass];
    }

    public Vector3 _Feet()
    {
        return Feet();
    }

    // =====================================================================================
    // gear: what the inventory tells the combat manager, and what it asks
    // =====================================================================================

    public bool _IsReady()
    {
        return ready;
    }

    /// <summary>
    /// The worn gear's totals, with the house traits that are running. The three percentages are
    /// already percentages, not points. Health keeps its share when the total changes.
    /// </summary>
    public void _Gear(float weapon, float gearPower, float precisionPercent, float tempoPercent, float flowPercent, float guardPercent, float fullHealth, float gearArmor)
    {
        weaponDamage = weapon;
        gearPowerBase = gearPower;
        power = gearPower * powerBoost;
        precision = precisionPercent;
        tempo = tempoPercent;
        flow = flowPercent;
        gearGuard = guardPercent;
        armor = gearArmor;
        if (fullHealth < 1f) fullHealth = 1f;
        if (Mathf.Abs(fullHealth - baseHealth) < 0.01f) return;
        baseHealth = fullHealth;
        if (ready) ApplyGrid();
        else maxHealth = fullHealth;
    }

    /// <summary>
    /// The worn shield: 0 none, 1 Energy, 2 Segmented, with what it holds, its segments and its
    /// augments as EwItem packs them. A newly equipped shield starts empty.
    /// </summary>
    public void _ShieldGear(int kind, float capacity, int segments, int augments, bool empty)
    {
        shieldKind = capacity > 0f ? kind : 0;
        shieldMax = capacity > 0f ? capacity : 0f;
        shieldSegments = segments < 1 ? 1 : segments;
        shieldAugments = augments;
        if (empty) shield = 0f;
        if (shield > shieldMax) shield = shieldMax;
    }

    public float _Shield()
    {
        return shield;
    }

    public float _ShieldMax()
    {
        return shieldMax;
    }

    /// <summary>A kill gives some shield back: a share of an Energy shield, or whole segments of a Segmented one.</summary>
    public void _ShieldRestore(float share, int segments)
    {
        if (shieldKind == 0 || shieldMax <= 0f || downed) return;
        float add = shieldMax * share;
        if (shieldKind == 2) add = shieldMax / shieldSegments * segments;
        shield = Mathf.Min(shieldMax, shield + add);
    }

    public float _HealthShare()
    {
        return maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
    }

    /// <summary>Seconds the fight has run, or 0 out of one.</summary>
    public float _FightSeconds()
    {
        return inFight ? now - fightStart : 0f;
    }

    public float _SinceDash()
    {
        return now - lastDashAt;
    }

    /// <summary>
    /// What is left of a hit for health once the shield has had it. An Energy shield takes the hit
    /// whole and lets the rest through. A Segmented shield takes a quarter less, loses one segment
    /// at most, and the rest of the hit is lost.
    /// </summary>
    private float ShieldTakes(float dealt)
    {
        if (shieldKind == 0 || shield <= 0f || dealt <= 0f) return dealt;
        if (shieldKind == 2)
        {
            float cut = dealt * (1f - EwTuning.SEGMENT_CUT);
            float segment = shieldMax / shieldSegments;
            float top = shield - Mathf.Floor((shield - 0.001f) / segment) * segment;      // what the top segment still holds
            shield -= Mathf.Min(cut, top);
            if (shield < 0.01f) shield = 0f;
            return 0f;
        }
        float over = dealt - shield;
        shield = over > 0f ? 0f : shield - dealt;
        return over > 0f ? over : 0f;
    }

    /// <summary>An Energy shield refills fast once nothing has hit for a while; a Segmented one refills slowly all the time.</summary>
    private void ShieldTick(float dt)
    {
        if (shieldKind == 0 || shieldMax <= 0f || downed || shield >= shieldMax) return;
        bool quick = EwItem.HasAugment(shieldAugments, EwItemTable.AUG_QUICK_START);
        float rate = EwTuning.SHIELD_REFILL;
        if (shieldKind == 2)
        {
            rate = EwTuning.SEGMENT_REFILL * (quick ? 1f + EwTuning.QUICK_START_SEGMENT : 1f);
        }
        else if (now - lastHitTakenAt < EwTuning.SHIELD_DELAY - (quick ? EwTuning.QUICK_START : 0f))
        {
            return;
        }
        if (EwItem.HasAugment(shieldAugments, EwItemTable.AUG_DEEP_CELL)) rate *= 1f - EwTuning.DEEP_CELL;
        shield = Mathf.Min(shieldMax, shield + shieldMax * rate * dt);
    }

    /// <summary>Where the player looks, on the map, in degrees.</summary>
    public float _HeadYaw()
    {
        return AimYaw(0);
    }

    public Quaternion _AimRotArm(int arm)
    {
        return AimRotation(HandOfArm(arm));
    }

    /// <summary>Momentum for the Vanguard, by the same rule as the Gunslinger's Charge.</summary>
    public void _AddResource(float amount)
    {
        AddCharge(amount);
    }

    public void _Say(string words)
    {
        Say(words);
    }

    /// <summary>A word over a point, in the combat text.</summary>
    public void _Word(Vector3 at, string word, bool loud)
    {
        if (ui != null) ui._Word(at, word, loud);
    }

    /// <summary>
    /// A Vanguard swing or shot lands: its telegraph flashes, and it hits each enemy in the shape,
    /// nearest first, up to `most` of them (0 for all). `hits` is in the Vanguard's unit. Returns
    /// how many it hit.
    /// </summary>
    public int _MeleeShape(int ab, int shape, Vector3 at, float yaw, float a, float b, float hits, int most)
    {
        int t = telegraphs != null ? telegraphs._Show(EwTelegraphs.SOURCE_OWN, shape, at, yaw, a, b) : -1;
        // a later bite of the same chainsaw swing lands quietly: no flash, no second effect, nothing sent
        if (t >= 0)
        {
            if (meleeBite) telegraphs._LandQuiet(t);
            else telegraphs._Land(t);
        }
        if (fx != null && ab > 0 && ab < abilities && !meleeBite)
        {
            // a Chop and a Thrust are lines, but the swing's effect is drawn for the ability's own shape
            bool own = shape == abShape[ab];
            int arm = (abFlags[ab] & EwAbilityTable.FLAG_CANNON) != 0 ? 1 : 0;
            fx._Land(me, ab, arm, at, yaw, own ? a : abA[ab], own ? b : abB[ab], false, false, 0f);
            if (myState != null) myState._FxLand(ab, arm, at, yaw, false, false, false);
        }
        if (dummies == null) return 0;
        float size = MeleeSize(hits);
        int reached = 0;
        bool[] done = new bool[dummies.Length];
        int limit = most > 0 ? most : dummies.Length;
        while (reached < limit)
        {
            // the nearest enemy in the shape not hit yet
            int best = -1;
            float bestDistance = 0f;
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (done[i] || d == null || d.away || d.disposition == EwDummy.Friendly) continue;
                Vector3 p = d.transform.position;
                if (!EwGeo.Contains(shape, p, at, yaw, a, b, d.radius)) continue;
                float dx = p.x - at.x;
                float dz = p.z - at.z;
                float distance = dx * dx + dz * dz;
                if (best < 0 || distance < bestDistance)
                {
                    best = i;
                    bestDistance = distance;
                }
            }
            if (best < 0) break;
            done[best] = true;
            hitSide = 1f;
            Strike(dummies[best], ab, size, false);
            reached++;
        }
        return reached;
    }

    /// <summary>The grind: one enemy, struck where the chain is in it. True if it was struck.</summary>
    public bool _StrikeOne(int ab, EwDummy d, float hits)
    {
        if (d == null || d.disposition == EwDummy.Friendly) return false;
        hitSide = 1f;
        Strike(d, ab, MeleeSize(hits), false);
        return true;
    }

    /// <summary>A Vanguard hit's size: hits in its unit, with Power, the grid and nothing of the Gunslinger's tiers.</summary>
    private float MeleeSize(float hits)
    {
        float size = EwCombatMath.HitSize(weaponDamage, power, hits * EwTuning.VANGUARD_HIT) * gridDamage;
        if (stance) size *= EwTuning.STANCE_DEALT;          // Hold the Line
        return size;
    }

    /// <summary>Whether a hand holds a pickup, such as the chain-greatsword. On desktop the pickup is in the right hand.</summary>
    private bool HoldsPickup(bool rightHand)
    {
        if (!Utilities.IsValid(me)) return false;
        return me.GetPickupInHand(rightHand ? VRC_Pickup.PickupHand.Right : VRC_Pickup.PickupHand.Left) != null;
    }

    /// <summary>VR: whether a hand's trigger belongs to the main arm.</summary>
    public bool _IsMainHand(bool rightHand)
    {
        return rightHand == rightHanded;
    }

    public bool _MainArmIsRight()
    {
        return rightHanded;
    }

    public float _Health()
    {
        return health;
    }

    public float _Charge()
    {
        return charge;
    }

    /// <summary>Whether the triggers and the mouse buttons are spoken for: a page is open, the title area holds the player, or their hands are empty.</summary>
    public bool _HandsBusy()
    {
        return uiOpen || locked || unarmed;
    }

    /// <summary>
    /// Code drop 46. The title area locks everything; the starting battlefield leaves a new character's
    /// hands empty until the Rally Camp gives them their weapon. Weapons are put away for both.
    /// </summary>
    public void _SetHands(bool lockAll, bool emptyHands)
    {
        bool was = locked || unarmed;
        locked = lockAll;
        unarmed = emptyHands;
        bool busy = locked || unarmed;
        if (!ready || busy == was) return;
        if (busy)
        {
            CancelHold();
            CloseWheel(0, false);
            CloseWheel(1, false);
            Disarm(0);
            Disarm(1);
            held[0] = false;
            held[1] = false;
        }
        if (vanguard != null) vanguard._Equip(playerClass == EwClassData.VANGUARD && !busy);
    }

    /// <summary>Whether a fight is running. The tablet locks the action set while one is.</summary>
    public bool _InFight()
    {
        return inFight;
    }

    // ---- tiers (design document, section 9, "Tier upgrades") ----

    /// <summary>Sets an ability's tier, 0 to 4.</summary>
    public void _SetTier(int ab, int tier)
    {
        if (tiers == null || ab <= 0 || ab >= tiers.Length) return;
        tiers[ab] = Mathf.Clamp(tier, 0, 4);
    }

    private int TierOf(int ab)
    {
        if (tiers == null || ab <= 0 || ab >= tiers.Length) return 0;
        return tiers[ab];
    }

    /// <summary>
    /// What tiers 1 and 3 do: each raises the ability's main number by 10%. Which number that is
    /// comes from the table's tier column: damage for an attack, healing for a heal, the share of
    /// damage cut for a guard or a stance, the time for a taunt, the cooldown for a utility ability.
    /// 1, 1.1 or 1.2 when the ability's tiers raise that kind of number, else 1.
    /// </summary>
    private float TierScale(int ab, int kind)
    {
        if (ab <= 0 || ab >= abilities || abTierKind[ab] != kind) return 1f;
        int t = TierOf(ab);
        return 1f + (t >= 1 ? 0.1f : 0f) + (t >= 3 ? 0.1f : 0f);
    }

    /// <summary>Tiers 1 and 3 each add 10% to an attack's damage or a heal's healing, and nothing to an ability whose tiers raise another number.</summary>
    private float TierPower(int ab)
    {
        if (ab <= 0 || ab >= abilities) return 1f;
        int kind = abTierKind[ab];
        if (kind == EwAbilityTable.TIER_HEALING) return TierScale(ab, kind);
        return TierScale(ab, EwAbilityTable.TIER_DAMAGE);
    }

    /// <summary>An ability's cooldown after Tempo, and after tiers 1 and 3 when they cut its cooldown, by 10% each.</summary>
    private float CooldownOf(int ab)
    {
        float seconds = EwCombatMath.Cooldown(abCooldown[ab], tempo) * gridCooldown;
        if (Has(EwGridData.SECOND_LINE) && abGroup[ab] == GroupSupport) seconds *= 0.9f;
        if (Has(EwGridData.DISRUPTOR) && (abFlags[ab] & EwAbilityTable.FLAG_INTERRUPT) != 0) seconds *= 0.8f;
        float scale = TierScale(ab, EwAbilityTable.TIER_COOLDOWN);
        if (scale <= 1f) return seconds;
        return seconds * (2f - scale);
    }

    /// <summary>A guard's or a stance's share of damage cut, made 10% stronger by each of tiers 1 and 3. Returns the share that gets through.</summary>
    private float GuardLets(int ab, float cut)
    {
        // a guard or stance is a support ability, so Support Power makes its cut stronger too
        return 1f - Mathf.Min(0.9f, cut * TierScale(ab, EwAbilityTable.TIER_GUARD) * SupportScale());
    }

    /// <summary>
    /// A second landing of an ability, a moment after the first: Line Shot's echo at tier 4 and
    /// Scatter Shot's second cone at tier 4. It shows its own telegraph, lands for a share of the
    /// usual hit and builds no Charge. False when no cast or telegraph is free.
    /// </summary>
    private bool Echo(int ab, Vector3 at, float yaw, float delay, float held, float share, bool follows, int hand, float side)
    {
        int c = -1;
        for (int i = 0; i < MaxCasts; i++)
        {
            if (!castUsed[i])
            {
                c = i;
                break;
            }
        }
        if (c < 0) return false;
        int t = telegraphs._Show(echoHeals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab], at, yaw, abA[ab] * echoA, abB[ab] * echoB);
        if (t < 0) return false;
        int pulses = echoPulses > 1 ? echoPulses : 1;
        float stay = (pulses - 1) * abPulseGap[ab];
        if (pulses > 1 && abLinger[ab] > stay) stay = abLinger[ab];
        telegraphs._Timed(t, delay, stay);
        castUsed[c] = true;
        castAbility[c] = ab;
        castTelegraph[c] = t;
        castLandAt[c] = now + delay;
        castPulsesLeft[c] = pulses;
        castLanded[c] = false;
        castFollows[c] = follows;
        castHeals[c] = echoHeals;
        castHand[c] = hand;
        castSide[c] = side;
        castOrigin[c] = at;
        castYaw[c] = yaw;
        castHeld[c] = held;
        castScale[c] = -share;            // a negative share marks an echo
        castSize[c * 2] = echoA;
        castSize[c * 2 + 1] = echoB;
        castMarked[c] = false;
        castSummon[c] = false;
        return true;
    }

    /// <summary>Puts an ability, or nothing, in one of the class in play's eight places: 0 to 3 on the main arm, 4 to 7 on the off arm.</summary>
    public void _SetPlace(int index, int ab)
    {
        _SetClassPlace(playerClass, index, ab);
    }

    /// <summary>
    /// Puts an ability, or nothing, in one of a class's eight places, whether or not that class is
    /// in play: 0 the Gunslinger to 5 the Tinkerer. The tablet loads every class's saved wheels.
    /// </summary>
    public void _SetClassPlace(int cls, int index, int ab)
    {
        if (cls < 0 || cls >= EwClassData.Count || index < 0 || index >= Arms * WheelSize) return;
        ClassArrays();
        if (ab < 0 || ab >= EwAbilityTable.COUNT) ab = 0;
        allWheels[cls * Arms * WheelSize + index] = ab;
        if (cls != playerClass || wheels == null) return;
        wheels[index] = ab;
        if (!ready) return;
        int arm = index / WheelSize;
        CloseWheel(arm, false);
        Disarm(arm);
    }

    /// <summary>
    /// The player's setting for which arm is the main arm: the right one by default. The main
    /// arm's wheel, trigger and revolver move to that hand and the off arm's to the other.
    /// Anything half done on either arm is dropped first: a shot being charged, an open wheel,
    /// a picked ability. A trigger or grip that is still held has to be pressed again.
    /// </summary>
    public void _SetMainArm(bool right)
    {
        if (right == rightHanded) return;
        if (!ready)
        {
            rightHanded = right;
            return;
        }
        CancelHold();
        for (int arm = 0; arm < Arms; arm++)
        {
            CloseWheel(arm, false);
            Disarm(arm);
            grip[arm] = false;
            held[arm] = false;
        }
        rightHanded = right;
        Say(right ? "Main arm: right" : "Main arm: left");
    }

    /// <summary>VR: each trigger belongs to its arm. It uses the ability picked on that arm, or the weapon attack.</summary>
    public override void InputUse(bool value, UdonInputEventArgs args)
    {
        if (!ready || !inVR) return;
        if (_HandsBusy() && value) return;
        bool right = args.handType == HandType.RIGHT;
        if (HoldsPickup(right) && value) return;          // that hand's trigger belongs to what it holds
        int arm = (right == rightHanded) ? 0 : 1;
        if (playerClass == 1)
        {
            // a picked ability goes first: the main trigger as well as a swing uses it, the off trigger
            // fires it from the cannon; with nothing picked the trigger is the grind or Arc Shot
            if (value && _UsePicked(arm)) return;
            if (vanguard != null) vanguard._Trigger(arm, value);
            return;
        }
        if (value) Press(arm); else Release(arm);
    }

    /// <summary>VR: an arm's grip opens that arm's wheel. Both grips closed together are the signature.</summary>
    public override void InputGrab(bool value, UdonInputEventArgs args)
    {
        if (!ready || !inVR) return;
        bool right = args.handType == HandType.RIGHT;
        if (HoldsPickup(right) && value) return;          // a grip that drops what the hand holds opens no wheel
        int arm = (right == rightHanded) ? 0 : 1;
        // the Vanguard's off hand on the sword's grip holds the blade, and opens no wheel
        if (playerClass == 1 && arm == 1 && value && vanguard != null && vanguard._TwoHanded()) return;
        int other = 1 - arm;
        float t = Time.time;
        grip[arm] = value;
        if (!value)
        {
            CloseWheel(arm, true);
            return;
        }
        gripAt[arm] = t;
        if (grip[other] && t - gripAt[other] < 0.25f)
        {
            Signature();
            return;
        }
        OpenWheel(arm);
    }

    // Jump is EwMotion's: on the ground it is VRChat's own jump, and in the air it is the class's
    // own jump (section 10, the movement pivot). The Quickstep has its own input: Shift on desktop,
    // and in VR two flicks of the movement stick the same way, as WildStar's double-tap dash.

    public override void InputMoveHorizontal(float value, UdonInputEventArgs args)
    {
        stickX = value;
    }

    public override void InputMoveVertical(float value, UdonInputEventArgs args)
    {
        stickY = value;
    }

    /// <summary>
    /// VR: two flicks of the movement stick the same way, within STICK_DASH_TAP, are a Quickstep
    /// that way. A flick is a push past STICK_FLICK from near the middle; the stick must come back
    /// toward the middle between the two.
    /// </summary>
    private void TickStick()
    {
        if (!inVR) return;
        float push = Mathf.Sqrt(stickX * stickX + stickY * stickY);
        if (stickOut)
        {
            if (push < 0.35f) stickOut = false;
            return;
        }
        if (push < EwTuning.STICK_FLICK) return;
        stickOut = true;
        Vector2 way = new Vector2(stickX / push, stickY / push);
        float t = Time.time;
        if (t - flickAt < EwTuning.STICK_DASH_TAP && Vector2.Dot(way, flickWay) > 0.7f)
        {
            flickAt = -10f;
            // the stick moves relative to where the head faces, as VRChat's own locomotion does
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
            dashAim = facing * new Vector3(way.x, 0f, way.y);
            dashAimSet = true;
            Press(BtnMobility);
            Release(BtnMobility);
            dashAimSet = false;
            return;
        }
        flickAt = t;
        flickWay = way;
    }

    private void Signature()
    {
        if (Time.time - signatureAt < 0.5f) return;
        signatureAt = Time.time;
        CloseWheel(0, false);
        CloseWheel(1, false);
        Press(BtnSignature);
        Release(BtnSignature);
    }

    private void Press(int button)
    {
        held[button] = true;
        if (downed) return;
        if (button < Arms)
        {
            // A trigger. With an ability picked on this arm, the pull uses it once and the arm
            // goes back to the weapon attack. With nothing picked, the weapon attack fires
            // from the frame loop for as long as the trigger is held.
            int picked = armed[button];
            if (picked > 0 && Use(picked, button, button))
            {
                if (abHold[picked] <= 0f) FiredHard(button);
                Disarm(button);
                nextShot[button] = now + 0.25f;       // a short breath before the weapon attack takes over
            }
            return;
        }
        if (button == BtnMobility)
        {
            Use(mobility, 0, button);
            return;
        }
        if (button == BtnSignature)
        {
            Use(signature, 0, button);
            return;
        }
        // a hotbar key: 1 to 4 are the main arm's places, 5 to 8 the off arm's
        int key = button - BtnHotbar;
        int arm = key < WheelSize ? 0 : 1;
        int place = key % WheelSize;
        if (place >= slotsPerArm) return;
        int chosen = wheels[arm * WheelSize + place];
        if (Use(chosen, arm, button) && chosen > 0 && abHold[chosen] <= 0f && abShape[chosen] >= 0 && playerClass == 0) FiredHard(arm);
    }

    private void Release(int button)
    {
        held[button] = false;
        if (holding && holdButton == button) FireHold();
        if (channelAb > 0 && channelButton == button) EndChannel();
    }

    /// <summary>Uses an ability from an arm. True when it started.</summary>
    private bool Use(int ab, int arm, int button)
    {
        if (!UseNow(ab, arm, button)) return false;
        GridOnUse(ab);
        // An ability with no shape shows on the caster at once. A toggle shows it when it goes on,
        // not when it goes off, and what stays on the caster is TickAuras'.
        if (abShape[ab] < 0 && (abFlags[ab] & (EwAbilityTable.FLAG_DASH | EwAbilityTable.FLAG_MOVE)) == 0)
        {
            bool toggle = (abFlags[ab] & (EwAbilityTable.FLAG_TOGGLE | EwAbilityTable.FLAG_STANCE)) != 0
                || ab == EwAbilityTable.OVERDRIVE || ab == EwAbilityTable.MENDING_ROUNDS;
            if (!toggle || IsOn(ab)) FxSelf(ab, arm);
        }
        return true;
    }

    private bool UseNow(int ab, int arm, int button)
    {
        if (ab <= 0 || ab >= abilities) return false;
        // abilities are granted by level (section 11): the signature at 5, the rest as their rows say
        if (!unlockAll && abNeed != null && abNeed[ab] > level)
        {
            Say(EwAbilityTable.Name()[ab] + " unlocks at level " + abNeed[ab].ToString());
            return false;
        }
        if ((abFlags[ab] & EwAbilityTable.FLAG_CHANNEL) != 0) return BeginChannel(ab, arm, button);
        if (abHold[ab] > 0f) return BeginHold(button, arm, ab);
        if (ab == EwAbilityTable.MENDING_ROUNDS) return ToggleMending();
        if (ab == EwAbilityTable.OVERDRIVE) return ToggleOverdrive();
        if ((abFlags[ab] & EwAbilityTable.FLAG_STANCE) != 0) return ToggleStance(ab);
        if (ab == EwAbilityTable.BRACE) return BeginBrace();
        if (ab == EwAbilityTable.REDLINE) return BeginRedline();
        if (ab == signature && playerClass >= EwClassData.MENDER) return BeginSurge(ab);
        if (overheated && abGain[ab] > 0f)
        {
            Say("Overheated: nothing that builds Heat for " + (overheatUntil - now).ToString("0.0") + " s");
            return false;
        }
        if ((abFlags[ab] & EwAbilityTable.FLAG_MOVE) != 0) return Move(ab, arm);
        if (abShape[ab] < 0 && (abFlags[ab] & EwAbilityTable.FLAG_DASH) == 0 && (abFlags[ab] & EwAbilityTable.FLAG_TOGGLE) == 0
            && ab != EwAbilityTable.OVERDRIVE && ab != EwAbilityTable.MENDING_ROUNDS) return BeginSelf(ab);
        if ((abFlags[ab] & EwAbilityTable.FLAG_DASH) != 0)
        {
            if (!Dash(ab)) return false;
            // Ripcord: the next swing soon after counts as full
            if (ab == EwAbilityTable.RIPCORD) ripcordUntil = now + EwTuning.RIPCORD_WINDOW;
            return true;
        }
        armSide = SideOfArm(arm);
        return BeginCast(ab, HandOfArm(arm));
    }

    // ---- the two wheels, in VR ----

    /// <summary>
    /// Where a wheel's places are. The four sit 90 degrees apart, clockwise from straight up.
    /// They open in this order: up, right, left, down, so the first three are the easiest to reach.
    /// </summary>
    private int PlaceAtAngle(float degreesFromUp)
    {
        int step = Mathf.RoundToInt(degreesFromUp / 90f) % 4;
        if (step == 0) return 0;      // up
        if (step == 1) return 1;      // right
        if (step == 3) return 2;      // left
        return 3;                     // down
    }

    private string PlaceName(int place)
    {
        if (place == 0) return "up";
        if (place == 1) return "right";
        if (place == 2) return "left";
        return "down";
    }

    private void OpenWheel(int arm)
    {
        if (downed) return;
        if (holding && holdArm == arm) return;
        wheelOpen[arm] = true;
        wheelStart[arm] = HandLocal(arm);
        wheelPick[arm] = -1;
    }

    /// <summary>
    /// The grip opens. Over a place, that ability is picked for the arm. In the middle, the
    /// arm goes back to the weapon attack.
    /// </summary>
    private void CloseWheel(int arm, bool choose)
    {
        if (!wheelOpen[arm]) return;
        wheelOpen[arm] = false;
        int place = wheelPick[arm];
        wheelPick[arm] = -1;
        if (!choose) return;
        if (place < 0) Disarm(arm);
        else Arm(arm, wheels[arm * WheelSize + place]);
    }

    /// <summary>Picks an ability for an arm. Its telegraph then shows along the arm's aim until the trigger is pulled.</summary>
    private void Arm(int arm, int ab)
    {
        Disarm(arm);
        if (ab <= 0 || ab >= abilities) return;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return;
        }
        if (charge < abCost[ab])
        {
            Say(abName[ab] + " needs " + Mathf.RoundToInt(abCost[ab]).ToString() + ResourceWord());
            return;
        }
        armed[arm] = ab;
        if (abShape[ab] >= 0)
        {
            armPreview[arm] = telegraphs._Show(Heals(ab) ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab],
                Feet(), AbilityYaw(ab, HandOfArm(arm)), abA[ab], abB[ab]);
        }
        if (playerClass == 1 && arm == 0) Say(abName[ab] + " picked: swing, or pull the trigger");
        else Say(abName[ab] + " picked: pull the trigger");
    }

    /// <summary>Puts an arm back on the weapon attack.</summary>
    private void Disarm(int arm)
    {
        armed[arm] = 0;
        if (armPreview[arm] >= 0)
        {
            telegraphs._Clear(armPreview[arm]);
            armPreview[arm] = -1;
        }
    }

    /// <summary>Where an arm's hand is, measured from the head, in the direction the head faces on the ground.</summary>
    private Vector3 HandLocal(int arm)
    {
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 hand = AimFrom(HandOfArm(arm));
        Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
        return Quaternion.Inverse(facing) * (hand - head.position);
    }

    /// <summary>
    /// Once a frame. An open wheel follows its hand: moving the hand from where the grip closed
    /// toward a place puts the pick on it. A picked ability's telegraph follows the arm's aim.
    /// </summary>
    private void TickWheels()
    {
        for (int arm = 0; arm < Arms; arm++)
        {
            if (wheelOpen[arm])
            {
                Vector3 moved = HandLocal(arm) - wheelStart[arm];
                int pick = -1;
                if (moved.x * moved.x + moved.y * moved.y >= wheelDeadZone * wheelDeadZone)
                {
                    float angle = Mathf.Atan2(moved.x, moved.y) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;
                    int place = PlaceAtAngle(angle);
                    if (place < slotsPerArm && wheels[arm * WheelSize + place] > 0) pick = place;
                }
                wheelPick[arm] = pick;
            }

            if (armPreview[arm] >= 0)
            {
                int ab = armed[arm];
                int hand = HandOfArm(arm);
                if (abRange[ab] > 0f) telegraphs._Place(armPreview[arm], PlaceAt(ab, hand), 0f);
                else telegraphs._Place(armPreview[arm], Feet(), AbilityYaw(ab, hand));
            }
        }
    }

    // =====================================================================================
    // aim
    // =====================================================================================
    /// <summary>Which way an arm's floating numbers drift: the right arm's to the right, the left arm's to the left.</summary>
    private float SideOfArm(int arm)
    {
        return ((arm == 0) == rightHanded) ? 1f : -1f;
    }

    /// <summary>The hand an arm aims with: 0 the view, 1 the right hand, 2 the left hand. On desktop everything aims with the view.</summary>
    private int HandOfArm(int arm)
    {
        if (!inVR) return 0;
        bool right = (arm == 0) == rightHanded;
        return right ? 1 : 2;
    }

    private Quaternion AimRotation(int hand)
    {
        if (hand == 1) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).rotation * Quaternion.Euler(aimTilt);
        if (hand == 2) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand).rotation * Quaternion.Euler(aimTilt);
        return me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation;
    }

    private Vector3 AimFrom(int hand)
    {
        if (hand == 1) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).position;
        if (hand == 2) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand).position;
        return me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
    }

    /// <summary>The aim's direction on the map, in degrees. Looking straight up or down falls back to the way the player faces.</summary>
    private float AimYaw(int hand)
    {
        Vector3 forward = AimRotation(hand) * Vector3.forward;
        if (forward.x * forward.x + forward.z * forward.z < 0.01f) forward = me.GetRotation() * Vector3.forward;
        return EwGeo.YawOf(forward);
    }

    private Vector3 Feet()
    {
        return me.GetPosition();
    }

    /// <summary>The height of the ground under a point on the map, or fallback when there is none within reach.</summary>
    private float GroundHeight(Vector3 at, float fallback)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(at.x, fallback + 30f, at.z), Vector3.down, out hit, 80f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return fallback;
    }

    /// <summary>Where a placed shape goes: where the aim meets the ground, and no farther than the range, measured on the map.</summary>
    private Vector3 PlacePoint(int hand, float range)
    {
        Vector3 feet = Feet();
        Vector3 eye = AimFrom(hand);
        Vector3 direction = AimRotation(hand) * Vector3.forward;
        Vector3 point;
        RaycastHit hit;
        if (Physics.Raycast(eye, direction, out hit, range + 20f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
        }
        else
        {
            point = feet + EwGeo.Forward(AimYaw(hand)) * range;
            point.y = GroundHeight(point, feet.y);
        }
        float dx = point.x - feet.x;
        float dz = point.z - feet.z;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);
        if (distance > range)
        {
            float scale = range / distance;
            point = new Vector3(feet.x + dx * scale, feet.y, feet.z + dz * scale);
            point.y = GroundHeight(point, feet.y);
        }
        return point;
    }

    // =====================================================================================
    // the player
    // =====================================================================================
    private void TickPlayer(float dt)
    {
        bool inCombat = now - lastCombat < EwTuning.COMBAT_TIMEOUT;

        if (downed)
        {
            if (raidHold >= 0)
            {
                // a raid encounter: the downed stay where they fell while anyone is still fighting it. An ally can
                // still revive them. They are reprinted a moment after it ends, by a kill or by a wipe
                if (raidNet != null && raidNet._PackFighting(raidHold) && now - raidHeldAt < EwTuning.RAID_HOLD_MAX)
                {
                    if (downedUntil < now + EwTuning.RAID_REPRINT) downedUntil = now + EwTuning.RAID_REPRINT;
                }
                else
                {
                    raidHold = -1;
                }
            }
            if (now >= downedUntil) Reprint();
        }
        else if (!inCombat && health < maxHealth)
        {
            health += maxHealth * EwTuning.HEALTH_REGEN * gridRegen * dt;
            if (health > maxHealth) health = maxHealth;
        }
        ShieldTick(dt);

        if (redlineUntil > 0f && now >= redlineUntil) redlineUntil = -10f;     // its cooldown was set when it started
        if (overdrive)
        {
            charge -= EwTuning.OVERDRIVE_DRAIN * dt;
            if (charge <= 0f)
            {
                charge = 0f;
                EndOverdrive();
            }
        }
        else if ((!inCombat || driftInCombat[playerClass]) && !(playerClass == 1 && now < redlineUntil))
        {
            // each class's resource moves on its own: Cells refill, Heat vents, the others fade out of combat
            float top = ResourceTop();
            float drift = resourceDrift[playerClass] * top * dt;
            if (playerClass == EwClassData.TINKERER && !inCombat) drift *= 2f;
            charge += drift;
            if (charge < 0f) charge = 0f;
            if (charge > top) charge = top;
        }
        TickClass(dt);
        TickBots(dt);
        TickOverTime();

        TickSprint(dt, inCombat);
        TickDash();
        TickStick();

        if (dashCharges < EwTuning.DASH_CHARGES)
        {
            dashCharges += dt * gridDash / EwTuning.DASH_RECHARGE;
            if (dashCharges > EwTuning.DASH_CHARGES) dashCharges = EwTuning.DASH_CHARGES;
        }
    }

    // ---- downed players, revival and the other players (section 10) ----

    /// <summary>Nobody revived the player in time: they are reprinted at the nearest outpost, whole. The walk back is the only cost.</summary>
    private void Reprint()
    {
        downed = false;
        raidHold = -1;
        health = maxHealth;
        me.Immobilize(false);
        Transform outpost = reprintPoint;
        if (reprintPoints != null)
        {
            // the nearest outpost to where they fell
            Vector3 fell = me.GetPosition();
            float nearest = float.MaxValue;
            for (int k = 0; k < reprintPoints.Length; k++)
            {
                if (reprintPoints[k] == null) continue;
                float away = (reprintPoints[k].position - fell).sqrMagnitude;
                if (away >= nearest) continue;
                nearest = away;
                outpost = reprintPoints[k];
            }
        }
        if (outpost != null)
        {
            me.TeleportTo(outpost.position, outpost.rotation);
            Say("Reprinted at the outpost");
        }
        else
        {
            Say("On your feet");
        }
    }

    /// <summary>
    /// The game's own Respawn button moved the player. Held in a raid encounter, they are put back
    /// where they fell: the button is no way out of the fight, or back into it.
    /// </summary>
    public override void OnPlayerRespawn(VRCPlayerApi player)
    {
        if (!ready || !Utilities.IsValid(player) || !player.isLocal) return;
        if (downed && raidHold >= 0) me.TeleportTo(fellAt, fellFacing);
    }

    /// <summary>
    /// Picks the one harm and the one boon that matter most right now, for the screen effects.
    /// Harm, most pressing first: downed, Erasure past three fifths, health under three tenths,
    /// Shredded, Feedback, and an overheated Tinkerer. Boon: stealth, haste, the class's signature,
    /// then a guard.
    /// </summary>
    private void FeedScreen()
    {
        if (screenFx == null) return;
        Vector3 feet = Feet();
        int erasure = 0;
        int shredded = 0;
        int feedback = 0;
        if (enemies != null)
        {
            erasure = enemies._MeterAt(feet);
            shredded = enemies._Shredded();
            feedback = enemies._Feedback();
        }
        if (raids != null)
        {
            for (int r = 0; r < raids.Length; r++)
            {
                if (raids[r] == null) continue;
                erasure = Mathf.Max(erasure, raids[r]._MeterAt(feet));
                shredded = Mathf.Max(shredded, raids[r]._Shredded());
                feedback = Mathf.Max(feedback, raids[r]._Feedback());
            }
        }
        float share = maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
        int harm = EwScreenFx.HARM_NONE;
        float level = 0f;
        if (downed)
        {
            harm = EwScreenFx.HARM_DOWNED;
            level = 1f;
        }
        else if (erasure >= 60)
        {
            harm = EwScreenFx.HARM_ERASURE;
            level = (erasure - 60) / 40f;
        }
        else if (share < 0.3f)
        {
            harm = EwScreenFx.HARM_LOW_HEALTH;
            level = 1f - share / 0.3f;
        }
        else if (shredded > 0)
        {
            harm = EwScreenFx.HARM_SHREDDED;
            level = shredded / EwTuning.SUNDER_MAX;
        }
        else if (feedback > 0)
        {
            harm = EwScreenFx.HARM_FEEDBACK;
            level = feedback / EwTuning.FEEDBACK_MAX;
        }
        else if (playerClass == EwClassData.TINKERER && overheated)
        {
            // Burned Out, the ten minutes after party haste, has no frame (the owner's request of
            // 27 November 2026): it lasts too long to sit round the view. The Effects page lists it.
            harm = EwScreenFx.HARM_SPENT;
            level = 0.5f;
        }
        int boon = EwScreenFx.BOON_NONE;
        if (stealthed) boon = EwScreenFx.BOON_STEALTH;
        else if (now < hasteUntil) boon = EwScreenFx.BOON_HASTE;
        else if (overdrive || (playerClass == 1 && now < redlineUntil) || (now < surgeUntil && playerClass >= EwClassData.MENDER)) boon = EwScreenFx.BOON_SURGE;
        else if ((now < guardUntil && guardAb > 0) || (playerClass == 1 && now < braceUntil)) boon = EwScreenFx.BOON_GUARD;
        screenFx._Feed(harm, level, boon, playerClass);
    }

    /// <summary>Tells every raid manager of healing done, as the yard's is told.</summary>
    private void RaidsHealed(float amount)
    {
        if (raids == null) return;
        for (int r = 0; r < raids.Length; r++)
        {
            if (raids[r] != null) raids[r]._ReportHealing(amount);
        }
    }

    /// <summary>For the display and the tablet: whether the player is downed and held by a raid encounter.</summary>
    public bool _RaidHeld()
    {
        return downed && raidHold >= 0;
    }

    /// <summary>From the player's own state object: another player revived them where they fell.</summary>
    public void _Revived(string by)
    {
        if (!ready || !downed) return;
        downed = false;
        raidHold = -1;
        health = maxHealth * EwTuning.REVIVE_HEALTH;
        me.Immobilize(false);
        InCombat();
        Say("Revived by " + by);
    }

    /// <summary>From the player's own state object: another player's heal reached them.</summary>
    public void _HealedBy(float amount, string by)
    {
        if (!ready || downed || amount <= 0f) return;
        float room = maxHealth - health;
        if (room <= 0f) return;
        health += amount < room ? amount : room;
        if (ui != null) ui._Healed(Feet(), amount < room ? amount : room, false);
    }

    /// <summary>From the enemy manager: an enemy's attack landed on the local player.</summary>
    public void _EnemyHit(float raw, int attackerLevel, string attacker, Vector3 from)
    {
        if (!ready) return;
        TakeHit(raw, attackerLevel, attacker, from);
    }

    public bool _Downed()
    {
        return downed;
    }

    /// <summary>How much threat each point of the local player's damage makes: triple in a tank stance.</summary>
    public float _ThreatScale()
    {
        return stance ? EwTuning.THREAT_TANK : 1f;
    }

    /// <summary>A player's state object adds itself here as VRChat makes it.</summary>
    public void _Join(EwPlayerState s)
    {
        if (s == null) return;
        if (roster == null) roster = new EwPlayerState[100];
        for (int k = 0; k < rosterCount; k++)
        {
            if (roster[k] == s) return;
        }
        if (rosterCount >= roster.Length) return;
        roster[rosterCount] = s;
        rosterCount++;
        if (s._IsMine()) myState = s;
    }

    private EwPlayerState PlayerStateOf(int playerId)
    {
        for (int k = 0; k < rosterCount; k++)
        {
            EwPlayerState s = roster[k];
            if (s != null && s._PlayerId() == playerId) return s;
        }
        return null;
    }

    /// <summary>Whether that player is downed. The enemy manager drops a downed player's threat.</summary>
    public bool _PlayerDown(int playerId)
    {
        if (Utilities.IsValid(me) && playerId == me.playerId) return downed;
        EwPlayerState s = PlayerStateOf(playerId);
        return s != null && s._Downed();
    }

    /// <summary>Whether that player is out of an enemy's sight: downed, or a Shade in stealth.</summary>
    public bool _PlayerOut(int playerId)
    {
        if (Utilities.IsValid(me) && playerId == me.playerId) return downed || stealthed;
        EwPlayerState s = PlayerStateOf(playerId);
        return s != null && (s._Downed() || s._Hidden());
    }

    /// <summary>That player's class, as EwClassData numbers them. -1 when it is not known.</summary>
    public int _ClassOfPlayer(int playerId)
    {
        if (Utilities.IsValid(me) && playerId == me.playerId) return playerClass;
        EwPlayerState s = PlayerStateOf(playerId);
        return s != null ? s._Class() : -1;
    }

    /// <summary>Whether a revive at that point is a battle revive: an enemy is fighting near it.</summary>
    public bool _BattleAt(Vector3 point)
    {
        if (raids != null)
        {
            for (int r = 0; r < raids.Length; r++)
            {
                if (raids[r] != null && raids[r]._FightNear(point, EwTuning.BATTLE_REVIVE_RANGE)) return true;
            }
        }
        return enemies != null && enemies._FightNear(point, EwTuning.BATTLE_REVIVE_RANGE);
    }

    /// <summary>Once a frame: the local player's state goes out, and every other player's copy does its work here.</summary>
    private void TickRoster()
    {
        if (roster == null) return;
        if (myState != null)
        {
            myState._Set(playerClass, level, maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f, maxHealth, downed, stealthed, now - lastCombat < EwTuning.COMBAT_TIMEOUT, FxBits());
        }
        for (int k = 0; k < rosterCount; k++)
        {
            EwPlayerState s = roster[k];
            if (s == null || !s._Valid())
            {
                // that player has left: the last entry takes the place
                rosterCount--;
                roster[k] = roster[rosterCount];
                roster[rosterCount] = null;
                k--;
                continue;
            }
            s._Tick(now);
        }
    }

    private void AddCharge(float amount)
    {
        if (overdrive) return;                           // Charge does not build while Overdrive is on
        if (playerClass == 1 && now < redlineUntil) amount *= 2f;      // Redline: Momentum twice as fast
        if (playerClass == EwClassData.SHADE && now < surgeUntil) amount *= 2f;       // Night Hunt: Edge twice as fast
        charge += EwCombatMath.ResourceGain(amount, flow + gridFlow);
        float top = ResourceTop();
        if (playerClass == EwClassData.TINKERER && charge >= top && !overheated && now >= surgeUntil)
        {
            // the top of Heat: the rifle jams and nothing that builds Heat works for a moment
            overheated = true;
            overheatUntil = now + 3f;
            Say("Overheated: the rifle vents for 3 s");
        }
        if (charge > top) charge = top;
    }

    private void InCombat()
    {
        lastCombat = now;
        if (inFight) return;
        inFight = true;
        fightStart = now;
        fightDamage = 0f;
        fightHealing = 0f;
        fightTaken = 0f;
        fightBlocked = 0f;
        for (int i = 0; i < abilities; i++)
        {
            damageBy[i] = 0f;
            healingBy[i] = 0f;
        }
    }

    private void Slow(bool on)
    {
        if (walkSpeed <= 0f || on == slowed) return;
        slowed = on;
        if (on) sprinting = false;        // holding a shot ends a sprint
        ApplySpeeds();
    }

    /// <summary>The player's speeds from the base speeds: slower while a shot is held, faster forward while sprinting.</summary>
    private void ApplySpeeds()
    {
        if (walkSpeed <= 0f) return;
        float slow = slowed ? 1f - EwTuning.LINE_SHOT_SLOW : 1f;
        float forward = sprinting ? EwTuning.SPRINT_SPEED : 1f;
        me.SetWalkSpeed(walkSpeed * slow * forward);
        me.SetRunSpeed(runSpeed * slow * forward);
        me.SetStrafeSpeed(strafeSpeed * slow);
    }

    /// <summary>
    /// Sprint starts by itself after SPRINT_DELAY seconds (1) of moving forward, within SPRINT_ANGLE
    /// degrees of where the player faces. Out of combat it is unlimited. In combat it drains the
    /// sprint bar, and a bar that runs dry stops it until it has filled back to SPRINT_RESUME.
    /// </summary>
    private void TickSprint(float dt, bool inCombat)
    {
        // Movement is measured from how far the player went since last frame, not from GetVelocity,
        // which is not reported for the local player everywhere. A jump of over a metre in one frame
        // is a teleport, such as a Quickstep, and is left out.
        Vector3 feet = me.GetPosition();
        if (haveLastFeet && dt > 0.0001f)
        {
            Vector3 step = feet - lastFeet;
            step.y = 0f;
            if (step.sqrMagnitude < 1f)
            {
                moving = Vector3.Lerp(moving, step / dt, 1f - Mathf.Exp(-dt * 12f));
            }
        }
        lastFeet = feet;
        haveLastFeet = true;

        bool forward = false;
        if (!downed && !slowed && walkSpeed > 0f)
        {
            Vector3 facing = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation * Vector3.forward;
            facing.y = 0f;
            if (moving.magnitude > walkSpeed * 0.5f && facing.sqrMagnitude > 0.0001f)
            {
                forward = Vector3.Angle(moving, facing) <= EwTuning.SPRINT_ANGLE;
            }
        }
        if (forward)
        {
            forwardFor += dt;
            offForwardFor = 0f;
        }
        else
        {
            offForwardFor += dt;
            if (offForwardFor > 0.25f) forwardFor = 0f;
        }

        if (!inCombat) sprintSpent = false;
        if (sprintSpent && sprintBar >= EwTuning.SPRINT_RESUME) sprintSpent = false;
        bool want = forwardFor >= EwTuning.SPRINT_DELAY && !sprintSpent && !downed && !slowed;
        if (sprinting && inCombat)
        {
            sprintBar -= dt / EwTuning.SPRINT_SECONDS;
            if (sprintBar <= 0f)
            {
                sprintBar = 0f;
                sprintSpent = true;
                want = false;
                Say("Out of sprint");
            }
        }
        else if (!sprinting && sprintBar < 1f)
        {
            sprintBar += dt / EwTuning.SPRINT_REFILL;
            if (sprintBar > 1f) sprintBar = 1f;
        }
        if (!inCombat && sprinting && sprintBar < 1f)
        {
            // out of combat sprint is unlimited, and the bar fills even while sprinting
            sprintBar += dt / EwTuning.SPRINT_REFILL;
            if (sprintBar > 1f) sprintBar = 1f;
        }
        if (want != sprinting)
        {
            sprinting = want;
            ApplySpeeds();
            Debug.Log("[EwCombat] Sprint " + (sprinting ? "on" : "off") + ": moving " + moving.magnitude.ToString("0.0")
                + " m a second; VRChat now has walk " + me.GetWalkSpeed().ToString("0.0") + ", run " + me.GetRunSpeed().ToString("0.0") + ".");
        }
    }

    private bool ToggleMending()
    {
        int ab = EwAbilityTable.MENDING_ROUNDS;
        if (now < readyAt[ab]) return false;
        mending = !mending;
        readyAt[ab] = now + abCooldown[ab];
        Say(mending ? "Mending Rounds on: the weapon attack heals" : "Mending Rounds off");
        return true;
    }

    private bool ToggleOverdrive()
    {
        int ab = EwAbilityTable.OVERDRIVE;
        if (overdrive)
        {
            EndOverdrive();
            return true;
        }
        if (now < readyAt[ab])
        {
            Say("Overdrive is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        if (charge < abCost[ab])
        {
            Say("Overdrive needs " + Mathf.RoundToInt(abCost[ab]).ToString() + " Charge");
            return false;
        }
        overdrive = true;
        Say("Overdrive");
        return true;
    }

    private void EndOverdrive()
    {
        if (!overdrive) return;
        overdrive = false;
        int ab = EwAbilityTable.OVERDRIVE;
        readyAt[ab] = now + CooldownOf(ab);      // its cooldown starts when it ends
        Say("Overdrive ends");
    }

    // ---- the Vanguard's own abilities ----

    /// <summary>Whether an ability is switched on now, for the display.</summary>
    private bool IsOn(int ab)
    {
        if (ab == EwAbilityTable.MENDING_ROUNDS) return mending;
        if (ab == EwAbilityTable.OVERDRIVE) return overdrive;
        if ((abFlags[ab] & EwAbilityTable.FLAG_STANCE) != 0) return stance && ab == stanceAb;
        if ((abFlags[ab] & EwAbilityTable.FLAG_CHANNEL) != 0) return channelAb == ab;
        if ((abFlags[ab] & EwAbilityTable.FLAG_AMPLIFY) != 0) return amplifyLeft > 0 && now < amplifyUntil;
        if ((abFlags[ab] & EwAbilityTable.FLAG_GUARD) != 0) return now < guardUntil && ab == guardAb;
        if ((abFlags[ab] & EwAbilityTable.FLAG_BARRIER) != 0 && abShape[ab] < 0) return barrier > 0f && now < barrierUntil && ab == barrierAb;
        if ((abFlags[ab] & EwAbilityTable.FLAG_HASTE) != 0) return now < hasteUntil;
        if ((abFlags[ab] & EwAbilityTable.FLAG_STEALTH) != 0) return stealthed;
        if (ab == signature && playerClass >= EwClassData.MENDER) return now < surgeUntil;
        if (ab == EwAbilityTable.BRACE) return now < braceUntil;
        if (ab == EwAbilityTable.REDLINE) return now < redlineUntil;
        return false;
    }

    /// <summary>A tank stance: on and off at will, with no cooldown since code drop 44.</summary>
    private bool ToggleStance(int ab)
    {
        stanceAb = ab;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " can swap in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        stance = !stance;
        readyAt[ab] = now + abCooldown[ab];
        float cut = 1f - GuardLets(ab, 1f - EwTuning.STANCE_TAKEN);
        Say(stance ? abName[ab] + ": " + Mathf.RoundToInt(cut * 100f).ToString() + "% less damage taken, 10% less dealt. Threat is not built yet" : abName[ab] + " off");
        return true;
    }

    /// <summary>Brace: a few seconds of less damage from every side, and Momentum for each hit taken.</summary>
    private bool BeginBrace()
    {
        int ab = EwAbilityTable.BRACE;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        braceUntil = now + EwTuning.BRACE_SECONDS;
        readyAt[ab] = now + CooldownOf(ab);
        float cut = 1f - GuardLets(ab, 1f - EwTuning.BRACE_CUT);
        Say("Brace: " + Mathf.RoundToInt(cut * 100f).ToString() + "% less damage for " + EwTuning.BRACE_SECONDS.ToString("0") + " s");
        return true;
    }

    /// <summary>Redline, the Vanguard's signature: the chain flat out for a while. Its cooldown starts when it ends.</summary>
    private bool BeginRedline()
    {
        int ab = EwAbilityTable.REDLINE;
        if (now < redlineUntil) return false;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        redlineUntil = now + EwTuning.REDLINE_SECONDS;
        readyAt[ab] = redlineUntil + CooldownOf(ab);
        Say("Redline: swings 30% harder, Momentum twice as fast, no overheating");
        return true;
    }

    private void EndRedline()
    {
        int ab = EwAbilityTable.REDLINE;
        redlineUntil = -10f;
        readyAt[ab] = now + CooldownOf(ab);
    }

    // ---- the shared kinds of ability and the later classes ----

    /// <summary>
    /// An ability with no telegraph that is not a dash, a toggle or a signature: a guard, party haste,
    /// a vanish, or a burst of resource. Cost and gain move the resource; Heat's cost vents it.
    /// </summary>
    private bool BeginSelf(int ab)
    {
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        if (charge < abCost[ab])
        {
            Say(abName[ab] + " needs " + Mathf.RoundToInt(abCost[ab]).ToString() + ResourceWord());
            return false;
        }
        int flags = abFlags[ab];
        if ((flags & EwAbilityTable.FLAG_HASTE) != 0)
        {
            if (now < burnedOutUntil)
            {
                Say("Burned Out: no party haste for " + Mathf.CeilToInt(burnedOutUntil - now).ToString() + " s");
                return false;
            }
            hasteUntil = now + 40f;
            burnedOutUntil = now + 40f + 600f;
            hasteAb = ab;
            Say(abName[ab] + ": 30% haste for 40 s, then Burned Out for 10 minutes");
        }
        if ((flags & EwAbilityTable.FLAG_GUARD) != 0)
        {
            guardAb = ab;
            guardCut = abA[ab];
            guardUntil = now + abB[ab];
            Say(abName[ab] + ": " + Mathf.RoundToInt((1f - GuardLets(ab, guardCut)) * 100f).ToString() + "% less damage for " + abB[ab].ToString("0") + " s");
        }
        if ((flags & EwAbilityTable.FLAG_AMPLIFY) != 0)
        {
            amplifyLeft = 3;
            amplifyUntil = now + 15f;
            Say(abName[ab] + ": the next three lines are 50% longer and twice as wide");
        }
        if ((flags & EwAbilityTable.FLAG_STEALTH) != 0)
        {
            stealthed = true;
            Say(abName[ab] + ": stealth until your next attack");
        }
        if ((flags & EwAbilityTable.FLAG_LASTSTAND) != 0)
        {
            floorUntil = now + abB[ab] * TierScale(ab, EwAbilityTable.TIER_DURATION);
            Say(abName[ab] + ": health cannot fall below 1 for " + abB[ab].ToString("0") + " s");
        }
        if ((flags & EwAbilityTable.FLAG_BARRIER) != 0)
        {
            GiveBarrier(abExtra[ab] * TierScale(ab, EwAbilityTable.TIER_SHIELD) * SupportScale() * maxHealth, abExtraSeconds[ab], ab);
            Say(abName[ab] + ": a barrier of " + Mathf.RoundToInt(barrier).ToString() + " for " + abExtraSeconds[ab].ToString("0") + " s");
        }
        charge -= abCost[ab];
        if (abGain[ab] > 0f) AddCharge(abGain[ab]);
        readyAt[ab] = now + CooldownOf(ab);
        return true;
    }

    /// <summary>
    /// A later class's signature: 10 s of 20% more damage and healing, with the class's own twist.
    /// Full Charge refills the Cells, Tapestry makes large casts free, Night Hunt doubles Edge and
    /// Exo Surge holds Heat in the middle band. The cooldown starts when it ends, as Redline's does.
    /// </summary>
    private bool BeginSurge(int ab)
    {
        if (now < surgeUntil) return false;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        surgeUntil = now + 10f;
        readyAt[ab] = surgeUntil + CooldownOf(ab);
        if (playerClass == EwClassData.MENDER) charge = ResourceTop();
        if (playerClass == EwClassData.TINKERER)
        {
            overheated = false;
            charge = 50f;
        }
        Say(abName[ab] + " for 10 s");
        return true;
    }

    private void EndSurge()
    {
        surgeUntil = -10f;
        if (signature > 0 && signature < abilities) readyAt[signature] = now + CooldownOf(signature);
    }

    /// <summary>
    /// Once a frame: haste speeds cooldowns, Exo Surge holds Heat, an overheat ends, and the Shade
    /// vanishes when crouched. A crouch is the head below 70% of standing height, for half a second;
    /// on desktop VRChat's crouch key lowers the head too. Out of combat it is free; in combat it
    /// needs 20 s since the last stealth ended, as WoW's Vanish has a cooldown.
    /// </summary>
    private void TickClass(float dt)
    {
        float spread = RifleUnsteady() ? 2.4f : 1f;
        if (ui != null && spread != reticleSpreadShown)
        {
            reticleSpreadShown = spread;
            ui._ReticleSpread(spread);
        }
        if (now < hasteUntil)
        {
            // cooldowns recover 30% faster
            for (int i = 1; i < abilities; i++)
            {
                if (readyAt[i] > now) readyAt[i] -= 0.3f * dt;
            }
        }
        if (playerClass == EwClassData.TINKERER)
        {
            if (now < surgeUntil) charge = 50f;
            if (overheated && now >= overheatUntil)
            {
                overheated = false;
                charge = ResourceTop() * 0.6f;
                Say("Vented: Heat back to 60");
            }
        }
        if (playerClass != EwClassData.SHADE)
        {
            stealthed = false;
            return;
        }
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        float standing = me.GetAvatarEyeHeightAsMeters();
        bool crouched = crouchOn && standing > 0.1f && head.position.y - me.GetPosition().y < standing * crouchShare;
        if (!crouched)
        {
            crouchSince = -1f;
            return;
        }
        if (crouchSince < 0f) crouchSince = now;
        bool inCombat = now - lastCombat < EwTuning.COMBAT_TIMEOUT;
        if (!stealthed && now - crouchSince >= 0.5f && (!inCombat || now >= vanishReadyAt))
        {
            stealthed = true;
            Say("Stealth: foes lose you, and your next hit is critical");
        }
    }

    /// <summary>The Settings page's crouch detection: 0 off, 1 deep (60% of standing height), 2 medium (70%), 3 light (80%).</summary>
    public void _SetCrouch(int choice)
    {
        crouchOn = choice > 0;
        crouchShare = choice == 1 ? 0.6f : (choice == 3 ? 0.8f : 0.7f);
        if (!crouchOn) crouchSince = -1f;
    }

    /// <summary>
    /// The Tinkerer's rifle without the off hand on it: in VR the hands more than 45 cm apart, on
    /// desktop for a second after a marking dart. Unsteady shots stray up to 5 degrees either way,
    /// and the reticle widens to show it.
    /// </summary>
    private bool RifleUnsteady()
    {
        if (playerClass != EwClassData.TINKERER) return false;
        if (inVR) return (AimFrom(1) - AimFrom(2)).magnitude >= 0.45f;
        return now - lastMarkShotAt < 1f;
    }

    private float WeaponSpread(int ab)
    {
        if (ab != EwAbilityTable.RIFLE_SHOT || !RifleUnsteady()) return 0f;
        return Random.Range(-5f, 5f);
    }

    /// <summary>A marking dart landed: the foe is the Tinkerer's mark for 15 s, and the bots go to it.</summary>
    private void Mark(EwDummy d)
    {
        bool fresh = markTarget != d || now >= markUntil;
        markTarget = d;
        markUntil = now + 15f;
        d._Mark(markUntil);
        if (fresh)
        {
            if (ui != null) ui._Word(TextAt(d), "MARKED", false);
            Say(d.title + " marked: bots and commands go to it");
        }
    }

    private bool MarkLive()
    {
        return markTarget != null && !markTarget.away && now < markUntil && markTarget.disposition != EwDummy.Friendly;
    }

    private Vector3 MarkSpot()
    {
        Vector3 m = markTarget.transform.position;
        m.y = GroundHeight(m, Feet().y);
        return m;
    }

    /// <summary>Whether a placed ability goes to the mark: a Tinkerer's, with a live mark in reach.</summary>
    private bool MarkedFor(int ab)
    {
        if (playerClass != EwClassData.TINKERER || !MarkLive() || abRange[ab] <= 0f) return false;
        Vector3 m = markTarget.transform.position - Feet();
        m.y = 0f;
        return m.magnitude <= abRange[ab] + 5f;
    }

    /// <summary>Where a placed ability lands: at the mark for the Tinkerer's bots and commands, else where the arm aims.</summary>
    private Vector3 PlaceAt(int ab, int hand)
    {
        if (!Heals(ab) && MarkedFor(ab)) return MarkSpot();
        return PlacePoint(hand, abRange[ab]);
    }

    /// <summary>For the dummies: whether the Shade is hidden, so a foe starts no attack on them.</summary>
    public bool _Stealthed()
    {
        return stealthed;
    }

    /// <summary>
    /// The class's own bonuses on a hit: the Shade from behind, the Mender's overlapping emitters,
    /// the Tinkerer's steadied rifle and middle band of Heat, and every later class's signature.
    /// </summary>
    private float ClassDamage(int ab, EwDummy d)
    {
        float k = 1f;
        bool weapon = ab > 0 && (ab == weaponAttack[0] || ab == weaponAttack[1]);
        if (now < surgeUntil && playerClass >= EwClassData.MENDER) k *= 1.2f;
        if (playerClass == EwClassData.SHADE)
        {
            // behind: the player inside the 120 degrees at the foe's back
            Vector3 to = Feet() - d.transform.position;
            to.y = 0f;
            Vector3 facing = d.transform.forward;
            facing.y = 0f;
            if (to.sqrMagnitude > 0.0001f && facing.sqrMagnitude > 0.0001f && Vector3.Dot(to.normalized, facing.normalized) < -0.5f) k *= 1.2f;
        }
        else if (playerClass == EwClassData.MENDER && weapon && inVR && held[0] && held[1])
        {
            // both emitters on the same foe: their cones overlap
            if (Mathf.Abs(Mathf.DeltaAngle(AimYaw(1), AimYaw(2))) < 20f) k *= 1.3f;
        }
        else if (playerClass == EwClassData.TINKERER)
        {
            if (charge >= 30f && charge <= 70f) k *= 1.15f;                                     // the middle band of Heat
            k *= 1f + EwTuning.DRONE_DAMAGE;                                                     // the Spark Drone
        }
        return k;
    }

    /// <summary>Which way an ability aims: a sword ability where the player looks, anything else along its arm.</summary>
    private float AbilityYaw(int ab, int hand)
    {
        if (ab > 0 && ab < abilities && (abFlags[ab] & EwAbilityTable.FLAG_SWORD) != 0) return AimYaw(0);
        return AimYaw(hand);
    }

    /// <summary>The resource's name in a sentence, after a number.</summary>
    private string ResourceWord()
    {
        string name = EwClassData.ResourceName()[playerClass];
        return " " + name.Substring(0, 1) + name.Substring(1).ToLower();
    }

    /// <summary>Bury the Blade's low-health line.</summary>
    private float FinisherLow()
    {
        return EwTuning.FINISHER_LOW;
    }

    /// <summary>For EwVanguard: whether Redline is running.</summary>
    public bool _Redline()
    {
        return playerClass == 1 && now < redlineUntil;
    }

    /// <summary>For EwVanguard: true once, for the first swing soon after Ripcord, which then counts as full.</summary>
    public bool _RipcordFresh()
    {
        if (now >= ripcordUntil) return false;
        ripcordUntil = -10f;
        return true;
    }

    /// <summary>
    /// For EwVanguard, VR: a swing, or the main trigger, uses the ability picked on the main arm.
    /// True when one was used, and the swing itself then does nothing more.
    /// </summary>
    public bool _UsePicked(int arm)
    {
        if (!ready || downed || arm < 0 || arm >= Arms) return false;
        int ab = armed[arm];
        if (ab <= 0) return false;
        if (!Use(ab, arm, arm)) return false;
        Disarm(arm);
        return true;
    }

    /// <summary>For EwVanguard: whether an arm's wheel is open in VR.</summary>
    public bool _WheelOpen(int arm)
    {
        return wheelOpen != null && arm >= 0 && arm < Arms && wheelOpen[arm];
    }

    /// <summary>For EwVanguard: whether an ability is picked on an arm.</summary>
    public bool _HasPicked(int arm)
    {
        return armed != null && arm >= 0 && arm < Arms && armed[arm] > 0;
    }

    /// <summary>Quickstep: a blink in the direction of movement that uses one dash charge.</summary>
    private bool Dash(int ab)
    {
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        if (dashCharges < 1f)
        {
            Say("No dash charge");
            return false;
        }
        readyAt[ab] = now + CooldownOf(ab);
        if (motion != null) motion._Cut();
        Vector3 start = Feet();
        // the way the player is moving, measured each frame, or else the way they face
        Vector3 direction = new Vector3(moving.x, 0f, moving.z);
        if (dashAimSet) direction = dashAim;                  // VR: the way the stick was flicked
        else if (direction.sqrMagnitude > 0.25f) direction = direction.normalized;
        else direction = EwGeo.Forward(AimYaw(0));
        Vector3 landing = start + direction * EwTuning.QUICKSTEP_DISTANCE * (Has(EwGridData.LONG_STEP) ? 1.25f : 1f);
        // on the ground it follows the ground; in the air it is an air dash and keeps its height
        if (me.IsPlayerGrounded()) landing.y = GroundHeight(landing, start.y);
        else landing = ClearPath(start, landing);

        bool wasInside = telegraphs._InsideAny(EwTelegraphs.SOURCE_ENEMY, start, EwTuning.BODY_RADIUS);
        dashCharges -= 1f;
        lastDashAt = now;
        FxMove(ab, 0, start, landing);
        if (smoothDash && EwTuning.DASH_SMOOTH_SECONDS > 0.01f)
        {
            // the same distance, carried over a moment; the dodge is judged where it ends
            dashUntil = now + EwTuning.DASH_SMOOTH_SECONDS;
            dashVelocity = (landing - start) / EwTuning.DASH_SMOOTH_SECONDS;
            dashVelocity.y = 0f;
            dashFromDanger = wasInside;
            return true;
        }
        me.TeleportTo(landing, me.GetRotation());
        if (wasInside && !telegraphs._InsideAny(EwTelegraphs.SOURCE_ENEMY, landing, EwTuning.BODY_RADIUS))
        {
            AddCharge(EwTuning.QUICKSTEP_BONUS);
            if (Has(EwGridData.SLIP)) AddCharge(10f);          // Slip, on the grid
            Say("Dodged: Charge gained");
        }
        return true;
    }

    /// <summary>A smooth dash: holds the dash's speed until it ends, then judges the dodge.</summary>
    private void TickDash()
    {
        if (dashUntil <= 0f) return;
        Vector3 v = me.GetVelocity();
        if (now < dashUntil && !downed)
        {
            me.SetVelocity(new Vector3(dashVelocity.x, v.y, dashVelocity.z));
            return;
        }
        dashUntil = 0f;
        me.SetVelocity(new Vector3(0f, v.y, 0f));
        if (dashFromDanger && !telegraphs._InsideAny(EwTelegraphs.SOURCE_ENEMY, Feet(), EwTuning.BODY_RADIUS))
        {
            AddCharge(EwTuning.QUICKSTEP_BONUS);
            if (Has(EwGridData.SLIP)) AddCharge(10f);          // Slip, on the grid
            Say("Dodged: Charge gained");
        }
        dashFromDanger = false;
    }

    // ---- shields, cover, last stands, damage and healing over time, party marks (code drop 44) ----

    /// <summary>A barrier absorbs amount of damage before the shield and health, for seconds. A bigger one replaces a smaller.</summary>
    private void GiveBarrier(float amount, float seconds, int ab)
    {
        if (amount <= 0f || seconds <= 0f) return;
        if (now >= barrierUntil) barrier = 0f;
        if (amount >= barrier)
        {
            barrier = amount;
            barrierAb = ab;
        }
        if (now + seconds > barrierUntil) barrierUntil = now + seconds;
    }

    /// <summary>From another player's barrier, through the player object: a share of this player's full health.</summary>
    public void _Barrier(float share, float seconds, int ab)
    {
        if (!ready || downed) return;
        if (ab <= 0 || ab >= abilities) ab = 0;
        GiveBarrier(Mathf.Clamp(share, 0f, 0.5f) * maxHealth, Mathf.Clamp(seconds, 0f, 30f), ab);
        Say((ab > 0 ? abName[ab] : "A barrier") + ": " + Mathf.RoundToInt(barrier).ToString() + " absorbed for " + seconds.ToString("0") + " s");
    }

    /// <summary>
    /// A landing that protects: a cover field, where allies inside take less damage while they stand in it
    /// (the caster alone with the own flag), and a barrier on every ally inside the shape. A cover field is
    /// sent to the other players, whose clients each test their own player against it.
    /// </summary>
    private void Protect(int ab, Vector3 at, float yaw)
    {
        int flags = abFlags[ab];
        float seconds = abExtraSeconds[ab] * TierScale(ab, EwAbilityTable.TIER_DURATION);
        if ((flags & EwAbilityTable.FLAG_COVER) != 0)
        {
            float cut = abExtra[ab] * TierScale(ab, EwAbilityTable.TIER_GUARD) * TierScale(ab, EwAbilityTable.TIER_SHIELD) * SupportScale();
            bool own = (flags & EwAbilityTable.FLAG_OWN) != 0;
            AddField(at, abA[ab], cut, seconds, own, ab);
            if (!own && myState != null) myState._Field(at, abA[ab], cut, seconds, ab);
            Say(abName[ab] + ": " + Mathf.RoundToInt(Mathf.Min(cut, 0.5f) * 100f).ToString() + "% less damage inside for " + seconds.ToString("0") + " s");
        }
        if ((flags & EwAbilityTable.FLAG_BARRIER) != 0)
        {
            float share = abExtra[ab] * TierScale(ab, EwAbilityTable.TIER_SHIELD) * SupportScale();
            int shape = abShape[ab];
            if (!downed && EwGeo.Contains(shape, Feet(), at, yaw, abA[ab], abB[ab], EwTuning.BODY_RADIUS)) GiveBarrier(share * maxHealth, seconds, ab);
            for (int k = 0; k < rosterCount; k++)
            {
                EwPlayerState other = roster[k];
                if (other == null || other == myState || !other._Valid() || other._Downed()) continue;
                if (!EwGeo.Contains(shape, other._Position(), at, yaw, abA[ab], abB[ab], EwTuning.BODY_RADIUS)) continue;
                other._BarrierFrom(share, seconds, ab);
            }
        }
    }

    private void AddField(Vector3 at, float radius, float cut, float seconds, bool own, int ab)
    {
        int slot = 0;
        float soonest = float.MaxValue;
        for (int i = 0; i < MaxFields; i++)
        {
            if (fieldUntil[i] < now)
            {
                slot = i;
                break;
            }
            if (fieldUntil[i] < soonest)
            {
                soonest = fieldUntil[i];
                slot = i;
            }
        }
        fieldAt[slot] = at;
        fieldRadius[slot] = radius;
        fieldCut[slot] = cut;
        fieldUntil[slot] = now + seconds;
        fieldOwn[slot] = own;
        fieldAb[slot] = ab;
    }

    /// <summary>From another player's cover field, through the player object: the local player is covered while inside it.</summary>
    public void _Field(Vector3 at, float radius, float cut, float seconds, int ab)
    {
        if (!ready) return;
        if (ab <= 0 || ab >= abilities) ab = 0;
        AddField(at, Mathf.Clamp(radius, 0f, 15f), Mathf.Clamp(cut, 0f, 0.5f), Mathf.Clamp(seconds, 0f, 30f), false, ab);
    }

    /// <summary>The largest share cut by a cover field the player stands in. Fields do not add up, and none cuts more than half.</summary>
    private float CoverCut()
    {
        if (fieldUntil == null) return 0f;
        float best = 0f;
        Vector3 feet = Feet();
        for (int i = 0; i < MaxFields; i++)
        {
            if (now >= fieldUntil[i]) continue;
            float dx = feet.x - fieldAt[i].x;
            float dz = feet.z - fieldAt[i].z;
            float r = fieldRadius[i] + EwTuning.BODY_RADIUS;
            if (dx * dx + dz * dz <= r * r && fieldCut[i] > best) best = fieldCut[i];
        }
        return Mathf.Min(best, 0.5f);
    }

    /// <summary>Damage over time on the foe hit: extra shots over extra_seconds, a tick a second. Hitting it again starts it over.</summary>
    private void AddDot(int ab, EwDummy d)
    {
        if (d == null || d.disposition == EwDummy.Friendly) return;
        int ticks = Mathf.Max(1, Mathf.RoundToInt(abExtraSeconds[ab]));
        float size = EwCombatMath.HitSize(weaponDamage, power, abExtra[ab] / ticks) * TierPower(ab) * gridDamage;
        if (stance) size *= EwTuning.STANCE_DEALT;
        int slot = -1;
        for (int i = 0; i < MaxDots; i++)
        {
            if (dotLeft[i] > 0 && dotTarget[i] == d && dotAb[i] == ab)
            {
                slot = i;
                break;
            }
        }
        for (int i = 0; i < MaxDots && slot < 0; i++)
        {
            if (dotLeft[i] <= 0) slot = i;
        }
        if (slot < 0) return;
        dotTarget[slot] = d;
        dotAb[slot] = ab;
        dotSize[slot] = size;
        dotLeft[slot] = ticks;
        dotNext[slot] = now + 1f;
    }

    /// <summary>Healing over time on an ally: a friendly dummy, another player, or the caster. extra shots over extra_seconds.</summary>
    private void AddHot(int ab, EwDummy d, EwPlayerState other, bool onSelf)
    {
        int ticks = Mathf.Max(1, Mathf.RoundToInt(abExtraSeconds[ab]));
        float size = EwCombatMath.HitSize(weaponDamage, power, abExtra[ab] / ticks) * TierPower(ab) * SupportScale();
        if (now < surgeUntil && playerClass >= EwClassData.MENDER) size *= 1.2f;
        int slot = -1;
        for (int i = 0; i < MaxHots; i++)
        {
            if (hotLeft[i] > 0 && hotAb[i] == ab && hotDummy[i] == d && hotOther[i] == other && hotSelf[i] == onSelf)
            {
                slot = i;
                break;
            }
        }
        for (int i = 0; i < MaxHots && slot < 0; i++)
        {
            if (hotLeft[i] <= 0) slot = i;
        }
        if (slot < 0) return;
        hotDummy[slot] = d;
        hotOther[slot] = other;
        hotSelf[slot] = onSelf;
        hotAb[slot] = ab;
        hotSize[slot] = size;
        hotLeft[slot] = ticks;
        hotNext[slot] = now + 1f;
    }

    /// <summary>Once a frame: the ticks of damage and healing over time that are due.</summary>
    private void TickOverTime()
    {
        for (int i = 0; i < MaxDots; i++)
        {
            if (dotLeft[i] <= 0 || now < dotNext[i]) continue;
            EwDummy d = dotTarget[i];
            if (d == null || d.away)
            {
                dotLeft[i] = 0;
                continue;
            }
            dotLeft[i] -= 1;
            dotNext[i] += 1f;
            ticking = true;
            Strike(d, dotAb[i], dotSize[i], false);
            ticking = false;
        }
        for (int i = 0; i < MaxHots; i++)
        {
            if (hotLeft[i] <= 0 || now < hotNext[i]) continue;
            hotLeft[i] -= 1;
            hotNext[i] += 1f;
            int ab = hotAb[i];
            float size = hotSize[i];
            if (hotSelf[i])
            {
                if (downed || health >= maxHealth) continue;
                float restored = Mathf.Min(size, maxHealth - health);
                health += restored;
                fightHealing += restored;
                healingBy[ab] += restored;
                if (enemies != null) enemies._ReportHealing(restored);
                RaidsHealed(restored);
            }
            else if (hotDummy[i] != null)
            {
                ticking = true;
                Mend(hotDummy[i], ab, size);
                ticking = false;
            }
            else if (hotOther[i] != null)
            {
                EwPlayerState other = hotOther[i];
                if (!other._Valid() || other._Downed())
                {
                    hotLeft[i] = 0;
                    continue;
                }
                float given = other._HealFrom(size);
                if (given <= 0f) continue;
                fightHealing += given;
                healingBy[ab] += given;
                if (enemies != null) enemies._ReportHealing(given);
                RaidsHealed(given);
            }
        }
    }

    /// <summary>Ricochet Round: the shot goes on to the two nearest other foes within 8 m of the first, for extra shots each.</summary>
    private int Ricochet(int ab, EwDummy first, float firstSize)
    {
        if (dummies == null || abPower[ab] <= 0f) return 0;
        float size = firstSize * abExtra[ab] / abPower[ab];
        Vector3 centre = first.transform.position;
        EwDummy last = null;
        int hit = 0;
        for (int n = 0; n < 2; n++)
        {
            EwDummy best = null;
            float bestDistance = 64f;
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || d == first || d == last || d.away || d.disposition == EwDummy.Friendly) continue;
                Vector3 p = d.transform.position;
                float dx = p.x - centre.x;
                float dz = p.z - centre.z;
                float distance = dx * dx + dz * dz;
                if (distance > bestDistance) continue;
                best = d;
                bestDistance = distance;
            }
            if (best == null) break;
            Strike(best, ab, size, false);
            last = best;
            hit++;
        }
        return hit;
    }

    /// <summary>A party mark: the foe takes extra more damage from the whole party for extra_seconds. Sent to the others by its place in the list of foes.</summary>
    private void MarkFoe(int ab, EwDummy d)
    {
        if (d == null || d.disposition == EwDummy.Friendly) return;
        float share = abExtra[ab];
        float seconds = abExtraSeconds[ab] * TierScale(ab, EwAbilityTable.TIER_DURATION);
        d.partyMarkUntil = Time.time + seconds;
        d.partyMarkShare = share;
        Say(d.title + " is marked: " + Mathf.RoundToInt(share * 100f).ToString() + "% more damage from the party for " + seconds.ToString("0") + " s");
        if (myState == null || dummies == null) return;
        for (int i = 0; i < dummies.Length; i++)
        {
            if (dummies[i] != d) continue;
            myState._Mark(i, share, seconds);
            break;
        }
    }

    /// <summary>From another player's mark, through the player object.</summary>
    public void _MarkFoe(int index, float share, float seconds)
    {
        if (!ready || dummies == null || index < 0 || index >= dummies.Length || dummies[index] == null) return;
        dummies[index].partyMarkUntil = Time.time + Mathf.Clamp(seconds, 0f, 20f);
        dummies[index].partyMarkShare = Mathf.Clamp(share, 0f, 0.25f);
    }

    /// <summary>Field Dressing, tier 2: allies inside it take 10% less damage. True when the player stands in a landed one.</summary>
    private bool InsideDressing()
    {
        int ab = EwAbilityTable.FIELD_DRESSING;
        if (TierOf(ab) < 2) return false;
        for (int c = 0; c < MaxCasts; c++)
        {
            if (!castUsed[c] || !castLanded[c] || castAbility[c] != ab) continue;
            if (EwGeo.Contains(abShape[ab], Feet(), castOrigin[c], castYaw[c], abA[ab], abB[ab], EwTuning.BODY_RADIUS)) return true;
        }
        return false;
    }

    /// <summary>
    /// The Shade's chance to dodge a hit outright: it tanks by not being hit. Its stance gives
    /// SHADE_DODGE, and SHADE_DODGE_STREAK more for each hit taken since the last dodge, so a run
    /// of bad luck ends itself. Evasion adds its own share for its few seconds. Tiers and Support
    /// Power raise both as they raise a guard. Never more than 90%.
    /// </summary>
    private float DodgeChance()
    {
        if (playerClass != EwClassData.SHADE) return 0f;
        float chance = 0f;
        if (stance) chance += 1f - GuardLets(stanceAb, EwTuning.SHADE_DODGE + dodgeStreak * EwTuning.SHADE_DODGE_STREAK);
        if (now < guardUntil && guardAb == EwAbilityTable.EVASION) chance += 1f - GuardLets(guardAb, guardCut);
        return Mathf.Min(chance, 0.9f);
    }

    /// <summary>A hit that nothing avoids: the end of a full Erasure meter.</summary>
    public void _EnemyHitSure(float raw, int attackerLevel, string attacker, Vector3 from)
    {
        if (!ready) return;
        sureHit = true;
        TakeHit(raw, attackerLevel, attacker, from);
        sureHit = false;
    }

    private void TakeHit(float raw, int attackerLevel, string attacker, Vector3 from)
    {
        if (downed) return;
        float dodge = sureHit ? 0f : DodgeChance();
        if (dodge > 0f && Random.value < dodge)
        {
            dodgeStreak = 0;
            InCombat();
            lastHitTakenAt = now;
            Say(attacker + " missed: dodged");
            if (ui != null) ui._Word(Feet() + Vector3.up * 1.4f, "DODGE", false);
            return;
        }
        // Deflect, on the grid: the hit misses
        float deflect = sureHit ? 0f : gridDeflect;
        if (Has(EwGridData.IRON_WILL) && health < maxHealth * 0.3f) deflect *= 2f;
        if (deflect > 0f && Random.value * 100f < deflect)
        {
            InCombat();
            lastHitTakenAt = now;
            Say(attacker + " missed: deflected");
            if (ui != null) ui._Word(Feet() + Vector3.up * 1.4f, "DEFLECT", false);
            return;
        }
        float dealt = EwCombatMath.AfterArmor(raw, armor, attackerLevel);
        if (gearGuard > 0f) dealt *= 1f - Mathf.Min(gearGuard, EwTuning.GUARD_CAP) * 0.01f;          // Guard from gear
        // the Vanguard's raised blade turns a hit from the front
        if (playerClass == 1 && vanguard != null) dealt *= vanguard._GuardFactor(from);
        bool shade = playerClass == EwClassData.SHADE;
        if (stance && !shade) dealt *= GuardLets(stanceAb, 1f - EwTuning.STANCE_TAKEN);                          // a tank stance. The Shade's dodges instead
        if (now < guardUntil && !(shade && guardAb == EwAbilityTable.EVASION)) dealt *= GuardLets(guardAb, guardCut);     // a guard ability. Evasion dodges instead
        if (shade && stance && dodgeStreak < 5) dodgeStreak += 1;                       // each hit the Shade takes makes the next dodge likelier
        if (playerClass == 1 && now < braceUntil)
        {
            // Brace: less from every side, and each hit taken builds Momentum
            dealt *= GuardLets(EwAbilityTable.BRACE, 1f - EwTuning.BRACE_CUT);
            AddCharge(EwTuning.BRACE_MOMENTUM);
        }
        if (InsideDressing()) dealt *= 0.9f;
        dealt *= 1f - CoverCut();                                                           // a cover field: Kevlar Mist, Steel Curtain and the rest
        if (playerClass == EwClassData.TINKERER) dealt *= 1f - EwTuning.DRONE_WARD;          // the Ward Drone
        dealt *= GridTaken();
        // an ability's barrier takes it first, then the shield takes what Armor and Guard let through, and health takes
        // the rest. A hit that cannot be avoided goes past both
        if (!sureHit && barrier > 0f && now < barrierUntil)
        {
            float soaked = dealt < barrier ? dealt : barrier;
            barrier -= soaked;
            dealt -= soaked;
            fightBlocked += soaked;
        }
        if (!sureHit) dealt = ShieldTakes(dealt);
        lastHitTakenAt = now;
        // Unyielding, on the grid: once a fight, a hit that would down the player leaves 1 health
        if (Has(EwGridData.UNYIELDING) && !unyieldingUsed && health > 1f && health - dealt <= 0f)
        {
            dealt = health - 1f;
            unyieldingUsed = true;
            Say("Unyielding: still standing");
        }
        // a last stand: health cannot fall below 1 while it lasts
        if (now < floorUntil && health - dealt < 1f) dealt = Mathf.Max(0f, health - 1f);
        // Steadfast, on the grid: a hit below half health readies the mobility ability sooner
        if (Has(EwGridData.STEADFAST) && health - dealt < maxHealth * 0.5f && now >= steadfastAt && mobility > 0 && mobility < abilities)
        {
            steadfastAt = now + 6f;
            readyAt[mobility] -= 2f;
        }
        InCombat();
        fightTaken += dealt;
        fightBlocked += raw - dealt;
        health -= dealt;
        if (ui != null) ui._Taken(dealt);
        Say(attacker + " hit you for " + Mathf.RoundToInt(dealt).ToString());
        if (health <= 0f)
        {
            health = 0f;
            downed = true;
            downedUntil = now + EwTuning.DOWNED_SECONDS;
            // in a raid encounter there is no reprint until it is over for everyone in it. Anyone else is reprinted as ever
            raidNet = enemies;
            raidHold = enemies != null ? enemies._RaidPackAt(Feet()) : -1;
            if (raids != null)
            {
                for (int r = 0; r < raids.Length && raidHold < 0; r++)
                {
                    if (raids[r] == null) continue;
                    raidNet = raids[r];
                    raidHold = raids[r]._RaidPackAt(Feet());
                }
            }
            raidHeldAt = now;
            fellAt = me.GetPosition();
            fellFacing = me.GetRotation();
            me.Immobilize(true);          // a downed player stays where they fell, so an ally can find them
            CancelHold();
            CloseWheel(0, false);
            CloseWheel(1, false);
            Disarm(0);
            Disarm(1);
            if (overdrive) EndOverdrive();
            Say(raidHold >= 0 ? "Downed. You are reprinted when the encounter ends, unless an ally revives you first" : "Downed");
        }
    }

    // =====================================================================================
    // abilities
    // =====================================================================================
    private bool Heals(int ab)
    {
        int flags = abFlags[ab];
        if ((flags & EwAbilityTable.FLAG_HEAL) != 0) return true;
        return mending && (flags & EwAbilityTable.FLAG_MEND) != 0;
    }

    /// <summary>True when an arm would fire its weapon attack now: its trigger is held, nothing is picked on it, and it is not busy.</summary>
    private bool ArmFires(int arm)
    {
        if (!held[arm] || armed[arm] > 0) return false;
        if (playerClass == 1) return false;                    // the Vanguard's swings and Arc Shot are EwVanguard's
        if (overheated) return false;                          // the Tinkerer's rifle is venting
        if (channelButton == arm) return false;                // this trigger is holding a stream
        if (holding && holdArm == arm) return false;          // this arm is charging a held shot
        if (now < nextShot[arm]) return false;                // a short breath after it used an ability
        int ab = weaponAttack[arm];
        if (ab <= 0 || abRepeat[ab] <= 0f) return false;
        if (arm == 1 && EwTuning.SECOND_PISTOL_RATE <= 0f) return false;
        return true;
    }

    /// <summary>
    /// The weapon attack: an arm with nothing picked fires it for as long as its trigger is held.
    ///
    /// Both arms share one beat. With one trigger held the pistol fires at its own rate. With
    /// both held the two pistols take turns on a beat twice as fast, so the shots are evenly
    /// spaced whichever trigger was pressed first and whenever the second one joined. A shot
    /// counts as fired on its beat even when the frame it lands on is a little late, so the
    /// spacing never drifts.
    /// </summary>
    private void TickHeld()
    {
        if (downed) return;
        bool main = ArmFires(0);
        bool off = ArmFires(1);
        if (main || off)
        {
            int arm;
            if (main && off) arm = 1 - lastShotArm;           // take turns
            else arm = main ? 0 : 1;
            int ab = weaponAttack[arm];
            float gap = abRepeat[ab];
            if (overdrive && ab == EwAbilityTable.QUICK_DRAW) gap = EwTuning.OVERDRIVE_QUICK_DRAW_REPEAT;
            if (now < hasteUntil) gap /= 1.3f;                // party haste
            float interval = gap;
            if (main && off) interval = gap / (1f + EwTuning.SECOND_PISTOL_RATE);
            else if (arm == 1) interval = gap / EwTuning.SECOND_PISTOL_RATE;

            float due = lastShotAt + interval;
            if (now >= due)
            {
                lastShotAt = (now - due < interval) ? due : now;
                lastShotArm = arm;
                Fired(arm);

                // A shot lands the moment it fires: its telegraph shows for an instant along the aim.
                // It does not flash. The weapon attack fires up to six times a second, and nothing
                // that often may flash.
                int hand = HandOfArm(arm);
                bool heals = Heals(ab);
                Vector3 at = Feet();
                float yaw = AimYaw(hand) + WeaponSpread(ab);
                if (ab == EwAbilityTable.MARKING_DART) lastMarkShotAt = now;
                if (playerClass == EwClassData.WEAVER)
                {
                    // the Weaver's bolt is cast, not shot: its line fills for a moment along the aim, then lands
                    float castFor = now < hasteUntil ? 0.45f / 1.3f : 0.45f;
                    Echo(ab, at, yaw, castFor, 0f, 1f, true, hand, SideOfArm(arm));
                    if (fx != null) fx._Wind(me, ab, arm, castFor, at, yaw, abA[ab], abB[ab]);
                }
                else
                {
                    if (playerClass != EwClassData.MENDER)
                    {
                        int t = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab], at, yaw, abA[ab], abB[ab]);
                        if (t >= 0) telegraphs._LandQuiet(t);
                    }
                    hitSide = SideOfArm(arm);
                    if (playerClass == EwClassData.SHADE && !inVR && ab == EwAbilityTable.CLAW_STRIKE)
                    {
                        // desktop: five claw hits in a row make a combo, and the fifth is Rending Flurry
                        if (now - comboAt > EwTuning.SHADE_COMBO_WINDOW) comboStep = 0;
                        comboStep += 1;
                        comboAt = now;
                        if (comboStep >= 5)
                        {
                            comboStep = 0;
                            int flurry = EwAbilityTable.RENDING_FLURRY;
                            int tf = telegraphs._Show(EwTelegraphs.SOURCE_OWN, abShape[flurry], at, yaw, abA[flurry], abB[flurry]);
                            if (tf >= 0) telegraphs._LandQuiet(tf);
                            Resolve(flurry, at, yaw, 0f, false);
                            if (ui != null) ui._Word(at + Vector3.up * 1.6f + EwGeo.Forward(yaw) * 1.2f, "FLURRY", true);
                        }
                        else
                        {
                            resolveScale = 1f + EwTuning.SHADE_COMBO_STEP * (comboStep - 1);
                            Resolve(ab, at, yaw, 0f, heals);
                            resolveScale = 1f;
                        }
                    }
                    else Resolve(ab, at, yaw, 0f, heals);
                }
            }
        }

        if (holding)
        {
            float full = HoldSeconds(holdAbility);
            telegraphs._Place(holdTelegraph, Feet(), AimYaw(HandOfArm(holdArm)));
            telegraphs._SetFill(holdTelegraph, (now - holdStart) / full);
        }
    }

    private float HoldSeconds(int ab)
    {
        float seconds = (overdrive && ab == EwAbilityTable.LINE_SHOT) ? EwTuning.OVERDRIVE_LINE_SHOT_HOLD : abHold[ab];
        // Steady Hands, a grid keystone: Line Shot holds fill 15% faster
        return seconds;
    }

    /// <summary>
    /// An ability held to charge, such as Line Shot: the telegraph fills while the input is
    /// held, and letting go fires. Its cooldown starts with the shot.
    /// </summary>
    private bool BeginHold(int button, int arm, int ab)
    {
        if (holding) return false;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        holdHeals = Heals(ab);
        holdTelegraph = telegraphs._Show(holdHeals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab],
            Feet(), AimYaw(HandOfArm(arm)), abA[ab], abB[ab]);
        if (holdTelegraph < 0) return false;
        holding = true;
        holdButton = button;
        holdArm = arm;
        holdAbility = ab;
        holdStart = now;
        // it charges at the hand until the trigger is let go
        if (fx != null) fx._Wind(me, ab, arm, 600f, Feet(), AimYaw(HandOfArm(arm)), abA[ab], abB[ab]);
        if (ab == EwAbilityTable.LINE_SHOT) Slow(true);
        return true;
    }

    private void FireHold()
    {
        if (!holding) return;
        holding = false;
        Slow(false);
        if (downed)
        {
            telegraphs._Clear(holdTelegraph);
            holdTelegraph = -1;
            if (fx != null) fx._WindStop(me, holdAbility);
            return;
        }
        readyAt[holdAbility] = Time.time + CooldownOf(holdAbility);
        float heldFor = Mathf.Clamp01((Time.time - holdStart) / HoldSeconds(holdAbility));
        Vector3 at = Feet();
        float yaw = AimYaw(HandOfArm(holdArm));
        telegraphs._Place(holdTelegraph, at, yaw);
        telegraphs._Land(holdTelegraph);
        holdTelegraph = -1;
        nextShot[holdArm] = Time.time + 0.25f;
        FiredHard(holdArm);
        if (heldFor >= 0.5f) Burst(holdAbility, at, yaw, holdHeals);      // only a shot charged at least half way lands with a burst
        hitSide = SideOfArm(holdArm);
        // Dead Centre, a grid keystone: a full-hold Line Shot always lands a critical hit
        sureCrit = false;
        Resolve(holdAbility, at, yaw, heldFor, holdHeals);
        sureCrit = false;
        // Line Shot, tier 4: a full hold fires an echo along the same line 0.5 s later for half damage
        if (holdAbility == EwAbilityTable.LINE_SHOT && TierOf(holdAbility) >= 4 && heldFor >= 0.999f && !holdHeals)
        {
            Echo(holdAbility, at, yaw, 0.5f, 1f, 0.5f, false, HandOfArm(holdArm), hitSide);
        }
    }

    private void CancelHold()
    {
        if (channelAb > 0) EndChannel();
        if (!holding) return;
        holding = false;
        Slow(false);
        telegraphs._Clear(holdTelegraph);
        holdTelegraph = -1;
        if (fx != null) fx._WindStop(me, holdAbility);
    }

    /// <summary>
    /// The Mender's emitters, once a frame: while a trigger is held and nothing is picked on its arm,
    /// that emitter holds its cone in front of the Mender along its aim, and TickHeld lands it on the
    /// weapon's beat. The cone goes when the trigger is let go.
    /// </summary>
    private void TickEmitters()
    {
        for (int arm = 0; arm < Arms; arm++)
        {
            bool on = playerClass == EwClassData.MENDER && held[arm] && armed[arm] == 0 && !downed && !_HandsBusy()
                && weaponAttack[arm] > 0 && channelButton != arm;
            int ab = weaponAttack[arm];
            if (fx != null && ab > 0)
            {
                // the stream pours from the emitter for as long as its cone is held
                if (emitterOn == null) emitterOn = new bool[Arms];
                if (on != emitterOn[arm])
                {
                    emitterOn[arm] = on;
                    fx._Hold(me, ab, arm, on);
                }
            }
            if (on)
            {
                int hand = HandOfArm(arm);
                if (emitTelegraph[arm] < 0) emitTelegraph[arm] = telegraphs._Show(EwTelegraphs.SOURCE_OWN, abShape[ab], Feet(), AimYaw(hand), abA[ab], abB[ab]);
                if (emitTelegraph[arm] >= 0) telegraphs._Place(emitTelegraph[arm], Feet(), AimYaw(hand));
            }
            else if (emitTelegraph[arm] >= 0)
            {
                telegraphs._Clear(emitTelegraph[arm]);
                emitTelegraph[arm] = -1;
            }
        }
    }

    /// <summary>
    /// A stream starts: its telegraph shows in front of the player and stays while the input is held,
    /// landing every repeat seconds for up to hold seconds, as WildStar's Medic channelled Emission.
    /// Its cost is paid at the start and its cooldown starts when it stops.
    /// </summary>
    private bool BeginChannel(int ab, int arm, int button)
    {
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        if (charge < abCost[ab])
        {
            Say(abName[ab] + " needs " + Mathf.RoundToInt(abCost[ab]).ToString() + ResourceWord());
            return false;
        }
        if (channelAb > 0) EndChannel();
        channelAb = ab;
        channelButton = button;
        channelHand = HandOfArm(arm);
        channelSide = SideOfArm(arm);
        channelUntil = now + abHold[ab];
        channelNextTick = now;
        channelTelegraph = telegraphs._Show(Heals(ab) ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab], Feet(), AbilityYaw(ab, channelHand), abA[ab], abB[ab]);
        charge -= abCost[ab];
        readyAt[ab] = now + 600f;                  // until it stops
        return true;
    }

    private void TickChannel()
    {
        if (channelAb <= 0) return;
        int ab = channelAb;
        if (downed || now >= channelUntil)
        {
            EndChannel();
            return;
        }
        float yaw = AbilityYaw(ab, channelHand);
        if (channelTelegraph >= 0) telegraphs._Place(channelTelegraph, Feet(), yaw);
        float gap = abRepeat[ab] > 0.05f ? abRepeat[ab] : 0.3f;
        if (now < hasteUntil) gap /= 1.3f;
        int landed = 0;
        while (now >= channelNextTick && landed < 3)
        {
            channelNextTick += gap;
            landed++;
            hitSide = channelSide;
            fxPulse = true;
            Resolve(ab, Feet(), yaw, 0f, Heals(ab));
            fxPulse = false;
        }
    }

    private void EndChannel()
    {
        int ab = channelAb;
        channelAb = 0;
        channelButton = -1;
        if (channelTelegraph >= 0) telegraphs._Clear(channelTelegraph);
        channelTelegraph = -1;
        if (ab > 0 && ab < abilities) readyAt[ab] = now + CooldownOf(ab);
    }

    /// <summary>An ability with a telegraph that fills and then lands, once or in pulses.</summary>
    private bool BeginCast(int ab, int hand)
    {
        if (abShape[ab] < 0) return false;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        if (charge < abCost[ab])
        {
            Say(abName[ab] + " needs " + Mathf.RoundToInt(abCost[ab]).ToString() + ResourceWord());
            return false;
        }
        int c = -1;
        for (int i = 0; i < MaxCasts; i++)
        {
            if (!castUsed[i])
            {
                c = i;
                break;
            }
        }
        if (c < 0) return false;

        bool heals = Heals(ab);
        bool summon = (abFlags[ab] & EwAbilityTable.FLAG_SUMMON) != 0;
        bool placed = abRange[ab] > 0f && !summon;
        Vector3 at = summon ? SummonSpot(ab, heals, Feet()) : (placed ? PlaceAt(ab, hand) : Feet());
        float yaw = (placed || summon) ? 0f : AbilityYaw(ab, hand);
        // the Weaver's Amplify, and Tapestry, make a line 50% longer and twice as wide
        float sizeA = 1f;
        float sizeB = 1f;
        bool tapestry = playerClass == EwClassData.WEAVER && now < surgeUntil;
        if (abShape[ab] == EwGeo.SHAPE_RECT && (tapestry || (amplifyLeft > 0 && now < amplifyUntil)))
        {
            sizeA = 1.5f;
            sizeB = 2f;
            if (!tapestry) amplifyLeft -= 1;
        }
        int t = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab], at, yaw, abA[ab] * sizeA, abB[ab] * sizeB);
        if (t < 0)
        {
            Say("No telegraph is free");
            return false;
        }
        int pulses = abPulses[ab];
        if (pulses < 1) pulses = 1;
        // Long Dressing, a grid keystone: Field Dressing lasts 2 seconds longer
        float stay = (pulses - 1) * abPulseGap[ab];
        if (abLinger[ab] > stay) stay = abLinger[ab];
        float castTime = abCast[ab] * (Has(EwGridData.QUICK_CAST) ? 0.85f : 1f);      // Quick Cast, on the grid
        if (now < hasteUntil) castTime /= 1.3f;                                          // party haste
        telegraphs._Timed(t, castTime, stay);
        if (fx != null && castTime > 0.05f) fx._Wind(me, ab, ArmOfSide(armSide), castTime, at, yaw, abA[ab] * sizeA, abB[ab] * sizeB);
        // a cast long enough to read is shown to the other players, as an ally's outline or a heal
        if (myState != null && castTime >= EwTuning.ALLY_CAST_MIN) myState._Cast(abShape[ab], heals, at, yaw, abA[ab] * sizeA, abB[ab] * sizeB, castTime);

        // a finisher, Bury the Blade, spends all of it, not only what it costs
        bool finisher = (abFlags[ab] & EwAbilityTable.FLAG_FINISHER) != 0;
        float spent = finisher ? charge : abCost[ab];
        if (playerClass == EwClassData.WEAVER && now < surgeUntil) spent = 0f;     // Tapestry: no Focus spent
        charge -= spent;
        if (Has(EwGridData.RESOURCEFUL) && spent > 0f) charge += spent * 0.1f;     // Resourceful, on the grid
        readyAt[ab] = now + CooldownOf(ab);
        castUsed[c] = true;
        castAbility[c] = ab;
        castTelegraph[c] = t;
        castLandAt[c] = now + castTime;
        castPulsesLeft[c] = pulses;
        castLanded[c] = false;
        castFollows[c] = !placed && !summon;
        castMarked[c] = placed && !heals && MarkedFor(ab);
        castSummon[c] = summon;
        castHeals[c] = heals;
        castHand[c] = hand;
        castSide[c] = armSide;
        castOrigin[c] = at;
        castYaw[c] = yaw;
        castHeld[c] = 0f;
        castScale[c] = 1f;
        // its power column is 1 shot: scaled to FINISHER_HITS hits for each point spent
        if (finisher) castScale[c] = spent;            // a finisher's power is per point spent
        castSize[c * 2] = sizeA;
        castSize[c * 2 + 1] = sizeB;
        if (playerClass == 1 && vanguard != null && pulses > 1) vanguard._Saw(castTime + (pulses - 1) * abPulseGap[ab] + 0.1f);
        if ((abFlags[ab] & EwAbilityTable.FLAG_ECHO) != 0)
        {
            // Twin Weave: the same line again, 0.5 s after it lands, as big as it was
            echoA = sizeA;
            echoB = sizeB;
            Echo(ab, at, yaw, castTime + 0.5f, 0f, 1f, false, hand, armSide);
            echoA = 1f;
            echoB = 1f;
        }
        // Scatter Shot, tier 4: a second cone 0.3 s later while Overdrive is on
        if (ab == EwAbilityTable.SCATTER_SHOT && TierOf(ab) >= 4 && overdrive)
        {
            Echo(ab, at, yaw, abCast[ab] + 0.3f, 0f, 1f, !placed, hand, armSide);
        }
        return true;
    }

    // ---- movement abilities, after WildStar's classes ----

    /// <summary>
    /// A movement ability: carries the player range metres the way they aim, backwards with the back
    /// flag, or to the nearest foe with seek. A rect shape covers the path from where the player
    /// stood; any other shape lands where they land, or where they stood when they go back. It uses
    /// no dash charge, and its guard or stealth starts at once. A wall stops it short.
    /// </summary>
    private bool Move(int ab, int arm)
    {
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return false;
        }
        if (charge < abCost[ab])
        {
            Say(abName[ab] + " needs " + abCost[ab].ToString("0.##") + ResourceWord());
            return false;
        }
        int flags = abFlags[ab];
        bool back = (flags & EwAbilityTable.FLAG_BACK) != 0;
        int hand = HandOfArm(arm);
        float yaw = AimYaw(hand);
        Vector3 start = Feet();
        Vector3 way = EwGeo.Forward(yaw);
        if (back) way = -way;
        float reach = abRange[ab];
        Vector3 landing = start + way * reach;
        if ((flags & EwAbilityTable.FLAG_SEEK) != 0)
        {
            EwDummy prey = NearestFoe(start, reach);
            if (prey == null)
            {
                Say(abName[ab] + ": no foe within " + reach.ToString("0") + " m");
                return false;
            }
            Vector3 to = prey.transform.position - start;
            to.y = 0f;
            float stop = Mathf.Max(0f, to.magnitude - prey.radius - EwTuning.BODY_RADIUS);
            if (to.sqrMagnitude > 0.0001f) way = to.normalized;
            landing = start + way * stop;
            yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }
        landing = ClearPath(start, landing);
        landing.y = GroundHeight(landing, start.y);

        charge -= abCost[ab];
        if (abGain[ab] > 0f) AddCharge(abGain[ab]);
        readyAt[ab] = now + CooldownOf(ab);
        if (motion != null) motion._Cut();

        FxMove(ab, arm, start, landing);
        Vector3 trip = landing - start;
        trip.y = 0f;
        float takes = 0f;
        if (smoothDash && EwTuning.LEAP_SPEED > 0.1f && trip.magnitude > 0.1f)
        {
            // the smooth style carries the player at a leap's speed; a blink is instant
            takes = trip.magnitude / EwTuning.LEAP_SPEED;
            dashUntil = now + takes;
            dashVelocity = trip / takes;
            dashFromDanger = false;
        }
        else me.TeleportTo(landing, me.GetRotation());

        if (abShape[ab] >= 0)
        {
            bool fromStart = back || abShape[ab] == EwGeo.SHAPE_RECT;
            echoHeals = Heals(ab);
            echoPulses = abPulses[ab];
            Echo(ab, fromStart ? start : landing, yaw, fromStart ? 0.05f : takes + 0.05f, 0f, 1f, false, hand, SideOfArm(arm));
            echoHeals = false;
            echoPulses = 1;
        }
        if ((flags & EwAbilityTable.FLAG_GUARD) != 0)
        {
            guardAb = ab;
            guardCut = abA[ab];
            guardUntil = now + abB[ab];
        }
        if ((flags & EwAbilityTable.FLAG_STEALTH) != 0) stealthed = true;
        return true;
    }

    /// <summary>Where a move ends if a wall is in the way: short of it, by the body's width.</summary>
    private Vector3 ClearPath(Vector3 start, Vector3 landing)
    {
        Vector3 from = start + Vector3.up;
        Vector3 d = landing - start;
        d.y = 0f;
        float length = d.magnitude;
        if (length < 0.01f) return landing;
        Vector3 along = d / length;
        RaycastHit hit;
        if (Physics.Raycast(from, along, out hit, length, groundLayers, QueryTriggerInteraction.Ignore))
        {
            return start + along * Mathf.Max(0f, hit.distance - EwTuning.BODY_RADIUS - 0.2f);
        }
        return landing;
    }

    /// <summary>The nearest foe within reach on the map, or null.</summary>
    private EwDummy NearestFoe(Vector3 at, float reach)
    {
        if (dummies == null) return null;
        EwDummy best = null;
        float bestDistance = reach * reach;
        for (int i = 0; i < dummies.Length; i++)
        {
            EwDummy d = dummies[i];
            if (d == null || d.away || d.disposition == EwDummy.Friendly || !d.gameObject.activeInHierarchy) continue;
            Vector3 p = d.transform.position;
            float dx = p.x - at.x;
            float dz = p.z - at.z;
            float distance = dx * dx + dz * dz;
            if (distance <= bestDistance)
            {
                best = d;
                bestDistance = distance;
            }
        }
        return best;
    }

    // ---- the Tinkerer's bots ----

    /// <summary>Where a summoned bot lands its next pulse: beside the Tinkerer for a heal, else the mark in reach, else the nearest foe in reach, else where it was.</summary>
    private Vector3 SummonSpot(int ab, bool heals, Vector3 fallback)
    {
        Vector3 feet = Feet();
        if (heals) return feet;
        float reach = abRange[ab];
        if (MarkLive())
        {
            Vector3 m = MarkSpot();
            float mx = m.x - feet.x;
            float mz = m.z - feet.z;
            if (mx * mx + mz * mz <= reach * reach) return m;
        }
        EwDummy d = NearestFoe(feet, reach);
        if (d != null)
        {
            Vector3 p = d.transform.position;
            p.y = GroundHeight(p, feet.y);
            return p;
        }
        return fallback;
    }

    /// <summary>
    /// The Tinkerer's bots fly: two passive drones over the shoulders whenever the class is a
    /// Tinkerer (the Spark Drone and the Ward Drone, whose buffs are in ClassDamage and TakeHit),
    /// and one summoned bot for each summon cast, over what it is hitting or over the Tinkerer.
    /// </summary>
    private void TickBots(float dt)
    {
        if (tinkerBots == null) return;
        bool tinker = playerClass == EwClassData.TINKERER;
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        float yaw = head.rotation.eulerAngles.y;
        Quaternion facing = Quaternion.Euler(0f, yaw, 0f);
        float ease = 1f - Mathf.Exp(-8f * dt);
        for (int i = 0; i < 2 && i < tinkerBots.Length; i++)
        {
            Transform bot = tinkerBots[i];
            if (bot == null) continue;
            if (bot.gameObject.activeSelf != tinker) bot.gameObject.SetActive(tinker);
            if (!tinker) continue;
            float side = i == 0 ? 1f : -1f;
            Vector3 goal = head.position + facing * new Vector3(0.55f * side, 0.2f + 0.05f * Mathf.Sin(now * 2f + i * 1.7f), -0.3f);
            bot.position = Vector3.Lerp(bot.position, goal, ease);
            bot.rotation = facing;
        }
        int k = 2;
        for (int c = 0; c < MaxCasts; c++)
        {
            if (k >= tinkerBots.Length) break;
            if (!castUsed[c] || !castSummon[c]) continue;
            Transform bot = tinkerBots[k];
            k++;
            if (bot == null) continue;
            if (!bot.gameObject.activeSelf)
            {
                bot.gameObject.SetActive(true);
                bot.position = head.position + Vector3.up * 0.4f;
            }
            Vector3 goal = castHeals[c] ? head.position + Vector3.up * 0.6f : castOrigin[c] + Vector3.up * 2.5f;
            bot.position = Vector3.MoveTowards(bot.position, goal, 14f * dt);
            Vector3 look = castOrigin[c] - bot.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) bot.rotation = Quaternion.LookRotation(look.normalized);
        }
        while (k < tinkerBots.Length)
        {
            if (tinkerBots[k] != null && tinkerBots[k].gameObject.activeSelf) tinkerBots[k].gameObject.SetActive(false);
            k++;
        }
    }

    // ---- the Effects page ----

    private int Effect(int n, string[] names, string[] words, float[] left, bool[] harmful, int[] source, string name, string what, float seconds, bool bad, int ab)
    {
        if (n >= names.Length) return n;
        names[n] = name;
        words[n] = what;
        left[n] = seconds;
        harmful[n] = bad;
        source[n] = ab;
        return n + 1;
    }

    /// <summary>
    /// What is on the player now, for the tablet's Effects page: debuffs first, then buffs. Each has
    /// a name, a line on what it does, the seconds left (below 0 for none) and the ability it came
    /// from (0 for none). Returns how many were written, at most the arrays' length.
    /// </summary>
    public int _Effects(string[] names, string[] words, float[] left, bool[] harmful, int[] source)
    {
        int n = 0;
        if (names == null || words == null || left == null || harmful == null || source == null) return 0;
        if (downed) n = Effect(n, names, words, left, harmful, source, "DOWNED", _RaidHeld() ? "Held by the raid encounter. An ally can revive you; otherwise you are reprinted when it ends for everyone in it." : "Out of the fight until an ally revives you or you get back up.", _RaidHeld() ? 0f : downedUntil - now, true, 0);
        if (playerClass == EwClassData.TINKERER && overheated)
            n = Effect(n, names, words, left, harmful, source, "OVERHEATED", "The rifle and everything that builds Heat are stopped. Heat drops to 60 when it ends.", overheatUntil - now, true, weaponAttack[0]);
        if (now < burnedOutUntil && now >= hasteUntil)
            n = Effect(n, names, words, left, harmful, source, "BURNED OUT", "No party haste can reach you until it wears off.", burnedOutUntil - now, true, hasteAb);

        // what the raid bosses leave on a player, from whichever manager's boss left it
        EwEnemies marks = enemies;
        if (raids != null)
        {
            for (int r = 0; r < raids.Length; r++)
            {
                if (raids[r] != null && (marks == null || raids[r]._Shredded() + raids[r]._Feedback() > marks._Shredded() + marks._Feedback())) marks = raids[r];
            }
        }
        if (marks != null)
        {
            int shredded = marks._Shredded();
            if (shredded > 0)
                n = Effect(n, names, words, left, harmful, source, "SHREDDED X" + shredded.ToString(), "The next Reap hits you " + Mathf.RoundToInt(shredded * EwTuning.SUNDER_STEP * 100f).ToString() + "% harder. Let another tank take it.", marks._ShreddedLeft(), true, 0);
            int feedback = marks._Feedback();
            if (feedback > 0)
                n = Effect(n, names, words, left, harmful, source, "FEEDBACK X" + feedback.ToString(), "You take " + Mathf.RoundToInt(feedback * EwTuning.FEEDBACK_STEP * 100f).ToString() + "% more damage. Fifteen seconds on the Print Floor clears it.", -1f, true, 0);
        }

        if (barrier > 0f && now < barrierUntil)
            n = Effect(n, names, words, left, harmful, source, "BARRIER", "Absorbs the next " + Mathf.RoundToInt(barrier).ToString() + " damage.", barrierUntil - now, false, barrierAb);
        if (now < floorUntil)
            n = Effect(n, names, words, left, harmful, source, "LAST STAND", "Your health cannot fall below 1.", floorUntil - now, false, guardAb);
        float cover = CoverCut();
        if (cover > 0f)
            n = Effect(n, names, words, left, harmful, source, "COVER", Mathf.RoundToInt(cover * 100f).ToString() + "% less damage while you stand in the field.", -1f, false, 0);
        if (now < guardUntil && guardAb > 0)
            n = Effect(n, names, words, left, harmful, source, abName[guardAb].ToUpper(), Mathf.RoundToInt((1f - GuardLets(guardAb, guardCut)) * 100f).ToString() + (playerClass == EwClassData.SHADE && guardAb == EwAbilityTable.EVASION ? "% chance to dodge every hit." : "% less damage from everything."), guardUntil - now, false, guardAb);
        if (playerClass == 1 && now < braceUntil)
            n = Effect(n, names, words, left, harmful, source, "BRACE", Mathf.RoundToInt((1f - GuardLets(EwAbilityTable.BRACE, 1f - EwTuning.BRACE_CUT)) * 100f).ToString() + "% less damage from every side. Each hit taken builds Momentum.", braceUntil - now, false, EwAbilityTable.BRACE);
        if (stance && stanceAb > 0)
            n = Effect(n, names, words, left, harmful, source, abName[stanceAb].ToUpper(), playerClass == EwClassData.SHADE
                ? "The dodge stance: " + Mathf.RoundToInt(DodgeChance() * 100f).ToString() + "% chance to dodge a hit, more after each hit taken, 10% less dealt."
                : "The tank stance: " + Mathf.RoundToInt((1f - GuardLets(stanceAb, 1f - EwTuning.STANCE_TAKEN)) * 100f).ToString() + "% less damage taken, 10% less dealt.", -1f, false, stanceAb);
        if (playerClass == EwClassData.TINKERER)
        {
            n = Effect(n, names, words, left, harmful, source, "SPARK DRONE", Mathf.RoundToInt(EwTuning.DRONE_DAMAGE * 100f).ToString() + "% more damage while it flies with you.", -1f, false, 0);
            n = Effect(n, names, words, left, harmful, source, "WARD DRONE", Mathf.RoundToInt(EwTuning.DRONE_WARD * 100f).ToString() + "% less damage taken while it flies with you.", -1f, false, 0);
        }
        if (now < surgeUntil && playerClass >= EwClassData.MENDER)
            n = Effect(n, names, words, left, harmful, source, abName[signature].ToUpper(), "20% more damage and healing.", surgeUntil - now, false, signature);
        if (playerClass == 1 && now < redlineUntil)
            n = Effect(n, names, words, left, harmful, source, "REDLINE", "Swings 30% harder, Momentum twice as fast, no overheating.", redlineUntil - now, false, EwAbilityTable.REDLINE);
        if (overdrive) n = Effect(n, names, words, left, harmful, source, "OVERDRIVE", "Quick Draw fires faster while Charge drains.", -1f, false, EwAbilityTable.OVERDRIVE);
        if (mending) n = Effect(n, names, words, left, harmful, source, "MENDING ROUNDS", "Your shots heal allies and pass through foes.", -1f, false, EwAbilityTable.MENDING_ROUNDS);
        if (now < hasteUntil)
            n = Effect(n, names, words, left, harmful, source, hasteAb > 0 ? abName[hasteAb].ToUpper() : "HASTE", "Casts, shots and cooldowns 30% faster.", hasteUntil - now, false, hasteAb);
        if (amplifyLeft > 0 && now < amplifyUntil)
            n = Effect(n, names, words, left, harmful, source, "AMPLIFY", amplifyLeft.ToString() + (amplifyLeft == 1 ? " line" : " lines") + " left, 50% longer and twice as wide.", amplifyUntil - now, false, EwAbilityTable.AMPLIFY);
        if (stealthed) n = Effect(n, names, words, left, harmful, source, "STEALTH", "Unseen until your next attack.", -1f, false, 0);
        if (playerClass == 1 && now < ripcordUntil)
            n = Effect(n, names, words, left, harmful, source, "RIPCORD", "Your next swing counts as full.", ripcordUntil - now, false, EwAbilityTable.RIPCORD);
        if (Has(EwGridData.BATTLE_TRANCE) && now < supportBoostUntil)
            n = Effect(n, names, words, left, harmful, source, "BATTLE TRANCE", "Support abilities 10% stronger, after an assault ability.", supportBoostUntil - now, false, 0);
        if (Has(EwGridData.BATTLE_TRANCE) && now < assaultBoostUntil)
            n = Effect(n, names, words, left, harmful, source, "BATTLE TRANCE", "Assault abilities 10% stronger, after a support ability.", assaultBoostUntil - now, false, 0);
        if (Has(EwGridData.OPENING) && now < openingUntil)
            n = Effect(n, names, words, left, harmful, source, "OPENING", "15% more damage after breaking a cast.", openingUntil - now, false, 0);
        if (Has(EwGridData.HIT_AND_RUN) && now < hitRunUntil)
            n = Effect(n, names, words, left, harmful, source, "HIT AND RUN", "15% more damage after a dash or a movement ability.", hitRunUntil - now, false, 0);
        if (Has(EwGridData.GUARDIAN) && now < guardianUntil)
            n = Effect(n, names, words, left, harmful, source, "GUARDIAN x" + guardianStacks.ToString(), (5 * guardianStacks).ToString() + "% less damage taken, after support abilities.", guardianUntil - now, false, 0);
        return n;
    }

    private void TickCasts()
    {
        for (int c = 0; c < MaxCasts; c++)
        {
            if (!castUsed[c]) continue;
            int ab = castAbility[c];
            if (castMarked[c] && MarkLive())
            {
                // a bot sent to the mark keeps after it
                castOrigin[c] = MarkSpot();
                telegraphs._Place(castTelegraph[c], castOrigin[c], 0f);
            }
            if (castSummon[c] && !downed)
            {
                // a summoned bot fights at the mark, or the nearest foe, or beside the Tinkerer when it heals
                castOrigin[c] = SummonSpot(ab, castHeals[c], castOrigin[c]);
                telegraphs._Place(castTelegraph[c], castOrigin[c], 0f);
            }
            if (castFollows[c] && !castLanded[c] && !downed)
            {
                // a shape at the caster follows the caster and the aim until it lands
                castOrigin[c] = Feet();
                castYaw[c] = AbilityYaw(ab, castHand[c]);
                telegraphs._Place(castTelegraph[c], castOrigin[c], castYaw[c]);
            }
            if (now < castLandAt[c]) continue;

            bool again = castLanded[c];
            if (again) telegraphs._Pulse(castTelegraph[c]);
            castLanded[c] = true;
            Burst(ab, castOrigin[c], castYaw[c], castHeals[c]);
            hitSide = castSide[c];
            resolveEcho = castScale[c] < 0f;
            resolveScale = resolveEcho ? -castScale[c] : castScale[c];
            resolveA = castSize[c * 2] > 0f ? castSize[c * 2] : 1f;
            resolveB = castSize[c * 2 + 1] > 0f ? castSize[c * 2 + 1] : 1f;
            // Barrage, tier 4: the last pulse hits for 9 shots
            if (ab == EwAbilityTable.BARRAGE && TierOf(ab) >= 4 && castPulsesLeft[c] == 1 && abPower[ab] > 0f) resolveScale = 9f / abPower[ab];
            // the first landing shows the whole ability and what stays; a later one is a pulse
            fxPulse = again;
            fxStay = (castPulsesLeft[c] - 1) * abPulseGap[ab];
            if (abLinger[ab] > fxStay) fxStay = abLinger[ab];
            Resolve(ab, castOrigin[c], castYaw[c], castHeld[c], castHeals[c]);
            fxPulse = false;
            fxStay = 0f;
            resolveScale = 1f;
            resolveEcho = false;
            resolveA = 1f;
            resolveB = 1f;
            castPulsesLeft[c] = castPulsesLeft[c] - 1;
            if (castPulsesLeft[c] > 0) castLandAt[c] = castLandAt[c] + abPulseGap[ab];
            else
            {
                castUsed[c] = false;
                // Field Dressing, tier 4: it ends with a burst that heals 3 shots
                if (ab == EwAbilityTable.FIELD_DRESSING && TierOf(ab) >= 4 && abPower[ab] > 0f)
                {
                    resolveScale = 3f / abPower[ab];
                    Burst(ab, castOrigin[c], castYaw[c], true);
                    fxPulse = true;
                    Resolve(ab, castOrigin[c], castYaw[c], 0f, true);
                    fxPulse = false;
                    resolveScale = 1f;
                }
            }
        }
    }

    /// <summary>
    /// An ability lands: finds what is inside its shape, on the map, and applies it.
    /// heldFor is 0 for a tap and 1 for a full hold. Returns how many targets it reached.
    /// </summary>
    private int Resolve(int ab, Vector3 at, float yaw, float heldFor, bool heals)
    {
        FxLand(ab, at, yaw, heals);
        if (!resolveEcho && (abFlags[ab] & (EwAbilityTable.FLAG_BARRIER | EwAbilityTable.FLAG_COVER)) != 0) Protect(ab, at, yaw);
        int mode = abHits[ab];
        if (mode == EwAbilityTable.HITS_NONE || dummies == null) return 0;
        // Line Shot, tier 2: it pierces every enemy in the line
        if (ab == EwAbilityTable.LINE_SHOT && TierOf(ab) >= 2 && !heals) mode = EwAbilityTable.HITS_ALL;
        int shape = abShape[ab];
        float a = abA[ab] * resolveA;
        float b = abB[ab] * resolveB;
        float size = EwCombatMath.HitSize(weaponDamage, power, EwCombatMath.Held(abPower[ab], abPowerFull[ab], heldFor));
        // tiers 1 and 3; a mending shot takes Mending Rounds' tiers
        int tiered = (heals && mending && (abFlags[ab] & EwAbilityTable.FLAG_MEND) != 0) ? EwAbilityTable.MENDING_ROUNDS : ab;
        size *= TierPower(tiered) * resolveScale;
        size *= heals ? SupportScale() : gridDamage;      // the grid: Support Power for heals, Assault Power for damage
        if (heals && now < surgeUntil && playerClass >= EwClassData.MENDER) size *= 1.2f;
        if (!heals && stance) size *= EwTuning.STANCE_DEALT;      // a tank stance
        bool interrupts = (abFlags[ab] & EwAbilityTable.FLAG_INTERRUPT) != 0;
        int reached = 0;

        if (heals)
        {
            // a heal passes through enemies and reaches every ally in the shape, the caster included
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || d.away || d.disposition != EwDummy.Friendly) continue;
                if (!EwGeo.Contains(shape, d.transform.position, at, yaw, a, b, d.radius)) continue;
                Mend(d, ab, size);
                if ((abFlags[ab] & EwAbilityTable.FLAG_HOT) != 0) AddHot(ab, d, null, false);
                reached++;
            }
            // and every other player in the shape: the healer works it out and the healed player's own client applies it
            for (int k = 0; k < rosterCount; k++)
            {
                EwPlayerState other = roster[k];
                if (other == null || other == myState || !other._Valid() || other._Downed()) continue;
                Vector3 spot = other._Position();
                if (!EwGeo.Contains(shape, spot, at, yaw, a, b, EwTuning.BODY_RADIUS)) continue;
                if ((abFlags[ab] & EwAbilityTable.FLAG_HOT) != 0) AddHot(ab, null, other, false);
                float given = other._HealFrom(size);
                reached++;
                if (given <= 0f) continue;
                if (ui != null) ui._Healed(spot, given, false);
                if (fx != null) fx._Hit(ab, spot + Vector3.up, true);
                InCombat();
                fightHealing += given;
                healingBy[ab] += given;
                if (enemies != null) enemies._ReportHealing(given);
                RaidsHealed(given);
            }
            // The caster is healed by a heal that is placed or that surrounds them, not by a
            // line or a cone that starts at their own feet.
            bool around = abRange[ab] > 0f || shape == EwGeo.SHAPE_CIRCLE || shape == EwGeo.SHAPE_RING;
            if (around && !downed && (abFlags[ab] & EwAbilityTable.FLAG_HOT) != 0
                && EwGeo.Contains(shape, Feet(), at, yaw, a, b, EwTuning.BODY_RADIUS)) AddHot(ab, null, null, true);
            if (around && !downed && health < maxHealth && size > 0f
                && EwGeo.Contains(shape, Feet(), at, yaw, a, b, EwTuning.BODY_RADIUS))
            {
                float room = maxHealth - health;
                float restored = size < room ? size : room;
                health += restored;
                if (fx != null) fx._Hit(ab, Feet() + Vector3.up, true);
                InCombat();
                fightHealing += restored;
                healingBy[ab] += restored;
                if (enemies != null) enemies._ReportHealing(restored);
                RaidsHealed(restored);
                reached++;
            }
        }
        else if (mode == EwAbilityTable.HITS_FIRST)
        {
            EwDummy nearest = null;
            float best = 0f;
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || d.away || d.disposition == EwDummy.Friendly) continue;
                Vector3 p = d.transform.position;
                if (!EwGeo.Contains(shape, p, at, yaw, a, b, d.radius)) continue;
                float dx = p.x - at.x;
                float dz = p.z - at.z;
                float distance = dx * dx + dz * dz;
                if (nearest == null || distance < best)
                {
                    nearest = d;
                    best = distance;
                }
            }
            if (nearest != null)
            {
                Strike(nearest, ab, size, interrupts);
                reached = 1;
                if ((abFlags[ab] & EwAbilityTable.FLAG_RICOCHET) != 0 && !resolveEcho) reached += Ricochet(ab, nearest, size);
            }
        }
        else
        {
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || d.away || d.disposition == EwDummy.Friendly) continue;
                if (!EwGeo.Contains(shape, d.transform.position, at, yaw, a, b, d.radius)) continue;
                Strike(d, ab, size, interrupts);
                reached++;
            }
        }

        if (reached > 0 && !resolveEcho)
        {
            float gain = EwCombatMath.Held(abGain[ab], abGainFull[ab], heldFor);
            if (gain > 0f) AddCharge(gain);
        }
        return reached;
    }

    /// <summary>
    /// Where combat text starts on a target, as the point the display adds 1.7 m to. Only the local
    /// player's own hits and heals make combat text; nobody else's, even once parties are synced.
    /// </summary>
    private Vector3 TextAt(EwDummy d)
    {
        return d.transform.position + Vector3.up * (d._TextHeight() - 1.7f);
    }

    private void Strike(EwDummy d, int ab, float size, bool interrupts)
    {
        int flags = abFlags[ab];
        if (quests != null && !ticking) quests._Used(ab, true);
        if (ab == EwAbilityTable.MARKING_DART) Mark(d);
        // Bury the Blade: double on an Exposed foe or one low on health
        if ((flags & EwAbilityTable.FLAG_FINISHER) != 0
            && (Time.time < d.exposedUntil || (d.maxHealth > 0f && d.health < d.maxHealth * FinisherLow()))) size *= 2f;
        // Deadeye: half as much again to a foe below 30% health
        if (ab == EwAbilityTable.DEADEYE && d.maxHealth > 0f && d.health < d.maxHealth * 0.3f) size *= 1.5f;
        // a party mark: the whole party deals more to it
        if (Time.time < d.partyMarkUntil) size *= 1f + d.partyMarkShare;
        if (size > 0f)
        {
            size *= AmpDamage(ab, d) * ClassDamage(ab, d);
            // out of stealth every hit is a critical one, as the Stalker's Lethal stealth made it
            bool crit = sureCrit || stealthed || Random.value * 100f < precision + gridCrit;
            if (stealthed)
            {
                stealthed = false;
                vanishReadyAt = now + 20f;
                Say("Out of stealth");
            }
            if (crit)
            {
                size *= 1f + EwTuning.CRIT_BONUS + gridSeverity;
                if (Has(EwGridData.PINPOINT) && Time.time < d.exposedUntil) size *= 1.2f;
            }
            float dealt = d._Hit(size, level, crit, gridPierce);
            fightDamage += dealt;
            damageBy[ab] += dealt;
            if (ui != null)
            {
                ui._Hit(TextAt(d), dealt, crit, hitSide, d.maxHealth > 0f ? dealt / d.maxHealth : 0f);
            }
            GridOnHit(dealt, crit);
        }
        FxHit(ab, d, false);
        InCombat();
        if (!ticking && (flags & EwAbilityTable.FLAG_DOT) != 0) AddDot(ab, d);
        if (!ticking && (flags & EwAbilityTable.FLAG_MARK) != 0) MarkFoe(ab, d);
        if ((flags & EwAbilityTable.FLAG_TAUNT) != 0)
        {
            // Challenge Flare. There is no threat table yet, so a taunted dummy is provoked and fights back
            float taunt = EwTuning.TAUNT_SECONDS * TierScale(ab, EwAbilityTable.TIER_DURATION);
            d._Taunt(taunt);
            if (ui != null) ui._Word(TextAt(d), "TAUNTED", true);
            Say(d.title + " is taunted for " + taunt.ToString("0.#") + " s");
        }
        if (interrupts)
        {
            int result = d._Interrupt();
            if (result == 0) Say("Nothing to interrupt");
            else if (result == 1) Say("Armor pip removed");
            else Say("Cast broken: " + d.title + " is Exposed");
            if (ui != null && result == 1) ui._Word(TextAt(d), "ARMOR -1", false);
            if (ui != null && result == 2) ui._Word(TextAt(d), "EXPOSED!", true);
            if (result == 2) GridOnBreak(d, ab);
            if (result == 2 && ab == EwAbilityTable.JOLT_ROUND)
            {
                // Jolt Round, tier 2: breaking a cast returns 30 Charge; tier 4: it also resets the cooldown
                if (TierOf(ab) >= 2) AddCharge(30f);
                if (TierOf(ab) >= 4) readyAt[ab] = now;
            }
        }
    }

    private void Mend(EwDummy d, int ab, float size)
    {
        if (quests != null && !ticking) quests._Used(ab, false);
        bool crit = sureCrit || Random.value * 100f < precision + gridCrit;
        if (crit) size *= 1f + EwTuning.CRIT_BONUS + gridSeverity;
        float restored = d._Heal(size);
        if (restored <= 0f) return;
        if (ui != null) ui._Healed(TextAt(d), restored, crit);
        FxHit(ab, d, true);
        InCombat();
        fightHealing += restored;
        healingBy[ab] += restored;
        if (enemies != null) enemies._ReportHealing(restored);
        RaidsHealed(restored);
    }

    // =====================================================================================
    // the passive grid
    // =====================================================================================
    private void GridArrays()
    {
        if (ampRanks == null || ampRanks.Length != EwGridData.Classes * EwGridData.Count) ampRanks = new int[EwGridData.Classes * EwGridData.Count];
        if (amp == null || amp.Length != EwGridData.Count) amp = new int[EwGridData.Count];
    }

    /// <summary>A node's ranks for the class in play: 0 to 3 for a stat node, 0 or 1 for an AMP.</summary>
    private int Amp(int node)
    {
        if (amp == null || node < 0 || node >= amp.Length) return 0;
        return amp[node];
    }

    private bool Has(int node)
    {
        return Amp(node) > 0;
    }

    /// <summary>For EwVanguard and the tablet: whether the class in play owns a node.</summary>
    public bool _HasAmp(int node)
    {
        return Has(node);
    }

    /// <summary>
    /// The tablet sets a class's grid, whether or not that class is in play: 0 the Gunslinger, 1
    /// the Vanguard. ranks holds each node's ranks, as EwGridData numbers them. Every class has
    /// the same grid and spends its own points on it; the class in play's counts.
    /// </summary>
    public void _SetClassAmps(int cls, int[] ranks)
    {
        GridArrays();
        int c = Mathf.Clamp(cls, 0, EwGridData.Classes - 1);
        for (int i = 0; i < EwGridData.Count; i++)
        {
            int r = ranks != null && i < ranks.Length ? ranks[i] : 0;
            ampRanks[c * EwGridData.Count + i] = Mathf.Clamp(r, 0, 3);
        }
        if (c == playerClass) ApplyGrid();
    }

    /// <summary>The class in play's grid takes effect: the stat nodes' totals. The AMPs are read where they act.</summary>
    private void ApplyGrid()
    {
        GridArrays();
        if (baseHealth <= 0f) baseHealth = maxHealth;
        int c = Mathf.Clamp(playerClass, 0, EwGridData.Classes - 1);
        for (int i = 0; i < EwGridData.Count; i++) amp[i] = ampRanks[c * EwGridData.Count + i];
        gridDamagePercent = 2f * Amp(EwGridData.ASSAULT_POWER);
        gridHealingPercent = 2f * Amp(EwGridData.SUPPORT_POWER);
        gridHealthPercent = 2f * Amp(EwGridData.VITALITY);
        gridDamage = 1f + gridDamagePercent / 100f;
        gridHealing = 1f + gridHealingPercent / 100f;
        gridCrit = 1.5f * Amp(EwGridData.CRITICAL_HIT);
        gridSeverity = 0.05f * Amp(EwGridData.CRITICAL_SEVERITY);
        gridDeflect = 1.5f * Amp(EwGridData.DEFLECT);
        gridTaken = 1f - 0.015f * Amp(EwGridData.TOUGHNESS);
        gridCooldown = 1f - 0.03f * Amp(EwGridData.COOLDOWNS);
        gridDash = 1f + 0.06f * Amp(EwGridData.DASH_REGEN);
        gridRegen = 1f + 0.15f * Amp(EwGridData.RECOVERY);
        gridLifesteal = 0.01f * Amp(EwGridData.LIFESTEAL);
        gridFlow = 3f * Amp(EwGridData.FLOW);
        gridPierce = 0.08f * Amp(EwGridData.ARMOR_PIERCE);
        gridOpportunist = 0.03f * Amp(EwGridData.OPPORTUNIST);
        gridExposure = 0.08f * Amp(EwGridData.EXPOSURE);
        // more health keeps the same share of it
        float share = maxHealth > 0f ? health / maxHealth : 1f;
        maxHealth = baseHealth * (1f + gridHealthPercent / 100f);
        if (!downed) health = share * maxHealth;
    }

    /// <summary>What the grid's stat nodes add, in percent: 0 damage, 1 support power, 2 health.</summary>
    public float _GridPercent(int which)
    {
        if (which == 0) return gridDamagePercent;
        if (which == 1) return gridHealingPercent;
        return gridHealthPercent;
    }

    /// <summary>Support Power, with Holdfast below 40% health and Battle Trance after an assault ability.</summary>
    private float SupportScale()
    {
        float k = gridHealing;
        if (Has(EwGridData.HOLDFAST) && maxHealth > 0f && health < maxHealth * 0.4f) k *= 1.2f;
        if (Has(EwGridData.BATTLE_TRANCE) && now < supportBoostUntil) k *= 1.1f;
        return k;
    }

    /// <summary>The AMPs that change a hit on a foe, by what the ability is and the state of the foe and the player.</summary>
    private float AmpDamage(int ab, EwDummy d)
    {
        float k = 1f;
        if (ab > 0 && ab < abilities)
        {
            int g = abGroup[ab];
            if (g != 0)
            {
                if (Has(EwGridData.BUILDERS_RHYTHM) && abGain[ab] > 0f && abCost[ab] <= 0f) k *= 1.1f;
                if (Has(EwGridData.SPENDERS_EDGE) && abCost[ab] > 0f) k *= 1.1f;
                if (Has(EwGridData.HEAVY_HITTER) && abCooldown[ab] >= 30f) k *= 1.15f;
            }
            if (g == GroupAssault && Has(EwGridData.BATTLE_TRANCE) && now < assaultBoostUntil) k *= 1.1f;
            if (g == GroupSupport) k *= SupportScale();
        }
        if (Has(EwGridData.EXECUTIONER) && d.maxHealth > 0f && d.health < d.maxHealth * 0.3f) k *= 1.15f;
        if (Time.time < d.exposedUntil) k *= 1f + gridOpportunist;
        if (Has(EwGridData.OPENING) && now < openingUntil) k *= 1.15f;
        if (Has(EwGridData.HIT_AND_RUN) && now < hitRunUntil) k *= 1.15f;
        if (Has(EwGridData.EQUILIBRIUM) && charge >= 30f && charge <= 70f) k *= 1.08f;
        return k;
    }

    /// <summary>After a hit lands: Lifesteal, Bloodbound, Siphon and Critical Mass.</summary>
    private void GridOnHit(float dealt, bool crit)
    {
        if (downed) return;
        float heal = dealt * gridLifesteal;
        if (Has(EwGridData.BLOODBOUND) && health < maxHealth * 0.5f) heal *= 2f;
        if (crit && Has(EwGridData.SIPHON)) heal += maxHealth * 0.01f;
        if (heal > 0f) HealSelf(heal);
        if (crit && Has(EwGridData.CRITICAL_MASS) && now >= critMassAt)
        {
            critMassAt = now + 1f;
            AddCharge(5f);
        }
    }

    /// <summary>A cast broken: Exposure and Expose Weakness, Breakaway, Clean Getaway and Opening.</summary>
    private void GridOnBreak(EwDummy d, int ab)
    {
        float extra = EwTuning.EXPOSED_SECONDS * gridExposure + (Has(EwGridData.EXPOSE_WEAKNESS) ? 2f : 0f);
        if (extra > 0f) d._ExposedLonger(extra);
        if (Has(EwGridData.BREAKAWAY) && ab > 0 && ab < abilities && readyAt[ab] > now) readyAt[ab] = now + (readyAt[ab] - now) * 0.7f;
        if (Has(EwGridData.CLEAN_GETAWAY))
        {
            dashCharges += 1f;
            if (dashCharges > EwTuning.DASH_CHARGES) dashCharges = EwTuning.DASH_CHARGES;
        }
        if (Has(EwGridData.OPENING)) openingUntil = now + 5f;
    }

    /// <summary>After an ability is used: Battle Trance, Reserve, Rally, Guardian and Hit and Run. A toggle switching counts for none of them.</summary>
    private void GridOnUse(int ab)
    {
        if (ab <= 0 || ab >= abilities) return;
        if ((abFlags[ab] & (EwAbilityTable.FLAG_DASH | EwAbilityTable.FLAG_MOVE)) != 0 && Has(EwGridData.HIT_AND_RUN)) hitRunUntil = now + 2f;
        if ((abFlags[ab] & EwAbilityTable.FLAG_TOGGLE) != 0) return;
        int g = abGroup[ab];
        if (g == GroupAssault) supportBoostUntil = now + 6f;
        if (g != GroupSupport) return;
        assaultBoostUntil = now + 6f;
        if (Has(EwGridData.RESERVE)) AddCharge(8f);
        if (Has(EwGridData.RALLY)) HealSelf(maxHealth * 0.03f);
        if (Has(EwGridData.GUARDIAN))
        {
            guardianStacks = now < guardianUntil ? Mathf.Min(guardianStacks + 1, 3) : 1;
            guardianUntil = now + 6f;
        }
    }

    /// <summary>The share of an enemy hit that gets through the grid: Toughness, Stand Firm, Shrug Off, Guardian and Equilibrium.</summary>
    private float GridTaken()
    {
        float k = gridTaken;
        if (Has(EwGridData.STAND_FIRM) && moving.sqrMagnitude < 0.25f) k *= 0.94f;
        if (Has(EwGridData.SHRUG_OFF) && now - lastHitTakenAt >= 6f) k *= 0.8f;
        if (Has(EwGridData.GUARDIAN) && now < guardianUntil) k *= 1f - 0.05f * guardianStacks;
        if (Has(EwGridData.EQUILIBRIUM) && charge >= 30f && charge <= 70f) k *= 0.92f;
        return k;
    }

    // ---- what supplies ask for (design section 12, Consumables) ----

    /// <summary>A Tonic's heal: health, up to full, counted as the player's own healing.</summary>
    public void _Restore(float amount)
    {
        HealSelf(amount);
    }

    /// <summary>A Spark cell: a share of the class resource's top, at once and untouched by Flow.</summary>
    public void _AddResourceShare(float share)
    {
        float top = ResourceTop();
        charge += top * share;
        if (charge > top) charge = top;
    }

    /// <summary>A Trail ration: Power from gear times this, 1 for none.</summary>
    public void _SetPowerBoost(float k)
    {
        powerBoost = k > 0f ? k : 1f;
        if (gearPowerBase >= 0f) power = gearPowerBase * powerBoost;
    }

    /// <summary>The ability in one of a class's eight places, in play or not: the tablet keeps a copy of the starting wheels.</summary>
    public int _ClassPlace(int cls, int index)
    {
        if (cls < 0 || cls >= EwClassData.Count || index < 0 || index >= Arms * WheelSize) return 0;
        ClassArrays();
        return allWheels[cls * Arms * WheelSize + index];
    }

    /// <summary>Heals the player, up to full health.</summary>
    private void HealSelf(float amount)
    {
        if (downed || amount <= 0f) return;
        float room = maxHealth - health;
        if (room <= 0f) return;
        float got = amount < room ? amount : room;
        health += got;
        fightHealing += got;
    }

    /// <summary>The health from gear and level, before the grid.</summary>
    public float _BaseHealth()
    {
        return baseHealth > 0f ? baseHealth : maxHealth;
    }

    // =====================================================================================
    // the dummies and their attacks
    // =====================================================================================
    private void TickDummies()
    {
        if (dummies == null) return;
        Vector3 feet = Feet();
        for (int i = 0; i < dummies.Length; i++)
        {
            EwDummy d = dummies[i];
            if (d == null) continue;
            d._Tick();
            int ab = d.attack;
            if (d.disposition == EwDummy.Friendly || ab <= 0 || ab >= abilities || abShape[ab] < 0) continue;

            if (d.casting)
            {
                if (now < d.castEnd) continue;
                // The cast lands. Each client tests its own player against it.
                Vector3 source = d.transform.position;
                if (fx != null) fx._Enemy(abShape[ab], source, d.castYaw, abA[ab], abB[ab], false);
                if (!downed && EwGeo.Contains(abShape[ab], feet, source, d.castYaw, abA[ab], abB[ab], EwTuning.BODY_RADIUS))
                {
                    float raw = EwCombatMath.HitSize(EwCombatMath.FixedValue(d.level, 2), 0f, abPower[ab]);
                    TakeHit(raw, d.level, d.title, source);
                }
                d._CastDone();
                d.castTelegraph = -1;
                d.nextAttack = now + abCooldown[ab];
                continue;
            }

            if (d.castTelegraph >= 0)
            {
                // an interrupt broke the cast since the last frame
                telegraphs._Clear(d.castTelegraph);
                d.castTelegraph = -1;
                d.nextAttack = now + abCooldown[ab];
            }

            if (now < d.nextAttack) continue;
            if (!d._Fights())
            {
                d.nextAttack = now + 0.5f;        // a neutral one at rest: it attacks nobody until it is hit
                continue;
            }
            if (stealthed)
            {
                d.nextAttack = now + 0.5f;        // the Shade is hidden
                continue;
            }
            Vector3 at = d.transform.position;
            float dx = feet.x - at.x;
            float dz = feet.z - at.z;
            // a hostile one attacks whoever comes within its notice range; a provoked neutral one follows its attacker further
            float reach = d.disposition == EwDummy.Hostile ? d.noticeRange : 40f;
            if (dx * dx + dz * dz > reach * reach)
            {
                d.nextAttack = now + 1f;          // nobody near: look again in a second
                continue;
            }
            float yaw = EwGeo.YawOf(new Vector3(dx, 0f, dz));
            int t = telegraphs._Show(EwTelegraphs.SOURCE_ENEMY, abShape[ab], at, yaw, abA[ab], abB[ab]);
            if (t < 0)
            {
                d.nextAttack = now + 1f;
                continue;
            }
            telegraphs._Timed(t, abCast[ab], 0f);
            d.casting = true;
            d.castEnd = now + abCast[ab];
            d.castSeconds = abCast[ab];
            d.castTelegraph = t;
            d.castYaw = yaw;
        }
    }

    // =====================================================================================
    // the combat meter and the display
    // =====================================================================================
    private void TickMeter()
    {
        if (!inFight) return;
        if (now - lastCombat < EwTuning.COMBAT_TIMEOUT) return;
        inFight = false;
        unyieldingUsed = false;
        lastFight = MeterWords("Last fight", lastCombat - fightStart);
    }

    private string MeterWords(string heading, float seconds)
    {
        if (seconds < 1f) seconds = 1f;
        string words = heading + "   " + seconds.ToString("0") + " s\n"
            + "Damage " + Mathf.RoundToInt(fightDamage).ToString() + "   " + (fightDamage / seconds).ToString("0.0") + " a second\n"
            + "Healing " + Mathf.RoundToInt(fightHealing).ToString() + "   " + (fightHealing / seconds).ToString("0.0") + " a second\n"
            + "Taken " + Mathf.RoundToInt(fightTaken).ToString() + "   stopped by Armor " + Mathf.RoundToInt(fightBlocked).ToString();
        for (int i = 1; i < abilities; i++)
        {
            if (damageBy[i] > 0f) words += "\n  " + abName[i] + "  " + Mathf.RoundToInt(damageBy[i]).ToString();
            if (healingBy[i] > 0f) words += "\n  " + abName[i] + " (heal)  " + Mathf.RoundToInt(healingBy[i]).ToString();
        }
        return words;
    }

    private void Say(string words)
    {
        note = words;
        noteUntil = Time.time + 2.5f;
    }

    /// <summary>What the display shows after an ability's name: on, charging, or the seconds left on its cooldown.</summary>
    private string StateOf(int ab)
    {
        if (IsOn(ab)) return " ON";
        if (holding && holdAbility == ab) return " " + Mathf.RoundToInt(Mathf.Clamp01((now - holdStart) / HoldSeconds(ab)) * 100f).ToString() + "%";
        if (now < readyAt[ab]) return " " + (readyAt[ab] - now).ToString("0.0");
        return "";
    }

    /// <summary>One arm's wheel as a line of words: each open place, its key or its direction, and its ability.</summary>
    private string WheelWords(int arm)
    {
        string words = inVR ? (arm == 0 ? "Main grip:  " : "Off grip:  ") : "";
        for (int place = 0; place < slotsPerArm; place++)
        {
            int ab = wheels[arm * WheelSize + place];
            if (ab <= 0) continue;
            string label;
            if (inVR)
            {
                label = PlaceName(place);
            }
            else
            {
                int key = place * 2 + arm + 1;
                label = key == 10 ? "0" : key.ToString();
            }
            string entry = "(" + label + ") " + abName[ab] + StateOf(ab);
            if (inVR && wheelOpen[arm] && wheelPick[arm] == place) entry = "PICK: " + entry;
            else if (inVR && armed[arm] == ab) entry = "ARMED: " + entry;
            words += entry + "   ";
        }
        return words;
    }

    private int fedState;
    private float fedFraction;
    private float fedSeconds;

    /// <summary>Whether an ability is ready, armed, held, cooling, short of Charge or switched on. The answer goes to fedState, fedFraction and fedSeconds.</summary>
    private void StateFor(int ab, bool armedNow)
    {
        fedState = EwHud.Ready;
        fedFraction = 0f;
        fedSeconds = 0f;
        if (ab <= 0 || ab >= abilities)
        {
            fedState = EwHud.Empty;
        }
        else if (holding && holdAbility == ab)
        {
            fedState = EwHud.Held;
            fedFraction = Mathf.Clamp01((now - holdStart) / HoldSeconds(ab));
        }
        else if (IsOn(ab))
        {
            fedState = EwHud.On;
        }
        else if (now < readyAt[ab])
        {
            fedState = EwHud.Cooling;
            fedSeconds = readyAt[ab] - now;
            float total = CooldownOf(ab);
            fedFraction = total > 0f ? fedSeconds / total : 0f;
        }
        else if (charge < abCost[ab])
        {
            fedState = EwHud.NoCharge;
        }
        else if (armedNow)
        {
            fedState = EwHud.Armed;
        }
    }

    /// <summary>One slot of the drawn display: what it holds and the state it is in.</summary>
    private void FeedSlot(int slot, int ab, bool armedNow)
    {
        StateFor(ab, armedNow);
        ui._Slot(slot, fedState == EwHud.Empty ? 0 : ab, fedState, fedFraction, fedSeconds);
    }

    /// <summary>
    /// VR, once a frame after tracking: an open wheel is drawn where its grip closed, facing the
    /// way the head faces, which is the frame the pick is measured in. A closed wheel leaves a
    /// badge over the hand when the arm has an ability picked.
    /// </summary>
    private void PlaceWheels(Vector3 headPosition, Quaternion headRotation)
    {
        Quaternion facing = Quaternion.Euler(0f, headRotation.eulerAngles.y, 0f);
        for (int arm = 0; arm < Arms; arm++)
        {
            if (wheelOpen[arm])
            {
                for (int place = 0; place < WheelSize; place++)
                {
                    FeedSlot(EwHud.WheelSlots + arm * WheelSize + place, place < slotsPerArm ? wheels[arm * WheelSize + place] : 0, false);
                }
                Vector3 moved = HandLocal(arm) - wheelStart[arm];
                string label = wheelPick[arm] < 0 ? "Weapon attack" : abName[wheels[arm * WheelSize + wheelPick[arm]]];
                ui._Wheel(arm, true, headPosition + facing * wheelStart[arm], facing, wheelPick[arm], moved.x, moved.y, label);
                ui._Armed(arm, 0, headPosition, facing);
            }
            else
            {
                ui._Wheel(arm, false, headPosition, facing, -1, 0f, 0f, "");
                Vector3 over = AimFrom(HandOfArm(arm)) + new Vector3(0f, 0.1f, 0f);
                Vector3 away = over - headPosition;
                ui._Armed(arm, armed[arm], over, away.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(away, Vector3.up) : facing);
            }
        }
    }

    /// <summary>Tells the drawn display what to show this frame.</summary>
    private void FeedUi()
    {
        ui._Vitals(health, maxHealth, charge, ResourceTop(), dashCharges);
        ui._Shield(shield, shieldMax, shieldKind == 2 ? shieldSegments : 0);
        ui._Sprint(sprintBar, now - lastCombat < EwTuning.COMBAT_TIMEOUT, sprinting, sprintSpent);
        for (int arm = 0; arm < Arms; arm++)
        {
            FeedSlot(arm, armed[arm] > 0 ? armed[arm] : weaponAttack[arm], armed[arm] > 0);
        }
        for (int k = 0; k < Arms * WheelSize; k++)
        {
            // keys 1 to 4 are the main arm's places and 5 to 8 the off arm's
            int arm = k < WheelSize ? 0 : 1;
            int place = k % WheelSize;
            int ab = place < slotsPerArm ? wheels[arm * WheelSize + place] : 0;
            FeedSlot(BtnHotbar + k, ab, ab > 0 && armed[arm] == ab);
        }
        FeedSlot(BtnMobility, mobility, false);
        FeedSlot(BtnSignature, signature, false);
        if (holding) ui._Hold(true, abName[holdAbility], now - holdStart, HoldSeconds(holdAbility));
        else ui._Hold(false, "", 0f, 1f);
    }

    private void ShowHud()
    {
        if (ui != null) FeedUi();
        if (barText != null && ui != null)
        {
            barText.text = "";          // the drawn action bar and the drawn wheels say all of this
        }
        else if (barText != null)
        {
            string words = "Health " + Mathf.CeilToInt(health).ToString() + " / " + Mathf.CeilToInt(maxHealth).ToString()
                + "      Charge " + Mathf.FloorToInt(charge).ToString() + " / " + Mathf.RoundToInt(EwTuning.CHARGE_MAX).ToString()
                + "      Dash " + Mathf.FloorToInt(dashCharges + 0.001f).ToString() + " / " + Mathf.RoundToInt(EwTuning.DASH_CHARGES).ToString() + "\n";
            words += WheelWords(0) + "\n" + WheelWords(1) + "\n";
            string attack = weaponAttack[0] > 0 ? abName[weaponAttack[0]] : "nothing";
            words += (inVR ? "(Triggers) " : "(Mouse buttons) ") + attack;
            if (mobility > 0) words += "   " + (inVR ? "(Jump twice) " : "(Shift) ") + abName[mobility] + StateOf(mobility);
            if (signature > 0) words += "   " + (inVR ? "(Both grips) " : "(R) ") + abName[signature] + StateOf(signature);
            barText.text = words;
        }
        if (statusText != null)
        {
            string words = "";
            if (downed)
            {
                words = "DOWNED";
            }
            else if (ui == null)
            {
                // without the drawn display, words say what each wheel is doing
                for (int arm = 0; arm < Arms; arm++)
                {
                    string side = (arm == 0 ? "Main arm, " : "Off arm, ") + (((arm == 0) == rightHanded) ? "right: " : "left: ");
                    string line = "";
                    if (wheelOpen[arm]) line = side + (wheelPick[arm] < 0 ? "wheel open. Let go in the middle for the weapon attack" : abName[wheels[arm * WheelSize + wheelPick[arm]]]);
                    else if (armed[arm] > 0) line = side + abName[armed[arm]] + " picked";
                    if (line.Length > 0) words += (words.Length > 0 ? "\n" : "") + line;
                }
            }
            if (now < noteUntil) words += (words.Length > 0 ? "\n" : "") + note;
            statusText.text = words;
        }
        if (meterText != null)
        {
            string words = inFight ? MeterWords("This fight", now - fightStart) : "";
            if (lastFight.Length > 0) words += (words.Length > 0 ? "\n\n" : "") + lastFight;
            if (words.Length == 0) words = "Combat meter\nHit a dummy to start a fight.";
            // a test readout for movement, above the meter: ground speed and whether sprint is on
            string move = "Moving " + moving.magnitude.ToString("0.0") + " m/s" + (sprinting ? "   SPRINT" : "");
            if (motion != null) move += "\n" + motion._Line();
            meterText.text = move + "\n\n" + words;
        }
    }

    /// <summary>The display follows the head here, after VRChat has placed the head for this frame.</summary>
    public override void PostLateUpdate()
    {
        if (!ready) return;
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        if (!inVR)
        {
            // On desktop the display and the revolvers are fixed to the screen, so they follow the
            // camera itself and are sized from its field of view and the screen's shape.
            Vector3 eye = head.position;
            Quaternion look = head.rotation;
            float fov = 60f;
            float aspect = 16f / 9f;
            VRCCameraSettings screen = VRCCameraSettings.ScreenCamera;
            if (screen != null)
            {
                float f = screen.FieldOfView;
                float a = screen.Aspect;
                if (f > 20f && f < 140f) fov = f;
                if (a > 0.4f && a < 6f) aspect = a;
                if (screen.Active)
                {
                    Vector3 at = screen.Position;
                    // a camera that reports the world's origin is not reporting: keep the head
                    if ((at - head.position).sqrMagnitude < 4f)
                    {
                        eye = at;
                        look = screen.Rotation;
                    }
                }
            }
            viewTan = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            viewAspect = aspect;
            PlaceGuns(eye, look);
            PlaceGear(eye, look);
            if (hud == null) return;
            if (ui != null) ui._Fit(fov, aspect, HudDistance);
            if (!hudFrozen) hud.SetPositionAndRotation(eye + look * new Vector3(0f, 0f, HudDistance), look);
            return;
        }
        PlaceGuns(head.position, head.rotation);
        PlaceGear(head.position, head.rotation);
        if (ui != null) PlaceWheels(head.position, head.rotation);
        if (hud == null || hudFrozen) return;
        if (vrLayout == 2)
        {
            // head display: in front of the eyes, following the view
            hud.SetPositionAndRotation(head.position + head.rotation * new Vector3(0f, -0.05f, 1f), head.rotation);
            return;
        }
        // Body and hands: nothing is locked to the head. The display sits in front of the chest
        // and swings round the body, eased, to stay below wherever the player looks.
        hudYaw = Mathf.LerpAngle(hudYaw, head.rotation.eulerAngles.y, 1f - Mathf.Exp(-4f * Time.deltaTime));
        Quaternion around = Quaternion.Euler(0f, hudYaw, 0f);
        Vector3 feet = me.GetPosition();
        float chest = feet.y + (head.position.y - feet.y) * 0.62f;
        hud.SetPositionAndRotation(new Vector3(head.position.x, chest, head.position.z) + around * new Vector3(0f, 0f, 0.75f),
            around * Quaternion.Euler(35f, 0f, 0f));
    }

    /// <summary>
    /// The placeholder revolvers. In VR each sits in its hand and points where that arm aims, so
    /// it also shows what Aim Tilt is doing. On desktop there are no hands to follow, so the
    /// two sit at the lower corners of the view and point where the player looks. A pistol
    /// kicks back, flashes at the muzzle and turns its cylinder one chamber when it fires.
    /// </summary>
    private void Fired(int arm)
    {
        kick[arm] = 1f;
        drumTurn[arm] += 60f;         // a revolver's cylinder has six chambers
    }

    // =====================================================================================
    // what abilities look and sound like: EwFx plays it, and these say when and where
    // =====================================================================================

    private bool fxPulse;              // the landing being resolved is a later pulse, not the first
    private float fxStay;              // how long the landing being resolved stays on the ground
    private int[] auraAbility;         // the class in play's abilities that stay on the caster while on
    private bool[] auraOn;
    private int[] auraArm;
    private int auraClass = -1;
    private int auraBits;
    private float auraAt;
    private bool[] emitterOn;

    /// <summary>The arm on a side of the body: the other way round from SideOfArm.</summary>
    private int ArmOfSide(float side)
    {
        return ((side > 0f) == rightHanded) ? 0 : 1;
    }

    /// <summary>Where an arm's weapon ends: the pistol's muzzle, or the muzzle its model marks.</summary>
    public Vector3 _FxHand(int arm)
    {
        if (arm < 0 || arm >= Arms) arm = 0;
        if (playerClass == EwClassData.GUNSLINGER && flashes != null && arm < flashes.Length && flashes[arm] != null
            && flashes[arm].gameObject.activeInHierarchy) return flashes[arm].position;
        Transform gear = null;
        if (arm == 0 && classMainGear != null && playerClass < classMainGear.Length) gear = classMainGear[playerClass];
        if (arm == 1 && classOffGear != null && playerClass < classOffGear.Length) gear = classOffGear[playerClass];
        if (gear != null && gear.gameObject.activeInHierarchy)
        {
            // the models mark their own muzzles (code drop 49)
            Transform mouth = gear.Find("Muzzle");
            return mouth != null ? mouth.position : gear.position + gear.forward * 0.3f;
        }
        int hand = HandOfArm(arm);
        if (hand == 0) return AimFrom(0) + AimRotation(0) * new Vector3(0.2f * SideOfArm(arm), -0.2f, 0.3f);
        return AimFrom(hand) + AimRotation(hand) * new Vector3(0f, 0f, 0.3f);
    }

    /// <summary>The way an arm's weapon points.</summary>
    public Quaternion _FxAim(int arm)
    {
        if (arm < 0 || arm >= Arms) arm = 0;
        return AimRotation(HandOfArm(arm));
    }

    /// <summary>
    /// An ability lands, from Resolve: its effects here, and one message to the other players.
    /// A later pulse sends nothing, because the others play the pulses from the table; the
    /// weapon attack sends nothing, because the others see it from a flag on the player object.
    /// </summary>
    private void FxLand(int ab, Vector3 at, float yaw, bool heals)
    {
        if (fx == null) return;
        int arm = ArmOfSide(hitSide);
        fx._Land(me, ab, arm, at, yaw, abA[ab] * resolveA, abB[ab] * resolveB, fxPulse, heals, fxPulse ? 0f : fxStay);
        bool weapon = ab == weaponAttack[0] || ab == weaponAttack[1];
        if (!fxPulse && !weapon && myState != null) myState._FxLand(ab, arm, at, yaw, resolveA > 1.01f, resolveB > 1.01f, heals);
    }

    private void FxSelf(int ab, int arm)
    {
        if (fx == null) return;
        fx._Self(me, ab, arm);
        if (myState != null) myState._FxSelf(ab, arm);
    }

    private void FxMove(int ab, int arm, Vector3 start, Vector3 landing)
    {
        if (fx == null) return;
        fx._Move(me, ab, arm, start, landing);
        if (myState != null) myState._FxMove(ab, arm, start, landing);
    }

    /// <summary>The hit confirm on a struck or healed target, half way up it. Only this player sees and hears it.</summary>
    private void FxHit(int ab, EwDummy d, bool heals)
    {
        if (fx == null || d == null) return;
        fx._Hit(ab, d.transform.position + Vector3.up * (d._TextHeight() * 0.55f), heals);
    }

    /// <summary>
    /// Ten times a second: which of the class's lasting abilities are on. One that goes on or off
    /// starts or stops what it leaves on the caster, and the set goes to the other players as bits
    /// on the player object, so someone who joins late still sees a stance taken before they came.
    /// </summary>
    private void TickAuras()
    {
        if (fx == null || now < auraAt) return;
        auraAt = now + 0.1f;
        if (auraClass != playerClass)
        {
            if (auraAbility != null)
            {
                for (int i = 0; i < auraAbility.Length; i++)
                {
                    if (auraOn[i]) fx._Hold(me, auraAbility[i], auraArm[i], false);
                }
            }
            auraClass = playerClass;
            int[] first = EwFxTable.AuraFirst();
            int[] count = EwFxTable.AuraCount();
            int[] all = EwFxTable.AuraAbility();
            int kept = playerClass >= 0 && playerClass < count.Length ? count[playerClass] : 0;
            auraAbility = new int[kept];
            auraOn = new bool[kept];
            auraArm = new int[kept];
            for (int i = 0; i < kept; i++) auraAbility[i] = all[first[playerClass] + i];
        }
        int bits = 0;
        for (int i = 0; i < auraAbility.Length; i++)
        {
            int ab = auraAbility[i];
            bool on = !downed && IsOn(ab);
            if (on) bits |= 1 << i;
            if (on == auraOn[i]) continue;
            auraOn[i] = on;
            if (on) auraArm[i] = ab == channelAb ? ArmOfSide(channelSide) : 0;
            fx._Hold(me, ab, auraArm[i], on);
        }
        auraBits = bits;
    }

    /// <summary>
    /// What the other players are told about this player's effects, on the player object: bit 0 and
    /// bit 1 say the main and the off arm's weapon attack is going, and the bits above are the auras.
    /// </summary>
    private int FxBits()
    {
        int bits = auraBits << 2;
        if (downed || _HandsBusy()) return bits;
        if (ArmFires(0) || (emitterOn != null && emitterOn[0])) bits |= 1;
        if (ArmFires(1) || (emitterOn != null && emitterOn[1])) bits |= 2;
        return bits;
    }

    /// <summary>An ability leaves the pistol: a harder kick and a bigger flash than a weapon attack's.</summary>
    private void FiredHard(int arm)
    {
        kick[arm] = EwTuning.IMPACT_KICK;
        drumTurn[arm] += 60f;
    }

    /// <summary>
    /// An ability lands: a second flash bursts out around its shape and clears at once, so the
    /// landing has weight. It is a telegraph like any other, a little larger than the ability's own.
    /// </summary>
    private void Burst(int ab, Vector3 at, float yaw, bool heals)
    {
        float grow = EwTuning.IMPACT_BURST;
        if (grow <= 0f || telegraphs.photosensitive) return;
        int shape = abShape[ab];
        if (shape < 0) return;
        float a = abA[ab];
        float b = abB[ab];
        if (shape == EwGeo.SHAPE_CIRCLE) a *= grow;
        else if (shape == EwGeo.SHAPE_CONE) a *= grow;                       // longer, the same angle
        else if (shape == EwGeo.SHAPE_RECT) b *= grow + 0.5f;                // wider, the same length
        else
        {
            a /= grow;
            b *= grow;
        }
        int t = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, shape, at, yaw, a, b);
        if (t >= 0) telegraphs._Land(t);
    }

    /// <summary>
    /// The later classes' weapons: in VR each in its hand, along the hand's aim; on desktop in the
    /// view's lower corners, pointing ahead. Only the class in play's show.
    /// </summary>
    private void PlaceGear(Vector3 headPosition, Quaternion headRotation)
    {
        for (int c = 0; c < EwClassData.Count; c++)
        {
            for (int arm = 0; arm < Arms; arm++)
            {
                Transform gear = null;
                if (arm == 0 && classMainGear != null && c < classMainGear.Length) gear = classMainGear[c];
                if (arm == 1 && classOffGear != null && c < classOffGear.Length) gear = classOffGear[c];
                if (gear == null) continue;
                bool show = c == playerClass && !locked && !unarmed;
                if (gear.gameObject.activeSelf != show) gear.gameObject.SetActive(show);
                if (!show) continue;
                if (inVR)
                {
                    int hand = HandOfArm(arm);
                    gear.SetPositionAndRotation(AimFrom(hand), AimRotation(hand));
                    if (c == EwClassData.TINKERER && arm == 0)
                    {
                        // the rifle's sight grows with the spread, as the desktop reticle does
                        Transform sight = gear.Find("Sight");
                        if (sight != null) sight.localScale = new Vector3(0.02f * reticleSpreadShown, 0.002f, 0.02f * reticleSpreadShown);
                    }
                }
                else
                {
                    float side = arm == 0 ? 1f : -1f;
                    gear.SetPositionAndRotation(headPosition + headRotation * new Vector3(0.24f * side, -0.27f, 0.5f), headRotation);
                }
            }
        }
    }

    private void PlaceGuns(Vector3 headPosition, Quaternion headRotation)
    {
        if (guns == null || guns.Length < Arms) return;
        float dt = Time.deltaTime;
        for (int arm = 0; arm < Arms; arm++)
        {
            Transform gun = guns[arm];
            if (gun == null) continue;
            // a hand that holds a pickup puts its revolver away; on desktop both go
            bool away = inVR ? HoldsPickup(HandOfArm(arm) == 1) : (HoldsPickup(true) || HoldsPickup(false));
            if (playerClass != 0 || locked || unarmed) away = true;            // every other class has its own weapon, and empty hands show none
            if (gun.gameObject.activeSelf == away) gun.gameObject.SetActive(!away);
            if (away) continue;
            float k = kick[arm] - dt * 8f;
            if (k < 0f) k = 0f;
            kick[arm] = k;

            Vector3 position;
            Quaternion rotation;
            if (inVR)
            {
                int hand = HandOfArm(arm);
                rotation = AimRotation(hand);
                position = AimFrom(hand) + rotation * vrGunOffset;
            }
            else
            {
                float side = ((arm == 0) == rightHanded) ? 1f : -1f;
                rotation = headRotation;
                // x and y are shares of half the view's height at the revolver's distance, so the two
                // sit in the lower corners, clear of the bars, at any field of view
                float half = desktopGunPlace.z * viewTan;
                float across = Mathf.Min(desktopGunPlace.x * half, half * viewAspect - 0.3f * half);
                // with the tablet open the revolvers are lowered out of view, so they do not cover its corners
                float down = uiOpen ? desktopGunPlace.y - 2.5f : desktopGunPlace.y;
                position = headPosition + headRotation * new Vector3(across * side, down * half, desktopGunPlace.z);
            }
            gun.SetPositionAndRotation(position - (rotation * Vector3.forward) * (0.03f * k), rotation * Quaternion.Euler(-8f * k, 0f, 0f));

            if (drums != null && drums.Length > arm && drums[arm] != null)
            {
                drumShown[arm] = Mathf.MoveTowards(drumShown[arm], drumTurn[arm], 720f * dt);
                if (drumShown[arm] >= 360f && drumTurn[arm] >= 360f)
                {
                    drumShown[arm] -= 360f;
                    drumTurn[arm] -= 360f;
                }
                drums[arm].localRotation = Quaternion.Euler(0f, 0f, drumShown[arm]);
            }

            if (flashes != null && flashes.Length > arm && flashes[arm] != null)
            {
                // The muzzle flash is for abilities only: a weapon attack fires too often to flash.
                // Photosensitivity mode removes it altogether.
                // With the particle effects built, EwFx draws the flash and this stand-in stays hidden.
                float flash = (fx == null && k > 1f && !telegraphs.photosensitive) ? k - 1f : 0f;
                flashes[arm].localScale = new Vector3(0.2f * flash, 0.2f * flash, 0.2f * flash);
            }
        }
    }
}
