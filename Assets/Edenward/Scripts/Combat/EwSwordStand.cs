using UdonSharp;
using UnityEngine;

/// <summary>
/// The chain-greatsword's stand in the proving ground: class by weapon (design document,
/// section 9). Taking the sword makes the player a Vanguard, and putting it back makes them a
/// Gunslinger again. The sword on the stand shows only while it is not in the player's hands.
/// </summary>
[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwSwordStand : UdonSharpBehaviour
{
    public EwCombat combat;
    [Tooltip("The sword that rests on the stand.")]
    public GameObject standSword;

    private int shownClass = -1;

    private void Start()
    {
        Refresh();
    }

    private void Update()
    {
        if (combat != null && combat.playerClass != shownClass) Refresh();
    }

    private void Refresh()
    {
        shownClass = combat != null ? combat.playerClass : 0;
        bool here = shownClass != 1;
        if (standSword != null && standSword.activeSelf != here) standSword.SetActive(here);
        InteractionText = here ? "Take the chain-greatsword: play the Vanguard" : "Put the sword back: play the Gunslinger";
    }

    public override void Interact()
    {
        if (combat == null) return;
        combat._SetClass(combat.playerClass == 1 ? 0 : 1);
        Refresh();
    }
}
