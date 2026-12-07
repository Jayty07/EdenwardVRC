using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// Turns the cobbled machinery of the printing bay (code drop 46): each part spins about its own axis
/// at its own speed, and a part with a wobble rocks a little as it goes, as if its bearing were worn.
/// One script turns every part, so the bay costs one update. Nothing here moves the player or their
/// view, and nothing flashes.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwSpin : UdonSharpBehaviour
{
    public Transform[] parts;
    [Tooltip("For each part: the axis it turns about, in its own space.")]
    public Vector3[] axes;
    [Tooltip("For each part: degrees a second. Negative turns the other way, as meshed gears do.")]
    public float[] speeds;
    [Tooltip("For each part: degrees it rocks to each side as it turns. 0 for a part that runs true.")]
    public float[] wobbles;
    [Tooltip("Parts further than this from the player stand still.")]
    public float range = 80f;

    private Quaternion[] rest;
    private float[] turned;
    private bool started;

    private void Start()
    {
        if (parts == null) return;
        rest = new Quaternion[parts.Length];
        turned = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i] != null) rest[i] = parts[i].localRotation;
        }
        started = true;
    }

    private void Update()
    {
        if (!started || axes == null || speeds == null) return;
        VRCPlayerApi me = Networking.LocalPlayer;
        if (!Utilities.IsValid(me)) return;
        if ((me.GetPosition() - transform.position).sqrMagnitude > range * range) return;
        float dt = Time.deltaTime;
        float t = Time.time;
        for (int i = 0; i < parts.Length && i < axes.Length && i < speeds.Length; i++)
        {
            if (parts[i] == null) continue;
            turned[i] = Mathf.Repeat(turned[i] + speeds[i] * dt, 360f);
            Quaternion q = rest[i] * Quaternion.AngleAxis(turned[i], axes[i]);
            float w = wobbles != null && i < wobbles.Length ? wobbles[i] : 0f;
            if (w != 0f) q = q * Quaternion.Euler(Mathf.Sin(t * 2.3f + i) * w, 0f, Mathf.Cos(t * 1.7f + i * 2f) * w);
            parts[i].localRotation = q;
        }
    }
}
