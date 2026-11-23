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
    [Tooltip("More managers the same post resets: a raid has one for each wing.")]
    public EwEnemies[] more;
    public string words = "Reset the Warden yard";

    private void Start()
    {
        InteractionText = words;
    }

    public override void Interact()
    {
        if (enemies != null) enemies._SendResetAll();
        if (more == null) return;
        for (int i = 0; i < more.Length; i++)
        {
            if (more[i] != null) more[i]._SendResetAll();
        }
    }
}
