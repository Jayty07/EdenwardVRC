using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// Quests (design document, section 13) and the tablet's Quests page (the design canvas's "Quests page").
///
/// Quests are data (Data/quests.csv, baked into EwQuestTable): a list of steps, each an objective type,
/// a target and a count. The seven objective types all work: defeat (an enemy of a kind, or any, falls
/// with this player's credit), use (an ability of the wheel lands on a foe or an ally), interact (the
/// player uses a giver), collect (the player picks up one of their own pickups), reach (the player comes
/// within a place's radius), defend (the player is in a fight inside a place, counted in seconds) and
/// survive (the same, in a fight and on their feet). No chain uses the same type twice in a row, which
/// the bake checks.
///
/// Story quests are taken from their giver and their last step is handed in there. Tasks are taken from
/// a task board and complete remotely. A challenge is offered on entering its place and starts when the
/// player accepts it on the Quests page; it fails if its clock runs out. Up to ten are active.
///
/// The page lists the active quests, each tagged Story, Task or Challenge with its count and a Tracked
/// mark. The picked one shows its text a page at a time with Next and Skip, its objective with its count,
/// its reward and where it is handed in, and Tracked and Abandon. Bars under the list show how much of
/// the zone's story, tasks, challenges, discoveries and zone events are done. Tracked quests show on the
/// display's quest tracker and, in VR, on the palm.
///
/// Saved under one key a character, 110 bytes as the save's quest block: ten active quests of five bytes
/// (the quest's number plus one, its step, a counter of two bytes and a flags byte with Tracked), then a
/// bit for each completed quest, then a bit for each discovery.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwQuests : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwInventory inventory;
    public EwSupplies supplies;
    public EwTablet tablet;
    [Tooltip("For each place of EwQuestTable, its object in the world, or nothing: givers, boards and pickups.")]
    public GameObject[] placeObjects;

    [Header("The page")]
    public Image[] rowFrames;
    public Text[] rowNames;
    public Text[] rowTags;
    public Text[] rowCounts;
    public Text detailTitle;
    public Text detailText;
    public Text detailPage;
    public Text detailObjective;
    public Text detailReward;
    public Image[] buttonFrames;
    public Text[] buttonTexts;
    public Image[] barFills;
    public Text[] barTexts;
    public Text emptyText;

    [Header("The tracker")]
    public Text hudTracker;
    public Text wristTracker;

    [HideInInspector] public int slot;
    [HideInInspector] public int faction;      // the character in play's: 1 the Outlaws, 2 the Ashcloak. A quest of the other side is never offered
    [Tooltip("Experience for finished quests (code drop 46).")]
    public EwLevels levels;

    public const int ButtonNext = 0;
    public const int ButtonSkip = 1;
    public const int ButtonTrack = 2;
    public const int ButtonAbandon = 3;
    public const int ButtonAccept = 4;
    public const int ButtonDecline = 5;

    private const string Key = "ew_pg_quests";
    private const int BlockSize = 110;
    private const int ActiveBytes = 5;
    private const int DoneAt = 50;
    private const int FoundAt = 100;

    private bool started;
    private VRCPlayerApi me;
    private byte[] block;
    private int picked = -1;              // a row of the log, or 10 for the offered challenge
    private int textPage;
    private int offered = -1;             // a challenge offered and not yet taken
    private float[] startedAt;            // a challenge's start, by active row
    private float[] lastUse;              // by ability: so one cast that lands several times counts once
    private float[] pickupBack;           // by place: when a collected pickup comes back
    private float saveAt = -1f;
    private float checkAt;
    private float trackAt;
    private int wasInside = -1;
    private int[] rowValue;               // what each row of the page shows: a log row, or 10 for the offer

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        block = new byte[BlockSize];
        startedAt = new float[10];
        lastUse = new float[EwAbilityTable.COUNT];
        pickupBack = new float[EwQuestTable.PLACES];
        rowValue = new int[11];
        for (int i = 0; i < rowValue.Length; i++) rowValue[i] = -1;
        for (int i = 0; i < lastUse.Length; i++) lastUse[i] = -10f;
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Init();
        Load(player);
    }

    /// <summary>Before the character board switches characters: a waiting save is written now.</summary>
    public void _Flush()
    {
        Init();
        if (saveAt < 0f) return;
        saveAt = -1f;
        PlayerData.SetBytes(SlotKey(Key), block);
    }

    public void _LoadSlot()
    {
        Init();
        if (Utilities.IsValid(me)) Load(me);
    }

    private void Load(VRCPlayerApi player)
    {
        EwBytes.Clear(block, 0, BlockSize);
        byte[] saved;
        if (PlayerData.TryGetBytes(player, SlotKey(Key), out saved) && saved != null && saved.Length == BlockSize)
        {
            for (int i = 0; i < BlockSize; i++) block[i] = saved[i];
        }
        // anything that names a quest or a step that no longer exists is let go
        for (int r = 0; r < 10; r++)
        {
            int q = QuestAt(r);
            if (q >= EwQuestTable.COUNT || (q >= 0 && StepAt(r) >= EwQuestTable.Steps()[q])) EwBytes.Clear(block, r * ActiveBytes, ActiveBytes);
            // a challenge's clock does not survive leaving: it is given up
            if (q >= 0 && q < EwQuestTable.COUNT && EwQuestTable.Type()[q] == EwQuestTable.CHALLENGE) EwBytes.Clear(block, r * ActiveBytes, ActiveBytes);
        }
        picked = -1;
        offered = -1;
        Show();
        Track();
    }

    private string SlotKey(string key)
    {
        return slot == 0 ? key : key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    // =====================================================================================
    // the block
    // =====================================================================================

    private int QuestAt(int row)
    {
        return EwBytes.GetU8(block, row * ActiveBytes) - 1;
    }

    private int StepAt(int row)
    {
        return EwBytes.GetU8(block, row * ActiveBytes + 1);
    }

    private int CounterAt(int row)
    {
        return EwBytes.GetU16(block, row * ActiveBytes + 2);
    }

    private bool TrackedAt(int row)
    {
        return (EwBytes.GetU8(block, row * ActiveBytes + 4) & 1) != 0;
    }

    private void SetCounter(int row, int n)
    {
        EwBytes.PutU16(block, row * ActiveBytes + 2, Mathf.Clamp(n, 0, 65535));
    }

    private bool Done(int q)
    {
        return q >= 0 && (block[DoneAt + q / 8] & (1 << (q % 8))) != 0;
    }

    private bool Found(int place)
    {
        return place >= 0 && (block[FoundAt + place / 8] & (1 << (place % 8))) != 0;
    }

    /// <summary>Whether this character has found a discovery: the Map page marks only those.</summary>
    public bool _Found(int place)
    {
        Init();
        return Found(place);
    }

    private int RowOf(int q)
    {
        for (int r = 0; r < 10; r++)
        {
            if (QuestAt(r) == q) return r;
        }
        return -1;
    }

    private int ActiveCount()
    {
        int n = 0;
        for (int r = 0; r < 10; r++)
        {
            if (QuestAt(r) >= 0) n++;
        }
        return n;
    }

    private void Changed()
    {
        saveAt = Time.time + 1f;
        Show();
        Track();
    }

    // =====================================================================================
    // taking, advancing, finishing
    // =====================================================================================

    private bool Take(int q)
    {
        if (q < 0 || q >= EwQuestTable.COUNT || Done(q) || RowOf(q) >= 0) return false;
        int free = -1;
        for (int r = 0; r < 10; r++)
        {
            if (QuestAt(r) < 0)
            {
                free = r;
                break;
            }
        }
        if (free < 0)
        {
            if (combat != null) combat._Say("Ten quests are active: abandon one first");
            return false;
        }
        EwBytes.Clear(block, free * ActiveBytes, ActiveBytes);
        EwBytes.PutU8(block, free * ActiveBytes, q + 1);
        // a new quest is tracked while fewer than three are
        int tracked = 0;
        for (int r = 0; r < 10; r++)
        {
            if (QuestAt(r) >= 0 && TrackedAt(r)) tracked++;
        }
        if (tracked < 3) EwBytes.PutU8(block, free * ActiveBytes + 4, 1);
        startedAt[free] = Time.time;
        picked = free;
        textPage = 0;
        if (combat != null) combat._Say("Quest taken: " + EwQuestTable.Name()[q]);
        Changed();
        return true;
    }

    /// <summary>Adds to the counter of every active step of this objective type and target. Returns whether any counted.</summary>
    private bool Count(int objective, int target, int on, int amount)
    {
        bool any = false;
        int[] obj = EwQuestTable.Objective();
        int[] tgt = EwQuestTable.Target();
        int[] ons = EwQuestTable.On();
        int[] first = EwQuestTable.First();
        for (int r = 0; r < 10; r++)
        {
            int q = QuestAt(r);
            if (q < 0) continue;
            int s = first[q] + StepAt(r);
            if (obj[s] != objective) continue;
            // -1 is any target of a table; the targets below it (weapons, interrupt, telegraph) are their own
            if (tgt[s] != -1 && tgt[s] != target) continue;
            if (tgt[s] == -1 && target < -1) continue;
            if (on > 0 && ons[s] > 0 && ons[s] != on) continue;
            SetCounter(r, CounterAt(r) + amount);
            any = true;
            if (CounterAt(r) >= EwQuestTable.Count()[s]) Advance(r);
        }
        if (any) Changed();
        return any;
    }

    private void Advance(int row)
    {
        int q = QuestAt(row);
        if (q < 0) return;
        int next = StepAt(row) + 1;
        if (next >= EwQuestTable.Steps()[q])
        {
            Finish(row);
            return;
        }
        EwBytes.PutU8(block, row * ActiveBytes + 1, next);
        SetCounter(row, 0);
        if (picked == row) textPage = 0;
        if (combat != null) combat._Say(EwQuestTable.Name()[q] + ": " + ObjectiveWords(EwQuestTable.First()[q] + next, 0));
    }

    private void Finish(int row)
    {
        int q = QuestAt(row);
        EwBytes.Clear(block, row * ActiveBytes, ActiveBytes);
        block[DoneAt + q / 8] = (byte)(block[DoneAt + q / 8] | (1 << (q % 8)));
        int shards = EwQuestTable.RewardShards()[q];
        if (shards > 0 && inventory != null) inventory._AddShards(shards);
        int kind = EwQuestTable.RewardSupply()[q];
        int n = EwQuestTable.RewardCount()[q];
        if (kind > 0 && n > 0 && supplies != null) supplies._Add(kind, n, true);
        if (picked == row) picked = -1;
        if (combat != null) combat._Say("Quest complete: " + EwQuestTable.Name()[q] + RewardWords(q));
        int xp = EwQuestTable.RewardXp()[q];
        if (xp > 0 && levels != null) levels._Quest(xp);
        // a chain: the next quest starts by itself
        int[] after = EwQuestTable.After();
        bool[] auto = EwQuestTable.Auto();
        for (int next = 0; next < EwQuestTable.COUNT; next++)
        {
            if (after[next] == q && auto[next] && Fits(next)) Take(next);
        }
        // a story step saves at once (design document, section 11)
        saveAt = Time.time;
    }

    /// <summary>Whether this character may take a quest: it is their faction's, and what comes before it is done.</summary>
    private bool Fits(int q)
    {
        int f = EwQuestTable.Faction()[q];
        if (f != 0 && f != faction) return false;
        int before = EwQuestTable.After()[q];
        return before < 0 || Done(before);
    }

    /// <summary>The starting battlefield hands a new Arrival its first quest. Returns whether it is now active or done.</summary>
    public bool _Give(int q)
    {
        Init();
        if (q < 0 || q >= EwQuestTable.COUNT) return false;
        if (Done(q) || RowOf(q) >= 0) return true;
        if (!Fits(q)) return false;
        return Take(q);
    }

    public bool _Done(int q)
    {
        Init();
        return Done(q);
    }

    public bool _Active(int q)
    {
        Init();
        return RowOf(q) >= 0;
    }

    /// <summary>The skip: a quest is marked finished with no reward.</summary>
    public void _MarkDone(int q)
    {
        Init();
        if (q < 0 || q >= EwQuestTable.COUNT) return;
        int row = RowOf(q);
        if (row >= 0) EwBytes.Clear(block, row * ActiveBytes, ActiveBytes);
        block[DoneAt + q / 8] = (byte)(block[DoneAt + q / 8] | (1 << (q % 8)));
        Changed();
    }

    /// <summary>A character has just been made in this slot: nothing an earlier one did is kept.</summary>
    public void _NewArrival()
    {
        Init();
        EwBytes.Clear(block, 0, BlockSize);
        picked = -1;
        offered = -1;
        PlayerData.SetBytes(SlotKey(Key), block);
        saveAt = -1f;
        Show();
        Track();
    }

    /// <summary>An enemy's shape landed close by and missed this player.</summary>
    public void _Dodged()
    {
        Init();
        Count(EwQuestTable.OB_SURVIVE, EwQuestTable.T_TELEGRAPH, 0, 1);
    }

    /// <summary>This player's interrupt reached an enemy in the middle of a cast.</summary>
    public void _Interrupted()
    {
        Init();
        Count(EwQuestTable.OB_USE, EwQuestTable.T_INTERRUPT, EwQuestTable.ON_FOE, 1);
    }

    private string RewardWords(int q)
    {
        string s = "";
        int shards = EwQuestTable.RewardShards()[q];
        int kind = EwQuestTable.RewardSupply()[q];
        int n = EwQuestTable.RewardCount()[q];
        if (shards > 0) s += "  " + shards.ToString() + " Shards";
        if (kind > 0 && n > 0 && supplies != null) s += (s.Length > 0 ? "," : "") + "  " + n.ToString() + " " + supplies._Name(kind);
        return s;
    }

    // =====================================================================================
    // what the world tells it
    // =====================================================================================

    /// <summary>An enemy of this kind fell and this player had a hand in it.</summary>
    public void _Defeated(int kind)
    {
        Init();
        Count(EwQuestTable.OB_DEFEAT, kind, 0, 1);
    }

    /// <summary>An ability landed on a foe or an ally. One cast that lands several times counts once.</summary>
    public void _Used(int ab, bool foe)
    {
        Init();
        if (ab <= 0 || ab >= lastUse.Length) return;
        int[] slots = EwAbilityTable.Slot();
        float now = Time.time;
        if (slots[ab] != EwAbilityTable.SLOT_WHEEL)
        {
            // a weapon attack from either hand, for the step that teaches them
            if (combat == null) return;
            int[] weapons = EwClassData.WeaponAttacks();
            int cls = combat.playerClass;
            if (cls < 0 || cls * 2 + 1 >= weapons.Length || (ab != weapons[cls * 2] && ab != weapons[cls * 2 + 1])) return;
            if (now - lastUse[ab] < 0.3f) return;
            lastUse[ab] = now;
            Count(EwQuestTable.OB_USE, EwQuestTable.T_WEAPONS, foe ? EwQuestTable.ON_FOE : EwQuestTable.ON_ALLY, 1);
            return;
        }
        if (now - lastUse[ab] < 0.6f) return;
        lastUse[ab] = now;
        Count(EwQuestTable.OB_USE, ab, foe ? EwQuestTable.ON_FOE : EwQuestTable.ON_ALLY, 1);
    }

    /// <summary>The player used a giver, a board or a pickup in the world.</summary>
    public void _Interact(int place)
    {
        Init();
        if (place < 0 || place >= EwQuestTable.PLACES) return;
        int kind = EwQuestTable.PlaceKind()[place];
        if (kind == EwQuestTable.PK_CRATE)
        {
            if (Time.time < pickupBack[place]) return;
            if (!Count(EwQuestTable.OB_COLLECT, kind, 0, 1))
            {
                if (combat != null) combat._Say("Nothing needs this now");
                return;
            }
            pickupBack[place] = Time.time + 60f;
            if (placeObjects != null && place < placeObjects.Length && placeObjects[place] != null) placeObjects[place].SetActive(false);
            return;
        }
        // talking to a giver: first the steps that ask for it, then the next quest it offers
        if (Count(EwQuestTable.OB_INTERACT, place, 0, 1)) return;
        int[] giver = EwQuestTable.Giver();
        for (int q = 0; q < EwQuestTable.COUNT; q++)
        {
            if (giver[q] != place || Done(q) || RowOf(q) >= 0 || !Fits(q)) continue;
            if (Take(q))
            {
                if (tablet != null) tablet._OpenPage(EwTablet.PageQuests);
                return;
            }
        }
        if (combat != null) combat._Say(EwQuestTable.PlaceName()[place] + " has nothing more for you");
    }

    private void Update()
    {
        if (!started || combat == null || !Utilities.IsValid(me)) return;
        float now = Time.time;
        if (saveAt >= 0f && now >= saveAt)
        {
            saveAt = -1f;
            PlayerData.SetBytes(SlotKey(Key), block);
        }
        // pickups come back for this player a minute after they took one
        for (int p = 0; p < pickupBack.Length; p++)
        {
            if (pickupBack[p] > 0f && now >= pickupBack[p])
            {
                pickupBack[p] = 0f;
                if (placeObjects != null && p < placeObjects.Length && placeObjects[p] != null) placeObjects[p].SetActive(true);
            }
        }
        if (now >= checkAt)
        {
            float dt = now - checkAt + 0.25f;
            if (dt > 1f) dt = 0.25f;
            checkAt = now + 0.25f;
            Places(dt);
            Clocks(now);
        }
        if (now >= trackAt)
        {
            trackAt = now + 0.5f;
            Track();
        }
    }

    /// <summary>Four times a second: reach, defend, survive, discoveries and the offer of a challenge.</summary>
    private void Places(float dt)
    {
        Vector3 at = me.GetPosition();
        float[] px = EwQuestTable.PlaceX();
        float[] pz = EwQuestTable.PlaceZ();
        float[] pr = EwQuestTable.PlaceRadius();
        bool[] discovery = EwQuestTable.PlaceDiscovery();
        int inside = -1;
        bool fighting = combat._InFight();
        bool changed = false;
        for (int p = 0; p < EwQuestTable.PLACES; p++)
        {
            float dx = at.x - px[p];
            float dz = at.z - pz[p];
            if (dx * dx + dz * dz > pr[p] * pr[p]) continue;
            if (inside < 0 && EwQuestTable.PlaceKind()[p] == EwQuestTable.PK_PLACE) inside = p;
            if (discovery[p] && !Found(p))
            {
                block[FoundAt + p / 8] = (byte)(block[FoundAt + p / 8] | (1 << (p % 8)));
                combat._Say("Discovered: " + EwQuestTable.PlaceName()[p]);
                // a discovery is worth 2 minutes of the level's target time (section 11)
                if (levels != null) levels._Quest(Mathf.RoundToInt(EwTuning.XP_DISCOVERY));
                changed = true;
            }
            if (Count(EwQuestTable.OB_REACH, p, 0, 1)) changed = true;
            if (fighting)
            {
                // defend and survive count seconds, kept as tenths of a second in the counter
                int tenths = Mathf.Max(1, Mathf.RoundToInt(dt * 10f));
                if (CountTenths(EwQuestTable.OB_DEFEND, p, tenths)) changed = true;
                if (combat._Health() > 0f && CountTenths(EwQuestTable.OB_SURVIVE, p, tenths)) changed = true;
            }
        }
        // a challenge is offered on entering its place
        if (inside != wasInside)
        {
            wasInside = inside;
            if (inside >= 0)
            {
                int[] off = EwQuestTable.Offered();
                for (int q = 0; q < EwQuestTable.COUNT; q++)
                {
                    if (off[q] != inside || RowOf(q) >= 0 || offered == q) continue;
                    offered = q;
                    combat._Say("Challenge offered: " + EwQuestTable.Name()[q] + ". Open Quests (L) to accept");
                    changed = true;
                    break;
                }
            }
        }
        if (changed) Changed();
    }

    private bool CountTenths(int objective, int place, int tenths)
    {
        bool any = false;
        int[] obj = EwQuestTable.Objective();
        int[] tgt = EwQuestTable.Target();
        int[] first = EwQuestTable.First();
        for (int r = 0; r < 10; r++)
        {
            int q = QuestAt(r);
            if (q < 0) continue;
            int s = first[q] + StepAt(r);
            if (obj[s] != objective || tgt[s] != place) continue;
            SetCounter(r, CounterAt(r) + tenths);
            any = true;
            if (CounterAt(r) >= EwQuestTable.Count()[s] * 10) Advance(r);
        }
        return any;
    }

    /// <summary>A challenge whose clock runs out fails, and can be offered again.</summary>
    private void Clocks(float now)
    {
        float[] limit = EwQuestTable.Seconds();
        int[] first = EwQuestTable.First();
        for (int r = 0; r < 10; r++)
        {
            int q = QuestAt(r);
            if (q < 0) continue;
            float l = limit[first[q] + StepAt(r)];
            if (l <= 0f || now - startedAt[r] <= l) continue;
            EwBytes.Clear(block, r * ActiveBytes, ActiveBytes);
            if (picked == r) picked = -1;
            wasInside = -1;
            combat._Say("Challenge failed: " + EwQuestTable.Name()[q] + ". Walk in again to try once more");
            Changed();
        }
    }

    // =====================================================================================
    // words
    // =====================================================================================

    /// <summary>A step's objective as the tracker and the page say it, with its count.</summary>
    private string ObjectiveWords(int s, int counter)
    {
        int target = EwQuestTable.Target()[s];
        int n = EwQuestTable.Count()[s];
        int obj = EwQuestTable.Objective()[s];
        if (obj == EwQuestTable.OB_DEFEAT)
        {
            string who = target < 0 ? "enemies" : EwEnemyTable.Name()[target];
            return "Defeat " + who + "  " + Mathf.Min(counter, n).ToString() + " / " + n.ToString();
        }
        if (obj == EwQuestTable.OB_USE)
        {
            if (target == EwQuestTable.T_INTERRUPT) return "Interrupt a cast  " + Mathf.Min(counter, n).ToString() + " / " + n.ToString();
            string what = target == EwQuestTable.T_WEAPONS ? "weapon attacks" : (target < 0 ? "abilities" : EwAbilityTable.Name()[target]);
            string on = EwQuestTable.On()[s] == EwQuestTable.ON_ALLY ? "allies" : "foes";
            return "Land " + what + " on " + on + "  " + Mathf.Min(counter, n).ToString() + " / " + n.ToString();
        }
        if (obj == EwQuestTable.OB_COLLECT) return "Collect supply crates  " + Mathf.Min(counter, n).ToString() + " / " + n.ToString();
        if (obj == EwQuestTable.OB_INTERACT) return "Speak to " + EwQuestTable.PlaceName()[target];
        if (obj == EwQuestTable.OB_REACH) return "Reach " + EwQuestTable.PlaceName()[target];
        if (obj == EwQuestTable.OB_SURVIVE && target == EwQuestTable.T_TELEGRAPH) return "Step out of a telegraph  " + Mathf.Min(counter, n).ToString() + " / " + n.ToString();
        string held = (Mathf.Min(counter, n * 10) / 10).ToString() + " / " + n.ToString() + " s";
        if (obj == EwQuestTable.OB_DEFEND) return "Hold " + EwQuestTable.PlaceName()[target] + " in a fight  " + held;
        return "Survive in " + EwQuestTable.PlaceName()[target] + "  " + held;
    }

    private string TypeName(int q)
    {
        int t = EwQuestTable.Type()[q];
        return t == EwQuestTable.STORY ? "STORY" : (t == EwQuestTable.TASK ? "TASK" : "CHALLENGE");
    }

    private void Track()
    {
        if (hudTracker == null && wristTracker == null) return;
        string s = "";
        int shown = 0;
        int[] first = EwQuestTable.First();
        for (int r = 0; r < 10 && shown < 3; r++)
        {
            int q = QuestAt(r);
            if (q < 0 || !TrackedAt(r)) continue;
            s += EwQuestTable.Name()[q].ToUpper() + "\n  " + ObjectiveWords(first[q] + StepAt(r), CounterAt(r));
            float limit = EwQuestTable.Seconds()[first[q] + StepAt(r)];
            if (limit > 0f) s += "  " + Mathf.Max(0, Mathf.CeilToInt(limit - (Time.time - startedAt[r]))).ToString() + " s left";
            s += "\n";
            shown++;
        }
        if (offered >= 0) s += "OFFERED: " + EwQuestTable.Name()[offered].ToUpper() + "\n";
        if (s.Length == 0) s = "No tracked quests";
        if (hudTracker != null) hudTracker.text = s;
        if (wristTracker != null) wristTracker.text = s;
    }

    // =====================================================================================
    // the page
    // =====================================================================================

    public void _Opened()
    {
        Init();
        if (picked < 0 && offered >= 0) picked = 10;
        if (picked < 0)
        {
            for (int r = 0; r < 10; r++)
            {
                if (QuestAt(r) < 0) continue;
                picked = r;
                break;
            }
        }
        textPage = 0;
        Show();
    }

    public void _Show()
    {
        Show();
    }

    public void _Hover(int kind, int value)
    {
    }

    public void _Click(int kind, int value)
    {
        Init();
        if (kind == EwTablet.KindQuest)
        {
            if (value >= 0 && value < rowValue.Length) value = rowValue[value];
            if (value == 10 && offered >= 0) picked = 10;
            else if (value >= 0 && value < 10 && QuestAt(value) >= 0) picked = value;
            textPage = 0;
            Show();
            return;
        }
        if (kind != EwTablet.KindQuestButton) return;
        if (picked == 10)
        {
            if (value == ButtonAccept && offered >= 0)
            {
                int q = offered;
                offered = -1;
                Take(q);
            }
            else if (value == ButtonDecline)
            {
                offered = -1;
                picked = -1;
                Changed();
            }
            else if (value == ButtonNext) textPage++;
            Show();
            return;
        }
        if (picked < 0 || QuestAt(picked) < 0) return;
        if (value == ButtonNext) textPage++;
        else if (value == ButtonSkip) textPage = 99;
        else if (value == ButtonTrack)
        {
            int f = EwBytes.GetU8(block, picked * ActiveBytes + 4);
            EwBytes.PutU8(block, picked * ActiveBytes + 4, (f & 1) != 0 ? f & 254 : f | 1);
            Changed();
        }
        else if (value == ButtonAbandon)
        {
            int q = QuestAt(picked);
            EwBytes.Clear(block, picked * ActiveBytes, ActiveBytes);
            picked = -1;
            if (combat != null) combat._Say("Abandoned " + EwQuestTable.Name()[q] + ": take it again from where it was given");
            Changed();
        }
        Show();
    }

    private void Show()
    {
        if (!started || rowFrames == null || tablet == null || !tablet._ShowingPage(EwTablet.PageQuests)) return;
        int[] first = EwQuestTable.First();
        int row = 0;
        // the offered challenge first, then the log
        for (int r = -1; r < 10 && row < rowFrames.Length; r++)
        {
            int q = r < 0 ? offered : QuestAt(r);
            if (q < 0) continue;
            int value = r < 0 ? 10 : r;
            rowValue[row] = value;
            if (rowFrames[row] != null)
            {
                rowFrames[row].gameObject.SetActive(true);
                rowFrames[row].color = value == picked ? new Color(0.957f, 0.925f, 0.863f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
            }
            if (rowNames != null && rowNames[row] != null) rowNames[row].text = EwQuestTable.Name()[q];
            if (rowTags != null && rowTags[row] != null) rowTags[row].text = TypeName(q) + (r < 0 ? "  OFFERED" : (TrackedAt(r) ? "  TRACKED" : ""));
            if (rowCounts != null && rowCounts[row] != null)
            {
                int s = first[q] + (r < 0 ? 0 : StepAt(r));
                rowCounts[row].text = r < 0 ? "" : "STEP " + (StepAt(r) + 1).ToString() + " OF " + EwQuestTable.Steps()[q].ToString() + "   " + ObjectiveWords(s, CounterAt(r));
            }
            row++;
        }
        for (int i = row; i < rowFrames.Length; i++)
        {
            rowValue[i] = -1;
            if (rowFrames[i] != null) rowFrames[i].gameObject.SetActive(false);
        }
        if (emptyText != null) emptyText.text = row == 0 ? "No active quests. Drillmaster Oro and the task board stand by the stations behind the tablet post." : "";
        ShowPicked();
        ShowBars();
    }

    private void ShowPicked()
    {
        int q = picked == 10 ? offered : (picked >= 0 ? QuestAt(picked) : -1);
        bool any = q >= 0;
        int s = any ? EwQuestTable.First()[q] + (picked == 10 ? 0 : StepAt(picked)) : 0;
        if (detailTitle != null) detailTitle.text = any ? EwQuestTable.Name()[q].ToUpper() : "";
        string[] pages = any ? EwQuestTable.Text()[s].Split(new char[] { '|' }) : new string[0];
        int pageCount = pages.Length;
        bool reading = any && textPage < pageCount;
        if (detailText != null) detailText.text = reading ? pages[textPage] : (any ? "" : "Pick a quest.");
        if (detailPage != null) detailPage.text = reading ? "PAGE " + (textPage + 1).ToString() + " OF " + pageCount.ToString() : "";
        if (detailObjective != null)
        {
            string o = "";
            if (any)
            {
                o = ObjectiveWords(s, picked == 10 ? 0 : CounterAt(picked));
                float limit = EwQuestTable.Seconds()[s];
                if (limit > 0f) o += picked == 10 ? "\nWithin " + Mathf.RoundToInt(limit).ToString() + " s of accepting" : "\n" + Mathf.Max(0, Mathf.CeilToInt(limit - (Time.time - startedAt[picked]))).ToString() + " s left";
            }
            detailObjective.text = o;
        }
        if (detailReward != null)
        {
            string w = "";
            if (any)
            {
                int giver = EwQuestTable.Giver()[q];
                int type = EwQuestTable.Type()[q];
                w = "REWARD" + RewardWords(q) + "\n";
                if (type == EwQuestTable.STORY && giver >= 0) w += "HANDED IN TO " + EwQuestTable.PlaceName()[giver].ToUpper();
                else w += "COMPLETES WHERE YOU ARE";
            }
            detailReward.text = w;
        }
        // buttons: Next, Skip, Track, Abandon for a taken quest; Next, Accept, Decline for an offer
        bool offer = picked == 10;
        bool[] on = new bool[] { reading, any && !offer && reading, any && !offer, any && !offer, offer, offer };
        string[] words = new string[] { "NEXT PAGE", "SKIP", (any && !offer && TrackedAt(picked)) ? "UNTRACK" : "TRACK", "ABANDON", "ACCEPT", "DECLINE" };
        for (int b = 0; buttonFrames != null && b < buttonFrames.Length && b < 6; b++)
        {
            if (buttonFrames[b] != null) buttonFrames[b].gameObject.SetActive(on[b]);
            if (buttonTexts != null && b < buttonTexts.Length && buttonTexts[b] != null) buttonTexts[b].text = words[b];
        }
    }

    /// <summary>The zone's bars: story, tasks, challenges, discoveries and zone events, done out of all.</summary>
    private void ShowBars()
    {
        int[] type = EwQuestTable.Type();
        int[] done = new int[5];
        int[] all = new int[5];
        for (int q = 0; q < EwQuestTable.COUNT; q++)
        {
            all[type[q]]++;
            if (Done(q)) done[type[q]]++;
        }
        bool[] discovery = EwQuestTable.PlaceDiscovery();
        for (int p = 0; p < EwQuestTable.PLACES; p++)
        {
            if (!discovery[p]) continue;
            all[3]++;
            if (Found(p)) done[3]++;
        }
        string[] names = new string[] { "STORY", "TASKS", "CHALLENGES", "DISCOVERIES", "ZONE EVENTS" };
        for (int i = 0; i < 5; i++)
        {
            float share = all[i] > 0 ? (float)done[i] / all[i] : 0f;
            if (barFills != null && i < barFills.Length && barFills[i] != null) barFills[i].fillAmount = share;
            if (barTexts != null && i < barTexts.Length && barTexts[i] != null)
                barTexts[i].text = names[i] + "  " + (i == 4 ? "NOT BUILT YET" : done[i].ToString() + " / " + all[i].ToString());
        }
    }
}
