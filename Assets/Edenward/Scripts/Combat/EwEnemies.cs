using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.UdonNetworkCalling;
using VRC.Udon.Common;
using VRC.Udon.Common.Interfaces;

/// <summary>
/// The enemy manager of one zone (design document, sections 10, 15 and 21, and the Network
/// specification tab). It is the one synced behaviour that carries every enemy of the zone.
///
/// Who decides what:
///   - The instance master owns this object and runs every enemy: who it fights, where it walks,
///     what it casts, how much health it has left, when it returns. Nobody else changes those.
///   - Each client decides its own hits. An ability that lands on an enemy is worked out by the
///     player who used it, and the damage goes to the master as a report a few times a second.
///   - Each client decides whether an enemy's attack hit its own player: when a cast lands, it
///     tests its own player's feet against the shape.
///
/// What crosses the network:
///   - master to everyone: six whole numbers for each enemy (EwNet), sent when a cast starts or
///     ends at once, and otherwise at most four times a second while anything changes;
///   - client to master: NetHits (damage and threat, batched), NetInterrupt, NetTaunt, NetExpose.
///
/// Every client moves the enemies itself, toward whoever the master says they fight, and the
/// master's own positions correct them with each send. A cast is drawn from its attack, its start
/// time on the server's clock, its aim point and its yaw, so a player who joins in the middle of
/// one sees it part-filled. When the master leaves, VRChat gives this object to the new master,
/// who carries on from the synced numbers after a short pause.
///
/// It has no Update of its own. The combat manager calls _Tick once a frame.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class EwEnemies : UdonSharpBehaviour
{
    [Header("Parts, set by Edenward > Build proving ground")]
    public EwCombat combat;
    [Tooltip("The local player's inventory: told when an enemy this player earned falls, so it can roll their loot.")]
    public EwInventory inventory;
    [Tooltip("The quests, told when an enemy this player had a hand in falls (design section 13, defeat).")]
    public EwQuests quests;
    [Tooltip("Experience for what falls (code drop 46).")]
    public EwLevels levels;
    [Tooltip("The starting battlefield has no loot of its own (design document, section 14): its enemies give experience and count for quests, and drop nothing.")]
    public bool noLoot = false;
    public EwTelegraphs telegraphs;
    [Tooltip("One for each enemy: its body, its plate, and what the combat manager's hit tests see.")]
    public EwDummy[] views;
    [Tooltip("Each enemy's kind: a row of the enemy table.")]
    public int[] kinds;
    [Tooltip("Each enemy's pack. The enemies of one pack join a fight together and give it up together.")]
    public int[] packs;
    [Tooltip("True for an enemy held in reserve: it is put away until a summon of its pack calls it, and again when the fight is given up.")]
    public bool[] reserve;
    [Header("A fight with a meter: the Pattern Store")]
    [Tooltip("Where a banish sends its target, and the way they face: the Print Floor.")]
    public Transform banishPoint;
    [Tooltip("The middle of the Print Floor. A player who stays within Print Floor Radius of it loses their Feedback.")]
    public Transform printFloor;
    public float printFloorRadius = 40f;
    [Tooltip("The gauge on the arena's wall: its words, and the bar that grows upward with the meter.")]
    public Text meterText;
    public Transform meterFill;
    [Tooltip("A line of test words: who the master is, how much is sent, and how many enemies are awake.")]
    public Text debugText;
    [Tooltip("The layers that count as ground. 2049 is Default and Environment.")]
    public int groundLayers = 2049;

    private const int Slots = 40;             // players an enemy can hold a grudge against at once
    private const int MaxAttacks = 15;        // attacks one kind can have
    private const int MaxShapes = EwEnemyTable.MAX_SHAPES;
    private const float Never = 1e30f;        // when a reserve returns by itself

    // ---- what the master sends: six numbers for each enemy, packed by EwNet ----
    [UdonSynced] private int[] sA = new int[0];
    [UdonSynced] private int[] sHealth = new int[0];
    [UdonSynced] private int[] sPos = new int[0];
    [UdonSynced] private int[] sAim = new int[0];
    [UdonSynced] private int[] sStart = new int[0];
    [UdonSynced] private int[] sExposed = new int[0];
    [UdonSynced] private int sMeter;          // the meter of a fight that has one: Erasure, 0 to 100
    [UdonSynced] private byte[] sTop = new byte[0];     // each enemy's target's threat on a log scale, ten steps to a doubling: what a threat meter measures against
    private float[] topThreat;                // that threat, read back
    private float[] myThreat;                 // this client: the local player's own threat on each enemy, kept by the master's rules
    private float threatShare;                // the meter: the largest share of a pull on anything in the fight
    private bool threatAggro;
    private int threatOn = -1;
    [UdonSynced] private int sLoot;           // the number each player rolls their own loot from: the master draws a new one with every death
    private int lootSeed = 1;
    private bool[] tagged;                    // this client: the local player has hit it since it last stood idle

    // ---- the enemy table ----
    private string[] tName;
    private int[] tRank;
    private int[] tLevel;
    private int[] tLootSet;
    private float[] tHealth;
    private float[] tSpeed;
    private float[] tNotice;
    private float[] tReach;
    private int[] tPips;
    private int[] tPhases;
    private int[] tParty;
    private int[] tLeast;
    private float[] tEnrage;
    private int[] tAttackStart;
    private int[] tAttackCount;
    private string[] aName;
    private int[] aShape;
    private float[] aA;
    private float[] aB;
    private int[] aPlace;
    private float[] aRange;
    private float[] aCast;
    private float[] aRecover;
    private float[] aCooldown;
    private float[] aPower;
    private int[] aWeight;
    private int[] aPhase;
    private int[] aShapes;
    private float[] aGap;
    private float[] aSpread;
    private int[] aFlags;
    private int[] aThen;

    // ---- every client: each enemy as it stands now ----
    private int n;
    private bool ready;
    private Vector3 origin;           // this object's own position: packed positions are measured from it
    private Vector3[] home;
    private float[] homeYaw;
    private int[] state;
    private float[] health;
    private float[] full;             // full health, which a boss's group size raises
    private int[] pips;
    private int[] cast;               // 0 for none; otherwise the attack's place among its kind's, plus 1
    private int[] castStart;          // server time, in milliseconds
    private Vector3[] aim;
    private float[] castYaw;
    private int[] target;             // a player id, or -1
    private int[] group;
    private int[] enrage;
    private int[] exposed;            // server time it ends, in milliseconds; 0 when it is not Exposed
    private Vector3[] pos;
    private float[] facing;
    private float[] shownYaw;
    private Vector3[] drift;          // what is left of the master's last correction
    private Vector3[] grounded;       // where the ground was last measured, and its height
    // the shapes on the ground
    private int[] drawn;              // the cast the shapes belong to, by its start time; 0 for none
    private int[] drawnRow;           // that cast's attack, its yaw and its enrage, kept so that it can still land once the cast is over
    private float[] drawnYaw;
    private int[] drawnEnrage;
    private int[] tele;               // n x MaxShapes telegraph numbers, -1 for none
    private bool[] landed;            // n x MaxShapes
    private Vector3[] shapeAt;        // n x MaxShapes
    private int[] shownCast;          // the cast whose name is on the plate
    private int[] twin;               // for one of two bosses fought together: the other. -1 for everything else
    // the marks: the circles of a cast that follow players (spread and stack), and the cast that hits everyone.
    // One such cast is drawn at a time
    private int markOf = -1;          // the enemy whose cast it is, -1 for none
    private int markCast;             // that cast's start time
    private int markRow;
    private int markEnrage;
    private bool markLanded;
    private int[] markTele;           // one for each entry of `everyone`; a stack uses the first
    private int[] markId;             // the player each circle follows
    private Vector3[] markAt;         // where each circle is
    private int markHigh;             // entries in use
    // the meter of a fight that has one, and what goes with it
    private int meter;                // 0 to 100
    private int meterBoss = -1;       // the enemy whose fight the meter belongs to: one with an attack that raises it. -1 when nothing here has one
    private bool[] raidPack;          // which enemies share a pack with a boss built for ten or more
    private bool[] hasErase;          // which enemies have an attack that raises the meter
    [Tooltip("Seconds after its last stack at which Feedback wears off. 0: it lasts until the Print Floor clears it, as in the Pattern Store.")]
    public float feedbackFades = 0f;
    [Tooltip("On: what is killed stays dead until the Reset post is used, as in a raid. Off: it returns after a minute or two, as in the open world.")]
    public bool stayDead = false;
    private bool[] culled;            // this client: too far from the local player to be shown or to draw its casts
    private float feedbackAt;
    private int shownMeter = -1;
    private bool erased;              // this client's player has taken the end of a full meter
    private float wipeAt;             // the master: when a full meter ends the fight
    private int[] copyQueue;          // the master: players a copied mark has passed to, waiting for theirs
    private int copyCount;
    private int forcedMark = -1;
    private int feedback;             // stacks on this client's own player
    private float feedbackClear;      // seconds they have spent on the Print Floor
    // Shredded: what a sunder attack leaves on this client's own player
    private int shredded;
    private float shreddedUntil;
    private int[] shownState;

    // ---- the master only ----
    private float[] threat;           // n x Slots
    private int[] slotPlayer;         // the player id of each slot, -1 when free
    private float[] nextThink;
    private float[] nextAttack;
    private float[] attackReady;      // n x MaxAttacks: when each attack's cooldown ends
    private float[] respawnAt;
    private float[] fightStart;
    private float[] tauntUntil;
    private int[] tauntBy;
    private bool dirty;               // something changed: send with the next batch
    private bool urgent;              // a cast started or ended: send at once
    private float lastSend = -10f;
    private bool wasMine;
    private float pauseUntil;
    private VRCPlayerApi[] everyone;
    private int everyoneCount;
    private float everyoneAt = -10f;

    // ---- every client: its own hits, waiting to go to the master ----
    private float[] outDamage;
    private float[] outThreat;
    private float outHealing;
    private float nextReport;

    // ---- the test line ----
    private int bytesSent;
    private float bytesSince;
    private float kbPerSecond;
    private float debugAt;
    private int sends;

    private void Start()
    {
        if (views == null || kinds == null || packs == null || views.Length == 0 || kinds.Length != views.Length || packs.Length != views.Length)
        {
            Debug.LogError("[EwEnemies] Views, Kinds and Packs must be lists of the same length. Build the proving ground again from the Edenward menu.");
            return;
        }
        if (combat == null || telegraphs == null)
        {
            Debug.LogError("[EwEnemies] Combat or Telegraphs is not set. Build the proving ground again from the Edenward menu.");
            return;
        }
        tName = EwEnemyTable.Name();
        tRank = EwEnemyTable.Rank();
        tLevel = EwEnemyTable.Level();
        tHealth = EwEnemyTable.Health();
        tSpeed = EwEnemyTable.Speed();
        tNotice = EwEnemyTable.Notice();
        tReach = EwEnemyTable.Reach();
        tPips = EwEnemyTable.Pips();
        tPhases = EwEnemyTable.Phases();
        tParty = EwEnemyTable.Party();
        tLootSet = EwEnemyTable.LootSet();
        tLeast = EwEnemyTable.Least();
        tEnrage = EwEnemyTable.Enrage();
        tAttackStart = EwEnemyTable.AttackStart();
        tAttackCount = EwEnemyTable.AttackCount();
        aName = EwEnemyTable.AttackName();
        aShape = EwEnemyTable.AttackShape();
        aA = EwEnemyTable.AttackA();
        aB = EwEnemyTable.AttackB();
        aPlace = EwEnemyTable.AttackPlace();
        aRange = EwEnemyTable.AttackRange();
        aCast = EwEnemyTable.AttackCast();
        aRecover = EwEnemyTable.AttackRecover();
        aCooldown = EwEnemyTable.AttackCooldown();
        aPower = EwEnemyTable.AttackPower();
        aWeight = EwEnemyTable.AttackWeight();
        aPhase = EwEnemyTable.AttackPhase();
        aShapes = EwEnemyTable.AttackShapes();
        aGap = EwEnemyTable.AttackGap();
        aSpread = EwEnemyTable.AttackSpread();
        aFlags = EwEnemyTable.AttackFlags();
        aThen = EwEnemyTable.AttackThen();

        n = views.Length;
        origin = transform.position;
        home = new Vector3[n];
        homeYaw = new float[n];
        state = new int[n];
        health = new float[n];
        full = new float[n];
        pips = new int[n];
        cast = new int[n];
        castStart = new int[n];
        aim = new Vector3[n];
        castYaw = new float[n];
        target = new int[n];
        group = new int[n];
        enrage = new int[n];
        exposed = new int[n];
        pos = new Vector3[n];
        facing = new float[n];
        shownYaw = new float[n];
        drift = new Vector3[n];
        grounded = new Vector3[n];
        drawn = new int[n];
        drawnRow = new int[n];
        drawnYaw = new float[n];
        drawnEnrage = new int[n];
        tele = new int[n * MaxShapes];
        landed = new bool[n * MaxShapes];
        shapeAt = new Vector3[n * MaxShapes];
        shownCast = new int[n];
        shownState = new int[n];
        threat = new float[n * Slots];
        slotPlayer = new int[Slots];
        nextThink = new float[n];
        nextAttack = new float[n];
        attackReady = new float[n * MaxAttacks];
        respawnAt = new float[n];
        fightStart = new float[n];
        tauntUntil = new float[n];
        tauntBy = new int[n];
        outDamage = new float[n];
        tagged = new bool[n];
        culled = new bool[n];
        topThreat = new float[n];
        myThreat = new float[n];
        outThreat = new float[n];
        everyone = new VRCPlayerApi[100];
        markTele = new int[everyone.Length];
        markId = new int[everyone.Length];
        markAt = new Vector3[everyone.Length];
        for (int i = 0; i < markTele.Length; i++) markTele[i] = -1;
        if (reserve == null || reserve.Length != n) reserve = new bool[n];
        copyQueue = new int[16];
        for (int s = 0; s < Slots; s++) slotPlayer[s] = -1;
        for (int i = 0; i < n * MaxShapes; i++) tele[i] = -1;
        for (int i = 0; i < n; i++)
        {
            if (views[i] == null || kinds[i] < 0 || kinds[i] >= EwEnemyTable.KINDS)
            {
                Debug.LogError("[EwEnemies] Enemy " + i.ToString() + " has no view or an unknown kind.");
                return;
            }
            Transform t = views[i].transform;
            home[i] = t.position;
            homeYaw[i] = t.eulerAngles.y;
            pos[i] = home[i];
            grounded[i] = home[i];
            facing[i] = homeYaw[i];
            shownYaw[i] = homeYaw[i];
            state[i] = EwNet.IDLE;
            group[i] = LeastOf(i);
            full[i] = EwNet.GroupHealth(tHealth[kinds[i]], group[i]);
            health[i] = full[i];
            pips[i] = PipsOf(i);
            if (reserve[i])
            {
                // held back until its pack's summon
                state[i] = EwNet.DEAD;
                health[i] = 0f;
                respawnAt[i] = Never;
            }
            target[i] = -1;
            tauntBy[i] = -1;
            shownCast[i] = -1;
            shownState[i] = -1;
            nextThink[i] = EwTuning.ENEMY_THINK * i / n;        // staggered, so no one frame carries every enemy's thinking
        }
        // twins: two bosses built for a group in one pack. They join a fight together and keep one clock
        raidPack = new bool[n];
        for (int i = 0; i < n; i++)
        {
            for (int j = 0; j < n; j++)
            {
                if (packs[j] == packs[i] && tParty[kinds[j]] >= 10) raidPack[i] = true;
            }
        }
        twin = new int[n];
        for (int i = 0; i < n; i++)
        {
            twin[i] = -1;
            if (tRank[kinds[i]] != EwEnemyTable.RANK_BOSS || tParty[kinds[i]] < 2) continue;
            for (int j = 0; j < n; j++)
            {
                if (j != i && packs[j] == packs[i] && tRank[kinds[j]] == EwEnemyTable.RANK_BOSS && tParty[kinds[j]] > 1) twin[i] = j;
            }
        }
        hasErase = new bool[n];
        for (int i = 0; i < n; i++)
        {
            int first = tAttackStart[kinds[i]];
            for (int k = 0; k < tAttackCount[kinds[i]]; k++)
            {
                if ((aFlags[first + k] & EwEnemyTable.FLAG_ERASE) != 0) hasErase[i] = true;
            }
            if (hasErase[i] && meterBoss < 0) meterBoss = i;
        }
        ready = true;
        if (Networking.IsOwner(gameObject))
        {
            PackAll();
            RequestSerialization();
        }
        else
        {
            OnDeserialization();          // the master's numbers may have arrived before this ran
        }
        Debug.Log("[EwEnemies] Ready: " + n.ToString() + " enemies.");
    }

    // =====================================================================================
    // the frame
    // =====================================================================================

    /// <summary>Once a frame, from the combat manager.</summary>
    public void _Tick(float dt)
    {
        if (!ready) return;
        float now = Time.time;
        int ms = ServerNow();
        bool mine = Networking.IsOwner(gameObject);
        if (mine && !wasMine) TakeOver(now);
        wasMine = mine;
        if (now >= everyoneAt)
        {
            // every client keeps the list: the master to think, the others to draw the marks on players
            everyoneAt = now + 1f;
            everyoneCount = VRCPlayerApi.GetPlayerCount();
            if (everyoneCount > everyone.Length) everyoneCount = everyone.Length;
            VRCPlayerApi.GetPlayers(everyone);
        }
        Vector3 feet = combat._Feet();
        bool down = combat._Downed();
        for (int i = 0; i < n; i++)
        {
            if (mine && now >= nextThink[i])
            {
                nextThink[i] = now + EwTuning.ENEMY_THINK;
                Think(i, now, ms);
            }
            // too far from this player to matter: it is not shown and its casts are not drawn. The master still thinks and moves it
            float dx = pos[i].x - feet.x;
            float dz = pos[i].z - feet.z;
            float reach = EwTuning.ENEMY_CULL + (culled[i] ? 0f : EwTuning.ENEMY_CULL_MARGIN);
            bool far = dx * dx + dz * dz > reach * reach;
            if (far != culled[i])
            {
                culled[i] = far;
                if (far) Cull(i, ms, feet, down);
                else shownState[i] = -1;          // seen again: Show puts it back as it now is
            }
            if (mine || !far) Simulate(i, dt, ms);
            if (far) continue;
            Draw(i, ms, feet, down);
            Show(i, dt, now, ms);
        }
        if (meterBoss >= 0)
        {
            // a manager with more than one such fight: the meter belongs to whichever is being fought now, and starts from nothing
            if (state[meterBoss] != EwNet.COMBAT)
            {
                for (int i = 0; i < n; i++)
                {
                    if (!hasErase[i] || state[i] != EwNet.COMBAT) continue;
                    if (mine && packs[i] != packs[meterBoss]) meter = 0;
                    meterBoss = i;
                    break;
                }
            }
            TickMeter(dt, now, mine, feet, down);
        }
        if (mine) Flush(now);
        Report(now);
        if (debugText != null && now >= debugAt) DebugLine(now, mine);
    }

    private int ServerNow()
    {
        int ms = Networking.GetServerTimeInMilliseconds();
        return ms == 0 ? 1 : ms;          // 0 means "no time" in the synced numbers
    }

    private float SecondsSince(int ms, int startMs)
    {
        return (ms - startMs) * 0.001f;
    }

    private float Flat(Vector3 a, Vector3 b)
    {
        float dx = a.x - b.x;
        float dz = a.z - b.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    private float GroundAt(Vector3 p)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(p.x, p.y + 30f, p.z), Vector3.down, out hit, 80f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return p.y;
    }

    private int RowOf(int i)
    {
        return tAttackStart[kinds[i]] + cast[i] - 1;
    }

    private bool IsExposed(int i, int ms)
    {
        return exposed[i] != 0 && exposed[i] - ms > 0;
    }

    // =====================================================================================
    // the master: thinking
    // =====================================================================================

    private void Think(int i, float now, int ms)
    {
        int st = state[i];
        if (st == EwNet.DEAD)
        {
            if (now >= respawnAt[i] && !PlayerWithin(home[i], EwTuning.ENEMY_RESPAWN_CLEAR)) Respawn(i);
            return;
        }
        if (st == EwNet.RESET)
        {
            if (Flat(pos[i], home[i]) < 0.5f)
            {
                state[i] = EwNet.IDLE;
                pos[i] = home[i];
                health[i] = full[i];
                urgent = true;
            }
            return;
        }
        if (st == EwNet.IDLE)
        {
            int seen = Noticed(i);
            if (seen >= 0) Engage(i, seen, now);
            return;
        }

        // in a fight
        if (cast[i] != 0)
        {
            int row = RowOf(i);
            // a moment past its end, so that every client's own frame lands the last shape first
            if (SecondsSince(ms, castStart[i]) >= EwNet.CastLength(aCast[row], aShapes[row], aGap[row], aFlags[row]) + 0.05f) FinishCast(i, row, now, ms);
            return;
        }
        if (Flat(pos[i], home[i]) > LeashOf(i))
        {
            ResetPack(i, now);
            return;
        }
        int t = PickTarget(i, now);
        if (t < 0)
        {
            ResetPack(i, now);
            return;
        }
        if (t != target[i])
        {
            target[i] = t;
            dirty = true;
        }
        if (tRank[kinds[i]] == EwEnemyTable.RANK_BOSS)
        {
            // the soft enrage: after ENRAGE_AFTER seconds its hits grow step by step
            int steps = 0;
            float over = now - fightStart[i] - EnrageAfter(i);
            if (over >= 0f) steps = Mathf.Clamp(Mathf.FloorToInt(over / EwTuning.ENRAGE_EVERY) + 1, 0, 15);
            if (steps != enrage[i])
            {
                enrage[i] = steps;
                dirty = true;
            }
        }
        if (twin[i] >= 0)
        {
            // one twin never fights without the other
            if (state[twin[i]] == EwNet.IDLE) Engage(twin[i], t, now);
            // the second of two twins keeps the first one's time: it starts what the first starts, in the same moment
            if (twin[i] < i && state[twin[i]] == EwNet.COMBAT) return;
        }
        if (now < pauseUntil || now < nextAttack[i] || IsExposed(i, ms)) return;
        if (copyCount > 0)
        {
            // a mark that was copied: whoever it passed to is marked at once, whatever the attack's cooldown
            int copy = -1;
            int first = tAttackStart[kinds[i]];
            for (int k = 0; k < tAttackCount[kinds[i]]; k++)
            {
                if ((aFlags[first + k] & EwEnemyTable.FLAG_COPY) != 0) copy = k;
            }
            if (copy >= 0)
            {
                copyCount--;
                if (Utilities.IsValid(VRCPlayerApi.GetPlayerById(copyQueue[copyCount])) && !combat._PlayerDown(copyQueue[copyCount]))
                {
                    forcedMark = copyQueue[copyCount];
                    StartCast(i, copy, t, now, ms);
                    forcedMark = -1;
                    return;
                }
            }
        }
        int pick = PickAttack(i, t, now);
        if (pick >= 0) Begin(i, pick, t, now, ms);
    }

    /// <summary>The nearest player this enemy notices: standing, not hidden, within its notice range. -1 for none.</summary>
    private int Noticed(int i)
    {
        float reach = tNotice[kinds[i]];
        int best = -1;
        float bestAt = reach;
        for (int p = 0; p < everyoneCount; p++)
        {
            VRCPlayerApi player = everyone[p];
            if (!Utilities.IsValid(player)) continue;
            float d = Flat(player.GetPosition(), pos[i]);
            if (d > bestAt) continue;
            if (combat._PlayerOut(player.playerId)) continue;
            best = player.playerId;
            bestAt = d;
        }
        return best;
    }

    private bool PlayerWithin(Vector3 point, float metres)
    {
        for (int p = 0; p < everyoneCount; p++)
        {
            VRCPlayerApi player = everyone[p];
            if (!Utilities.IsValid(player)) continue;
            if (Flat(player.GetPosition(), point) <= metres) return true;
        }
        return false;
    }

    private int PlayersWithin(Vector3 point, float metres)
    {
        int count = 0;
        for (int p = 0; p < everyoneCount; p++)
        {
            VRCPlayerApi player = everyone[p];
            if (!Utilities.IsValid(player)) continue;
            if (Flat(player.GetPosition(), point) <= metres) count++;
        }
        return count;
    }

    /// <summary>The whole pack joins the fight against this player.</summary>
    private void Engage(int i, int playerId, float now)
    {
        int pack = packs[i];
        for (int j = 0; j < n; j++)
        {
            if (packs[j] != pack || state[j] != EwNet.IDLE) continue;
            state[j] = EwNet.COMBAT;
            fightStart[j] = now;
            nextAttack[j] = now + 0.8f + Random.value * 0.8f;        // they do not all start on the same beat
            if (twin[j] >= 0)
            {
                // twins do: they think in the same frame from here on, and their first attack comes together
                nextAttack[j] = now + 1.5f;
                nextThink[j] = now + EwTuning.ENEMY_THINK;
            }
            enrage[j] = 0;
            exposed[j] = 0;
            group[j] = LeastOf(j);
            if (tParty[kinds[j]] > 1)
            {
                // an enemy built for a group: its health is set for the players who are there when the fight starts,
                // and never for fewer than the least it is built for
                group[j] = Mathf.Clamp(PlayersWithin(home[j], tParty[kinds[j]] >= 10 ? EwTuning.RAID_LEASH : EwTuning.BOSS_SCALE_RANGE), group[j], 63);
            }
            full[j] = EwNet.GroupHealth(tHealth[kinds[j]], group[j]);
            health[j] = full[j];
            pips[j] = PipsOf(j);
            // the first banish waits BANISH_FIRST seconds
            int firstAttack = tAttackStart[kinds[j]];
            for (int k = 0; k < tAttackCount[kinds[j]]; k++)
            {
                if ((aFlags[firstAttack + k] & EwEnemyTable.FLAG_BANISH) != 0) attackReady[j * MaxAttacks + k] = now + EwTuning.BANISH_FIRST;
            }
            if (meterBoss >= 0 && packs[meterBoss] == pack)
            {
                meter = 0;
                copyCount = 0;
            }
            target[j] = playerId;
            AddThreat(j, playerId, 1f);
        }
        urgent = true;
    }

    /// <summary>The whole pack gives up: it walks back, cannot be hurt on the way, and is whole again when it arrives.</summary>
    private void ResetPack(int i, float now)
    {
        int pack = packs[i];
        bool boss = false;
        for (int j = 0; j < n; j++)
        {
            if (packs[j] == pack && tRank[kinds[j]] == EwEnemyTable.RANK_BOSS && state[j] != EwNet.DEAD) boss = true;      // a boss that still stands
        }
        for (int j = 0; j < n; j++)
        {
            if (packs[j] != pack) continue;
            ClearThreat(j);
            if (j == meterBoss)
            {
                meter = 0;
                copyCount = 0;
                wipeAt = 0f;
            }
            if (state[j] == EwNet.DEAD)
            {
                if (reserve[j]) respawnAt[j] = Never;
                else if (boss) respawnAt[j] = now + 3f;       // a boss's fallen machines are back when the fight is tried again
                continue;
            }
            if (state[j] != EwNet.COMBAT) continue;
            if (reserve[j])
            {
                Kill(j, now);          // a reserve is put away again
                continue;
            }
            state[j] = EwNet.RESET;
            cast[j] = 0;
            target[j] = -1;
            exposed[j] = 0;
            enrage[j] = 0;
            pips[j] = PipsOf(j);
            tauntUntil[j] = 0f;
        }
        urgent = true;
    }

    private void Kill(int i, float now)
    {
        state[i] = EwNet.DEAD;
        lootSeed = Random.Range(1, 2000000000);
        health[i] = 0f;
        cast[i] = 0;
        target[i] = -1;
        exposed[i] = 0;
        ClearThreat(i);
        // a raid boss stays dead until the Reset post is used, wherever it is: doors wait on it
        respawnAt[i] = (reserve[i] || stayDead || tParty[kinds[i]] >= 10) ? Never : now + Random.Range(EwTuning.ENEMY_RESPAWN_MIN, EwTuning.ENEMY_RESPAWN_MAX);
        urgent = true;
    }

    private void Respawn(int i)
    {
        state[i] = EwNet.IDLE;
        pos[i] = home[i];
        group[i] = LeastOf(i);
        full[i] = EwNet.GroupHealth(tHealth[kinds[i]], group[i]);
        health[i] = full[i];
        cast[i] = 0;
        target[i] = -1;
        exposed[i] = 0;
        enrage[i] = 0;
        pips[i] = PipsOf(i);
        urgent = true;
    }

    // ---- threat (section 10, Roles and threat) ----

    private int SlotOf(int playerId, bool make)
    {
        int free = -1;
        for (int s = 0; s < Slots; s++)
        {
            if (slotPlayer[s] == playerId) return s;
            if (free < 0 && slotPlayer[s] < 0) free = s;
        }
        if (!make) return -1;
        if (free < 0)
        {
            // every slot is taken: reuse one whose player has left
            for (int s = 0; s < Slots; s++)
            {
                if (Utilities.IsValid(VRCPlayerApi.GetPlayerById(slotPlayer[s]))) continue;
                free = s;
                break;
            }
            if (free < 0) return -1;
            for (int i = 0; i < n; i++) threat[i * Slots + free] = 0f;
        }
        slotPlayer[free] = playerId;
        return free;
    }

    private void AddThreat(int i, int playerId, float amount)
    {
        int s = SlotOf(playerId, true);
        if (s >= 0) threat[i * Slots + s] += amount;
    }

    private void ClearThreat(int i)
    {
        for (int s = 0; s < Slots; s++) threat[i * Slots + s] = 0f;
    }

    /// <summary>
    /// Who the enemy fights: a taunter while the taunt lasts, otherwise the player with the most
    /// threat. It only leaves its target for a player with THREAT_PULL times as much, so two
    /// players close in threat do not pass it back and forth. A downed player loses their threat.
    /// </summary>
    private int PickTarget(int i, float now)
    {
        int best = -1;
        float bestThreat = 0f;
        float currentThreat = -1f;
        for (int s = 0; s < Slots; s++)
        {
            int id = slotPlayer[s];
            if (id < 0) continue;
            float t = threat[i * Slots + s];
            if (t <= 0f) continue;
            VRCPlayerApi player = VRCPlayerApi.GetPlayerById(id);
            if (!Utilities.IsValid(player) || combat._PlayerDown(id))
            {
                threat[i * Slots + s] = 0f;
                continue;
            }
            if (combat._PlayerOut(id)) continue;                                                  // hidden: a Shade in stealth
            if (Flat(player.GetPosition(), home[i]) > LeashOf(i) + 15f) continue;      // too far away to chase
            if (id == tauntBy[i] && now < tauntUntil[i]) return id;
            if (id == target[i]) currentThreat = t;
            if (t > bestThreat)
            {
                best = id;
                bestThreat = t;
            }
        }
        if (currentThreat > 0f && best != target[i] && bestThreat < currentThreat * EwTuning.THREAT_PULL) return target[i];
        return best;
    }

    // ---- attacks ----

    /// <summary>One of the enemy's attacks that is ready, in range and right for its phase, by weight. -1 for none.</summary>
    private int PickAttack(int i, int targetId, float now)
    {
        VRCPlayerApi player = VRCPlayerApi.GetPlayerById(targetId);
        if (!Utilities.IsValid(player)) return -1;
        float distance = Flat(player.GetPosition(), pos[i]);
        int kind = kinds[i];
        int start = tAttackStart[kind];
        int count = tAttackCount[kind];
        int phase = EwNet.Phase(full[i] > 0f ? health[i] / full[i] : 1f, tPhases[kind]);
        int total = 0;
        for (int k = 0; k < count; k++)
        {
            if (Usable(i, start + k, k, distance, phase, now)) total += aWeight[start + k];
        }
        if (total <= 0) return -1;
        int roll = Random.Range(0, total);
        for (int k = 0; k < count; k++)
        {
            if (!Usable(i, start + k, k, distance, phase, now)) continue;
            roll -= aWeight[start + k];
            if (roll < 0) return k;
        }
        return -1;
    }

    private bool Usable(int i, int row, int k, float distance, int phase, float now)
    {
        if (aWeight[row] <= 0 || now < attackReady[i * MaxAttacks + k] || distance > aRange[row]) return false;
        if (aPhase[row] > 0 && aPhase[row] != phase) return false;
        if (aPhase[row] < 0 && phase < -aPhase[row]) return false;         // below zero: from that phase on
        if ((aFlags[row] & (EwEnemyTable.FLAG_UNEVEN | EwEnemyTable.FLAG_NEAR)) != 0)
        {
            // what one twin does about the other: only while it is the fuller of the two, or only while they stand together
            bool uneven = false;
            bool near = false;
            float share = full[i] > 0f ? health[i] / full[i] : 0f;
            for (int j = 0; j < n; j++)
            {
                if (j == i || packs[j] != packs[i] || state[j] != EwNet.COMBAT || tRank[kinds[j]] != EwEnemyTable.RANK_BOSS) continue;
                // either way round: the two keep one clock, and Begin gives the cast to the fuller of them
                if (Mathf.Abs(share - (full[j] > 0f ? health[j] / full[j] : 0f)) > EwTuning.RECONCILE_GAP) uneven = true;
                if (Flat(pos[i], pos[j]) <= EwTuning.COLLISION_RANGE) near = true;
            }
            if ((aFlags[row] & EwEnemyTable.FLAG_UNEVEN) != 0 && !uneven) return false;
            if ((aFlags[row] & EwEnemyTable.FLAG_NEAR) != 0 && !near) return false;
        }
        if ((aFlags[row] & EwEnemyTable.FLAG_SUMMON) != 0)
        {
            // it calls its reserves only while one of them is put away
            bool waiting = false;
            for (int j = 0; j < n; j++)
            {
                if (j != i && packs[j] == packs[i] && reserve[j] && state[j] == EwNet.DEAD) waiting = true;
            }
            if (!waiting) return false;
        }
        if ((aFlags[row] & EwEnemyTable.FLAG_REPAIR) != 0)
        {
            // it repairs when a machine of its pack has fallen, or when it is itself well below full
            bool fallen = false;
            for (int j = 0; j < n; j++)
            {
                if (j != i && packs[j] == packs[i] && !reserve[j] && state[j] == EwNet.DEAD) fallen = true;
            }
            if (!fallen && health[i] > full[i] * 0.7f) return false;
        }
        return true;
    }

    /// <summary>How far from its post an enemy fights before it gives up. A raid boss has the run of its arena.</summary>
    private float LeashOf(int i)
    {
        // what a raid boss calls fights across the whole arena, as the boss does: a pillar on the far wall still has the tank in reach
        return (tParty[kinds[i]] >= 10 || (raidPack != null && raidPack[i])) ? EwTuning.RAID_LEASH : EwTuning.ENEMY_LEASH;
    }

    /// <summary>The fewest players an enemy is ever sized for: 1 for nearly all, 12 for a raid boss built for twelve or more.</summary>
    private int LeastOf(int i)
    {
        return Mathf.Clamp(tLeast[kinds[i]], 1, 63);
    }

    /// <summary>
    /// An enemy starts an attack it has picked. For the first of two twins, the second starts the
    /// same attack in the same moment, at its own target, so the pair's mechanics always come
    /// together. An attack for the fuller twin alone goes to whichever of them that is, and the
    /// other waits it out.
    /// </summary>
    private void Begin(int i, int k, int t, float now, int ms)
    {
        int row = tAttackStart[kinds[i]] + k;
        int j = twin[i];
        bool pair = j >= 0 && state[j] == EwNet.COMBAT;
        bool one = pair && (aFlags[row] & EwEnemyTable.FLAG_UNEVEN) != 0;
        bool mine = !one || Share(i) > Share(j);
        if (mine)
        {
            StartCast(i, k, t, now, ms);
        }
        else
        {
            attackReady[i * MaxAttacks + k] = now + aCooldown[row];
            nextAttack[i] = now + aCast[row] + aRecover[row];
        }
        if (!pair || (one && mine)) return;
        if (cast[j] != 0 || IsExposed(j, ms) || k >= tAttackCount[kinds[j]]) return;
        int other = PickTarget(j, now);
        if (other < 0) return;
        target[j] = other;
        StartCast(j, k, other, now, ms);
    }

    private float Share(int i)
    {
        return full[i] > 0f ? health[i] / full[i] : 0f;
    }

    /// <summary>Seconds into a boss's fight before its soft enrage starts: its own number, or ENRAGE_AFTER.</summary>
    private float EnrageAfter(int i)
    {
        float own = tEnrage[kinds[i]];
        return own > 0f ? own : EwTuning.ENRAGE_AFTER;
    }

    /// <summary>The player a stack marks: anyone standing within range but its target, or its target when there is nobody else.</summary>
    private int PickMark(int i, int row, int targetId)
    {
        int pick = targetId;
        int seen = 0;
        for (int p = 0; p < everyoneCount; p++)
        {
            VRCPlayerApi player = everyone[p];
            if (!Utilities.IsValid(player)) continue;
            int id = player.playerId;
            if (id == targetId || Flat(player.GetPosition(), pos[i]) > aRange[row]) continue;
            if (combat._PlayerDown(id) || combat._PlayerOut(id)) continue;
            seen++;
            if (Random.Range(0, seen) == 0) pick = id;          // each of them is as likely as the others
        }
        return pick;
    }

    private void StartCast(int i, int k, int targetId, float now, int ms)
    {
        VRCPlayerApi player = VRCPlayerApi.GetPlayerById(targetId);
        if (!Utilities.IsValid(player)) return;
        int row = tAttackStart[kinds[i]] + k;
        Vector3 at = player.GetPosition();
        Vector3 way = at - pos[i];
        float yaw = way.x * way.x + way.z * way.z > 0.0001f ? EwGeo.YawOf(way) : facing[i];
        Vector3 point = aPlace[row] == EwEnemyTable.PLACE_TARGET ? at : pos[i];
        // a stack: the marked player's id travels in place of the aim
        if (aPlace[row] == EwEnemyTable.PLACE_MARK) point = new Vector3(origin.x + EwNet.MarkX(forcedMark >= 0 ? forcedMark : PickMark(i, row, targetId)), pos[i].y, origin.z);
        // the aim and the yaw are rounded as the network will round them, so the master draws what everyone else draws
        int packed = EwNet.PackPoint(point.x - origin.x, point.z - origin.z);
        aim[i] = new Vector3(origin.x + EwNet.PointX(packed), point.y, origin.z + EwNet.PointZ(packed));
        castYaw[i] = EwNet.Yaw(EwNet.PackA(0, 0, 0, 0, 0, yaw));
        cast[i] = k + 1;
        castStart[i] = ms;
        pips[i] = PipsOf(i);
        attackReady[i * MaxAttacks + k] = now + aCooldown[row];
        urgent = true;
    }

    private void FinishCast(int i, int row, float now, int ms)
    {
        int flags = aFlags[row];
        if ((flags & EwEnemyTable.FLAG_CHARGE) != 0)
        {
            Vector3 end = aim[i] + EwGeo.Forward(castYaw[i]) * aA[row];
            pos[i] = new Vector3(end.x, pos[i].y, end.z);
        }
        if ((flags & EwEnemyTable.FLAG_REPAIR) != 0)
        {
            for (int j = 0; j < n; j++)
            {
                if (j == i || packs[j] != packs[i] || reserve[j] || state[j] != EwNet.DEAD) continue;
                // a fallen machine stands up where it fell
                state[j] = EwNet.COMBAT;
                group[j] = 1;
                full[j] = tHealth[kinds[j]];
                health[j] = full[j] * EwTuning.ENEMY_REVIVE_SHARE;
                target[j] = target[i];
                fightStart[j] = now;
                nextAttack[j] = now + 1.5f;
                if (target[i] >= 0) AddThreat(j, target[i], 1f);
            }
            health[i] += full[i] * EwTuning.ENEMY_REPAIR_SHARE;
            if (health[i] > full[i]) health[i] = full[i];
        }
        if ((flags & EwEnemyTable.FLAG_ERASE) != 0)
        {
            // the cast was not broken: the fight's meter rises
            meter = Mathf.Min(meter + Mathf.RoundToInt(EwTuning.ERASURE_STEP), 100);
        }
        if ((flags & EwEnemyTable.FLAG_FORGET) != 0)
        {
            // every grudge it holds becomes the same small one, so the next player to hit it holds it
            for (int slot = 0; slot < Slots; slot++)
            {
                if (threat[i * Slots + slot] > 0f) threat[i * Slots + slot] = 1f;
            }
        }
        if ((flags & EwEnemyTable.FLAG_SUMMON) != 0)
        {
            for (int j = 0; j < n; j++)
            {
                if (j == i || packs[j] != packs[i] || !reserve[j] || state[j] != EwNet.DEAD) continue;
                // a reserve joins the fight where it was put away, whole
                state[j] = EwNet.COMBAT;
                pos[j] = home[j];
                group[j] = 1;
                full[j] = tHealth[kinds[j]];
                health[j] = full[j];
                cast[j] = 0;
                exposed[j] = 0;
                enrage[j] = 0;
                pips[j] = PipsOf(j);
                target[j] = target[i];
                fightStart[j] = now;
                nextAttack[j] = now + 1.5f + Random.value;
                if (target[i] >= 0) AddThreat(j, target[i], 1f);
            }
        }
        cast[i] = 0;
        pips[i] = PipsOf(i);
        nextAttack[i] = now + aRecover[row] + Random.value * 0.4f;
        urgent = true;
        int then = aThen[row];
        if (then >= 0)
        {
            // the follow-up goes wherever its target stands now
            int t = PickTarget(i, now);
            if (t >= 0) StartCast(i, then, t, now, ms);
        }
    }

    // ---- what the clients tell the master ----

    /// <summary>A player's hits on the enemies since their last report, and the healing they did.</summary>
    [NetworkCallable(maxEventsPerSecond: 10)]
    public void NetHits(int[] ids, float[] damage, float[] threatAdd, float healing)
    {
        if (!ready || !Networking.IsOwner(gameObject)) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from)) return;
        ApplyHits(from, ids, damage, threatAdd, healing);
    }

    private void ApplyHits(VRCPlayerApi from, int[] ids, float[] damage, float[] threatAdd, float healing)
    {
        if (ids == null || damage == null || threatAdd == null || damage.Length != ids.Length || threatAdd.Length != ids.Length) return;
        float now = Time.time;
        int playerId = from.playerId;
        Vector3 at = from.GetPosition();
        for (int k = 0; k < ids.Length; k++)
        {
            int i = ids[k];
            if (i < 0 || i >= n) continue;
            if (state[i] == EwNet.DEAD || state[i] == EwNet.RESET) continue;
            // the trust model of section 21: a hit from too far away, or one too large, is not believed
            if (Flat(at, pos[i]) > EwTuning.HIT_RANGE) continue;
            float dealt = Mathf.Clamp(damage[k], 0f, EwTuning.HIT_CAP);
            float grudge = Mathf.Clamp(threatAdd[k], 0f, EwTuning.HIT_CAP * EwTuning.THREAT_TANK);
            if (state[i] == EwNet.IDLE) Engage(i, playerId, now);
            AddThreat(i, playerId, grudge);
            health[i] -= dealt;
            dirty = true;
            if (health[i] <= 0f) Kill(i, now);
        }
        if (healing > 0f)
        {
            // healing makes threat too, split between the enemies that are fighting near the healer
            int fighting = 0;
            for (int i = 0; i < n; i++)
            {
                if (state[i] == EwNet.COMBAT && Flat(at, pos[i]) <= EwTuning.HIT_RANGE) fighting++;
            }
            if (fighting > 0)
            {
                float each = Mathf.Min(healing, EwTuning.HIT_CAP) * EwTuning.THREAT_HEAL / fighting;
                for (int i = 0; i < n; i++)
                {
                    if (state[i] == EwNet.COMBAT && Flat(at, pos[i]) <= EwTuning.HIT_RANGE) AddThreat(i, playerId, each);
                }
            }
        }
    }

    /// <summary>An interrupt landed: it removes an armor pip, or with none left it breaks the cast and leaves the enemy Exposed.</summary>
    [NetworkCallable(maxEventsPerSecond: 10)]
    public void NetInterrupt(int i)
    {
        if (!ready || !Networking.IsOwner(gameObject)) return;
        if (!Utilities.IsValid(NetworkCalling.CallingPlayer)) return;
        ApplyInterrupt(i);
    }

    /// <summary>The interrupt armor an enemy starts each cast with. For one built for a group it follows the players who are there.</summary>
    private int PipsOf(int i)
    {
        if (tParty[kinds[i]] > 1) return EwNet.GroupPips(tPips[kinds[i]], group[i]);
        return tPips[kinds[i]];
    }

    private void ApplyInterrupt(int i)
    {
        if (i < 0 || i >= n || state[i] != EwNet.COMBAT || cast[i] == 0) return;
        if (pips[i] > 0)
        {
            pips[i] -= 1;
            urgent = true;
            return;
        }
        int row = RowOf(i);
        int ms = ServerNow();
        cast[i] = 0;
        pips[i] = PipsOf(i);
        exposed[i] = ms + Mathf.RoundToInt(EwTuning.EXPOSED_SECONDS * 1000f);
        if (exposed[i] == 0) exposed[i] = 1;
        nextAttack[i] = Time.time + EwTuning.EXPOSED_SECONDS + aRecover[row] * 0.5f;
        urgent = true;
    }

    /// <summary>A taunt landed: the enemy attacks the taunter for that long, and the taunter leaves with the most threat.</summary>
    [NetworkCallable(maxEventsPerSecond: 5)]
    public void NetTaunt(int i, float seconds)
    {
        if (!ready || !Networking.IsOwner(gameObject)) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from)) return;
        ApplyTaunt(from.playerId, i, seconds);
    }

    private void ApplyTaunt(int playerId, int i, float seconds)
    {
        if (i < 0 || i >= n) return;
        float now = Time.time;
        if (state[i] == EwNet.IDLE) Engage(i, playerId, now);
        if (state[i] != EwNet.COMBAT) return;
        float top = 0f;
        for (int s = 0; s < Slots; s++)
        {
            if (threat[i * Slots + s] > top) top = threat[i * Slots + s];
        }
        int mine = SlotOf(playerId, true);
        if (mine >= 0 && threat[i * Slots + mine] < top * EwTuning.THREAT_PULL) threat[i * Slots + mine] = top * EwTuning.THREAT_PULL;
        tauntBy[i] = playerId;
        tauntUntil[i] = now + Mathf.Clamp(seconds, 0f, 10f);
        dirty = true;
    }

    /// <summary>A grid node keeps a broken enemy Exposed for longer.</summary>
    [NetworkCallable(maxEventsPerSecond: 5)]
    public void NetExpose(int i, float extra)
    {
        if (!ready || !Networking.IsOwner(gameObject)) return;
        if (!Utilities.IsValid(NetworkCalling.CallingPlayer)) return;
        ApplyExpose(i, extra);
    }

    private void ApplyExpose(int i, float extra)
    {
        if (i < 0 || i >= n || exposed[i] == 0) return;
        exposed[i] += Mathf.RoundToInt(Mathf.Clamp(extra, 0f, 4f) * 1000f);
        if (exposed[i] == 0) exposed[i] = 1;
        nextAttack[i] += Mathf.Clamp(extra, 0f, 4f);
        urgent = true;
    }

    /// <summary>The Reset post: every enemy goes back to where it stands guard, whole.</summary>
    [NetworkCallable(maxEventsPerSecond: 1)]
    public void NetResetAll()
    {
        if (!ready || !Networking.IsOwner(gameObject)) return;
        for (int i = 0; i < n; i++)
        {
            ClearThreat(i);
            Respawn(i);
        }
        urgent = true;
    }

    // =====================================================================================
    // the master: sending, and taking over
    // =====================================================================================

    private void Flush(float now)
    {
        bool send = false;
        if (urgent && now >= lastSend + 0.1f) send = true;
        else if (dirty && now >= lastSend + EwTuning.SYNC_BATCH) send = true;
        else if (now >= lastSend + EwTuning.SYNC_POSITION && _Fighting() > 0) send = true;       // the position correction
        if (!send) return;
        PackAll();
        RequestSerialization();
        lastSend = now;
        dirty = false;
        urgent = false;
    }

    private void PackAll()
    {
        if (sTop.Length != n) sTop = new byte[n];
        if (sA.Length != n)
        {
            sA = new int[n];
            sHealth = new int[n];
            sPos = new int[n];
            sAim = new int[n];
            sStart = new int[n];
            sExposed = new int[n];
        }
        for (int i = 0; i < n; i++)
        {
            sMeter = meter;
            sLoot = lootSeed;
            // the threat its target holds, for every client's threat meter
            float held = 0f;
            if (target[i] >= 0)
            {
                int holder = SlotOf(target[i], false);
                if (holder >= 0) held = threat[i * Slots + holder];
            }
            int step = held <= 0f ? 0 : Mathf.Clamp(Mathf.RoundToInt(10f * Mathf.Log(1f + held, 2f)), 1, 255);
            sTop[i] = (byte)step;
            topThreat[i] = step == 0 ? 0f : Mathf.Pow(2f, step * 0.1f) - 1f;
            sA[i] = EwNet.PackA(state[i], pips[i], cast[i], group[i], enrage[i], castYaw[i]);
            sHealth[i] = EwNet.PackHealth(full[i] > 0f ? health[i] / full[i] : 0f, target[i]);
            sPos[i] = EwNet.PackPoint(pos[i].x - origin.x, pos[i].z - origin.z);
            sAim[i] = EwNet.PackPoint(aim[i].x - origin.x, aim[i].z - origin.z);
            sStart[i] = castStart[i];
            sExposed[i] = exposed[i];
        }
    }

    public override void OnPostSerialization(SerializationResult result)
    {
        if (result.success)
        {
            bytesSent += result.byteCount;
            sends += 1;
        }
    }

    /// <summary>Everyone but the master: the master's numbers have arrived.</summary>
    public override void OnDeserialization()
    {
        if (!ready || sA == null || sA.Length != n || sHealth.Length != n || sPos.Length != n || sAim.Length != n || sStart.Length != n || sExposed.Length != n) return;
        meter = sMeter;
        lootSeed = sLoot;
        if (sTop != null && sTop.Length == n)
        {
            for (int i = 0; i < n; i++)
            {
                int step = sTop[i];
                topThreat[i] = step == 0 ? 0f : Mathf.Pow(2f, step * 0.1f) - 1f;
            }
        }
        for (int i = 0; i < n; i++)
        {
            int a = sA[i];
            int was = state[i];
            state[i] = EwNet.State(a);
            pips[i] = EwNet.Pips(a);
            cast[i] = EwNet.Cast(a);
            group[i] = EwNet.Group(a);
            if (group[i] < 1) group[i] = 1;
            enrage[i] = EwNet.Enrage(a);
            castYaw[i] = EwNet.Yaw(a);
            full[i] = EwNet.GroupHealth(tHealth[kinds[i]], group[i]);
            health[i] = EwNet.Health(sHealth[i]) * full[i];
            target[i] = EwNet.Target(sHealth[i]);
            castStart[i] = sStart[i];
            exposed[i] = sExposed[i];
            aim[i] = new Vector3(origin.x + EwNet.PointX(sAim[i]), pos[i].y, origin.z + EwNet.PointZ(sAim[i]));
            // where the master has it: a small difference is walked off, a large one is taken at once
            Vector3 there = new Vector3(origin.x + EwNet.PointX(sPos[i]), pos[i].y, origin.z + EwNet.PointZ(sPos[i]));
            Vector3 off = there - pos[i];
            off.y = 0f;
            if (state[i] != EwNet.COMBAT || was != EwNet.COMBAT || off.sqrMagnitude > 16f)
            {
                pos[i] = there;
                drift[i] = Vector3.zero;
            }
            else
            {
                drift[i] = off;
            }
        }
    }

    /// <summary>
    /// This client has just become the master. Everything the old master kept to itself is built
    /// again from what was synced: each enemy keeps its target, with a grudge to match; a boss's
    /// enrage carries on from its step; and nothing starts a new attack for HANDOFF_PAUSE seconds.
    /// Casts in flight finish on their own clock.
    /// </summary>
    private void TakeOver(float now)
    {
        pauseUntil = now + EwTuning.HANDOFF_PAUSE;
        for (int s = 0; s < Slots; s++) slotPlayer[s] = -1;
        for (int i = 0; i < n * Slots; i++) threat[i] = 0f;
        for (int i = 0; i < n * MaxAttacks; i++) attackReady[i] = 0f;
        for (int i = 0; i < n; i++)
        {
            nextThink[i] = now + EwTuning.ENEMY_THINK * i / n;
            nextAttack[i] = pauseUntil + Random.value;
            tauntUntil[i] = 0f;
            tauntBy[i] = -1;
            drift[i] = Vector3.zero;
            fightStart[i] = now;
            if (enrage[i] > 0) fightStart[i] = now - EnrageAfter(i) - (enrage[i] - 1) * EwTuning.ENRAGE_EVERY;
            if (state[i] == EwNet.DEAD) respawnAt[i] = (reserve[i] || stayDead || tParty[kinds[i]] >= 10) ? Never : now + EwTuning.ENEMY_RESPAWN_MIN;
            if (state[i] == EwNet.COMBAT && target[i] >= 0) AddThreat(i, target[i], 100f);
        }
        for (int i = 0; i < n; i++)
        {
            if (twin[i] >= 0 && twin[i] < i) nextThink[i] = nextThink[twin[i]];       // twins think in the same frame
        }
        everyoneAt = -10f;
        urgent = true;
        Debug.Log("[EwEnemies] This client now runs the enemies.");
    }

    // =====================================================================================
    // every client: moving, drawing and showing
    // =====================================================================================

    private void Simulate(int i, float dt, int ms)
    {
        int st = state[i];
        if (st == EwNet.DEAD) return;
        if (drift[i].sqrMagnitude > 0.000001f)
        {
            Vector3 step = drift[i] * Mathf.Min(1f, dt * 4f);
            pos[i] += step;
            drift[i] -= step;
        }
        float speed = tSpeed[kinds[i]];
        if (st == EwNet.RESET)
        {
            Walk(i, home[i], speed * 2f, 0f, dt);
            return;
        }
        if (st != EwNet.COMBAT)
        {
            facing[i] = homeYaw[i];
            return;
        }
        // A raid boss keeps after the player with the most threat even while it casts. Only the attacks
        // marked still hold it where it is: the ones drawn from its own body, which would otherwise leave it behind.
        // Raid trash is built for a raid too, but it is not a boss: it stands still for every cast, like any other enemy
        bool raidBoss = tParty[kinds[i]] >= 10 && tRank[kinds[i]] == EwEnemyTable.RANK_BOSS;
        if (cast[i] != 0 && (!raidBoss || (aFlags[RowOf(i)] & EwEnemyTable.FLAG_STILL) != 0))
        {
            int row = RowOf(i);
            facing[i] = castYaw[i];
            if ((aFlags[row] & EwEnemyTable.FLAG_CHARGE) != 0)
            {
                // as its lane lands it drives the lane's length
                float into = SecondsSince(ms, castStart[i]) - aCast[row];
                if (into > 0f)
                {
                    float u = Mathf.Clamp01(into / EwTuning.ENEMY_CHARGE_SECONDS);
                    Vector3 along = aim[i] + EwGeo.Forward(castYaw[i]) * (aA[row] * u);
                    pos[i] = new Vector3(along.x, pos[i].y, along.z);
                    drift[i] = Vector3.zero;
                }
            }
            return;
        }
        if (IsExposed(i, ms)) return;                 // a broken enemy stands where it is
        VRCPlayerApi player = target[i] >= 0 ? VRCPlayerApi.GetPlayerById(target[i]) : null;
        if (!Utilities.IsValid(player)) return;
        Walk(i, player.GetPosition(), speed, tReach[kinds[i]], dt);
    }

    /// <summary>Turns toward a point and, if it can move, walks until it is within `stop` metres of it.</summary>
    private void Walk(int i, Vector3 to, float speed, float stop, float dt)
    {
        Vector3 way = to - pos[i];
        way.y = 0f;
        float distance = way.magnitude;
        if (distance > 0.05f) facing[i] = EwGeo.YawOf(way);
        if (speed <= 0f || distance <= stop + 0.01f) return;
        float step = Mathf.Min(speed * dt, distance - stop);
        pos[i] += way * (step / distance);
    }

    /// <summary>Puts an enemy out of sight for this client: its body and plate away, and anything it was drawing cleared without landing.</summary>
    private void Cull(int i, int ms, Vector3 feet, bool down)
    {
        if (markOf == i) EndMarks(i, ms, feet, down);
        int at = i * MaxShapes;
        for (int k = 0; k < MaxShapes; k++)
        {
            if (tele[at + k] >= 0) telegraphs._Clear(tele[at + k]);
            tele[at + k] = -1;
            landed[at + k] = true;
        }
        drawn[i] = 0;
        if (views[i] != null) views[i]._NetCull();
    }

    private void Draw(int i, int ms, Vector3 feet, bool down)
    {
        int c = cast[i];
        int at = i * MaxShapes;
        if (markOf == i && (c == 0 || castStart[i] != markCast || state[i] != EwNet.COMBAT)) EndMarks(i, ms, feet, down);
        if (drawn[i] != 0 && (c == 0 || castStart[i] != drawn[i] || state[i] != EwNet.COMBAT))
        {
            // The cast is over. A shape whose time had come lands all the same, in case the news
            // of the end arrived in the very frame it was due; one that was cut short is cleared.
            float ran = SecondsSince(ms, drawn[i]);
            int was = drawnRow[i];
            for (int k = 0; k < MaxShapes; k++)
            {
                if (!landed[at + k] && k < aShapes[was] && ran >= aCast[was] + k * aGap[was]) Land(i, was, k, feet, down);
                if (tele[at + k] >= 0) telegraphs._Clear(tele[at + k]);
                tele[at + k] = -1;
                landed[at + k] = true;
            }
            drawn[i] = 0;
        }
        if (c == 0 || state[i] != EwNet.COMBAT) return;
        int row = RowOf(i);
        int shape = aShape[row];
        float elapsed = SecondsSince(ms, castStart[i]);
        if (aPlace[row] >= EwEnemyTable.PLACE_PLAYERS || (aFlags[row] & (EwEnemyTable.FLAG_EVERYONE | EwEnemyTable.FLAG_BANISH)) != 0)
        {
            DrawMarks(i, row, elapsed, feet, down);
            return;
        }
        if (drawn[i] == 0)
        {
            drawn[i] = castStart[i];
            drawnRow[i] = row;
            drawnYaw[i] = castYaw[i];
            for (int k = 0; k < MaxShapes; k++)
            {
                tele[at + k] = -1;
                // a shape that landed before this client saw the cast is left out: nobody is hit by what they could not see
                landed[at + k] = k >= aShapes[row] || shape < 0 || elapsed >= aCast[row] + k * aGap[row];
            }
        }
        drawnEnrage[i] = enrage[i];
        if (shape < 0) return;
        for (int k = 0; k < aShapes[row]; k++)
        {
            if (landed[at + k]) continue;
            float landAt = aCast[row] + k * aGap[row];
            if (tele[at + k] < 0)
            {
                Vector3 o = EwNet.ShapeOrigin(shape, aShapes[row], aSpread[row], aFlags[row], aA[row], k, aim[i], castYaw[i]);
                o.y = GroundAt(new Vector3(o.x, pos[i].y, o.z));
                shapeAt[at + k] = o;
                tele[at + k] = telegraphs._Show(EwTelegraphs.SOURCE_ENEMY, shape, o, castYaw[i], aA[row], aB[row]);
            }
            if (tele[at + k] >= 0) telegraphs._SetFill(tele[at + k], landAt > 0f ? elapsed / landAt : 1f);
            if (elapsed >= landAt) Land(i, row, k, feet, down);
        }
    }

    /// <summary>One shape of a cast lands: it flashes, and this client tests its own player against it.</summary>
    private void Land(int i, int row, int k, Vector3 feet, bool down)
    {
        int slot = i * MaxShapes + k;
        landed[slot] = true;
        if (tele[slot] >= 0) telegraphs._Land(tele[slot]);
        tele[slot] = -1;
        int kind = kinds[i];
        // a burst over the shape and a blow to hear, in the enemy's own red and orange; a boss's is the bigger
        if (combat != null && combat.fx != null && aShape[row] >= 0)
        {
            combat.fx._Enemy(aShape[row], shapeAt[slot], castYaw[i], aA[row], aB[row], tRank[kind] == EwEnemyTable.RANK_BOSS);
        }
        if (down || aPower[row] <= 0f || aShape[row] < 0) return;
        if (!EwGeo.Contains(aShape[row], feet, shapeAt[slot], drawnYaw[i], aA[row], aB[row], EwTuning.BODY_RADIUS))
        {
            // it landed close by and missed: a quest that teaches the dodge counts it
            if (quests != null && (feet - shapeAt[slot]).sqrMagnitude < EwTuning.DODGE_NEAR * EwTuning.DODGE_NEAR) quests._Dodged();
            return;
        }
        float raw = EwCombatMath.HitSize(EwCombatMath.FixedValue(tLevel[kind], 2), 0f, aPower[row]) * (1f + drawnEnrage[i] * EwTuning.ENRAGE_STEP);
        combat._EnemyHit(Sundered(row, raw), tLevel[kind], tName[kind], pos[i]);
    }

    /// <summary>
    /// An attack has hit this client's player. Feedback makes every hit larger. A sunder attack
    /// also deals SUNDER_STEP more for each stack of Shredded they carry, and leaves one more,
    /// which is what makes two tanks trade a boss.
    /// </summary>
    private float Sundered(int row, float raw)
    {
        if (feedback > 0) raw *= 1f + feedback * EwTuning.FEEDBACK_STEP;
        if ((aFlags[row] & EwEnemyTable.FLAG_SUNDER) == 0) return raw;
        float now = Time.time;
        if (now >= shreddedUntil) shredded = 0;
        raw *= 1f + shredded * EwTuning.SUNDER_STEP;
        if (shredded < EwTuning.SUNDER_MAX) shredded += 1;
        shreddedUntil = now + EwTuning.SUNDER_SECONDS;
        combat._Say("Shredded x" + shredded.ToString() + ": " + aName[row] + " hits you harder for " + EwTuning.SUNDER_SECONDS.ToString("0") + " s");
        return raw;
    }

    // ---- the marks: spread, stack, and the hit on everyone ----

    /// <summary>
    /// A cast with no fixed shape. Spread: a circle follows every player within range, and at the
    /// end each player is hit once for every circle they stand in, their own included. Stack: one
    /// circle follows the marked player, and its hit, the power for each player of the group, is
    /// shared by those inside. Everyone: no shape at all. Each client decides its own hit from
    /// where it sees the others, as with every enemy attack.
    /// </summary>
    private void DrawMarks(int i, int row, float elapsed, Vector3 feet, bool down)
    {
        if (markOf != i || markCast != castStart[i])
        {
            if (markOf >= 0) return;                       // another enemy's marks are up
            markOf = i;
            markCast = castStart[i];
            markRow = row;
            markHigh = 0;
            markLanded = elapsed >= aCast[row];            // seen too late: nobody is hit by what they could not see
        }
        markEnrage = enrage[i];
        if (markLanded) return;
        float filled = aCast[row] > 0f ? elapsed / aCast[row] : 1f;
        if (aShape[row] >= 0)
        {
            if (aPlace[row] == EwEnemyTable.PLACE_MARK)
            {
                VRCPlayerApi marked = VRCPlayerApi.GetPlayerById(EwNet.Mark(aim[i].x - origin.x));
                if (Utilities.IsValid(marked)) Follow(0, marked, marked.isLocal ? feet : marked.GetPosition(), row, filled);
            }
            else
            {
                for (int p = 0; p < everyoneCount; p++)
                {
                    VRCPlayerApi player = everyone[p];
                    bool there = Utilities.IsValid(player);
                    Vector3 spot = Vector3.zero;
                    if (there)
                    {
                        spot = player.isLocal ? feet : player.GetPosition();
                        there = Flat(spot, pos[i]) <= aRange[row];
                    }
                    if (there)
                    {
                        Follow(p, player, spot, row, filled);
                    }
                    else if (p < markHigh && markTele[p] >= 0)
                    {
                        telegraphs._Clear(markTele[p]);
                        markTele[p] = -1;
                    }
                }
            }
        }
        if (elapsed >= aCast[row]) LandMarks(i, row, feet, down);
    }

    /// <summary>Keeps one circle on one player.</summary>
    private void Follow(int slot, VRCPlayerApi player, Vector3 spot, int row, float filled)
    {
        while (markHigh <= slot)
        {
            markTele[markHigh] = -1;
            markHigh++;
        }
        int id = player.playerId;
        if (markTele[slot] >= 0 && markId[slot] != id)
        {
            telegraphs._Clear(markTele[slot]);
            markTele[slot] = -1;
        }
        markId[slot] = id;
        markAt[slot] = spot;
        if (markTele[slot] < 0) markTele[slot] = telegraphs._Show(EwTelegraphs.SOURCE_ENEMY, aShape[row], spot, 0f, aA[row], aB[row]);
        if (markTele[slot] < 0) return;
        telegraphs._Place(markTele[slot], spot, 0f);
        telegraphs._SetFill(markTele[slot], filled);
    }

    private void LandMarks(int i, int row, Vector3 feet, bool down)
    {
        markLanded = true;
        int kind = kinds[i];
        float raw = EwCombatMath.HitSize(EwCombatMath.FixedValue(tLevel[kind], 2), 0f, aPower[row]) * (1f + markEnrage * EwTuning.ENRAGE_STEP);
        bool mine = !down && aPower[row] > 0f;
        float reach = aA[row] + EwTuning.BODY_RADIUS;
        float taken = 0f;
        if ((aFlags[row] & EwEnemyTable.FLAG_BANISH) != 0)
        {
            // its target is sent away: each client moves its own player
            VRCPlayerApi me = Networking.LocalPlayer;
            if (banishPoint != null && !down && Utilities.IsValid(me) && me.playerId == target[i])
            {
                me.TeleportTo(banishPoint.position, banishPoint.rotation);
                combat._Say(aName[row] + ": you are on the Print Floor. Take the lift back");
            }
        }
        else if ((aFlags[row] & EwEnemyTable.FLAG_EVERYONE) != 0)
        {
            if (Flat(feet, pos[i]) <= aRange[row]) taken = raw;
        }
        else if (aPlace[row] == EwEnemyTable.PLACE_MARK)
        {
            if (markHigh > 0 && markTele[0] >= 0 && Flat(feet, markAt[0]) <= reach)
            {
                // the hit is the power for each player of the group, shared by everyone inside
                int inside = 0;
                for (int p = 0; p < everyoneCount; p++)
                {
                    VRCPlayerApi player = everyone[p];
                    if (!Utilities.IsValid(player)) continue;
                    if (Flat(player.isLocal ? feet : player.GetPosition(), markAt[0]) <= reach) inside++;
                }
                taken = raw * group[i] / Mathf.Max(inside, 1);
                if ((aFlags[row] & EwEnemyTable.FLAG_COPY) != 0)
                {
                    // a copied mark is not shared: everyone in it is hit in full, and all but the marked player are marked next
                    taken = raw;
                    VRCPlayerApi self = Networking.LocalPlayer;
                    if (mine && Utilities.IsValid(self) && self.playerId != markId[0]) _SendCopied();
                }
            }
        }
        else
        {
            for (int p = 0; p < markHigh; p++)
            {
                if (markTele[p] >= 0 && Flat(feet, markAt[p]) <= reach) taken += raw;
            }
        }
        for (int p = 0; p < markHigh; p++)
        {
            if (markTele[p] >= 0) telegraphs._Land(markTele[p]);
            markTele[p] = -1;
        }
        if (mine && taken > 0f) combat._EnemyHit(Sundered(row, taken), tLevel[kind], tName[kind], pos[i]);
    }

    /// <summary>The cast is over. Marks whose time had come land all the same; marks that were cut short are cleared.</summary>
    private void EndMarks(int i, int ms, Vector3 feet, bool down)
    {
        if (!markLanded && SecondsSince(ms, markCast) >= aCast[markRow]) LandMarks(i, markRow, feet, down);
        for (int p = 0; p < markHigh; p++)
        {
            if (markTele[p] >= 0) telegraphs._Clear(markTele[p]);
            markTele[p] = -1;
        }
        markHigh = 0;
        markOf = -1;
    }

    private void Show(int i, float dt, float now, int ms)
    {
        EwDummy v = views[i];
        int st = state[i];
        if (st != shownState[i])
        {
            // it fell in a fight: a player who hit it, or who is fighting close by, rolls their own loot
            if (st == EwNet.DEAD && shownState[i] >= 0 && shownState[i] != EwNet.RESET && health[i] <= 0f && (inventory != null || noLoot))
            {
                bool near = combat._InFight() && (combat._Feet() - pos[i]).sqrMagnitude < EwTuning.LOOT_RANGE * EwTuning.LOOT_RANGE;
                if (tagged[i] || near)
                {
                    if (!noLoot && inventory != null) inventory._Fallen(i, EwLoot.Rank(tRank[kinds[i]], tParty[kinds[i]]), tLevel[kinds[i]], grounded[i], lootSeed, tLootSet[kinds[i]]);
                    if (quests != null) quests._Defeated(kinds[i]);
                    if (levels != null) levels._Kill(tRank[kinds[i]], tLevel[kinds[i]]);
                }
            }
            if (st == EwNet.DEAD || st == EwNet.IDLE) tagged[i] = false;
            if (st != EwNet.COMBAT) myThreat[i] = 0f;
            // a defeated enemy is put away; one walking back is there to see but cannot be hit
            v._NetAway(st == EwNet.DEAD || st == EwNet.RESET, st == EwNet.DEAD, st == EwNet.RESET ? "Walking back" : "");
            if (st == EwNet.IDLE || shownState[i] == EwNet.DEAD || shownState[i] < 0) v._NetSnap(health[i], full[i]);
            shownState[i] = st;
        }
        if (st == EwNet.DEAD) return;
        // it stands on the ground under it, measured again once it has moved
        Vector3 p = pos[i];
        Vector3 g = grounded[i];
        if (Mathf.Abs(p.x - g.x) + Mathf.Abs(p.z - g.z) > 0.1f)
        {
            g = new Vector3(p.x, GroundAt(p), p.z);
            grounded[i] = g;
        }
        p.y = g.y;
        pos[i] = p;
        shownYaw[i] = Mathf.MoveTowardsAngle(shownYaw[i], facing[i], 540f * dt);
        v.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, shownYaw[i], 0f));

        bool casting = cast[i] != 0 && st == EwNet.COMBAT;
        float castSeconds = 0f;
        float castEnd = 0f;
        if (casting)
        {
            int row = RowOf(i);
            castSeconds = aCast[row] + (aShapes[row] - 1) * aGap[row];
            castEnd = now + castSeconds - SecondsSince(ms, castStart[i]);
            if (shownCast[i] != row)
            {
                shownCast[i] = row;
                v._NetCastName(aName[row]);
            }
        }
        float exposedUntil = IsExposed(i, ms) ? now + (exposed[i] - ms) * 0.001f : -100f;
        v._NetState(health[i], full[i], casting, castEnd, castSeconds, pips[i], exposedUntil, st == EwNet.COMBAT);
    }

    // =====================================================================================
    // every client: its own hits
    // =====================================================================================

    /// <summary>From a view: the local player's hit took this much from the enemy.</summary>
    public void _Report(int i, float dealt)
    {
        if (!ready || i < 0 || i >= n || dealt <= 0f) return;
        outDamage[i] += dealt;
        tagged[i] = true;
        myThreat[i] += dealt * combat._ThreatScale();
        outThreat[i] += dealt * combat._ThreatScale();
    }

    /// <summary>
    /// The threat meter, worked out a few times a second: of everything in the fight, the enemy
    /// the local player is nearest to pulling. The share is their threat against what it takes
    /// to pull, THREAT_PULL times the target's, so 100% is the moment it turns. A player who
    /// already holds an enemy has it. The top figure comes from the master on a coarse scale,
    /// and a taunt is only seen once it has worked, so this is a guide and not a proof.
    /// </summary>
    public void _ThreatLook()
    {
        threatShare = 0f;
        threatAggro = false;
        threatOn = -1;
        VRCPlayerApi self = Networking.LocalPlayer;
        if (!ready || !Utilities.IsValid(self)) return;
        int id = self.playerId;
        for (int i = 0; i < n; i++)
        {
            if (state[i] != EwNet.COMBAT) continue;
            bool holds = target[i] == id;
            float share = 1f;
            if (holds)
            {
                if (myThreat[i] < topThreat[i]) myThreat[i] = topThreat[i];      // a taunt, or the master's count ran ahead
            }
            else
            {
                if (topThreat[i] <= 0f || myThreat[i] <= 0f) continue;
                share = Mathf.Min(0.99f, myThreat[i] / (topThreat[i] * EwTuning.THREAT_PULL));
            }
            if (share > threatShare)
            {
                threatShare = share;
                threatAggro = holds;
                threatOn = i;
            }
        }
    }

    public float _ThreatShare()
    {
        return threatShare;
    }

    public bool _ThreatAggro()
    {
        return threatAggro;
    }

    public string _ThreatName()
    {
        return threatOn >= 0 ? tName[kinds[threatOn]] : "";
    }

    /// <summary>From the combat manager: the local player healed this much.</summary>
    public void _ReportHealing(float amount)
    {
        if (!ready || amount <= 0f) return;
        outHealing += amount;
        // the meter's own count, by the master's rule: healing is threat on every enemy fighting within reach, split between them
        Vector3 at = combat._Feet();
        int fighting = 0;
        for (int i = 0; i < n; i++)
        {
            if (state[i] == EwNet.COMBAT && Flat(at, pos[i]) <= EwTuning.HIT_RANGE) fighting++;
        }
        if (fighting == 0) return;
        float each = Mathf.Min(amount, EwTuning.HIT_CAP) * EwTuning.THREAT_HEAL / fighting;
        for (int i = 0; i < n; i++)
        {
            if (state[i] == EwNet.COMBAT && Flat(at, pos[i]) <= EwTuning.HIT_RANGE) myThreat[i] += each;
        }
    }

    private void Report(float now)
    {
        if (now < nextReport) return;
        nextReport = now + EwTuning.HIT_FLUSH;
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            if (outDamage[i] > 0f || outThreat[i] > 0f) count++;
        }
        if (count == 0 && outHealing <= 0f) return;
        // a report of healing alone still carries one entry, for no enemy, so no list is ever sent empty
        int size = count > 0 ? count : 1;
        int[] ids = new int[size];
        float[] damage = new float[size];
        float[] grudge = new float[size];
        ids[0] = -1;
        int k = 0;
        for (int i = 0; i < n; i++)
        {
            if (outDamage[i] <= 0f && outThreat[i] <= 0f) continue;
            ids[k] = i;
            damage[k] = outDamage[i];
            grudge[k] = outThreat[i];
            outDamage[i] = 0f;
            outThreat[i] = 0f;
            k++;
        }
        float healing = outHealing;
        outHealing = 0f;
        if (Networking.IsOwner(gameObject)) ApplyHits(Networking.LocalPlayer, ids, damage, grudge, healing);
        else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetHits), ids, damage, grudge, healing);
    }

    public void _SendInterrupt(int i)
    {
        if (!ready) return;
        if (i >= 0 && i < n && cast[i] != 0 && state[i] == EwNet.COMBAT && pips[i] == 0 && (aFlags[RowOf(i)] & EwEnemyTable.FLAG_ERASE) != 0)
        {
            // breaking this cast costs the one who breaks it: more damage taken, so the breakers take turns
            if (feedback < EwTuning.FEEDBACK_MAX) feedback += 1;
            feedbackClear = 0f;
            feedbackAt = Time.time;
            combat._Say("Feedback x" + feedback.ToString() + ": you take " + (feedback * EwTuning.FEEDBACK_STEP * 100f).ToString("0") + "% more. " + (feedbackFades > 0f ? "Let someone else break the next one" : "The Print Floor clears it"));
        }
        // an interrupt that reaches a casting enemy counts for a quest that teaches it, whether it takes a pip or breaks the cast
        if (quests != null && i >= 0 && i < n && cast[i] != 0 && state[i] == EwNet.COMBAT) quests._Interrupted();
        if (Networking.IsOwner(gameObject)) ApplyInterrupt(i);
        else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetInterrupt), i);
    }

    /// <summary>For the display and the Effects page: the stacks of Shredded on this client's player, and the seconds they last.</summary>
    public int _Shredded()
    {
        return Time.time < shreddedUntil ? shredded : 0;
    }

    public float _ShreddedLeft()
    {
        return shreddedUntil - Time.time;
    }

    /// <summary>The stacks of Feedback on this client's player.</summary>
    public int _Feedback()
    {
        return feedback;
    }

    /// <summary>A copied mark has hit this client's player while it belonged to someone else: they are marked next.</summary>
    public void _SendCopied()
    {
        if (!ready) return;
        if (Networking.IsOwner(gameObject)) ApplyCopied(Networking.LocalPlayer);
        else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetCopied));
    }

    [NetworkCallable(maxEventsPerSecond: 2)]
    public void NetCopied()
    {
        if (!ready || !Networking.IsOwner(gameObject)) return;
        ApplyCopied(NetworkCalling.CallingPlayer);
    }

    private void ApplyCopied(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || copyCount >= copyQueue.Length) return;
        for (int k = 0; k < copyCount; k++)
        {
            if (copyQueue[k] == player.playerId) return;
        }
        copyQueue[copyCount] = player.playerId;
        copyCount++;
    }

    /// <summary>
    /// The meter of a fight that has one. Every client shows it on the arena's gauge and tells its
    /// player when it moves; at 100 each client's own player, if they are in the fight, is
    /// unprinted. The master then gives the fight up. A player's Feedback is cleared here too.
    /// </summary>
    private void TickMeter(float dt, float now, bool mine, Vector3 feet, bool down)
    {
        if (meter != shownMeter)
        {
            if (shownMeter >= 0 && meter > shownMeter) combat._Say("Erasure " + meter.ToString() + "%");
            shownMeter = meter;
            if (meterText != null) meterText.text = "ERASURE\n" + meter.ToString() + "%";
            if (meterFill != null) meterFill.localScale = new Vector3(1f, Mathf.Max(meter * 0.01f, 0.001f), 1f);
        }
        if (meter >= 100)
        {
            if (!erased)
            {
                erased = true;
                bool below = printFloor != null && Flat(feet, printFloor.position) <= printFloorRadius;
                if (!down && (below || Flat(feet, home[meterBoss]) <= EwTuning.RAID_LEASH + 15f))
                {
                    combat._Say("Erasure complete: your pattern is gone");
                    combat._EnemyHitSure(10000000f, tLevel[kinds[meterBoss]], "Erasure", home[meterBoss]);
                }
            }
            if (mine)
            {
                if (wipeAt <= 0f) wipeAt = now + 3f;
                else if (now >= wipeAt)
                {
                    wipeAt = 0f;
                    meter = 0;
                    ResetPack(meterBoss, now);
                }
            }
        }
        else
        {
            erased = false;
        }
        if (feedback > 0 && feedbackFades > 0f && Time.time - feedbackAt >= feedbackFades)
        {
            feedback = 0;
            combat._Say("Feedback has worn off");
        }
        if (feedback > 0 && printFloor != null)
        {
            if (Flat(feet, printFloor.position) <= printFloorRadius)
            {
                feedbackClear += dt;
                if (feedbackClear >= EwTuning.FEEDBACK_CLEAR)
                {
                    feedback = 0;
                    combat._Say("Feedback cleared");
                }
            }
            else
            {
                feedbackClear = 0f;
            }
        }
    }

    public void _SendTaunt(int i, float seconds)
    {
        if (!ready) return;
        if (Networking.IsOwner(gameObject)) ApplyTaunt(Networking.LocalPlayer.playerId, i, seconds);
        else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetTaunt), i, seconds);
    }

    public void _SendExpose(int i, float extra)
    {
        if (!ready) return;
        if (Networking.IsOwner(gameObject)) ApplyExpose(i, extra);
        else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetExpose), i, extra);
    }

    public void _SendResetAll()
    {
        if (!ready) return;
        if (Networking.IsOwner(gameObject)) NetResetAll();
        else SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetResetAll));
    }

    // =====================================================================================
    // questions other scripts ask
    // =====================================================================================

    /// <summary>How many enemies are in a fight.</summary>
    public int _Fighting()
    {
        if (!ready) return 0;
        int count = 0;
        for (int i = 0; i < n; i++)
        {
            if (state[i] == EwNet.COMBAT) count++;
        }
        return count;
    }

    /// <summary>Whether an enemy is fighting within that many metres of a point. A revive there is a battle revive.</summary>
    /// <summary>
    /// The raid encounter a player standing at a point is part of, as its pack's number, or -1.
    /// They are part of it when a boss built for ten or more is fighting and they stand within its
    /// reach of its post, or have hit it in this fight, or stand in the room it banishes players to.
    /// A player anywhere else is in no raid, however many raids are being fought.
    /// </summary>
    public int _RaidPackAt(Vector3 point)
    {
        if (!ready) return -1;
        bool banished = printFloor != null && Flat(point, printFloor.position) <= printFloorRadius;
        int nearest = -1;
        float least = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            if (state[i] != EwNet.COMBAT || tParty[kinds[i]] < 10) continue;
            if (tagged[i] || Flat(point, home[i]) <= LeashOf(i) + 15f) return packs[i];
            if (!banished) continue;
            float away = Flat(printFloor.position, home[i]);
            if (away < least)
            {
                least = away;
                nearest = packs[i];
            }
        }
        return nearest;
    }

    /// <summary>Whether anything in a pack is still fighting. A wipe ends it too: with nobody left to fight, the pack walks back.</summary>
    public bool _PackFighting(int pack)
    {
        if (!ready || pack < 0) return false;
        for (int i = 0; i < n; i++)
        {
            if (packs[i] == pack && state[i] == EwNet.COMBAT) return true;
        }
        return false;
    }

    /// <summary>Whether a pack is dealt with: every enemy of it that is not held in reserve is dead. A door can wait on this.</summary>
    public bool _PackCleared(int pack)
    {
        if (!ready) return false;
        bool any = false;
        for (int i = 0; i < n; i++)
        {
            if (packs[i] != pack || reserve[i]) continue;
            any = true;
            if (state[i] != EwNet.DEAD) return false;
        }
        return any;
    }

    /// <summary>The fight's meter as a player standing at a point should see it: 0 to 100, and 0 for anyone who is not in that fight.</summary>
    public int _MeterAt(Vector3 point)
    {
        if (!ready || meterBoss < 0 || meter <= 0) return 0;
        bool below = printFloor != null && Flat(point, printFloor.position) <= printFloorRadius;
        return (below || Flat(point, home[meterBoss]) <= EwTuning.RAID_LEASH + 15f) ? meter : 0;
    }

    public bool _FightNear(Vector3 point, float metres)
    {
        if (!ready) return false;
        for (int i = 0; i < n; i++)
        {
            if (state[i] == EwNet.COMBAT && Flat(point, pos[i]) <= metres) return true;
        }
        return false;
    }

    private void DebugLine(float now, bool mine)
    {
        debugAt = now + 1f;
        if (now - bytesSince >= 4f)
        {
            kbPerSecond = bytesSent / (now - bytesSince) / 1024f;
            bytesSent = 0;
            bytesSince = now;
        }
        VRCPlayerApi owner = Networking.GetOwner(gameObject);
        string who = Utilities.IsValid(owner) ? owner.displayName : "nobody";
        int awake = 0;
        int alive = 0;
        for (int i = 0; i < n; i++)
        {
            if (state[i] == EwNet.COMBAT) awake++;
            if (state[i] != EwNet.DEAD) alive++;
        }
        string words = "WARDEN YARD\nRun by " + who + (mine ? " (you)" : "") + "\n" + awake.ToString() + " fighting, " + alive.ToString() + " of " + n.ToString() + " standing";
        if (mine) words += "\nSending " + kbPerSecond.ToString("0.00") + " KB a second, " + sends.ToString() + " sends";
        debugText.text = words;
    }
}
