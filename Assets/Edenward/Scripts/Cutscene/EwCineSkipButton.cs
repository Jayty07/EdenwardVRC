using UdonSharp;
using UnityEngine;

/// <summary>
/// The Skip button in the black room. Interacting with it skips the cinematic, exactly as
/// two presses of jump do. It is built by Edenward > Build opening cinematic prototype as
/// Room/SkipButton, beside the place where the player stands, and it needs the collider it
/// is built with.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwCineSkipButton : UdonSharpBehaviour
{
    [Tooltip("The cinematic player this button skips.")]
    public EwCinePlayer player;

    private void Start()
    {
        InteractionText = "Skip the cinematic";
    }

    public override void Interact()
    {
        if (player != null) player._Skip();
    }
}
