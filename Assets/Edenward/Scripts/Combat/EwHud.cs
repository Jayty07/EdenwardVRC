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
    public Text chargeText;
    [Tooltip("One picture for each dash charge.")]
    public Image[] dashPips;

    [Header("The bar under the reticle, for a held shot")]
    public GameObject holdRoot;
    public Image holdFill;
    public Text holdName;
    public Text holdTime;

    [Header("The action bar: 14 slots. 0 and 1 the two weapon attacks, 2 to 11 the hotbar, 12 mobility, 13 signature")]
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

    [Header("Floating combat text")]
    [Tooltip("The pool of numbers in the world: each is a small canvas with one Text.")]
    public Transform[] numberRoots;
    public Text[] numberTexts;
    [Tooltip("The numbers for damage you take. They sit by the health bar and move down.")]
    public RectTransform[] takenRoots;
    public Text[] takenTexts;
    [Tooltip("Photosensitivity mode: a critical hit does not pop.")]
    public bool photosensitive;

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
        ready = true;
    }

    // ---- what the combat manager tells it ---------------------------------------------------

    /// <summary>
    /// Desktop: sizes the canvas so that, held at this distance from the camera, it fills the
    /// screen exactly. The layout is 1080 high and as wide as the screen, and never narrower than
    /// 1920, so the bars stay on the bottom edge and the meter on the right edge.
    /// </summary>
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
        float scale = tall / layoutHigh;
        canvasRect.sizeDelta = new Vector2(layoutWide, layoutHigh);
        canvasRect.localScale = new Vector3(scale, scale, scale);
    }

    public void _SetVR(bool vr)
    {
        if (actionBar != null) actionBar.SetActive(!vr);
    }

    public void _Vitals(float health, float maxHealth, float charge, float chargeMax, float dashes)
    {
        float h = maxHealth > 0f ? Mathf.Clamp01(health / maxHealth) : 0f;
        if (healthFill != null) healthFill.fillAmount = h;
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
        if (!ready || takenRoots == null || takenRoots.Length == 0) return;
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
        if (!ready || numberRoots == null || numberRoots.Length == 0) return;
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
