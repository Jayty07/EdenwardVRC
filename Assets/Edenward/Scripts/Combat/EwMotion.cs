using UdonSharp;
using UnityEngine;
using VRC.SDKBase;
using VRC.Udon.Common;

/// <summary>
/// How the player moves beyond VRChat's own walk and jump (design document, section 10, and the
/// movement pivot of 27 November 2026, after Destiny 2): each class's own jump in the air, the
/// slide, a jump just after running off a ledge, and landings that are seen and heard.
///
/// Every one of them goes up as well as along (the owner's request of 27 November 2026):
///
///   Gunslinger  Triple Jump    two more jumps in the air, each turning toward the stick
///   Vanguard    Catapult Lift  a rocket burst upward; jump again high up to slam down
///   Mender      Burst Glide    a burst up and forward, then a slow glide; jump again to drop
///   Weaver      Thread Pull    a thread pulls the player to a surface and flings them up over its edge
///   Shade       Shadow Blink   a blink that always angles upward, steeper as the head looks up
///   Tinkerer    Hover Jets     climb while jump is held, hold still when it is let go; tap it to drop
///
/// The slide: crouch while sprinting (VRChat's crouch key on desktop, a real crouch in VR, as the
/// Settings page's crouch detection measures it). It starts faster than a sprint and slows to a
/// run, and a jump out of it keeps its speed and goes higher than a jump.
///
/// Every move sets the player's velocity with VRChat's SetVelocity, which also lifts the player
/// off the ground for that frame, so a slide or a glide holds its speed by setting it each frame.
/// A dash, a movement ability, a class change, being downed or a cutscene ends whatever is going.
///
/// It has no Update of its own: the combat manager calls _Tick once a frame, after its own sprint.
/// What each move looks and sounds like is EwFx's (_Travel), and the other players are sent the
/// same through the player object.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwMotion : UdonSharpBehaviour
{
    [Header("Parts, set by Edenward > Build proving ground")]
    public EwCombat combat;
    public EwFx fx;
    [Tooltip("For the VR comfort vignette.")]
    public EwScreenFx screenFx;
    [Tooltip("The opening cinematic, if the scene has it: jump only skips while it plays.")]
    public EwCinePlayer cine;
    [Tooltip("What a thread can catch on and what a blink stops short of.")]
    public int groundLayers = 2049;
    [HideInInspector] public bool comfortOn = true;     // the Settings page's vignette

    // what is going now, if anything that lasts
    private const int TechNone = 0;
    private const int TechLift = 1;      // the Vanguard's jets just after the burst
    private const int TechSlam = 2;
    private const int TechGlide = 3;
    private const int TechPull = 4;
    private const int TechHover = 5;
    private const int TechSlide = 6;

    private VRCPlayerApi me;
    private bool ready;
    private bool inVR;
    private float now;

    // speeds from the combat manager, once the world's are read
    private float runSpeed = 7f;
    private float sprintSpeed = 10.5f;
    private float jumpSpeed = 6.6f;
    private float gravity = 13.7f;

    // input
    private float stickX;
    private float stickY;

    // the body, measured each frame: VRChat does not report the local player's velocity everywhere
    private Vector3 lastPos;
    private bool haveLast;
    private Vector3 measured;
    private bool grounded;
    private float leftGroundAt = -10f;
    private bool jumpedThisAir;          // a jump from the ground (or the ledge's grace) left it
    private float fallSpeed;             // the fastest it fell this time in the air
    private int airUses;                 // class jumps used since the ground

    // the move that lasts
    private int tech;
    private float techStart;
    private float techUntil;
    private Vector3 techWay;
    private Vector3 techPoint;
    private float techSpeed;
    private int techMove = -1;           // the effect it left running, to stop
    private float hoverFuel = 1f;
    private bool hoverClimb;             // jump is held: the jets climb
    private bool hoverTapDrops;          // a press after the first: a quick tap drops
    private float hoverPressAt;
    private float liftAt = -10f;          // when the Vanguard's lift fired
    private float threadReadyAt;
    private float sprintFor;             // seconds of sprint since the last slide
    private bool blinkCarry;             // after a blink, its speed is set on the next frame
    private Vector3 blinkVelocity;

    // the comfort vignette
    private float comfortKick;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        ready = Utilities.IsValid(me);
    }

    /// <summary>From the combat manager once it has set the player's speeds: run, sprint, the jump's speed and gravity, all in metres and seconds.</summary>
    public void _Speeds(float run, float sprint, float jump, float g)
    {
        runSpeed = Mathf.Max(1f, run);
        sprintSpeed = Mathf.Max(runSpeed, sprint);
        jumpSpeed = Mathf.Max(1f, jump);
        gravity = Mathf.Max(1f, g);
    }

    public override void InputMoveHorizontal(float value, UdonInputEventArgs args)
    {
        stickX = value;
    }

    public override void InputMoveVertical(float value, UdonInputEventArgs args)
    {
        stickY = value;
    }

    /// <summary>
    /// Jump. On the ground, or just after running off a ledge, it is a jump from the ground; out of
    /// a slide it keeps the slide's speed. In the air it is the class's own jump.
    /// </summary>
    public override void InputJump(bool value, UdonInputEventArgs args)
    {
        if (!Usable()) return;
        now = Time.time;
        if (!value)
        {
            // the Tinkerer's jets stop climbing when jump is let go; a quick tap drops
            if (tech == TechHover)
            {
                hoverClimb = false;
                if (hoverTapDrops && now - hoverPressAt < 0.22f) EndTech(true);
            }
            return;
        }
        jumpPressAt = now;
        if (tech == TechSlide)
        {
            // a jump out of a slide keeps its speed and goes higher: the slide-jump of shooters since Halo
            Vector3 carry = techWay * SlideSpeed();
            EndTech(false);
            me.SetVelocity(new Vector3(carry.x, jumpSpeed * EwTuning.SLIDE_JUMP, carry.z));
            jumpedThisAir = true;
            comfortKick = 0.6f;
            return;
        }
        // On the ground as of the last frame: VRChat's own jump. This reads the last frame's state,
        // because VRChat may already have lifted the player off the ground for this very press.
        if (grounded)
        {
            jumpedThisAir = true;
            return;
        }
        if (!jumpedThisAir && airUses == 0 && tech == TechNone && now - leftGroundAt <= EwTuning.COYOTE_SECONDS)
        {
            // ran off a ledge a moment ago: still a jump from the ground
            Vector3 v = Velocity();
            me.SetVelocity(new Vector3(v.x, jumpSpeed, v.z));
            jumpedThisAir = true;
            return;
        }
        AirJump();
    }

    private float jumpPressAt = -10f;

    /// <summary>A dash, a movement ability or a class change: whatever was going stops, and the player keeps the speed they have.</summary>
    public void _Cut()
    {
        if (tech != TechNone) EndTech(false);
        blinkCarry = false;
    }

    /// <summary>Once a frame, from the combat manager.</summary>
    public void _Tick(float dt)
    {
        if (!ready) return;
        now = Time.time;
        Measure(dt);
        bool usable = Usable();
        if (!usable && tech != TechNone) EndTech(false);

        if (blinkCarry)
        {
            blinkCarry = false;
            if (usable) me.SetVelocity(blinkVelocity);
        }

        // While a move sets the velocity each frame VRChat counts the player as off the ground, so
        // what lasts measures the ground with a ray of its own (TickTech) and landings wait for it.
        bool onGround = me.IsPlayerGrounded();
        if (onGround && !grounded && tech == TechNone) Landed();
        if (!onGround && grounded) leftGroundAt = now;
        grounded = onGround;
        if (grounded && tech == TechNone && now - jumpPressAt > 0.25f) jumpedThisAir = false;
        if (!grounded)
        {
            float down = -measured.y;
            if (down > fallSpeed) fallSpeed = down;
        }

        // the Tinkerer's tank fills on the ground
        if (grounded && hoverFuel < 1f) hoverFuel = Mathf.Min(1f, hoverFuel + dt / Mathf.Max(0.1f, EwTuning.HOVER_REFILL));

        if (usable)
        {
            TickSlideStart(dt);
            TickTech(dt);
        }
        TickComfort(dt);
    }

    // =====================================================================================
    // the class jumps
    // =====================================================================================

    private void AirJump()
    {
        int cls = combat._Class();
        // a second press ends a glide or a pull, climbs again on the jets, or turns the Vanguard's lift into a slam
        if (tech == TechHover)
        {
            hoverClimb = true;
            hoverTapDrops = true;
            hoverPressAt = now;
            return;
        }
        if (tech == TechGlide || tech == TechPull)
        {
            EndTech(true);
            return;
        }
        if (cls == EwClassData.VANGUARD && airUses >= 1)
        {
            Slam();
            return;
        }
        int most = cls == EwClassData.GUNSLINGER ? Mathf.RoundToInt(EwTuning.TRIPLE_JUMPS) : 1;
        if (airUses >= most) return;
        if (cls == EwClassData.TINKERER && hoverFuel < 0.1f)
        {
            combat._Say("Hover jets empty: they fill on the ground");
            return;
        }
        if (!combat._SpendDash(EwTuning.CLASS_JUMP_COST)) return;
        airUses++;
        comfortKick = 1f;
        if (cls == EwClassData.GUNSLINGER) TripleJump();
        else if (cls == EwClassData.VANGUARD) Catapult();
        else if (cls == EwClassData.MENDER) Glide();
        else if (cls == EwClassData.WEAVER) Thread();
        else if (cls == EwClassData.SHADE) Blink();
        else Hover();
    }

    /// <summary>Gunslinger: a jump in the air, the second lower than the first, each turning the player toward the stick.</summary>
    private void TripleJump()
    {
        float up = jumpSpeed * EwTuning.TRIPLE_JUMP * (airUses >= 2 ? 0.8f : 1f);
        Vector3 v = Steered(Velocity(), EwTuning.AIR_STEER, runSpeed);
        me.SetVelocity(new Vector3(v.x, up, v.z));
        Show(EwFxTable.MOVE_TRIPLE, true, Feet(), Feet(), 0f);
    }

    /// <summary>Vanguard: a rocket burst upward that carries the speed it had a little further. A second press high up slams.</summary>
    private void Catapult()
    {
        Vector3 v = Steered(Velocity(), EwTuning.AIR_STEER * 0.5f, 0f) * EwTuning.CATAPULT_PUSH;
        float cap = sprintSpeed * 1.2f;
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        if (flat.magnitude > cap) flat = flat.normalized * cap;
        me.SetVelocity(new Vector3(flat.x, jumpSpeed * EwTuning.CATAPULT, flat.z));
        liftAt = now;
        StartTech(TechLift, 0.45f, EwFxTable.MOVE_CATAPULT, Feet(), Feet());
    }

    private void Slam()
    {
        float height = HeightAboveGround();
        if (height < EwTuning.SLAM_HEIGHT) return;
        // not straight out of the lift: the burst has to carry the Vanguard up first
        if (now - liftAt < EwTuning.SLAM_AFTER) return;
        if (tech != TechNone) EndTech(false);
        Vector3 v = Velocity();
        me.SetVelocity(new Vector3(v.x * 0.3f, -EwTuning.SLAM_SPEED, v.z * 0.3f));
        airUses++;
        comfortKick = 1f;
        StartTech(TechSlam, 4f, EwFxTable.MOVE_SLAM, Feet(), Feet());
    }

    /// <summary>Mender: a burst up and the way the player moves, then a slow glide that holds its speed and turns toward the stick.</summary>
    private void Glide()
    {
        Vector3 v = Velocity();
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        Vector3 way = StickWay();
        if (way.sqrMagnitude < 0.01f) way = flat.sqrMagnitude > 0.25f ? flat.normalized : Facing();
        techSpeed = Mathf.Max(flat.magnitude, runSpeed) + EwTuning.GLIDE_BURST;
        techWay = way;
        // it rises first, as a Warlock's glide started on the way up glides upward, then eases into the sink
        me.SetVelocity(new Vector3(way.x * techSpeed, Mathf.Max(v.y, EwTuning.GLIDE_LIFT), way.z * techSpeed));
        StartTech(TechGlide, EwTuning.GLIDE_SECONDS, EwFxTable.MOVE_GLIDE, Feet(), Feet());
    }

    /// <summary>
    /// Weaver: a thread from the off hand along its aim (the head's on desktop). If it catches a
    /// surface within reach it pulls the player there; on cooldown, or with nothing to catch, the
    /// jump is a plain hop.
    /// </summary>
    private void Thread()
    {
        Vector3 origin = combat._AimFromArm(1);
        Vector3 way = combat._AimWayArm(1);
        bool caught = false;
        Vector3 point = Vector3.zero;
        if (now >= threadReadyAt && way.sqrMagnitude > 0.5f)
        {
            RaycastHit hit;
            if (Physics.Raycast(origin, way.normalized, out hit, EwTuning.THREAD_RANGE, groundLayers, QueryTriggerInteraction.Ignore))
            {
                caught = true;
                point = hit.point;
            }
        }
        if (caught)
        {
            techPoint = point;
            techSpeed = Mathf.Max(Velocity().magnitude, runSpeed);
            threadReadyAt = now + EwTuning.THREAD_COOLDOWN;
            StartTech(TechPull, 1.6f, EwFxTable.MOVE_THREAD, Feet(), techPoint);
            return;
        }
        if (now < threadReadyAt) combat._Say("Thread ready in " + (threadReadyAt - now).ToString("0.0") + " s");
        Vector3 v = Steered(Velocity(), EwTuning.AIR_STEER, runSpeed);
        me.SetVelocity(new Vector3(v.x, jumpSpeed * 0.85f, v.z));
        Show(EwFxTable.MOVE_HOP, true, Feet(), Feet(), 0f);
    }

    /// <summary>
    /// Shade: a blink the way the player moves (or faces), always angled upward: BLINK_MIN above
    /// level at the least, and steeper as the head looks up, to BLINK_UP. It rises a little more on
    /// top, stops short of any wall or ceiling, and keeps a run's speed.
    /// </summary>
    private void Blink()
    {
        Vector3 start = Feet();
        Vector3 way = StickWay();
        Vector3 v = Velocity();
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        if (way.sqrMagnitude < 0.01f) way = flat.sqrMagnitude > 0.25f ? flat.normalized : Facing();
        Vector3 look = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation * Vector3.forward;
        float pitch = Mathf.Asin(Mathf.Clamp(look.y, -1f, 1f)) * Mathf.Rad2Deg;
        // always upward at an angle: never flatter than BLINK_MIN, steeper as the head looks up, to BLINK_UP
        pitch = Mathf.Clamp(pitch, EwTuning.BLINK_MIN, EwTuning.BLINK_UP) * Mathf.Deg2Rad;
        Vector3 aim = way * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch);
        float reach = EwTuning.BLINK_DISTANCE;
        RaycastHit hit;
        Vector3 chest = start + Vector3.up;
        if (Physics.Raycast(chest, aim, out hit, reach, groundLayers, QueryTriggerInteraction.Ignore))
        {
            reach = Mathf.Max(0f, hit.distance - EwTuning.BODY_RADIUS - 0.2f);
        }
        Vector3 end = chest + aim * reach;
        float rise = EwTuning.BLINK_RISE;
        if (Physics.Raycast(end, Vector3.up, out hit, rise + 1.2f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            rise = Mathf.Max(0f, hit.distance - 1.2f);
        }
        // the body lands with its feet a metre under the chest's line; never into the floor
        Vector3 landing = end - Vector3.up + Vector3.up * rise;
        if (Physics.Raycast(end, Vector3.down, out hit, 1.2f, groundLayers, QueryTriggerInteraction.Ignore))
        {
            landing.y = Mathf.Max(landing.y, hit.point.y + 0.05f);
        }
        me.TeleportTo(landing, me.GetRotation());
        // the speed is set on the next frame, after the teleport has happened
        float keep = Mathf.Max(flat.magnitude, runSpeed);
        blinkVelocity = new Vector3(way.x * keep, 1f, way.z * keep);
        blinkCarry = true;
        Show(EwFxTable.MOVE_BLINK, true, start, landing, 0f);
    }

    /// <summary>
    /// Tinkerer: jets that climb while jump is held and hold the player still in the air when it is
    /// let go, slow enough to aim, while the tank lasts. A quick tap of jump drops.
    /// </summary>
    private void Hover()
    {
        Vector3 v = Velocity();
        hoverClimb = true;                   // the press that lit them is still held
        hoverTapDrops = false;
        hoverPressAt = now;
        me.SetVelocity(new Vector3(v.x * 0.5f, Mathf.Max(v.y, EwTuning.HOVER_CLIMB), v.z * 0.5f));
        StartTech(TechHover, EwTuning.HOVER_SECONDS * hoverFuel + 0.5f, EwFxTable.MOVE_HOVER, Feet(), Feet());
    }

    // =====================================================================================
    // the slide
    // =====================================================================================

    private void TickSlideStart(float dt)
    {
        bool sprinting = combat._Sprinting();
        if (sprinting) sprintFor += dt;
        if (tech != TechNone || !grounded || !sprinting || sprintFor < EwTuning.SLIDE_REARM) return;
        float share = combat._CrouchShare();
        if (share <= 0f) return;
        float standing = me.GetAvatarEyeHeightAsMeters();
        if (standing < 0.1f) return;
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        if (head.position.y - me.GetPosition().y >= standing * share) return;
        Vector3 flat = new Vector3(measured.x, 0f, measured.z);
        techWay = flat.sqrMagnitude > 1f ? flat.normalized : Facing();
        sprintFor = 0f;
        comfortKick = 0.6f;
        StartTech(TechSlide, EwTuning.SLIDE_SECONDS, EwFxTable.MOVE_SLIDE, Feet(), Feet());
    }

    /// <summary>The slide's speed now: from SLIDE_BOOST times a sprint down to a run, in a straight line over its time.</summary>
    private float SlideSpeed()
    {
        float t = Mathf.Clamp01((now - techStart) / Mathf.Max(0.05f, EwTuning.SLIDE_SECONDS));
        return Mathf.Lerp(sprintSpeed * EwTuning.SLIDE_BOOST, runSpeed, t);
    }

    // =====================================================================================
    // what lasts, each frame
    // =====================================================================================

    private void TickTech(float dt)
    {
        if (tech == TechNone) return;
        if (now >= techUntil)
        {
            EndTech(true);
            return;
        }
        Vector3 v = Velocity();
        float height = HeightAboveGround();
        bool near = height < 0.25f && now - techStart > 0.2f;
        if (tech == TechSlide)
        {
            if (height > 0.6f && now - techStart > 0.1f)
            {
                // off an edge: the slide's speed carries into the fall
                EndTech(true);
                return;
            }
            float s = SlideSpeed();
            me.SetVelocity(new Vector3(techWay.x * s, Mathf.Min(v.y, -2f), techWay.z * s));
        }
        else if (tech == TechGlide)
        {
            if (near)
            {
                EndTech(true);
                Landed();
                return;
            }
            Vector3 want = StickWay();
            if (want.sqrMagnitude > 0.01f) techWay = Vector3.RotateTowards(techWay, want, EwTuning.GLIDE_TURN * Mathf.Deg2Rad * dt, 0f);
            // the burst eases back to a run's speed
            techSpeed = Mathf.MoveTowards(techSpeed, runSpeed, EwTuning.GLIDE_BURST * dt * 2f);
            float y = Mathf.MoveTowards(v.y, -EwTuning.GLIDE_FALL, gravity * 0.6f * dt);
            me.SetVelocity(new Vector3(techWay.x * techSpeed, y, techWay.z * techSpeed));
        }
        else if (tech == TechHover)
        {
            if (near && v.y <= 0.1f)
            {
                EndTech(true);
                Landed();
                return;
            }
            hoverFuel = Mathf.Max(0f, hoverFuel - dt * (hoverClimb ? 1.5f : 1f) / Mathf.Max(0.1f, EwTuning.HOVER_SECONDS));
            Vector3 want = StickWay() * (runSpeed * EwTuning.HOVER_SPEED);
            Vector3 flat = Vector3.MoveTowards(new Vector3(v.x, 0f, v.z), want, runSpeed * 3f * dt);
            // the jets climb while jump is held and hold the height when it is let go
            float y = Mathf.MoveTowards(v.y, hoverClimb ? EwTuning.HOVER_CLIMB : 0f, gravity * 1.5f * dt);
            me.SetVelocity(new Vector3(flat.x, y, flat.z));
            if (hoverFuel <= 0f) EndTech(true);
        }
        else if (tech == TechPull)
        {
            Vector3 body = Feet() + Vector3.up;
            Vector3 to = techPoint - body;
            float left = to.magnitude;
            // there, or caught on something on the way: it lets go
            if (left < 1.8f || (now - techStart > 0.35f && measured.magnitude < 2f))
            {
                EndTech(true);
                return;
            }
            // it pulls harder for its first moment, up to its full speed
            techSpeed = Mathf.MoveTowards(techSpeed, EwTuning.THREAD_SPEED, EwTuning.THREAD_SPEED * 6f * dt);
            me.SetVelocity(to / left * techSpeed);
        }
        else if (tech == TechSlam)
        {
            if (height < 0.6f)
            {
                // the ground: the shockwave, and the fall is left to VRChat for its last few centimetres
                EndTech(false);
                Vector3 at = Feet();
                at.y -= Mathf.Max(0f, height);
                Show(EwFxTable.MOVE_IMPACT, true, at, at, 0f);
                comfortKick = 0.8f;
                fallSpeed = 0f;
                airUses = 0;
                jumpedThisAir = false;
                me.SetVelocity(new Vector3(0f, -4f, 0f));
                return;
            }
            // a breath at the top, then the dive
            if (now - techStart < EwTuning.SLAM_HANG) me.SetVelocity(new Vector3(v.x * 0.2f, 0f, v.z * 0.2f));
            else me.SetVelocity(new Vector3(v.x, -EwTuning.SLAM_SPEED, v.z));
        }
        // TechLift only waits for its jets to burn out
    }

    private void StartTech(int kind, float seconds, int move, Vector3 at, Vector3 to)
    {
        if (tech != TechNone) EndTech(false);
        tech = kind;
        techStart = now;
        techUntil = now + seconds;
        techMove = move;
        Show(move, true, at, to, seconds);
    }

    /// <summary>Ends what lasts. letGo: it ran its course or the player let it go, so a thread flings and a glide keeps its speed.</summary>
    private void EndTech(bool letGo)
    {
        int was = tech;
        tech = TechNone;
        if (techMove >= 0) Show(techMove, false, Feet(), Feet(), 0f);
        techMove = -1;
        if (!letGo || !Usable()) return;
        if (was == TechPull)
        {
            Vector3 v = Velocity();
            me.SetVelocity(new Vector3(v.x * 0.6f, Mathf.Max(v.y * 0.6f, 0f) + EwTuning.THREAD_FLING, v.z * 0.6f));
        }
    }

    /// <summary>Back on the ground: dust for a landing worth seeing, and the class jump is ready again.</summary>
    private void Landed()
    {
        Vector3 at = Feet();
        if (fallSpeed >= EwTuning.LAND_HARD) Show(EwFxTable.MOVE_LAND_HARD, true, at, at, 0f);
        else if (fallSpeed >= EwTuning.LAND_SOFT && fx != null) fx._Travel(me, EwFxTable.MOVE_LAND, true, at, at, 0f);
        if (tech == TechLift) EndTech(false);
        fallSpeed = 0f;
        airUses = 0;
    }

    // =====================================================================================
    // the VR comfort vignette
    // =====================================================================================

    /// <summary>
    /// In VR, with the Settings page's vignette on, the edges of the view darken as the player
    /// moves faster than VIGNETTE_FROM, most at VIGNETTE_FULL, and for a moment at each burst.
    /// Seeing less of the world rush past at the sides is the usual cure for sickness in smooth
    /// movement; it is not drawn on desktop.
    /// </summary>
    private void TickComfort(float dt)
    {
        if (screenFx == null) return;
        comfortKick = Mathf.MoveTowards(comfortKick, 0f, dt * 2.5f);
        float level = 0f;
        if (inVR && comfortOn)
        {
            float speed = measured.magnitude;
            level = Mathf.Clamp01((speed - EwTuning.VIGNETTE_FROM) / Mathf.Max(0.1f, EwTuning.VIGNETTE_FULL - EwTuning.VIGNETTE_FROM));
            level = Mathf.Max(level, comfortKick * 0.7f);
        }
        screenFx._Comfort(level);
    }

    // =====================================================================================
    // small helpers
    // =====================================================================================

    private bool Usable()
    {
        return ready && combat != null && combat._IsReady() && !combat._Downed() && !combat._Dashing() && (cine == null || !cine._Busy());
    }

    private void Measure(float dt)
    {
        Vector3 pos = me.GetPosition();
        if (haveLast && dt > 0.0001f)
        {
            Vector3 step = pos - lastPos;
            // a jump of over 2 m in a frame is a teleport, such as a blink, and is left out
            if (step.sqrMagnitude < 4f) measured = Vector3.Lerp(measured, step / dt, 1f - Mathf.Exp(-dt * 20f));
        }
        lastPos = pos;
        haveLast = true;
    }

    /// <summary>The player's velocity: VRChat's own, or the measured one where VRChat reports less.</summary>
    private Vector3 Velocity()
    {
        Vector3 v = me.GetVelocity();
        if (v.sqrMagnitude < measured.sqrMagnitude * 0.25f) v = measured;
        return v;
    }

    private Vector3 Feet()
    {
        return me.GetPosition();
    }

    /// <summary>Which way the head faces, on the map.</summary>
    private Vector3 Facing()
    {
        Vector3 f = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).rotation * Vector3.forward;
        f.y = 0f;
        if (f.sqrMagnitude < 0.0001f) f = me.GetRotation() * Vector3.forward;
        f.y = 0f;
        return f.normalized;
    }

    /// <summary>The way the movement stick points, on the map, relative to where the head faces; zero when it is near the middle.</summary>
    private Vector3 StickWay()
    {
        float push = Mathf.Sqrt(stickX * stickX + stickY * stickY);
        if (push < 0.2f) return Vector3.zero;
        Vector3 f = Facing();
        Vector3 r = new Vector3(f.z, 0f, -f.x);
        Vector3 way = f * stickY + r * stickX;
        return way.normalized;
    }

    /// <summary>A velocity turned toward the stick by share (0 to 1), at no less than least metres a second across the ground. Its height speed is kept.</summary>
    private Vector3 Steered(Vector3 v, float share, float least)
    {
        Vector3 flat = new Vector3(v.x, 0f, v.z);
        float speed = Mathf.Max(flat.magnitude, least);
        Vector3 want = StickWay();
        if (want.sqrMagnitude < 0.01f)
        {
            if (flat.sqrMagnitude < 0.01f) return new Vector3(0f, v.y, 0f);
            Vector3 kept = flat.normalized * speed;
            return new Vector3(kept.x, v.y, kept.z);
        }
        Vector3 heading = flat.sqrMagnitude > 0.01f ? flat.normalized : want;
        Vector3 way = Vector3.Slerp(heading, want, Mathf.Clamp01(share)).normalized;
        return new Vector3(way.x * speed, v.y, way.z * speed);
    }

    private float HeightAboveGround()
    {
        RaycastHit hit;
        Vector3 origin = Feet() + Vector3.up * 0.1f;
        if (Physics.Raycast(origin, Vector3.down, out hit, 60f, groundLayers, QueryTriggerInteraction.Ignore)) return hit.distance - 0.1f;
        return 60f;
    }

    /// <summary>Plays a move's effect here and sends it to the other players. on false stops what it left running.</summary>
    private void Show(int move, bool on, Vector3 at, Vector3 to, float seconds)
    {
        if (fx != null) fx._Travel(me, move, on, at, to, seconds);
        combat._SendTravel(move, on, at, to, seconds);
    }

    // ---- for the meter panel's movement line ----

    public string _Line()
    {
        string[] names = EwClassData.JumpName();
        int cls = Mathf.Clamp(combat._Class(), 0, names.Length - 1);
        string line = names[cls];
        if (cls == EwClassData.TINKERER) line += " " + Mathf.RoundToInt(hoverFuel * 100f).ToString() + "%";
        if (cls == EwClassData.WEAVER && now < threadReadyAt) line += " " + (threadReadyAt - now).ToString("0.0") + " s";
        if (tech == TechSlide) line += "   SLIDE";
        else if (tech == TechGlide) line += "   GLIDE";
        else if (tech == TechHover) line += hoverClimb ? "   CLIMB" : "   HOVER";
        else if (tech == TechPull) line += "   PULL";
        else if (tech == TechSlam) line += "   SLAM";
        return line;
    }
}
