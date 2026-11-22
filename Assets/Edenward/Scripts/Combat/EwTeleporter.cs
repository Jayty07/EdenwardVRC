using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// A doorway between two places in the world, such as the gate at the end of the Warden yard
/// and the Granary, the Harvester's arena. Walking into it, or using it, carries this client's
/// own player to the destination and turns them the way it faces.
///
/// Each player is carried by their own client, so nothing here is synced. A fight notices by
/// itself that someone has gone: an enemy drops a target who is too far from its post.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTeleporter : UdonSharpBehaviour
{
    [Tooltip("Where the player arrives, and the way they face. Keep it clear of the doorway that leads back, or they are carried straight back.")]
    public Transform destination;
    [Tooltip("The words shown when a player points at the doorway.")]
    public string words = "Enter";

    private void Start()
    {
        InteractionText = words;
    }

    public override void Interact()
    {
        Carry(Networking.LocalPlayer);
    }

    public override void OnPlayerTriggerEnter(VRCPlayerApi player)
    {
        if (!Utilities.IsValid(player) || !player.isLocal) return;
        Carry(player);
    }

    private void Carry(VRCPlayerApi player)
    {
        if (destination == null || !Utilities.IsValid(player)) return;
        player.TeleportTo(destination.position, destination.rotation);
    }
}
