using UdonSharp;
using UnityEngine;

/// <summary>
/// One button of the tablet. Udon events carry no values, so each button has this small script
/// to say which button it is: a kind and a number. A UI Button calls Click; a post in the world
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

    public override void Interact()
    {
        Click();
    }
}
