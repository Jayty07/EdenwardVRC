using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// The barrage over the starting battlefield (owner's direction, 7 December 2026): for as long as a
/// player is there, both sides fire on each other, and the shells are seen crossing overhead.
///
/// Each side has a battery on its outer cliff. A shell leaves one of its guns, climbs high over the
/// ridge and comes down on the other side's cliff, beyond anywhere a player can stand. It is scenery:
/// nothing it does touches a player, an enemy or a quest. It runs on each client for that client
/// alone, with its own dice, so it sends nothing over the network; two players do not see the same
/// shells, and nothing depends on them agreeing.
///
/// Comfort (section 6): nothing moves the player's view and nothing shakes. A muzzle flash and a burst
/// are small, far away and brief, and the two sides together fire fewer than two shells a second, which
/// keeps the sky under the limit of three flashes a second.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwArtillery : UdonSharpBehaviour
{
    [Tooltip("The middle of the battlefield. The barrage runs only while the player is within range of it.")]
    public Transform centre;
    public float range = 430f;
    [Tooltip("The muzzles of each side's guns.")]
    public Transform[] outlawGuns;
    public Transform[] ashcloakGuns;
    [Tooltip("The shells: the first half are the Outlaws', the second half the Ashcloak's.")]
    public Transform[] shells;
    [Tooltip("One burst for each shell, shown where it lands.")]
    public Transform[] bursts;
    [Tooltip("One flash for each gun: the Outlaws' guns, then the Ashcloak's.")]
    public Transform[] flashes;
    public AudioSource fireVoice;
    public AudioSource hitVoice;
    public AudioClip fireClip;
    public AudioClip hitClip;
    [Tooltip("Seconds between one side's shots: the shortest and the longest.")]
    public float gapMin = 2f;
    public float gapMax = 4.5f;
    [Tooltip("Seconds a shell is in the air.")]
    public float flightMin = 5f;
    public float flightMax = 7.5f;
    [Tooltip("How far above the straight line between the guns a shell climbs, in metres.")]
    public float apexMin = 90f;
    public float apexMax = 140f;

    private bool started;
    private bool shown;
    private Vector3[] from;
    private Vector3[] to;
    private float[] began;
    private float[] span;
    private float[] apex;
    private bool[] flying;
    private float[] burstAt;
    private float[] flashAt;
    private float[] nextFire;

    private void Start()
    {
        if (shells == null || bursts == null || outlawGuns == null || ashcloakGuns == null) return;
        int n = shells.Length;
        from = new Vector3[n];
        to = new Vector3[n];
        began = new float[n];
        span = new float[n];
        apex = new float[n];
        flying = new bool[n];
        burstAt = new float[n];
        flashAt = new float[flashes != null ? flashes.Length : 0];
        nextFire = new float[2];
        for (int i = 0; i < n; i++) burstAt[i] = -10f;
        for (int i = 0; i < flashAt.Length; i++) flashAt[i] = -10f;
        HideAll();
        started = true;
    }

    private void HideAll()
    {
        for (int i = 0; i < shells.Length; i++)
        {
            flying[i] = false;
            if (shells[i] != null) shells[i].gameObject.SetActive(false);
            if (i < bursts.Length && bursts[i] != null) bursts[i].gameObject.SetActive(false);
        }
        for (int i = 0; flashes != null && i < flashes.Length; i++)
        {
            if (flashes[i] != null) flashes[i].gameObject.SetActive(false);
        }
        shown = false;
    }

    private void Update()
    {
        if (!started || centre == null) return;
        VRCPlayerApi me = Networking.LocalPlayer;
        if (!Utilities.IsValid(me)) return;
        bool near = (me.GetPosition() - centre.position).sqrMagnitude < range * range;
        if (!near)
        {
            if (shown) HideAll();
            return;
        }
        float now = Time.time;
        if (!shown)
        {
            // just arrived: the two sides do not open on the same beat
            shown = true;
            nextFire[0] = now + Random.Range(0.3f, 1.5f);
            nextFire[1] = now + Random.Range(1.2f, 2.6f);
        }
        for (int side = 0; side < 2; side++)
        {
            if (now < nextFire[side]) continue;
            nextFire[side] = now + Random.Range(gapMin, gapMax);
            Fire(side, now);
        }
        for (int i = 0; i < shells.Length; i++)
        {
            if (flying[i] && shells[i] != null)
            {
                float u = (now - began[i]) / span[i];
                if (u >= 1f) Land(i, now);
                else
                {
                    // a straight line between the guns with an arc on top of it; the shell points along its path
                    Vector3 flat = to[i] - from[i];
                    Vector3 at = from[i] + flat * u + Vector3.up * (apex[i] * 4f * u * (1f - u));
                    Vector3 along = flat + Vector3.up * (apex[i] * 4f * (1f - 2f * u));
                    shells[i].SetPositionAndRotation(at, Quaternion.LookRotation(along.normalized, Vector3.up));
                }
            }
            if (i < bursts.Length && bursts[i] != null && bursts[i].gameObject.activeSelf)
            {
                // a burst swells in a moment and shrinks away: its size changes, never its brightness
                float age = now - burstAt[i];
                if (age > 0.9f) bursts[i].gameObject.SetActive(false);
                else
                {
                    float size = age < 0.15f ? age / 0.15f : 1f - (age - 0.15f) / 0.75f;
                    size = 16f * Mathf.Clamp01(size);
                    bursts[i].localScale = new Vector3(size, size * 0.7f, size);
                }
            }
        }
        for (int i = 0; i < flashAt.Length; i++)
        {
            if (flashes[i] != null && flashes[i].gameObject.activeSelf && now - flashAt[i] > 0.14f) flashes[i].gameObject.SetActive(false);
        }
    }

    /// <summary>One side fires: a free shell of its own leaves one of its guns for somewhere near one of the other side's.</summary>
    private void Fire(int side, float now)
    {
        Transform[] mine = side == 0 ? outlawGuns : ashcloakGuns;
        Transform[] theirs = side == 0 ? ashcloakGuns : outlawGuns;
        if (mine.Length == 0 || theirs.Length == 0) return;
        int half = shells.Length / 2;
        int free = -1;
        for (int i = side * half; i < side * half + half; i++)
        {
            if (!flying[i])
            {
                free = i;
                break;
            }
        }
        if (free < 0) return;
        int gun = Random.Range(0, mine.Length);
        Transform muzzle = mine[gun];
        Transform mark = theirs[Random.Range(0, theirs.Length)];
        if (muzzle == null || mark == null || shells[free] == null) return;
        from[free] = muzzle.position;
        // it lands along the far cliff, wide of the gun it was aimed at
        to[free] = mark.position + new Vector3(Random.Range(-8f, 8f), Random.Range(-4f, 1f), Random.Range(-34f, 34f));
        began[free] = now;
        span[free] = Random.Range(flightMin, flightMax);
        apex[free] = Random.Range(apexMin, apexMax);
        flying[free] = true;
        shells[free].position = from[free];
        shells[free].gameObject.SetActive(true);
        int flash = side == 0 ? gun : outlawGuns.Length + gun;
        if (flashes != null && flash < flashes.Length && flashes[flash] != null)
        {
            flashAt[flash] = now;
            flashes[flash].gameObject.SetActive(true);
        }
        if (fireVoice != null && fireClip != null)
        {
            fireVoice.transform.position = from[free];
            fireVoice.PlayOneShot(fireClip);
        }
    }

    private void Land(int i, float now)
    {
        flying[i] = false;
        shells[i].gameObject.SetActive(false);
        if (i < bursts.Length && bursts[i] != null)
        {
            burstAt[i] = now;
            bursts[i].position = to[i];
            bursts[i].localScale = Vector3.zero;
            bursts[i].gameObject.SetActive(true);
        }
        if (hitVoice != null && hitClip != null)
        {
            hitVoice.transform.position = to[i];
            hitVoice.PlayOneShot(hitClip);
        }
    }
}
