using UdonSharp;
using UnityEngine;

/// <summary>
/// One button of the tablet. Udon events carry no values, so each button has this small script
/// to say which button it is: a kind and a number. A UI Button calls Click, and an Event Trigger
/// calls Enter and Leave as the pointer comes and goes, for the hover card, and DragStart and
/// DragEnd for drag and drop. A post in the world
/// can carry the same script and is used with the hand or the mouse.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwUiButton : UdonSharpBehaviour
{
    public EwTablet tablet;
    [Tooltip("What sort of button this is. The numbers are EwTablet's Kind constants.")]
    public int kind;
    [Tooltip("Which one of its sort: the page, the row, the place or the setting.")]
    public int value;
    [Tooltip("For a post in the world: the words shown when it is pointed at.")]
    public string useText = "";

    private void Start()
    {
        if (useText.Length > 0) InteractionText = useText;
    }

    public void Click()
    {
        if (tablet != null) tablet._Clicked(kind, value);
    }

    /// <summary>The pointer came onto this button. VRChat can send this twice, so the tablet treats a repeat as nothing new.</summary>
    public void Enter()
    {
        if (tablet != null) tablet._Hover(kind, value, true);
    }

    /// <summary>The pointer left this button.</summary>
    public void Leave()
    {
        if (tablet != null) tablet._Hover(kind, value, false);
    }

    /// <summary>The pointer was pressed on this button and moved: a drag has begun.</summary>
    public void DragStart()
    {
        if (tablet != null) tablet._DragStart(kind, value);
    }

    /// <summary>The drag that began on this button was let go, wherever the pointer is now.</summary>
    public void DragEnd()
    {
        if (tablet != null) tablet._DragEnd();
    }

    public override void Interact()
    {
        Click();
    }
}
