using UdonSharp;
using UnityEngine;

/// <summary>
/// A doorway of the starting battlefield (code drop 46): the one-way gate to the Landing at each side's
/// sixth stop, or the proving ground's test post that sends the character in play to its faction's side.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwStartGate : UdonSharpBehaviour
{
    public EwStartZone zone;
    [Tooltip("On: the proving ground's test post, which leads in. Off: the battlefield's gate, which leads out.")]
    public bool leadsIn = false;
    public string useText = "";

    private void Start()
    {
        if (useText.Length > 0) InteractionText = useText;
    }

    public override void Interact()
    {
        if (zone == null) return;
        if (leadsIn) zone._Visit();
        else zone._Gate();
    }
}
