using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// The Reset post at the gate of the Warden yard: using it asks the master to put every enemy
/// back at its post, whole. A test tool for the proving ground, not part of the game.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwYardReset : UdonSharpBehaviour
{
    public EwEnemies enemies;

    private void Start()
    {
        InteractionText = "Reset the Warden yard";
    }

    public override void Interact()
    {
        if (enemies != null) enemies._SendResetAll();
    }
}
