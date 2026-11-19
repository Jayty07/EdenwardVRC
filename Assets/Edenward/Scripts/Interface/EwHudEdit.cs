using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.Persistence;
using VRC.Udon.Common;

/// <summary>
/// Edit mode for the desktop display (design document, section 19, "Edit mode"). It opens from the
/// tablet's Settings page.
///
/// While it is open the display stops following the view and the player stands still, so looking
/// round moves the reticle across the display. Holding the left mouse button on a part drags it.
/// A click on a part opens its menu: size from 70% to 140%, shown or hidden, and reset. The bar along
/// the top keeps three presets, saves the layout to the one picked, resets the layout and closes
/// edit mode. The layout and the presets are saved with VRChat's player data, which belongs to the
/// account, so every character shares them.
///
/// In VR it works the same way with the main hand: point it at the display, which stays where it
/// is, and pull its trigger. A dot shows where the hand points. The bar also sets where the
/// display sits: on the body (in front of the chest, with the party on the off-hand's wrist) or
/// on the head (in front of the eyes, following the view). VR keeps its own layout and presets.
/// Each part's own anchor, on a hand, the head or the body, comes later.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwHudEdit : UdonSharpBehaviour
{
    public EwCombat combat;
    [Tooltip("The display, which shows the raid bar while edit mode is open so it can be placed.")]
    public EwHud ui;
    [Tooltip("The display's canvas.")]
    public RectTransform canvasRect;
    [Tooltip("The bar along the top, the hint and the part menu: shown only in edit mode.")]
    public GameObject editUi;
    public RectTransform editRect;

    [Header("The parts")]
    public RectTransform[] parts;
    [Tooltip("Half of each part's box, in the display's units, at 100%.")]
    public Vector2[] partHalf;
    public string[] partNames;
    public GameObject[] partFrames;
    [Tooltip("Four edges for each part, part by part.")]
    public Image[] partEdges;
    public Text[] partLabels;

    [Header("The buttons: each one's box, what it does and which one")]
    public RectTransform[] hotSpots;
    public int[] hotKinds;
    public int[] hotValues;

    [Header("The part menu")]
    public GameObject menu;
    public Text menuTitle;
    public Text sizeText;
    public Image smallerBack;
    public Image largerBack;
    public Image shownBack;
    public Text shownText;
    public Image hiddenBack;
    public Text hiddenText;

    [Header("The bar along the top")]
    public Image[] presetBacks;
    public Text[] presetTexts;
    [Tooltip("The hint in the bar, which says how to use edit mode on this platform.")]
    public Text hintText;
    [Header("VR")]
    [Tooltip("The dot where the main hand points.")]
    public RectTransform pointerDot;
    [Tooltip("The BODY and HEAD buttons, shown in VR only.")]
    public GameObject layoutButtons;
    public Image[] layoutBacks;
    public Text[] layoutTexts;

    public const int KindPreset = 0;
    public const int KindSave = 1;
    public const int KindResetAll = 2;
    public const int KindDone = 3;
    public const int KindSmaller = 4;
    public const int KindLarger = 5;
    public const int KindShown = 6;
    public const int KindHidden = 7;
    public const int KindResetPart = 8;
    public const int KindLayout = 9;

    private const string DesktopKey = "ew_hud_";
    private const string VrKey = "ew_hudvr_";          // VR keeps a layout of its own
    private const string LayoutKey = "ew_set_layout";  // the Settings page's starting layout
    private const float MenuWidth = 372f;
    private const float MenuHeight = 220f;

    private VRCPlayerApi me;
    private string Key = "ew_hud_";
    private bool inVR;
    private bool ready;
    private bool restoreWaiting;      // VRChat delivered the saved layout before Start
    private bool editing;
    private int selected = -1;
    private int preset;
    private Vector2[] defaults;
    private float[] sizes;
    private bool[] hidden;

    private bool pressed;
    private int pressHot = -1;
    private int dragPart = -1;
    private bool moved;
    private Vector3 startLocal;
    private Vector3 startPointer;
    private Vector3 hit;              // where the middle of the view meets the display, in the world
    private bool hitOk;

    private Color cream;
    private Color ink;
    private Color ink2;
    private Color mute;
    private Color gold;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        Key = inVR ? VrKey : DesktopKey;
        if (layoutButtons != null) layoutButtons.SetActive(inVR);
        if (pointerDot != null) pointerDot.gameObject.SetActive(false);
        if (hintText != null && inVR)
        {
            // the hint makes room for the BODY and HEAD buttons
            hintText.text = "POINT WITH YOUR MAIN HAND AND PULL ITS TRIGGER. HOLD IT ON A PART TO MOVE IT.";
            hintText.rectTransform.sizeDelta = new Vector2(310f, hintText.rectTransform.sizeDelta.y);
        }
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.122f, 0.106f, 0.133f, 1f);
        ink2 = new Color(0.173f, 0.153f, 0.192f, 1f);
        mute = new Color(0.725f, 0.69f, 0.635f, 1f);
        gold = new Color(1f, 0.769f, 0.18f, 1f);
        int count = parts != null ? parts.Length : 0;
        defaults = new Vector2[count];
        sizes = new float[count];
        hidden = new bool[count];
        for (int i = 0; i < count; i++)
        {
            if (parts[i] != null) defaults[i] = parts[i].anchoredPosition;
            sizes[i] = 1f;
        }
        ShowFrames(false);
        if (editUi != null) editUi.SetActive(false);
        ready = true;
        if (restoreWaiting) Restore();
    }

    /// <summary>Whether edit mode is open. The tablet ignores its keys while it is.</summary>
    public bool _IsEditing()
    {
        return editing;
    }

    // ---- opening and closing ----------------------------------------------------------------

    /// <summary>From the tablet's Settings page.</summary>
    public void _Begin()
    {
        if (!ready || editing || !Utilities.IsValid(me)) return;
        editing = true;
        selected = -1;
        pressed = false;
        if (combat != null)
        {
            combat.uiOpen = true;
            combat.hudFrozen = true;
        }
        me.Immobilize(true);
        // every part shows in edit mode, a hidden one too, so it can be shown again
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null) parts[i].gameObject.SetActive(true);
        }
        ShowFrames(true);
        if (editUi != null) editUi.SetActive(true);
        if (ui != null) ui._EditPreview(true);
        Refresh();
    }

    private void End()
    {
        editing = false;
        pressed = false;
        dragPart = -1;
        if (combat != null)
        {
            combat.uiOpen = false;
            combat.hudFrozen = false;
        }
        if (Utilities.IsValid(me)) me.Immobilize(false);
        ShowFrames(false);
        if (editUi != null) editUi.SetActive(false);
        if (pointerDot != null) pointerDot.gameObject.SetActive(false);
        if (ui != null) ui._EditPreview(false);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null) parts[i].gameObject.SetActive(!hidden[i]);
        }
        SaveLive();
    }

    private void ShowFrames(bool on)
    {
        if (partFrames == null) return;
        for (int i = 0; i < partFrames.Length; i++)
        {
            if (partFrames[i] != null) partFrames[i].SetActive(on);
        }
    }

    // ---- the pointer ------------------------------------------------------------------------

    private void Update()
    {
        if (!editing || !Utilities.IsValid(me)) return;
        FindPointer();
        if (!inVR && Input.GetMouseButtonDown(0)) Down();
        if (pressed && dragPart >= 0) Drag();
        if (!inVR && Input.GetMouseButtonUp(0)) Up();
        PlaceMenu();
        ShowDot();
    }

    /// <summary>VR: the main hand's trigger presses and lets go, as the left mouse button does on desktop.</summary>
    public override void InputUse(bool value, UdonInputEventArgs args)
    {
        if (!editing || !inVR || combat == null) return;
        if (!combat._IsMainHand(args.handType == HandType.RIGHT)) return;
        FindPointer();
        if (value) Down();
        else Up();
    }

    /// <summary>VR: a dot on the display where the main hand points.</summary>
    private void ShowDot()
    {
        if (pointerDot == null || !inVR) return;
        bool on = hitOk && editRect != null;
        if (pointerDot.gameObject.activeSelf != on) pointerDot.gameObject.SetActive(on);
        if (!on) return;
        Vector3 local = editRect.InverseTransformPoint(hit);
        pointerDot.localPosition = new Vector3(local.x, local.y, 0f);
    }

    /// <summary>
    /// Where the pointer meets the display's plane. On desktop it is the middle of the view; in VR
    /// it is the main hand's aim.
    /// </summary>
    private void FindPointer()
    {
        hitOk = false;
        if (canvasRect == null) return;
        Vector3 from;
        Vector3 look;
        if (inVR && combat != null)
        {
            from = combat._AimFromArm(0);
            look = combat._AimWayArm(0);
        }
        else
        {
            VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            from = head.position;
            look = head.rotation * Vector3.forward;
        }
        Vector3 normal = canvasRect.forward;
        float along = Vector3.Dot(look, normal);
        if (along < 0.001f) return;
        hit = from + look * (Vector3.Dot(canvasRect.position - from, normal) / along);
        hitOk = true;
    }

    /// <summary>The button under the reticle, -1 for none. A button's box is placed by its top left corner.</summary>
    private int HotAt()
    {
        if (!hitOk || hotSpots == null || editRect == null) return -1;
        Vector3 p = editRect.InverseTransformPoint(hit);
        for (int i = hotSpots.Length - 1; i >= 0; i--)
        {
            RectTransform spot = hotSpots[i];
            if (spot == null || !spot.gameObject.activeInHierarchy) continue;
            Vector3 corner = editRect.InverseTransformPoint(spot.position);
            Vector2 size = spot.sizeDelta;
            if (p.x >= corner.x && p.x <= corner.x + size.x && p.y <= corner.y && p.y >= corner.y - size.y) return i;
        }
        return -1;
    }

    /// <summary>The part under the reticle, -1 for none. A part turns about its middle.</summary>
    private int PartAt()
    {
        if (!hitOk) return -1;
        for (int i = parts.Length - 1; i >= 0; i--)
        {
            if (parts[i] == null) continue;
            Vector3 local = parts[i].InverseTransformPoint(hit);
            if (Mathf.Abs(local.x) <= partHalf[i].x && Mathf.Abs(local.y) <= partHalf[i].y) return i;
        }
        return -1;
    }

    private void Down()
    {
        pressed = true;
        moved = false;
        dragPart = -1;
        pressHot = HotAt();
        if (pressHot >= 0) return;
        int part = PartAt();
        selected = part;
        if (part >= 0)
        {
            dragPart = part;
            startLocal = parts[part].localPosition;
            startPointer = canvasRect.InverseTransformPoint(hit);
        }
        Refresh();
    }

    /// <summary>The part follows the reticle, and keeps its middle on the display.</summary>
    private void Drag()
    {
        if (!hitOk) return;
        Vector3 now = canvasRect.InverseTransformPoint(hit);
        Vector3 delta = now - startPointer;
        if (delta.sqrMagnitude > 36f) moved = true;
        Vector2 half = canvasRect.sizeDelta * 0.5f;
        float x = Mathf.Clamp(startLocal.x + delta.x, -half.x + 20f, half.x - 20f);
        float y = Mathf.Clamp(startLocal.y + delta.y, -half.y + 20f, half.y - 20f);
        parts[dragPart].localPosition = new Vector3(x, y, startLocal.z);
    }

    private void Up()
    {
        if (!pressed) return;
        pressed = false;
        if (pressHot >= 0 && HotAt() == pressHot) Act(hotKinds[pressHot], hotValues[pressHot]);
        pressHot = -1;
        if (dragPart >= 0 && moved) SaveLive();
        dragPart = -1;
        Refresh();
    }

    // ---- what the buttons do ----------------------------------------------------------------

    private void Act(int kind, int value)
    {
        if (kind == KindDone)
        {
            End();
            return;
        }
        if (kind == KindPreset)
        {
            preset = value;
            if (!LoadSet("p" + value.ToString() + "_")) ResetAll();
            SaveLive();
        }
        else if (kind == KindSave) SaveSet("p" + preset.ToString() + "_", true);
        else if (kind == KindLayout)
        {
            // VR: the display on the body or the head; the Settings page's starting layout says the same
            if (combat != null) combat._SetVRLayout(value);
            PlayerData.SetInt(LayoutKey, value);
        }
        else if (kind == KindResetAll)
        {
            ResetAll();
            SaveLive();
        }
        else if (selected >= 0)
        {
            if (kind == KindSmaller) SetSize(selected, sizes[selected] - 0.1f);
            else if (kind == KindLarger) SetSize(selected, sizes[selected] + 0.1f);
            else if (kind == KindShown) hidden[selected] = false;
            else if (kind == KindHidden) hidden[selected] = true;
            else if (kind == KindResetPart) ResetPart(selected);
            SaveLive();
        }
    }

    private void SetSize(int i, float size)
    {
        sizes[i] = Mathf.Clamp(Mathf.Round(size * 10f) / 10f, 0.7f, 1.4f);
        parts[i].localScale = new Vector3(sizes[i], sizes[i], 1f);
    }

    private void ResetPart(int i)
    {
        parts[i].anchoredPosition = defaults[i];
        SetSize(i, 1f);
        hidden[i] = false;
    }

    private void ResetAll()
    {
        for (int i = 0; i < parts.Length; i++) ResetPart(i);
    }

    // ---- saving -----------------------------------------------------------------------------

    /// <summary>The layout in use, saved under its own keys after every change.</summary>
    private void SaveLive()
    {
        SaveSet("", false);
        PlayerData.SetInt(Key + "preset", preset);
    }

    private void SaveSet(string set, bool flag)
    {
        for (int i = 0; i < parts.Length; i++)
        {
            Vector2 offset = parts[i].anchoredPosition - defaults[i];
            PlayerData.SetFloat(Key + set + "x" + i.ToString(), offset.x);
            PlayerData.SetFloat(Key + set + "y" + i.ToString(), offset.y);
            PlayerData.SetFloat(Key + set + "s" + i.ToString(), sizes[i]);
            PlayerData.SetBool(Key + set + "h" + i.ToString(), hidden[i]);
        }
        if (flag) PlayerData.SetBool(Key + set + "saved", true);
    }

    /// <summary>Takes a saved layout. False when a preset has never been saved.</summary>
    private bool LoadSet(string set)
    {
        if (set.Length > 0)
        {
            bool saved;
            if (!PlayerData.TryGetBool(me, Key + set + "saved", out saved) || !saved) return false;
        }
        for (int i = 0; i < parts.Length; i++)
        {
            float x;
            float y;
            float s;
            bool h;
            if (!PlayerData.TryGetFloat(me, Key + set + "x" + i.ToString(), out x)) x = 0f;
            if (!PlayerData.TryGetFloat(me, Key + set + "y" + i.ToString(), out y)) y = 0f;
            if (!PlayerData.TryGetFloat(me, Key + set + "s" + i.ToString(), out s)) s = 1f;
            if (!PlayerData.TryGetBool(me, Key + set + "h" + i.ToString(), out h)) h = false;
            parts[i].anchoredPosition = defaults[i] + new Vector2(x, y);
            SetSize(i, s);
            hidden[i] = h;
            if (!editing) parts[i].gameObject.SetActive(!h);
        }
        return true;
    }

    /// <summary>VRChat has loaded this player's saved data: take their layout from an earlier visit.</summary>
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        if (!ready)
        {
            restoreWaiting = true;
            return;
        }
        Restore();
    }

    private void Restore()
    {
        restoreWaiting = false;
        int p;
        if (PlayerData.TryGetInt(me, Key + "preset", out p)) preset = Mathf.Clamp(p, 0, 2);
        LoadSet("");
        if (editing) Refresh();
    }

    // ---- what edit mode shows ---------------------------------------------------------------

    private void Refresh()
    {
        for (int i = 0; i < parts.Length; i++)
        {
            Color edge = i == selected ? gold : (hidden[i] ? mute : cream);
            for (int k = 0; k < 4; k++)
            {
                int e = i * 4 + k;
                if (partEdges != null && e < partEdges.Length && partEdges[e] != null) partEdges[e].color = edge;
            }
            if (partLabels != null && i < partLabels.Length && partLabels[i] != null)
            {
                partLabels[i].text = partNames[i] + (hidden[i] ? " (HIDDEN)" : "") + "  " + Mathf.RoundToInt(sizes[i] * 100f).ToString() + "%";
            }
        }
        if (layoutBacks != null && combat != null)
        {
            int layout = combat._VRLayout();
            for (int n = 0; n < layoutBacks.Length; n++)
            {
                bool on = (n == 0 && layout == 0) || (n == 1 && layout == 2);
                if (layoutBacks[n] != null) layoutBacks[n].color = on ? cream : ink2;
                if (layoutTexts != null && n < layoutTexts.Length && layoutTexts[n] != null) layoutTexts[n].color = on ? ink : cream;
            }
        }
        if (presetBacks != null)
        {
            for (int n = 0; n < presetBacks.Length; n++)
            {
                if (presetBacks[n] != null) presetBacks[n].color = n == preset ? cream : ink2;
                if (presetTexts != null && n < presetTexts.Length && presetTexts[n] != null) presetTexts[n].color = n == preset ? ink : cream;
            }
        }
        if (menu == null) return;
        bool show = selected >= 0;
        if (menu.activeSelf != show) menu.SetActive(show);
        if (!show) return;
        if (menuTitle != null) menuTitle.text = partNames[selected];
        if (sizeText != null) sizeText.text = Mathf.RoundToInt(sizes[selected] * 100f).ToString() + "%";
        if (smallerBack != null) smallerBack.color = sizes[selected] <= 0.71f ? ink : ink2;
        if (largerBack != null) largerBack.color = sizes[selected] >= 1.39f ? ink : ink2;
        bool off = hidden[selected];
        if (shownBack != null) shownBack.color = off ? ink2 : cream;
        if (shownText != null) shownText.color = off ? cream : ink;
        if (hiddenBack != null) hiddenBack.color = off ? cream : ink2;
        if (hiddenText != null) hiddenText.color = off ? ink : cream;
        PlaceMenu();
    }

    /// <summary>The menu stands beside the chosen part, on the side with room, below the bar along the top.</summary>
    private void PlaceMenu()
    {
        if (menu == null || !menu.activeSelf || selected < 0 || editRect == null) return;
        Vector3 centre = editRect.InverseTransformPoint(parts[selected].position);
        Vector2 half = partHalf[selected] * sizes[selected];
        float x = centre.x + half.x + 18f;
        if (x + MenuWidth > 940f) x = centre.x - half.x - 18f - MenuWidth;
        if (x < -940f) x = Mathf.Clamp(centre.x - MenuWidth * 0.5f, -940f, 940f - MenuWidth);
        float y = Mathf.Clamp(centre.y + half.y, -540f + MenuHeight + 16f, 540f - 130f);
        menu.transform.localPosition = new Vector3(x, y, 0f);
    }
}
