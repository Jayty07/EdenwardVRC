using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.Udon.Common;

/// <summary>
/// The combat manager of the proving ground (design document, sections 9, 10, 19 and 21).
///
/// This is the first slice of milestone 2: the action set, casting, telegraphs and hit
/// resolution against training dummies, and the personal combat meter. It runs the one frame
/// loop that section 21 asks for: the telegraphs and the dummies have no update of their own.
///
/// What it does for the local player:
///   - reads the action set's inputs on desktop and in VR;
///   - runs the Gunslinger's first eight abilities from the ability table: Quick Draw, Line
///     Shot, Quickstep, Scatter Shot, Mending Rounds, Jolt Round, Overdrive and Barrage;
///   - keeps health, Charge, cooldowns and dash charges. Every ability has a cooldown except
///     Quick Draw, which is the main attack;
///   - draws every cast as a telegraph and works out what it hit, with EwGeo, on the map;
///   - tests the player's own position against the dummies' telegraphs as they land;
///   - counts damage, healing and damage taken for the current fight and the last one.
///
/// What it leaves for later steps: nothing is synced, so other players do not see these
/// casts and every player has dummies of their own. There are no weapons in the hands, no
/// sounds, no damage numbers in the world and no enemies that move.
///
/// Every number comes from Data/abilities.csv and Data/tuning.csv through the baked tables,
/// or from the test character's fields below.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCombat : UdonSharpBehaviour
{
    [Header("Parts")]
    public EwTelegraphs telegraphs;
    public EwDummy[] dummies;
    [Tooltip("The display's root. It follows the view on desktop and sits in front of the chest in VR.")]
    public Transform hud;
    public Text barText;
    public Text statusText;
    public Text meterText;

    [Header("The test character: a level 6 Gunslinger in on-level Rare gear")]
    public int level = 6;
    [Tooltip("From the weapon: (10 + 2 x item level) x 1.1 for a Rare.")]
    public float weaponDamage = 24f;
    [Tooltip("Each point raises damage and healing by 1%.")]
    public float power = 15f;
    [Tooltip("Critical hit chance, in percent.")]
    public float precision = 12f;
    [Tooltip("Shortens cooldowns, in percent.")]
    public float tempo = 6f;
    [Tooltip("Speeds up Charge, in percent.")]
    public float flow = 6f;
    public float maxHealth = 326f;
    public float armor = 24f;

    [Header("The action set: rows of the ability table")]
    [Tooltip("Eight entries: primary 1, primary 2, wheel 1 to 4, mobility, signature.")]
    public int[] actionSet;

    [Header("Desktop keys. The mouse buttons are the two primaries")]
    public KeyCode wheelKey1 = KeyCode.Alpha1;
    public KeyCode wheelKey2 = KeyCode.Alpha2;
    public KeyCode wheelKey3 = KeyCode.Alpha3;
    public KeyCode wheelKey4 = KeyCode.Alpha4;
    public KeyCode mobilityKey = KeyCode.LeftShift;
    public KeyCode signatureKey = KeyCode.R;
    [Tooltip("What the display calls the eight desktop inputs, in the order of the action set. Change these with the keys.")]
    public string[] desktopLabels;

    [Header("VR")]
    [Tooltip("The main hand fires Quick Draw and the wheel's shots. The other hand holds Line Shot and the wheel.")]
    public bool rightHanded = true;
    [Tooltip("Degrees added to a hand's rotation to get where its pistol points. Tune it until a shot's telegraph runs where the hand points.")]
    public Vector3 aimTilt = new Vector3(0f, 0f, 0f);
    [Tooltip("How far the off hand has to move, in metres, before the wheel picks a segment.")]
    public float wheelDeadZone = 0.06f;

    [Header("Ground")]
    [Tooltip("The layers that count as ground when a shape is placed and when a dash lands. 2049 is Default and Environment.")]
    public int groundLayers = 2049;

    private const int Slots = 8;
    private const int SlotMobility = 6;
    private const int SlotSignature = 7;
    private const int MaxCasts = 8;

    private VRCPlayerApi me;
    private bool inVR;
    private bool ready;
    private float now;

    // ---- the ability table ----
    private int abilities;
    private string[] abName;
    private int[] abShape;
    private float[] abA;
    private float[] abB;
    private float[] abRange;
    private float[] abCast;
    private float[] abHold;
    private float[] abRepeat;
    private float[] abCooldown;
    private float[] abCost;
    private float[] abGain;
    private float[] abGainFull;
    private float[] abPower;
    private float[] abPowerFull;
    private int[] abPulses;
    private float[] abPulseGap;
    private float[] abLinger;
    private int[] abHits;
    private int[] abFlags;

    // ---- the player ----
    private float health;
    private float charge;
    private float dashCharges;
    private bool overdrive;
    private bool mending;
    private bool downed;
    private float downedUntil;
    private float lastCombat = -100f;
    private float walkSpeed;
    private float runSpeed;
    private float strafeSpeed;
    private bool speedsSet;
    private bool slowed;

    // ---- input ----
    private bool[] held;              // per slot
    private float[] readyAt;          // per ability: when its cooldown ends
    private float[] nextShot;         // per slot: when a held ability fires again
    private bool offGrip;
    private bool mainGrip;
    private float offGripAt = -10f;
    private float mainGripAt = -10f;
    private float signatureAt = -10f;
    private float lastJumpAt = -10f;
    private bool wheelOpen;
    private Vector3 wheelStart;
    private int wheelPick = -1;
    private int previewTelegraph = -1;

    // ---- a held shot ----
    private bool holding;
    private int holdSlot;
    private int holdAbility;
    private float holdStart;
    private int holdTelegraph = -1;
    private bool holdHeals;

    // ---- casts in flight ----
    private bool[] castUsed;
    private int[] castAbility;
    private int[] castTelegraph;
    private float[] castLandAt;
    private int[] castPulsesLeft;
    private bool[] castLanded;
    private bool[] castFollows;
    private bool[] castHeals;
    private int[] castHand;
    private Vector3[] castOrigin;
    private float[] castYaw;

    // ---- the combat meter ----
    private bool inFight;
    private float fightStart;
    private float fightDamage;
    private float fightHealing;
    private float fightTaken;
    private float fightBlocked;
    private float[] damageBy;         // per ability
    private float[] healingBy;
    private string lastFight = "";

    // ---- the display ----
    private string note = "";
    private float noteUntil;
    private float hudAt;
    private float hudYaw;

    private void Start()
    {
        me = Networking.LocalPlayer;
        if (!Utilities.IsValid(me))
        {
            Debug.LogError("[EwCombat] There is no local player.");
            return;
        }
        if (telegraphs == null)
        {
            Debug.LogError("[EwCombat] Telegraphs is not set. Build the proving ground again from the Edenward menu.");
            return;
        }
        abilities = EwAbilityTable.COUNT;
        abName = EwAbilityTable.Name();
        abShape = EwAbilityTable.Shape();
        abA = EwAbilityTable.A();
        abB = EwAbilityTable.B();
        abRange = EwAbilityTable.Range();
        abCast = EwAbilityTable.Cast();
        abHold = EwAbilityTable.Hold();
        abRepeat = EwAbilityTable.Repeat();
        abCooldown = EwAbilityTable.Cooldown();
        abCost = EwAbilityTable.Cost();
        abGain = EwAbilityTable.Gain();
        abGainFull = EwAbilityTable.GainFull();
        abPower = EwAbilityTable.Power();
        abPowerFull = EwAbilityTable.PowerFull();
        abPulses = EwAbilityTable.Pulses();
        abPulseGap = EwAbilityTable.PulseGap();
        abLinger = EwAbilityTable.Linger();
        abHits = EwAbilityTable.Hits();
        abFlags = EwAbilityTable.Flags();

        if (actionSet == null || actionSet.Length != Slots)
        {
            // the proving ground's set: the Gunslinger's first eight unlocks
            actionSet = new int[Slots];
            actionSet[0] = EwAbilityTable.QUICK_DRAW;
            actionSet[1] = EwAbilityTable.LINE_SHOT;
            actionSet[2] = EwAbilityTable.SCATTER_SHOT;
            actionSet[3] = EwAbilityTable.MENDING_ROUNDS;
            actionSet[4] = EwAbilityTable.JOLT_ROUND;
            actionSet[5] = EwAbilityTable.BARRAGE;
            actionSet[6] = EwAbilityTable.QUICKSTEP;
            actionSet[7] = EwAbilityTable.OVERDRIVE;
        }
        for (int s = 0; s < Slots; s++)
        {
            if (actionSet[s] < 0 || actionSet[s] >= abilities) actionSet[s] = 0;
        }

        if (desktopLabels == null || desktopLabels.Length != Slots)
        {
            desktopLabels = new string[Slots];
            desktopLabels[0] = "Left mouse";
            desktopLabels[1] = "Right mouse";
            desktopLabels[2] = "1";
            desktopLabels[3] = "2";
            desktopLabels[4] = "3";
            desktopLabels[5] = "4";
            desktopLabels[6] = "Shift";
            desktopLabels[7] = "R";
        }

        held = new bool[Slots];
        nextShot = new float[Slots];
        readyAt = new float[abilities];
        damageBy = new float[abilities];
        healingBy = new float[abilities];
        castUsed = new bool[MaxCasts];
        castAbility = new int[MaxCasts];
        castTelegraph = new int[MaxCasts];
        castLandAt = new float[MaxCasts];
        castPulsesLeft = new int[MaxCasts];
        castLanded = new bool[MaxCasts];
        castFollows = new bool[MaxCasts];
        castHeals = new bool[MaxCasts];
        castHand = new int[MaxCasts];
        castOrigin = new Vector3[MaxCasts];
        castYaw = new float[MaxCasts];

        inVR = me.IsUserInVR();
        health = maxHealth;
        dashCharges = EwTuning.DASH_CHARGES;
        if (hud != null && inVR) hud.localScale = hud.localScale * 0.55f;
        ready = true;
        // the world sets the player's speeds as it loads, so read and raise them a moment later
        SendCustomEventDelayedSeconds("_ReadSpeeds", 1.5f);
        Debug.Log("[EwCombat] Ready. " + (inVR ? "VR" : "Desktop") + ", " + (dummies == null ? 0 : dummies.Length).ToString()
            + " dummies, one shot is " + EwCombatMath.HitSize(weaponDamage, power, 1f).ToString("0.0") + " damage.");
    }

    /// <summary>
    /// Reads the speeds the world gave the player and raises them by the game's own factor.
    /// VRChat's own speeds are 2 m a second walking, 4 running and 2 sideways, so a factor of
    /// 1.5 gives 3, 6 and 3. Every later change, such as Line Shot's slow, starts from these.
    /// </summary>
    public void _ReadSpeeds()
    {
        if (!Utilities.IsValid(me) || slowed || speedsSet) return;
        speedsSet = true;
        walkSpeed = me.GetWalkSpeed() * EwTuning.MOVE_SPEED;
        runSpeed = me.GetRunSpeed() * EwTuning.MOVE_SPEED;
        strafeSpeed = me.GetStrafeSpeed() * EwTuning.MOVE_SPEED;
        me.SetWalkSpeed(walkSpeed);
        me.SetRunSpeed(runSpeed);
        me.SetStrafeSpeed(strafeSpeed);
        Debug.Log("[EwCombat] Movement speed: walk " + walkSpeed.ToString("0.0") + ", run " + runSpeed.ToString("0.0")
            + ", sideways " + strafeSpeed.ToString("0.0") + " m a second.");
    }

    // =====================================================================================
    // the frame loop
    // =====================================================================================
    private void Update()
    {
        if (!ready) return;
        now = Time.time;
        float dt = Time.deltaTime;

        if (!inVR) ReadDesktop();
        TickPlayer(dt);
        TickHeld();
        TickCasts();
        TickDummies();
        if (inVR) TickWheel();
        telegraphs._Tick();
        TickMeter();
        if (now >= hudAt)
        {
            hudAt = now + 0.1f;
            ShowHud();
        }
    }

    // =====================================================================================
    // input
    // =====================================================================================
    private void ReadDesktop()
    {
        Button(0, Input.GetMouseButton(0));
        Button(1, Input.GetMouseButton(1));
        Button(2, Input.GetKey(wheelKey1));
        Button(3, Input.GetKey(wheelKey2));
        Button(4, Input.GetKey(wheelKey3));
        Button(5, Input.GetKey(wheelKey4));
        Button(SlotMobility, Input.GetKey(mobilityKey));
        Button(SlotSignature, Input.GetKey(signatureKey));
    }

    private void Button(int slot, bool down)
    {
        if (down == held[slot]) return;
        if (down) Press(slot); else Release(slot);
    }

    /// <summary>VR: the triggers are the two primaries. The main hand is primary 1.</summary>
    public override void InputUse(bool value, UdonInputEventArgs args)
    {
        if (!ready || !inVR) return;
        bool right = args.handType == HandType.RIGHT;
        int slot = (right == rightHanded) ? 0 : 1;
        if (value) Press(slot); else Release(slot);
    }

    /// <summary>VR: the off-hand grip opens the wheel, and both grips together are the signature.</summary>
    public override void InputGrab(bool value, UdonInputEventArgs args)
    {
        if (!ready || !inVR) return;
        bool right = args.handType == HandType.RIGHT;
        bool main = right == rightHanded;
        float t = Time.time;
        if (main)
        {
            mainGrip = value;
            if (value)
            {
                mainGripAt = t;
                if (offGrip || t - offGripAt < 0.25f) Signature();
            }
            return;
        }
        offGrip = value;
        if (value)
        {
            offGripAt = t;
            if (mainGrip || t - mainGripAt < 0.25f) Signature(); else OpenWheel();
        }
        else
        {
            CloseWheel(true);
        }
    }

    /// <summary>VR: two quick presses of jump are the mobility slot.</summary>
    public override void InputJump(bool value, UdonInputEventArgs args)
    {
        if (!ready || !inVR || !value) return;
        float t = Time.time;
        if (t - lastJumpAt < 0.35f)
        {
            lastJumpAt = -10f;
            Press(SlotMobility);
            Release(SlotMobility);
        }
        else
        {
            lastJumpAt = t;
        }
    }

    private void Signature()
    {
        if (Time.time - signatureAt < 0.5f) return;      // both grips report within a moment of each other
        signatureAt = Time.time;
        CloseWheel(false);
        Press(SlotSignature);
        Release(SlotSignature);
    }

    private void Press(int slot)
    {
        held[slot] = true;
        if (downed) return;
        int ab = actionSet[slot];
        if (ab <= 0) return;
        if (abHold[ab] > 0f)
        {
            BeginHold(slot, ab);
            return;
        }
        if (abRepeat[ab] > 0f) return;                   // fires from the frame loop while it is held
        if (ab == EwAbilityTable.MENDING_ROUNDS)
        {
            ToggleMending();
            return;
        }
        if (ab == EwAbilityTable.OVERDRIVE)
        {
            ToggleOverdrive();
            return;
        }
        if ((abFlags[ab] & EwAbilityTable.FLAG_DASH) != 0)
        {
            Dash(ab);
            return;
        }
        BeginCast(ab, HandOf(slot));
    }

    private void Release(int slot)
    {
        held[slot] = false;
        if (holding && holdSlot == slot) FireHold();
    }

    // ---- the wheel, in VR ----
    private void OpenWheel()
    {
        if (downed) return;
        wheelOpen = true;
        wheelStart = OffHandLocal();
        wheelPick = -1;
    }

    private void CloseWheel(bool fire)
    {
        if (!wheelOpen) return;
        wheelOpen = false;
        if (previewTelegraph >= 0)
        {
            telegraphs._Clear(previewTelegraph);
            previewTelegraph = -1;
        }
        int pick = wheelPick;
        wheelPick = -1;
        if (fire && pick >= 0)
        {
            Press(2 + pick);
            Release(2 + pick);
        }
    }

    /// <summary>Where the off hand is, measured from the head, in the direction the head faces on the ground.</summary>
    private Vector3 OffHandLocal()
    {
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        VRCPlayerApi.TrackingData hand = me.GetTrackingData(rightHanded ? VRCPlayerApi.TrackingDataType.LeftHand : VRCPlayerApi.TrackingDataType.RightHand);
        Quaternion facing = Quaternion.Euler(0f, head.rotation.eulerAngles.y, 0f);
        return Quaternion.Inverse(facing) * (hand.position - head.position);
    }

    /// <summary>The hand moves up, right, down or left from where the grip closed to pick wheel 1 to 4. The pick's shape shows faintly along the aim.</summary>
    private void TickWheel()
    {
        if (!wheelOpen) return;
        Vector3 moved = OffHandLocal() - wheelStart;
        int pick = -1;
        if (moved.x * moved.x + moved.y * moved.y >= wheelDeadZone * wheelDeadZone)
        {
            if (Mathf.Abs(moved.y) >= Mathf.Abs(moved.x)) pick = moved.y > 0f ? 0 : 2;
            else pick = moved.x > 0f ? 1 : 3;
        }
        int main = rightHanded ? 1 : 2;
        if (pick != wheelPick)
        {
            wheelPick = pick;
            if (previewTelegraph >= 0)
            {
                telegraphs._Clear(previewTelegraph);
                previewTelegraph = -1;
            }
            if (pick >= 0)
            {
                int ab = actionSet[2 + pick];
                if (ab > 0 && abShape[ab] >= 0)
                {
                    bool heals = (abFlags[ab] & EwAbilityTable.FLAG_HEAL) != 0;
                    previewTelegraph = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab],
                        Feet(), AimYaw(main), abA[ab], abB[ab]);
                }
            }
        }
        if (previewTelegraph >= 0 && wheelPick >= 0)
        {
            int shown = actionSet[2 + wheelPick];
            if (abRange[shown] > 0f) telegraphs._Place(previewTelegraph, PlacePoint(main, abRange[shown]), 0f);
            else telegraphs._Place(previewTelegraph, Feet(), AimYaw(main));
        }
    }

    // =====================================================================================
    // aim
    // =====================================================================================
    /// <summary>0 is the view, 1 the right hand, 2 the left hand. On desktop everything aims with the view.</summary>
    private int HandOf(int slot)
    {
        if (!inVR) return 0;
        bool mainHand = slot != 1;                       // primary 2 fires from the off hand
        if (mainHand == rightHanded) return 1;
        return 2;
    }

    private Quaternion AimRotation(int hand)
    {
        if (hand == 1) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).rotation * Quaternion.Euler(aimTilt);
        if (hand == 2) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand).rotation * Quaternion.Euler(aimTilt);
        return me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation;
    }

    private Vector3 AimFrom(int hand)
    {
        if (hand == 1) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).position;
        if (hand == 2) return me.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand).position;
        return me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
    }

    /// <summary>The aim's direction on the map, in degrees. Looking straight up or down falls back to the way the player faces.</summary>
    private float AimYaw(int hand)
    {
        Vector3 forward = AimRotation(hand) * Vector3.forward;
        if (forward.x * forward.x + forward.z * forward.z < 0.01f) forward = me.GetRotation() * Vector3.forward;
        return EwGeo.YawOf(forward);
    }

    private Vector3 Feet()
    {
        return me.GetPosition();
    }

    /// <summary>The height of the ground under a point on the map, or fallback when there is none within reach.</summary>
    private float GroundHeight(Vector3 at, float fallback)
    {
        RaycastHit hit;
        if (Physics.Raycast(new Vector3(at.x, fallback + 30f, at.z), Vector3.down, out hit, 80f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            return hit.point.y;
        }
        return fallback;
    }

    /// <summary>Where a placed shape goes: where the aim meets the ground, and no farther than the range, measured on the map.</summary>
    private Vector3 PlacePoint(int hand, float range)
    {
        Vector3 feet = Feet();
        Vector3 eye = AimFrom(hand);
        Vector3 direction = AimRotation(hand) * Vector3.forward;
        Vector3 point;
        RaycastHit hit;
        if (Physics.Raycast(eye, direction, out hit, range + 20f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
        }
        else
        {
            point = feet + EwGeo.Forward(AimYaw(hand)) * range;
            point.y = GroundHeight(point, feet.y);
        }
        float dx = point.x - feet.x;
        float dz = point.z - feet.z;
        float distance = Mathf.Sqrt(dx * dx + dz * dz);
        if (distance > range)
        {
            float scale = range / distance;
            point = new Vector3(feet.x + dx * scale, feet.y, feet.z + dz * scale);
            point.y = GroundHeight(point, feet.y);
        }
        return point;
    }

    // =====================================================================================
    // the player
    // =====================================================================================
    private void TickPlayer(float dt)
    {
        bool inCombat = now - lastCombat < EwTuning.COMBAT_TIMEOUT;

        if (downed)
        {
            if (now >= downedUntil)
            {
                downed = false;
                health = maxHealth;
                Say("On your feet");
            }
        }
        else if (!inCombat && health < maxHealth)
        {
            health += maxHealth * EwTuning.HEALTH_REGEN * dt;
            if (health > maxHealth) health = maxHealth;
        }

        if (overdrive)
        {
            charge -= EwTuning.OVERDRIVE_DRAIN * dt;
            if (charge <= 0f)
            {
                charge = 0f;
                EndOverdrive();
            }
        }
        else if (!inCombat && charge > 0f)
        {
            charge -= EwTuning.CHARGE_FADE * dt;
            if (charge < 0f) charge = 0f;
        }

        if (dashCharges < EwTuning.DASH_CHARGES)
        {
            dashCharges += dt / EwTuning.DASH_RECHARGE;
            if (dashCharges > EwTuning.DASH_CHARGES) dashCharges = EwTuning.DASH_CHARGES;
        }
    }

    private void AddCharge(float amount)
    {
        if (overdrive) return;                           // Charge does not build while Overdrive is on
        charge += EwCombatMath.ResourceGain(amount, flow);
        if (charge > EwTuning.CHARGE_MAX) charge = EwTuning.CHARGE_MAX;
    }

    private void InCombat()
    {
        lastCombat = now;
        if (inFight) return;
        inFight = true;
        fightStart = now;
        fightDamage = 0f;
        fightHealing = 0f;
        fightTaken = 0f;
        fightBlocked = 0f;
        for (int i = 0; i < abilities; i++)
        {
            damageBy[i] = 0f;
            healingBy[i] = 0f;
        }
    }

    private void Slow(bool on)
    {
        if (walkSpeed <= 0f || on == slowed) return;
        slowed = on;
        float factor = on ? 1f - EwTuning.LINE_SHOT_SLOW : 1f;
        me.SetWalkSpeed(walkSpeed * factor);
        me.SetRunSpeed(runSpeed * factor);
        me.SetStrafeSpeed(strafeSpeed * factor);
    }

    private void ToggleMending()
    {
        int ab = EwAbilityTable.MENDING_ROUNDS;
        if (now < readyAt[ab]) return;
        mending = !mending;
        readyAt[ab] = now + abCooldown[ab];
        Say(mending ? "Mending Rounds on: the primaries heal" : "Mending Rounds off");
    }

    private void ToggleOverdrive()
    {
        int ab = EwAbilityTable.OVERDRIVE;
        if (overdrive)
        {
            EndOverdrive();
            return;
        }
        if (now < readyAt[ab])
        {
            Say("Overdrive is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return;
        }
        if (charge < abCost[ab])
        {
            Say("Overdrive needs " + Mathf.RoundToInt(abCost[ab]).ToString() + " Charge");
            return;
        }
        overdrive = true;
        Say("Overdrive");
    }

    private void EndOverdrive()
    {
        if (!overdrive) return;
        overdrive = false;
        int ab = EwAbilityTable.OVERDRIVE;
        readyAt[ab] = now + EwCombatMath.Cooldown(abCooldown[ab], tempo);      // its cooldown starts when it ends
        Say("Overdrive ends");
    }

    /// <summary>Quickstep: a blink in the direction of movement that uses one dash charge.</summary>
    private void Dash(int ab)
    {
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return;
        }
        if (dashCharges < 1f)
        {
            Say("No dash charge");
            return;
        }
        readyAt[ab] = now + EwCombatMath.Cooldown(abCooldown[ab], tempo);
        Vector3 start = Feet();
        Vector3 velocity = me.GetVelocity();
        Vector3 direction = new Vector3(velocity.x, 0f, velocity.z);
        if (direction.sqrMagnitude > 0.25f) direction = direction.normalized;
        else direction = EwGeo.Forward(AimYaw(0));
        Vector3 landing = start + direction * EwTuning.QUICKSTEP_DISTANCE;
        landing.y = GroundHeight(landing, start.y);

        bool wasInside = telegraphs._InsideAny(EwTelegraphs.SOURCE_ENEMY, start, EwTuning.BODY_RADIUS);
        dashCharges -= 1f;
        me.TeleportTo(landing, me.GetRotation());
        if (wasInside && !telegraphs._InsideAny(EwTelegraphs.SOURCE_ENEMY, landing, EwTuning.BODY_RADIUS))
        {
            AddCharge(EwTuning.QUICKSTEP_BONUS);
            Say("Dodged: Charge gained");
        }
    }

    /// <summary>An enemy's telegraph has landed on the player.</summary>
    private void TakeHit(float raw, int attackerLevel, string attacker)
    {
        if (downed) return;
        float dealt = EwCombatMath.AfterArmor(raw, armor, attackerLevel);
        InCombat();
        fightTaken += dealt;
        fightBlocked += raw - dealt;
        health -= dealt;
        Say(attacker + " hit you for " + Mathf.RoundToInt(dealt).ToString());
        if (health <= 0f)
        {
            health = 0f;
            downed = true;
            downedUntil = now + EwTuning.DOWNED_SECONDS;
            CancelHold();
            CloseWheel(false);
            if (overdrive) EndOverdrive();
            Say("Downed");
        }
    }

    // =====================================================================================
    // abilities
    // =====================================================================================
    private bool Heals(int ab)
    {
        int flags = abFlags[ab];
        if ((flags & EwAbilityTable.FLAG_HEAL) != 0) return true;
        return mending && (flags & EwAbilityTable.FLAG_MEND) != 0;
    }

    /// <summary>
    /// Abilities that keep firing while they are held, such as Quick Draw.
    ///
    /// Both pistols: a held shot such as Line Shot leaves its pistol idle while it is on
    /// cooldown. Its trigger then fires the other primary's attack from that pistol, so with
    /// both triggers held Quick Draw fires from both pistols, twice as fast, each along its
    /// own aim. When the cooldown ends, the pistol goes back to charging its own shot.
    /// </summary>
    private void TickHeld()
    {
        if (downed) return;
        for (int slot = 0; slot < 2; slot++)
        {
            if (!held[slot]) continue;
            int ab = actionSet[slot];
            if (ab <= 0) continue;
            float rate = 1f;
            if (abHold[ab] > 0f)
            {
                if (holding || now >= readyAt[ab] || EwTuning.SECOND_PISTOL_RATE <= 0f) continue;
                ab = actionSet[1 - slot];
                if (ab <= 0 || abHold[ab] > 0f) continue;
                rate = EwTuning.SECOND_PISTOL_RATE;
            }
            if (abRepeat[ab] <= 0f) continue;
            if (now < nextShot[slot]) continue;
            float gap = abRepeat[ab];
            if (overdrive && ab == EwAbilityTable.QUICK_DRAW) gap = EwTuning.OVERDRIVE_QUICK_DRAW_REPEAT;
            gap = gap / rate;
            int other = 1 - slot;
            if (now - nextShot[slot] > gap * 0.5f && held[other] && nextShot[other] > now)
            {
                // starting beside a pistol that is already firing: fall in half a beat behind it,
                // so the two alternate
                float between = nextShot[other] - gap * 0.5f;
                if (between > now)
                {
                    nextShot[slot] = between;
                    continue;
                }
            }
            nextShot[slot] = now + gap;

            // a shot lands the moment it fires: its telegraph shows for an instant along the aim
            int hand = HandOf(slot);
            bool heals = Heals(ab);
            Vector3 at = Feet();
            float yaw = AimYaw(hand);
            int t = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab], at, yaw, abA[ab], abB[ab]);
            if (t >= 0) telegraphs._Land(t);
            Resolve(ab, at, yaw, 0f, heals);
        }

        // an input that is still held when a held shot's cooldown ends starts the next hold by itself
        for (int slot = 0; slot < 2; slot++)
        {
            if (holding || !held[slot]) continue;
            int ab = actionSet[slot];
            if (ab <= 0 || abHold[ab] <= 0f || abCooldown[ab] <= 0f || now < readyAt[ab]) continue;
            BeginHold(slot, ab);
        }

        if (holding)
        {
            int hand = HandOf(holdSlot);
            float full = HoldSeconds(holdAbility);
            telegraphs._Place(holdTelegraph, Feet(), AimYaw(hand));
            telegraphs._SetFill(holdTelegraph, (now - holdStart) / full);
        }
    }

    private float HoldSeconds(int ab)
    {
        if (overdrive && ab == EwAbilityTable.LINE_SHOT) return EwTuning.OVERDRIVE_LINE_SHOT_HOLD;
        return abHold[ab];
    }

    /// <summary>
    /// The shortest time between two shots of a held ability. Without it, a tap is worth its
    /// full tap damage however fast the button is pressed. It shortens with the hold in Overdrive.
    /// </summary>
    private float RefireSeconds(int ab)
    {
        if (abHold[ab] <= 0f) return abRepeat[ab];
        return abRepeat[ab] * HoldSeconds(ab) / abHold[ab];
    }

    /// <summary>An ability held to charge, such as Line Shot: the telegraph fills while the input is held.</summary>
    private void BeginHold(int slot, int ab)
    {
        if (holding) return;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return;
        }
        holdHeals = Heals(ab);
        holdTelegraph = telegraphs._Show(holdHeals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab],
            Feet(), AimYaw(HandOf(slot)), abA[ab], abB[ab]);
        if (holdTelegraph < 0) return;
        holding = true;
        holdSlot = slot;
        holdAbility = ab;
        holdStart = now;
        if (ab == EwAbilityTable.LINE_SHOT) Slow(true);
    }

    private void FireHold()
    {
        if (!holding) return;
        holding = false;
        Slow(false);
        if (downed)
        {
            telegraphs._Clear(holdTelegraph);
            holdTelegraph = -1;
            return;
        }
        if (Time.time < nextShot[holdSlot])
        {
            // released too soon after the last shot: nothing fires
            telegraphs._Clear(holdTelegraph);
            holdTelegraph = -1;
            Say(abName[holdAbility] + " fires again in " + (nextShot[holdSlot] - Time.time).ToString("0.0") + " s");
            return;
        }
        nextShot[holdSlot] = Time.time + RefireSeconds(holdAbility);
        readyAt[holdAbility] = Time.time + EwCombatMath.Cooldown(abCooldown[holdAbility], tempo);      // its cooldown starts with the shot
        float heldFor = Mathf.Clamp01((Time.time - holdStart) / HoldSeconds(holdAbility));
        Vector3 at = Feet();
        float yaw = AimYaw(HandOf(holdSlot));
        telegraphs._Place(holdTelegraph, at, yaw);
        telegraphs._Land(holdTelegraph);
        holdTelegraph = -1;
        Resolve(holdAbility, at, yaw, heldFor, holdHeals);
    }

    private void CancelHold()
    {
        if (!holding) return;
        holding = false;
        Slow(false);
        telegraphs._Clear(holdTelegraph);
        holdTelegraph = -1;
    }

    /// <summary>An ability with a telegraph that fills and then lands, once or in pulses.</summary>
    private void BeginCast(int ab, int hand)
    {
        if (abShape[ab] < 0) return;
        if (now < readyAt[ab])
        {
            Say(abName[ab] + " is ready in " + (readyAt[ab] - now).ToString("0.0") + " s");
            return;
        }
        if (charge < abCost[ab])
        {
            Say(abName[ab] + " needs " + Mathf.RoundToInt(abCost[ab]).ToString() + " Charge");
            return;
        }
        int c = -1;
        for (int i = 0; i < MaxCasts; i++)
        {
            if (!castUsed[i])
            {
                c = i;
                break;
            }
        }
        if (c < 0) return;

        bool heals = Heals(ab);
        bool placed = abRange[ab] > 0f;
        Vector3 at = placed ? PlacePoint(hand, abRange[ab]) : Feet();
        float yaw = placed ? 0f : AimYaw(hand);
        int t = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_OWN, abShape[ab], at, yaw, abA[ab], abB[ab]);
        if (t < 0)
        {
            Say("No telegraph is free");
            return;
        }
        int pulses = abPulses[ab];
        if (pulses < 1) pulses = 1;
        float stay = (pulses - 1) * abPulseGap[ab];
        if (abLinger[ab] > stay) stay = abLinger[ab];
        telegraphs._Timed(t, abCast[ab], stay);

        charge -= abCost[ab];
        readyAt[ab] = now + EwCombatMath.Cooldown(abCooldown[ab], tempo);
        castUsed[c] = true;
        castAbility[c] = ab;
        castTelegraph[c] = t;
        castLandAt[c] = now + abCast[ab];
        castPulsesLeft[c] = pulses;
        castLanded[c] = false;
        castFollows[c] = !placed;
        castHeals[c] = heals;
        castHand[c] = hand;
        castOrigin[c] = at;
        castYaw[c] = yaw;
    }

    private void TickCasts()
    {
        for (int c = 0; c < MaxCasts; c++)
        {
            if (!castUsed[c]) continue;
            int ab = castAbility[c];
            if (castFollows[c] && !castLanded[c] && !downed)
            {
                // a shape at the caster follows the caster and the aim until it lands
                castOrigin[c] = Feet();
                castYaw[c] = AimYaw(castHand[c]);
                telegraphs._Place(castTelegraph[c], castOrigin[c], castYaw[c]);
            }
            if (now < castLandAt[c]) continue;

            if (castLanded[c]) telegraphs._Pulse(castTelegraph[c]);
            castLanded[c] = true;
            Resolve(ab, castOrigin[c], castYaw[c], 0f, castHeals[c]);
            castPulsesLeft[c] = castPulsesLeft[c] - 1;
            if (castPulsesLeft[c] > 0) castLandAt[c] = castLandAt[c] + abPulseGap[ab];
            else castUsed[c] = false;
        }
    }

    /// <summary>
    /// An ability lands: finds what is inside its shape, on the map, and applies it.
    /// heldFor is 0 for a tap and 1 for a full hold. Returns how many targets it reached.
    /// </summary>
    private int Resolve(int ab, Vector3 at, float yaw, float heldFor, bool heals)
    {
        int mode = abHits[ab];
        if (mode == EwAbilityTable.HITS_NONE || dummies == null) return 0;
        int shape = abShape[ab];
        float a = abA[ab];
        float b = abB[ab];
        float size = EwCombatMath.HitSize(weaponDamage, power, EwCombatMath.Held(abPower[ab], abPowerFull[ab], heldFor));
        bool interrupts = (abFlags[ab] & EwAbilityTable.FLAG_INTERRUPT) != 0;
        int reached = 0;

        if (heals)
        {
            // a heal passes through enemies and reaches every ally in the shape, the caster included
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || !d.friendly) continue;
                if (!EwGeo.Contains(shape, d.transform.position, at, yaw, a, b, d.radius)) continue;
                Mend(d, ab, size);
                reached++;
            }
            if (abRange[ab] > 0f && !downed && health < maxHealth
                && EwGeo.Contains(shape, Feet(), at, yaw, a, b, EwTuning.BODY_RADIUS))
            {
                float room = maxHealth - health;
                float restored = size < room ? size : room;
                health += restored;
                InCombat();
                fightHealing += restored;
                healingBy[ab] += restored;
                reached++;
            }
        }
        else if (mode == EwAbilityTable.HITS_FIRST)
        {
            EwDummy nearest = null;
            float best = 0f;
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || d.friendly) continue;
                Vector3 p = d.transform.position;
                if (!EwGeo.Contains(shape, p, at, yaw, a, b, d.radius)) continue;
                float dx = p.x - at.x;
                float dz = p.z - at.z;
                float distance = dx * dx + dz * dz;
                if (nearest == null || distance < best)
                {
                    nearest = d;
                    best = distance;
                }
            }
            if (nearest != null)
            {
                Strike(nearest, ab, size, interrupts);
                reached = 1;
            }
        }
        else
        {
            for (int i = 0; i < dummies.Length; i++)
            {
                EwDummy d = dummies[i];
                if (d == null || d.friendly) continue;
                if (!EwGeo.Contains(shape, d.transform.position, at, yaw, a, b, d.radius)) continue;
                Strike(d, ab, size, interrupts);
                reached++;
            }
        }

        if (reached > 0)
        {
            float gain = EwCombatMath.Held(abGain[ab], abGainFull[ab], heldFor);
            if (gain > 0f) AddCharge(gain);
        }
        return reached;
    }

    private void Strike(EwDummy d, int ab, float size, bool interrupts)
    {
        bool crit = Random.value * 100f < precision;
        if (crit) size *= 1f + EwTuning.CRIT_BONUS;
        float dealt = d._Hit(size, level, crit);
        InCombat();
        fightDamage += dealt;
        damageBy[ab] += dealt;
        if (interrupts)
        {
            int result = d._Interrupt();
            if (result == 0) Say("Nothing to interrupt");
            else if (result == 1) Say("Armor pip removed");
            else Say("Cast broken: " + d.title + " is Exposed");
        }
    }

    private void Mend(EwDummy d, int ab, float size)
    {
        bool crit = Random.value * 100f < precision;
        if (crit) size *= 1f + EwTuning.CRIT_BONUS;
        float restored = d._Heal(size);
        if (restored <= 0f) return;
        InCombat();
        fightHealing += restored;
        healingBy[ab] += restored;
    }

    // =====================================================================================
    // the dummies and their attacks
    // =====================================================================================
    private void TickDummies()
    {
        if (dummies == null) return;
        Vector3 feet = Feet();
        for (int i = 0; i < dummies.Length; i++)
        {
            EwDummy d = dummies[i];
            if (d == null) continue;
            d._Tick();
            int ab = d.attack;
            if (d.friendly || ab <= 0 || ab >= abilities || abShape[ab] < 0) continue;

            if (d.casting)
            {
                if (now < d.castEnd) continue;
                // The cast lands. Each client tests its own player against it.
                Vector3 source = d.transform.position;
                if (!downed && EwGeo.Contains(abShape[ab], feet, source, d.castYaw, abA[ab], abB[ab], EwTuning.BODY_RADIUS))
                {
                    float raw = EwCombatMath.HitSize(EwCombatMath.FixedValue(d.level, 2), 0f, abPower[ab]);
                    TakeHit(raw, d.level, d.title);
                }
                d._CastDone();
                d.castTelegraph = -1;
                d.nextAttack = now + abCooldown[ab];
                continue;
            }

            if (d.castTelegraph >= 0)
            {
                // an interrupt broke the cast since the last frame
                telegraphs._Clear(d.castTelegraph);
                d.castTelegraph = -1;
                d.nextAttack = now + abCooldown[ab];
            }

            if (now < d.nextAttack) continue;
            Vector3 at = d.transform.position;
            float dx = feet.x - at.x;
            float dz = feet.z - at.z;
            if (dx * dx + dz * dz > 25f * 25f)
            {
                d.nextAttack = now + 1f;          // nobody near: look again in a second
                continue;
            }
            float yaw = EwGeo.YawOf(new Vector3(dx, 0f, dz));
            int t = telegraphs._Show(EwTelegraphs.SOURCE_ENEMY, abShape[ab], at, yaw, abA[ab], abB[ab]);
            if (t < 0)
            {
                d.nextAttack = now + 1f;
                continue;
            }
            telegraphs._Timed(t, abCast[ab], 0f);
            d.casting = true;
            d.castEnd = now + abCast[ab];
            d.castTelegraph = t;
            d.castYaw = yaw;
        }
    }

    // =====================================================================================
    // the combat meter and the display
    // =====================================================================================
    private void TickMeter()
    {
        if (!inFight) return;
        if (now - lastCombat < EwTuning.COMBAT_TIMEOUT) return;
        inFight = false;
        lastFight = MeterWords("Last fight", lastCombat - fightStart);
    }

    private string MeterWords(string heading, float seconds)
    {
        if (seconds < 1f) seconds = 1f;
        string words = heading + "   " + seconds.ToString("0") + " s\n"
            + "Damage " + Mathf.RoundToInt(fightDamage).ToString() + "   " + (fightDamage / seconds).ToString("0.0") + " a second\n"
            + "Healing " + Mathf.RoundToInt(fightHealing).ToString() + "   " + (fightHealing / seconds).ToString("0.0") + " a second\n"
            + "Taken " + Mathf.RoundToInt(fightTaken).ToString() + "   stopped by Armor " + Mathf.RoundToInt(fightBlocked).ToString();
        for (int i = 1; i < abilities; i++)
        {
            if (damageBy[i] > 0f) words += "\n  " + abName[i] + "  " + Mathf.RoundToInt(damageBy[i]).ToString();
            if (healingBy[i] > 0f) words += "\n  " + abName[i] + " (heal)  " + Mathf.RoundToInt(healingBy[i]).ToString();
        }
        return words;
    }

    private void Say(string words)
    {
        note = words;
        noteUntil = Time.time + 2.5f;
    }

    private string SlotLabel(int slot)
    {
        if (inVR)
        {
            if (slot == 0) return "Main trigger";
            if (slot == 1) return "Off trigger";
            if (slot == 2) return "Wheel up";
            if (slot == 3) return "Wheel right";
            if (slot == 4) return "Wheel down";
            if (slot == 5) return "Wheel left";
            if (slot == SlotMobility) return "Jump twice";
            return "Both grips";
        }
        return desktopLabels[slot];
    }

    private void ShowHud()
    {
        if (barText != null)
        {
            string words = "Health " + Mathf.CeilToInt(health).ToString() + " / " + Mathf.CeilToInt(maxHealth).ToString()
                + "      Charge " + Mathf.FloorToInt(charge).ToString() + " / " + Mathf.RoundToInt(EwTuning.CHARGE_MAX).ToString()
                + "      Dash " + Mathf.FloorToInt(dashCharges + 0.001f).ToString() + " / " + Mathf.RoundToInt(EwTuning.DASH_CHARGES).ToString() + "\n";
            for (int slot = 0; slot < Slots; slot++)
            {
                int ab = actionSet[slot];
                if (ab <= 0) continue;
                string state = "";
                if (ab == EwAbilityTable.MENDING_ROUNDS) state = mending ? " ON" : "";
                else if (ab == EwAbilityTable.OVERDRIVE) state = overdrive ? " ON" : (now < readyAt[ab] ? " " + (readyAt[ab] - now).ToString("0.0") : "");
                else if (holding && holdSlot == slot) state = " " + Mathf.RoundToInt(Mathf.Clamp01((now - holdStart) / HoldSeconds(ab)) * 100f).ToString() + "%";
                else if (now < readyAt[ab]) state = " " + (readyAt[ab] - now).ToString("0.0");
                words += "[" + SlotLabel(slot) + "] " + abName[ab] + state + (slot == 3 ? "\n" : "    ");
            }
            barText.text = words;
        }
        if (statusText != null)
        {
            string words = "";
            if (downed) words = "DOWNED";
            else if (wheelOpen) words = wheelPick < 0 ? "Wheel: move the hand up, right, down or left" : "Wheel: " + abName[actionSet[2 + wheelPick]];
            if (now < noteUntil) words += (words.Length > 0 ? "\n" : "") + note;
            statusText.text = words;
        }
        if (meterText != null)
        {
            string words = inFight ? MeterWords("This fight", now - fightStart) : "";
            if (lastFight.Length > 0) words += (words.Length > 0 ? "\n\n" : "") + lastFight;
            if (words.Length == 0) words = "Combat meter\nHit a dummy to start a fight.";
            meterText.text = words;
        }
    }

    /// <summary>The display follows the head here, after VRChat has placed the head for this frame.</summary>
    public override void PostLateUpdate()
    {
        if (!ready || hud == null) return;
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        if (!inVR)
        {
            hud.SetPositionAndRotation(head.position + head.rotation * new Vector3(0f, 0f, 0.8f), head.rotation);
            return;
        }
        // In VR nothing is locked to the head: the display sits in front of the chest and
        // swings round the body, eased, to stay below wherever the player looks.
        hudYaw = Mathf.LerpAngle(hudYaw, head.rotation.eulerAngles.y, 1f - Mathf.Exp(-4f * Time.deltaTime));
        Quaternion around = Quaternion.Euler(0f, hudYaw, 0f);
        Vector3 feet = me.GetPosition();
        float chest = feet.y + (head.position.y - feet.y) * 0.62f;
        hud.SetPositionAndRotation(new Vector3(head.position.x, chest, head.position.z) + around * new Vector3(0f, 0f, 0.75f),
            around * Quaternion.Euler(35f, 0f, 0f));
    }
}
