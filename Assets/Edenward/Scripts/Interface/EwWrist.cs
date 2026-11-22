using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

/// <summary>
/// VR: the off-hand display on the forearm (design document, section 19; the design canvas's
/// "VR off-hand display" artboard). Scaled to the avatar. A side shows when it turns to the face
/// and everything hides while the off-hand's grip is held, since the grip opens that arm's wheel.
///
///   inner wrist   the party, without you, and in a raid the grid of twenty cells
///   outer wrist   the two quick slots, touched with the other hand
///   palm up       the quest tracker
///
/// Quick slots and the quest tracker wait for supplies and quests, and say so. The party and raid
/// are on the wrist in the body-and-hands layout; the head display carries them instead.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwWrist : UdonSharpBehaviour
{
    public EwCombat combat;
    public EwHud ui;
    [Tooltip("Who the party frames show: until parties sync, friendly dummies stand in.")]
    public EwDummy[] partyMembers;
    [Tooltip("The rest of the raid, after your own group.")]
    public EwDummy[] raidMembers;
    [Tooltip("Faction crests: Outlaws, then Ashcloak.")]
    public Sprite[] crests;
    [Header("The three panels, each a canvas turning about its middle")]
    public Transform inner;
    public Transform outer;
    public Transform palm;
    [Tooltip("The size of a panel for an avatar whose eyes are 1.6 m up. It scales with the avatar.")]
    public float baseScale = 0.0004f;
    [Header("Inner wrist: four party frames and the raid grid")]
    public GameObject[] frames;
    public Image[] frameCrests;
    public Text[] frameNames;
    public Image[] frameHealth;
    public Image[] frameShield;
    public EwHealthTicks[] frameTicks;
    public GameObject raidRoot;
    [Tooltip("Twenty cells: your own group of five on the top row, then the rest of the raid.")]
    public Image[] cells;
    public Image[] cellEdges;
    public Text[] cellNumbers;

    private VRCPlayerApi me;
    private bool inVR;
    private float refreshAt;
    private Color green;
    private Color gold;
    private Color red;
    private Color mute;
    private Color cream;
    private Color ink;

    private void Start()
    {
        me = Networking.LocalPlayer;
        inVR = Utilities.IsValid(me) && me.IsUserInVR();
        green = new Color(0.455f, 0.878f, 0.541f, 1f);
        gold = new Color(1f, 0.769f, 0.18f, 1f);
        red = new Color(0.94f, 0.38f, 0.3f, 1f);
        mute = new Color(0.725f, 0.69f, 0.635f, 1f);
        cream = new Color(0.957f, 0.925f, 0.863f, 1f);
        ink = new Color(0.122f, 0.106f, 0.133f, 1f);
        Show(inner, false);
        Show(outer, false);
        Show(palm, false);
    }

    private void Show(Transform panel, bool on)
    {
        if (panel != null && panel.gameObject.activeSelf != on) panel.gameObject.SetActive(on);
    }

    public override void PostLateUpdate()
    {
        if (!inVR || !Utilities.IsValid(me) || combat == null) return;
        // the grip opens the off arm's wheel, so the wrist gets out of the way
        if (combat._Gripping(1))
        {
            Show(inner, false);
            Show(outer, false);
            Show(palm, false);
            return;
        }
        bool leftOff = combat._MainArmIsRight();
        Vector3 hand = me.GetBonePosition(leftOff ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Vector3 elbow = me.GetBonePosition(leftOff ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        Vector3 index = me.GetBonePosition(leftOff ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
        Vector3 little = me.GetBonePosition(leftOff ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
        if (hand == Vector3.zero || elbow == Vector3.zero || index == Vector3.zero || little == Vector3.zero)
        {
            // an avatar without these bones gets no wrist display; the head display still carries the party
            Show(inner, false);
            Show(outer, false);
            Show(palm, false);
            return;
        }
        VRCPlayerApi.TrackingData head = me.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
        Vector3 along = (hand - elbow).normalized;
        // the palm's side: across the knuckles, then square to the forearm. The left hand's cross points out of the palm.
        Vector3 normal = Vector3.Cross(index - hand, little - hand);
        if (!leftOff) normal = -normal;
        normal = normal - along * Vector3.Dot(normal, along);
        if (normal.sqrMagnitude < 0.000001f) return;
        normal = normal.normalized;
        Vector3 middle = Vector3.Lerp(elbow, hand, 0.6f);
        Vector3 toHead = (head.position - middle).normalized;
        Vector3 viewRight = head.rotation * Vector3.right;

        float eyes = me.GetAvatarEyeHeightAsMeters();
        float grow = Mathf.Clamp(eyes / 1.6f, 0.3f, 3f);
        float radius = 0.045f * grow;
        float scale = baseScale * grow;

        bool palmUp = Vector3.Dot(normal, Vector3.up) > 0.8f;
        bool innerFaces = !palmUp && Vector3.Dot(normal, toHead) > 0.45f;
        bool outerFaces = Vector3.Dot(-normal, toHead) > 0.45f;
        bool partyHere = combat._VRLayout() == 0;

        Show(inner, innerFaces && partyHere);
        Show(outer, outerFaces);
        Show(palm, palmUp);
        if (innerFaces && partyHere) Place(inner, middle + normal * radius, normal, along, viewRight, scale);
        if (outerFaces) Place(outer, middle - normal * radius, -normal, along, viewRight, scale);
        if (palmUp) Place(palm, Vector3.Lerp(middle, hand, 0.6f) + normal * radius, normal, along, viewRight, scale);

        if (Time.time >= refreshAt && inner != null && inner.gameObject.activeSelf)
        {
            refreshAt = Time.time + 0.1f;
            ShowParty();
        }
    }

    /// <summary>Lays a panel on the forearm, facing out from it, its words running along the arm and reading left to right.</summary>
    private void Place(Transform panel, Vector3 at, Vector3 outward, Vector3 along, Vector3 viewRight, float scale)
    {
        if (panel == null) return;
        Vector3 forward = -outward;          // a canvas reads correctly when its forward axis points away from the viewer
        Vector3 right = Vector3.Dot(along, viewRight) >= 0f ? along : -along;
        right = (right - forward * Vector3.Dot(right, forward)).normalized;
        Vector3 up = Vector3.Cross(forward, right);
        panel.SetPositionAndRotation(at, Quaternion.LookRotation(forward, up));
        panel.localScale = new Vector3(scale, scale, scale);
    }

    private void ShowParty()
    {
        if (frames != null)
        {
            for (int i = 0; i < frames.Length; i++)
            {
                EwDummy m = partyMembers != null && i < partyMembers.Length ? partyMembers[i] : null;
                bool has = m != null;
                if (frames[i] != null && frames[i].activeSelf != has) frames[i].SetActive(has);
                if (!has) continue;
                float share = m.maxHealth > 0f ? Mathf.Clamp01(m.health / m.maxHealth) : 1f;
                if (frameNames != null && i < frameNames.Length && frameNames[i] != null) frameNames[i].text = m.title.ToUpper();
                if (frameCrests != null && i < frameCrests.Length && frameCrests[i] != null && crests != null && crests.Length >= 2) frameCrests[i].sprite = crests[m.faction == 1 ? 1 : 0];
                if (frameHealth != null && i < frameHealth.Length && frameHealth[i] != null)
                {
                    frameHealth[i].fillAmount = share;
                    frameHealth[i].color = share > 0f ? new Color(0.91f, 0.224f, 0.184f, 1f) : mute;          // red, as on the display
                }
                if (frameShield != null && i < frameShield.Length && frameShield[i] != null) frameShield[i].fillAmount = 0f;
                if (frameTicks != null && i < frameTicks.Length && frameTicks[i] != null) frameTicks[i]._Show(m.maxHealth);
            }
        }
        bool raid = ui != null && ui._RaidNear();
        if (raidRoot != null && raidRoot.activeSelf != raid) raidRoot.SetActive(raid);
        if (!raid || cells == null) return;
        for (int c = 0; c < cells.Length; c++)
        {
            if (cells[c] == null) continue;
            float share = -1f;
            if (c == 0) share = combat.maxHealth > 0f ? Mathf.Clamp01(combat._Health() / combat.maxHealth) : 1f;
            else if (c < 5)
            {
                EwDummy m = partyMembers != null && c - 1 < partyMembers.Length ? partyMembers[c - 1] : null;
                if (m != null) share = m.maxHealth > 0f ? Mathf.Clamp01(m.health / m.maxHealth) : 1f;
            }
            else
            {
                EwDummy m = raidMembers != null && c - 5 < raidMembers.Length ? raidMembers[c - 5] : null;
                if (m != null) share = m.maxHealth > 0f ? Mathf.Clamp01(m.health / m.maxHealth) : 1f;
            }
            Text number = cellNumbers != null && c < cellNumbers.Length ? cellNumbers[c] : null;
            if (share < 0f)
            {
                cells[c].fillAmount = 0f;
                if (number != null) number.text = "";
                continue;
            }
            cells[c].fillAmount = share > 0f ? share : 1f;
            Color colour = share <= 0f ? mute : (share > 0.7f ? green : (share > 0.35f ? gold : red));
            cells[c].color = colour;
            if (number != null)
            {
                number.text = share <= 0f ? "DOWN" : Mathf.CeilToInt(share * 100f).ToString();
                number.color = share >= 0.35f ? ink : cream;
            }
        }
    }
}
