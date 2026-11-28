using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The tablet's Map page (the design canvas's "Map page"; design document, section 14). One tab for
/// the Landing and each zone. The zones do not exist yet, so their tabs say so, and a first tab draws
/// the proving ground: its field from the stations to the end of the Warden yard, lighter where this
/// character has walked and dark where they have not, with marks for the player, the stations, the
/// quest giver and the task board, the raid gates and the discoveries found. A legend, the counts found
/// and a line on travel sit beside it. The map is a placeholder shape until the zone exists.
///
/// Walked ground is kept in cells of 8 m, one bit each, under one key a character (the save's world
/// block is 64 bytes, room for 512 cells).
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwMapPage : UdonSharpBehaviour
{
    public EwQuests quests;
    public EwTablet tablet;

    [Header("Drawn by the builder")]
    public Image[] cells;
    [Tooltip("For each place of EwQuestTable, its mark on the map, or nothing.")]
    public GameObject[] placeMarks;
    public RectTransform playerMark;
    public GameObject provingRoot;
    public Image[] tabFrames;
    public Text[] tabTexts;
    public Text notBuilt;
    public Text countsText;
    [Tooltip("The map's corner in the page's units, and pixels a metre: x runs east, z runs north up the page.")]
    public Vector2 mapCorner;
    public float pixelsPerMetre = 2.7f;

    [HideInInspector] public int slot;

    public const float X0 = -32f;               // the proving ground's field (EwProvingGroundBuilder)
    public const float X1 = 32f;
    public const float Z0 = -190f;
    public const float Z1 = 40f;

    private const string Key = "ew_pg_world";
    private const int BlockSize = 64;

    private bool started;
    private VRCPlayerApi me;
    private byte[] world;
    private int across;
    private int down;
    private int tab;
    private float walkAt;
    private float saveAt = -1f;
    private bool drawCells = true;

    private void Start()
    {
        Init();
    }

    private void Init()
    {
        if (started) return;
        started = true;
        me = Networking.LocalPlayer;
        world = new byte[BlockSize];
        across = Mathf.CeilToInt((X1 - X0) / EwTuning.MAP_CELL);
        down = Mathf.CeilToInt((Z1 - Z0) / EwTuning.MAP_CELL);
    }

    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Init();
        Load(player);
    }

    public void _LoadSlot()
    {
        Init();
        if (Utilities.IsValid(me)) Load(me);
    }

    public void _Flush()
    {
        Init();
        if (saveAt < 0f) return;
        saveAt = -1f;
        PlayerData.SetBytes(SlotKey(Key), world);
    }

    private void Load(VRCPlayerApi player)
    {
        EwBytes.Clear(world, 0, BlockSize);
        byte[] saved;
        if (PlayerData.TryGetBytes(player, SlotKey(Key), out saved) && saved != null && saved.Length == BlockSize)
        {
            for (int i = 0; i < BlockSize; i++) world[i] = saved[i];
        }
        drawCells = true;
    }

    private string SlotKey(string key)
    {
        return slot == 0 ? key : key.Replace("ew_pg_", "ew_pg" + slot.ToString() + "_");
    }

    private int CellOf(Vector3 at)
    {
        int cx = Mathf.FloorToInt((at.x - X0) / EwTuning.MAP_CELL);
        int cz = Mathf.FloorToInt((at.z - Z0) / EwTuning.MAP_CELL);
        if (cx < 0 || cx >= across || cz < 0 || cz >= down) return -1;
        int c = cz * across + cx;
        return c < BlockSize * 8 ? c : -1;
    }

    private bool Walked(int c)
    {
        return (world[c / 8] & (1 << (c % 8))) != 0;
    }

    private void Update()
    {
        if (!started || !Utilities.IsValid(me)) return;
        float now = Time.time;
        if (now >= walkAt)
        {
            walkAt = now + 1f;
            int c = CellOf(me.GetPosition());
            if (c >= 0 && !Walked(c))
            {
                world[c / 8] = (byte)(world[c / 8] | (1 << (c % 8)));
                saveAt = now + 5f;
                drawCells = true;
            }
        }
        if (saveAt >= 0f && now >= saveAt)
        {
            saveAt = -1f;
            PlayerData.SetBytes(SlotKey(Key), world);
        }
        if (tablet != null && tablet._ShowingPage(EwTablet.PageMap) && tab == 0) MovePlayer();
    }

    private void MovePlayer()
    {
        if (playerMark == null) return;
        Vector3 at = me.GetPosition();
        float x = Mathf.Clamp(at.x, X0, X1);
        float z = Mathf.Clamp(at.z, Z0, Z1);
        playerMark.anchoredPosition = new Vector2(mapCorner.x + (x - X0) * pixelsPerMetre, -(mapCorner.y + (Z1 - z) * pixelsPerMetre));
        float yaw = me.GetRotation().eulerAngles.y;
        playerMark.localRotation = Quaternion.Euler(0f, 0f, -yaw);
    }

    public void _Show()
    {
        Init();
        bool proving = tab == 0;
        if (provingRoot != null) provingRoot.SetActive(proving);
        if (notBuilt != null) notBuilt.text = proving ? "" : "This map comes with its zone. The Landing and the three zones are designed in section 14 and not built yet.";
        string[] names = new string[] { "PROVING GROUND", "THE LANDING", "ZONE 1", "ZONE 2", "ZONE 3" };
        for (int i = 0; tabFrames != null && i < tabFrames.Length; i++)
        {
            if (tabFrames[i] != null) tabFrames[i].color = i == tab ? new Color(0.957f, 0.925f, 0.863f, 1f) : new Color(0.271f, 0.243f, 0.302f, 1f);
            if (tabTexts != null && i < tabTexts.Length && tabTexts[i] != null)
            {
                tabTexts[i].text = names[i];
                tabTexts[i].color = i == tab ? new Color(0.122f, 0.106f, 0.133f, 1f) : new Color(0.957f, 0.925f, 0.863f, 1f);
            }
        }
        if (!proving) return;
        if (drawCells && cells != null)
        {
            drawCells = false;
            for (int c = 0; c < cells.Length; c++)
            {
                if (cells[c] == null) continue;
                cells[c].color = Walked(c) ? new Color(0.36f, 0.42f, 0.33f, 1f) : new Color(0.09f, 0.08f, 0.1f, 1f);
            }
        }
        int found = 0;
        int all = 0;
        int walked = 0;
        for (int c = 0; c < across * down && c < BlockSize * 8; c++)
        {
            if (Walked(c)) walked++;
        }
        bool[] discovery = EwQuestTable.PlaceDiscovery();
        for (int p = 0; p < EwQuestTable.PLACES; p++)
        {
            bool show = true;
            if (discovery[p])
            {
                all++;
                bool f = quests != null && quests._Found(p);
                if (f) found++;
                show = f;
            }
            if (placeMarks != null && p < placeMarks.Length && placeMarks[p] != null) placeMarks[p].SetActive(show);
        }
        if (countsText != null) countsText.text = "DISCOVERIES  " + found.ToString() + " / " + all.ToString()
            + "\nGROUND WALKED  " + Mathf.RoundToInt(100f * walked / Mathf.Max(1, across * down)).ToString() + "%"
            + "\n\nTRAVEL: on foot, with sprint, the slide and your class's jump. The raid gates at the end of the yard lead to the Granary, the Pattern Store and the Deep Lattice.";
        MovePlayer();
    }

    public void _Click(int kind, int value)
    {
        if (kind != EwTablet.KindMap || value < 0 || value > 4) return;
        tab = value;
        drawCells = true;
        _Show();
    }
}
