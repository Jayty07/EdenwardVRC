using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

/// <summary>
/// Something in the world that quests use: a quest giver, the task board, or a pickup such as a supply
/// crate (design document, section 13). Using it tells the quests which place of EwQuestTable it is.
/// Pickups are per player: each player's own crate hides for them alone once they take it.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwQuestPost : UdonSharpBehaviour
{
    public EwQuests quests;
    [Tooltip("Its place in EwQuestTable.")]
    public int place;
    public string useText = "";

    private void Start()
    {
        if (useText.Length > 0) InteractionText = useText;
    }

    public override void Interact()
    {
        if (quests != null) quests._Interact(place);
    }
}
