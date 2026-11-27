using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// Plays what an ability looks and sounds like (design document, sections 18 and 20).
///
/// Every look is a small group of real particle systems that Edenward > Build proving ground built
/// from Tools/data/fx_looks.py, a few copies of each, all waiting under the Fx object. This script
/// never makes or changes a particle system: it moves a copy to where the ability is, scales it to
/// the ability's shape, gives it the ability's two colours and tells it to play. So the owner can
/// open any look in the Inspector and rework it, and the game plays the reworked one.
///
/// What plays is in EwFxTable (baked from Tools/data/fx_lines.py): for each ability, six stages
/// (wind, fire, land, pulse, hit, hold), each a run of layers and a run of sound cues.
/// EwMotion's moves (each class's jump in the air, the slide and landings) are rows after the
/// abilities' and play the same way, through _Travel.
///
/// The rules it keeps, from the design document:
///   - Section 18's budget. The player's own ability shows every part; a party member's shows the
///     few "lite" parts and its landing in full; anyone else's shows the lite parts only.
///   - At most 64 particle systems play at once. Past that, other players' effects go first.
///   - Nothing flashes more than three times in a second: a fourth is drawn dim. The weapon
///     attack, which fires too often, is always drawn dim, and with the photosensitivity setting
///     on everything is.
///   - Hit confirms, the look and the sound on a struck target, are for the player's own hits only.
///   - Other players' ability sounds are turned down as their effects are.
///
/// It has no Update of its own: the combat manager calls _Tick once a frame.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwFx : UdonSharpBehaviour
{
    [Header("Parts, set by Edenward > Build proving ground")]
    public EwCombat combat;
    [Tooltip("One for each copy of each look: the object that is moved, turned and scaled.")]
    public Transform[] roots;
    [Tooltip("Every particle system of every copy, look by look, copy by copy.")]
    public ParticleSystem[] systems;
    [Tooltip("Their renderers, in the same order: each takes the ability's colours.")]
    public Renderer[] renderers;
    [Tooltip("The voices that play a sound once.")]
    public AudioSource[] voices;
    [Tooltip("The voices that loop a sound while a field, an aura or a stream lasts.")]
    public AudioSource[] loopVoices;
    [Tooltip("Every clip, in EwFxTable's order.")]
    public AudioClip[] clips;
    [Tooltip("How many particle systems the builder made. If the table has changed since, the proving ground needs building again.")]
    public int builtSystems;

    // the Settings page
    [HideInInspector] public int quality = 2;            // 0 low, 1 medium, 2 high
    [HideInInspector] public int othersFx = 0;           // 0 all, 1 fewer, 2 none
    [HideInInspector] public bool photosensitive;

    private const int TierOwn = 0;
    private const int TierParty = 1;
    private const int TierOther = 2;
    private const int MaxPending = 48;
    private const int MaxLoops = 24;
    private const int MaxRepeats = 12;
    private const int Buckets = 16;
    private const float BucketSeconds = 0.25f;

    private bool ready;
    private bool stale;
    private float now;
    private VRCPlayerApi me;
    private MaterialPropertyBlock block;

    // ---- the tables ----
    private Color[] palette;
    private int[] lookFit, lookLoop, lookFront, lookCopies, lookFirst, lookSystem, lookParts, lookLite, lookTints;
    private float[] lookSeconds;
    private int[] stageFirst, stageCount, layerLook, layerAnchor, layerA, layerB;
    private float[] layerScale, layerDelay;
    private int[] cueFirst, cueCount, cueClip, cueAnchor, cueLoop;
    private float[] cueVolume, cueJitter, cueDelay;
    private int[] enemyFirst, enemyCount;
    private int[] abShape, abPulses, abSlot, abFlags;
    private float[] abPulseGap, abLinger, abA, abB;

    // ---- what is playing ----
    private float[] busyUntil;                 // each copy: when it is free again
    private int[] bucket;   // one-off systems that end in each quarter second ahead
    private int bucketAt;
    private float bucketTime;
    private int activeOnce;
    private int activeLoops;
    private float[] flashAt;    // the last three flashes
    private int flashNext;
    private int voiceNext;
    private float[] voiceUntil;

    // ---- the ability being played: everything a layer needs to find its place ----
    private VRCPlayerApi cWho;
    private bool cMine;
    private int cTier;
    private int cAb;
    private int cArm;
    private int cShape;
    private float cA, cB, cYaw, cDim;
    private Vector3 cHand, cFeet, cAt, cEnd, cTarget, cFrom, cTo;
    private Quaternion cAim;
    private Vector3 pPos;
    private Quaternion pRot;

    // ---- layers and cues that wait for their moment, each with a copy of the above ----
    private float[] pendAt;
    private int[] pendWhat;          // a layer, or -1 - cue
    private bool[] pendUsed;
    private int[] pendTier;
    private int[] pendShape;
    private float[] pendA, pendB, pendYaw, pendDim;
    private Vector3[] pendHand, pendFeet, pendPlace;
    private Vector3[] pendEnd, pendTarget, pendFrom, pendTo;
    private Quaternion[] pendAim;
    private int pending;

    // ---- loops: a wind-up, a field, an aura or a stream, until it is stopped ----
    private bool[] loopUsed;
    private int[] loopCopy;            // the copy, or -1 for a sound alone
    private int[] loopLook;
    private int[] loopShown;           // how many of its parts play
    private int[] loopAnchor;
    private int[] loopPlayer;
    private VRCPlayerApi[] loopWho;
    private int[] loopAb;
    private int[] loopStage;
    private int[] loopArm;
    private float[] loopStopAt;
    private bool[] loopFollows;
    private int[] loopVoice;           // a looping voice, or -1
    private int[] loopRiser;           // a one-off voice to cut short, or -1
    private int loops;

    // ---- another player's ability that lands more than once: its later pulses, played from the table ----
    private bool[] repUsed;
    private int[] repAb, repLeft, repArm;
    private float[] repNext, repYaw, repA, repB;
    private Vector3[] repAt;
    private VRCPlayerApi[] repWho;
    private bool[] repHeals;
    private int repeats;

    private void Start()
    {
        me = Networking.LocalPlayer;
        block = new MaterialPropertyBlock();
        float[] rgb = EwFxTable.Colour();
        palette = new Color[EwFxTable.COLOURS];
        for (int i = 0; i < EwFxTable.COLOURS; i++) palette[i] = new Color(rgb[i * 3], rgb[i * 3 + 1], rgb[i * 3 + 2], 1f);
        lookFit = EwFxTable.LookFit();
        lookLoop = EwFxTable.LookLoop();
        lookFront = EwFxTable.LookFront();
        lookCopies = EwFxTable.LookCopies();
        lookFirst = EwFxTable.LookFirst();
        lookSystem = EwFxTable.LookSystem();
        lookParts = EwFxTable.LookParts();
        lookLite = EwFxTable.LookLite();
        lookTints = EwFxTable.LookTints();
        lookSeconds = EwFxTable.LookSeconds();
        stageFirst = EwFxTable.StageFirst();
        stageCount = EwFxTable.StageCount();
        layerLook = EwFxTable.LayerLook();
        layerAnchor = EwFxTable.LayerAnchor();
        layerA = EwFxTable.LayerA();
        layerB = EwFxTable.LayerB();
        layerScale = EwFxTable.LayerScale();
        layerDelay = EwFxTable.LayerDelay();
        cueFirst = EwFxTable.CueFirst();
        cueCount = EwFxTable.CueCount();
        cueClip = EwFxTable.CueClip();
        cueAnchor = EwFxTable.CueAnchor();
        cueLoop = EwFxTable.CueLoop();
        cueVolume = EwFxTable.CueVolume();
        cueJitter = EwFxTable.CueJitter();
        cueDelay = EwFxTable.CueDelay();
        enemyFirst = EwFxTable.EnemyFirst();
        enemyCount = EwFxTable.EnemyCount();
        abShape = EwAbilityTable.Shape();
        abPulses = EwAbilityTable.Pulses();
        abSlot = EwAbilityTable.Slot();
        abPulseGap = EwAbilityTable.PulseGap();
        abLinger = EwAbilityTable.Linger();
        abA = EwAbilityTable.A();
        abB = EwAbilityTable.B();
        abFlags = EwAbilityTable.Flags();
        busyUntil = new float[EwFxTable.INSTANCES];
        bucket = new int[Buckets];
        flashAt = new float[3];
        pendAt = new float[MaxPending];
        pendWhat = new int[MaxPending];
        pendUsed = new bool[MaxPending];
        pendTier = new int[MaxPending];
        pendShape = new int[MaxPending];
        pendA = new float[MaxPending];
        pendB = new float[MaxPending];
        pendYaw = new float[MaxPending];
        pendDim = new float[MaxPending];
        pendHand = new Vector3[MaxPending];
        pendFeet = new Vector3[MaxPending];
        pendPlace = new Vector3[MaxPending];
        pendEnd = new Vector3[MaxPending];
        pendTarget = new Vector3[MaxPending];
        pendFrom = new Vector3[MaxPending];
        pendTo = new Vector3[MaxPending];
        pendAim = new Quaternion[MaxPending];
        loopUsed = new bool[MaxLoops];
        loopCopy = new int[MaxLoops];
        loopLook = new int[MaxLoops];
        loopShown = new int[MaxLoops];
        loopAnchor = new int[MaxLoops];
        loopPlayer = new int[MaxLoops];
        loopWho = new VRCPlayerApi[MaxLoops];
        loopAb = new int[MaxLoops];
        loopStage = new int[MaxLoops];
        loopArm = new int[MaxLoops];
        loopStopAt = new float[MaxLoops];
        loopFollows = new bool[MaxLoops];
        loopVoice = new int[MaxLoops];
        loopRiser = new int[MaxLoops];
        repUsed = new bool[MaxRepeats];
        repAb = new int[MaxRepeats];
        repLeft = new int[MaxRepeats];
        repArm = new int[MaxRepeats];
        repNext = new float[MaxRepeats];
        repYaw = new float[MaxRepeats];
        repA = new float[MaxRepeats];
        repB = new float[MaxRepeats];
        repAt = new Vector3[MaxRepeats];
        repWho = new VRCPlayerApi[MaxRepeats];
        repHeals = new bool[MaxRepeats];
        riserOwner = new int[voices != null ? voices.Length : 0];
        voiceUntil = new float[voices != null ? voices.Length : 0];
        for (int i = 0; i < MaxLoops; i++)
        {
            loopVoice[i] = -1;
            loopRiser[i] = -1;
        }
        for (int i = 0; i < flashAt.Length; i++) flashAt[i] = -10f;
        stale = builtSystems != EwFxTable.SYSTEMS || systems == null || systems.Length != EwFxTable.SYSTEMS
            || roots == null || roots.Length != EwFxTable.INSTANCES || renderers == null || renderers.Length != EwFxTable.SYSTEMS;
        if (stale) Debug.LogWarning("[EwFx] The effects were built from an older table. Choose Edenward > Build proving ground to build them again.");
        bucketTime = Time.time;
        ready = !stale && Utilities.IsValid(me);
    }

    // =====================================================================================
    // what the combat manager and the player objects ask for
    // =====================================================================================

    /// <summary>A cast starts to fill, or a hold to charge: the wind-up stays at the hand for seconds, or until it lands or is stopped.</summary>
    public void _Wind(VRCPlayerApi who, int ab, int arm, float seconds, Vector3 at, float yaw, float a, float b)
    {
        if (!Begin(who, ab, arm, at)) return;
        if (cTier == TierOther) return;                   // a stranger's wind-up is not shown: their telegraph is
        Shape(ab, at, yaw, a, b);
        Dim(ab, false);
        StopLoops(cWho.playerId, ab, EwFxTable.WIND, -1);
        StartLoops(ab, EwFxTable.WIND, seconds, true);
    }

    /// <summary>A wind-up ends without landing: the cast was dropped.</summary>
    public void _WindStop(VRCPlayerApi who, int ab)
    {
        if (!ready || !Utilities.IsValid(who)) return;
        StopLoops(who.playerId, ab, EwFxTable.WIND, -1);
    }

    /// <summary>
    /// An ability lands. The first time: the flash at the hand, the landing over its shape, and
    /// whatever stays for stay seconds. A later pulse: the pulse alone. For another player the
    /// later pulses are played from the table, so they send one message for the whole ability.
    /// </summary>
    public void _Land(VRCPlayerApi who, int ab, int arm, Vector3 at, float yaw, float a, float b, bool pulse, bool heals, float stay)
    {
        if (!Begin(who, ab, arm, at)) return;
        Shape(ab, at, yaw, a, b);
        if (heals && !Heals(ab)) HealColours();
        if (!pulse) StopLoops(cWho.playerId, ab, EwFxTable.WIND, -1);
        bool quick = pulse && photosensitive && abPulseGap[ab] < 0.34f;      // a pulse faster than three a second is not drawn
        Dim(ab, true);
        if (!pulse)
        {
            Stage(ab, EwFxTable.FIRE);
            Stage(ab, EwFxTable.LAND);
            if (stay > 0.05f) StartLoops(ab, EwFxTable.HOLD, stay, false);
            if (!cMine && abPulses[ab] > 1) Repeat(ab, arm, at, yaw, a, b, heals);
        }
        else if (!quick) Stage(ab, EwFxTable.PULSE);
        healA = -1;
    }

    /// <summary>The player's own ability strikes a target, or heals one: the hit confirm. Nobody else sees or hears it.</summary>
    public void _Hit(int ab, Vector3 point, bool heals)
    {
        if (!ready || ab <= 0 || ab >= EwFxTable.ABILITIES) return;
        now = Time.time;
        cWho = me;
        cMine = true;
        cTier = TierOwn;
        cAb = ab;
        cTarget = point;
        // an ability that strikes ten targets at once is heard once
        bool heard = now - hitHeardAt >= 0.06f;
        if (heard) hitHeardAt = now;
        cDim = lastDim;                 // as bright as the landing that struck it
        if (heals)
        {
            healA = EwFxTable.HEAL_A;
            healB = EwFxTable.HEAL_B;
            PlayLook(EwFxTable.HEAL_LOOK, EwFxTable.ANCHOR_TARGET, healA, healB, 1f, false);
            if (heard) Sound(EwFxTable.HEAL_CLIP, point, 0.3f, 0.06f);
            healA = -1;
            return;
        }
        quiet = !heard;
        Stage(ab, EwFxTable.HIT);
        quiet = false;
    }

    private float hitHeardAt = -10f;
    private bool quiet;

    /// <summary>An ability with no shape is used: what shows on the caster at once. What stays is _Hold's.</summary>
    public void _Self(VRCPlayerApi who, int ab, int arm)
    {
        if (!Begin(who, ab, arm, Vector3.zero)) return;
        cAt = cFeet;
        cEnd = cFeet;
        cShape = -1;
        cA = 1f;
        cB = 1f;
        Dim(ab, true);
        Stage(ab, EwFxTable.FIRE);
    }

    /// <summary>A dash, a blink or a leap: from where the caster stood to where they land.</summary>
    public void _Move(VRCPlayerApi who, int ab, int arm, Vector3 start, Vector3 to)
    {
        if (!Begin(who, ab, arm, start)) return;
        cFrom = start;
        cTo = to;
        cFeet = start;
        cAt = start;
        cEnd = to;
        cShape = -1;
        cA = 1f;
        cB = 1f;
        Vector3 way = to - start;
        way.y = 0f;
        if (way.sqrMagnitude > 0.0001f) cYaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        Dim(ab, true);
        Stage(ab, EwFxTable.FIRE);
    }

    /// <summary>
    /// Something that stays on the caster goes on or off: an aura, a stance, a stream from the hand.
    /// A stream is one arm's, so the Mender's two emitters start and stop apart.
    /// </summary>
    public void _Hold(VRCPlayerApi who, int ab, int arm, bool on)
    {
        if (!ready || !Utilities.IsValid(who) || ab <= 0 || ab >= EwFxTable.ABILITIES) return;
        StopLoops(who.playerId, ab, EwFxTable.HOLD, arm);
        if (!on) return;
        if (!Begin(who, ab, arm, Vector3.zero)) return;
        cAt = cFeet;
        cEnd = cFeet;
        cShape = -1;
        cA = 1f;
        cB = 1f;
        cDim = photosensitive ? EwTuning.FX_PHOTO_DIM : 1f;
        StartLoops(ab, EwFxTable.HOLD, 3600f, true);
    }

    /// <summary>An enemy's attack lands: a burst over its shape in the enemy's own red and orange, and a blow to hear.</summary>
    public void _Enemy(int shape, Vector3 at, float yaw, float a, float b, bool big)
    {
        if (!ready || shape < 0 || shape >= enemyFirst.Length || othersFx == 2) return;
        Vector3 gap = at - me.GetPosition();
        if (gap.sqrMagnitude > EwTuning.ENEMY_CULL * EwTuning.ENEMY_CULL) return;
        cWho = me;
        cMine = false;
        cTier = quality == 0 ? TierOther : TierParty;
        cAb = 0;
        cShape = shape;
        cA = a;
        cB = b;
        cYaw = yaw;
        cAt = at;
        cFeet = at;
        cHand = at + Vector3.up;
        cAim = Quaternion.Euler(0f, yaw, 0f);
        cEnd = at;
        cDim = 1f;
        Dim(0, false);
        int first = enemyFirst[shape];
        for (int k = 0; k < enemyCount[shape]; k++) Layer(first + k);
        Sound(big ? EwFxTable.ENEMY_CLIP_BIG : EwFxTable.ENEMY_CLIP, at, big ? 0.9f : 0.6f, 0.06f);
    }

    /// <summary>
    /// A move of EwMotion's: a class jump, the slide or a landing (the movement pivot of 27 November
    /// 2026). on: its start at once, and what it leaves running on the player for up to seconds;
    /// off: what it left running stops. at is where it starts and to where it ends, the far end of
    /// a blink or of a thread. A move's stages are the table's rows after the abilities'.
    /// </summary>
    public void _Travel(VRCPlayerApi who, int move, bool on, Vector3 at, Vector3 to, float seconds)
    {
        if (!ready || !Utilities.IsValid(who) || move < 0 || move >= EwFxTable.MOVES) return;
        int row = EwFxTable.ABILITIES + move;
        StopLoops(who.playerId, row, EwFxTable.HOLD, -1);
        if (!on) return;
        now = Time.time;
        cWho = who;
        cMine = who.isLocal;
        cAb = row;
        cArm = 1;                                   // a thread leaves the off hand
        healA = -1;
        if (cMine) cTier = TierOwn;
        else
        {
            if (othersFx == 2) return;
            Vector3 gap = who.GetPosition() - me.GetPosition();
            if (gap.sqrMagnitude > EwTuning.FX_CULL * EwTuning.FX_CULL) return;
            cTier = TierOther;
        }
        Body(who, cArm);
        cFeet = at;
        cFrom = at;
        cTo = to;
        cAt = at;
        cEnd = to;
        cTarget = to;
        cShape = -1;
        cA = 1f;
        cB = 1f;
        Vector3 way = to - at;
        way.y = 0f;
        if (way.sqrMagnitude > 0.0001f) cYaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        // movement is not a flash: it never counts toward the flash cap
        Dim(0, false);
        cExact = true;
        Stage(row, EwFxTable.FIRE);
        if (seconds > 0.05f) StartLoops(row, EwFxTable.HOLD, seconds, true);
        cExact = false;
    }

    // a move's thread runs to exactly where it caught, not to a body's height over a point on the ground
    private bool cExact;

    public override void OnPlayerLeft(VRCPlayerApi player)
    {
        if (Utilities.IsValid(player)) _Gone(player.playerId);
    }

    /// <summary>A player leaves: whatever stayed on them goes.</summary>
    public void _Gone(int playerId)
    {
        if (!ready) return;
        for (int i = 0; i < MaxLoops; i++)
        {
            if (loopUsed[i] && loopPlayer[i] == playerId) StopLoop(i);
        }
        for (int i = 0; i < MaxRepeats; i++)
        {
            if (repUsed[i] && (!Utilities.IsValid(repWho[i]) || repWho[i].playerId == playerId))
            {
                repUsed[i] = false;
                repeats--;
            }
        }
    }

    // =====================================================================================
    // once a frame
    // =====================================================================================

    public void _Tick()
    {
        if (!ready) return;
        now = Time.time;
        while (now >= bucketTime + BucketSeconds)
        {
            bucketTime += BucketSeconds;
            activeOnce -= bucket[bucketAt];
            bucket[bucketAt] = 0;
            bucketAt = (bucketAt + 1) % Buckets;
            if (now - bucketTime > 4f) bucketTime = now;       // after a long stall, start clean
        }
        if (activeOnce < 0) activeOnce = 0;

        if (pending > 0)
        {
            for (int i = 0; i < MaxPending; i++)
            {
                if (!pendUsed[i] || now < pendAt[i]) continue;
                pendUsed[i] = false;
                pending--;
                cTier = pendTier[i];
                cMine = cTier == TierOwn;
                cShape = pendShape[i];
                cA = pendA[i];
                cB = pendB[i];
                cYaw = pendYaw[i];
                cDim = pendDim[i];
                cHand = pendHand[i];
                cFeet = pendFeet[i];
                cAt = pendPlace[i];
                cEnd = pendEnd[i];
                cTarget = pendTarget[i];
                cFrom = pendFrom[i];
                cTo = pendTo[i];
                cAim = pendAim[i];
                int what = pendWhat[i];
                if (what >= 0) LayerNow(what);
                else CueNow(-1 - what);
            }
        }

        if (loops > 0)
        {
            for (int i = 0; i < MaxLoops; i++)
            {
                if (!loopUsed[i]) continue;
                if (now >= loopStopAt[i] || !Utilities.IsValid(loopWho[i]))
                {
                    StopLoop(i);
                    continue;
                }
                if (!loopFollows[i]) continue;
                Body(loopWho[i], loopArm[i]);
                PointOf(loopAnchor[i]);
                if (loopCopy[i] >= 0) roots[loopCopy[i]].SetPositionAndRotation(pPos, pRot);
                if (loopVoice[i] >= 0) loopVoices[loopVoice[i]].transform.position = pPos;
            }
        }

        if (repeats > 0)
        {
            for (int i = 0; i < MaxRepeats; i++)
            {
                if (!repUsed[i] || now < repNext[i]) continue;
                int ab = repAb[i];
                repLeft[i] -= 1;
                repNext[i] += abPulseGap[ab];
                bool last = repLeft[i] <= 0 || !Utilities.IsValid(repWho[i]);
                if (Utilities.IsValid(repWho[i])) _Land(repWho[i], ab, repArm[i], repAt[i], repYaw[i], repA[i], repB[i], true, repHeals[i], 0f);
                if (last)
                {
                    repUsed[i] = false;
                    repeats--;
                }
            }
        }
    }

    // =====================================================================================
    // who is casting, and where their hands and feet are
    // =====================================================================================

    /// <summary>Sets up the ability being played. False when it is not to be shown at all: too far, switched off, or not a real ability.</summary>
    private bool Begin(VRCPlayerApi who, int ab, int arm, Vector3 at)
    {
        if (!ready || !Utilities.IsValid(who) || ab <= 0 || ab >= EwFxTable.ABILITIES) return false;
        now = Time.time;
        cWho = who;
        cMine = who.isLocal;
        cAb = ab;
        cArm = arm;
        healA = -1;
        cExact = false;
        if (cMine) cTier = TierOwn;
        else
        {
            if (othersFx == 2) return false;
            Vector3 gap = who.GetPosition() - me.GetPosition();
            if (gap.sqrMagnitude > EwTuning.FX_CULL * EwTuning.FX_CULL) return false;
            cTier = TierOther;                    // party members become TierParty when parties are synced
        }
        Body(who, arm);
        cTarget = cFeet + Vector3.up;
        cFrom = cFeet;
        cTo = cFeet;
        return true;
    }

    /// <summary>
    /// Where a player's hand and feet are. The local player's come from the combat manager, which
    /// knows where it draws the weapons; another player's hand is their avatar's hand bone.
    /// </summary>
    private void Body(VRCPlayerApi who, int arm)
    {
        if (who.isLocal && combat != null)
        {
            cFeet = combat._Feet();
            cHand = combat._FxHand(arm);
            cAim = combat._FxAim(arm);
            cYaw = cAim.eulerAngles.y;
            return;
        }
        cFeet = who.GetPosition();
        Quaternion facing = who.GetRotation();
        cYaw = facing.eulerAngles.y;
        cAim = Quaternion.Euler(0f, cYaw, 0f);
        Vector3 hand = who.GetBonePosition(arm == 0 ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
        // an avatar without that bone gives the world's origin
        if (hand.sqrMagnitude < 0.0001f) hand = cFeet + Vector3.up * 1.2f + cAim * new Vector3(arm == 0 ? 0.25f : -0.25f, 0f, 0.3f);
        cHand = hand;
    }

    /// <summary>The ability's shape on the ground, and the far end a shot runs to.</summary>
    private void Shape(int ab, Vector3 at, float yaw, float a, float b)
    {
        cShape = abShape[ab];
        cA = a > 0f ? a : 1f;
        cB = b > 0f ? b : 1f;
        cYaw = yaw;
        cAt = at;
        Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        if (cShape == EwGeo.SHAPE_RECT) cEnd = at + forward * cA;
        else if (cShape == EwGeo.SHAPE_CONE) cEnd = at + forward * (cA * 0.85f);
        else cEnd = at;
        cFrom = cFeet;
        cTo = cEnd;
    }

    private bool Heals(int ab)
    {
        return (abFlags[ab] & EwAbilityTable.FLAG_HEAL) != 0;
    }

    // a weapon attack fired while Mending Rounds is on is drawn in the heal's colours
    private int healA = -1;
    private int healB = -1;
    private void HealColours()
    {
        healA = EwFxTable.HEAL_A;
        healB = EwFxTable.HEAL_B;
    }

    private float lastDim = 1f;

    /// <summary>
    /// How bright this stage is drawn. The weapon attack is always dim. Anything else counts as a
    /// flash, and a fourth flash inside one second is dim too (section 10's flash cap).
    /// </summary>
    private void Dim(int ab, bool counts)
    {
        float dim = 1f;
        if (photosensitive) dim = EwTuning.FX_PHOTO_DIM;
        else if (ab > 0 && abSlot[ab] == EwAbilityTable.SLOT_WEAPON) dim = EwTuning.FX_WEAPON_DIM;
        else if (counts)
        {
            // the oldest of the last three flashes: if it was under a second ago, this would be a fourth
            float oldest = flashAt[flashNext];
            if (now - oldest < 1f) dim = EwTuning.FX_FLASH_DIM;
            else
            {
                flashAt[flashNext] = now;
                flashNext = (flashNext + 1) % flashAt.Length;
            }
        }
        cDim = dim;
        lastDim = dim;
    }

    // =====================================================================================
    // stages, layers and cues
    // =====================================================================================

    private void Stage(int ab, int stage)
    {
        int at = ab * EwFxTable.STAGES + stage;
        // who sees what: a stranger sees the flash, the landing and the pulses, or with "fewer" the landing and pulses alone
        bool shown = true;
        if (cTier == TierOther)
        {
            if (stage == EwFxTable.HIT || stage == EwFxTable.WIND) shown = false;
            if (othersFx == 1 && stage == EwFxTable.FIRE) shown = false;
        }
        if (!shown) return;
        int first = stageFirst[at];
        for (int k = 0; k < stageCount[at]; k++)
        {
            firstLayer = k == 0 && stage == EwFxTable.LAND;
            Layer(first + k);
        }
        firstLayer = false;
        if (quiet) return;
        first = cueFirst[at];
        for (int k = 0; k < cueCount[at]; k++)
        {
            if (cueLoop[first + k] != 0) continue;      // a loop is a hold's
            Cue(first + k);
        }
    }

    private bool firstLayer;

    /// <summary>Plays a layer now, or puts it by with everything it needs if it comes a moment later.</summary>
    private void Layer(int layer)
    {
        if (layerDelay[layer] <= 0.001f)
        {
            LayerNow(layer);
            return;
        }
        Wait(layer, layerDelay[layer]);
    }

    private void Cue(int cue)
    {
        if (cueDelay[cue] <= 0.001f)
        {
            CueNow(cue);
            return;
        }
        Wait(-1 - cue, cueDelay[cue]);
    }

    private void Wait(int what, float delay)
    {
        for (int i = 0; i < MaxPending; i++)
        {
            if (pendUsed[i]) continue;
            pendUsed[i] = true;
            pending++;
            pendAt[i] = now + delay;
            pendWhat[i] = what;
            // a later layer of the first landing is not the first: the party tier shows it lite
            pendTier[i] = cTier;
            pendShape[i] = cShape;
            pendA[i] = cA;
            pendB[i] = cB;
            pendYaw[i] = cYaw;
            pendDim[i] = cDim;
            pendHand[i] = cHand;
            pendFeet[i] = cFeet;
            pendPlace[i] = cAt;
            pendEnd[i] = cEnd;
            pendTarget[i] = cTarget;
            pendFrom[i] = cFrom;
            pendTo[i] = cTo;
            pendAim[i] = cAim;
            return;
        }
    }

    private void LayerNow(int layer)
    {
        int a = healA >= 0 ? healA : layerA[layer];
        int b = healA >= 0 ? healB : layerB[layer];
        PlayLook(layerLook[layer], layerAnchor[layer], a, b, layerScale[layer], firstLayer);
    }

    private void CueNow(int cue)
    {
        float loud = cueVolume[cue];
        if (!cMine)
        {
            loud *= EwTuning.FX_OTHERS_VOLUME;
            if (othersFx == 1) loud *= 0.7f;
        }
        PointOf(cueAnchor[cue]);
        Sound(cueClip[cue], pPos, loud, cueJitter[cue]);
    }

    /// <summary>
    /// Plays one look: finds a free copy, puts it in place, colours it and starts the parts this
    /// viewer is shown. Returns the copy, or -1 when there is none free or the cap is reached.
    /// </summary>
    private int PlayLook(int look, int anchor, int colourA, int colourB, float size, bool first)
    {
        bool loop = lookLoop[look] != 0;
        int parts = lookParts[look];
        int shown = parts;
        // section 18: who sees every part and who sees the lite ones
        if (cTier == TierOther) shown = lookLite[look];
        else if (cTier == TierParty && !(first || quality == 2)) shown = lookLite[look];
        else if (cTier == TierOwn && quality == 0 && !first) shown = lookLite[look];
        int cap = (int)EwTuning.FX_MAX_SYSTEMS;
        if (activeOnce + activeLoops + shown > cap)
        {
            // past the cap the player's own effects drop to lite, and anyone else's are not shown
            if (!cMine) return -1;
            shown = lookLite[look];
            if (activeOnce + activeLoops + shown > cap) return -1;
        }

        int copy = -1;
        int firstCopy = lookFirst[look];
        float oldest = 0f;
        int oldestCopy = -1;
        for (int c = 0; c < lookCopies[look]; c++)
        {
            float until = busyUntil[firstCopy + c];
            if (until <= now)
            {
                copy = firstCopy + c;
                break;
            }
            if (until < now + 30f && (oldestCopy < 0 || until < oldest))
            {
                oldest = until;
                oldestCopy = firstCopy + c;
            }
        }
        // every copy busy: the player's own ability takes the one nearest its end, anyone else's goes without
        if (copy < 0)
        {
            if (!cMine || oldestCopy < 0) return -1;
            copy = oldestCopy;
        }

        Place(copy, look, anchor, size);
        int system = lookSystem[look] + (copy - firstCopy) * parts;
        int tints = lookTints[look];
        Color first1 = palette[colourA] * cDim;
        Color second = palette[colourB] * cDim;
        Color white = Color.white * cDim;
        for (int k = 0; k < shown; k++)
        {
            int tint = (tints >> (2 * k)) & 3;
            Color colour = tint == 0 ? first1 : (tint == 1 ? second : white);
            block.SetColor("_Tint", colour);
            block.SetColor("_Core", Color.Lerp(colour, white, 0.8f));
            renderers[system + k].SetPropertyBlock(block);
            // a system still inside its last run ignores Play, so it is stopped first; what it threw stays
            ParticleSystem part = systems[system + k];
            if (!loop) part.Stop();
            part.Play();
        }
        if (loop)
        {
            busyUntil[copy] = now + 7200f;
            activeLoops += shown;
        }
        else
        {
            float lasts = lookSeconds[look];
            busyUntil[copy] = now + lasts;
            int slot = (bucketAt + Mathf.Min(Buckets - 1, 1 + (int)(lasts / BucketSeconds))) % Buckets;
            bucket[slot] += shown;
            activeOnce += shown;
        }
        lastShown = shown;
        return copy;
    }

    private int lastShown;

    /// <summary>Where a layer's anchor is, into pPos and pRot.</summary>
    private void PointOf(int anchor)
    {
        pRot = Quaternion.Euler(0f, cYaw, 0f);
        if (anchor == EwFxTable.ANCHOR_HAND)
        {
            pPos = cHand;
            pRot = cAim;
        }
        else if (anchor == EwFxTable.ANCHOR_SELF) pPos = cFeet;
        else if (anchor == EwFxTable.ANCHOR_CHEST) pPos = cFeet + Vector3.up * 1.1f;
        else if (anchor == EwFxTable.ANCHOR_TARGET) pPos = cTarget;
        else if (anchor == EwFxTable.ANCHOR_END) pPos = cEnd;
        else if (anchor == EwFxTable.ANCHOR_FROM) pPos = cFrom;
        else pPos = cAt;
    }

    /// <summary>Moves, turns and scales a copy to fit the ability: see fx_looks.py for what each fit means.</summary>
    private void Place(int copy, int look, int anchor, float size)
    {
        Transform t = roots[copy];
        int fit = lookFit[look];
        if (fit == EwFxTable.FIT_BEAM)
        {
            Vector3 start = cHand;
            Vector3 end = cExact ? cEnd : cEnd + Vector3.up * (cShape == EwGeo.SHAPE_CIRCLE || cShape == EwGeo.SHAPE_RING ? 0.2f : 1f);
            if (anchor == EwFxTable.ANCHOR_PATH)
            {
                start = cFrom + Vector3.up * 0.9f;
                end = cTo + Vector3.up * 0.9f;
            }
            Vector3 run = end - start;
            float length = run.magnitude;
            if (length < 0.1f)
            {
                run = cAim * Vector3.forward;
                length = 0.1f;
            }
            else run = run / length;
            // straight up or down has no "up" to hold to
            Vector3 up = Mathf.Abs(run.y) > 0.98f ? Vector3.forward : Vector3.up;
            t.SetPositionAndRotation(start, Quaternion.LookRotation(run, up));
            t.localScale = new Vector3(size, size, length);
            return;
        }
        PointOf(anchor);
        if (fit == EwFxTable.FIT_POINT)
        {
            t.SetPositionAndRotation(pPos, pRot);
            t.localScale = new Vector3(size, size, size);
            return;
        }
        // fitted to the ground: lifted a finger's width so it does not fight the floor
        Vector3 scale;
        if (fit == EwFxTable.FIT_LANE) scale = new Vector3(cB * size, 1f, cA);
        else if (fit == EwFxTable.FIT_CONE) scale = new Vector3(Mathf.Tan(Mathf.Min(cB, 170f) * 0.5f * Mathf.Deg2Rad) * cA * size, 1f, cA);
        else
        {
            float radius = cA;
            if (cShape == EwGeo.SHAPE_RING || cShape == EwGeo.SHAPE_RECT) radius = cB;
            if (cShape < 0) radius = 1f;
            if (fit == EwFxTable.FIT_RADIUS && lookFront[look] != 0 && anchor == EwFxTable.ANCHOR_SHAPE
                && (cShape == EwGeo.SHAPE_CONE || cShape == EwGeo.SHAPE_RECT))
            {
                // over the middle of a swing's reach, ahead of the caster
                radius = cA * 0.5f;
                if (cShape == EwGeo.SHAPE_RECT && cB * 0.5f > radius) radius = cB * 0.5f;
                pPos += pRot * Vector3.forward * (cA * 0.5f);
            }
            radius *= size;
            scale = new Vector3(radius, 1f, radius);
        }
        pPos.y += 0.04f;
        t.SetPositionAndRotation(pPos, pRot);
        t.localScale = scale;
    }

    // =====================================================================================
    // loops
    // =====================================================================================

    /// <summary>Starts every layer and looping cue of a stage that stays: a wind-up, a field, an aura.</summary>
    private void StartLoops(int ab, int stage, float seconds, bool follows)
    {
        int at = ab * EwFxTable.STAGES + stage;
        int first = stageFirst[at];
        bool sounded = false;
        for (int k = 0; k < stageCount[at]; k++)
        {
            int layer = first + k;
            int look = layerLook[layer];
            int anchor = layerAnchor[layer];
            // only what is fixed to the caster follows the caster
            bool onCaster = anchor == EwFxTable.ANCHOR_HAND || anchor == EwFxTable.ANCHOR_SELF || anchor == EwFxTable.ANCHOR_CHEST;
            int a = healA >= 0 ? healA : layerA[layer];
            int b = healA >= 0 ? healB : layerB[layer];
            int copy = PlayLook(look, anchor, a, b, layerScale[layer], false);
            if (copy < 0) continue;
            int slot = FreeLoop();
            if (slot < 0)
            {
                // nowhere to remember it, so a loop could not be stopped later: it is stopped now
                if (lookLoop[look] != 0) StopCopy(copy, look, lastShown);
                continue;
            }
            Remember(slot, copy, look, lastShown, anchor, ab, stage, seconds, follows && onCaster);
            if (lookLoop[look] == 0)
            {
                // a one-off look in a wind-up plays out by itself: only its place is followed
                loopStopAt[slot] = Mathf.Min(loopStopAt[slot], now + lookSeconds[look]);
                loopShown[slot] = 0;
            }
            if (!sounded) sounded = LoopSound(slot, ab, stage);
        }
        if (!sounded && cueCount[at] > 0)
        {
            // a stage with sound and no layer that could play still sounds
            int slot = FreeLoop();
            if (slot < 0) return;
            Remember(slot, -1, 0, 0, EwFxTable.ANCHOR_HAND, ab, stage, seconds, follows);
            if (!LoopSound(slot, ab, stage))
            {
                loopUsed[slot] = false;
                loops--;
            }
        }
    }

    private int FreeLoop()
    {
        for (int i = 0; i < MaxLoops; i++)
        {
            if (!loopUsed[i]) return i;
        }
        return -1;
    }

    private void Remember(int slot, int copy, int look, int shown, int anchor, int ab, int stage, float seconds, bool follows)
    {
        loopUsed[slot] = true;
        loops++;
        loopCopy[slot] = copy;
        loopLook[slot] = look;
        loopShown[slot] = shown;
        loopAnchor[slot] = anchor;
        loopPlayer[slot] = cWho.playerId;
        loopWho[slot] = cWho;
        loopAb[slot] = ab;
        loopStage[slot] = stage;
        loopArm[slot] = cArm;
        loopStopAt[slot] = now + seconds;
        loopFollows[slot] = follows;
        loopVoice[slot] = -1;
        loopRiser[slot] = -1;
    }

    /// <summary>The sound of a stage that stays: a loop on a looping voice, or a rising sound that is cut when the wind-up ends.</summary>
    private bool LoopSound(int slot, int ab, int stage)
    {
        if (cTier == TierOther && stage == EwFxTable.WIND) return false;
        int at = ab * EwFxTable.STAGES + stage;
        int first = cueFirst[at];
        bool any = false;
        for (int k = 0; k < cueCount[at]; k++)
        {
            int cue = first + k;
            float loud = cueVolume[cue] * (cMine ? 1f : EwTuning.FX_OTHERS_VOLUME);
            PointOf(cueAnchor[cue]);
            if (cueLoop[cue] != 0)
            {
                if (loopVoice[slot] >= 0 || loopVoices == null) continue;
                for (int v = 0; v < loopVoices.Length; v++)
                {
                    AudioSource voice = loopVoices[v];
                    if (voice == null || voice.isPlaying) continue;
                    voice.transform.position = pPos;
                    voice.clip = clips[cueClip[cue]];
                    voice.volume = loud * EwTuning.FX_SOUND_VOLUME;
                    voice.pitch = 1f;
                    voice.Play();
                    loopVoice[slot] = v;
                    any = true;
                    break;
                }
            }
            else if (stage == EwFxTable.WIND && loopRiser[slot] < 0)
            {
                int voice = Sound(cueClip[cue], pPos, loud, cueJitter[cue]);
                loopRiser[slot] = voice;
                if (voice >= 0) riserOwner[voice] = slot + 1;
                any = true;
            }
        }
        return any;
    }

    /// <summary>Stops what one player's ability left looping at one stage. arm is -1 for either arm.</summary>
    private void StopLoops(int playerId, int ab, int stage, int arm)
    {
        if (loops <= 0) return;
        for (int i = 0; i < MaxLoops; i++)
        {
            if (!loopUsed[i] || loopPlayer[i] != playerId || loopAb[i] != ab || loopStage[i] != stage) continue;
            if (arm >= 0 && loopArm[i] != arm) continue;
            StopLoop(i);
        }
    }

    private void StopLoop(int slot)
    {
        if (!loopUsed[slot]) return;
        loopUsed[slot] = false;
        loops--;
        if (loopCopy[slot] >= 0 && loopShown[slot] > 0) StopCopy(loopCopy[slot], loopLook[slot], loopShown[slot]);
        if (loopVoice[slot] >= 0 && loopVoices[loopVoice[slot]] != null) loopVoices[loopVoice[slot]].Stop();
        loopVoice[slot] = -1;
        // a rising sound still going is cut: the cast it rose for is over
        int riser = loopRiser[slot];
        if (riser >= 0 && riserOwner[riser] == slot + 1)
        {
            riserOwner[riser] = 0;
            if (voices[riser] != null && voiceUntil[riser] > Time.time)
            {
                voices[riser].Stop();
                voiceUntil[riser] = 0f;
            }
        }
        loopRiser[slot] = -1;
    }

    /// <summary>Stops a looping copy from emitting. What it has already thrown fades by itself, and then the copy is free.</summary>
    private void StopCopy(int copy, int look, int shown)
    {
        int system = lookSystem[look] + (copy - lookFirst[look]) * lookParts[look];
        for (int k = 0; k < shown; k++) systems[system + k].Stop();
        busyUntil[copy] = Time.time + 1.4f;
        activeLoops -= shown;
        if (activeLoops < 0) activeLoops = 0;
    }

    /// <summary>Another player's ability that pulses: the pulses still to come.</summary>
    private void Repeat(int ab, int arm, Vector3 at, float yaw, float a, float b, bool heals)
    {
        for (int i = 0; i < MaxRepeats; i++)
        {
            if (repUsed[i]) continue;
            repUsed[i] = true;
            repeats++;
            repAb[i] = ab;
            repArm[i] = arm;
            repLeft[i] = abPulses[ab] - 1;
            repNext[i] = now + abPulseGap[ab];
            repAt[i] = at;
            repYaw[i] = yaw;
            repA[i] = a;
            repB[i] = b;
            repHeals[i] = heals;
            repWho[i] = cWho;
            return;
        }
    }

    // =====================================================================================
    // sound
    // =====================================================================================

    private int[] riserOwner;          // each voice: the loop whose rising sound it plays, plus one, or 0

    /// <summary>
    /// Plays a clip once from a point, on the voice that has been quiet longest. Its pitch strays
    /// a little each time, so a held trigger never sounds like a loop. Returns the voice, or -1.
    /// </summary>
    private int Sound(int clip, Vector3 at, float loud, float stray)
    {
        if (voices == null || voices.Length == 0 || clips == null || clip < 0 || clip >= clips.Length || clips[clip] == null) return -1;
        float t = Time.time;
        int best = voiceNext;
        float bestUntil = voiceUntil[best];
        for (int i = 0; i < voices.Length && bestUntil > t; i++)
        {
            int v = (voiceNext + i) % voices.Length;
            if (voiceUntil[v] < bestUntil)
            {
                best = v;
                bestUntil = voiceUntil[v];
            }
        }
        voiceNext = (best + 1) % voices.Length;
        AudioSource voice = voices[best];
        if (voice == null) return -1;
        float pitch = 1f + Random.Range(-stray, stray);
        voice.Stop();
        voice.transform.position = at;
        voice.clip = clips[clip];
        voice.pitch = pitch;
        voice.volume = Mathf.Clamp01(loud * EwTuning.FX_SOUND_VOLUME);
        voice.Play();
        voiceUntil[best] = t + clips[clip].length / pitch;
        riserOwner[best] = 0;
        return best;
    }
}
