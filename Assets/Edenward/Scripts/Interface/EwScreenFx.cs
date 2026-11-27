using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// Screen effects for the buffs and debuffs that matter most (design document, section 19): a
/// frame of colour round the edge of the view, so a player knows without reading the display.
///
/// There are two layers. The harm layer is a wide frame that closes in: black when downed,
/// pale and hatched as Erasure nears its end, red and beating at low health, red-orange for
/// Shredded, amber for Feedback, dull orange for an overheated Tinkerer (Burned Out, after party
/// haste, has none). The boon layer is a thin
/// bright rim: gold and streaming for haste, the class's own colour for its signature, blue
/// for a guard, and a dark indigo that closes in for stealth. Each layer shows the one thing
/// that matters most, and the combat manager decides which.
///
/// A third layer is for comfort, not news: in VR, with the Settings page's vignette on, the edges
/// of the view darken as the player moves fast (EwMotion decides how much), so less of the world
/// rushes past at the sides.
///
/// It is large quads that follow the head, with a shader that draws from where each pixel
/// is on the screen. Nothing is synced, and they sit on the PlayerLocal layer so that mirrors
/// do not show them. In VR the frames start further in, where the lenses can see them, and are
/// weaker. With the photosensitivity setting on, nothing pulses.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwScreenFx : UdonSharpBehaviour
{
    public MeshRenderer harmQuad;
    public MeshRenderer boonQuad;
    [Tooltip("The VR comfort vignette, darkest at the edges in fast movement.")]
    public MeshRenderer comfortQuad;
    [Tooltip("For the photosensitivity setting: with it on, the frames hold steady.")]
    public EwTelegraphs telegraphs;
    [Tooltip("Off hides every screen effect.")]
    public bool shown = true;
    [Tooltip("How strong the frames are in VR against desktop, and how much further in they start.")]
    public float vrStrength = 0.7f;
    public float vrInset = 0.2f;

    public const int HARM_NONE = 0;
    public const int HARM_DOWNED = 1;
    public const int HARM_ERASURE = 2;
    public const int HARM_LOW_HEALTH = 3;
    public const int HARM_SHREDDED = 4;
    public const int HARM_FEEDBACK = 5;
    public const int HARM_SPENT = 6;

    public const int BOON_NONE = 0;
    public const int BOON_STEALTH = 1;
    public const int BOON_HASTE = 2;
    public const int BOON_SURGE = 3;
    public const int BOON_GUARD = 4;

    private VRCPlayerApi me;
    private bool inVR;
    private bool started;
    private MaterialPropertyBlock harmBlock;
    private MaterialPropertyBlock boonBlock;
    private MaterialPropertyBlock comfortBlock;
    private float comfortWant;
    private float comfortNow;
    private int harm;
    private float harmLevel;
    private int boon;
    private int boonClass;
    // what each layer is drawing: its colour, strength and shape stay as they were while it fades out
    private float harmFade;
    private float boonFade;
    private Color harmColour;
    private Color boonColour;
    private float harmStrength;
    private float boonStrength;
    private Vector4 harmShape;
    private Vector4 boonShape;
    private float harmBeat;                // pulses a second, and how deep, 0 to 1
    private float harmDepth;
    private float boonBeat;
    private float boonDepth;
    private float[] classColours;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        harmBlock = new MaterialPropertyBlock();
        boonBlock = new MaterialPropertyBlock();
        comfortBlock = new MaterialPropertyBlock();
        classColours = EwClassData.ResourceColour();
        if (comfortQuad != null) comfortQuad.enabled = false;
        if (harmQuad != null) harmQuad.enabled = false;
        if (boonQuad != null) boonQuad.enabled = false;
        started = true;
    }

    /// <summary>
    /// From the combat manager, a few times a second: the harm that matters most and how far gone
    /// it is from 0 to 1, the boon that matters most, and the class in play for its colour.
    /// </summary>
    public void _Feed(int harmKind, float level, int boonKind, int playerClass)
    {
        harm = harmKind;
        harmLevel = Mathf.Clamp01(level);
        boon = boonKind;
        boonClass = playerClass;
    }

    /// <summary>From EwMotion, once a frame: how far the comfort vignette closes in, 0 to 1. It is 0 on desktop and with the setting off.</summary>
    public void _Comfort(float level)
    {
        comfortWant = Mathf.Clamp01(level);
    }

    private void Update()
    {
        if (!started || !Utilities.IsValid(me)) return;
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        transform.SetPositionAndRotation(head.position, head.rotation);
        float dt = Time.deltaTime;
        bool steady = telegraphs != null && telegraphs.photosensitive;

        // ---- the comfort layer: it closes quickly and opens gently ----
        comfortNow = Mathf.MoveTowards(comfortNow, comfortWant, dt * (comfortWant > comfortNow ? 4f : 1.5f));
        if (comfortQuad != null)
        {
            if (comfortNow <= 0.003f)
            {
                if (comfortQuad.enabled) comfortQuad.enabled = false;
            }
            else
            {
                comfortBlock.SetColor("_Color", new Color(0f, 0f, 0f, 0.92f * comfortNow));
                comfortBlock.SetVector("_Shape", new Vector4(Mathf.Lerp(0.75f, 0.32f, comfortNow), 5f, 0f, 0f));
                comfortQuad.SetPropertyBlock(comfortBlock);
                if (!comfortQuad.enabled) comfortQuad.enabled = true;
            }
        }

        // ---- the harm layer ----
        if (harm != HARM_NONE && shown)
        {
            float l = harmLevel;
            harmBeat = 0f;
            harmDepth = 0f;
            if (harm == HARM_DOWNED)
            {
                harmColour = new Color(0.04f, 0.04f, 0.06f, 1f);
                harmStrength = 0.8f;
                harmShape = new Vector4(0.25f, 4f, 0f, 0f);
            }
            else if (harm == HARM_ERASURE)
            {
                harmColour = new Color(0.75f, 0.95f, 1f, 1f);
                harmStrength = 0.25f + 0.45f * l;
                harmShape = new Vector4(0.6f - 0.2f * l, 3f, 1f, 2f);
                harmBeat = 2f;
                harmDepth = 0.3f;
            }
            else if (harm == HARM_LOW_HEALTH)
            {
                harmColour = new Color(0.91f, 0.224f, 0.184f, 1f);
                harmStrength = 0.3f + 0.4f * l;
                harmShape = new Vector4(0.62f - 0.15f * l, 3f, 0f, 0f);
                harmBeat = 1.1f + 0.9f * l;
                harmDepth = 0.5f;
            }
            else if (harm == HARM_SHREDDED)
            {
                harmColour = new Color(1f, 0.35f, 0.2f, 1f);
                harmStrength = 0.3f + 0.25f * l;
                harmShape = new Vector4(0.68f, 2f, 1f, 0.6f);
                harmBeat = 0.5f;
                harmDepth = 0.25f;
            }
            else if (harm == HARM_FEEDBACK)
            {
                harmColour = new Color(1f, 0.6f, 0.16f, 1f);
                harmStrength = 0.25f + 0.3f * l;
                harmShape = new Vector4(0.7f, 2f, 1f, 3f);
                harmBeat = 3f;
                harmDepth = 0.2f;
            }
            else
            {
                harmColour = new Color(0.6f, 0.4f, 0.25f, 1f);
                harmStrength = 0.3f;
                harmShape = new Vector4(0.72f, 2f, 0f, 0f);
            }
            harmFade = Mathf.MoveTowards(harmFade, 1f, dt * 4f);
        }
        else
        {
            harmFade = Mathf.MoveTowards(harmFade, 0f, dt * 2.5f);
        }
        Paint(harmQuad, harmBlock, harmColour, harmStrength * harmFade, harmShape, steady ? 0f : harmBeat, harmDepth);

        // ---- the boon layer ----
        if (boon != BOON_NONE && shown)
        {
            boonBeat = 0f;
            boonDepth = 0f;
            if (boon == BOON_STEALTH)
            {
                boonColour = new Color(0.1f, 0.1f, 0.26f, 1f);
                boonStrength = 0.6f;
                boonShape = new Vector4(0.5f, 3f, 0f, 0f);
            }
            else if (boon == BOON_HASTE)
            {
                boonColour = new Color(1f, 0.769f, 0.18f, 1f);
                boonStrength = 0.55f;
                boonShape = new Vector4(0.86f, 1f, 1f, 4f);
            }
            else if (boon == BOON_SURGE)
            {
                int c = Mathf.Clamp(boonClass, 0, EwClassData.Count - 1) * 3;
                boonColour = new Color(classColours[c], classColours[c + 1], classColours[c + 2], 1f);
                boonStrength = 0.55f;
                boonShape = new Vector4(0.84f, 2f, 0f, 0f);
                boonBeat = 1f;
                boonDepth = 0.3f;
            }
            else
            {
                boonColour = new Color(0.247f, 0.706f, 1f, 1f);
                boonStrength = 0.5f;
                boonShape = new Vector4(0.86f, 1f, 0f, 0f);
            }
            boonFade = Mathf.MoveTowards(boonFade, 1f, dt * 5f);
        }
        else
        {
            boonFade = Mathf.MoveTowards(boonFade, 0f, dt * 3f);
        }
        Paint(boonQuad, boonBlock, boonColour, boonStrength * boonFade, boonShape, steady ? 0f : boonBeat, boonDepth);
    }

    /// <summary>Draws one layer, or puts it away when there is nothing to draw.</summary>
    private void Paint(MeshRenderer quad, MaterialPropertyBlock block, Color colour, float strength, Vector4 shape, float beat, float depth)
    {
        if (quad == null) return;
        if (strength <= 0.003f)
        {
            if (quad.enabled) quad.enabled = false;
            return;
        }
        if (beat > 0f) strength *= 1f - depth * (0.5f + 0.5f * Mathf.Sin(Time.time * beat * 6.2832f));
        if (inVR)
        {
            strength *= vrStrength;
            shape.x = Mathf.Max(0.05f, shape.x - vrInset);
        }
        colour.a = Mathf.Clamp01(strength);
        block.SetColor("_Color", colour);
        block.SetVector("_Shape", shape);
        quad.SetPropertyBlock(block);
        if (!quad.enabled) quad.enabled = true;
    }
}
