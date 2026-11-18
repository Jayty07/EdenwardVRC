// Edenward - the words for each ability: what it does, its part in the action set, and its shape.
//
// Written from the design canvas's ability list (design document, sections 9 and 10). A row's number is
// the ability's id in EwAbilityTable. These belong in Data/abilities.csv with the numbers; until the
// bake carries them, change them here and on the design canvas together.

public static class EwAbilityText
{
    /// <summary>One or two sentences on what the ability does.</summary>
    public static string[] Describe()
    {
        return new string[]
        {
            "",
            "The pistol's own shot. It fires from an arm that has nothing picked.",
            "Hold for up to 3 seconds, then let go. 2 to 16 shots to the first enemy on the line.",
            "A short dash that uses one dash charge.",
            "A wide blast. 12 shots to every enemy in the cone.",
            "Switches the weapon attack to healing shots, and back again.",
            "Interrupts the first enemy on the line and deals 6 shots.",
            "Switches on and drains Charge while it runs. Shots come faster.",
            "A circle placed up to 25 m away that strikes five times. 5 shots a pulse to every enemy inside.",
            "A circle placed up to 20 m away. It heals allies inside for 1.5 shots a second, for 8 seconds.",
            "A ring around you for 8 seconds. Enemies inside it are slowed by 40%.",
            "",
            "",
            "Three quick fans. 2 shots a fan to every enemy, and each fan builds Charge.",
            "A slow, heavy shot. 24 shots, and half as much again to an enemy below 30% health.",
            "Six pulses around the spot where it is fired. 5 shots a pulse to every enemy inside.",
            "Heals every ally in the cone for 6 shots.",
            "Heals the first ally on the line for 12 shots and clears a slow or a root.",
            "Heals every ally around you for 16 shots and revives one downed ally."
        };
    }

    /// <summary>Its part in the action set: builder, spender and so on.</summary>
    public static string[] Role()
    {
        return new string[]
        {
            "",
            "WEAPON ATTACK",
            "BUILDER",
            "MOBILITY",
            "SPENDER",
            "TOGGLE",
            "INTERRUPT",
            "SIGNATURE",
            "SPENDER",
            "PLACED AREA",
            "SLOW",
            "",
            "",
            "BUILDER",
            "FINISHER",
            "BIG STRIKE",
            "DIRECT HEAL",
            "DIRECT HEAL",
            "BIG HEAL"
        };
    }

    /// <summary>Its telegraph, in words.</summary>
    public static string[] Shape()
    {
        return new string[]
        {
            "",
            "LINE",
            "LINE, 30 M",
            "DASH",
            "CONE, 12 M",
            "NONE",
            "LINE, 25 M",
            "SELF",
            "CIRCLE, 7 M",
            "CIRCLE, 7 M",
            "RING, 5 TO 10 M",
            "",
            "",
            "CONE, 14 M",
            "LINE, 32 M",
            "CIRCLE, 12 M",
            "CONE, 12 M",
            "LINE, 30 M",
            "CIRCLE, 14 M"
        };
    }
}
