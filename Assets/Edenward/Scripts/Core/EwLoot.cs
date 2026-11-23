// Edenward - what falls when an enemy dies (design document, section 12, Loot).
//
// Loot is personal: the master sends one number with a death, and each player who earned the kill
// rolls their own drops from it, the enemy's place in the list and their own player id. The order
// of a roll is Gearbox's, from its account of Borderlands 2: does anything drop, which slot, which
// rarity, which kind, which manufacturer. Rarity is a raffle by weights, and each manufacturer that
// drops has the same chance. Every roll stands alone: nothing is ever "due".

using UnityEngine;

public static class EwLoot
{
    // raffle weights for the slot of a drop: a weapon, a Core, Plating, a shield, a Module
    public const int WEIGHT_WEAPON = 30;
    public const int WEIGHT_CORE = 20;
    public const int WEIGHT_PLATING = 20;
    public const int WEIGHT_SHIELD = 12;
    public const int WEIGHT_MODULE = 18;

    /// <summary>The loot table's row for an enemy: its rank, or the raid row for a boss built for ten players or more.</summary>
    public static int Rank(int enemyRank, int party)
    {
        if (enemyRank >= EwEnemyTable.RANK_BOSS) return party >= 10 ? EwItemTable.LOOT_RAID : EwItemTable.LOOT_BOSS;
        if (enemyRank < 0) return EwItemTable.LOOT_MINION;
        return enemyRank;
    }

    /// <summary>Where one player's rolls for one death start.</summary>
    public static ulong Seed(int lootSeed, int enemy, int playerId, int draw)
    {
        ulong s = 0xD1B54A32D192ED03UL ^ (ulong)(lootSeed & 0x7FFFFFFF) ^ (((ulong)(enemy & 0xFFF)) << 32) ^ (((ulong)(playerId & 0xFFF)) << 44) ^ (((ulong)(draw & 0xFF)) << 56);
        return EwItem.Step(EwItem.Step(EwItem.Step(s)));
    }

    /// <summary>
    /// One roll. Returns the item as its id, level, rarity and roll; the id is 0 when nothing
    /// dropped. draw counts a kill's rolls from 0. A weapon is for the class in play six times in
    /// ten, and a Module is never Common, because a Common Module would be empty. setMaker is -1,
    /// or the manufacturer of a raid's own set: the kill's first roll is then an Epic item from it.
    /// </summary>
    public static int[] Roll(int lootSeed, int enemy, int playerId, int draw, int lootRank, int level, int playerClass, int setMaker)
    {
        int[] res = new int[] { 0, level, 0, 0 };
        if (lootRank < 0 || lootRank >= EwItemTable.RANKS) return res;
        ulong s = Seed(lootSeed, enemy, playerId, draw);
        if (EwItem.Take(s, 100) >= EwItemTable.DropChance()[lootRank]) return res;

        s = EwItem.Step(s);
        int w = EwItem.Take(s, WEIGHT_WEAPON + WEIGHT_CORE + WEIGHT_PLATING + WEIGHT_SHIELD + WEIGHT_MODULE);
        int tray = EwItem.TRAY_MODULE;
        if (w < WEIGHT_WEAPON) tray = EwItem.TRAY_WEAPON;
        else if (w < WEIGHT_WEAPON + WEIGHT_CORE) tray = EwItem.TRAY_CORE;
        else if (w < WEIGHT_WEAPON + WEIGHT_CORE + WEIGHT_PLATING) tray = EwItem.TRAY_PLATING;
        else if (w < WEIGHT_WEAPON + WEIGHT_CORE + WEIGHT_PLATING + WEIGHT_SHIELD) tray = EwItem.TRAY_SHIELD;

        s = EwItem.Step(s);
        int[] weights = EwItemTable.RarityWeight();
        int total = 0;
        for (int r = 0; r < EwItem.RARITIES; r++) total += weights[lootRank * EwItem.RARITIES + r];
        int ticket = EwItem.Take(s, total);
        int rarity = EwItem.EPIC;
        for (int r = 0; r < EwItem.RARITIES; r++)
        {
            ticket -= weights[lootRank * EwItem.RARITIES + r];
            if (ticket < 0)
            {
                rarity = r;
                break;
            }
        }
        if (tray == EwItem.TRAY_MODULE && rarity == EwItem.COMMON) rarity = EwItem.FINE;

        s = EwItem.Step(s);
        int pick = EwItem.Take(s, 1000);
        s = EwItem.Step(s);
        int kind = EwItemTable.KIND_MODULE;
        if (tray == EwItem.TRAY_WEAPON)
        {
            kind = Mathf.Clamp(playerClass, 0, EwItemTable.WEAPON_KINDS - 1);
            if (pick >= Mathf.RoundToInt(EwTuning.LOOT_OWN_CLASS * 1000f)) kind = EwItem.Take(s, EwItemTable.WEAPON_KINDS);
        }
        else if (tray == EwItem.TRAY_CORE) kind = EwItemTable.KIND_CORE;
        else if (tray == EwItem.TRAY_PLATING) kind = EwItemTable.KIND_PLATING;
        else if (tray == EwItem.TRAY_SHIELD) kind = pick < Mathf.RoundToInt(EwTuning.LOOT_ENERGY * 1000f) ? EwItemTable.KIND_ENERGY : EwItemTable.KIND_SEGMENTED;

        s = EwItem.Step(s);
        bool[] drops = EwItemTable.MakerDrops();
        int makers = 0;
        for (int m = 0; m < EwItemTable.MAKERS; m++)
        {
            if (drops[m]) makers++;
        }
        int nth = EwItem.Take(s, makers);
        int maker = 0;
        for (int m = 0; m < EwItemTable.MAKERS; m++)
        {
            if (!drops[m]) continue;
            if (nth == 0)
            {
                maker = m;
                break;
            }
            nth--;
        }

        if (setMaker >= 0 && setMaker < EwItemTable.MAKERS && draw == 0)
        {
            maker = setMaker;
            rarity = EwItem.EPIC;
        }

        s = EwItem.Step(s);
        res[0] = EwItem.Id(kind, maker);
        res[2] = rarity;
        res[3] = EwItem.Take(s, 65536);
        return res;
    }

    /// <summary>The Shards one player gets for a kill: the rank's Shards for each level, from four fifths to six fifths of it.</summary>
    public static int Shards(int lootSeed, int enemy, int playerId, int lootRank, int level)
    {
        if (lootRank < 0 || lootRank >= EwItemTable.RANKS) return 0;
        ulong s = EwItem.Step(Seed(lootSeed, enemy, playerId, 255));
        int amount = EwItemTable.ShardBase()[lootRank] * level * (80 + EwItem.Take(s, 41)) / 100;
        return amount < 1 ? 1 : amount;
    }
}
