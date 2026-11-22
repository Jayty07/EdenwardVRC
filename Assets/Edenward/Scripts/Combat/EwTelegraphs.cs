using UdonSharp;
using UnityEngine;

/// <summary>
/// The telegraph pool (design document, sections 10 and 21).
///
/// A telegraph is drawn by a Unity Projector that hangs above it and looks straight down, so
/// the shape lies on whatever ground is under it, slopes included. This behaviour owns a fixed
/// set of projectors, each with a material of its own, and hands them out. Nothing is created
/// or destroyed while the game runs.
///
/// The projectors come in sizes. Reach is half a projector's length in metres, along the way
/// its telegraph faces, and Reach Side is half its width. Most are square; the lane projectors
/// are long and narrow. A telegraph takes the first free projector that covers it, so a small
/// circle or a thin lane does not make Unity redraw a wide stretch of ground. A projector
/// redraws every piece of ground it touches, whole, which is why the ground is built in tiles.
///
/// This behaviour never touches the Projector component itself. It moves the projector's
/// object, switches it on and off, and sets values on its material. The frustum, the layers
/// that receive the picture and the material are set once, by Edenward > Build proving ground.
///
/// It has no Update of its own. The combat manager calls _Tick once a frame, as section 21
/// asks: one frame loop, and no telegraph with an update of its own.
///
/// Sources, in the order of the lists below: 0 enemy, 1 your own, 2 ally, 3 heal.
/// Shapes are EwGeo's: 0 circle, 1 cone, 2 rectangle, 3 ring.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTelegraphs : UdonSharpBehaviour
{
    public const int SOURCE_ENEMY = 0;
    public const int SOURCE_OWN = 1;
    public const int SOURCE_ALLY = 2;
    public const int SOURCE_HEAL = 3;

    [Header("The projectors, smallest first")]
    [Tooltip("The objects that carry the Projector components.")]
    public Transform[] projectors;
    [Tooltip("The material of each projector, in the same order. Every projector needs a material of its own.")]
    public Material[] materials;
    [Tooltip("Half the length of each projector's frustum, in metres. It must match the projector's Orthographic Size.")]
    public float[] reach;
    [Tooltip("Half the width of each projector's frustum, in metres: Reach times the projector's Aspect Ratio. Left empty, every projector is square.")]
    public float[] reachSide;
    [Tooltip("How far above a telegraph its projector hangs, in metres. The projector's Far Clip Plane must be twice this, so ground this far above or below still receives the picture.")]
    public float height = 20f;

    [Header("Photosensitivity")]
    [Tooltip("Photosensitivity mode: no telegraph flashes. One that lands shows full for a moment and clears. The tablet's Settings page sets it.")]
    public bool photosensitive = false;

    [Header("The look of each source: enemy, your own, ally, heal")]
    [Tooltip("The telegraph colour set from the Settings page: 0 standard, 1 red-green, 2 blue-yellow.")]
    public int palette = 0;
    [Tooltip("Four tiles a set, the sets one after another: standard, then red-green, then blue-yellow. With only four, every set looks standard.")]
    public Texture[] edgeTiles;
    public Texture[] groundTiles;
    public Texture[] fillTiles;
    [Tooltip("Width of the edge band, in texels.")]
    public float[] edgeWidth;
    [Tooltip("Width of the solid line on the outline itself, in texels. 0 for none.")]
    public float[] lineWidth;
    [Tooltip("Four colours a set, as the tiles.")]
    public Color[] lineColour;
    public Color[] frontColour;
    public Color[] flashColour;
    [Tooltip("Depth bias of each source. The source with the bias furthest below zero draws on top where telegraphs overlap.")]
    public float[] bias;

    // ---- one entry for each projector ----
    private int[] phase;              // 0 free, 1 filled by its caller, 2 fills by the clock, 3 clearing
    private GameObject[] objects;
    private int[] source;
    private int[] shape;
    private float[] sizeA;
    private float[] sizeB;
    private Vector3[] origin;
    private float[] yaw;
    private float[] fill;
    private float[] flash;            // 1 as it lands, falling to 0
    private float[] strength;         // 1 whole, falling to 0 as it clears
    private float[] startTime;        // phase 2: when the fill began
    private float[] castSeconds;      // phase 2: how long the fill takes
    private float[] stayUntil;        // phase 2: when it starts to clear, after it has landed
    private bool[] landed;
    private bool[] stale;             // the material is behind the values above

    private int count;
    private bool ready;

    private void Start()
    {
        if (projectors == null || materials == null || reach == null
            || projectors.Length == 0 || materials.Length != projectors.Length || reach.Length != projectors.Length)
        {
            Debug.LogError("[EwTelegraphs] Projectors, Materials and Reach must be lists of the same length. Build the proving ground again from the Edenward menu.");
            return;
        }
        if (edgeTiles == null || edgeTiles.Length < 4 || groundTiles == null || groundTiles.Length < 4 || fillTiles == null || fillTiles.Length < 4
            || edgeWidth == null || edgeWidth.Length < 4 || lineWidth == null || lineWidth.Length < 4
            || lineColour == null || lineColour.Length < 4 || frontColour == null || frontColour.Length < 4
            || flashColour == null || flashColour.Length < 4 || bias == null || bias.Length < 4)
        {
            Debug.LogError("[EwTelegraphs] Each list under The look of each source needs four entries: enemy, your own, ally, heal.");
            return;
        }
        count = projectors.Length;
        if (reachSide == null || reachSide.Length != count)
        {
            // a scene built before the lane projectors: every projector is square
            reachSide = new float[count];
            for (int i = 0; i < count; i++) reachSide[i] = reach[i];
        }
        phase = new int[count];
        objects = new GameObject[count];
        source = new int[count];
        shape = new int[count];
        sizeA = new float[count];
        sizeB = new float[count];
        origin = new Vector3[count];
        yaw = new float[count];
        fill = new float[count];
        flash = new float[count];
        strength = new float[count];
        startTime = new float[count];
        castSeconds = new float[count];
        stayUntil = new float[count];
        landed = new bool[count];
        stale = new bool[count];
        for (int i = 0; i < count; i++)
        {
            if (projectors[i] == null || materials[i] == null)
            {
                Debug.LogError("[EwTelegraphs] Projector " + i.ToString() + " or its material is missing.");
                return;
            }
            objects[i] = projectors[i].gameObject;
            objects[i].SetActive(false);
        }
        ready = true;
    }

    /// <summary>
    /// Shows a telegraph, empty, and returns its number, or -1 when every projector that could
    /// cover it is in use. The caller fills it with _SetFill, or hands the fill to the clock with _Timed.
    /// origin is the shape's origin on the ground, at the height of the ground there.
    /// </summary>
    public int _Show(int sourceKind, int shapeKind, Vector3 at, float yawDeg, float a, float b)
    {
        if (!ready) return -1;
        if (sourceKind < 0 || sourceKind > 3) return -1;
        float needSide = EwGeo.BoxSide(shapeKind, a, b) + 0.1f;
        float needLength = EwGeo.BoxLength(shapeKind, a, b) + 0.1f;
        int slot = -1;
        for (int i = 0; i < count; i++)
        {
            if (phase[i] == 0 && reach[i] >= needLength && reachSide[i] >= needSide)
            {
                slot = i;
                break;
            }
        }
        if (slot < 0) return -1;

        phase[slot] = 1;
        source[slot] = sourceKind;
        shape[slot] = shapeKind;
        sizeA[slot] = a;
        sizeB[slot] = b;
        fill[slot] = 0f;
        flash[slot] = 0f;
        strength[slot] = 1f;
        landed[slot] = false;

        Material m = materials[slot];
        // the colour set's own tiles and colours, where it has them
        int tile = palette * 4 + sourceKind;
        if (palette < 0 || tile >= edgeTiles.Length || tile >= groundTiles.Length || tile >= fillTiles.Length) tile = sourceKind;
        int tint = palette * 4 + sourceKind;
        if (palette < 0 || tint >= lineColour.Length || tint >= frontColour.Length || tint >= flashColour.Length) tint = sourceKind;
        m.SetTexture("_EdgeTex", edgeTiles[tile]);
        m.SetTexture("_GroundTex", groundTiles[tile]);
        m.SetTexture("_FillTex", fillTiles[tile]);
        m.SetFloat("_EdgeWidth", edgeWidth[sourceKind]);
        m.SetFloat("_LineWidth", lineWidth[sourceKind]);
        m.SetColor("_LineColor", lineColour[tint]);
        m.SetColor("_FrontColor", frontColour[tint]);
        m.SetColor("_FlashColor", flashColour[tint]);
        m.SetFloat("_Bias", bias[sourceKind]);
        m.SetVector("_EwShape", new Vector4(shapeKind, a, b, 0f));
        m.SetVector("_EwBox", new Vector4(reachSide[slot] * 2f, reach[slot] * 2f, EwGeo.BoxForward(shapeKind, a, b), 0f));
        m.SetVector("_EwState", new Vector4(0f, 0f, 1f, 0f));
        stale[slot] = false;

        _Place(slot, at, yawDeg);
        objects[slot].SetActive(true);
        return slot;
    }

    /// <summary>Moves a telegraph. Used for one that follows its caster's aim until it lands.</summary>
    public void _Place(int slot, Vector3 at, float yawDeg)
    {
        if (!Live(slot)) return;
        origin[slot] = at;
        yaw[slot] = yawDeg;
        Vector3 forward = EwGeo.Forward(yawDeg);
        Vector3 centre = at + forward * EwGeo.BoxForward(shape[slot], sizeA[slot], sizeB[slot]);
        // The projector looks straight down, with the top of its picture toward the shape's forward.
        projectors[slot].SetPositionAndRotation(centre + new Vector3(0f, height, 0f), Quaternion.LookRotation(Vector3.down, forward));
    }

    /// <summary>Sets how far a telegraph has filled, 0 to 1. For a telegraph its caller fills, such as a held shot.</summary>
    public void _SetFill(int slot, float amount)
    {
        if (!Live(slot)) return;
        amount = Mathf.Clamp01(amount);
        if (amount == fill[slot]) return;
        fill[slot] = amount;
        stale[slot] = true;
    }

    /// <summary>
    /// Hands the fill to the clock. The telegraph fills over castSeconds from now, flashes as it
    /// lands, stays for staySeconds more, and clears. The caster works out what was hit on the
    /// same clock: this draws, it does not decide.
    /// </summary>
    public void _Timed(int slot, float seconds, float staySeconds)
    {
        if (!Live(slot)) return;
        phase[slot] = 2;
        startTime[slot] = Time.time;
        castSeconds[slot] = seconds;
        stayUntil[slot] = Time.time + seconds + staySeconds;
        landed[slot] = false;
    }

    /// <summary>The telegraph lands now: it shows full, flashes, and clears. For a telegraph its caller fills.</summary>
    public void _Land(int slot)
    {
        if (!Live(slot)) return;
        fill[slot] = 1f;
        flash[slot] = 1f;
        phase[slot] = 3;
        stale[slot] = true;
    }

    /// <summary>
    /// The telegraph lands without a flash: it shows full and clears. For the weapon attack,
    /// which fires several times a second. Nothing that often may flash, in any mode.
    /// </summary>
    public void _LandQuiet(int slot)
    {
        if (!Live(slot)) return;
        fill[slot] = 1f;
        phase[slot] = 3;
        stale[slot] = true;
    }

    /// <summary>Flashes a telegraph that stays, as each pulse of a lasting area lands.</summary>
    public void _Pulse(int slot)
    {
        if (!Live(slot)) return;
        flash[slot] = 1f;
        stale[slot] = true;
    }

    /// <summary>Clears a telegraph without a flash: a cast that was cancelled or broken.</summary>
    public void _Clear(int slot)
    {
        if (!Live(slot)) return;
        phase[slot] = 3;
    }

    /// <summary>True while the telegraph is shown and has not begun to clear.</summary>
    public bool _IsUp(int slot)
    {
        if (!ready || slot < 0 || slot >= count) return false;
        return phase[slot] == 1 || phase[slot] == 2;
    }

    /// <summary>True when the point is inside a telegraph of that source that has not landed yet. pad widens every shape by that many metres.</summary>
    public bool _InsideAny(int sourceKind, Vector3 point, float pad)
    {
        if (!ready) return false;
        for (int i = 0; i < count; i++)
        {
            if (phase[i] != 1 && phase[i] != 2) continue;
            if (source[i] != sourceKind || landed[i]) continue;
            if (EwGeo.Contains(shape[i], point, origin[i], yaw[i], sizeA[i], sizeB[i], pad)) return true;
        }
        return false;
    }

    /// <summary>How many telegraphs are shown.</summary>
    public int _InUse()
    {
        int n = 0;
        for (int i = 0; i < count; i++)
        {
            if (phase[i] != 0) n++;
        }
        return n;
    }

    private bool Live(int slot)
    {
        return ready && slot >= 0 && slot < count && phase[slot] != 0 && phase[slot] != 3;
    }

    /// <summary>Once a frame, from the combat manager: fills, flashes, clears and frees.</summary>
    public void _Tick()
    {
        if (!ready) return;
        float now = Time.time;
        float dt = Time.deltaTime;
        for (int i = 0; i < count; i++)
        {
            int ph = phase[i];
            if (ph == 0) continue;

            if (ph == 2)
            {
                if (!landed[i])
                {
                    float amount = EwGeo.Fill(now, startTime[i], castSeconds[i]);
                    if (amount != fill[i])
                    {
                        fill[i] = amount;
                        stale[i] = true;
                    }
                    if (amount >= 1f)
                    {
                        landed[i] = true;
                        flash[i] = 1f;
                    }
                }
                else if (now >= stayUntil[i])
                {
                    phase[i] = 3;
                }
            }

            if (flash[i] > 0f)
            {
                flash[i] -= dt / EwTuning.TELEGRAPH_FLASH;
                if (flash[i] < 0f) flash[i] = 0f;
                stale[i] = true;
            }

            if (phase[i] == 3)
            {
                strength[i] -= dt / EwTuning.TELEGRAPH_CLEAR;
                stale[i] = true;
                if (strength[i] <= 0f)
                {
                    phase[i] = 0;
                    stale[i] = false;
                    objects[i].SetActive(false);
                    continue;
                }
            }

            if (stale[i])
            {
                materials[i].SetVector("_EwState", new Vector4(fill[i], photosensitive ? 0f : flash[i], strength[i], 0f));
                stale[i] = false;
            }
        }
    }
}
