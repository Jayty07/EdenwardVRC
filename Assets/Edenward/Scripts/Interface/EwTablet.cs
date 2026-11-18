using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;

/// <summary>
/// The tablet: the game's menu (design document, section 19). Eight pages on a board that opens
/// in front of the player and stays where it opened, so the player can look across it.
///
/// This first slice has three working pages. Abilities sets what the ten places of the two arms
/// hold. Character reads the test character's numbers. Settings has the four settings that
/// exist in the proving ground. The other five pages say what they will hold.
///
/// Desktop: I opens and closes it, P opens Abilities, M the map and L the quests. The mouse
/// buttons do not fire while it is open. In VR a post in the world opens it until the off-hand
/// gesture is designed.
///
/// Everything it shows is built by Edenward > Build proving ground, which fills the lists below.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTablet : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwHud ui;
    public EwTelegraphs telegraphs;
    public EwMainArmSwitch mainArmSwitch;
    [Tooltip("The combat meter's panel on the display, for the setting that hides it.")]
    public GameObject meterPanel;

    [Header("The board")]
    [Tooltip("The tablet's canvas. Shown while the tablet is open.")]
    public GameObject root;
    public Text title;
    public GameObject[] pages;
    public Image[] tabFrames;
    public Text[] tabTexts;

    [Header("Abilities page")]
    [Tooltip("The ability of each row of the list.")]
    public int[] listAbility;
    public Image[] listFrames;
    public Text[] listTags;
    [Tooltip("The ten places: five on the main arm, then five on the off arm.")]
    public Image[] placeFrames;
    public Image[] placeIcons;
    public Text detail;
    public Text note;
    public GameObject takeOff;

    [Header("The hover card: what an ability does, shown beside the row or place the pointer is on")]
    public GameObject card;
    public Image cardIcon;
    [Tooltip("A second copy of the icon that fills while the placeholder animation plays.")]
    public Image cardFill;
    public Text cardName;
    public Text cardRole;
    public Text cardWords;
    public Text cardNumbers;
    [Tooltip("The picked-up ability's icon, which follows the reticle during a drag on desktop.")]
    public Image dragGhost;

    [Header("Character and Settings pages")]
    public Text characterText;
    public Text[] settingValues;

    [Header("Desktop keys")]
    public KeyCode openKey = KeyCode.I;
    public KeyCode abilitiesKey = KeyCode.P;
    public KeyCode mapKey = KeyCode.M;
    public KeyCode questsKey = KeyCode.L;

    // what a button is
    public const int KindTab = 0;
    public const int KindAbility = 1;
    public const int KindPlace = 2;
    public const int KindTakeOff = 3;
    public const int KindSetting = 4;
    public const int KindToggle = 5;
    public const int KindClose = 6;

    public const int PageCharacter = 0;
    public const int PageAbilities = 1;
    public const int PageQuests = 4;
    public const int PageMap = 5;
    public const int PageSettings = 7;

    private const string KeyMainArm = "ew_main_arm_right";
    private const string KeyPhoto = "ew_photosensitive";
    private const string KeyMeterHidden = "ew_meter_hidden";
    private const string KeyNumbersOff = "ew_numbers_off";
    private const string KeyPlace = "ew_pg_place_";     // the proving ground's loadout, one number for each place

    private VRCPlayerApi me;
    private bool inVR;
    private bool open;
    private int page = PageAbilities;
    private int selected;                 // the ability picked up on the Abilities page, 0 for none
    private int hoverKind = -1;           // the button the pointer is on: its kind, -1 for none
    private int hoverValue = -1;
    private float hoverSince;
    private bool dragging;
    private int dragKind = -1;            // where the drag began
    private int dragValue = -1;
    private bool dragHadPick;             // an ability was already picked up when the drag began
    private string[] abWords;
    private string[] abRole;
    private string[] abShapeWords;
    private float refreshAt;
    private Vector3 baseScale;
    private string[] names;
    private string[] pageNames;
    private string[] placeKeys;
    private string[] placeNames;
    private int[] abSlot;
    private int[] abLevel;
    private int[] abFlags;
    private float[] abCost;
    private float[] abCooldown;
    private float[] abHold;
    private float[] abCast;
    private Color cream;
    private Color ink;
    private Color inkDeep;
    private Color ink3;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.122f, 0.106f, 0.133f, 1f);
        inkDeep = new Color(0.082f, 0.071f, 0.09f, 1f);
        ink3 = new Color(0.271f, 0.243f, 0.302f, 1f);
        names = EwAbilityTable.Name();
        abSlot = EwAbilityTable.Slot();
        abLevel = EwAbilityTable.Level();
        abFlags = EwAbilityTable.Flags();
        abCost = EwAbilityTable.Cost();
        abCooldown = EwAbilityTable.Cooldown();
        abHold = EwAbilityTable.Hold();
        abCast = EwAbilityTable.Cast();
        abWords = EwAbilityText.Describe();
        abRole = EwAbilityText.Role();
        abShapeWords = EwAbilityText.Shape();
        if (card != null) card.SetActive(false);
        if (dragGhost != null) dragGhost.enabled = false;
        pageNames = new string[] { "CHARACTER", "ABILITIES", "GRID", "INVENTORY", "QUESTS", "MAP", "GROUP", "SETTINGS" };
        placeKeys = new string[] { "1", "3", "5", "7", "9", "2", "4", "6", "8", "0" };
        placeNames = new string[] { "UP", "RIGHT", "LEFT", "DOWN RIGHT", "DOWN LEFT" };
        if (root != null)
        {
            baseScale = root.transform.localScale;
            root.SetActive(false);
        }
    }

    private void Update()
    {
        if (!Utilities.IsValid(me) || root == null) return;
        if (!inVR)
        {
            if (Input.GetKeyDown(openKey)) Toggle();
            else if (Input.GetKeyDown(abilitiesKey)) KeyPage(PageAbilities);
            else if (Input.GetKeyDown(mapKey)) KeyPage(PageMap);
            else if (Input.GetKeyDown(questsKey)) KeyPage(PageQuests);
        }
        if (!open) return;
        // walking away puts it down
        Vector3 away = root.transform.position - me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        if (away.sqrMagnitude > 9f)
        {
            Close();
            return;
        }
        if (Time.time >= refreshAt) Refresh();
        if (card != null && card.activeSelf) PlayCard();
        if (dragging) MoveGhost();
    }

    // ---- drag and drop ----------------------------------------------------------------------

    /// <summary>
    /// A drag began on an ability's row or on a place: that ability is picked up. Udon is not
    /// told where the pointer goes, so the drop lands on whichever place the pointer last came
    /// onto, which the hover events report.
    /// </summary>
    public void _DragStart(int kind, int value)
    {
        if (!open || page != PageAbilities) return;
        dragging = true;
        dragKind = kind;
        dragValue = value;
        dragHadPick = selected != 0;
        if (kind == KindAbility && listAbility != null && value >= 0 && value < listAbility.Length)
        {
            selected = listAbility[value];
        }
        else if (kind == KindPlace && selected == 0 && combat != null && combat.wheels != null && value >= 0 && value < combat.wheels.Length)
        {
            selected = combat.wheels[value];
        }
        ShowGhost();
        Refresh();
    }

    /// <summary>The drag was let go. Over a place, the picked-up ability goes there; anywhere else it stays picked up.</summary>
    public void _DragEnd()
    {
        if (!dragging) return;
        dragging = false;
        if (dragGhost != null) dragGhost.enabled = false;
        if (!open || page != PageAbilities) return;
        if (hoverKind == KindPlace && selected != 0)
        {
            // a press that slipped on the place it began on is a click on that place, not a move
            bool samePlace = dragKind == KindPlace && dragValue == hoverValue && !dragHadPick;
            if (!samePlace) PlaceClicked(hoverValue);
        }
        Refresh();
    }

    private void ShowGhost()
    {
        if (dragGhost == null) return;
        bool has = !inVR && ui != null && ui.icons != null && selected > 0 && selected < ui.icons.Length && ui.icons[selected] != null;
        dragGhost.enabled = has;
        if (!has) return;
        dragGhost.sprite = ui.icons[selected];
        dragGhost.color = ui.iconColours != null && selected < ui.iconColours.Length ? ui.iconColours[selected] : cream;
        MoveGhost();
    }

    /// <summary>Desktop: the reticle is the middle of the view, so the icon sits where the view's middle meets the board.</summary>
    private void MoveGhost()
    {
        if (dragGhost == null || !dragGhost.enabled || root == null) return;
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Transform board = root.transform;
        Vector3 look = head.rotation * Vector3.forward;
        float along = Vector3.Dot(look, board.forward);
        if (along < 0.001f) return;
        Vector3 hit = head.position + look * (Vector3.Dot(board.position - head.position, board.forward) / along);
        Vector3 local = board.InverseTransformPoint(hit);
        dragGhost.transform.localPosition = new Vector3(local.x + 44f, local.y - 44f, 0f);
    }

    // ---- the hover card ---------------------------------------------------------------------

    /// <summary>The pointer came onto, or left, an ability's row or a place. A repeat of the same news changes nothing.</summary>
    public void _Hover(int kind, int value, bool on)
    {
        if (on)
        {
            if (hoverKind == kind && hoverValue == value) return;
            hoverKind = kind;
            hoverValue = value;
            hoverSince = Time.time;
        }
        else
        {
            if (hoverKind != kind || hoverValue != value) return;
            hoverKind = -1;
            hoverValue = -1;
        }
        ShowCard();
    }

    private void ShowCard()
    {
        if (card == null) return;
        int ab = 0;
        Transform source = null;
        bool beside = true;
        if (open && page == PageAbilities && hoverKind == KindAbility && listAbility != null && hoverValue >= 0 && hoverValue < listAbility.Length)
        {
            ab = listAbility[hoverValue];
            if (listFrames != null && hoverValue < listFrames.Length && listFrames[hoverValue] != null) source = listFrames[hoverValue].transform;
        }
        else if (open && page == PageAbilities && hoverKind == KindPlace && combat != null && combat.wheels != null && hoverValue >= 0 && hoverValue < combat.wheels.Length)
        {
            ab = combat.wheels[hoverValue];
            if (placeFrames != null && hoverValue < placeFrames.Length && placeFrames[hoverValue] != null) source = placeFrames[hoverValue].transform;
            beside = false;
        }
        bool show = ab > 0 && ab < names.Length && source != null;
        if (card.activeSelf != show) card.SetActive(show);
        if (!show) return;

        // a row's card stands to its right; a place's card hangs under it. Both keep inside the board.
        Vector3 at = source.localPosition;
        float x = beside ? at.x + 336f : Mathf.Clamp(at.x - 170f, 248f, 1136f);
        float top = beside ? Mathf.Clamp(-at.y - 10f, 150f, 676f) : -at.y + 132f;
        card.transform.localPosition = new Vector3(x, -top, 0f);

        Color colour = cream;
        Sprite picture = null;
        if (ui != null && ui.icons != null && ab < ui.icons.Length) picture = ui.icons[ab];
        if (ui != null && ui.iconColours != null && ab < ui.iconColours.Length) colour = ui.iconColours[ab];
        if (cardIcon != null)
        {
            cardIcon.sprite = picture;
            cardIcon.color = new Color(colour.r, colour.g, colour.b, 0.3f);
            cardIcon.enabled = picture != null;
        }
        if (cardFill != null)
        {
            cardFill.sprite = picture;
            cardFill.color = colour;
            cardFill.enabled = picture != null;
        }
        if (cardName != null) cardName.text = names[ab].ToUpper();
        if (cardRole != null)
        {
            cardRole.text = abRole[ab] + (abShapeWords[ab].Length > 0 ? "   " + abShapeWords[ab] : "");
            cardRole.color = colour;
        }
        if (cardWords != null) cardWords.text = abWords[ab];
        if (cardNumbers != null)
        {
            string numbers = abCost[ab] > 0f ? "COSTS " + Mathf.RoundToInt(abCost[ab]).ToString() + " CHARGE" : "NO COST";
            numbers += "     " + (abCooldown[ab] > 0f ? abCooldown[ab].ToString("0.#") + " S COOLDOWN" : "NO COOLDOWN");
            numbers += "     LEVEL " + abLevel[ab].ToString();
            cardNumbers.text = numbers;
        }
    }

    /// <summary>
    /// The card's placeholder animation: the ability's own shape fills over 1.2 seconds, holds,
    /// and starts again. The recorded clip of the real ability goes here later.
    /// </summary>
    private void PlayCard()
    {
        if (cardFill == null) return;
        float t = (Time.time - hoverSince) % 2f;
        cardFill.fillAmount = Mathf.Clamp01(t / 1.2f);
    }

    /// <summary>A page's own key: opens the tablet on that page, or closes it when that page is already showing.</summary>
    private void KeyPage(int which)
    {
        if (open && page == which) Close();
        else Open(which);
    }

    private void Toggle()
    {
        if (open) Close();
        else Open(page);
    }

    private void Open(int which)
    {
        if (root == null || !Utilities.IsValid(me)) return;
        if (!open)
        {
            // it opens in front of the eyes and then stays there, so the player can look across it
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
            float far = inVR ? 0.9f : 1.35f;
            float size = inVR ? 0.6f : 1f;
            root.transform.SetPositionAndRotation(head.position + facing * new Vector3(0f, inVR ? -0.15f : 0.03f, far), facing);
            root.transform.localScale = baseScale * size;
            root.SetActive(true);
            open = true;
            if (combat != null) combat.uiOpen = true;
        }
        ShowPage(which);
    }

    private void Close()
    {
        open = false;
        selected = 0;
        hoverKind = -1;
        hoverValue = -1;
        dragging = false;
        if (dragGhost != null) dragGhost.enabled = false;
        if (card != null) card.SetActive(false);
        if (root != null) root.SetActive(false);
        if (combat != null) combat.uiOpen = false;
    }

    private void ShowPage(int which)
    {
        if (which < 0 || which >= 8) return;
        page = which;
        selected = 0;
        hoverKind = -1;
        hoverValue = -1;
        if (card != null) card.SetActive(false);
        if (pages != null)
        {
            for (int i = 0; i < pages.Length; i++)
            {
                if (pages[i] != null) pages[i].SetActive(i == which);
            }
        }
        if (title != null) title.text = pageNames[which];
        if (tabFrames != null)
        {
            for (int i = 0; i < tabFrames.Length; i++)
            {
                if (tabFrames[i] != null) tabFrames[i].color = i == which ? cream : inkDeep;
                if (tabTexts != null && i < tabTexts.Length && tabTexts[i] != null) tabTexts[i].color = i == which ? ink : cream;
            }
        }
        Refresh();
    }

    // ---- buttons ----------------------------------------------------------------------------

    public void _Clicked(int kind, int value)
    {
        if (kind == KindToggle)
        {
            Toggle();
            return;
        }
        if (!open) return;
        if (kind == KindClose) Close();
        else if (kind == KindTab) ShowPage(value);
        else if (kind == KindAbility) AbilityClicked(value);
        else if (kind == KindPlace) PlaceClicked(value);
        else if (kind == KindTakeOff) TakeOffClicked();
        else if (kind == KindSetting) SettingClicked(value);
    }

    private bool Locked()
    {
        return combat == null || combat._InFight();
    }

    /// <summary>Which of the ten places holds an ability, -1 for none.</summary>
    private int PlaceOf(int ab)
    {
        if (combat == null || combat.wheels == null || ab <= 0) return -1;
        for (int i = 0; i < combat.wheels.Length; i++)
        {
            if (combat.wheels[i] == ab) return i;
        }
        return -1;
    }

    private void AbilityClicked(int row)
    {
        if (listAbility == null || row < 0 || row >= listAbility.Length) return;
        int ab = listAbility[row];
        selected = selected == ab ? 0 : ab;
        Refresh();
    }

    /// <summary>
    /// With an ability picked up, a place takes it; if the ability was in another place, the two
    /// swap. With nothing picked up, a place hands over what it holds, ready to move.
    /// </summary>
    private void PlaceClicked(int index)
    {
        if (combat == null || combat.wheels == null || index < 0 || index >= combat.wheels.Length) return;
        if (index % 5 >= combat.slotsPerArm) return;
        int held = combat.wheels[index];
        if (selected == 0)
        {
            selected = held;
            Refresh();
            return;
        }
        if (Locked())
        {
            Refresh();
            return;
        }
        int from = PlaceOf(selected);
        if (from != index)
        {
            if (from >= 0) combat._SetPlace(from, held);
            combat._SetPlace(index, selected);
            SaveLoadout();
        }
        selected = 0;
        Refresh();
    }

    private void TakeOffClicked()
    {
        if (Locked()) return;
        int from = PlaceOf(selected);
        if (from >= 0)
        {
            combat._SetPlace(from, 0);
            SaveLoadout();
        }
        selected = 0;
        Refresh();
    }

    private void SettingClicked(int which)
    {
        if (which == 0)
        {
            if (combat == null) return;
            bool right = !combat._MainArmIsRight();
            combat._SetMainArm(right);
            PlayerData.SetBool(KeyMainArm, right);
            if (mainArmSwitch != null) mainArmSwitch._Refresh();
        }
        else if (which == 1)
        {
            bool on = telegraphs != null && !telegraphs.photosensitive;
            SetPhoto(on);
            PlayerData.SetBool(KeyPhoto, on);
        }
        else if (which == 2)
        {
            if (meterPanel == null) return;
            bool hidden = meterPanel.activeSelf;
            meterPanel.SetActive(!hidden);
            PlayerData.SetBool(KeyMeterHidden, hidden);
        }
        else if (which == 3)
        {
            if (ui == null) return;
            ui.showNumbers = !ui.showNumbers;
            PlayerData.SetBool(KeyNumbersOff, !ui.showNumbers);
        }
        Refresh();
    }

    private void SetPhoto(bool on)
    {
        if (telegraphs != null) telegraphs.photosensitive = on;
        if (ui != null) ui.photosensitive = on;
    }

    // ---- saving -----------------------------------------------------------------------------

    private void SaveLoadout()
    {
        if (combat == null || combat.wheels == null) return;
        for (int i = 0; i < combat.wheels.Length && i < 10; i++)
        {
            PlayerData.SetInt(KeyPlace + i.ToString(), combat.wheels[i]);
        }
    }

    /// <summary>VRChat has loaded this player's saved data: take their settings and their loadout from an earlier visit.</summary>
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        bool flag;
        if (PlayerData.TryGetBool(player, KeyPhoto, out flag)) SetPhoto(flag);
        if (meterPanel != null && PlayerData.TryGetBool(player, KeyMeterHidden, out flag)) meterPanel.SetActive(!flag);
        if (ui != null && PlayerData.TryGetBool(player, KeyNumbersOff, out flag)) ui.showNumbers = !flag;
        if (combat != null && combat.wheels != null && abSlot != null)
        {
            for (int i = 0; i < combat.wheels.Length && i < 10; i++)
            {
                int ab;
                if (!PlayerData.TryGetInt(player, KeyPlace + i.ToString(), out ab)) continue;
                // only an ability that belongs on a wheel, or nothing
                if (ab < 0 || ab >= abSlot.Length) continue;
                if (ab > 0 && abSlot[ab] != EwAbilityTable.SLOT_WHEEL) continue;
                combat._SetPlace(i, ab);
            }
        }
        if (open) Refresh();
    }

    // ---- what the pages show ----------------------------------------------------------------

    private void Refresh()
    {
        refreshAt = Time.time + 0.25f;
        if (page == PageAbilities)
        {
            ShowAbilities();
            ShowCard();
        }
        else if (page == PageCharacter) ShowCharacter();
        else if (page == PageSettings) ShowSettings();
    }

    private string PlaceWords(int index)
    {
        return (index < 5 ? "MAIN " : "OFF ") + placeKeys[index];
    }

    private void ShowAbilities()
    {
        if (combat == null || combat.wheels == null) return;
        bool locked = Locked();
        if (listAbility != null)
        {
            for (int row = 0; row < listAbility.Length; row++)
            {
                int ab = listAbility[row];
                int where = PlaceOf(ab);
                if (listTags != null && row < listTags.Length && listTags[row] != null) listTags[row].text = where < 0 ? "" : PlaceWords(where);
                if (listFrames != null && row < listFrames.Length && listFrames[row] != null) listFrames[row].color = (ab == selected) ? cream : ink3;
            }
        }
        if (placeFrames != null)
        {
            for (int i = 0; i < placeFrames.Length && i < combat.wheels.Length; i++)
            {
                int ab = combat.wheels[i];
                bool has = ui != null && ui.icons != null && ab > 0 && ab < ui.icons.Length && ui.icons[ab] != null;
                if (placeIcons != null && i < placeIcons.Length && placeIcons[i] != null)
                {
                    placeIcons[i].enabled = has;
                    if (has)
                    {
                        placeIcons[i].sprite = ui.icons[ab];
                        placeIcons[i].color = ui.iconColours != null && ab < ui.iconColours.Length ? ui.iconColours[ab] : cream;
                    }
                }
                if (placeFrames[i] != null) placeFrames[i].color = (selected != 0 && ab == selected) ? cream : ink3;
            }
        }
        if (detail != null)
        {
            if (selected <= 0 || selected >= names.Length)
            {
                detail.text = "DRAG AN ABILITY ONTO A PLACE, OR CLICK IT AND THEN THE PLACE.\nDRAG OR CLICK A PLACE TO MOVE WHAT IT HOLDS.\nHOLD THE POINTER ON AN ABILITY TO SEE WHAT IT DOES.";
            }
            else
            {
                int ab = selected;
                string words = names[ab].ToUpper();
                int where = PlaceOf(ab);
                words += where < 0 ? "\nNOT ON AN ARM" : "\nON THE " + (where < 5 ? "MAIN" : "OFF") + " ARM: KEY " + placeKeys[where] + ", " + placeNames[where % 5] + " ON THE WHEEL";
                string kind = "DAMAGE";
                if ((abFlags[ab] & EwAbilityTable.FLAG_HEAL) != 0) kind = "HEALING";
                else if ((abFlags[ab] & EwAbilityTable.FLAG_INTERRUPT) != 0) kind = "CONTROL: INTERRUPTS";
                else if ((abFlags[ab] & EwAbilityTable.FLAG_TOGGLE) != 0) kind = "SWITCHES ON AND OFF";
                words += "\n" + kind;
                words += "\nCHARGE " + Mathf.RoundToInt(abCost[ab]).ToString() + "     COOLDOWN " + abCooldown[ab].ToString("0.#") + " S";
                if (abHold[ab] > 0f) words += "\nHOLD FOR UP TO " + abHold[ab].ToString("0.#") + " S";
                else if (abCast[ab] > 0f) words += "\nCAST " + abCast[ab].ToString("0.#") + " S";
                else words += "\nINSTANT";
                words += "\nUNLOCKS AT LEVEL " + abLevel[ab].ToString();
                detail.text = words;
            }
        }
        if (note != null)
        {
            note.text = locked ? "IN COMBAT: THE ACTION SET IS LOCKED UNTIL THE FIGHT ENDS."
                : "MAIN ARM: KEYS 1, 3, 5, 7, 9.  OFF ARM: KEYS 2, 4, 6, 8, 0.\nIN VR EACH ARM'S FIVE PLACES ARE ITS WHEEL.";
            note.color = locked ? new Color(1f, 0.769f, 0.18f, 1f) : new Color(0.725f, 0.69f, 0.635f, 1f);
        }
        if (takeOff != null)
        {
            bool show = !locked && selected > 0 && PlaceOf(selected) >= 0;
            if (takeOff.activeSelf != show) takeOff.SetActive(show);
        }
    }

    private void ShowCharacter()
    {
        if (characterText == null || combat == null) return;
        string words = "GUNSLINGER, LEVEL " + combat.level.ToString();
        words += "\n\nHEALTH              " + Mathf.RoundToInt(combat.maxHealth).ToString();
        words += "\nWEAPON DAMAGE       " + Mathf.RoundToInt(combat.weaponDamage).ToString();
        words += "\nPOWER               " + Mathf.RoundToInt(combat.power).ToString();
        words += "\nPRECISION           " + Mathf.RoundToInt(combat.precision).ToString();
        words += "\nTEMPO               " + Mathf.RoundToInt(combat.tempo).ToString();
        words += "\nFLOW                " + Mathf.RoundToInt(combat.flow).ToString();
        words += "\nARMOR               " + Mathf.RoundToInt(combat.armor).ToString();
        words += "\n\nMAIN ARM            " + (combat._MainArmIsRight() ? "RIGHT" : "LEFT");
        words += "\nWEAPON ATTACK       QUICK DRAW";
        words += "\nMOBILITY            " + names[combat.mobility].ToUpper();
        words += "\nSIGNATURE           " + names[combat.signature].ToUpper();
        characterText.text = words;
    }

    private void ShowSettings()
    {
        if (settingValues == null || settingValues.Length < 4) return;
        if (settingValues[0] != null) settingValues[0].text = combat != null && !combat._MainArmIsRight() ? "LEFT" : "RIGHT";
        if (settingValues[1] != null) settingValues[1].text = telegraphs != null && telegraphs.photosensitive ? "ON" : "OFF";
        if (settingValues[2] != null) settingValues[2].text = meterPanel != null && !meterPanel.activeSelf ? "HIDDEN" : "SHOWN";
        if (settingValues[3] != null) settingValues[3].text = ui != null && !ui.showNumbers ? "OFF" : "ON";
    }
}
