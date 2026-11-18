using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

/// <summary>
/// A training dummy for the proving ground (design document, sections 10, 15 and 19).
///
/// It stands in for an enemy or an ally until real ones exist. It is local to each player:
/// nothing about it is synced yet, so every player hits a dummy of their own. Enemy sync is a
/// later step of milestone 2.
///
/// Three kinds are built by Edenward > Build proving ground:
///   - a training dummy that never dies and only counts what hits it;
///   - a sparring dummy that attacks with a telegraph, carries interrupt armor, and can be
///     interrupted and left Exposed;
///   - a wounded ally that loses health slowly, for testing heals.
///
/// It has no Update of its own. The combat manager calls _Tick once a frame.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwDummy : UdonSharpBehaviour
{
    [Tooltip("The name on its plate.")]
    public string title = "Training dummy";
    [Tooltip("Metres from its centre that count as its body in a hit test.")]
    public float radius = 0.6f;
    [Tooltip("Its level, which sets how hard its attacks hit.")]
    public int level = 6;
    [Tooltip("Its Armor. On-level Plating is about 24 at level 6.")]
    public float armor = 0f;
    [Tooltip("An ally: heals land on it and attacks pass through it.")]
    public bool friendly = false;
    [Tooltip("Its health. 0 means it never dies and only counts damage.")]
    public float maxHealth = 0f;
    [Tooltip("A wounded ally loses this share of its health each second, down to 40%.")]
    public float bleed = 0f;
    [Tooltip("Interrupt armor: pips an interrupt has to remove before a cast can be broken. They return when a cast ends.")]
    public int armorPips = 0;
    [Tooltip("The row of the ability table it attacks with. 0 for a dummy that does not attack.")]
    public int attack = 0;
    [Tooltip("The words above it: a UI Text on a small world-space canvas. Udon cannot write to a 3D TextMesh.")]
    public Text plate;
    [Tooltip("Its body, which squashes for a moment when it is hit. The harder the hit, the deeper.")]
    public Transform body;

    // ---- state the combat manager reads ----
    [HideInInspector] public float health;
    [HideInInspector] public float exposedUntil;      // Exposed until this time: it takes more damage
    [HideInInspector] public bool casting;
    [HideInInspector] public float castEnd;
    [HideInInspector] public float nextAttack;
    [HideInInspector] public int castTelegraph = -1;  // the telegraph of the cast in flight
    [HideInInspector] public float castYaw;

    private int pipsLeft;
    private float taken;              // damage counted since the plate was last cleared
    private float lastHit;
    private bool lastCrit;
    private float lastHitAt = -100f;
    private float healed;
    private string note = "";
    private float noteUntil;
    private float plateAt;
    private Transform plateRoot;      // the plate's canvas, which turns to face the player
    private Vector3 bodyScale;        // the body's size at rest
    private float jolt;               // 1 for the hardest hit, falling to 0

    private void Start()
    {
        health = maxHealth;
        pipsLeft = armorPips;
        nextAttack = Time.time + 4f;
        if (body != null) bodyScale = body.localScale;
        if (plate != null)
        {
            plateRoot = plate.transform.parent;
            if (plateRoot == null) plateRoot = plate.transform;
        }
        ShowPlate();
    }

    /// <summary>Damage lands. Returns what it took after its Armor and the Exposed bonus.</summary>
    public float _Hit(float amount, int attackerLevel, bool crit)
    {
        float dealt = EwCombatMath.AfterArmor(amount, armor, attackerLevel);
        if (Time.time < exposedUntil) dealt *= 1f + EwTuning.EXPOSED_BONUS;
        taken += dealt;
        // a weapon attack makes it twitch, and a heavy ability flattens it
        float weight = Mathf.Clamp(dealt / 400f, 0.12f, 1f);
        if (weight > jolt) jolt = weight;
        lastHit = dealt;
        lastCrit = crit;
        lastHitAt = Time.time;
        if (maxHealth > 0f)
        {
            health -= dealt;
            if (health <= 0f)
            {
                // a dummy stands up again at once: the proving ground has no deaths yet
                health = maxHealth;
                Say("Defeated. Reset.");
            }
        }
        plateAt = 0f;
        return dealt;
    }

    /// <summary>A heal lands. Returns what it restored, without the part that would overfill.</summary>
    public float _Heal(float amount)
    {
        if (maxHealth <= 0f) return 0f;
        float room = maxHealth - health;
        if (amount > room) amount = room;
        if (amount <= 0f) return 0f;
        health += amount;
        healed += amount;
        plateAt = 0f;
        return amount;
    }

    /// <summary>
    /// An interrupt lands. Returns 0 when there was nothing to interrupt, 1 when it removed an
    /// armor pip, and 2 when it broke the cast, which leaves the dummy Exposed.
    /// </summary>
    public int _Interrupt()
    {
        if (!casting) return 0;
        if (pipsLeft > 0)
        {
            pipsLeft--;
            Say("Armor pip removed");
            return 1;
        }
        casting = false;
        exposedUntil = Time.time + EwTuning.EXPOSED_SECONDS;
        pipsLeft = armorPips;
        Say("Cast broken. Exposed");
        return 2;
    }

    /// <summary>The cast ran to its end.</summary>
    public void _CastDone()
    {
        casting = false;
        pipsLeft = armorPips;
        plateAt = 0f;
    }

    public void _Say(string words)
    {
        Say(words);
    }

    private void Say(string words)
    {
        note = words;
        noteUntil = Time.time + 2.5f;
        plateAt = 0f;
    }

    /// <summary>Once a frame, from the combat manager.</summary>
    public void _Tick()
    {
        float now = Time.time;
        if (bleed > 0f && maxHealth > 0f && health > maxHealth * 0.4f)
        {
            health -= maxHealth * bleed * Time.deltaTime;
        }
        if (now >= plateAt)
        {
            plateAt = now + 0.25f;
            ShowPlate();
        }
        FacePlayer();
        if (body != null && jolt > 0f)
        {
            jolt -= Time.deltaTime * 5f;
            if (jolt < 0f) jolt = 0f;
            body.localScale = new Vector3(bodyScale.x * (1f + 0.35f * jolt), bodyScale.y * (1f - 0.3f * jolt), bodyScale.z * (1f + 0.35f * jolt));
        }
    }

    /// <summary>Turns the plate about the upright axis so the local player reads it from any side.</summary>
    private void FacePlayer()
    {
        if (plateRoot == null) return;
        VRCPlayerApi player = Networking.LocalPlayer;
        if (!Utilities.IsValid(player)) return;
        Vector3 away = plateRoot.position - player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        away.y = 0f;
        // a canvas reads correctly when its forward axis points away from the viewer
        if (away.sqrMagnitude > 0.01f) plateRoot.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    private void ShowPlate()
    {
        if (plate == null) return;
        string words = title;
        if (armorPips > 0)
        {
            words += "  ";
            for (int i = 0; i < armorPips; i++) words += i < pipsLeft ? "[#]" : "[ ]";
        }
        if (maxHealth > 0f)
        {
            words += "\n" + Mathf.CeilToInt(health).ToString() + " / " + Mathf.CeilToInt(maxHealth).ToString();
        }
        if (Time.time < exposedUntil) words += "\nEXPOSED";
        else if (casting) words += "\nCasting";
        if (taken > 0f)
        {
            words += "\nTaken " + Mathf.RoundToInt(taken).ToString();
            if (Time.time - lastHitAt < 1.5f) words += "   last " + Mathf.RoundToInt(lastHit).ToString() + (lastCrit ? "!" : "");
        }
        if (healed > 0f) words += "\nHealed " + Mathf.RoundToInt(healed).ToString();
        if (Time.time < noteUntil) words += "\n" + note;
        plate.text = words;
    }
}
