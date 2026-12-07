using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

/// <summary>
/// The drawn combat display of the proving ground (design document, section 19, "Interface art").
///
/// It replaces the line of words along the bottom with the parts from the design canvas: the
/// health and Charge bars, the dash charges, the action bar with an icon for each ability, the
/// bar that fills while a shot is held, and floating combat text.
///
/// It knows nothing about combat. The combat manager tells it what to show, once a frame, and
/// calls _Tick so the floating numbers move. Everything here is built by Edenward > Build
/// proving ground, which also fills the arrays below.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwHud : UdonSharpBehaviour
{
    [Header("Bars")]
    public Image healthFill;
    public Image healthLag;
    public Image chargeFill;
    public Text healthText;
    [Tooltip("The shield bar over the health bar, its number, and the notches that mark a Segmented shield's segments.")]
    public Image shieldFill;
    public Text shieldText;
    public RectTransform[] shieldNotches;
    [Tooltip("Where the shield bar starts and how wide it is, for placing the notches.")]
    public float shieldNotchLeft = 88f;
    public float shieldNotchWidth = 230f;
    private int shownSegments = -1;
    [Tooltip("The meter's headline, and the threat bar under it.")]
    public Text meterHead;
    public GameObject threatRoot;
    public Image threatFill;
    public Text threatText;
    public Text chargeText;
    [Tooltip("The resource's name beside its bar: CHARGE for the Gunslinger, MOMENTUM for the Vanguard.")]
    public Text chargeLabel;
    [Tooltip("One picture for each dash charge.")]
    public Image[] dashPips;
    [Tooltip("The sprint bar beside the dash charges.")]
    public Image sprintFill;

    [Header("The reticle, on desktop: a dot, a ring or a cross at the middle of the screen")]
    public GameObject reticleRoot;
    [Tooltip("What the reticle's size setting scales.")]
    public Transform reticleScale;
    public Image reticleDot;
    public Image reticleRing;
    [Tooltip("The cross's two bars.")]
    public Image[] reticleCross;
    [Header("The bar under the reticle, for a held shot")]
    public GameObject holdRoot;
    public Image holdFill;
    public Text holdName;
    public Text holdTime;

    [Header("Slots. 0 and 1 the two weapon attacks, 2 to 9 the hotbar (10 and 11 spare), 12 mobility, 13 signature. 14 to 17 the main arm's wheel, 18 to 21 the off arm's")]
    public Image[] slotFrame;
    public Image[] slotIcon;
    [Tooltip("The shade that drains from the top while an ability is on cooldown.")]
    public Image[] slotShade;
    [Tooltip("The light fill that rises from the bottom while a shot is held.")]
    public Image[] slotHold;
    public Text[] slotTime;
    [Tooltip("One icon for each row of the ability table. Rows with no icon stay empty.")]
    public Sprite[] icons;
    [Tooltip("What each row of the ability table does, as a colour for its icon.")]
    public Color[] iconColours;

    [Tooltip("The display's own canvas. On desktop it is sized to fill the screen, whatever its shape and field of view.")]
    public RectTransform canvasRect;
    [Tooltip("The keyboard's action bar. Hidden in VR, where the wheels on the hands take its place.")]
    public GameObject actionBar;

    [Tooltip("The key chips of the mobility and signature slots. In VR they say STICK X2 and GRIPS.")]
    public RectTransform[] vrKeyChips;
    public Text[] vrKeyTexts;

    [Header("The wheels, in VR")]
    [Tooltip("One small canvas for each arm, shown where the grip closed.")]
    public Transform[] wheelRoots;
    [Tooltip("The dot on each wheel that follows the hand.")]
    public RectTransform[] wheelCursors;
    public Text[] wheelLabels;
    [Tooltip("The ten wheel slots' own rects, five for each arm, so the picked one can grow.")]
    public RectTransform[] wheelSlotRects;
    [Tooltip("One badge for each arm: the ability it has picked, floating over the hand.")]
    public Transform[] armedRoots;
    public Image[] armedIcons;
    public float wheelMetresPerPixel = 0.0008f;

    [Header("A raid boss's bar, at the top of the screen")]
    [Tooltip("The raid bar's own group, shown while a raid boss is near, and in edit mode.")]
    public GameObject raidRoot;
    [Header("The projection: the parts at each side, which lean toward the middle of the view")]
    public RectTransform[] leanLeft;
    public RectTransform[] leanRight;
    [Tooltip("VR: degrees the side parts turn in toward the player, so the display in front of the chest curves round them.")]
    public float vrLean = 26f;
    [Header("Buffs and debuffs: six rows each, a part of the display that edit mode can move")]
    public GameObject[] buffRows;
    public Text[] buffNames;
    public Text[] buffTimes;
    public GameObject[] debuffRows;
    public Text[] debuffNames;
    public Text[] debuffTimes;
    [Header("The experience bar")]
    public Image xpFill;
    public Text xpLevel;
    public Text xpNext;
    [Header("A second raid bar, for the second of two bosses fought together. The two then sit side by side")]
    public GameObject raidRoot2;
    public Text raidName2;
    public Image raidMark2;
    public Text raidSubtitle2;
    public Image raidFill2;
    public Image raidLag2;
    public Image raidCrest2;
    public Image raidCastTrack2;
    public Image raidCastFill2;
    public Text raidCastName2;
    public Image[] raidPips2;
    public Text raidPercent2;
    public Text raidHealth2;
    [Header("The first raid bar")]
    public Text raidName;
    [Tooltip("The shape that says how the raid boss treats the player, as on its plate.")]
    public Image raidMark;
    public Text raidSubtitle;
    public Image raidFill;
    public Image raidLag;
    public Image raidCrest;
    public Image raidCastTrack;
    public Image raidCastFill;
    public Text raidCastName;
    public Image[] raidPips;
    public Text raidPercent;
    [Tooltip("The raid boss's current and largest health, over the middle of its bar.")]
    public Text raidHealth;

    [Header("Party frames: one for each other member of the party, on the left edge")]
    [Tooltip("The party frames' own group, shown while there is a party, and in edit mode.")]
    public GameObject partyRoot;
    public GameObject[] partyFrames;
    public Image[] partyCrests;
    public Text[] partyNames;
    public Text[] partyClasses;
    public Image[] partyHealth;
    [Tooltip("Notches every 100 and 1000 health on the display's own bar and on each party frame.")]
    public EwHealthTicks healthTicks;
    public EwHealthTicks[] partyTicks;
    public Image[] partyShield;
    [Tooltip("The other members of the party. In the proving ground, friendly dummies stand in for them until parties are synced.")]
    public EwDummy[] partyMembers;

    [Header("Raid frames: a small cell for each other member of the raid, under the party frames")]
    [Tooltip("The raid grid's own group, shown in a raid encounter, and in edit mode.")]
    public GameObject raidGridRoot;
    public Image[] raidCells;
    public Image[] raidCellTracks;
    [Tooltip("Each raid cell's name.")]
    public Text[] raidCellNames;
    [Tooltip("The raid's other members. In the proving ground, recruit dummies by the raid boss stand in for them.")]
    public EwDummy[] raidMembers;
    [Tooltip("The two crests, Outlaws then Ashcloak.")]
    public Sprite[] crests;

    [Header("Floating combat text")]
    [Tooltip("The pool of numbers in the world: each is a small canvas with one Text.")]
    public Transform[] numberRoots;
    public Text[] numberTexts;
    [Tooltip("The numbers for damage you take. They sit by the health bar and move down.")]
    public RectTransform[] takenRoots;
    public Text[] takenTexts;
    [Tooltip("Photosensitivity mode: a critical hit does not pop.")]
    public bool photosensitive;
    [Tooltip("The setting for floating combat text. Off, no numbers are shown.")]
    public bool showNumbers = true;

    // slot states, as the combat manager names them
    public const int Ready = 0;
    public const int Armed = 1;
    public const int Held = 2;
    public const int Cooling = 3;
    public const int NoCharge = 4;
    public const int On = 5;
    public const int Empty = 6;

    private const float NumberLife = 0.8f;
    private const float NumberRise = 0.6f;

    private float[] numberStart;
    private Vector3[] numberFrom;
    private float[] numberSide;
    private float[] numberSize;
    private Color[] numberColour;
    private bool[] numberCrit;
    private int nextNumber;
    private float[] takenStart;
    private Vector2[] takenFrom;
    private Color[] takenColour;
    private int nextTaken;
    private float lagValue = 1f;
    private bool ready;
    private float fitFov;
    private float fitAspect;
    private bool hidden;
    private bool veiled;                  // the title area and the fades hide the whole display
    private bool raidNear;            // a raid boss is near and has told the display so
    private bool editPreview;         // edit mode shows the raid bar so it can be placed
    private bool raidNear2;           // the second of two bosses is near
    private int raidPlaced = -1;      // how the raid bars were last laid out: 0 one alone, 1 two side by side
    private bool partyOnDisplay = true;
    private float framesAt;

    private Color cream;
    private Color ink;
    private Color mute;
    private Color gold;
    private Color green;
    private Color red;
    private Color grey;

    private void Start()
    {
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.122f, 0.106f, 0.133f, 1f);
        mute = new Color(0.725f, 0.69f, 0.635f, 1f);
        gold = new Color(1f, 0.769f, 0.18f, 1f);
        green = new Color(0.482f, 0.894f, 0.541f, 1f);
        red = new Color(0.941f, 0.376f, 0.302f, 1f);
        grey = new Color(0.765f, 0.792f, 0.839f, 1f);

        int n = numberRoots != null ? numberRoots.Length : 0;
        numberStart = new float[n];
        numberFrom = new Vector3[n];
        numberSide = new float[n];
        numberSize = new float[n];
        numberColour = new Color[n];
        numberCrit = new bool[n];
        for (int i = 0; i < n; i++)
        {
            numberStart[i] = -100f;
            if (numberRoots[i] != null) numberRoots[i].gameObject.SetActive(false);
        }
        int t = takenRoots != null ? takenRoots.Length : 0;
        takenStart = new float[t];
        takenFrom = new Vector2[t];
        takenColour = new Color[t];
        for (int i = 0; i < t; i++)
        {
            takenStart[i] = -100f;
            if (takenRoots[i] != null)
            {
                takenFrom[i] = takenRoots[i].anchoredPosition;
                takenRoots[i].gameObject.SetActive(false);
            }
        }
        if (holdRoot != null) holdRoot.SetActive(false);
        ShowRaid();
        ready = true;
    }

    // ---- what the combat manager tells it ---------------------------------------------------

    /// <summary>
    /// Desktop: sizes the canvas so that, held at this distance from the camera, it fills the
    /// screen exactly. The layout is 1080 high and as wide as the screen, and never narrower than
    /// 1920, so the bars stay on the bottom edge and the meter on the right edge.
    /// </summary>
    // ---- the raid bar ------------------------------------------------------------------------

    /// <summary>A raid boss says whether it is near. The bar shows while one is, and in edit mode.</summary>
    public void _RaidShow(bool near)
    {
        raidNear = near;
        ShowRaid();
    }

    /// <summary>Edit mode shows the raid bar, so it can be moved and sized with no raid boss about.</summary>
    public void _EditPreview(bool on)
    {
        editPreview = on;
        ShowRaid();
    }

    // ---- buffs, debuffs and experience ----

    /// <summary>
    /// A few times a second from the combat manager: what is on the player. Buffs fill the rows of
    /// one part and debuffs the rows of the other, each with its name and the seconds it has left.
    /// </summary>
    public void _Effects(int count, string[] names, float[] left, bool[] harmful)
    {
        int buffs = 0;
        int debuffs = 0;
        for (int i = 0; i < count; i++)
        {
            string time = left[i] < 0f ? "" : (left[i] >= 60f ? Mathf.CeilToInt(left[i] / 60f).ToString() + " M" : Mathf.CeilToInt(left[i]).ToString() + " S");
            if (harmful[i])
            {
                if (debuffRows == null || debuffs >= debuffRows.Length) continue;
                EffectRow(debuffRows[debuffs], debuffNames[debuffs], debuffTimes[debuffs], names[i], time);
                debuffs++;
            }
            else
            {
                if (buffRows == null || buffs >= buffRows.Length) continue;
                EffectRow(buffRows[buffs], buffNames[buffs], buffTimes[buffs], names[i], time);
                buffs++;
            }
        }
        for (int i = buffs; buffRows != null && i < buffRows.Length; i++)
        {
            if (buffRows[i] != null && buffRows[i].activeSelf) buffRows[i].SetActive(false);
        }
        for (int i = debuffs; debuffRows != null && i < debuffRows.Length; i++)
        {
            if (debuffRows[i] != null && debuffRows[i].activeSelf) debuffRows[i].SetActive(false);
        }
    }

    private void EffectRow(GameObject row, Text nameText, Text timeText, string words, string time)
    {
        if (row == null) return;
        if (!row.activeSelf) row.SetActive(true);
        if (nameText != null) nameText.text = words;
        if (timeText != null) timeText.text = time;
    }

    /// <summary>The experience bar: how far through the level, and the level at each end.</summary>
    public void _Experience(float share, int level)
    {
        if (xpFill != null) xpFill.fillAmount = Mathf.Clamp01(share);
        if (xpLevel != null) xpLevel.text = level.ToString();
        if (xpNext != null) xpNext.text = (level + 1).ToString();
    }

    // ---- two bosses at once: each has a bar, and the two sit side by side ----

    /// <summary>A raid boss says whether it is near, for its own bar: 0 the first, 1 the second of two.</summary>
    public void _RaidShowAt(int slot, bool near)
    {
        if (slot == 0) raidNear = near;
        else raidNear2 = near;
        ShowRaid();
    }

    public void _RaidBarsAt(int slot, float share, float lag, Color colour, bool casting, float cast)
    {
        if (slot == 0)
        {
            _RaidBars(share, lag, colour, casting, cast);
            return;
        }
        if (raidFill2 != null)
        {
            raidFill2.fillAmount = share;
            raidFill2.color = colour;
        }
        if (raidLag2 != null) raidLag2.fillAmount = lag;
        if (raidCrest2 != null) raidCrest2.color = colour;
        if (raidCastFill2 != null)
        {
            if (raidCastFill2.enabled != casting) raidCastFill2.enabled = casting;
            raidCastFill2.fillAmount = cast;
        }
        if (raidCastTrack2 != null && raidCastTrack2.enabled != casting) raidCastTrack2.enabled = casting;
        if (raidCastName2 != null && raidCastName2.enabled != casting) raidCastName2.enabled = casting;
    }

    public void _RaidHealthAt(int slot, string words)
    {
        if (slot == 0) _RaidHealth(words);
        else if (raidHealth2 != null) raidHealth2.text = words;
    }

    public void _RaidWordsAt(int slot, string title, Color colour, Sprite mark, string subtitle, string percent, int pipsLeft, int pips, string attack)
    {
        if (slot == 0)
        {
            _RaidWords(title, colour, mark, subtitle, percent, pipsLeft, pips, attack);
            return;
        }
        if (raidName2 != null)
        {
            raidName2.text = title;
            raidName2.color = colour;
        }
        if (raidMark2 != null)
        {
            if (mark != null) raidMark2.sprite = mark;
            raidMark2.color = colour;
        }
        if (raidSubtitle2 != null) raidSubtitle2.text = subtitle;
        if (raidPercent2 != null) raidPercent2.text = percent;
        if (raidCastName2 != null) raidCastName2.text = attack;
        if (raidPips2 == null) return;
        for (int i = 0; i < raidPips2.Length; i++)
        {
            if (raidPips2[i] == null) continue;
            bool shown = i < pips;
            if (raidPips2[i].enabled != shown) raidPips2[i].enabled = shown;
            if (shown) raidPips2[i].color = i < pipsLeft ? cream : new Color(0.27f, 0.24f, 0.3f, 1f);
        }
    }

    /// <summary>One bar sits in the middle at its full size. Two sit side by side, each a little smaller, the first on the left.</summary>
    private void PlaceRaid(GameObject bar, float x, float scale)
    {
        if (bar == null) return;
        RectTransform r = bar.GetComponent<RectTransform>();
        if (r == null) return;
        r.anchoredPosition = new Vector2(x, -96f);
        r.localScale = new Vector3(scale, scale, 1f);
    }

    private void ShowRaid()
    {
        bool first = raidNear || editPreview;
        bool second = raidNear2 && raidRoot2 != null;
        bool on = first || second;
        if (raidRoot != null && raidRoot.activeSelf != first) raidRoot.SetActive(first);
        if (raidRoot2 != null && raidRoot2.activeSelf != second) raidRoot2.SetActive(second);
        int placed = first && second ? 1 : 0;
        if (placed != raidPlaced)
        {
            raidPlaced = placed;
            // a bar is 1600 wide before its scale, on a display 1920 wide
            if (placed == 1)
            {
                PlaceRaid(raidRoot, 212f, 0.46f);
                PlaceRaid(raidRoot2, 972f, 0.46f);
            }
            else
            {
                PlaceRaid(raidRoot, 480f, 0.6f);
                PlaceRaid(raidRoot2, 480f, 0.6f);
            }
        }
        // the raid grid shows in a raid encounter: in the proving ground, near the raid boss.
        // In VR's body-and-hands layout it is on the wrist instead.
        bool grid = on && partyOnDisplay;
        if (raidGridRoot != null && raidGridRoot.activeSelf != grid) raidGridRoot.SetActive(grid);
    }

    /// <summary>VR: false while the party and raid frames are on the off-hand's wrist, true while they are on this display.</summary>
    public void _PartyOnDisplay(bool on)
    {
        partyOnDisplay = on;
        ShowRaid();
        framesAt = 0f;
    }

    /// <summary>Whether the raid grid is showing: near a raid boss. The wrist display asks.</summary>
    public bool _RaidNear()
    {
        return raidNear || raidNear2;
    }

    // ---- party and raid frames --------------------------------------------------------------

    /// <summary>Ten times a second: each member's frame or cell from its health. Health shows green above 70%, gold above 35%, red below and grey when down.</summary>
    private void ShowFrames()
    {
        bool any = false;
        if (partyFrames != null)
        {
            for (int i = 0; i < partyFrames.Length; i++)
            {
                EwDummy m = partyMembers != null && i < partyMembers.Length ? partyMembers[i] : null;
                bool has = m != null;
                if (partyFrames[i] != null && partyFrames[i].activeSelf != has) partyFrames[i].SetActive(has);
                if (!has) continue;
                any = true;
                float share = m.maxHealth > 0f ? Mathf.Clamp01(m.health / m.maxHealth) : 1f;
                if (partyNames != null && partyNames[i] != null) partyNames[i].text = m.title.ToUpper();
                if (partyClasses != null && partyClasses[i] != null) partyClasses[i].text = m.classLine;
                if (partyCrests != null && partyCrests[i] != null && crests != null && crests.Length >= 2) partyCrests[i].sprite = crests[m.faction == 1 ? 1 : 0];
                if (partyHealth != null && partyHealth[i] != null)
                {
                    partyHealth[i].fillAmount = share;
                    partyHealth[i].color = share > 0f ? new Color(0.91f, 0.224f, 0.184f, 1f) : mute;          // red, as the player's own health
                }
                if (partyTicks != null && i < partyTicks.Length && partyTicks[i] != null) partyTicks[i]._Show(m.maxHealth);
                // no shields in the game yet, so the shield bar stays empty
                if (partyShield != null && partyShield[i] != null) partyShield[i].fillAmount = 0f;
            }
        }
        if (partyRoot != null)
        {
            bool on = (any || editPreview) && partyOnDisplay;
            if (partyRoot.activeSelf != on) partyRoot.SetActive(on);
        }
        if (raidCells == null || raidGridRoot == null || !raidGridRoot.activeSelf) return;
        for (int i = 0; i < raidCells.Length; i++)
        {
            if (raidCells[i] == null) continue;
            EwDummy m = raidMembers != null && i < raidMembers.Length ? raidMembers[i] : null;
            if (m == null)
            {
                // an open place in the raid
                raidCells[i].fillAmount = 0f;
                if (raidCellTracks != null && raidCellTracks[i] != null) raidCellTracks[i].color = new Color(0.082f, 0.071f, 0.09f, 0.5f);
                if (raidCellNames != null && i < raidCellNames.Length && raidCellNames[i] != null) raidCellNames[i].text = "";
                continue;
            }
            if (raidCellNames != null && i < raidCellNames.Length && raidCellNames[i] != null) raidCellNames[i].text = m.title.ToUpper();
            float share = m.maxHealth > 0f ? Mathf.Clamp01(m.health / m.maxHealth) : 1f;
            raidCells[i].fillAmount = share > 0f ? share : 1f;
            if (share <= 0f) raidCells[i].color = mute;
            else if (share > 0.7f) raidCells[i].color = new Color(0.455f, 0.878f, 0.541f, 1f);
            else if (share > 0.35f) raidCells[i].color = gold;
            else raidCells[i].color = red;
            if (raidCellTracks != null && raidCellTracks[i] != null) raidCellTracks[i].color = new Color(0.082f, 0.071f, 0.09f, 1f);
        }
    }

    /// <summary>Every frame from the raid boss: its health, the last hit behind it, its colour and its cast.</summary>
    public void _RaidBars(float share, float lag, Color colour, bool casting, float cast)
    {
        if (raidFill != null)
        {
            raidFill.fillAmount = share;
            raidFill.color = colour;
        }
        if (raidLag != null) raidLag.fillAmount = lag;
        if (raidCrest != null) raidCrest.color = colour;
        if (raidCastFill != null)
        {
            if (raidCastFill.enabled != casting) raidCastFill.enabled = casting;
            raidCastFill.fillAmount = cast;
        }
        if (raidCastTrack != null && raidCastTrack.enabled != casting) raidCastTrack.enabled = casting;
        if (raidCastName != null && raidCastName.enabled != casting) raidCastName.enabled = casting;
    }

    /// <summary>A few times a second from the raid boss: its health as numbers.</summary>
    public void _RaidHealth(string words)
    {
        if (raidHealth != null) raidHealth.text = words;
    }

    /// <summary>A few times a second from the raid boss: its name, phase, percentage, armor pips and the name of its attack.</summary>
    public void _RaidWords(string title, Color colour, Sprite mark, string subtitle, string percent, int pipsLeft, int pips, string attack)
    {
        if (raidName != null)
        {
            raidName.text = title;
            raidName.color = colour;
        }
        if (raidMark != null)
        {
            if (mark != null) raidMark.sprite = mark;
            raidMark.color = colour;
        }
        if (raidSubtitle != null) raidSubtitle.text = subtitle;
        if (raidPercent != null) raidPercent.text = percent;
        if (raidCastName != null) raidCastName.text = attack;
        if (raidPips == null) return;
        for (int i = 0; i < raidPips.Length; i++)
        {
            if (raidPips[i] == null) continue;
            bool shown = i < pips;
            if (raidPips[i].enabled != shown) raidPips[i].enabled = shown;
            if (shown) raidPips[i].color = i < pipsLeft ? cream : new Color(0.27f, 0.24f, 0.3f, 1f);
        }
    }

    /// <summary>Desktop: puts the whole display away, or brings it back. The tablet does this while it is open.</summary>
    public void _Hide(bool hide)
    {
        hidden = hide;
        fitFov = -1f;       // the next fit sets the size again
    }

    /// <summary>The title area: the display is put away whatever else asks for it, until the character enters the world.</summary>
    public void _Veil(bool veil)
    {
        veiled = veil;
        fitFov = -1f;
    }

    public void _Fit(float fov, float aspect, float distance)
    {
        if (canvasRect == null) return;
        if (Mathf.Abs(fov - fitFov) < 0.01f && Mathf.Abs(aspect - fitAspect) < 0.001f) return;
        fitFov = fov;
        fitAspect = aspect;
        float tall = 2f * distance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        float layoutHigh = 1080f;
        float layoutWide = 1080f * aspect;
        if (layoutWide < 1920f)
        {
            layoutWide = 1920f;
            layoutHigh = 1920f / aspect;
        }
        float scale = (hidden || veiled) ? 0f : tall / layoutHigh;
        canvasRect.sizeDelta = new Vector2(layoutWide, layoutHigh);
        canvasRect.localScale = new Vector3(scale, scale, scale);
    }

    public const int WheelSlots = 14;      // the first wheel slot's number
    public const int WheelPlaces = 4;      // places on one arm's wheel
    private const float WheelReach = 175f; // how far the dot may go from the middle, in pixels

    /// <summary>
    /// In VR the keyboard's twelve slots go, since the wheels take their place. Mobility and
    /// signature stay, and their chips say how the hands use them.
    /// </summary>
    /// <summary>The class's resource: its name beside the bar and the bar's colour.</summary>
    public void _Resource(string label, Color colour)
    {
        if (chargeLabel != null) chargeLabel.text = label;
        if (chargeFill != null) chargeFill.color = colour;
    }

    /// <summary>The Settings page's reticle: shape 0 dot, 1 ring, 2 cross; size as a scale; and its colour.</summary>
    public void _Reticle(int shape, float size, Color colour)
    {
        if (reticleDot != null)
        {
            reticleDot.gameObject.SetActive(shape == 0);
            reticleDot.color = colour;
        }
        if (reticleRing != null)
        {
            reticleRing.gameObject.SetActive(shape == 1);
            reticleRing.color = colour;
        }
        if (reticleCross != null)
        {
            for (int i = 0; i < reticleCross.Length; i++)
            {
                if (reticleCross[i] == null) continue;
                reticleCross[i].gameObject.SetActive(shape == 2);
                reticleCross[i].color = colour;
            }
        }
        reticleSize = size;
        if (reticleScale != null) reticleScale.localScale = new Vector3(size * reticleSpread, size * reticleSpread, 1f);
    }

    private float reticleSize = 1f;
    private float reticleSpread = 1f;

    /// <summary>How far the weapon's shots may stray, as a widening of the reticle: 1 for a steady aim. The Tinkerer's rifle without the off hand on it widens it.</summary>
    public void _ReticleSpread(float spread)
    {
        reticleSpread = spread;
        if (reticleScale != null) reticleScale.localScale = new Vector3(reticleSize * spread, reticleSize * spread, 1f);
    }

    public void _SetVR(bool vr)
    {
        // in VR each hand aims, so there is no reticle in the middle of the view
        if (vr && reticleRoot != null) reticleRoot.SetActive(false);
        if (!vr) return;
        // In VR the display hangs in front of the chest within arm's reach, so its sides turn in further:
        // the vitals, the resource, the meter, the buffs and the debuffs curve round the player like one projection
        for (int i = 0; leanLeft != null && i < leanLeft.Length; i++)
        {
            if (leanLeft[i] != null) leanLeft[i].localRotation = Quaternion.Euler(0f, -vrLean, 0f);
        }
        for (int i = 0; leanRight != null && i < leanRight.Length; i++)
        {
            if (leanRight[i] != null) leanRight[i].localRotation = Quaternion.Euler(0f, vrLean, 0f);
        }
        if (slotFrame != null)
        {
            for (int i = 0; i < 12 && i < slotFrame.Length; i++)
            {
                if (slotFrame[i] != null) slotFrame[i].gameObject.SetActive(false);
            }
        }
        if (vrKeyTexts != null && vrKeyTexts.Length >= 2 && vrKeyChips != null && vrKeyChips.Length >= 2)
        {
            if (vrKeyTexts[0] != null) vrKeyTexts[0].text = "STICK X2";
            if (vrKeyTexts[1] != null) vrKeyTexts[1].text = "GRIPS";
            if (vrKeyChips[0] != null) vrKeyChips[0].sizeDelta = new Vector2(84f, 20f);
            if (vrKeyChips[1] != null) vrKeyChips[1].sizeDelta = new Vector2(66f, 20f);
        }
    }

    /// <summary>
    /// One arm's wheel. Open, it sits where the grip closed and faces the player; the dot shows
    /// how far the hand has moved, the slot the hand is over grows, and the label names it.
    /// Feed the wheel's five slots with _Slot before this, so the picked slot's frame is set last.
    /// </summary>
    public void _Wheel(int arm, bool open, Vector3 centre, Quaternion facing, int pick, float handX, float handY, string label)
    {
        if (wheelRoots == null || arm < 0 || arm >= wheelRoots.Length) return;
        Transform root = wheelRoots[arm];
        if (root == null) return;
        if (root.gameObject.activeSelf != open) root.gameObject.SetActive(open);
        if (!open) return;
        root.SetPositionAndRotation(centre, facing);
        if (wheelCursors != null && arm < wheelCursors.Length && wheelCursors[arm] != null)
        {
            Vector2 moved = new Vector2(handX, handY) / wheelMetresPerPixel;
            if (moved.magnitude > WheelReach) moved = moved.normalized * WheelReach;
            wheelCursors[arm].anchoredPosition = new Vector2(210f + moved.x, -210f + moved.y);
        }
        if (wheelLabels != null && arm < wheelLabels.Length && wheelLabels[arm] != null) wheelLabels[arm].text = label.ToUpper();
        if (wheelSlotRects == null) return;
        for (int place = 0; place < WheelPlaces; place++)
        {
            int i = arm * WheelPlaces + place;
            if (i >= wheelSlotRects.Length || wheelSlotRects[i] == null) continue;
            float size = place == pick ? 1.3f : 1f;
            wheelSlotRects[i].localScale = new Vector3(size, size, 1f);
            if (place == pick && slotFrame != null && WheelSlots + i < slotFrame.Length && slotFrame[WheelSlots + i] != null)
            {
                slotFrame[WheelSlots + i].color = cream;
            }
        }
    }

    /// <summary>The badge over a hand that says what the arm has picked. Ability 0 hides it.</summary>
    public void _Armed(int arm, int ability, Vector3 at, Quaternion facing)
    {
        if (armedRoots == null || arm < 0 || arm >= armedRoots.Length) return;
        Transform root = armedRoots[arm];
        if (root == null) return;
        bool has = icons != null && ability > 0 && ability < icons.Length && icons[ability] != null;
        if (root.gameObject.activeSelf != has) root.gameObject.SetActive(has);
        if (!has) return;
        root.SetPositionAndRotation(at, facing);
        if (armedIcons != null && arm < armedIcons.Length && armedIcons[arm] != null)
        {
            armedIcons[arm].sprite = icons[ability];
            armedIcons[arm].color = iconColours != null && ability < iconColours.Length ? iconColours[ability] : cream;
        }
    }

    /// <summary>
    /// The small threat bar under the meter's headline. share is the player's threat against what
    /// it takes to pull the enemy named, so a full bar is a pull; aggro says they already hold it.
    /// It is gold, amber from nine tenths, and red with the word AGGRO once the enemy is theirs.
    /// </summary>
    public void _Threat(float share, bool aggro, string onName)
    {
        if (threatRoot == null) return;
        bool show = share > 0f;
        if (threatRoot.activeSelf != show) threatRoot.SetActive(show);
        if (!show) return;
        if (threatFill != null)
        {
            threatFill.fillAmount = Mathf.Clamp01(share);
            threatFill.color = aggro ? new Color(0.91f, 0.224f, 0.184f, 1f) : (share >= 0.9f ? new Color(1f, 0.55f, 0.16f, 1f) : new Color(1f, 0.769f, 0.18f, 1f));
        }
        if (threatText != null)
        {
            threatText.text = (aggro ? "AGGRO" : "THREAT " + Mathf.RoundToInt(share * 100f).ToString() + "%") + "  " + onName.ToUpper();
        }
    }

    /// <summary>The meter's headline: damage and healing a second, for this fight or the last one.</summary>
    public void _MeterHead(float dps, float hps, bool live)
    {
        if (meterHead == null) return;
        meterHead.text = Mathf.RoundToInt(dps).ToString() + " DPS   " + Mathf.RoundToInt(hps).ToString() + " HPS";
        meterHead.color = live ? new Color(1f, 0.769f, 0.18f, 1f) : new Color(0.725f, 0.69f, 0.635f, 1f);
    }

    /// <summary>The shield bar over the health bar: what it holds of what it can, and its notches for a Segmented shield.</summary>
    public void _Shield(float held, float capacity, int segments)
    {
        if (shieldFill != null) shieldFill.fillAmount = capacity > 0f ? Mathf.Clamp01(held / capacity) : 0f;
        if (shieldText != null) shieldText.text = capacity > 0f ? Mathf.CeilToInt(held).ToString() : "";
        if (shieldNotches != null && segments != shownSegments)
        {
            shownSegments = segments;
            for (int i = 0; i < shieldNotches.Length; i++)
            {
                if (shieldNotches[i] == null) continue;
                // notch i of a shield with s segments sits at (i + 1) / s of the bar
                bool on = segments > 1 && i < segments - 1;
                shieldNotches[i].gameObject.SetActive(on);
                if (on) shieldNotches[i].anchoredPosition = new Vector2(shieldNotchLeft + shieldNotchWidth * (i + 1) / segments, shieldNotches[i].anchoredPosition.y);
            }
        }
    }

    public void _Vitals(float health, float maxHealth, float charge, float chargeMax, float dashes)
    {
        float h = maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
        if (healthFill != null) healthFill.fillAmount = h;
        if (healthTicks != null) healthTicks._Show(maxHealth);
        // the last hit stays on the bar for a moment and then drains away
        if (h > lagValue) lagValue = h;
        else lagValue = Mathf.MoveTowards(lagValue, h, Time.deltaTime * 0.35f);
        if (healthLag != null) healthLag.fillAmount = lagValue;
        if (healthText != null) healthText.text = Mathf.CeilToInt(health).ToString();
        if (chargeFill != null) chargeFill.fillAmount = chargeMax > 0f ? Mathf.Clamp01(charge / chargeMax) : 0f;
        if (chargeText != null) chargeText.text = Mathf.FloorToInt(charge).ToString();
        if (dashPips != null)
        {
            for (int i = 0; i < dashPips.Length; i++)
            {
                if (dashPips[i] != null) dashPips[i].color = dashes >= i + 0.999f ? cream : new Color(0.08f, 0.07f, 0.09f, 1f);
            }
        }
    }

    /// <summary>
    /// The sprint bar. Out of combat sprint is unlimited, so the bar sits full and dim. In combat
    /// it is bright and drains while sprinting; a bar that has run dry shows red until it may be used again.
    /// </summary>
    public void _Sprint(float fraction, bool limited, bool active, bool spent)
    {
        if (sprintFill == null) return;
        sprintFill.fillAmount = Mathf.Clamp01(fraction);
        Color c = spent ? red : cream;
        c.a = limited || active ? 1f : 0.35f;
        sprintFill.color = c;
    }

    /// <summary>One slot of the action bar. fraction is what is left of a cooldown, or how far a hold has filled.</summary>
    public void _Slot(int slot, int ability, int state, float fraction, float seconds)
    {
        if (slotIcon == null || slot < 0 || slot >= slotIcon.Length) return;
        Image icon = slotIcon[slot];
        Image shade = slotShade != null && slot < slotShade.Length ? slotShade[slot] : null;
        Image frame = slotFrame != null && slot < slotFrame.Length ? slotFrame[slot] : null;
        Text time = slotTime != null && slot < slotTime.Length ? slotTime[slot] : null;

        bool has = state != Empty && icons != null && ability > 0 && ability < icons.Length && icons[ability] != null;
        if (icon != null)
        {
            icon.enabled = has;
            if (has)
            {
                icon.sprite = icons[ability];
                Color c = iconColours != null && ability < iconColours.Length ? iconColours[ability] : cream;
                if (state == NoCharge) c = mute;
                c.a = state == Cooling ? 0.4f : (state == NoCharge ? 0.55f : 1f);
                icon.color = c;
            }
        }
        if (shade != null)
        {
            shade.enabled = state == Cooling;
            if (state == Cooling) shade.fillAmount = Mathf.Clamp01(fraction);
        }
        Image hold = slotHold != null && slot < slotHold.Length ? slotHold[slot] : null;
        if (hold != null)
        {
            hold.enabled = state == Held;
            if (state == Held) hold.fillAmount = Mathf.Clamp01(fraction);
        }
        if (time != null)
        {
            if (state == Cooling) time.text = seconds >= 9.5f ? Mathf.CeilToInt(seconds).ToString() : seconds.ToString("0.0");
            else if (state == On) time.text = "ON";
            else time.text = "";
            time.color = state == On ? green : cream;
        }
        if (frame != null)
        {
            if (state == Armed || state == Held) frame.color = cream;
            else if (state == On) frame.color = green;
            else frame.color = ink;
        }
    }

    public void _Hold(bool showing, string abilityName, float held, float full)
    {
        if (holdRoot == null) return;
        if (holdRoot.activeSelf != showing) holdRoot.SetActive(showing);
        if (!showing) return;
        if (holdFill != null) holdFill.fillAmount = full > 0f ? Mathf.Clamp01(held / full) : 0f;
        if (holdName != null) holdName.text = abilityName.ToUpper();
        if (holdTime != null) holdTime.text = Mathf.Min(held, full).ToString("0.0") + " / " + full.ToString("0.0");
    }

    /// <summary>A hit you landed. side is +1 for the main arm and -1 for the off arm, so alternate shots drift apart. heavy is the hit as a share of the target's health, 0 if it has none.</summary>
    public void _Hit(Vector3 at, float amount, bool crit, float side, float heavy)
    {
        float size = crit ? 1.6f : 1f + Mathf.Clamp01(heavy / 0.1f) * 0.4f;
        Spawn(at, Mathf.RoundToInt(amount).ToString() + (crit ? "!" : ""), crit ? gold : cream, size, side, crit);
    }

    public void _Healed(Vector3 at, float amount, bool crit)
    {
        Spawn(at, "+" + Mathf.RoundToInt(amount).ToString() + (crit ? "!" : ""), green, crit ? 1.6f : 1f, 0f, crit);
    }

    /// <summary>A word over a target: MISS, ARMOR -1, EXPOSED!</summary>
    public void _Word(Vector3 at, string word, bool loud)
    {
        Spawn(at, word, loud ? gold : grey, loud ? 1.2f : 0.8f, 0f, false);
    }

    /// <summary>Damage you took. It starts by the health bar and moves down.</summary>
    public void _Taken(float amount)
    {
        if (!ready || !showNumbers || takenRoots == null || takenRoots.Length == 0) return;
        int i = nextTaken;
        nextTaken = (nextTaken + 1) % takenRoots.Length;
        if (takenRoots[i] == null || takenTexts[i] == null) return;
        takenStart[i] = Time.time;
        takenColour[i] = red;
        takenTexts[i].text = "-" + Mathf.RoundToInt(amount).ToString();
        takenTexts[i].color = red;
        takenRoots[i].anchoredPosition = takenFrom[i];
        takenRoots[i].gameObject.SetActive(true);
    }

    private void Spawn(Vector3 at, string words, Color colour, float size, float side, bool crit)
    {
        if (!ready || !showNumbers || numberRoots == null || numberRoots.Length == 0) return;
        int i = nextNumber;
        nextNumber = (nextNumber + 1) % numberRoots.Length;
        if (numberRoots[i] == null || numberTexts[i] == null) return;
        numberStart[i] = Time.time;
        // start a little apart, so numbers that land together do not sit on each other
        numberFrom[i] = at + new Vector3(Random.Range(-0.15f, 0.15f), 1.7f + Random.Range(0f, 0.25f), Random.Range(-0.15f, 0.15f));
        numberSide[i] = side;
        numberSize[i] = size;
        numberColour[i] = colour;
        numberCrit[i] = crit;
        numberTexts[i].text = words;
        numberTexts[i].color = colour;
        numberRoots[i].gameObject.SetActive(true);
    }

    /// <summary>Once a frame, from the combat manager: the floating numbers rise, drift, face the player and fade.</summary>
    public void _Tick()
    {
        if (!ready) return;
        float now = Time.time;
        if (now >= framesAt)
        {
            framesAt = now + 0.1f;
            ShowFrames();
        }
        VRCPlayerApi player = Networking.LocalPlayer;
        bool seen = Utilities.IsValid(player);
        Vector3 head = seen ? player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position : Vector3.zero;
        Quaternion look = seen ? player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation : Quaternion.identity;
        Vector3 right = look * Vector3.right;

        if (numberRoots != null)
        {
            for (int i = 0; i < numberRoots.Length; i++)
            {
                if (numberStart[i] < -50f) continue;
                Transform root = numberRoots[i];
                if (root == null) continue;
                float u = (now - numberStart[i]) / NumberLife;
                if (u >= 1f)
                {
                    numberStart[i] = -100f;
                    root.gameObject.SetActive(false);
                    continue;
                }
                Vector3 p = numberFrom[i] + Vector3.up * (NumberRise * u) + right * (numberSide[i] * 0.45f * u);
                Vector3 away = p - head;
                float far = away.magnitude;
                // one size on screen from 3 to 30 metres
                float scale = Mathf.Clamp(far, 3f, 30f) * 0.0005f * numberSize[i];
                if (numberCrit[i] && !photosensitive && u < 0.125f) scale *= 1f + 0.3f * (1f - u / 0.125f);
                root.position = p;
                if (far > 0.01f) root.rotation = Quaternion.LookRotation(away, Vector3.up);
                root.localScale = new Vector3(scale, scale, scale);
                Color c = numberColour[i];
                c.a = u < 0.69f ? 1f : 1f - (u - 0.69f) / 0.31f;
                numberTexts[i].color = c;
            }
        }
        if (takenRoots != null)
        {
            for (int i = 0; i < takenRoots.Length; i++)
            {
                if (takenStart[i] < -50f) continue;
                RectTransform root = takenRoots[i];
                if (root == null) continue;
                float u = (now - takenStart[i]) / NumberLife;
                if (u >= 1f)
                {
                    takenStart[i] = -100f;
                    root.gameObject.SetActive(false);
                    continue;
                }
                root.anchoredPosition = takenFrom[i] + new Vector2(0f, -60f * u);
                Color c = takenColour[i];
                c.a = u < 0.69f ? 1f : 1f - (u - 0.69f) / 0.31f;
                takenTexts[i].color = c;
            }
        }
    }
}
