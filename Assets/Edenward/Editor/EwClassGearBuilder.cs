using UnityEngine;

/// <summary>
/// The part of Edenward > Build proving ground that hands out the later classes' weapons, after the
/// design document's class table: the Mender's twin emitters, the Weaver's focus worn on the hands, the
/// Shade's twin claws, and the Tinkerer's rifle and bots. The models are Blender's, brought in by
/// EwWeaponBuilder. Each has its grip at the origin and its business end along +Z, so EwCombat can hold
/// it in the hand along the aim.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private static GameObject GearRoot(string name, Transform under)
    {
        GameObject root = new GameObject(name);
        root.transform.SetParent(under, false);
        root.layer = BodyLayer;
        root.SetActive(false);
        return root;
    }

    private static GameObject GearPart(PrimitiveType kind, string name, Transform under, Material m, Vector3 at, Vector3 size, Vector3 turn)
    {
        GameObject part = Body(kind, name, under, m);
        part.transform.localPosition = at;
        part.transform.localRotation = Quaternion.Euler(turn);
        part.transform.localScale = size;
        return part;
    }

    /// <summary>The rifle, with the sight ahead of its muzzle that EwCombat grows while the off hand is off it and shots stray.</summary>
    private static GameObject Rifle(string name, Transform under)
    {
        GameObject root = HeldWeapon("Rifle", name, under, false);
        Material sight = Unlit("Rifle_Sight", new Color(1f, 0.55f, 0.16f));
        GearPart(PrimitiveType.Cylinder, "Sight", root.transform, sight, new Vector3(0f, 0.05f, 0.68f), new Vector3(0.02f, 0.002f, 0.02f), new Vector3(90f, 0f, 0f));
        return root;
    }

    /// <summary>
    /// A Tinkerer's bot: a kettle of a body with a belt of light and one eye along +Z. The passive drones
    /// are small; the summoned bots are bigger, and EwCombat flies them over what they are hitting. The
    /// model is one metre across, and light tints everything on it that glows.
    /// </summary>
    private static GameObject Bot(WeaponModel w, string name, Transform under, float size, Color light)
    {
        GameObject root = GearRoot(name, under);
        GameObject body = WeaponPart(w, "Body", "Body", root.transform);
        body.transform.localScale = new Vector3(size, size, size);
        MeshRenderer r = body.GetComponent<MeshRenderer>();
        if (r != null) r.sharedMaterial = WeaponMaterial("Bot", "Bot_" + name, light);
        return root;
    }

    /// <summary>Makes every later class's weapons and hands them to the combat manager, by class number.</summary>
    private static void ClassGear(Transform under, EwCombat combat)
    {
        GameObject holder = new GameObject("ClassGear");
        holder.transform.SetParent(under, false);
        Transform[] main = new Transform[EwClassData.Count];
        Transform[] off = new Transform[EwClassData.Count];
        main[EwClassData.MENDER] = HeldWeapon("Emitter", "MenderEmitterMain", holder.transform, false).transform;
        off[EwClassData.MENDER] = HeldWeapon("Emitter", "MenderEmitterOff", holder.transform, true).transform;
        main[EwClassData.WEAVER] = HeldWeapon("Focus", "WeaverFocusMain", holder.transform, false).transform;
        off[EwClassData.WEAVER] = HeldWeapon("Focus", "WeaverFocusOff", holder.transform, true).transform;
        main[EwClassData.SHADE] = HeldWeapon("Claw", "ShadeClawMain", holder.transform, false).transform;
        off[EwClassData.SHADE] = HeldWeapon("Claw", "ShadeClawOff", holder.transform, true).transform;
        main[EwClassData.TINKERER] = Rifle("TinkererRifle", holder.transform).transform;
        combat.classMainGear = main;
        combat.classOffGear = off;
        // the Tinkerer's bots: the Spark Drone and the Ward Drone, then three summoned bots
        Transform[] bots = new Transform[5];
        WeaponModel bot = LoadWeapon("Bot", false);
        bots[0] = Bot(bot, "SparkDrone", holder.transform, 0.16f, new Color(1f, 0.55f, 0.16f)).transform;
        bots[1] = Bot(bot, "WardDrone", holder.transform, 0.16f, new Color(0.56f, 0.82f, 1f)).transform;
        for (int i = 2; i < bots.Length; i++) bots[i] = Bot(bot, "SummonedBot" + (i - 1), holder.transform, 0.35f, new Color(1f, 0.78f, 0.3f)).transform;
        combat.tinkerBots = bots;
    }
}
