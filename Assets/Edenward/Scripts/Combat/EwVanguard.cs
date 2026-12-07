using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// The Vanguard's weapons, first slice (design document, section 9, "Vanguard kit"): the
/// chain-greatsword in the main hand, swung for real in VR and by the mouse on desktop, and the
/// arm cannon on the off forearm. EwCombat keeps health, the dummies, the telegraphs and the
/// resource bar, which shows Momentum while the player is a Vanguard.
///
///   swing       VR: the blade tip's speed starts it, the main hand's travel decides it. A flick
///               of the wrist does not count; a full swing (long arc, long travel) pays more.
///               The tip's path picks a Chop, a Sweep or a Thrust. Desktop: left click swings a
///               three-hit combo, a sweep, a back-sweep and an overhead chop, each click within
///               VANGUARD_COMBO_WINDOW carrying it on; hold 0.6 s for a full swing.
///   two hands   VR: the off hand near the grip behind the main hand holds the sword too, and the
///               blade then points from the off hand through the main hand. 30% more. Desktop
///               swings are always two-handed.
///   grind       main trigger (desktop F): the chain revs; pressed into an enemy it deals hits and
///               builds Momentum fast, for up to 3 s before it must cool.
///   guard       VR: blade raised and level, hand above the chest, held still. Desktop: right
///               mouse. Halves damage from the front and builds Momentum per hit guarded.
///   Arc Shot    off trigger (desktop middle mouse): a light cannon bolt along the off arm.
///   wheels      VR: a grip opens that arm's wheel, as for the Gunslinger. A sword ability picked
///               on the main arm is used by the next real swing (or the main trigger); a cannon
///               ability picked on the off arm by the off trigger. The off hand on the sword's
///               grip opens no wheel. Desktop: the number keys use them at once.
///   Ripcord     the mobility: a dash, and the next swing within RIPCORD_WINDOW counts as full.
///   Redline     the signature: swings REDLINE_BONUS harder, Momentum twice as fast, no overheating.
///   chainsaw    every swing bites SWING_HITS times (3) over SWING_BITE_GAP seconds each, a third of
///               its damage a bite, and the abilities that land several times rev and bite the
///               chain for as long as they last (code drop 44, at the owner's request).
///
/// Threat comes later: Hold the Line and Snarl say so, and Challenge Flare provokes a dummy.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwVanguard : UdonSharpBehaviour
{
    public EwCombat combat;
    [Tooltip("The sword in the hand: local +Z from the grip to the tip, its origin at the guard.")]
    public Transform sword;
    public EwChainBlade chain;
    [Tooltip("The arm cannon: local +Z along the barrel.")]
    public Transform cannon;
    [Tooltip("The cannon's muzzle flash, scaled up for a moment when it fires.")]
    public Transform muzzleFlash;
    [Header("Desktop: where the sword and cannon sit in view, in metres from the eye")]
    public Vector3 desktopSword = new Vector3(0.3f, -0.4f, 0.6f);
    public Vector3 desktopCannon = new Vector3(-0.3f, -0.34f, 0.5f);
    [Tooltip("Desktop: the sword and cannon are drawn this much smaller in view, so the blade does not fill the screen. Swings are not affected.")]
    public float desktopSize = 0.6f;

    public const int Chop = 0;
    public const int Sweep = 1;
    public const int Thrust = 2;

    private const float TipReach = 1.24f;      // the guard to the tip
    private const float HoldAt = 0.08f;        // the main hand holds the grip this far behind the guard
    private const float GripBack = 0.36f;      // the grip runs from the guard back to here
    private const float GripFront = 0.14f;

    private VRCPlayerApi me;
    private bool inVR;
    private bool active;
    private bool twoHanded;
    private float now;

    // the swing being read, in the player's own frame so that walking and turning do not swing
    private bool tracked;
    private Vector3 prevTip;
    private Vector3 prevHand;
    private Vector3 prevBlade;
    private bool swinging;
    private float swingStart;
    private Vector3 tipAtStart;
    private float handTravel;
    private float arc;
    private bool swingTwo;
    private float lastTipSpeed;
    private float recoverUntil;
    private int flicks;
    private float flickSaidAt = -100f;

    // the grind, the guard and the cannon
    private bool mainTrigger;
    private bool offTrigger;
    private float grindHeat;
    private float overheatUntil;
    private float grindTickAt;
    private bool guarding;
    private float guardSteadySince = -1f;
    private float arcShotAt;
    private float flashUntil;

    // the chainsaw: the swing's later bites, and how long the chain is to rev and bite for an ability
    private int sawLeft;
    private float sawNext;
    private int sawKind;
    private float sawYaw;
    private float sawEach;
    private float sawUntil = -10f;

    // desktop
    private float pressAt = -1f;
    private float desktopSwingAt = -10f;
    private int desktopKind;
    private int comboStep;                    // desktop: the three-hit combo, and when its last swing went out
    private float comboAt = -10f;
    private bool comboFinisher;
    private float desktopSide = 1f;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        Show(false);
    }

    private void Show(bool on)
    {
        if (sword != null) sword.gameObject.SetActive(on);
        if (cannon != null) cannon.gameObject.SetActive(on);
        if (chain != null) chain._Hold(on, combat == null || combat._MainArmIsRight());
    }

    /// <summary>From EwCombat when the class changes: the Vanguard's weapons come out or are put away.</summary>
    public void _Equip(bool on)
    {
        active = on;
        swinging = false;
        tracked = false;
        guarding = false;
        mainTrigger = false;
        offTrigger = false;
        grindHeat = 0f;
        Show(on);
    }

    public bool _IsGuarding()
    {
        return active && guarding;
    }

    /// <summary>VR: whether the off hand holds the sword's grip too.</summary>
    public bool _TwoHanded()
    {
        return active && inVR && twoHanded;
    }

    /// <summary>VR: a trigger, from EwCombat. arm 0 is the main arm, 1 the off arm.</summary>
    public void _Trigger(int arm, bool down)
    {
        if (!active) return;
        if (arm == 0) mainTrigger = down;
        else offTrigger = down;
    }

    /// <summary>
    /// How much of a hit from `from` gets through: a raised-blade guard halves one from the front,
    /// within 120 degrees of where the player faces, and builds Momentum.
    /// </summary>
    public float _GuardFactor(Vector3 from)
    {
        if (!active || !guarding || combat == null) return 1f;
        Vector3 to = from - combat._Feet();
        to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) return 1f;
        float facing = combat._HeadYaw();
        float off = Mathf.Abs(Mathf.DeltaAngle(facing, EwGeo.YawOf(to)));
        if (off > 60f) return 1f;
        combat._AddResource(EwTuning.GUARD_MOMENTUM);
        combat._Word(combat._Feet() + Vector3.up * 1.4f, "GUARDED", false);
        return EwTuning.GUARD_CUT;
    }

    private float Scale()
    {
        if (!Utilities.IsValid(me)) return 1f;
        return Mathf.Clamp(me.GetAvatarEyeHeightAsMeters() / 1.6f, 0.3f, 3f);
    }

    // ---- every frame --------------------------------------------------------------------

    private void Update()
    {
        if (!active || !Utilities.IsValid(me) || combat == null) return;
        now = Time.time;
        if (!inVR) ReadDesktop();
        if (muzzleFlash != null)
        {
            float f = now < flashUntil ? 1f : 0f;
            muzzleFlash.localScale = new Vector3(0.09f * f, 0.09f * f, 0.09f * f);
        }
        // the cannon: a held off trigger keeps firing at its rate
        if (offTrigger && !combat._HandsBusy() && now >= arcShotAt) ArcShot();
        // the swing's later bites
        if (sawLeft > 0 && now >= sawNext)
        {
            sawLeft -= 1;
            sawNext += EwTuning.SWING_BITE_GAP;
            combat.meleeBite = true;
            SwingHit(sawKind, combat._Feet(), sawYaw, sawEach);
            combat.meleeBite = false;
        }
    }

    /// <summary>From EwCombat: an ability that lands several times is under way, so the chain revs and bites for seconds.</summary>
    public void _Saw(float seconds)
    {
        float until = Time.time + seconds;
        if (until > sawUntil) sawUntil = until;
        if (chain != null) chain._Kick();
    }

    public override void PostLateUpdate()
    {
        if (!active || !Utilities.IsValid(me) || combat == null || sword == null) return;
        now = Time.time;
        if (inVR) PlaceVR();
        else PlaceDesktop();
    }

    // ---- VR -----------------------------------------------------------------------------

    private void PlaceVR()
    {
        float scale = Scale();
        Vector3 mainPos = combat._AimFromArm(0);
        Quaternion mainRot = combat._AimRotArm(0);
        Vector3 offPos = combat._AimFromArm(1);
        Quaternion offRot = combat._AimRotArm(1);

        // two hands: the off hand on the grip behind the main hand, judged against where the grip was last frame
        Vector3 back = sword.TransformPoint(new Vector3(0f, 0f, -GripBack));
        Vector3 front = sword.TransformPoint(new Vector3(0f, 0f, -GripFront));
        float reach = EwTuning.TWO_HAND_REACH * scale;
        float distance = DistanceToSegment(offPos, back, front);
        float apart = (mainPos - offPos).magnitude;
        twoHanded = apart > 0.06f * scale && (twoHanded ? distance < reach * 1.6f : distance < reach);

        Vector3 along = mainRot * Vector3.forward;
        if (twoHanded) along = (mainPos - offPos).normalized;
        Quaternion rot = Quaternion.LookRotation(along, mainRot * Vector3.up);
        Vector3 root = mainPos + along * HoldAt;
        sword.SetPositionAndRotation(root, rot);
        if (cannon != null)
        {
            // on the off forearm, a hand's length behind the off hand, along its aim
            cannon.SetPositionAndRotation(offPos - (offRot * Vector3.forward) * 0.15f + offRot * new Vector3(0f, 0.035f, 0f), offRot);
        }

        ReadSwing(root, along, mainPos, scale);
        ReadGuard(mainPos, along, scale);
        Grind(root, along);
    }

    /// <summary>
    /// Follows the tip and the hand in the player's own frame. A swing starts on tip speed and
    /// is judged, when it ends, on how far the hand travelled and how far the blade swept.
    /// </summary>
    private void ReadSwing(Vector3 root, Vector3 along, Vector3 hand, float scale)
    {
        Vector3 origin = me.GetPosition();
        Quaternion inverse = Quaternion.Inverse(me.GetRotation());
        Vector3 tip = inverse * (root + along * TipReach - origin);
        Vector3 handHere = inverse * (hand - origin);
        Vector3 blade = inverse * along;
        float dt = Time.deltaTime;
        if (!tracked || dt <= 0f)
        {
            tracked = true;
            prevTip = tip;
            prevHand = handHere;
            prevBlade = blade;
            return;
        }
        float moved = (tip - prevTip).magnitude;
        if (moved > 0.7f * scale)
        {
            // a teleport or a respawn, not a swing
            swinging = false;
            prevTip = tip;
            prevHand = handHere;
            prevBlade = blade;
            return;
        }
        float tipSpeed = moved / dt;
        lastTipSpeed = tipSpeed;
        if (!swinging && !guarding && now >= recoverUntil && tipSpeed >= EwTuning.SWING_START * scale && !combat._WheelOpen(0))
        {
            swinging = true;
            swingStart = now;
            tipAtStart = prevTip;
            handTravel = 0f;
            arc = 0f;
            swingTwo = twoHanded;
        }
        if (swinging)
        {
            handTravel += (handHere - prevHand).magnitude;
            arc += Vector3.Angle(prevBlade, blade);
            if (twoHanded) swingTwo = true;
            if (tipSpeed < EwTuning.SWING_END * scale || now - swingStart > EwTuning.SWING_LONGEST) EndSwing(tip, blade, scale);
        }
        prevTip = tip;
        prevHand = handHere;
        prevBlade = blade;
    }

    private void EndSwing(Vector3 tip, Vector3 blade, float scale)
    {
        swinging = false;
        recoverUntil = now + EwTuning.SWING_RECOVER;
        float flick = EwTuning.SWING_FLICK * scale;
        if (handTravel < flick)
        {
            // the wrist turned and the arm stayed: no swing, and a word the first few times
            flicks += 1;
            if (flicks <= 3 || now - flickSaidAt > 30f)
            {
                flickSaidAt = now;
                combat._Say("Swing from the arm: a flick of the wrist does not count");
            }
            return;
        }
        float full = EwTuning.SWING_FULL_TRAVEL * scale;
        float strength = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((handTravel - flick) / Mathf.Max(full - flick, 0.01f)));
        bool isFull = arc >= EwTuning.SWING_FULL_ARC && handTravel >= full;

        // the tip's path, against the view: down is a Chop, along the blade a Thrust, else a Sweep
        Vector3 path = tip - tipAtStart;
        float length = path.magnitude;
        int kind = Sweep;
        if (length > 0.01f)
        {
            if (-path.y >= 0.6f * length) kind = Chop;
            else if (Vector3.Dot(path, blade) >= 0.6f * length) kind = Thrust;
        }
        // which way it lands: a Chop or a Thrust along the blade, a Sweep where the player looks
        float yaw = combat._HeadYaw();
        if (kind != Sweep)
        {
            Vector3 world = me.GetRotation() * blade;
            world.y = 0f;
            if (world.sqrMagnitude > 0.04f) yaw = EwGeo.YawOf(world);
        }
        Swing(kind, strength, isFull, swingTwo, yaw);
    }

    /// <summary>The raised-blade guard: hand above the chest, blade near level, held still a moment.</summary>
    private void ReadGuard(Vector3 hand, Vector3 along, float scale)
    {
        Vector3 feet = me.GetPosition();
        float headY = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position.y;
        float chest = feet.y + (headY - feet.y) * 0.62f;
        bool raised = hand.y > chest && Mathf.Abs(along.y) < 0.5f && !swinging && !mainTrigger;
        // steady: no swing under way and the tip barely moving
        bool steady = !swinging && now >= recoverUntil && lastTipSpeed < 1f * scale;
        if (raised && steady)
        {
            if (guardSteadySince < 0f) guardSteadySince = now;
        }
        else guardSteadySince = -1f;
        bool was = guarding;
        guarding = guardSteadySince >= 0f && now - guardSteadySince >= 0.15f;
        if (guarding && !was) combat._Say("Guard up");
    }

    // ---- desktop ------------------------------------------------------------------------

    private void ReadDesktop()
    {
        if (combat._HandsBusy()) return;

        guarding = Input.GetMouseButton(1);
        if (Input.GetMouseButtonDown(0)) pressAt = now;
        if (Input.GetMouseButtonUp(0) && pressAt >= 0f)
        {
            float held = now - pressAt;
            pressAt = -1f;
            if (!guarding && now >= recoverUntil)
            {
                // the three-hit combo: a sweep, a back-sweep, then an overhead chop that hits hardest
                if (now - comboAt > EwTuning.VANGUARD_COMBO_WINDOW || comboStep >= 3) comboStep = 0;
                comboStep += 1;
                comboAt = now;
                int kind = Sweep;
                float side = 1f;
                float step = 1f;
                if (comboStep == 2)
                {
                    side = -1f;
                    step = EwTuning.VANGUARD_COMBO_SECOND;
                }
                else if (comboStep == 3)
                {
                    kind = Chop;
                    step = EwTuning.VANGUARD_COMBO_FINISH;
                }
                bool isFull = held >= 0.6f;
                desktopSwingAt = now;
                desktopKind = kind;
                desktopSide = side;
                recoverUntil = now + EwTuning.SWING_RECOVER;
                comboFinisher = comboStep == 3;
                Swing(kind, (isFull ? 1f : 0.7f) * step, isFull, true, combat._HeadYaw());
                comboFinisher = false;
            }
        }
        mainTrigger = Input.GetKey(KeyCode.F);
        offTrigger = Input.GetMouseButton(2);
    }

    private void PlaceDesktop()
    {
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Quaternion look = head.rotation;
        // at rest the blade leans up and in, low in the corner; a swing plays a short arc of its kind; a guard holds it level across the view
        Quaternion pose = Quaternion.Euler(-38f, -28f, 0f);
        Vector3 place = desktopSword;
        float t = (now - desktopSwingAt) / 0.28f;
        if (guarding)
        {
            pose = Quaternion.Euler(-8f, -88f, 0f);
            place = new Vector3(0.2f, -0.2f, 0.55f);
        }
        else if (t >= 0f && t < 1f)
        {
            float e = Mathf.Sin(t * Mathf.PI * 0.5f);
            if (desktopKind == Chop) pose = Quaternion.Euler(Mathf.Lerp(-80f, 50f, e), -6f, 0f);
            else if (desktopKind == Sweep) pose = Quaternion.Euler(-10f, Mathf.Lerp(70f, -70f, e) * desktopSide, 0f);
            else
            {
                pose = Quaternion.Euler(-5f, -4f, 0f);
                place = desktopSword + new Vector3(-0.08f, 0.1f, 0.25f * Mathf.Sin(t * Mathf.PI));
            }
        }
        Quaternion rot = look * pose;
        Vector3 root = head.position + look * place;
        sword.SetPositionAndRotation(root, rot);
        sword.localScale = new Vector3(desktopSize, desktopSize, desktopSize);
        if (cannon != null)
        {
            cannon.SetPositionAndRotation(head.position + look * desktopCannon, look);
            cannon.localScale = new Vector3(desktopSize, desktopSize, desktopSize);
        }
        // the grind on desktop reaches 2 m ahead from the eye along the view, level
        Vector3 ahead = look * Vector3.forward;
        ahead.y = 0f;
        if (ahead.sqrMagnitude < 0.0001f) ahead = Vector3.forward;
        ahead = ahead.normalized;
        Vector3 from = head.position + Vector3.down * 0.5f;
        Grind(from, ahead * (2f / TipReach));
    }

    // ---- what a swing, the grind and the cannon do ----------------------------------------

    /// <summary>A swing lands: its telegraph flashes and it hits what the shape covers.</summary>
    private void Swing(int kind, float strength, bool isFull, bool twoHands, float yaw)
    {
        // a sword ability picked on the main arm goes out with this swing, in its place
        if (combat._UsePicked(0))
        {
            if (chain != null) chain._Kick();
            return;
        }
        if (combat._RipcordFresh()) isFull = true;          // the first swing out of a Ripcord
        float scale = strength;
        if (isFull) scale *= 1f + EwTuning.SWING_FULL_BONUS;
        if (twoHands) scale *= 1f + EwTuning.TWO_HAND_BONUS;
        if (combat._Redline()) scale *= 1f + EwTuning.REDLINE_BONUS;
        Vector3 at = combat._Feet();
        // a chainsaw: the swing bites SWING_HITS times, a share of its damage each; Momentum comes with the first
        int bites = Mathf.Max(1, Mathf.RoundToInt(EwTuning.SWING_HITS));
        float each = scale / bites;
        int reached = SwingHit(kind, at, yaw, each);
        if (bites > 1)
        {
            sawKind = kind;
            sawYaw = yaw;
            sawEach = each;
            sawLeft = bites - 1;
            sawNext = now + EwTuning.SWING_BITE_GAP;
            _Saw(EwTuning.SWING_BITE_GAP * bites + 0.05f);
        }
        if (reached > 0)
        {
            float momentum = Mathf.Min(reached, 3) * EwTuning.SWING_MOMENTUM;
            if (isFull) momentum += 3f;
            if (twoHands) momentum += 2f;
            if (comboFinisher) momentum += EwTuning.VANGUARD_COMBO_MOMENTUM;
            combat._AddResource(momentum);
            if (chain != null) chain._Kick();
        }
        if (isFull) combat._Word(at + Vector3.up * 1.6f + EwGeo.Forward(yaw) * 1.2f, "FULL SWING", true);
        else if (comboFinisher && reached > 0) combat._Word(at + Vector3.up * 1.6f + EwGeo.Forward(yaw) * 1.2f, "COMBO", true);
    }

    /// <summary>One bite of a swing: the shape of a Chop, a Sweep or a Thrust at scale. Returns how many foes it reached.</summary>
    private int SwingHit(int kind, Vector3 at, float yaw, float scale)
    {
        int swing = EwAbilityTable.CHAIN_SWING;
        int reached;
        if (kind == Chop) reached = combat._MeleeShape(swing, EwGeo.SHAPE_RECT, at, yaw, EwTuning.SWING_CHOP_LENGTH, 1.2f, 1.5f * scale, 0);
        else if (kind == Sweep) reached = combat._MeleeShape(swing, EwGeo.SHAPE_CONE, at, yaw, EwTuning.SWING_SWEEP_RADIUS, 110f, 1f * scale, 0);
        else reached = combat._MeleeShape(swing, EwGeo.SHAPE_RECT, at, yaw, EwTuning.SWING_THRUST_LENGTH, 0.8f, 1.2f * scale, 2);
        if (reached > 0 && chain != null) chain._Kick();
        return reached;
    }

    /// <summary>
    /// The grind: the trigger revs the chain, and a revving blade pressed into an enemy deals
    /// hits and builds Momentum on a beat, until it overheats and must cool.
    /// </summary>
    private void Grind(Vector3 root, Vector3 along)
    {
        bool revving = mainTrigger && !combat.uiOpen && now >= overheatUntil;
        EwDummy bitten = revving ? BladeIn(root, along) : null;
        bool sawing = now < sawUntil;                      // a several-hit ability or a swing's bites
        if (chain != null) chain._Rev(revving || sawing, bitten != null || sawing);
        if (bitten == null)
        {
            grindHeat = Mathf.Max(0f, grindHeat - Time.deltaTime);
            return;
        }
        grindHeat += Time.deltaTime;
        if (grindHeat >= EwTuning.GRIND_SECONDS && !combat._Redline())
        {
            grindHeat = 0f;
            overheatUntil = now + EwTuning.GRIND_COOL;
            combat._Say("The chain overheats: let it cool");
            return;
        }
        if (now < grindTickAt) return;
        grindTickAt = now + 0.5f;
        float scale = twoHanded || !inVR ? 1f + EwTuning.TWO_HAND_BONUS : 1f;
        if (combat._StrikeOne(EwAbilityTable.CHAIN_SWING, bitten, EwTuning.GRIND_HITS * 0.5f * scale)) combat._AddResource(EwTuning.GRIND_MOMENTUM * 0.5f);
    }

    /// <summary>The enemy the blade is pressed into, if any: points along the blade inside a dummy's body.</summary>
    private EwDummy BladeIn(Vector3 root, Vector3 along)
    {
        EwDummy[] dummies = combat.dummies;
        if (dummies == null) return null;
        for (int i = 0; i < dummies.Length; i++)
        {
            EwDummy d = dummies[i];
            if (d == null || d.away || d.disposition == EwDummy.Friendly) continue;
            Vector3 p = d.transform.position;
            float top = p.y + d._TextHeight() + 0.2f;
            float reach = d.radius + 0.08f;
            for (int k = 1; k <= 5; k++)
            {
                Vector3 q = root + along * (TipReach * k / 5f);
                float dx = q.x - p.x;
                float dz = q.z - p.z;
                if (dx * dx + dz * dz <= reach * reach && q.y >= p.y - 0.1f && q.y <= top) return d;
            }
        }
        return null;
    }

    /// <summary>The cannon's light bolt along the off arm, at its rate. On desktop along the view.</summary>
    private void ArcShot()
    {
        arcShotAt = now + EwTuning.ARC_SHOT_RATE;
        flashUntil = now + 0.06f;
        float yaw = inVR ? EwGeo.YawOf(Flat(combat._AimRotArm(1) * Vector3.forward)) : combat._HeadYaw();
        int reached = combat._MeleeShape(EwAbilityTable.ARC_SHOT, EwGeo.SHAPE_RECT, combat._Feet(), yaw, 20f, 0.6f, EwTuning.ARC_SHOT_HITS, 1);
        if (reached > 0) combat._AddResource(EwTuning.ARC_SHOT_MOMENTUM);
    }

    private Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        if (v.sqrMagnitude < 0.0001f) return Vector3.forward;
        return v;
    }

    private float DistanceToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float length = ab.sqrMagnitude;
        if (length < 0.000001f) return (p - a).magnitude;
        float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / length);
        return (p - (a + ab * t)).magnitude;
    }
}
