using UdonSharp;
using UnityEngine;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

/// <summary>
/// The starting battlefield (design document, section 14, and the owner's paper map v0.1), code drop 46.
///
/// One field with two mirrored sides: the Outlaws to the west and the Ashcloak to the east, with a ridge
/// nobody can cross between them and the Old-Eden Relic in the crater at the centre. Each side climbs
/// through the same six stops, from its Arrival Crater in the south to its gate in the north, and each
/// stop is one story step, told in the faction's own voice by the quests of EwQuestTable.
///
/// This script is the part that belongs to no quest:
///   - It puts an Arrival on its own side at the stop it had reached, and hands it the first quest.
///   - A new Arrival's hands are empty until it reports in at the Rally Camp, where it is given its
///     class weapon.
///   - It is the backstop behind the invisible walls: a player found on the other side, or outside the
///     field, is returned to their own side's stop.
///   - It shows the tutorial lines, one for each stop, never during a fight.
///   - Its gate is one way: once the last step is handed in, it marks the character and the account as
///     finished and sends the character to the Landing. The proving ground stands in for the Landing.
///   - The skip, for an account that has finished it once: level 3, the weapon, the six steps done.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwStartZone : UdonSharpBehaviour
{
    public EwCharacters characters;
    public EwCombat combat;
    public EwQuests quests;
    public EwLevels levels;
    public EwInventory inventory;
    public EwTitle title;
    [Tooltip("The middle of the field, at the relic. West of it is the Outlaws' side and east the Ashcloak's.")]
    public Transform centre;
    [Tooltip("The six stops of each side, south to north: where a character that had reached that stop comes back in.")]
    public Transform[] outlawStops;
    public Transform[] ashcloakStops;
    [Tooltip("Half the field's width and depth, in metres, to its outer walls.")]
    public float halfWide = 275f;
    public float halfDeep = 175f;
    [Tooltip("How far from the middle line each side's ridge wall stands.")]
    public float ridgeWall = 42f;

    private bool started;
    private VRCPlayerApi me;
    private bool inside;
    private int faction = 1;
    private int[] chainOutlaws;
    private int[] chainAshcloak;
    private int[] stopPlaceOutlaws;
    private int[] stopPlaceAshcloak;
    private string[] hints;
    private int hintsSeen;
    private float checkAt;
    private const string KeyHints = "ew_start_hints";

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        chainOutlaws = new int[]
        {
            EwQuestTable.Q_O_ARRIVAL, EwQuestTable.Q_O_REPORT, EwQuestTable.Q_O_TRAINING,
            EwQuestTable.Q_O_FRONT, EwQuestTable.Q_O_BREACH, EwQuestTable.Q_O_GATE
        };
        chainAshcloak = new int[]
        {
            EwQuestTable.Q_A_ARRIVAL, EwQuestTable.Q_A_REPORT, EwQuestTable.Q_A_TRAINING,
            EwQuestTable.Q_A_FRONT, EwQuestTable.Q_A_BREACH, EwQuestTable.Q_A_GATE
        };
        stopPlaceOutlaws = new int[]
        {
            EwQuestTable.P_O_CRATER, EwQuestTable.P_O_RALLY, EwQuestTable.P_O_TRAINING,
            EwQuestTable.P_O_FRONT, EwQuestTable.P_O_BREACH, EwQuestTable.P_O_OVERLOOK
        };
        stopPlaceAshcloak = new int[]
        {
            EwQuestTable.P_A_CRATER, EwQuestTable.P_A_RALLY, EwQuestTable.P_A_TRAINING,
            EwQuestTable.P_A_FRONT, EwQuestTable.P_A_BREACH, EwQuestTable.P_A_OVERLOOK
        };
        // the design's pop-ups for the starting battlefield (section 14), one at each stop as it comes up
        hints = new string[]
        {
            "MOVING: the stick or WASD to move, A or Space to jump, jump again in the air for your class's own jump. Shift, or two flicks of the stick, dashes",
            "YOUR WEAPON: pull a trigger, or click, for the weapon attack. Each hand has its own",
            "THE WHEELS: the number keys use an ability at once. In VR squeeze a grip, move the hand to an ability, let go, then pull the trigger",
            "TELEGRAPHS: red on the ground is where an enemy will hit, and it lands when it fills. Yours are cream, heals green",
            "THE DISPLAY: health, your class's resource and dash charges sit at the bottom. The tablet (I) has your character, abilities, quests and settings",
            "THE TABLET: Settings has colour-blind telegraph sets and VR comfort. The gate ahead leads one way, to the Landing"
        };
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        int seen;
        if (PlayerData.TryGetInt(player, KeyHints, out seen)) hintsSeen = seen;
    }

    private int[] Chain()
    {
        return faction == EwSave.FACTION_ASHCLOAK ? chainAshcloak : chainOutlaws;
    }

    private Transform[] Stops()
    {
        return faction == EwSave.FACTION_ASHCLOAK ? ashcloakStops : outlawStops;
    }

    /// <summary>How many of the six steps the character in play has finished.</summary>
    private int StepsDone()
    {
        if (quests == null) return 0;
        int[] chain = Chain();
        int done = 0;
        for (int i = 0; i < chain.Length; i++)
        {
            if (!quests._Done(chain[i])) break;
            done++;
        }
        return done;
    }

    /// <summary>The stop the character comes back in at: the one its unfinished step belongs to.</summary>
    private Transform Stop()
    {
        Transform[] stops = Stops();
        if (stops == null || stops.Length == 0) return null;
        int at = StepsDone();
        if (at >= stops.Length) at = stops.Length - 1;
        return stops[at];
    }

    private void ToStop()
    {
        Transform stop = Stop();
        if (stop == null || !Utilities.IsValid(me)) return;
        if (title != null)
        {
            title._Move(stop);              // keeps any fade over the eyes through the move
            return;
        }
        me.SetVelocity(Vector3.zero);
        me.TeleportTo(stop.position, stop.rotation);
    }

    /// <summary>
    /// The title area puts an Arrival on the battlefield: on its side, at the stop it had reached, with its
    /// step's quest, and with empty hands until the Rally Camp.
    /// </summary>
    public void _Enter()
    {
        Init();
        if (characters != null) faction = characters._FactionOf(characters._Slot());
        if (faction != EwSave.FACTION_ASHCLOAK) faction = EwSave.FACTION_OUTLAWS;
        inside = true;
        ToStop();
        GiveStep();
        Hands();
        if (combat != null && StepsDone() == 0) combat._Say("Unregistered pattern detected. Removal authorized.");
    }

    /// <summary>The proving ground's test post: the character in play visits its faction's side, armed as it is.</summary>
    public void _Visit()
    {
        Init();
        if (title != null && !title._InWorld()) return;
        if (combat != null && combat._InFight())
        {
            combat._Say("Not during a fight");
            return;
        }
        _Enter();
    }

    /// <summary>The character is somewhere else: nothing of the battlefield applies.</summary>
    public void _Leave()
    {
        Init();
        inside = false;
        if (combat != null) combat._SetHands(combat.locked, false);
    }

    /// <summary>Makes sure the step the character is on has its quest: the first is handed out here, the rest follow each other.</summary>
    private void GiveStep()
    {
        if (quests == null) return;
        int[] chain = Chain();
        int at = StepsDone();
        if (at < chain.Length) quests._Give(chain[at]);
    }

    /// <summary>Empty hands before the Rally Camp's step is done; the class weapon the moment it is.</summary>
    private void Hands()
    {
        if (combat == null) return;
        bool reported = quests == null || quests._Done(Chain()[1]);
        bool hasWeapon = inventory == null || inventory._HasWeapon();
        if (reported && !hasWeapon && inventory != null)
        {
            inventory._GiveClassWeapon(combat.level, faction);
            hasWeapon = true;
            combat._Say("Weapon issued: " + EwClassData.Weapon()[Mathf.Clamp(combat.playerClass, 0, EwClassData.Count - 1)].ToLower());
        }
        combat._SetHands(combat.locked, !hasWeapon);
    }

    private void Update()
    {
        if (!started || !inside || combat == null || centre == null || !Utilities.IsValid(me)) return;
        float now = Time.time;
        if (now < checkAt) return;
        checkAt = now + 0.25f;
        Hands();
        if (title != null && !title._InWorld()) return;

        // where the player is on the field: x east, z north, from the relic
        Vector3 at = centre.InverseTransformPoint(me.GetPosition());
        float back = EwTuning.START_BACKSTOP;
        bool wrongSide = faction == EwSave.FACTION_ASHCLOAK ? at.x < ridgeWall - back : at.x > -ridgeWall + back;
        bool outside = Mathf.Abs(at.x) > halfWide + back || Mathf.Abs(at.z) > halfDeep + back || at.y < -60f;
        if (wrongSide || outside)
        {
            // the backstop behind the invisible walls (section 14)
            ToStop();
            combat._Say("Returned to your side of the ridge");
            return;
        }
        if (!combat._InFight()) Hint();
    }

    /// <summary>One line the first time each stop is reached, never over a fight.</summary>
    private void Hint()
    {
        if (hints == null) return;
        int[] places = faction == EwSave.FACTION_ASHCLOAK ? stopPlaceAshcloak : stopPlaceOutlaws;
        float[] px = EwQuestTable.PlaceX();
        float[] pz = EwQuestTable.PlaceZ();
        float[] pr = EwQuestTable.PlaceRadius();
        Vector3 feet = me.GetPosition();
        for (int i = 0; i < places.Length && i < hints.Length; i++)
        {
            int bit = 1 << i;
            if ((hintsSeen & bit) != 0) continue;
            float dx = feet.x - px[places[i]];
            float dz = feet.z - pz[places[i]];
            if (dx * dx + dz * dz > pr[places[i]] * pr[places[i]]) continue;
            hintsSeen = hintsSeen | bit;
            PlayerData.SetInt(KeyHints, hintsSeen);
            combat._Say(hints[i]);
            return;
        }
    }

    /// <summary>The gate at the sixth stop. It only leads out, and only once the last step is handed in.</summary>
    public void _Gate()
    {
        Init();
        if (!inside || combat == null) return;
        if (combat._InFight())
        {
            combat._Say("The gate will not open during a fight");
            return;
        }
        int[] chain = Chain();
        bool arrival = characters != null && !characters._Finished(characters._Slot());
        if (arrival && quests != null && !quests._Done(chain[chain.Length - 1]))
        {
            combat._Say("The gate opens once the last report is made");
            return;
        }
        if (arrival && characters != null) characters._MarkFinished();
        inside = false;
        combat._SetHands(combat.locked, false);
        combat._Say("The Landing. The proving ground stands in for it until the hub is built");
        if (title != null) title._Arrive();
    }

    /// <summary>
    /// The skip, for an account that has finished the battlefield once: the new character arrives in the
    /// Landing at level 3 with its weapon and the six steps done (section 14).
    /// </summary>
    public void _Skip()
    {
        Init();
        if (characters != null) faction = characters._FactionOf(characters._Slot());
        if (faction != EwSave.FACTION_ASHCLOAK) faction = EwSave.FACTION_OUTLAWS;
        int level = Mathf.RoundToInt(EwTuning.START_SKIP_LEVEL);
        if (levels != null) levels._AtLeast(level);
        if (quests != null)
        {
            int[] chain = Chain();
            for (int i = 0; i < chain.Length; i++) quests._MarkDone(chain[i]);
        }
        if (inventory != null) inventory._GiveClassWeapon(level, faction);
        if (characters != null) characters._MarkFinished();
        inside = false;
        if (combat != null) combat._SetHands(combat.locked, false);
    }
}
