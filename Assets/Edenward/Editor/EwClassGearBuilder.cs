using UnityEngine;

/// <summary>
/// The part of Edenward > Build proving ground that makes the later classes' weapons as placeholders of
/// blocks, after the design document's class table: the Mender's twin emitters, the Weaver's focus worn
/// on the hands, the Shade's twin claws and the Tinkerer's rifle. Each is built with its grip at the
/// origin and its business end along +Z, so EwCombat can hold it in the hand along the aim.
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

    /// <summary>An emitter: a short body over the hand with a glowing dish at the front.</summary>
    private static GameObject Emitter(string name, Transform under)
    {
        Material body = Flat("Emitter_Body", new Color(0.86f, 0.88f, 0.9f));
        Material glow = Unlit("Emitter_Glow", new Color(0.38f, 0.92f, 0.86f));
        GameObject root = GearRoot(name, under);
        GearPart(PrimitiveType.Cube, "Body", root.transform, body, new Vector3(0f, 0.03f, 0.02f), new Vector3(0.06f, 0.05f, 0.14f), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Dish", root.transform, glow, new Vector3(0f, 0.03f, 0.1f), new Vector3(0.08f, 0.008f, 0.08f), new Vector3(90f, 0f, 0f));
        GearPart(PrimitiveType.Cube, "Fin", root.transform, body, new Vector3(0f, 0.065f, 0.0f), new Vector3(0.012f, 0.03f, 0.1f), Vector3.zero);
        return root;
    }

    /// <summary>A focus: a ring of light round the back of the hand with a small floating shard ahead of it.</summary>
    private static GameObject Focus(string name, Transform under)
    {
        Material band = Flat("Focus_Band", new Color(0.32f, 0.24f, 0.42f));
        Material glow = Unlit("Focus_Glow", new Color(0.78f, 0.6f, 1f));
        GameObject root = GearRoot(name, under);
        GearPart(PrimitiveType.Cylinder, "Band", root.transform, band, new Vector3(0f, 0f, -0.02f), new Vector3(0.09f, 0.012f, 0.09f), new Vector3(90f, 0f, 0f));
        GearPart(PrimitiveType.Cylinder, "Ring", root.transform, glow, new Vector3(0f, 0f, 0.0f), new Vector3(0.1f, 0.004f, 0.1f), new Vector3(90f, 0f, 0f));
        GearPart(PrimitiveType.Cube, "Shard", root.transform, glow, new Vector3(0f, 0.02f, 0.11f), new Vector3(0.02f, 0.02f, 0.05f), new Vector3(45f, 45f, 0f));
        return root;
    }

    /// <summary>A claw: a guard over the knuckles and three blades reaching past the fist.</summary>
    private static GameObject Claw(string name, Transform under)
    {
        Material guard = Flat("Claw_Guard", new Color(0.2f, 0.18f, 0.22f));
        Material blade = Flat("Claw_Blade", new Color(0.82f, 0.84f, 0.88f));
        GameObject root = GearRoot(name, under);
        GearPart(PrimitiveType.Cube, "Guard", root.transform, guard, new Vector3(0f, 0.02f, 0.04f), new Vector3(0.08f, 0.04f, 0.06f), Vector3.zero);
        for (int k = 0; k < 3; k++)
        {
            float x = (k - 1) * 0.025f;
            GearPart(PrimitiveType.Cube, "Blade" + k, root.transform, blade, new Vector3(x, 0.02f, 0.17f), new Vector3(0.008f, 0.02f, 0.22f), new Vector3(0f, (k - 1) * -3f, 0f));
        }
        return root;
    }

    /// <summary>The rifle: stock behind the hand, a long barrel ahead, a foregrip where the off hand steadies it, and a sight that shows how far shots stray.</summary>
    private static GameObject Rifle(string name, Transform under)
    {
        Material body = Flat("Rifle_Body", new Color(0.24f, 0.25f, 0.27f));
        Material trim = Flat("Rifle_Trim", new Color(1f, 0.55f, 0.16f));
        GameObject root = GearRoot(name, under);
        GearPart(PrimitiveType.Cube, "Stock", root.transform, body, new Vector3(0f, 0.02f, -0.16f), new Vector3(0.045f, 0.07f, 0.22f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Receiver", root.transform, body, new Vector3(0f, 0.04f, 0.06f), new Vector3(0.05f, 0.07f, 0.24f), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Barrel", root.transform, body, new Vector3(0f, 0.05f, 0.42f), new Vector3(0.025f, 0.24f, 0.025f), new Vector3(90f, 0f, 0f));
        GearPart(PrimitiveType.Cube, "Foregrip", root.transform, trim, new Vector3(0f, 0.0f, 0.3f), new Vector3(0.03f, 0.06f, 0.04f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Vents", root.transform, trim, new Vector3(0f, 0.08f, 0.12f), new Vector3(0.03f, 0.012f, 0.12f), Vector3.zero);
        // the sight at the muzzle: EwCombat grows it while the off hand is off the rifle and shots stray
        Material sight = Unlit("Rifle_Sight", new Color(1f, 0.55f, 0.16f));
        GearPart(PrimitiveType.Cylinder, "Sight", root.transform, sight, new Vector3(0f, 0.05f, 0.68f), new Vector3(0.02f, 0.002f, 0.02f), new Vector3(90f, 0f, 0f));
        return root;
    }

    /// <summary>
    /// A Tinkerer's bot: a round body with a band of light and an eye along +Z. The passive drones are
    /// small; the summoned bots are bigger, and EwCombat flies them over what they are hitting.
    /// </summary>
    private static GameObject Bot(string name, Transform under, float size, Color light)
    {
        Material body = Flat("Bot_Body", new Color(0.3f, 0.31f, 0.34f));
        Material glow = Unlit("Bot_Glow_" + name, light);
        GameObject root = GearRoot(name, under);
        GearPart(PrimitiveType.Sphere, "Body", root.transform, body, Vector3.zero, new Vector3(size, size * 0.8f, size), Vector3.zero);
        GearPart(PrimitiveType.Cylinder, "Band", root.transform, glow, Vector3.zero, new Vector3(size * 1.1f, size * 0.06f, size * 1.1f), Vector3.zero);
        GearPart(PrimitiveType.Cube, "Eye", root.transform, glow, new Vector3(0f, size * 0.1f, size * 0.45f), new Vector3(size * 0.3f, size * 0.12f, size * 0.12f), Vector3.zero);
        return root;
    }

    /// <summary>Makes every later class's weapons and hands them to the combat manager, by class number.</summary>
    private static void ClassGear(Transform under, EwCombat combat)
    {
        GameObject holder = new GameObject("ClassGear");
        holder.transform.SetParent(under, false);
        Transform[] main = new Transform[EwClassData.Count];
        Transform[] off = new Transform[EwClassData.Count];
        main[EwClassData.MENDER] = Emitter("MenderEmitterMain", holder.transform).transform;
        off[EwClassData.MENDER] = Emitter("MenderEmitterOff", holder.transform).transform;
        main[EwClassData.WEAVER] = Focus("WeaverFocusMain", holder.transform).transform;
        off[EwClassData.WEAVER] = Focus("WeaverFocusOff", holder.transform).transform;
        main[EwClassData.SHADE] = Claw("ShadeClawMain", holder.transform).transform;
        off[EwClassData.SHADE] = Claw("ShadeClawOff", holder.transform).transform;
        main[EwClassData.TINKERER] = Rifle("TinkererRifle", holder.transform).transform;
        combat.classMainGear = main;
        combat.classOffGear = off;
        // the Tinkerer's bots: the Spark Drone and the Ward Drone, then three summoned bots
        Transform[] bots = new Transform[5];
        bots[0] = Bot("SparkDrone", holder.transform, 0.16f, new Color(1f, 0.55f, 0.16f)).transform;
        bots[1] = Bot("WardDrone", holder.transform, 0.16f, new Color(0.56f, 0.82f, 1f)).transform;
        for (int i = 2; i < bots.Length; i++) bots[i] = Bot("SummonedBot" + (i - 1), holder.transform, 0.35f, new Color(1f, 0.78f, 0.3f)).transform;
        combat.tinkerBots = bots;
    }
}
