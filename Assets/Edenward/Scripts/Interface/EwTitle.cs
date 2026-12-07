using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

/// <summary>
/// The title area (code drop 46): the printing bay a player joins in, and the way from it into the world.
///
/// The title board shows the game's name and one button, CONTINUE. That leads to the three save slots.
/// A slot with a character offers PLAY, and picking it asks "Enter the world as ...?" before anything
/// moves. Confirmed, the view fades to black, the character's gear, build, quests and levels come back,
/// and the player is put where the character belongs: the stop of the starting battlefield it had
/// reached, or the Landing's stand-in, the proving ground. An empty slot offers CREATE CHARACTER: the
/// opening cinematic plays, with its own Skip button and jump twice to skip, and ends at the creation
/// screen, where a faction, an origin and a class are picked before the gate to the battlefield, or the
/// skip for an account that has finished it once (design document, sections 7 and 14).
///
/// Everything here is local to the player. Until a character is in the world the display is put away,
/// the tablet stays shut and nothing fires. The boards' buttons are EwTitleButton posts, used with the
/// hand or the mouse like any other post in the world.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTitle : UdonSharpBehaviour
{
    [Header("Parts, set by Edenward > Build proving ground")]
    public EwCharacters characters;
    public EwCombat combat;
    public EwHud ui;
    public EwTablet tablet;
    public EwLevels levels;
    public EwInventory inventory;
    public EwStartZone start;
    [Tooltip("The opening cinematic. Empty when it has not been built: creating a character then goes straight to the creation screen.")]
    public EwCinePlayer cine;
    [Tooltip("Where a joiner stands, facing the title board.")]
    public Transform titleSpot;
    [Tooltip("Where the cinematic leaves the player: in front of the creation screen.")]
    public Transform creationSpot;
    [Tooltip("Where a character that has finished the starting battlefield enters the world. The proving ground stands in for the Landing.")]
    public Transform landingSpot;
    [Tooltip("The black sphere that fades the view.")]
    public GameObject blind;

    [Header("The title board")]
    public GameObject panelTitle;
    public GameObject panelSlots;
    public GameObject panelConfirm;
    public Text statusText;
    public Text versionText;
    public Text[] slotTitles;
    public Text[] slotLines;
    public Text[] slotActions;
    public Image[] slotCrests;
    public Sprite[] crests;
    public Text confirmText;

    [Header("The creation screen")]
    public GameObject panelCreate;
    public Text createStep;
    public Text createChoice;
    public GameObject[] cards;
    public Text[] cardTitles;
    public Text[] cardWords;
    public Image[] cardCrests;
    public GameObject gateButton;
    public GameObject skipButton;
    public Text gateText;

    // what the buttons send
    public const int PressContinue = 0;
    public const int PressBackToTitle = 1;
    public const int PressSlot = 10;          // + the slot
    public const int PressEnter = 20;
    public const int PressBackToSlots = 21;
    public const int PressCard = 30;          // + the card
    public const int PressGate = 60;
    public const int PressSkip = 61;
    public const int PressCreateBack = 62;

    private const int Boot = 0;
    private const int Title = 1;
    private const int Slots = 2;
    private const int Confirm = 3;
    private const int Leaving = 4;            // fading to black, with something to do in the dark
    private const int Cinematic = 5;
    private const int Creation = 6;
    private const int World = 7;

    private const int ThenPlay = 1;           // the picked character's save comes back, then it is placed
    private const int ThenCinematic = 2;
    private const int ThenPlace = 3;          // the character in play is placed again
    private const int ThenCreated = 4;

    private bool started;
    private VRCPlayerApi me;
    private int state = Boot;
    private int then;
    private int chosen = -1;                  // the slot picked to play
    private int creating = -1;                // the slot being filled
    private int step;                         // 0 faction, 1 origin, 2 class, 3 the gate
    private int faction;
    private int origin;
    private int cls = -1;
    private bool skipping;
    private float bootAt;
    private bool placed;
    private float cineAt;
    private bool cineSeen;

    private Transform blindT;
    private Material blindMaterial;
    private float blindAlpha;
    private float blindFrom;
    private float blindTo;
    private float blindStart;
    private float blindSpan;
    private bool blindOn;
    private Vector3 blindPin;
    private int blindPinFrame = -1;

    private string[] classWords;

    private void Start()
    {
        started = true;
        me = Networking.LocalPlayer;
        classWords = new string[]
        {
            "Two pistols, one in each hand. Ranged damage at any distance, and Mending Rounds turn the same shots into heals for allies.",
            "A chain-greatsword and an arm cannon. Swing for real. The tank: Hold the Line draws the enemy and a raised blade guards.",
            "A cone of light from each hand. The healer, who keeps a group standing and still fights well alone."
        };
        if (blind != null)
        {
            blindT = blind.transform;
            MeshRenderer r = blind.GetComponent<MeshRenderer>();
            if (r != null) blindMaterial = r.material;
            blind.SetActive(false);
        }
        bootAt = Time.time + 0.4f;
        Hold(true);
        Show();
    }

    /// <summary>At the title nothing fires, no weapon shows, the display is away and the tablet stays shut.</summary>
    private void Hold(bool on)
    {
        if (combat != null)
        {
            if (on) combat._SetHands(true, false);
            else combat._SetHands(false, combat.unarmed);
        }
        if (ui != null) ui._Veil(on);
        if (tablet != null)
        {
            if (on) tablet._Close();
            tablet.sealedShut = on;
        }
    }

    private void Update()
    {
        if (!started || !Utilities.IsValid(me)) return;
        float now = Time.time;
        if (!placed && now >= bootAt)
        {
            // the world's spawn should already be here; this covers a scene whose spawn was left elsewhere
            placed = true;
            if (titleSpot != null && state <= Title && (me.GetPosition() - titleSpot.position).sqrMagnitude > 36f) Move(titleSpot);
            Hold(true);                     // again, now that every other script has started
        }
        if (state == Boot && characters != null && characters._Ready())
        {
            state = Title;
            Show();
        }
        if (state == Leaving && !blindOn && blindAlpha >= 0.99f) Dark();
        if (state == Cinematic)
        {
            // the cinematic tells this script when it ends; this is for one that never began
            if (cine != null && cine._Busy()) cineSeen = true;
            else if (cineSeen || now > cineAt + 3f) ToCreation();
        }
    }

    // =====================================================================================
    // the buttons
    // =====================================================================================

    public void _Press(int value)
    {
        if (!started) return;
        if (state == Title && value == PressContinue)
        {
            state = Slots;
        }
        else if (state == Slots && value == PressBackToTitle)
        {
            state = Title;
        }
        else if (state == Slots && value >= PressSlot && value < PressSlot + 3)
        {
            int s = value - PressSlot;
            if (characters == null) return;
            if (characters._Deleted(s))
            {
                Status("That character was deleted. Play another and bring it back at the character board");
                return;
            }
            if (characters._InUse(s))
            {
                chosen = s;
                state = Confirm;
            }
            else
            {
                // an empty slot: the opening cinematic, then the creation screen
                creating = s;
                step = 0;
                faction = 0;
                origin = 0;
                cls = -1;
                Leave(ThenCinematic);
            }
        }
        else if (state == Confirm && value == PressBackToSlots)
        {
            state = Slots;
        }
        else if (state == Confirm && value == PressEnter)
        {
            Leave(ThenPlay);
        }
        else if (state == Creation)
        {
            PressCreation(value);
        }
        Show();
    }

    private void PressCreation(int value)
    {
        if (value >= PressCard && value < PressCard + 3)
        {
            int card = value - PressCard;
            if (step == 0 && card < 2)
            {
                faction = card + 1;
                step = 1;
            }
            else if (step == 1)
            {
                origin = (faction == EwSave.FACTION_ASHCLOAK ? 3 : 0) + card + 1;
                step = 2;
            }
            else if (step == 2)
            {
                cls = card;             // the three Release 1 classes are the first three
                step = 3;
            }
        }
        else if (value == PressCreateBack)
        {
            if (step > 0) step--;
            else
            {
                // out of the creation screen: back to the title board with nothing made
                creating = -1;
                state = Leaving;
                then = 0;
                FadeTo(1f, EwTuning.TITLE_FADE_OUT);
            }
        }
        else if ((value == PressGate || value == PressSkip) && step == 3)
        {
            if (characters == null || creating < 0) return;
            if (value == PressSkip && !characters._AccountFinished()) return;
            skipping = value == PressSkip;
            Leave(ThenCreated);
        }
    }

    // =====================================================================================
    // fades and what happens in the dark
    // =====================================================================================

    private void Leave(int what)
    {
        then = what;
        state = Leaving;
        FadeTo(1f, EwTuning.TITLE_FADE_OUT);
    }

    /// <summary>The view is black: do what was waiting for it.</summary>
    private void Dark()
    {
        int what = then;
        then = 0;
        if (what == ThenCinematic)
        {
            state = Cinematic;
            cineAt = Time.time;
            cineSeen = false;
            if (cine != null)
            {
                cine.returnPoint = creationSpot;
                cine._Play();
            }
            else ToCreation();
            return;
        }
        if (what == ThenPlay)
        {
            if (characters != null) characters._Play(chosen);
            Place();
            return;
        }
        if (what == ThenCreated)
        {
            bool made = characters != null && characters._Create(creating, faction, origin, cls);
            creating = -1;
            if (!made)
            {
                state = Slots;
                Move(titleSpot);
                FadeTo(0f, EwTuning.TITLE_FADE_IN);
                Status("That slot could not be filled. Pick another");
                Show();
                return;
            }
            if (skipping && start != null) start._Skip();
            skipping = false;
            Place();
            return;
        }
        if (what == ThenPlace)
        {
            Place();
            return;
        }
        // nothing waiting: back to the title board
        state = Title;
        Move(titleSpot);
        FadeTo(0f, EwTuning.TITLE_FADE_IN);
        Show();
    }

    /// <summary>Puts the character in play where it belongs and lets the game go.</summary>
    private void Place()
    {
        state = World;
        Show();
        Hold(false);
        int s = characters != null ? characters._Slot() : 0;
        if (start != null && characters != null && !characters._Finished(s))
        {
            start._Enter();                 // the stop it had reached, with its quest and its empty or full hands
        }
        else
        {
            if (start != null) start._Leave();
            Move(landingSpot);
        }
        FadeTo(0f, EwTuning.TITLE_FADE_IN);
    }

    /// <summary>
    /// From the tablet's character board, the battlefield's gate and the test post: the character in play
    /// goes where it belongs, through a fade.
    /// </summary>
    public void _Arrive()
    {
        if (!started || state == Leaving) return;
        Leave(ThenPlace);
    }

    /// <summary>Whether a character is in the world, and not at the title area or in a fade from it.</summary>
    public bool _InWorld()
    {
        return state == World;
    }

    public void _OnCinematicStart()
    {
        if (state != Cinematic) return;
        cineSeen = true;
        // the cinematic has its own darkness now; this one can go
        FadeTo(0f, 0f);
    }

    public void _OnCinematicEnd()
    {
        if (state != Cinematic) return;
        ToCreation();
    }

    private void ToCreation()
    {
        if (cine != null) cine.returnPoint = null;
        state = Creation;
        step = 0;
        Move(creationSpot);
        if (blindAlpha > 0f) FadeTo(0f, EwTuning.TITLE_FADE_IN);
        Show();
    }

    /// <summary>The game's own Respawn button leads to the title area: a character in the world goes back where it belongs.</summary>
    public override void OnPlayerRespawn(VRCPlayerApi player)
    {
        if (!started || !Utilities.IsValid(player) || !player.isLocal) return;
        if (state == World) Leave(ThenPlace);
        else if (state == Creation) Move(creationSpot);
    }

    /// <summary>Moves the player, keeping any fade over their eyes through the move.</summary>
    public void _Move(Transform spot)
    {
        Move(spot);
    }

    private void Move(Transform spot)
    {
        if (spot == null || !Utilities.IsValid(me)) return;
        me.SetVelocity(Vector3.zero);
        Pin(spot.position);
        me.TeleportTo(spot.position, spot.rotation);
    }

    private void FadeTo(float to, float seconds)
    {
        if (blind == null)
        {
            blindAlpha = to;
            blindOn = false;
            return;
        }
        blindFrom = blindAlpha;
        blindTo = to;
        blindStart = Time.time;
        blindSpan = seconds;
        blindOn = true;
        blind.SetActive(true);
        if (seconds <= 0f) SetBlind(to);
        Follow();
    }

    private void SetBlind(float alpha)
    {
        blindAlpha = alpha;
        if (blindMaterial != null) blindMaterial.color = new Color(0f, 0f, 0f, alpha);
    }

    /// <summary>A teleport takes a frame or two to reach the head: until then the darkness waits where the head will be.</summary>
    private void Pin(Vector3 goingTo)
    {
        if (blindT == null || !Utilities.IsValid(me)) return;
        Vector3 head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        blindPin = goingTo + (head - me.GetPosition());
        blindPinFrame = Time.frameCount + 2;
        blindT.position = blindPin;
    }

    private void Follow()
    {
        if (blindT == null || !Utilities.IsValid(me)) return;
        if (Time.frameCount <= blindPinFrame)
        {
            blindT.position = blindPin;
            return;
        }
        blindT.position = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
    }

    public override void PostLateUpdate()
    {
        if (!blindOn && blindAlpha <= 0f) return;
        Follow();
        if (!blindOn) return;
        float u = blindSpan > 0f ? Mathf.Clamp01((Time.time - blindStart) / blindSpan) : 1f;
        SetBlind(Mathf.Lerp(blindFrom, blindTo, u));
        if (u >= 1f)
        {
            blindOn = false;
            if (blindTo <= 0f && blind != null) blind.SetActive(false);
        }
    }

    // =====================================================================================
    // the boards
    // =====================================================================================

    private void Status(string words)
    {
        if (statusText != null) statusText.text = words;
    }

    private void Show()
    {
        if (panelTitle != null) panelTitle.SetActive(state == Boot || state == Title);
        if (panelSlots != null) panelSlots.SetActive(state == Slots);
        if (panelConfirm != null) panelConfirm.SetActive(state == Confirm);
        if (panelCreate != null) panelCreate.SetActive(state == Creation);
        if (versionText != null) versionText.text = "PROVING GROUND BUILD " + EwTablet.Version.ToString();
        if (state == Boot) Status("Reading your saves...");
        else if (state == Title) Status("");
        else if (state == Slots) Status("Three characters to an account. Each keeps its own gear, build and quests.");
        if (state == Slots) ShowSlots();
        else if (state == Confirm) ShowConfirm();
        else if (state == Creation) ShowCreation();
    }

    private string Proper(string upper)
    {
        if (upper == null || upper.Length == 0) return "";
        return upper.Substring(0, 1) + upper.Substring(1).ToLower();
    }

    private string Who(int s)
    {
        if (characters == null) return "";
        return characters._Describe(s).ToUpper() + ", LEVEL " + characters._LevelOf(s).ToString();
    }

    private void ShowSlots()
    {
        if (characters == null || slotTitles == null) return;
        for (int s = 0; s < 3 && s < slotTitles.Length; s++)
        {
            bool used = characters._InUse(s);
            bool gone = characters._Deleted(s);
            int fac = characters._FactionOf(s);
            if (slotTitles[s] != null) slotTitles[s].text = used ? Who(s) : "EMPTY SLOT";
            if (slotLines != null && s < slotLines.Length && slotLines[s] != null)
            {
                string line = "";
                if (gone) line = "Deleted. It can be brought back at the character board";
                else if (used) line = (fac == EwSave.FACTION_ASHCLOAK ? "The Ashcloak" : "The Outlaws") + (characters._Finished(s) ? ", in the Landing" : ", on the starting battlefield");
                else line = "A new Arrival starts with the opening cinematic";
                slotLines[s].text = line;
            }
            if (slotActions != null && s < slotActions.Length && slotActions[s] != null)
                slotActions[s].text = gone ? "DELETED" : (used ? "PLAY" : "CREATE CHARACTER");
            if (slotCrests != null && s < slotCrests.Length && slotCrests[s] != null)
            {
                bool show = used && crests != null && fac >= 1 && fac <= crests.Length;
                slotCrests[s].enabled = show;
                if (show) slotCrests[s].sprite = crests[fac - 1];
            }
        }
    }

    private void ShowConfirm()
    {
        if (confirmText == null || characters == null) return;
        confirmText.text = "Enter the world as\n" + Who(chosen) + "?";
    }

    private void ShowCreation()
    {
        string[] classNames = EwClassData.Name();
        string[] weapons = EwClassData.Weapon();
        if (createStep != null)
        {
            createStep.text = step == 0 ? "CHOOSE A FACTION" : (step == 1 ? "CHOOSE AN ORIGIN" : (step == 2 ? "CHOOSE A CLASS" : "READY"));
        }
        if (createChoice != null)
        {
            string picked = "";
            if (faction > 0) picked = faction == EwSave.FACTION_ASHCLOAK ? "The Ashcloak" : "The Outlaws";
            if (origin > 0 && characters != null) picked += "  /  " + characters._OriginName(origin);
            if (cls >= 0 && step == 3) picked += "  /  " + Proper(classNames[cls]);
            createChoice.text = picked;
        }
        for (int c = 0; cards != null && c < cards.Length; c++)
        {
            bool on = (step == 0 && c < 2) || step == 1 || step == 2;
            if (cards[c] != null) cards[c].SetActive(on);
            if (!on) continue;
            string title = "";
            string words = "";
            int crest = -1;
            if (step == 0)
            {
                title = c == 0 ? "THE OUTLAWS" : "THE ASHCLOAK";
                words = characters != null ? characters._FactionWords(c + 1) : "";
                crest = c;
            }
            else if (step == 1)
            {
                int o = (faction == EwSave.FACTION_ASHCLOAK ? 3 : 0) + c + 1;
                title = characters != null ? characters._OriginName(o).ToUpper() : "";
                words = characters != null ? characters._OriginWords(o) : "";
                crest = faction - 1;
            }
            else
            {
                title = classNames[c];
                words = classWords[c] + "\nWeapon: " + weapons[c].ToLower() + ".";
            }
            if (cardTitles != null && c < cardTitles.Length && cardTitles[c] != null) cardTitles[c].text = title;
            if (cardWords != null && c < cardWords.Length && cardWords[c] != null) cardWords[c].text = words;
            if (cardCrests != null && c < cardCrests.Length && cardCrests[c] != null)
            {
                bool show = crest >= 0 && crests != null && crest < crests.Length;
                cardCrests[c].enabled = show;
                if (show) cardCrests[c].sprite = crests[crest];
            }
        }
        bool ready = step == 3;
        if (gateButton != null) gateButton.SetActive(ready);
        if (gateText != null) gateText.text = "TAKE THE GATE TO THE BATTLEFIELD";
        // the skip is for an account that has finished the starting battlefield once (section 14)
        if (skipButton != null) skipButton.SetActive(ready && characters != null && characters._AccountFinished());
        if (ready) Status("The gate leads to the starting battlefield: about 25 minutes, levels 1 to 3.");
        else Status("");
    }
}
