using UdonSharp;
using UnityEngine;

/// <summary>
/// One button of the title area's boards (code drop 46). Udon events carry no values, so each button
/// has this small script to say which it is. It is used with the hand in VR or the mouse on desktop,
/// like any other post in the world.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwTitleButton : UdonSharpBehaviour
{
    public EwTitle title;
    [Tooltip("What it sends: one of EwTitle's Press constants.")]
    public int value;
    [Tooltip("The words shown when it is pointed at.")]
    public string useText = "";

    private void Start()
    {
        if (useText.Length > 0) InteractionText = useText;
    }

    public override void Interact()
    {
        if (title != null) title._Press(value);
    }
}
