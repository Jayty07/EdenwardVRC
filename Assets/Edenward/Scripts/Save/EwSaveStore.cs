// Edenward - loads, checks and writes the local player's save (design document, section 22).
//
// One of these sits in the scene. It waits for VRChat to restore the player's data,
// checks each record's structure and seal over several frames, and then tells its
// listeners that the save is ready. Game code changes a record through the EwSave
// accessors and calls MarkDirty or MarkUrgent. This script decides when to write.
//
// Records: 0 is the account record, 1 to 3 are the character slots 0 to 2.

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwSaveStore : UdonSharpBehaviour
{
    [Header("Write timing, in seconds")]
    [Tooltip("A routine change is written this long after it happens.")]
    public float routineDelay = 30f;
    [Tooltip("Level up, quest completion, loot pickup and loadout change.")]
    public float urgentDelay = 2f;
    [Tooltip("The save is never written more often than this.")]
    public float minimumGap = 5f;

    [Header("Seal work")]
    [Tooltip("How many 8-byte blocks are hashed in one frame. A character record has 205.")]
    public int blocksPerFrame = 48;

    [Header("Optional")]
    [Tooltip("Keeps the last good copy of each record under a second key. It doubles the data sent on every write.")]
    public bool useBackupKeys = false;
    public UnityEngine.UI.Text debugText;
    [Tooltip("Each of these receives the event _OnSaveReady once the save has loaded.")]
    public UdonSharpBehaviour[] listeners;

    private const int RECORDS = 4;

    private const int JOB_NONE = 0;
    private const int JOB_VERIFY = 1;
    private const int JOB_VERIFY_BACKUP = 2;
    private const int JOB_WRITE = 3;

    private bool started;
    private bool loadStarted;
    private bool ready;
    private byte[][] records;       // the working copies that game code reads and changes
    private byte[][] loadedGood;    // each record as it was loaded, if it passed its seal
    private byte[][] sealedOut;     // sealed snapshots waiting to be written together
    private int[] status;
    private bool[] writeLocked;
    private bool[] backupWritten;

    private int verifyQueue;        // bit i is set while record i still waits for its seal check
    private int dirtyMask;          // bit i is set while record i has unsaved changes
    private bool writeWanted;
    private bool flushScheduled;
    private float flushDue;
    private float lastWriteTime = -999f;
    private int writesThisSession;

    private int jobKind;
    private int jobRecord;
    private byte[] jobData;
    private int jobPos;
    private int jobCovered;
    private ulong[] jobState;

    // =====================================================================
    // for game code
    // =====================================================================

    // False until the save has been restored and checked. Nothing may read or write before then.
    public bool IsReady()
    {
        return ready;
    }

    public byte[] Account()
    {
        return records[0];
    }

    // slot 0 to 2
    public byte[] Character(int slot)
    {
        return records[1 + slot];
    }

    // One of the EwSave.ST_ values.
    public int StatusOf(int record)
    {
        return status[record];
    }

    // Queues a routine write of one record.
    public void MarkDirty(int record)
    {
        _Mark(record, routineDelay);
    }

    // Queues a prompt write: level up, quest completion, loot pickup, loadout change.
    public void MarkUrgent(int record)
    {
        _Mark(record, urgentDelay);
    }

    // =====================================================================
    // loading
    // =====================================================================

    void Start()
    {
        _Init();
        _ShowDebug();
    }

    private void _Init()
    {
        if (started) return;
        started = true;
        records = new byte[RECORDS][];
        loadedGood = new byte[RECORDS][];
        sealedOut = new byte[RECORDS][];
        status = new int[RECORDS];
        writeLocked = new bool[RECORDS];
        backupWritten = new bool[RECORDS];
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player)) return;
        if (!player.isLocal) return;
        if (loadStarted) return;
        loadStarted = true;
        _Init();
        _LoadAll();
    }

    private void _LoadAll()
    {
        VRCPlayerApi local = Networking.LocalPlayer;
        verifyQueue = 0;

        for (int i = 0; i < RECORDS; i++)
        {
            int kind = _KindOf(i);
            byte[] data;
            bool found = PlayerData.TryGetBytes(local, _Key(i, false), out data);

            if (!found || data == null || data.Length == 0)
            {
                records[i] = EwSave.NewRecord(kind);
                status[i] = EwSave.ST_NEW;
                continue;
            }

            int st = EwSave.CheckStructure(data, kind);
            status[i] = st;
            if (st == EwSave.ST_OK)
            {
                records[i] = EwBytes.Copy(data);
                verifyQueue = verifyQueue | (1 << i);
            }
            else
            {
                // Wrong size, wrong header or written by a newer build. The stored bytes are
                // left alone, and the session runs on a fresh record that is never written.
                records[i] = EwSave.NewRecord(kind);
                writeLocked[i] = true;
                Debug.LogWarning("[EwSave] Record " + i + " could not be used, status " + st + ". It will not be overwritten.");
            }
        }

        _NextJob();
    }

    private void _FinishLoad()
    {
        ready = true;
        _ShowDebug();
        Debug.Log("[EwSave] Ready. " + _Describe());

        if (listeners != null)
        {
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null)
                {
                    listeners[i].SendCustomEvent("_OnSaveReady");
                }
            }
        }

        if (dirtyMask != 0)
        {
            _ScheduleFlush(urgentDelay);
        }
    }

    // A record passed its seal, either from the main key or from the backup key.
    private void _Accept(int record, byte[] data, int st)
    {
        loadedGood[record] = EwBytes.Copy(data);
        records[record] = data;

        if (EwSave.Migrate(data))
        {
            dirtyMask = dirtyMask | (1 << record);
        }

        if (record > 0 && !EwSave.CharPlausible(data))
        {
            st = EwSave.ST_IMPLAUSIBLE;
            EwSave.SetCharUnverified(data, true);
            dirtyMask = dirtyMask | (1 << record);
            Debug.LogWarning("[EwSave] Character " + (record - 1) + " failed the plausibility rules and is now unverified.");
        }

        if (st == EwSave.ST_FROM_BACKUP)
        {
            dirtyMask = dirtyMask | (1 << record);
        }
        status[record] = st;
    }

    // Neither copy passed its seal. The record still loads, marked as unverified for good.
    private void _AcceptUnverified(int record)
    {
        byte[] data = records[record];
        if (record == 0)
        {
            EwSave.SetAccountUnverified(data, true);
        }
        else
        {
            EwSave.SetCharUnverified(data, true);
        }
        status[record] = EwSave.ST_BAD_SEAL;
        dirtyMask = dirtyMask | (1 << record);
        Debug.LogWarning("[EwSave] Record " + record + " failed its seal and is now unverified.");
    }

    // =====================================================================
    // seal jobs, a few blocks each frame
    // =====================================================================

    private void _NextJob()
    {
        if (jobKind != JOB_NONE) return;

        for (int i = 0; i < RECORDS; i++)
        {
            int bit = 1 << i;
            if ((verifyQueue & bit) != 0)
            {
                verifyQueue = verifyQueue ^ bit;
                _StartJob(JOB_VERIFY, i, records[i]);
                return;
            }
        }

        if (!ready)
        {
            _FinishLoad();
        }

        if (!writeWanted) return;

        for (int i = 0; i < RECORDS; i++)
        {
            int bit = 1 << i;
            if ((dirtyMask & bit) == 0) continue;
            dirtyMask = dirtyMask ^ bit;
            if (writeLocked[i]) continue;

            // Stamp the working copy, then seal a snapshot of it,
            // so changes made during the next few frames cannot spoil the seal.
            uint counter = EwSave.Counter(records[i]) + 1u;
            EwSave.Stamp(records[i], counter, _NowSeconds());
            _StartJob(JOB_WRITE, i, EwBytes.Copy(records[i]));
            return;
        }

        // Every dirty record is sealed. Write them in one frame, because any change
        // to PlayerData sends all of the player's PlayerData again.
        bool wrote = false;
        for (int i = 0; i < RECORDS; i++)
        {
            if (sealedOut[i] == null) continue;

            if (useBackupKeys && !backupWritten[i] && loadedGood[i] != null)
            {
                PlayerData.SetBytes(_Key(i, true), loadedGood[i]);
                backupWritten[i] = true;
            }
            PlayerData.SetBytes(_Key(i, false), sealedOut[i]);
            sealedOut[i] = null;
            wrote = true;
        }
        if (wrote)
        {
            lastWriteTime = Time.time;
            writesThisSession = writesThisSession + 1;
        }

        writeWanted = false;
        _ShowDebug();
    }

    private void _StartJob(int kind, int record, byte[] data)
    {
        int version = EwSave.Version(data);
        jobKind = kind;
        jobRecord = record;
        jobData = data;
        jobPos = 0;
        jobCovered = data.Length - EwSave.SEAL_SIZE;
        jobState = EwSipHash.Begin(EwSave.Key0(version), EwSave.Key1(version));
        SendCustomEventDelayedFrames(nameof(_JobStep), 1);
    }

    public void _JobStep()
    {
        if (jobKind == JOB_NONE) return;

        int blocks = (jobCovered - jobPos) / 8;
        if (blocks > blocksPerFrame) blocks = blocksPerFrame;
        if (blocks > 0)
        {
            EwSipHash.Blocks(jobState, jobData, jobPos, blocks);
            jobPos = jobPos + blocks * 8;
        }

        if (jobCovered - jobPos >= 8)
        {
            SendCustomEventDelayedFrames(nameof(_JobStep), 1);
            return;
        }

        byte[] tag = new byte[EwSave.SEAL_SIZE];
        EwSipHash.Finish(jobState, jobData, jobPos, jobCovered - jobPos, jobCovered, tag, 0);
        _JobDone(tag);
    }

    private void _JobDone(byte[] tag)
    {
        int kind = jobKind;
        int record = jobRecord;
        byte[] data = jobData;
        jobKind = JOB_NONE;
        jobData = null;

        if (kind == JOB_WRITE)
        {
            System.Array.Copy(tag, 0, data, jobCovered, EwSave.SEAL_SIZE);
            sealedOut[record] = data;
        }
        else
        {
            bool matches = EwBytes.RangeEquals(tag, 0, data, jobCovered, EwSave.SEAL_SIZE);
            if (matches)
            {
                if (kind == JOB_VERIFY) _Accept(record, data, EwSave.ST_OK);
                else _Accept(record, data, EwSave.ST_FROM_BACKUP);
            }
            else if (kind == JOB_VERIFY && _StartBackupCheck(record))
            {
                return;
            }
            else
            {
                _AcceptUnverified(record);
            }
        }

        _NextJob();
    }

    // Returns true when a seal check of the backup copy has started.
    private bool _StartBackupCheck(int record)
    {
        if (!useBackupKeys) return false;

        byte[] data;
        bool found = PlayerData.TryGetBytes(Networking.LocalPlayer, _Key(record, true), out data);
        if (!found || data == null) return false;
        if (EwSave.CheckStructure(data, _KindOf(record)) != EwSave.ST_OK) return false;

        _StartJob(JOB_VERIFY_BACKUP, record, EwBytes.Copy(data));
        return true;
    }

    // =====================================================================
    // writing
    // =====================================================================

    private void _Mark(int record, float delay)
    {
        if (!started) return;
        if (record < 0 || record >= RECORDS) return;
        dirtyMask = dirtyMask | (1 << record);
        if (ready)
        {
            _ScheduleFlush(delay);
        }
    }

    private void _ScheduleFlush(float delay)
    {
        float due = Time.time + delay;
        float earliest = lastWriteTime + minimumGap;
        if (due < earliest) due = earliest;
        if (flushScheduled && due >= flushDue) return;   // an earlier flush is already on its way

        flushScheduled = true;
        flushDue = due;
        float wait = due - Time.time;
        if (wait < 0.05f) wait = 0.05f;
        SendCustomEventDelayedSeconds(nameof(_FlushTimer), wait);
    }

    // Delayed events cannot be cancelled, so a timer that has been overtaken checks the clock and leaves.
    public void _FlushTimer()
    {
        if (!flushScheduled) return;
        if (Time.time + 0.02f < flushDue) return;
        flushScheduled = false;
        writeWanted = true;
        _NextJob();
    }

    // =====================================================================
    // helpers
    // =====================================================================

    private int _KindOf(int record)
    {
        if (record == 0) return EwSave.KIND_ACCOUNT;
        return EwSave.KIND_CHARACTER;
    }

    private string _Key(int record, bool backup)
    {
        string key = "ew1_a";
        if (record == 1) key = "ew1_c0";
        if (record == 2) key = "ew1_c1";
        if (record == 3) key = "ew1_c2";
        if (backup) key = key + "_bak";
        return key;
    }

    // Seconds since 1970 (UTC), from VRChat's network clock and not the computer's.
    private uint _NowSeconds()
    {
        System.DateTime now = Networking.GetNetworkDateTime();
        long seconds = (now.Ticks - 621355968000000000L) / 10000000L;
        if (seconds < 0L) seconds = 0L;
        if (seconds > 4294967295L) seconds = 4294967295L;
        return (uint)seconds;
    }

    private string _StatusName(int st)
    {
        if (st == EwSave.ST_OK) return "ok";
        if (st == EwSave.ST_NEW) return "new";
        if (st == EwSave.ST_FROM_BACKUP) return "from backup";
        if (st == EwSave.ST_BAD_SIZE) return "bad size";
        if (st == EwSave.ST_BAD_HEADER) return "bad header";
        if (st == EwSave.ST_NEWER) return "newer build";
        if (st == EwSave.ST_BAD_SEAL) return "bad seal";
        if (st == EwSave.ST_IMPLAUSIBLE) return "implausible";
        return "?";
    }

    private string _Describe()
    {
        if (!started) return "not started";
        string s = "account " + _StatusName(status[0]);
        for (int i = 1; i < RECORDS; i++)
        {
            s = s + ", character " + (i - 1) + " " + _StatusName(status[i]);
        }
        return s;
    }

    private void _ShowDebug()
    {
        if (debugText == null) return;
        string s = "Edenward save v" + EwSave.VERSION + "\n";
        if (!ready)
        {
            s = s + "waiting for VRChat to restore the player's data";
        }
        else
        {
            s = s + _Describe() + "\nwrites this session: " + writesThisSession;
        }
        debugText.text = s;
    }
}
