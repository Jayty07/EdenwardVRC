// Edenward - a throwaway test for EwSaveStore, and a small example of how game code uses it.
//
// Interact to give character slot 0 some experience. The first interaction creates
// the character as a level 1 Rootborn Gunslinger. Leave play mode and enter it again
// to see the progress come back.

using UdonSharp;
using UnityEngine;
using VRC.SDKBase;

[UdonBehaviourSyncMode(BehaviourSyncMode.None)]
public class EwSaveDevPoke : UdonSharpBehaviour
{
    public EwSaveStore store;
    public UnityEngine.UI.Text output;
    public int xpPerPoke = 250;
    [Tooltip("The Release 1 level cap.")]
    public int levelCap = 10;

    // Add this object to the store's Listeners list to receive this.
    public void _OnSaveReady()
    {
        _Show("Save loaded.");
    }

    public override void Interact()
    {
        if (store == null)
        {
            _Show("No save store is assigned.");
            return;
        }
        if (!store.IsReady())
        {
            _Show("The save is not ready yet.");
            return;
        }

        byte[] c = store.Character(0);
        if (!EwSave.CharInUse(c))
        {
            EwSave.SetCharInUse(c, true);
            EwSave.SetOrigin(c, EwSave.ORIGIN_ROOTBORN);
            EwSave.SetFaction(c, EwSave.FACTION_OUTLAWS);
            EwSave.SetActiveClass(c, EwSave.CLASS_GUNSLINGER);
            EwSave.SetClassLevel(c, EwSave.CLASS_GUNSLINGER, 1);
        }

        int cls = EwSave.ActiveClass(c);
        int level = EwSave.ClassLevel(c, cls);
        int xp = EwSave.ClassXp(c, cls);
        int gained = EwXp.AddXp(ref level, ref xp, xpPerPoke, levelCap);
        EwSave.SetClassLevel(c, cls, level);
        EwSave.SetClassXp(c, cls, xp);

        // record 1 is character slot 0
        if (gained > 0)
        {
            store.MarkUrgent(1);    // a level up is written within a couple of seconds
            _Show("Level up. Writing soon.");
        }
        else
        {
            store.MarkDirty(1);     // routine progress waits for the 30-second write
            _Show("Experience added. It is written within 30 seconds.");
        }
    }

    private void _Show(string note)
    {
        string s = note;
        if (store != null && store.IsReady())
        {
            byte[] c = store.Character(0);
            if (EwSave.CharInUse(c))
            {
                int cls = EwSave.ActiveClass(c);
                s = s + "\nSlot 0: class " + cls + ", level " + EwSave.ClassLevel(c, cls)
                    + ", experience " + EwSave.ClassXp(c, cls) + " of " + EwXp.XpForLevel(EwSave.ClassLevel(c, cls));
            }
            else
            {
                s = s + "\nSlot 0 is empty.";
            }
            s = s + "\nWrites to this record so far: " + EwSave.Counter(c);
        }
        Debug.Log("[EwSaveDevPoke] " + s);
        if (output != null)
        {
            output.text = s;
        }
    }
}
