using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// A doorway between two places in the world, such as the gate at the end of the Warden yard
/// and the Granary, the Harvester's arena. Walking into it, or using it, carries this client's
/// own player to the destination and turns them the way it faces.
///
/// A doorway can be sealed until enemies are dead: it names packs of one or more enemy
/// managers, and opens once every one of them is cleared. That is how a raid has an order.
/// Sealed, it shows its sealed colour and says what it waits for. A test key opens every door
/// that names it, so the proving ground can be walked through alone.
///
/// Each player is carried by their own client, so nothing here is synced: a door is open for
/// everyone at once because every client sees the same enemies dead.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTeleporter : UdonSharpBehaviour
{
    [Tooltip("Where the player arrives, and the way they face. Keep it clear of the doorway that leads back, or they are carried straight back.")]
    public Transform destination;
    [Tooltip("The words shown when a player points at the doorway.")]
    public string words = "Enter";

    [Header("Sealed until enemies are dead")]
    [Tooltip("The managers whose packs it waits for, one for each entry of lockPacks. Empty for a door that is always open.")]
    public EwEnemies[] lockNets;
    [Tooltip("The packs it waits for: lockPacks[k] is a pack of lockNets[k].")]
    public int[] lockPacks;
    [Tooltip("The words shown while it is sealed.")]
    public string lockedWords = "Sealed";
    [Tooltip("The lit panel, and the two materials it wears.")]
    public MeshRenderer panel;
    public Material openMaterial;
    public Material lockedMaterial;

    [Header("The test key")]
    [Tooltip("A door with a key is open whenever the key is on.")]
    public EwTeleporter key;
    [Tooltip("This object is the key itself: using it turns every door that names it open, or sealed again. It carries nobody.")]
    public bool isKey = false;
    [HideInInspector] public bool keyOn;

    private bool open = true;
    private bool looked;
    private float nextLook;

    private void Start()
    {
        InteractionText = isKey ? "Test key: open every sealed door" : words;
    }

    private void Update()
    {
        if (isKey || lockNets == null || lockNets.Length == 0) return;
        if (Time.time < nextLook) return;
        nextLook = Time.time + 0.5f;
        bool now = Open();
        if (looked && now == open) return;
        looked = true;
        open = now;
        InteractionText = open ? words : lockedWords;
        if (panel != null)
        {
            if (open && openMaterial != null) panel.sharedMaterial = openMaterial;
            if (!open && lockedMaterial != null) panel.sharedMaterial = lockedMaterial;
        }
    }

    /// <summary>Whether the door lets a player through now.</summary>
    private bool Open()
    {
        if (key != null && key.keyOn) return true;
        if (lockNets == null || lockPacks == null) return true;
        for (int k = 0; k < lockNets.Length && k < lockPacks.Length; k++)
        {
            if (lockNets[k] != null && !lockNets[k]._PackCleared(lockPacks[k])) return false;
        }
        return true;
    }

    public override void Interact()
    {
        if (isKey)
        {
            keyOn = !keyOn;
            InteractionText = keyOn ? "Test key: seal the doors again" : "Test key: open every sealed door";
            return;
        }
        Carry(Networking.LocalPlayer);
    }

    public override void OnPlayerTriggerEnter(VRCPlayerApi player)
    {
        if (isKey || !Utilities.IsValid(player) || !player.isLocal) return;
        Carry(player);
    }

    private void Carry(VRCPlayerApi player)
    {
        if (destination == null || !Utilities.IsValid(player) || !Open()) return;
        player.TeleportTo(destination.position, destination.rotation);
    }
}
