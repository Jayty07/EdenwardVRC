using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Persistence;
using VRC.SDKBase;

/// <summary>
/// The main arm setting, as a switch in the proving ground (design document, sections 10 and 19).
///
/// The main arm is the right arm by default. Using this switch moves it to the other arm and
/// back. The choice is saved with VRChat's player data, so a player who picked the left arm
/// has it again on their next visit. The setting moves to the Settings page of the menu
/// tablet when that page exists; this post stands in for it.
///
/// It is built by Edenward > Build proving ground as MainArmSwitch, and it needs the collider
/// it is built with. It is local: each player sets their own main arm.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwMainArmSwitch : UdonSharpBehaviour
{
    [Tooltip("The combat manager whose main arm this switch sets.")]
    public EwCombat combat;
    [Tooltip("The words above the switch. They name the arm that is the main arm now.")]
    public Text label;
    [Tooltip("The canvas that holds the words. It turns to face the player.")]
    public Transform plate;

    private const string SavedKey = "ew_main_arm_right";

    private void Start()
    {
        InteractionText = "Switch the main arm";
        Show();
    }

    public override void Interact()
    {
        if (combat == null) return;
        bool right = !combat._MainArmIsRight();
        combat._SetMainArm(right);
        PlayerData.SetBool(SavedKey, right);
        Show();
    }

    /// <summary>VRChat has loaded this player's saved data: take the arm they chose on an earlier visit.</summary>
    public override void OnPlayerRestored(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        if (combat == null) return;
        bool right;
        if (PlayerData.TryGetBool(player, SavedKey, out right)) combat._SetMainArm(right);
        Show();
    }

    /// <summary>The tablet changed the main arm: say so here too.</summary>
    public void _Refresh()
    {
        Show();
    }

    private void Show()
    {
        if (label == null) return;
        bool right = combat == null || combat._MainArmIsRight();
        label.text = "MAIN ARM: " + (right ? "RIGHT" : "LEFT") + "\nUse this to switch";
    }

    /// <summary>Turns the words about the upright axis so the local player reads them from any side.</summary>
    private void Update()
    {
        if (plate == null) return;
        VRCPlayerApi player = Networking.LocalPlayer;
        if (!Utilities.IsValid(player)) return;
        Vector3 away = plate.position - player.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position;
        away.y = 0f;
        // a canvas reads correctly when its forward axis points away from the viewer
        if (away.sqrMagnitude > 0.01f) plate.rotation = Quaternion.LookRotation(away, Vector3.up);
    }
}
