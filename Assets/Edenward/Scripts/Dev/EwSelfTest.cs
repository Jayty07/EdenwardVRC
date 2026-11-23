// Edenward - self-test for the core code, run inside Udon.
//
// Put this on any object in a test scene. It runs one second after the scene starts
// and again whenever a player interacts with the object. Results go to the Unity
// console (or the VRChat log) and to the optional text field.
//
// The expected values come from Tools/ew_reference.py, which checks the hash
// against the published SipHash vectors. A failure here means Udon computed
// something differently from that reference.

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwSelfTest : UdonSharpBehaviour
{
    public UnityEngine.UI.Text output;
    [Tooltip("How many seals to time. Each one hashes a 1,660-byte character record.")]
    public int timingRuns = 5;

    private int passed;
    private int failed;
    private string report;

    void Start()
    {
        SendCustomEventDelayedSeconds(nameof(_Run), 1f);
    }

    public override void Interact()
    {
        _Run();
    }

    public void _Run()
    {
        passed = 0;
        failed = 0;
        report = "";

        _TestBytes();
        _TestHash();
        _TestXp();
        _TestGeometry();
        _TestSave();
        _TestNet();
        _TestItems();

        string summary = "[Edenward self-test] " + passed + " passed, " + failed + " failed";
        string timing = _TimeSeal();

        if (failed == 0) Debug.Log(summary + ". " + timing);
        else Debug.LogError(summary + ". " + timing + "\n" + report);

        if (output != null)
        {
            output.text = summary + "\n" + timing + "\n" + report;
        }
    }

    private void _Check(string name, bool ok)
    {
        if (ok)
        {
            passed = passed + 1;
        }
        else
        {
            failed = failed + 1;
            report = report + "FAILED: " + name + "\n";
        }
    }

    // ---------------------------------------------------------------------

    private void _TestBytes()
    {
        byte[] b = new byte[16];

        EwBytes.PutU8(b, 0, 0xA5);
        _Check("bytes u8", EwBytes.GetU8(b, 0) == 0xA5);

        EwBytes.PutU16(b, 1, 0xBEEF);
        _Check("bytes u16", EwBytes.GetU16(b, 1) == 0xBEEF);

        EwBytes.PutU24(b, 3, 0xABCDEF);
        _Check("bytes u24", EwBytes.GetU24(b, 3) == 0xABCDEF);

        EwBytes.PutI32(b, 6, -123456789);
        _Check("bytes i32", EwBytes.GetI32(b, 6) == -123456789);

        EwBytes.PutU32(b, 10, 0xDEADBEEFu);
        _Check("bytes u32", EwBytes.GetU32(b, 10) == 0xDEADBEEFu);

        _Check("bytes layout", EwBytes.ToHex(b, 0, 14) == "a5efbeefcdabeb32a4f8efbeadde");

        byte[] bits = new byte[4];
        EwBytes.SetBit(bits, 0, 9, true);
        _Check("bit set", EwBytes.GetBit(bits, 0, 9) && !EwBytes.GetBit(bits, 0, 8) && !EwBytes.GetBit(bits, 0, 10));
        EwBytes.SetBit(bits, 0, 9, false);
        _Check("bit clear", !EwBytes.GetBit(bits, 0, 9) && EwBytes.GetU8(bits, 1) == 0);

        EwBytes.SetBits(bits, 0, 15, 3, 5);
        _Check("bits across a byte edge", EwBytes.GetBits(bits, 0, 15, 3) == 5 && EwBytes.GetBits(bits, 0, 12, 3) == 0 && EwBytes.GetBits(bits, 0, 18, 3) == 0);
    }

    // ---------------------------------------------------------------------

    private string _HashOf(int length)
    {
        byte[] message = new byte[length];
        for (int i = 0; i < length; i++)
        {
            message[i] = (byte)(i & 0xFF);
        }
        byte[] tag = new byte[16];
        // the key of the published vectors: bytes 00 to 0f
        EwSipHash.Hash128(message, 0, length, 0x0706050403020100UL, 0x0f0e0d0c0b0a0908UL, tag, 0);
        return EwBytes.ToHex(tag, 0, 16);
    }

    private void _TestHash()
    {
        _Check("hash, empty message", _HashOf(0) == "a3817f04ba25a8e66df67214c7550293");
        _Check("hash, 1 byte", _HashOf(1) == "da87c1d86b99af44347659119b22fc45");
        _Check("hash, 7 bytes", _HashOf(7) == "a1f1ebbed8dbc153c0b84aa61ff08239");
        _Check("hash, 8 bytes", _HashOf(8) == "3b62a9ba6258f5610f83e264f31497b4");
        _Check("hash, 15 bytes", _HashOf(15) == "5493e99933b0a8117e08ec0f97cfc3d9");
        _Check("hash, 16 bytes", _HashOf(16) == "6ee2a4ca67b054bbfd3315bf85230577");
        _Check("hash, 63 bytes", _HashOf(63) == "5150d1772f50834a503e069a973fbd7c");
        _Check("hash, 64 bytes", _HashOf(64) == "1eaf077dc0d4cd3f8cad4d383658a74b");
        _Check("hash, 1644 bytes", _HashOf(1644) == "b19f40d34bd654cbf886d1bbd49f324e");

        // the same 1644 bytes in pieces, the way EwSaveStore spreads the work over frames
        int length = 1644;
        byte[] message = new byte[length];
        for (int i = 0; i < length; i++)
        {
            message[i] = (byte)(i & 0xFF);
        }
        ulong[] st = EwSipHash.Begin(0x0706050403020100UL, 0x0f0e0d0c0b0a0908UL);
        int pos = 0;
        while (length - pos >= 8)
        {
            int blocks = (length - pos) / 8;
            if (blocks > 48) blocks = 48;
            EwSipHash.Blocks(st, message, pos, blocks);
            pos = pos + blocks * 8;
        }
        byte[] tag = new byte[16];
        EwSipHash.Finish(st, message, pos, length - pos, length, tag, 0);
        _Check("hash, in pieces", EwBytes.ToHex(tag, 0, 16) == "b19f40d34bd654cbf886d1bbd49f324e");
    }

    // ---------------------------------------------------------------------

    private void _TestXp()
    {
        _Check("xp level 1", EwXp.XpForLevel(1) == 500);
        _Check("xp level 2", EwXp.XpForLevel(2) == 900);
        _Check("xp level 9", EwXp.XpForLevel(9) == 6500);
        _Check("xp level 10", EwXp.XpForLevel(10) == 8400);
        _Check("xp level 19", EwXp.XpForLevel(19) == 13800);
        _Check("xp level 20", EwXp.XpForLevel(20) == 18720);
        _Check("xp level 29", EwXp.XpForLevel(29) == 25740);
        _Check("xp at the cap", EwXp.XpForLevel(30) == 0);

        int minutes = 0;
        int total = 0;
        for (int level = 1; level < 30; level++)
        {
            minutes = minutes + EwXp.MinutesForLevel(level);
            total = total + EwXp.XpForLevel(level);
            if (level == 9) _Check("4.5 hours to level 10", minutes == 270 && total == 27300);
            if (level == 19) _Check("14.5 hours to level 20", minutes == 870 && total == 138300);
        }
        _Check("27.5 hours to level 30", minutes == 1650 && total == 360600);

        _Check("story step at level 1", EwXp.XpForSource(EwXp.SRC_STORY_STEP, 1) == 250);
        _Check("standard enemy at level 1", EwXp.XpForSource(EwXp.SRC_STANDARD_ENEMY, 1) == 5);
        _Check("expedition at level 7", EwXp.XpForSource(EwXp.SRC_EXPEDITION, 7) == 1320);

        int lv = 1;
        int xp = 0;
        int gained = EwXp.AddXp(ref lv, ref xp, 1500, 10);
        _Check("level up twice", gained == 2 && lv == 3 && xp == 100);

        lv = 9;
        xp = 6000;
        gained = EwXp.AddXp(ref lv, ref xp, 99999, 10);
        _Check("stop at the release cap", gained == 1 && lv == 10 && xp == 0);

        _Check("rested after 8 hours", EwXp.RestedAfterAway(0, 480) == 50);
        _Check("rested cap", EwXp.RestedAfterAway(1400, 100000) == 1500);

        int pool = 100;                                  // 10% of level 1 = 50 experience
        int withBonus = EwXp.ApplyRested(30, 1, ref pool);
        _Check("rested doubles a kill", withBonus == 60 && pool == 40);
        withBonus = EwXp.ApplyRested(30, 1, ref pool);   // only 20 experience left in the pool
        _Check("rested runs out", withBonus == 50 && pool == 0);
    }

    // ---------------------------------------------------------------------

    private void _TestGeometry()
    {
        Vector3 o = Vector3.zero;

        _Check("circle edge", EwGeo.InCircle(new Vector3(3f, 0f, 4f), o, 5f));
        _Check("circle outside", !EwGeo.InCircle(new Vector3(3f, 0f, 4.1f), o, 5f));
        _Check("circle ignores height", EwGeo.InCircle(new Vector3(1f, 30f, 1f), o, 5f));

        _Check("ring hole", !EwGeo.InRing(new Vector3(0f, 0f, 2.9f), o, 3f, 6f));
        _Check("ring band", EwGeo.InRing(new Vector3(0f, 0f, 4f), o, 3f, 6f));
        _Check("ring outside", !EwGeo.InRing(new Vector3(0f, 0f, 6.1f), o, 3f, 6f));

        _Check("cone centre", EwGeo.InCone(new Vector3(0f, 0f, 5f), o, 0f, 10f, 90f));
        _Check("cone inside edge", EwGeo.InCone(new Vector3(4f, 0f, 5f), o, 0f, 10f, 90f));
        _Check("cone outside edge", !EwGeo.InCone(new Vector3(6f, 0f, 5f), o, 0f, 10f, 90f));
        _Check("cone behind", !EwGeo.InCone(new Vector3(0f, 0f, -1f), o, 0f, 10f, 90f));
        _Check("cone turned inside", EwGeo.InCone(new Vector3(5f, 0f, 1f), o, 90f, 10f, 60f));
        _Check("cone turned outside", !EwGeo.InCone(new Vector3(5f, 0f, 4f), o, 90f, 10f, 60f));
        _Check("cone too far", !EwGeo.InCone(new Vector3(0f, 0f, 10.5f), o, 0f, 10f, 90f));

        _Check("rect inside", EwGeo.InRect(new Vector3(0.9f, 0f, 4f), o, 0f, 8f, 2f));
        _Check("rect beside", !EwGeo.InRect(new Vector3(1.1f, 0f, 4f), o, 0f, 8f, 2f));
        _Check("rect behind", !EwGeo.InRect(new Vector3(0f, 0f, -0.1f), o, 0f, 8f, 2f));
        _Check("rect turned inside", EwGeo.InRect(new Vector3(4f, 0f, 0.9f), o, 90f, 8f, 2f));
        _Check("rect turned beside", !EwGeo.InRect(new Vector3(4f, 0f, 1.2f), o, 90f, 8f, 2f));
        _Check("rect diagonal inside", EwGeo.InRect(new Vector3(3f, 0f, 3f), o, 45f, 8f, 2f));
        _Check("rect diagonal past the end", !EwGeo.InRect(new Vector3(6f, 0f, 6f), o, 45f, 8f, 2f));

        _Check("shape id with padding", EwGeo.Contains(EwGeo.SHAPE_CIRCLE, new Vector3(0f, 0f, 5.2f), o, 0f, 5f, 0f, 0.3f));
        _Check("fill half way", Mathf.Abs(EwGeo.Fill(11f, 10f, 2f) - 0.5f) < 0.001f);
    }

    // ---------------------------------------------------------------------

    private void _TestSave()
    {
        _Check("character record size", EwSave.C_SEAL + EwSave.SEAL_SIZE == EwSave.CHAR_SIZE);
        _Check("account record size", EwSave.A_SEAL + EwSave.SEAL_SIZE == EwSave.ACCT_SIZE);

        byte[] c = EwSave.NewRecord(EwSave.KIND_CHARACTER);
        _Check("new character structure", EwSave.CheckStructure(c, EwSave.KIND_CHARACTER) == EwSave.ST_OK);
        _Check("wrong kind refused", EwSave.CheckStructure(c, EwSave.KIND_ACCOUNT) != EwSave.ST_OK);

        EwSave.SetCharInUse(c, true);
        EwSave.SetOrigin(c, EwSave.ORIGIN_FORGEBORN);
        EwSave.SetFaction(c, EwSave.FactionOfOrigin(EwSave.ORIGIN_FORGEBORN));
        EwSave.SetActiveClass(c, EwSave.CLASS_VANGUARD);
        EwSave.SetClassLevel(c, EwSave.CLASS_VANGUARD, 7);
        EwSave.SetClassXp(c, EwSave.CLASS_VANGUARD, 1234);
        EwSave.SetActionSlot(c, EwSave.CLASS_VANGUARD, 7, 16);
        EwSave.SetAbilityTier(c, EwSave.CLASS_VANGUARD, 5, 4);
        EwSave.SetAbilityTier(c, EwSave.CLASS_VANGUARD, 15, 2);
        EwSave.SetGridPoints(c, EwSave.CLASS_VANGUARD, 2, 4);
        EwSave.SetRestedPool(c, 750);

        bool readBack = EwSave.CharInUse(c)
            && EwSave.Faction(c) == EwSave.FACTION_ASHCLOAK
            && EwSave.Origin(c) == EwSave.ORIGIN_FORGEBORN
            && EwSave.ActiveClass(c) == EwSave.CLASS_VANGUARD
            && EwSave.ClassLevel(c, EwSave.CLASS_VANGUARD) == 7
            && EwSave.ClassXp(c, EwSave.CLASS_VANGUARD) == 1234
            && EwSave.ActionSlot(c, EwSave.CLASS_VANGUARD, 7) == 16
            && EwSave.AbilityTier(c, EwSave.CLASS_VANGUARD, 5) == 4
            && EwSave.AbilityTier(c, EwSave.CLASS_VANGUARD, 4) == 0
            && EwSave.AbilityTier(c, EwSave.CLASS_VANGUARD, 15) == 2
            && EwSave.GridPoints(c, EwSave.CLASS_VANGUARD, 2) == 4
            && EwSave.RestedPool(c) == 750
            && EwSave.ClassLevel(c, EwSave.CLASS_GUNSLINGER) == 0;
        _Check("character fields read back", readBack);
        _Check("character is plausible", EwSave.CharPlausible(c));

        EwSave.Stamp(c, 1u, 1794800000u);
        EwSave.SealNow(c);
        _Check("seal matches", EwSave.SealMatchesNow(c));

        int probe = EwSave.C_CLASSES + EwSave.CLASS_SIZE;   // the Vanguard's level byte
        EwBytes.PutU8(c, probe, 30);
        _Check("an edit breaks the seal", !EwSave.SealMatchesNow(c));
        EwBytes.PutU8(c, probe, 7);
        _Check("undoing the edit restores it", EwSave.SealMatchesNow(c));

        EwSave.SetClassLevel(c, EwSave.CLASS_VANGUARD, 31);
        _Check("level past the cap is implausible", !EwSave.CharPlausible(c));
        EwSave.SetClassLevel(c, EwSave.CLASS_VANGUARD, 3);
        _Check("more tier points than levels is implausible", !EwSave.CharPlausible(c));

        byte[] a = EwSave.NewRecord(EwSave.KIND_ACCOUNT);
        EwSave.SetTutorialPlayed(a, true);
        EwSave.SealNow(a);
        _Check("account record", a.Length == 1024 && EwSave.TutorialPlayed(a) && EwSave.SealMatchesNow(a));
    }

    // ---------------------------------------------------------------------

    /// <summary>How enemy state is packed for the network, and the shapes of an enemy's cast (EwNet).</summary>
    private void _TestNet()
    {
        int a = EwNet.PackA(1, 2, 4, 5, 7, 123.4f);
        _Check("net A packs", a == 736332433);
        _Check("net A unpacks", EwNet.State(a) == 1 && EwNet.Pips(a) == 2 && EwNet.Cast(a) == 4 && EwNet.Group(a) == 5 && EwNet.Enrage(a) == 7);
        _Check("net A yaw", Mathf.Abs(EwNet.Yaw(a) - 123.4f) < 0.05f);
        _Check("net A largest", EwNet.PackA(3, 3, 15, 63, 15, 359.9f) == 2147483643);
        int h = EwNet.PackHealth(0.5f, 7);
        _Check("net health packs", h == 557056);
        _Check("net health unpacks", Mathf.Abs(EwNet.Health(h) - 0.5f) < 0.0001f && EwNet.Target(h) == 7);
        _Check("net health, no target", EwNet.PackHealth(1f, -1) == 65535 && EwNet.Target(65535) == -1);
        int p = EwNet.PackPoint(12.34f, -56.78f);
        _Check("net point packs", p == -186056087);
        _Check("net point unpacks", Mathf.Abs(EwNet.PointX(p) - 12.34f) < 0.011f && Mathf.Abs(EwNet.PointZ(p) + 56.78f) < 0.011f);
        int q = EwNet.PackPoint(-150f, 31.98f);
        _Check("net point, negative x", q == 104850100 && Mathf.Abs(EwNet.PointX(q) + 150f) < 0.011f && Mathf.Abs(EwNet.PointZ(q) - 31.98f) < 0.011f);
        Vector3 lane = EwNet.ShapeOrigin(EwGeo.SHAPE_RECT, 5, 6f, EwEnemyTable.FLAG_CENTRED | EwEnemyTable.FLAG_OFFSET, 30f, 3, Vector3.zero, 90f);
        _Check("net lane of the second pass", Mathf.Abs(lane.x + 15f) < 0.001f && Mathf.Abs(lane.z + 9f) < 0.001f);
        Vector3 first = EwNet.ShapeOrigin(EwGeo.SHAPE_CIRCLE, 3, 5f, 0, 3f, 0, new Vector3(10f, 0f, -20f), 45f);
        Vector3 third = EwNet.ShapeOrigin(EwGeo.SHAPE_CIRCLE, 3, 5f, 0, 3f, 2, new Vector3(10f, 0f, -20f), 45f);
        _Check("net circles", first.x == 10f && first.z == -20f && Mathf.Abs((third - first).magnitude - 5f) < 0.001f);
        _Check("net cast length", Mathf.Abs(EwNet.CastLength(3f, 3, 0.6f, 0) - 4.2f) < 0.0001f
            && Mathf.Abs(EwNet.CastLength(1.6f, 1, 0f, EwEnemyTable.FLAG_CHARGE) - 1.6f - EwTuning.ENEMY_CHARGE_SECONDS) < 0.0001f);
        _Check("net group health", Mathf.Abs(EwNet.GroupHealth(1000f, 3) - 1000f * (1f + 2f * EwTuning.BOSS_HEALTH_PER_PLAYER)) < 0.01f);
        Vector3 swept = EwNet.ShapeOrigin(EwGeo.SHAPE_RECT, 6, 6f, EwEnemyTable.FLAG_CENTRED, 40f, 0, Vector3.zero, 0f);
        Vector3 back = EwNet.ShapeOrigin(EwGeo.SHAPE_RECT, 6, 6f, EwEnemyTable.FLAG_CENTRED | EwEnemyTable.FLAG_REVERSE, 40f, 5, Vector3.zero, 0f);
        _Check("net lanes reversed", Mathf.Abs(swept.x + 15f) < 0.001f && Mathf.Abs(back.x + 15f) < 0.001f && Mathf.Abs(swept.z + 20f) < 0.001f);
        _Check("net mark", EwNet.Mark(EwNet.PointX(EwNet.PackPoint(EwNet.MarkX(1), 0f))) == 1 && EwNet.Mark(EwNet.PointX(EwNet.PackPoint(EwNet.MarkX(31999), 0f))) == 31999 && EwNet.Mark(EwNet.MarkX(40000)) == 32000);
        _Check("net group pips", EwNet.GroupPips(2, 1) == 0 && EwNet.GroupPips(2, 2) == 1 && EwNet.GroupPips(2, 3) == 2 && EwNet.GroupPips(2, 5) == 2 && EwNet.GroupPips(3, 0) == 0 && EwNet.GroupPips(0, 4) == 0);
        _Check("geo lane box", EwGeo.BoxSide(EwGeo.SHAPE_RECT, 30f, 3f) == 1.5f && EwGeo.BoxLength(EwGeo.SHAPE_RECT, 30f, 3f) == 15f && EwGeo.BoxSide(EwGeo.SHAPE_CIRCLE, 3f, 0f) == 3f && EwGeo.BoxLength(EwGeo.SHAPE_RING, 5f, 16f) == 16f);
        _Check("net phase", EwNet.Phase(1f, 2) == 1 && EwNet.Phase(0.51f, 2) == 1 && EwNet.Phase(0.49f, 2) == 2 && EwNet.Phase(0f, 2) == 2 && EwNet.Phase(0.2f, 1) == 1);
    }

    // ---------------------------------------------------------------------

    // Items and loot. The expected numbers come from Tools/ew_reference.py, which mirrors EwItem and EwLoot.
    private void _TestItems()
    {
        _Check("item budget", EwItem.Budget(0, 6, EwItem.RARE) == 15 && EwItem.Budget(EwItemTable.KIND_CORE, 6, EwItem.RARE) == 15
            && EwItem.Budget(EwItemTable.KIND_PLATING, 6, EwItem.RARE) == 11 && EwItem.Budget(EwItemTable.KIND_MODULE, 6, EwItem.RARE) == 8
            && EwItem.Budget(EwItemTable.KIND_ENERGY, 6, EwItem.RARE) == 0 && EwItem.Budget(0, 6, EwItem.COMMON) == 0);
        _Check("item roll", EwItem.Take(EwItem.Seed(1, 10, 2, 7), 1000) == 573);
        // the design document's example: a level 10 Rare pistol deals 33, and 25 points buy 12 Power and 13 secondary points
        float[] pistol = EwItem.Stats(1, 10, EwItem.RARE, 7);
        _Check("item pistol", Mathf.Abs(pistol[EwItem.ST_WEAPON] - 33f) < 0.001f && pistol[EwItem.ST_POWER] == 12f && pistol[EwItem.ST_PRECISION] == 9f && pistol[EwItem.ST_GUARD] == 4f
            && pistol[EwItem.ST_TEMPO] == 0f && pistol[EwItem.ST_FLOW] == 0f);
        float[] core = EwItem.Stats(EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.INITIATIVE), 6, EwItem.RARE, 2001);
        _Check("item core, primary style", Mathf.Abs(core[EwItem.ST_HEALTH] - 242f) < 0.001f && core[EwItem.ST_POWER] == 9f && core[EwItem.ST_PRECISION] == 3f && core[EwItem.ST_GUARD] == 3f);
        float[] plating = EwItem.Stats(EwItem.Id(EwItemTable.KIND_PLATING, EwItemTable.STONEBRAKE), 6, EwItem.RARE, 2002);
        _Check("item plating", Mathf.Abs(plating[EwItem.ST_HEALTH] - 75f) < 0.001f && Mathf.Abs(plating[EwItem.ST_ARMOR] - 24.2f) < 0.001f && plating[EwItem.ST_GUARD] == 4f && plating[EwItem.ST_FLOW] == 2f);
        float[] module = EwItem.Stats(EwItem.Id(EwItemTable.KIND_MODULE, EwItemTable.MAGPIE), 6, EwItem.EPIC, 3007);
        _Check("item module, single style", module[EwItem.ST_TEMPO] == 10f && module[EwItem.ST_PRECISION] + module[EwItem.ST_GUARD] + module[EwItem.ST_FLOW] + module[EwItem.ST_POWER] == 0f);
        float[] crafted = EwItem.Stats(EwItem.Id(EwItemTable.KIND_FOCUS, EwItemTable.FREEHAND), 12, EwItem.RARE, EwItem.CraftedRoll(3, 2, 0, 0));
        _Check("item crafted", crafted[EwItem.ST_FLOW] == 8f && crafted[EwItem.ST_GUARD] == 7f && crafted[EwItem.ST_POWER] == 15f);
        _Check("item shield", Mathf.Abs(EwItem.Stats(EwItem.Id(EwItemTable.KIND_ENERGY, EwItemTable.TIDEWRIGHT), 10, EwItem.RARE, 1)[EwItem.ST_SHIELD] - 198f) < 0.001f
            && EwItem.Segments(EwItem.Id(EwItemTable.KIND_SEGMENTED, 0), EwItem.EPIC) == 5 && EwItem.Segments(EwItem.Id(EwItemTable.KIND_SEGMENTED, 0), EwItem.FINE) == 3
            && EwItem.Segments(EwItem.Id(EwItemTable.KIND_ENERGY, 0), EwItem.EPIC) == 0);
        _Check("item augments", EwItem.Augments(EwItem.Id(EwItemTable.KIND_ENERGY, EwItemTable.TIDEWRIGHT), 6, EwItem.RARE, 2003) == 83
            && EwItem.Augments(EwItem.Id(EwItemTable.KIND_SEGMENTED, EwItemTable.STONEBRAKE), 6, EwItem.RARE, 3004) == 82
            && EwItem.Augments(EwItem.Id(EwItemTable.KIND_ENERGY, EwItemTable.MAGPIE), 6, EwItem.FINE, 3005) == 245
            && EwItem.HasAugment(83, EwItemTable.AUG_QUICK_START) && EwItem.HasAugment(83, EwItemTable.AUG_PATCHWORK) && !EwItem.HasAugment(245, EwItemTable.AUG_POISE));
        _Check("item names", EwItem.Name(1, 10, EwItem.RARE, 7) == "Keen Parlour Pair" && EwItem.Name(115, 6, EwItem.RARE, 2002) == "Buttressed Bulkhead"
            && EwItem.Name(1, 6, EwItem.COMMON, 5) == "Parlour Pair" && EwItem.Name(0, 6, 2, 1) == "");
        _Check("item ids", EwItem.Id(EwItemTable.KIND_MODULE, EwItemTable.MAGPIE) == 134 && EwItem.Kind(134) == EwItemTable.KIND_MODULE && EwItem.Maker(134) == EwItemTable.MAGPIE
            && EwItem.TrayOfKind(EwItem.Kind(134)) == EwItem.TRAY_MODULE && EwItem.TrayOfSlot(EwItem.SLOT_MODULE_B) == EwItem.TRAY_MODULE && !EwItem.Valid(0)
            && !EwItem.Valid(EwItem.Id(0, EwItemTable.MAKERS)) && !EwItem.Valid(EwItem.Id(EwItemTable.KINDS, 0)) && EwItem.Valid(EwItem.Id(EwItemTable.KINDS - 1, EwItemTable.MAKERS - 1)));
        // the Deep Lattice's own set: Epic, and built the Initiative's way
        float[] deep = EwItem.Stats(EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.DEEP), 30, EwItem.EPIC, 5);
        _Check("item raid set", Mathf.Abs(deep[EwItem.ST_HEALTH] - 962.5f) < 0.01f && deep[EwItem.ST_POWER] == 55f && deep[EwItem.ST_TEMPO] == 19f && deep[EwItem.ST_FLOW] == 19f
            && EwItem.Name(EwItem.Id(EwItemTable.KIND_CORE, EwItemTable.DEEP), 30, EwItem.EPIC, 5) == "Timed Master Copy");

        int[] boss = EwLoot.Roll(123456789, 3, 1, 0, EwItemTable.LOOT_BOSS, 7, 0, -1);
        _Check("loot boss", boss[0] == 97 && boss[1] == 7 && boss[2] == EwItem.FINE && boss[3] == 25723);
        int[] raidOne = EwLoot.Roll(123456789, 10, 5, 0, EwItemTable.LOOT_RAID, 8, 4, -1);
        int[] raidTwo = EwLoot.Roll(123456789, 10, 5, 1, EwItemTable.LOOT_RAID, 8, 4, -1);
        _Check("loot raid, two rolls", raidOne[0] == 18 && raidOne[2] == EwItem.EPIC && raidOne[3] == 8110 && raidTwo[0] == 164 && raidTwo[2] == EwItem.RARE && raidTwo[3] == 6957);
        _Check("loot nothing", EwLoot.Roll(42, 0, 1, 0, EwItemTable.LOOT_STANDARD, 6, 0, -1)[0] == 0);
        int[] setOne = EwLoot.Roll(123456789, 10, 5, 0, EwItemTable.LOOT_RAID, 8, 4, EwItemTable.DEEP);
        _Check("loot raid set", setOne[0] == 24 && setOne[2] == EwItem.EPIC && EwItem.Maker(setOne[0]) == EwItemTable.DEEP
            && EwItem.Maker(EwLoot.Roll(123456789, 10, 5, 1, EwItemTable.LOOT_RAID, 8, 4, EwItemTable.DEEP)[0]) != EwItemTable.DEEP);
        _Check("loot shards", EwLoot.Shards(123456789, 10, 5, EwItemTable.LOOT_RAID, 8) == 835);
        _Check("loot rank", EwLoot.Rank(EwEnemyTable.RANK_BOSS, 20) == EwItemTable.LOOT_RAID && EwLoot.Rank(EwEnemyTable.RANK_BOSS, 1) == EwItemTable.LOOT_BOSS && EwLoot.Rank(EwEnemyTable.RANK_ELITE, 1) == EwItemTable.LOOT_ELITE);

        // the inventory block: an item survives its seven bytes, and what could not exist is cleared
        byte[] block = new byte[EwSave.INVENTORY_SIZE];
        int at = EwSave.TrayAt(EwItem.TRAY_PLATING, 8);
        EwSave.PutItem(block, at, 115, 30, EwItem.EPIC, true, 65535);
        _Check("item saved", EwSave.ItemId(block, at) == 115 && EwSave.ItemLevel(block, at) == 30 && EwSave.ItemRarity(block, at) == EwItem.EPIC && EwSave.ItemBound(block, at) && EwSave.ItemRoll(block, at) == 65535
            && at == 42 + (2 * 9 + 8) * 7 && EwSave.BoxAt(9) + EwSave.ITEM_SIZE == EwSave.IV_SHARDS && EwSave.IV_POUCH + 64 == EwSave.INVENTORY_SIZE);
        EwSave.PutItem(block, EwSave.WornAt(EwItem.SLOT_CORE), 115, 6, EwItem.RARE, true, 1);          // Plating in the Core slot
        EwSave.PutItem(block, EwSave.TrayAt(EwItem.TRAY_MODULE, 0), 134, 6, EwItem.COMMON, true, 1);    // a Common Module
        EwSave.PutItem(block, EwSave.BoxAt(0), 9999, 6, EwItem.RARE, true, 1);                         // an id that does not exist
        EwSave.SwapItems(block, at, EwSave.TrayAt(EwItem.TRAY_PLATING, 0));
        _Check("inventory cleaned", EwSave.CleanInventory(block, 0) == 3 && EwSave.ItemId(block, EwSave.TrayAt(EwItem.TRAY_PLATING, 0)) == 115 && EwSave.ItemId(block, at) == 0
            && EwSave.ItemId(block, EwSave.WornAt(EwItem.SLOT_CORE)) == 0 && EwSave.ItemId(block, EwSave.BoxAt(0)) == 0);
        _Check("item price", EwItem.Price(6, EwItem.COMMON) == 17 && EwItem.Price(6, EwItem.EPIC) == 340);
    }

    // ---------------------------------------------------------------------

    private string _TimeSeal()
    {
        if (timingRuns < 1) timingRuns = 1;
        byte[] c = EwSave.NewRecord(EwSave.KIND_CHARACTER);
        float t0 = Time.realtimeSinceStartup;
        for (int i = 0; i < timingRuns; i++)
        {
            EwSave.SealNow(c);
        }
        float ms = (Time.realtimeSinceStartup - t0) * 1000f / timingRuns;
        return "One seal of a character record took " + ms.ToString("F2") + " ms in this client.";
    }
}
