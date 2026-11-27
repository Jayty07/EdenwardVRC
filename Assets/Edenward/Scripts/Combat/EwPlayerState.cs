using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;
using VRC.SDK3.UdonNetworkCalling;
using VRC.Udon.Common.Interfaces;

/// <summary>
/// What every player shows the others of their own state (design document, sections 10 and 21,
/// and the Network specification tab): the "player object" of the network objects table.
///
/// This sits on a VRChat PlayerObject template. VRChat makes one copy for each player who joins,
/// and that player owns their copy and nobody can take it from them. The owner's client writes
/// the synced numbers below; every other client only reads them.
///
/// Who decides what:
///   - The owner decides their own health and whether they are downed, because each client tests
///     its own player against enemy attacks.
///   - Another player's heal is worked out by the healer and sent to the owner as NetHeal.
///   - A revive is asked for by the reviver with NetRevive, and the owner checks it again:
///     in a fight only a Mender can revive (the owner's rule of 22 November 2026).
///
/// What a copy does on the other clients: it stands a marker over its player while they are
/// downed, lets the local player revive them, takes the local player's heals for them, draws
/// their casts as ally telegraphs, and plays what their abilities look and sound like.
///
/// Effects, for the other players (design document, sections 18 and 20):
///   - An ability that lands, an ability with no shape, and a dash or a leap are each one NetFx
///     message, at most 8 a second. An ability that pulses sends one message for all its pulses.
///   - The weapon attack is not a message: two bits in sInfo say an arm is firing, and each client
///     plays the weapon's effect on its own beat for as long as the bit is set.
///   - What stays on a player (a stance, a guard, a signature) is 16 more bits in sInfo, one for
///     each of the class's lasting abilities, so it is synced state and a late joiner sees it.
///   - A class jump, a slide or a heavy landing is one NetFx too, with its own kind. What it left
///     running (a glide, a hover, a slide) is stopped by a second message.
///
/// Protection and marks (code drop 44): a barrier is sent to the player it reaches as a share of their
/// own full health (NetBarrier); a cover field and a party mark are sent by their caster to everyone
/// (NetField, NetMark), and each client tests its own player and its own copy of the foe.
///
/// It has no Update of its own. The local combat manager calls _Tick once a frame.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.Manual)]
public class EwPlayerState : UdonSharpBehaviour
{
    [Header("Parts, set by Edenward > Build proving ground")]
    [Tooltip("The scene's combat manager. Every player's copy keeps this.")]
    public EwCombat combat;
    public EwTelegraphs telegraphs;
    [Tooltip("The downed marker: shown over the player while they are downed.")]
    public GameObject marker;
    [Tooltip("The marker's canvas, which turns to face the local player.")]
    public Transform markerPlate;
    public Text markerText;
    [Tooltip("The box the local player points at to revive. On this object, so Interact reaches this script.")]
    public Collider reviveBox;

    private const int FlagDowned = 1;
    private const int FlagHidden = 2;
    private const int FlagFighting = 4;

    // ---- what the owner sends ----
    [UdonSynced] private int sInfo;           // class (3 bits) | level (7) | flags (3) | arms firing (2) | auras (16)
    [UdonSynced] private float sHealth;       // a share of full, 0 to 1
    [UdonSynced] private float sFull;         // full health
    [UdonSynced] private int sDownedAt;       // server time, in milliseconds
    [UdonSynced] private int sCastSeq;        // one more for each cast shown to the others
    [UdonSynced] private int sCastShape;      // EwGeo's shape, plus 16 for a heal
    [UdonSynced] private Vector3 sCastAt;
    [UdonSynced] private float sCastYaw;
    [UdonSynced] private float sCastA;
    [UdonSynced] private float sCastB;
    [UdonSynced] private float sCastSeconds;
    [UdonSynced] private int sCastStart;      // server time, in milliseconds

    private VRCPlayerApi owner;
    private bool mine;
    private bool ready;
    // the owner: what was last sent
    private float sentAt = -10f;
    private bool changed;
    private bool changedNow;
    // the others: the cast on the ground
    private int seenSeq;
    private int castTelegraph = -1;
    // the others: the local player's heals for this player, waiting to be sent
    private float healOut;
    private float healAt;
    // the others: the local player reviving this player
    private bool reviving;
    private float reviveStart;
    private float refusedAt = -10f;
    // the others: this player's effects as last looked at
    private const int FxKindLand = 0;
    private const int FxKindSelf = 1;
    private const int FxKindMove = 2;
    private const int FxKindTravel = 3;      // a class jump, a slide or a landing (EwMotion)
    private int seenBits;
    private int seenClass = -1;
    private float[] shotAt;
    private int[] fxAuraFirst, fxAuraCount, fxAuraAbility, fxWeapons, fxStageCount, fxPulses;
    private float[] fxRepeat, fxA, fxB, fxGap, fxLinger;

    private void Start()
    {
        owner = Networking.GetOwner(gameObject);
        mine = Utilities.IsValid(owner) && owner.isLocal;
        seenSeq = sCastSeq;
        if (marker != null) marker.SetActive(false);
        if (reviveBox != null) reviveBox.enabled = false;
        DisableInteractive = true;
        InteractionText = "Revive";
        ready = true;
        if (combat != null) combat._Join(this);
    }

    // =====================================================================================
    // questions the combat manager and the enemy manager ask
    // =====================================================================================

    public bool _IsMine() { return mine; }
    public bool _Valid() { return ready && Utilities.IsValid(owner); }
    public int _PlayerId() { return Utilities.IsValid(owner) ? owner.playerId : -1; }
    public int _Class() { return sInfo & 7; }
    public int _Level() { return (sInfo >> 3) & 127; }
    public bool _Downed() { return ((sInfo >> 10) & FlagDowned) != 0; }
    public bool _Hidden() { return ((sInfo >> 10) & FlagHidden) != 0; }
    public bool _Fighting() { return ((sInfo >> 10) & FlagFighting) != 0; }
    public float _HealthShare() { return sHealth; }
    public float _FullHealth() { return sFull; }
    public string _Name() { return Utilities.IsValid(owner) ? owner.displayName : ""; }
    public Vector3 _Position() { return Utilities.IsValid(owner) ? owner.GetPosition() : transform.position; }

    // =====================================================================================
    // the owner: writing their own state
    // =====================================================================================

    /// <summary>From the owner's combat manager, a few times a second. A change is sent at most four times a second; going down or getting up is sent at once.</summary>
    public void _Set(int cls, int level, float healthShare, float fullHealth, bool downed, bool hidden, bool fighting, int fxBits)
    {
        if (!mine) return;
        int flags = (downed ? FlagDowned : 0) | (hidden ? FlagHidden : 0) | (fighting ? FlagFighting : 0);
        int info = (cls & 7) | ((level & 127) << 3) | (flags << 10) | ((fxBits & 0x3FFFF) << 13);
        if (info != sInfo)
        {
            bool wasDowned = _Downed();
            sInfo = info;
            if (downed && !wasDowned) sDownedAt = Networking.GetServerTimeInMilliseconds();
            changed = true;
            if (downed != wasDowned) changedNow = true;
        }
        if (Mathf.Abs(healthShare - sHealth) > 0.004f || fullHealth != sFull)
        {
            sHealth = healthShare;
            sFull = fullHealth;
            changed = true;
        }
        float now = Time.time;
        if (changedNow || (changed && now >= sentAt + 0.25f))
        {
            changed = false;
            changedNow = false;
            sentAt = now;
            RequestSerialization();
        }
    }

    /// <summary>From the owner's combat manager: a cast long enough for the others to see.</summary>
    public void _Cast(int shape, bool heals, Vector3 at, float yaw, float a, float b, float seconds)
    {
        if (!mine || shape < 0) return;
        sCastSeq += 1;
        sCastShape = shape + (heals ? 16 : 0);
        sCastAt = at;
        sCastYaw = yaw;
        sCastA = a;
        sCastB = b;
        sCastSeconds = seconds;
        sCastStart = Networking.GetServerTimeInMilliseconds();
        changed = false;
        changedNow = false;
        sentAt = Time.time;
        RequestSerialization();
    }

    /// <summary>From the owner's combat manager: an ability landed. longer and wider are the Weaver's Amplify.</summary>
    public void _FxLand(int ab, int arm, Vector3 at, float yaw, bool longer, bool wider, bool heals)
    {
        if (!mine || ab <= 0 || ab > 255) return;
        int packed = ab | (FxKindLand << 8) | ((arm & 1) << 10) | (heals ? 1 << 11 : 0) | (longer ? 1 << 12 : 0) | (wider ? 1 << 13 : 0);
        SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetFx), packed, at, at, yaw);
    }

    /// <summary>From the owner's combat manager: an ability with no shape was used.</summary>
    public void _FxSelf(int ab, int arm)
    {
        if (!mine || ab <= 0 || ab > 255 || !Utilities.IsValid(owner)) return;
        Vector3 at = owner.GetPosition();
        SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetFx), ab | (FxKindSelf << 8) | ((arm & 1) << 10), at, at, 0f);
    }

    /// <summary>From the owner's combat manager: a dash, a blink or a leap.</summary>
    public void _FxMove(int ab, int arm, Vector3 start, Vector3 landing)
    {
        if (!mine || ab <= 0 || ab > 255) return;
        SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetFx), ab | (FxKindMove << 8) | ((arm & 1) << 10), start, landing, 0f);
    }

    /// <summary>
    /// From the owner's EwMotion: a class jump, a slide or a heavy landing starts (on), or what it
    /// left running stops. move is one of EwFxTable's MOVE_ numbers, in the ability's 8 bits.
    /// </summary>
    public void _FxTravel(int move, bool on, Vector3 at, Vector3 to, float seconds)
    {
        if (!mine || move < 0 || move > 255) return;
        // the last number, an ability's facing, carries how long what it leaves running may last
        SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetFx), move | (FxKindTravel << 8) | (on ? 1 << 10 : 0), at, to, seconds);
    }

    // =====================================================================================
    // the others: reading it
    // =====================================================================================

    public override void OnDeserialization()
    {
        if (!ready || mine) return;
        if (sCastSeq != seenSeq)
        {
            seenSeq = sCastSeq;
            ShowCast();
        }
    }

    private void ShowCast()
    {
        if (telegraphs == null || combat == null) return;
        if (castTelegraph >= 0) telegraphs._LandQuiet(castTelegraph);
        castTelegraph = -1;
        bool heals = sCastShape >= 16;
        // an ally's attack is an outline the player may switch off; a heal is always shown (section 10)
        if (!heals && !combat.allyShapes) return;
        float elapsed = (Networking.GetServerTimeInMilliseconds() - sCastStart) * 0.001f;
        if (elapsed < 0f || elapsed >= sCastSeconds) return;
        castTelegraph = telegraphs._Show(heals ? EwTelegraphs.SOURCE_HEAL : EwTelegraphs.SOURCE_ALLY, sCastShape & 15, sCastAt, sCastYaw, sCastA, sCastB);
    }

    /// <summary>Once a frame, from the local combat manager, for every player's copy.</summary>
    public void _Tick(float now)
    {
        if (!ready || !Utilities.IsValid(owner)) return;
        if (mine) return;
        TickFx(now);

        if (castTelegraph >= 0)
        {
            float elapsed = (Networking.GetServerTimeInMilliseconds() - sCastStart) * 0.001f;
            if (elapsed >= sCastSeconds || sCastSeconds <= 0f)
            {
                telegraphs._LandQuiet(castTelegraph);
                castTelegraph = -1;
            }
            else
            {
                telegraphs._SetFill(castTelegraph, elapsed / sCastSeconds);
            }
        }

        if (healOut > 0f && now >= healAt)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetHeal), healOut);
            healOut = 0f;
        }

        bool downed = _Downed();
        if (marker != null && marker.activeSelf != downed) marker.SetActive(downed);
        if (reviveBox != null && reviveBox.enabled != downed) reviveBox.enabled = downed;
        if (DisableInteractive == downed) DisableInteractive = !downed;
        if (!downed)
        {
            reviving = false;
            return;
        }
        // the marker and the box follow the downed player
        Vector3 at = owner.GetPosition();
        transform.position = at;
        VRCPlayerApi me = Networking.LocalPlayer;
        if (!Utilities.IsValid(me)) return;
        Vector3 chest = at + Vector3.up * 0.9f;
        if (markerPlate != null)
        {
            Vector3 toPlate = markerPlate.position - me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
            toPlate.y = 0f;
            if (toPlate.sqrMagnitude > 0.01f) markerPlate.rotation = Quaternion.LookRotation(toPlate, Vector3.up);
        }

        // in VR a hand held on the downed player revives them; on desktop the interact key starts it
        bool handOn = false;
        if (me.IsUserInVR())
        {
            float reach = EwTuning.REVIVE_REACH;
            Vector3 left = me.GetTrackingData(VRCPlayerApi.TrackingDataType.LeftHand).position;
            Vector3 right = me.GetTrackingData(VRCPlayerApi.TrackingDataType.RightHand).position;
            handOn = NearBody(left, at, reach) || NearBody(right, at, reach);
            if (handOn && !reviving) Begin(now);
            if (!handOn && reviving) reviving = false;
        }
        else if (reviving)
        {
            Vector3 gap = me.GetPosition() - at;
            gap.y = 0f;
            if (gap.sqrMagnitude > EwTuning.REVIVE_RANGE * EwTuning.REVIVE_RANGE) reviving = false;
        }
        if (reviving && combat._Downed()) reviving = false;

        float remaining = EwTuning.DOWNED_SECONDS - (Networking.GetServerTimeInMilliseconds() - sDownedAt) * 0.001f;
        if (remaining < 0f) remaining = 0f;
        string words = "DOWNED  " + Mathf.CeilToInt(remaining).ToString();
        if (reviving)
        {
            float held = now - reviveStart;
            words = "REVIVING  " + Mathf.CeilToInt(Mathf.Max(0f, EwTuning.REVIVE_SECONDS - held)).ToString();
            if (held >= EwTuning.REVIVE_SECONDS)
            {
                reviving = false;
                SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetRevive));
                combat._Say("Revived " + owner.displayName);
            }
        }
        if (markerText != null) markerText.text = words;
    }

    /// <summary>
    /// The other players' side of this player's effects that are state and not messages: the weapon
    /// attack, played on its beat while an arm's bit is set, and the auras, started and stopped as
    /// their bits change. A downed player shows neither.
    /// </summary>
    private void TickFx(float now)
    {
        if (combat == null || combat.fx == null) return;
        EwFx fx = combat.fx;
        if (fxWeapons == null)
        {
            fxAuraFirst = EwFxTable.AuraFirst();
            fxAuraCount = EwFxTable.AuraCount();
            fxAuraAbility = EwFxTable.AuraAbility();
            fxStageCount = EwFxTable.StageCount();
            fxWeapons = EwClassData.WeaponAttacks();
            fxRepeat = EwAbilityTable.Repeat();
            fxA = EwAbilityTable.A();
            fxB = EwAbilityTable.B();
            fxPulses = EwAbilityTable.Pulses();
            fxGap = EwAbilityTable.PulseGap();
            fxLinger = EwAbilityTable.Linger();
            shotAt = new float[2];
        }
        int cls = _Class();
        if (cls >= EwClassData.Count) return;
        int bits = (sInfo >> 13) & 0x3FFFF;
        if (_Downed()) bits = 0;
        int auras = bits >> 2;
        int old = seenBits >> 2;
        if (cls != seenClass)
        {
            // a change of class: what the old class left on them goes
            if (seenClass >= 0)
            {
                for (int i = 0; i < fxAuraCount[seenClass]; i++)
                {
                    if (((old >> i) & 1) != 0) fx._Hold(owner, fxAuraAbility[fxAuraFirst[seenClass] + i], 0, false);
                }
                for (int arm = 0; arm < 2; arm++)
                {
                    int was = fxWeapons[seenClass * 2 + arm];
                    if (was > 0 && ((seenBits >> arm) & 1) != 0) fx._Hold(owner, was, arm, false);
                }
            }
            old = 0;
            seenBits = 0;
            seenClass = cls;
        }
        if (auras != old)
        {
            for (int i = 0; i < fxAuraCount[cls]; i++)
            {
                bool on = ((auras >> i) & 1) != 0;
                if (on != (((old >> i) & 1) != 0)) fx._Hold(owner, fxAuraAbility[fxAuraFirst[cls] + i], 0, on);
            }
        }
        for (int arm = 0; arm < 2; arm++)
        {
            int ab = fxWeapons[cls * 2 + arm];
            if (ab <= 0) continue;
            bool firing = ((bits >> arm) & 1) != 0;
            // a weapon that pours, the Mender's emitter, is a stream that goes on and off
            if (fxStageCount[ab * EwFxTable.STAGES + EwFxTable.HOLD] > 0)
            {
                if (firing != (((seenBits >> arm) & 1) != 0)) fx._Hold(owner, ab, arm, firing);
                continue;
            }
            if (!firing || now < shotAt[arm]) continue;
            shotAt[arm] = now + Mathf.Max(0.25f, fxRepeat[ab]);
            fx._Land(owner, ab, arm, owner.GetPosition(), owner.GetRotation().eulerAngles.y, fxA[ab], fxB[ab], false, false, 0f);
        }
        seenBits = bits;
    }

    /// <summary>Whether a hand is on the downed player: within reach of the line from their feet to their head.</summary>
    private bool NearBody(Vector3 hand, Vector3 feet, float reach)
    {
        float dx = hand.x - feet.x;
        float dz = hand.z - feet.z;
        if (dx * dx + dz * dz > reach * reach) return false;
        return hand.y > feet.y - 0.2f && hand.y < feet.y + 2.2f;
    }

    /// <summary>Desktop, and a pointed trigger in VR: the interact key on the downed player's marker.</summary>
    public override void Interact()
    {
        if (!ready || mine || !_Downed()) return;
        Begin(Time.time);
    }

    private void Begin(float now)
    {
        if (reviving || combat == null || combat._Downed()) return;
        // a battle revive: in a fight only a Mender can do it
        if (combat._BattleAt(_Position()) && combat._Class() != EwClassData.MENDER)
        {
            if (now >= refusedAt + 2f)
            {
                refusedAt = now;
                combat._Say("Only a Mender can revive in a fight");
            }
            return;
        }
        reviving = true;
        reviveStart = now;
    }

    // =====================================================================================
    // what the others send the owner
    // =====================================================================================

    /// <summary>From the combat manager of a healer: their heal reached this player. Returns what it should restore.</summary>
    public float _HealFrom(float amount)
    {
        if (mine || !ready || _Downed() || amount <= 0f) return 0f;
        float room = (1f - sHealth) * sFull - healOut;
        if (room <= 0f) return 0f;
        float got = amount < room ? amount : room;
        if (healOut <= 0f) healAt = Time.time + 0.25f;       // heals are batched: four sends a second at most
        healOut += got;
        return got;
    }

    /// <summary>
    /// On another player's copy: the local player's barrier reaches them. A share of their own full health,
    /// which their own client turns into an amount (code drop 44).
    /// </summary>
    public void _BarrierFrom(float share, float seconds, int ab)
    {
        if (mine || !ready || _Downed() || share <= 0f) return;
        SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetBarrier), share, seconds, ab);
    }

    [NetworkCallable(maxEventsPerSecond: 4)]
    public void NetBarrier(float share, float seconds, int ab)
    {
        if (!mine || combat == null) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from)) return;
        combat._Barrier(share, seconds, ab);
    }

    /// <summary>On the owner's own copy: a cover field they placed, for every other client to test its own player against.</summary>
    public void _Field(Vector3 at, float radius, float cut, float seconds, int ab)
    {
        if (!mine) return;
        SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetField), at, radius, cut, seconds, ab);
    }

    [NetworkCallable(maxEventsPerSecond: 2)]
    public void NetField(Vector3 at, float radius, float cut, float seconds, int ab)
    {
        if (mine || !ready || combat == null || !Utilities.IsValid(owner)) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from) || from.playerId != owner.playerId) return;
        Vector3 gap = at - owner.GetPosition();
        if (gap.sqrMagnitude > 40f * 40f) return;
        combat._Field(at, radius, cut, seconds, ab);
    }

    /// <summary>On the owner's own copy: a party mark on the foe at this place in the list of foes, for every other client.</summary>
    public void _Mark(int index, float share, float seconds)
    {
        if (!mine) return;
        SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetMark), index, share, seconds);
    }

    [NetworkCallable(maxEventsPerSecond: 2)]
    public void NetMark(int index, float share, float seconds)
    {
        if (mine || !ready || combat == null || !Utilities.IsValid(owner)) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from) || from.playerId != owner.playerId) return;
        combat._MarkFoe(index, share, seconds);
    }

    [NetworkCallable(maxEventsPerSecond: 10)]
    public void NetHeal(float amount)
    {
        if (!mine || combat == null) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from)) return;
        combat._HealedBy(Mathf.Clamp(amount, 0f, EwTuning.HIT_CAP), from.displayName);
    }

    /// <summary>
    /// The owner's ability, for everyone else to see and hear. Only the owner speaks for their own
    /// player object, a hidden player's moves stay hidden, and a place far from the player is
    /// ignored, so nobody can put effects across the map.
    /// </summary>
    [NetworkCallable(maxEventsPerSecond: 8)]
    public void NetFx(int packed, Vector3 at, Vector3 to, float yaw)
    {
        if (mine || !ready || combat == null || combat.fx == null || !Utilities.IsValid(owner)) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from) || from.playerId != owner.playerId) return;
        int ab = packed & 255;
        int kind = (packed >> 8) & 3;
        int arm = (packed >> 10) & 1;
        Vector3 gap = at - owner.GetPosition();
        if (gap.sqrMagnitude > 70f * 70f) return;
        gap = to - owner.GetPosition();
        if (gap.sqrMagnitude > 70f * 70f) return;
        EwFx fx = combat.fx;
        if (kind == FxKindTravel)
        {
            // a class jump, a slide or a landing: its number in place of an ability's
            if (ab >= EwFxTable.MOVES) return;
            if (!_Hidden() || arm == 0) fx._Travel(owner, ab, arm != 0, at, to, Mathf.Clamp(yaw, 0f, 6f));
            return;
        }
        if (ab <= 0 || ab >= EwFxTable.ABILITIES) return;
        if (kind == FxKindSelf)
        {
            if (!_Hidden()) fx._Self(owner, ab, arm);
            return;
        }
        if (kind == FxKindMove)
        {
            if (!_Hidden()) fx._Move(owner, ab, arm, at, to);
            return;
        }
        if (fxWeapons == null) TickFx(Time.time);
        if (fxA == null) return;
        float a = fxA[ab] * (((packed >> 12) & 1) != 0 ? 1.5f : 1f);
        float b = fxB[ab] * (((packed >> 13) & 1) != 0 ? 2f : 1f);
        float stay = (fxPulses[ab] - 1) * fxGap[ab];
        if (fxLinger[ab] > stay) stay = fxLinger[ab];
        fx._Land(owner, ab, arm, at, yaw, a, b, false, ((packed >> 11) & 1) != 0, stay > 0f ? stay : 0f);
    }

    [NetworkCallable(maxEventsPerSecond: 2)]
    public void NetRevive()
    {
        if (!mine || combat == null) return;
        VRCPlayerApi from = NetworkCalling.CallingPlayer;
        if (!Utilities.IsValid(from)) return;
        // the owner checks the rule again: a fight nearby means the reviver must be a Mender
        if (combat._BattleAt(_Position()) && combat._ClassOfPlayer(from.playerId) != EwClassData.MENDER) return;
        combat._Revived(from.displayName);
    }
}
