// Edenward - the sizes of hits (design document, sections 10 and 12).
//
// Every number here is a starting value for the training dummy. The rules:
//   - A hit is weapon damage times the ability's multiplier, raised by 1% for each point of Power.
//   - Abilities give their multiplier in shots. One shot is one Quick Draw hit, a multiplier of 1.
//   - Armor removes Armor / (Armor + 50 + 5 x the attacker's level) of a hit.
//   - 1% of a secondary stat costs a quarter of the character's level in points, and never less than 1 point.
//   - Tempo shortens a cooldown by dividing it: 25% Tempo makes a 10 s cooldown 8 s.
//   - Flow raises what a hit adds to the class resource by its percentage.

using UnityEngine;

public static class EwCombatMath
{
    // The size of a hit or a heal before the target's defences.
    public static float HitSize(float weaponDamage, float power, float shots)
    {
        return weaponDamage * shots * (1f + power * 0.01f);
    }

    // The share of a hit that Armor removes, 0 to 1.
    public static float ArmorShare(float armor, int attackerLevel)
    {
        if (armor <= 0f) return 0f;
        return armor / (armor + 50f + 5f * attackerLevel);
    }

    // What is left of a hit after Armor.
    public static float AfterArmor(float damage, float armor, int attackerLevel)
    {
        return damage * (1f - ArmorShare(armor, attackerLevel));
    }

    // Points of a secondary stat as a percentage, at a character level.
    public static float SecondaryPercent(float points, int level)
    {
        float pointsPerPercent = level * 0.25f;
        if (pointsPerPercent < 1f) pointsPerPercent = 1f;
        return points / pointsPerPercent;
    }

    // A cooldown after Tempo.
    public static float Cooldown(float seconds, float tempoPercent)
    {
        if (tempoPercent <= 0f) return seconds;
        return seconds / (1f + tempoPercent * 0.01f);
    }

    // A resource gain after Flow.
    public static float ResourceGain(float amount, float flowPercent)
    {
        if (flowPercent <= 0f) return amount;
        return amount * (1f + flowPercent * 0.01f);
    }

    // The value between a tap and a full hold. held runs from 0 to 1.
    // With a curve of 1 the value rises in a straight line, and then the shortest hold always
    // gives the most for the time spent. A curve of 2 rises slowly at first and fastest at the
    // end, which makes a full hold the best use of a held shot.
    public static float Held(float tap, float full, float held)
    {
        held = Mathf.Clamp01(held);
        return tap + (full - tap) * Mathf.Pow(held, EwTuning.HOLD_CURVE);
    }

    // Weapon damage and Armor from an item: 10 plus 2 for each item level, times the rarity's multiplier.
    // Rarity: 0 Common, 1 Fine, 2 Rare, 3 Epic.
    public static float FixedValue(int itemLevel, int rarity)
    {
        float multiplier = 1f;
        if (rarity == 2) multiplier = 1.1f;
        if (rarity == 3) multiplier = 1.375f;
        return (10f + 2f * itemLevel) * multiplier;
    }
}
