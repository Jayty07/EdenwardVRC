using UdonSharp;
using UnityEngine;

/// <summary>
/// One thing on the tablet that can be pointed at. Udon events carry no values, so each has this
/// small script to say which it is: a kind and a number.
///
/// In VR its Event Trigger calls Enter and Leave as the laser comes and goes, and Down and Up as
/// the trigger is pulled and let go. On desktop the tablet works all of that out for itself and
/// these four do nothing. A post in the world can carry the same script and is used with the
/// hand or the mouse.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwUiButton : UdonSharpBehaviour
{
    public EwTablet tablet;
    [Tooltip("What sort of thing this is. The numbers are EwTablet's Kind constants.")]
    public int kind;
    [Tooltip("Which one of its sort: the page, the row, the place, the hand or the setting.")]
    public int value;
    [Tooltip("For a post in the world: the words shown when it is pointed at.")]
    public string useText = "";

    private void Start()
    {
        if (useText.Length > 0) InteractionText = useText;
    }

    public void Enter()
    {
        if (tablet != null) tablet._Hover(kind, value, true);
    }

    public void Leave()
    {
        if (tablet != null) tablet._Hover(kind, value, false);
    }

    public void Down()
    {
        if (tablet != null) tablet._Down(kind, value);
    }

    public void Up()
    {
        if (tablet != null) tablet._Up();
    }

    public override void Interact()
    {
        if (tablet != null) tablet._Clicked(kind, value);
    }
}
