using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// The Vanguard's chain-greatsword, as a placeholder: a greatsword with a chainsaw's running chain
/// along its edge (design document, section 9). The chain is a loop of teeth that runs up one
/// edge, round the tip, down the other edge and back through the motor housing.
///
/// Two ways to drive it. As a pickup, Use revs it and letting go sends it home after a few
/// seconds. Scripted, EwVanguard holds and revs it: the Vanguard's sword in the hand.
/// Held, the chain idles; revved, it runs fast, the housing shakes and, in VR, the hand buzzes.
///
/// The loop lies in the blade's plane: the blade points along local +Z and its edges are at +Y
/// and -Y, as the builder makes it.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwChainBlade : UdonSharpBehaviour
{
    [Header("The chain")]
    [Tooltip("The teeth, evenly spaced round the loop. The builder places and fills these.")]
    public Transform[] teeth;
    [Tooltip("Where the straight runs start and end along the blade, in metres from the guard.")]
    public float runStart = 0.16f;
    public float runEnd = 1.16f;
    [Tooltip("Half the chain's width across the blade: the radius of the loop's two round ends.")]
    public float radius = 0.088f;
    [Tooltip("Metres a second with nothing pulled, held. On its stand the chain stops.")]
    public float idleSpeed = 0.35f;
    [Tooltip("Metres a second while Use is held. Much faster than this and the teeth seem to stand still or run backwards.")]
    public float revSpeed = 3.2f;
    [Tooltip("How fast the chain gets up to speed and slows down, in metres a second each second.")]
    public float spinUp = 9f;
    [Header("What moves with it")]
    [Tooltip("The drive wheel on the housing, which turns with the chain.")]
    public Transform sprocket;
    public float sprocketRadius = 0.05f;
    [Tooltip("Everything that shakes while the chain revs.")]
    public Transform shaker;
    [Tooltip("Seconds after it is let go before it goes back to its stand.")]
    public float homeAfter = 4f;
    [Tooltip("Driven by EwVanguard, not picked up.")]
    public bool scripted;

    private const int Samples = 512;
    private Vector3[] along;
    private Quaternion[] facing;
    private float loop;
    private float run;                // how far the chain has run, in metres
    private float speed;
    private bool held;
    private bool revving;
    private float buzzAt;
    private float droppedAt = -100f;
    private Vector3 homePosition;
    private Quaternion homeRotation;
    private Vector3 shakerRest;
    private float sprocketTurn;
    private VRC_Pickup pickup;
    private VRCPlayerApi me;
    private bool rightHand = true;    // scripted: the hand that buzzes
    private bool biting;              // scripted: the blade is in an enemy, so the buzz is harder

    private void Start()
    {
        me = Networking.LocalPlayer;
        pickup = (VRC_Pickup)GetComponent(typeof(VRC_Pickup));
        homePosition = transform.position;
        homeRotation = transform.rotation;
        if (shaker != null) shakerRest = shaker.localPosition;
        BuildPath();
        Place();
    }

    /// <summary>
    /// The loop as a table of points and facings, so each frame only looks a tooth's place up:
    /// up the +Y edge, round the tip, down the -Y edge, round the base inside the housing.
    /// </summary>
    private void BuildPath()
    {
        float straight = runEnd - runStart;
        float arc = Mathf.PI * radius;
        loop = 2f * straight + 2f * arc;
        along = new Vector3[Samples];
        facing = new Quaternion[Samples];
        for (int i = 0; i < Samples; i++)
        {
            float s = loop * i / Samples;
            Vector3 p;
            Vector3 tangent;
            Vector3 outward;
            if (s < straight)
            {
                p = new Vector3(0f, radius, runStart + s);
                tangent = Vector3.forward;
                outward = Vector3.up;
            }
            else if (s < straight + arc)
            {
                float a = (s - straight) / radius;
                p = new Vector3(0f, radius * Mathf.Cos(a), runEnd + radius * Mathf.Sin(a));
                tangent = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
                outward = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            }
            else if (s < 2f * straight + arc)
            {
                p = new Vector3(0f, -radius, runEnd - (s - straight - arc));
                tangent = Vector3.back;
                outward = Vector3.down;
            }
            else
            {
                float a = Mathf.PI + (s - 2f * straight - arc) / radius;
                p = new Vector3(0f, radius * Mathf.Cos(a), runStart + radius * Mathf.Sin(a));
                tangent = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
                outward = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            }
            along[i] = p;
            facing[i] = Quaternion.LookRotation(tangent, outward);
        }
    }

    /// <summary>Puts every tooth at its place on the loop for how far the chain has run.</summary>
    private void Place()
    {
        if (teeth == null || along == null || loop <= 0f) return;
        int count = teeth.Length;
        for (int t = 0; t < count; t++)
        {
            Transform tooth = teeth[t];
            if (tooth == null) continue;
            float s = run + loop * t / count;
            s = s - Mathf.Floor(s / loop) * loop;
            int i = (int)(s / loop * Samples);
            if (i >= Samples) i = Samples - 1;
            tooth.localPosition = along[i];
            tooth.localRotation = facing[i];
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        float target = held ? (revving ? revSpeed : idleSpeed) : 0f;
        speed = Mathf.MoveTowards(speed, target, spinUp * dt);

        // let go: back to its stand after a while
        if (!scripted && !held && droppedAt > 0f && Time.time - droppedAt > homeAfter)
        {
            droppedAt = -100f;
            transform.SetPositionAndRotation(homePosition, homeRotation);
        }

        if (speed > 0.001f)
        {
            // far away, nobody sees the teeth move: keep count of the run and skip the placing
            bool near = !Utilities.IsValid(me) || (me.GetPosition() - transform.position).sqrMagnitude < 400f;
            run += speed * dt;
            if (run > loop) run -= loop;
            if (near) Place();
            if (sprocket != null && sprocketRadius > 0f)
            {
                sprocketTurn += speed / sprocketRadius * Mathf.Rad2Deg * dt;
                if (sprocketTurn > 360f) sprocketTurn -= 360f;
                sprocket.localRotation = Quaternion.Euler(sprocketTurn, 0f, 0f);
            }
        }

        if (shaker != null)
        {
            float shake = held ? 0.0006f + 0.0024f * Mathf.Clamp01(speed / Mathf.Max(revSpeed, 0.01f)) : 0f;
            shaker.localPosition = shakerRest + new Vector3(Random.Range(-shake, shake), Random.Range(-shake, shake), Random.Range(-shake, shake));
        }

        // the hand buzzes while the chain runs, harder as it revs
        if (held && (scripted || pickup != null) && Utilities.IsValid(me) && me.IsUserInVR() && Time.time >= buzzAt)
        {
            buzzAt = Time.time + 0.1f;
            float strength = Mathf.Clamp01(speed / Mathf.Max(revSpeed, 0.01f));
            if (biting) strength = 1f;
            VRC_Pickup.PickupHand hand = scripted ? (rightHand ? VRC_Pickup.PickupHand.Right : VRC_Pickup.PickupHand.Left) : pickup.currentHand;
            me.PlayHapticEventInHand(hand, 0.11f, 0.08f + (biting ? 0.6f : 0.3f) * strength, 60f + 160f * strength);
        }
    }

    /// <summary>Scripted: the sword is in the hand, or put away. rightHand is the hand that buzzes.</summary>
    public void _Hold(bool on, bool right)
    {
        held = on;
        rightHand = right;
        revving = false;
        biting = false;
    }

    /// <summary>Scripted: the trigger revs the chain, and whether the blade is in an enemy.</summary>
    public void _Rev(bool on, bool inEnemy)
    {
        revving = on;
        biting = on && inEnemy;
    }

    /// <summary>Scripted: a swing landed, so the chain jumps to full speed for a moment.</summary>
    public void _Kick()
    {
        speed = revSpeed;
    }

    public override void OnPickup()
    {
        held = true;
        droppedAt = -100f;
    }

    public override void OnDrop()
    {
        held = false;
        revving = false;
        droppedAt = Time.time;
    }

    public override void OnPickupUseDown()
    {
        revving = true;
    }

    public override void OnPickupUseUp()
    {
        revving = false;
    }
}
