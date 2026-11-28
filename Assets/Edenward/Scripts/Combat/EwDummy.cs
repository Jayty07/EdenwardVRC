using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

/// <summary>
/// A training dummy for the proving ground (design document, sections 10, 15 and 19).
///
/// It stands in for an enemy or an ally until real ones exist. It is local to each player:
/// nothing about it is synced, so every player hits a dummy of their own.
///
/// It is also what the combat manager sees of a real enemy. A dummy with Net set is the view of
/// one enemy of the enemy manager (EwEnemies): the manager moves it and gives it its health, its
/// cast and its armor pips, and the dummy passes hits, interrupts and taunts on to the manager,
/// which sends them to the master. Such a view never attacks on its own.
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
    [Tooltip("How it treats the player. 0 hostile: it attacks anyone who comes within its notice range, and its plate is red. 1 neutral: it leaves the player alone until it is hit, then fights back until it calms down; its plate is yellow, and red while it fights. 2 friendly: it never attacks, attacks pass through it and heals land on it; its plate is green.")]
    public int disposition = 0;
    [Tooltip("Its rank, which the plate names: 0 minion, 1 standard, 2 elite, 3 champion, 4 boss, 5 raid boss. A raid boss's big bar is at the top of the screen.")]
    public int rank = 1;
    [Tooltip("Hostile only: how close the player has to come, in metres, before it attacks.")]
    public float noticeRange = 25f;
    [Tooltip("Its health. 0 means it never dies and only counts damage.")]
    public float maxHealth = 0f;
    [Tooltip("A wounded ally loses this share of its health each second, down to 40%.")]
    public float bleed = 0f;
    [Tooltip("Interrupt armor: pips an interrupt has to remove before a cast can be broken. They return when a cast ends.")]
    public int armorPips = 0;
    [Tooltip("The row of the ability table it attacks with. 0 for a dummy that does not attack.")]
    public int attack = 0;
    [Tooltip("Phases a boss's bar is marked in. The plate says which phase it is in.")]
    public int phases = 1;
    [Tooltip("A stand-in party or raid member only: the line under its name on the party frames, such as its class and level.")]
    public string classLine = "";
    [Tooltip("A stand-in party or raid member only: its faction, for the crest on its frame. 0 Outlaws, 1 Ashcloak.")]
    public int faction = 0;
    [Tooltip("A raid boss only (rank 5): the display, which shows its bar at the top of the screen while the player is near.")]
    public EwHud raidHud;
    [Tooltip("A raid boss only: which of the display's two raid bars it fills. 0 the first; 1 for the second of two bosses fought together.")]
    public int raidSlot = 0;
    [Tooltip("A raid boss only: within this many metres, or while it fights, its bar is on the screen.")]
    public float raidRange = 60f;

    [Header("The plate, built for its rank by Edenward > Build proving ground")]
    [Tooltip("The plate's canvas, which turns to face the player.")]
    public Transform plateRoot;
    [Tooltip("The plate shows only within this many metres of the player: the Settings page's nameplate distance.")]
    public float plateRange = 15f;
    [Tooltip("Notches every 100 and 1000 health on a friendly dummy's bar, as on another player's.")]
    public EwHealthTicks ticks;
    [Tooltip("The small line of test words under the bars: provoked, Exposed, health, damage taken and healed, notes. A UI Text, since Udon cannot write to a 3D TextMesh.")]
    public Text plate;
    [Tooltip("Its name, in the colour of how it treats the player.")]
    public Text nameText;
    [Tooltip("The shape beside the name, in the same colour: a circle friendly, a square neutral, a triangle hostile.")]
    public Image markImage;
    public Text levelText;
    [Tooltip("A boss's line under its name: its rank and phase.")]
    public Text subtitleText;
    [Tooltip("The last hit, which stays on the bar for a moment in cream and drains away.")]
    public Image healthLag;
    [Tooltip("The dark track behind the cast bar, shown with it.")]
    public Image castTrack;
    [Tooltip("The name of the attack it is casting, under the cast bar.")]
    public Text castName;
    [Tooltip("One diamond for each armor pip.")]
    public Image[] pipImages;
    [Tooltip("A boss's health as a percentage.")]
    public Text percentText;
    [Tooltip("A boss's current and largest health as numbers, over its bar.")]
    public Text healthNumbers;
    [Tooltip("The middle of a boss's crest, in the colour of how it treats the player.")]
    public Image crestInner;
    [Tooltip("The drawn health bar under the words. Its colour says how the dummy treats the player.")]
    public Image healthFill;
    [Tooltip("The bar's frame and track, hidden with it when the dummy has no health to show.")]
    public GameObject healthBar;
    [Tooltip("The enemy's cast, filling under the health bar.")]
    public Image castFill;
    public float castSeconds = 2f;
    [Tooltip("Its body, which squashes for a moment when it is hit. The harder the hit, the deeper.")]
    public Transform body;

    // ---- state the combat manager reads ----
    [HideInInspector] public float health;
    [HideInInspector] public float exposedUntil;      // Exposed until this time: it takes more damage
    [HideInInspector] public float partyMarkUntil;    // a party mark (Bounty Mark, Marking Flare): it takes partyMarkShare more from every player
    [HideInInspector] public float partyMarkShare;
    [HideInInspector] public bool casting;
    [HideInInspector] public float castEnd;
    [HideInInspector] public float nextAttack;
    [HideInInspector] public int castTelegraph = -1;  // the telegraph of the cast in flight
    [HideInInspector] public float castYaw;

    public const int Hostile = 0;
    public const int Neutral = 1;
    public const int Friendly = 2;

    // ---- a view of a networked enemy ----
    [Tooltip("Set on the view of a real enemy: the enemy manager that runs it. Empty for a dummy.")]
    public EwEnemies net;
    [Tooltip("Which of the manager's enemies this is.")]
    public int netIndex = -1;
    [HideInInspector] public bool away;       // defeated, or walking back to its post: nothing can hit it
    private bool hidden;                      // defeated: not shown at all
    private bool netFighting;
    private float ownHitAt = -100f;           // when the local player last hit it: until the master catches up, the bar shows their own count

    private float provokedUntil = -100f;   // a neutral one fights back until this time
    private float tauntedUntil = -100f;    // taunted by the Vanguard until this time
    private float markedUntil = -100f;     // marked by a Tinkerer for their bots until this time
    private bool wasProvoked;
    private int pipsLeft;
    private float taken;              // damage counted since the plate was last cleared
    private float lastHit;
    private bool lastCrit;
    private float lastHitAt = -100f;
    private float healed;
    private string note = "";
    private float noteUntil;
    private float plateAt;
    private float lagShown = 1f;      // the last-hit lag, as a share of health
    private bool raidNear;            // a raid boss: the player is near, so its bar is on the screen
    private string attackName = "";
    private Vector3 bodyScale;        // the body's size at rest
    private float jolt;               // 1 for the hardest hit, falling to 0

    private void Start()
    {
        health = maxHealth;
        pipsLeft = armorPips;
        if (ticks != null) ticks._Show(maxHealth);
        nextAttack = Time.time + 4f;
        if (body != null) bodyScale = body.localScale;
        if (plateRoot == null && plate != null)
        {
            plateRoot = plate.transform.parent;
            if (plateRoot == null) plateRoot = plate.transform;
        }
        if (levelText != null) levelText.text = level.ToString();
        if (castName != null)
        {
            castName.enabled = false;
        }
        string[] abilityNames = EwAbilityTable.Name();
        attackName = attack > 0 && attack < abilityNames.Length ? abilityNames[attack].ToUpper() : "";
        if (castName != null) castName.text = attackName;
        ShowPlate();
    }

    /// <summary>Whether it will start an attack now: a hostile one always, a neutral one only while it is provoked, a friendly one never.</summary>
    public bool _Fights()
    {
        if (disposition == Hostile) return true;
        if (disposition == Neutral) return Time.time < provokedUntil;
        return false;
    }

    /// <summary>
    /// A taunt, such as the Vanguard's Challenge Flare: it attacks the taunter for this long.
    /// There is no threat table yet and a dummy only ever attacks its own player, so a neutral
    /// one is provoked for at least that long and a hostile one already fights.
    /// </summary>
    public void _Taunt(float seconds)
    {
        float until = Time.time + seconds;
        if (net != null)
        {
            net._SendTaunt(netIndex, seconds);
            tauntedUntil = until;
            plateAt = 0f;
            return;
        }
        if (disposition == Neutral && until > provokedUntil)
        {
            if (Time.time >= provokedUntil && nextAttack < Time.time + 1f) nextAttack = Time.time + 1f;
            provokedUntil = until;
        }
        if (disposition != Friendly) tauntedUntil = until;
    }

    /// <summary>A Tinkerer's marking dart: it is the mark until then.</summary>
    public void _Mark(float until)
    {
        markedUntil = until;
    }

    /// <summary>Whether a taunt is on it now.</summary>
    public bool _Taunted()
    {
        return Time.time < tauntedUntil;
    }

    /// <summary>Damage lands. Returns what it took after its Armor and the Exposed bonus. pierce is the share of its Armor the attacker ignores.</summary>
    public float _Hit(float amount, int attackerLevel, bool crit, float pierce)
    {
        if (away) return 0f;
        if (net != null)
        {
            // a real enemy: this client works out its own hit and shows it at once, and the master keeps the health
            float took = EwCombatMath.AfterArmor(amount, armor * (1f - Mathf.Clamp01(pierce)), attackerLevel);
            if (Time.time < exposedUntil) took *= 1f + EwTuning.EXPOSED_BONUS;
            taken += took;
            float heavy = Mathf.Clamp(took / 400f, 0.12f, 1f);
            if (heavy > jolt) jolt = heavy;
            lastHit = took;
            lastCrit = crit;
            lastHitAt = Time.time;
            ownHitAt = Time.time;
            health -= took;
            if (health < 1f) health = 1f;          // only the master says it is defeated
            net._Report(netIndex, took);
            plateAt = 0f;
            return took;
        }
        if (disposition == Neutral)
        {
            // a neutral one that is hit fights back, after a moment to turn on its attacker
            if (Time.time >= provokedUntil && nextAttack < Time.time + 1f) nextAttack = Time.time + 1f;
            provokedUntil = Time.time + EwTuning.NEUTRAL_CALM;
        }
        float dealt = EwCombatMath.AfterArmor(amount, armor * (1f - Mathf.Clamp01(pierce)), attackerLevel);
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
        if (!casting || away) return 0;
        if (net != null)
        {
            // the master decides; this client shows what it expects, and the master's numbers follow
            net._SendInterrupt(netIndex);
            if (pipsLeft > 0)
            {
                pipsLeft--;
                Say("Armor pip removed");
                return 1;
            }
            casting = false;
            exposedUntil = Time.time + EwTuning.EXPOSED_SECONDS;
            Say("Cast broken. Exposed");
            return 2;
        }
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

    /// <summary>A grid node keeps a broken enemy Exposed for longer.</summary>
    public void _ExposedLonger(float seconds)
    {
        exposedUntil += seconds;
        if (net != null) net._SendExpose(netIndex, seconds);
    }

    // ---- a view of a networked enemy: what the enemy manager tells it ----

    /// <summary>Whether it can be hit, and whether it is shown. A word for the plate, such as "Walking back".</summary>
    /// <summary>
    /// From the manager: this client's player is too far away for it to matter. It is put away
    /// like a defeated enemy until they come near again, when _NetAway shows it as it then is.
    /// </summary>
    public void _NetCull()
    {
        away = true;
        hidden = true;
        casting = false;
        if (raidHud != null) raidHud._RaidShowAt(raidSlot, false);          // its bar leaves the screen with it
        if (body != null && body.gameObject.activeSelf) body.gameObject.SetActive(false);
        if (plateRoot != null && plateRoot != transform && plateRoot.gameObject.activeSelf) plateRoot.gameObject.SetActive(false);
    }

    public void _NetAway(bool cannotBeHit, bool gone, string words)
    {
        away = cannotBeHit;
        hidden = gone;
        if (body != null && body.gameObject.activeSelf == gone) body.gameObject.SetActive(!gone);
        if (gone && plateRoot != null && plateRoot != transform && plateRoot.gameObject.activeSelf) plateRoot.gameObject.SetActive(false);
        if (gone)
        {
            if (raidHud != null) raidHud._RaidShowAt(raidSlot, false);      // a defeated boss's bar does not stay on the screen
            casting = false;
            exposedUntil = -100f;
            taken = 0f;
        }
        if (words.Length > 0) Say(words);
        plateAt = 0f;
    }

    /// <summary>Its health, taken as the master has it: when it returns, or stands whole at its post again.</summary>
    public void _NetSnap(float healthNow, float fullHealth)
    {
        maxHealth = fullHealth;
        health = healthNow;
        lagShown = fullHealth > 0f ? Mathf.Clamp01(healthNow / fullHealth) : 1f;
        ownHitAt = -100f;
        taken = 0f;
        plateAt = 0f;
    }

    /// <summary>The name of the attack it is casting, for the cast bar.</summary>
    public void _NetCastName(string words)
    {
        attackName = words.ToUpper();
        if (castName != null) castName.text = attackName;
    }

    /// <summary>
    /// Once a frame, from the enemy manager. The master's health is slower to arrive than this
    /// client's own hits, so for a second after one of those the bar only follows the master
    /// downward; after that it takes the master's number, up or down.
    /// </summary>
    public void _NetState(float healthNow, float fullHealth, bool castingNow, float castEndsAt, float castTakes, int pipsNow, float exposedEndsAt, bool fighting)
    {
        if (fullHealth != maxHealth)
        {
            maxHealth = fullHealth;
            plateAt = 0f;
        }
        if (healthNow < health || Time.time - ownHitAt > 1f) health = healthNow;
        if (castingNow != casting || pipsNow != pipsLeft || fighting != netFighting) plateAt = 0f;
        casting = castingNow;
        castEnd = castEndsAt;
        castSeconds = castTakes;
        pipsLeft = pipsNow;
        if (exposedEndsAt > exposedUntil || exposedEndsAt < Time.time) exposedUntil = exposedEndsAt;
        netFighting = fighting;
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
        if (hidden) return;
        float now = Time.time;
        if (bleed > 0f && maxHealth > 0f && health > maxHealth * 0.4f)
        {
            health -= maxHealth * bleed * Time.deltaTime;
        }
        bool provoked = disposition == Neutral && now < provokedUntil;
        if (wasProvoked && !provoked)
        {
            // it has calmed down: it goes back to rest at full health
            if (maxHealth > 0f) health = maxHealth;
            Say("Calm again");
        }
        wasProvoked = provoked;
        if (now >= plateAt)
        {
            plateAt = now + 0.25f;
            ShowPlate();
        }
        ShowBars();
        FacePlayer();
        if (body != null && jolt > 0f)
        {
            jolt -= Time.deltaTime * 5f;
            if (jolt < 0f) jolt = 0f;
            body.localScale = new Vector3(bodyScale.x * (1f + 0.35f * jolt), bodyScale.y * (1f - 0.3f * jolt), bodyScale.z * (1f + 0.35f * jolt));
        }
    }

    /// <summary>
    /// How high over its feet the player's combat text starts on this target: just under its plate,
    /// so the numbers clear a large body. 1.7 m for a dummy of the usual size.
    /// </summary>
    public float _TextHeight()
    {
        if (plateRoot == null) return 1.7f;
        float h = plateRoot.position.y - transform.position.y - 0.4f;
        return h > 1.7f ? h : 1.7f;
    }

    /// <summary>A whole number with a comma between each three figures: 30000 is 30,000.</summary>
    private string Thousands(int n)
    {
        string digits = n < 0 ? (-n).ToString() : n.ToString();
        string grouped = "";
        int count = 0;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            if (count > 0 && count % 3 == 0) grouped = "," + grouped;
            grouped = digits.Substring(i, 1) + grouped;
            count += 1;
        }
        return n < 0 ? "-" + grouped : grouped;
    }

    /// <summary>Turns the plate about the upright axis so the local player reads it from any side.</summary>
    private void FacePlayer()
    {
        if (plateRoot == null) return;
        VRCPlayerApi player = Networking.LocalPlayer;
        if (!Utilities.IsValid(player)) return;
        Vector3 toPlate = plateRoot.position - player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        toPlate.y = 0f;
        // past the nameplate distance the plate is put aside
        bool near = toPlate.sqrMagnitude <= plateRange * plateRange;
        if (plateRoot != transform && plateRoot.gameObject.activeSelf != near) plateRoot.gameObject.SetActive(near);
        if (!near) return;
        // a canvas reads correctly when its forward axis points away from the viewer
        if (toPlate.sqrMagnitude > 0.01f) plateRoot.rotation = Quaternion.LookRotation(toPlate, Vector3.up);
    }

    /// <summary>Green friendly, yellow neutral, red hostile or provoked.</summary>
    private Color StanceColour()
    {
        if (disposition == Friendly) return new Color(0.48f, 0.89f, 0.54f, 1f);
        if (disposition == Hostile || Time.time < provokedUntil) return new Color(0.94f, 0.38f, 0.3f, 1f);
        return new Color(0.96f, 0.88f, 0.31f, 1f);
    }

    /// <summary>The drawn bars, every frame so they move smoothly: health in the stance colour, the last hit draining behind it, and the cast.</summary>
    private void ShowBars()
    {
        if (healthBar != null)
        {
            bool shown = maxHealth > 0f;
            if (healthBar.activeSelf != shown) healthBar.SetActive(shown);
            if (shown)
            {
                float share = Mathf.Clamp01(health / maxHealth);
                if (healthFill != null)
                {
                    healthFill.fillAmount = share;
                    healthFill.color = StanceColour();
                }
                if (share > lagShown) lagShown = share;
                else lagShown = Mathf.MoveTowards(lagShown, share, Time.deltaTime * 0.35f);
                if (healthLag != null) healthLag.fillAmount = lagShown;
            }
        }
        if (castFill != null)
        {
            if (castFill.enabled != casting) castFill.enabled = casting;
            if (casting && castSeconds > 0f) castFill.fillAmount = Mathf.Clamp01(1f - (castEnd - Time.time) / castSeconds);
        }
        if (castName != null && castName.enabled != casting) castName.enabled = casting;
        if (castTrack != null && castTrack.enabled != casting) castTrack.enabled = casting;
        if (raidHud != null) FeedRaid();
    }

    /// <summary>
    /// A raid boss shows its big bar on the screen while the player is within raidRange, or while it
    /// fights. Every frame it sends its bars; its words go a few times a second, with the plate.
    /// </summary>
    private void FeedRaid()
    {
        VRCPlayerApi player = Networking.LocalPlayer;
        bool near = false;
        if (Utilities.IsValid(player) && maxHealth > 0f)
        {
            bool fighting = disposition == Hostile ? false : Time.time < provokedUntil;
            near = fighting || (player.GetPosition() - transform.position).sqrMagnitude <= raidRange * raidRange;
        }
        if (near != raidNear)
        {
            raidNear = near;
            raidHud._RaidShowAt(raidSlot, near);
            if (near) ShowPlate();
        }
        if (!near) return;
        float share = Mathf.Clamp01(health / maxHealth);
        float cast = casting && castSeconds > 0f ? Mathf.Clamp01(1f - (castEnd - Time.time) / castSeconds) : 0f;
        raidHud._RaidBarsAt(raidSlot, share, lagShown, StanceColour(), casting, cast);
    }

    /// <summary>A boss's phase, from its health: the bar is marked in equal parts.</summary>
    private int Phase()
    {
        if (maxHealth <= 0f || phases < 2) return 1;
        int p = Mathf.FloorToInt((1f - Mathf.Clamp01(health / maxHealth)) * phases) + 1;
        return Mathf.Clamp(p, 1, phases);
    }

    private string Join(string words, string more)
    {
        return words.Length > 0 ? words + "   " + more : more;
    }

    private void ShowPlate()
    {
        // the colour says how it treats the player, and the mark's shape says the same without colour
        Color colour = StanceColour();
        if (nameText != null) nameText.color = colour;
        if (markImage != null) markImage.color = colour;
        if (crestInner != null) crestInner.color = colour;
        if (pipImages != null)
        {
            for (int i = 0; i < pipImages.Length; i++)
            {
                if (pipImages[i] == null) continue;
                pipImages[i].color = i < pipsLeft ? new Color(0.957f, 0.925f, 0.863f, 1f) : new Color(0.27f, 0.24f, 0.3f, 1f);
            }
        }
        if (subtitleText != null) subtitleText.text = "BOSS, PHASE " + Phase().ToString() + " OF " + phases.ToString();
        if (percentText != null) percentText.text = maxHealth > 0f ? Mathf.CeilToInt(Mathf.Clamp01(health / maxHealth) * 100f).ToString() + "%" : "";
        string numbers = maxHealth > 0f ? Thousands(Mathf.CeilToInt(health)) + " / " + Thousands(Mathf.CeilToInt(maxHealth)) : "";
        if (healthNumbers != null) healthNumbers.text = numbers;
        if (raidHud != null && raidNear)
        {
            raidHud._RaidHealthAt(raidSlot, numbers);
            raidHud._RaidWordsAt(raidSlot, title.ToUpper(), colour, markImage != null ? markImage.sprite : null, "PHASE " + Phase().ToString() + " OF " + phases.ToString(),
                Mathf.CeilToInt(Mathf.Clamp01(health / maxHealth) * 100f).ToString() + "%", pipsLeft, armorPips, attackName);
        }

        if (plate == null) return;
        string words = "";
        if (disposition == Neutral && Time.time < provokedUntil) words = "PROVOKED";
        if (Time.time < tauntedUntil) words = Join(words, "TAUNTED");
        if (Time.time < markedUntil) words = Join(words, "MARKED");
        if (Time.time < exposedUntil) words = Join(words, "EXPOSED");
        else if (casting) words = Join(words, "CASTING");
        if (maxHealth > 0f && percentText == null) words = Join(words, Mathf.CeilToInt(health).ToString() + " / " + Mathf.CeilToInt(maxHealth).ToString());
        if (taken > 0f)
        {
            string hit = "TAKEN " + Mathf.RoundToInt(taken).ToString();
            if (Time.time - lastHitAt < 1.5f) hit += "  LAST " + Mathf.RoundToInt(lastHit).ToString() + (lastCrit ? "!" : "");
            words = Join(words, hit);
        }
        if (healed > 0f) words = Join(words, "HEALED " + Mathf.RoundToInt(healed).ToString());
        if (Time.time < noteUntil) words += (words.Length > 0 ? "\n" : "") + note;
        plate.text = words;
    }
}
