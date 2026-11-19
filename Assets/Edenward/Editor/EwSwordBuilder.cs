using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The part of Edenward > Build proving ground that makes the Vanguard's chain-greatsword, as a
/// placeholder of blocks: a two-handed grip, a guard, a motor housing with a drive wheel and an
/// exhaust, and a 1.1 m blade with a chain of teeth along its edge that EwChainBlade runs. One
/// rests on a stand beside the tablet post, where taking it makes the player a Vanguard; the other
/// is the one in the Vanguard's hands, with the arm cannon for the off forearm.
///
/// The sword's local +Z runs from the grip to the tip, as a revolver's barrel does, and its two
/// edges face +Y and -Y.
/// </summary>
public static partial class EwProvingGroundBuilder
{
    private const int PickupLayer = 13;            // VRChat's Pickup layer: players do not bump into it

    private static GameObject ChainGreatsword(Transform under, bool asPickup, bool withScript, out EwChainBlade blade)
    {
        blade = null;
        Material steel = Flat("Sword_Steel", new Color(0.32f, 0.33f, 0.36f));
        Material edge = Flat("Sword_Edge", new Color(0.62f, 0.64f, 0.68f));
        Material chain = Flat("Sword_Chain", new Color(0.78f, 0.79f, 0.82f));
        Material hot = Flat("Sword_ChainMark", new Color(1f, 0.46f, 0.12f));
        Material housing = Flat("Sword_Housing", new Color(0.86f, 0.62f, 0.14f));
        Material dark = Flat("Sword_Dark", new Color(0.12f, 0.11f, 0.13f));
        Material leather = Flat("Sword_Grip", new Color(0.3f, 0.18f, 0.1f));

        GameObject root = new GameObject("ChainGreatsword");
        root.transform.SetParent(under, false);
        root.layer = asPickup ? PickupLayer : BodyLayer;

        // everything that shakes when the chain revs sits under one object
        GameObject shake = new GameObject("Body");
        shake.transform.SetParent(root.transform, false);
        shake.layer = BodyLayer;
        Transform s = shake.transform;

        // the grip, long enough for two hands, and the pommel
        GameObject grip = Body(PrimitiveType.Cylinder, "Grip", s, leather);
        grip.transform.localPosition = new Vector3(0f, 0f, -0.18f);
        grip.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        grip.transform.localScale = new Vector3(0.042f, 0.18f, 0.042f);
        for (int w = 0; w < 4; w++)
        {
            GameObject wrap = Body(PrimitiveType.Cylinder, "Wrap" + w, s, dark);
            wrap.transform.localPosition = new Vector3(0f, 0f, -0.31f + w * 0.085f);
            wrap.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            wrap.transform.localScale = new Vector3(0.046f, 0.006f, 0.046f);
        }
        GameObject pommel = Body(PrimitiveType.Sphere, "Pommel", s, steel);
        pommel.transform.localPosition = new Vector3(0f, 0f, -0.38f);
        pommel.transform.localScale = new Vector3(0.07f, 0.07f, 0.06f);

        // the guard and the motor housing that drives the chain
        GameObject guard = Body(PrimitiveType.Cube, "Guard", s, steel);
        guard.transform.localPosition = new Vector3(0f, 0f, 0.01f);
        guard.transform.localScale = new Vector3(0.07f, 0.36f, 0.04f);
        GameObject box = Body(PrimitiveType.Cube, "Housing", s, housing);
        box.transform.localPosition = new Vector3(0f, 0f, 0.1f);
        box.transform.localScale = new Vector3(0.09f, 0.25f, 0.15f);
        GameObject stripe = Body(PrimitiveType.Cube, "Stripe", s, dark);
        stripe.transform.localPosition = new Vector3(0f, 0f, 0.1f);
        stripe.transform.localScale = new Vector3(0.094f, 0.254f, 0.03f);
        GameObject exhaust = Body(PrimitiveType.Cylinder, "Exhaust", s, dark);
        exhaust.transform.localPosition = new Vector3(0f, 0.14f, 0.06f);
        exhaust.transform.localScale = new Vector3(0.03f, 0.05f, 0.03f);
        GameObject pull = Body(PrimitiveType.Cube, "PullCord", s, dark);
        pull.transform.localPosition = new Vector3(0f, -0.14f, 0.07f);
        pull.transform.localScale = new Vector3(0.02f, 0.03f, 0.06f);

        // the drive wheel on both faces of the housing, with spokes so its turn shows
        GameObject wheel = new GameObject("Sprocket");
        wheel.transform.SetParent(s, false);
        wheel.transform.localPosition = new Vector3(0f, 0f, 0.13f);
        wheel.layer = BodyLayer;
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject disc = Body(PrimitiveType.Cylinder, "Disc" + side, wheel.transform, steel);
            disc.transform.localPosition = new Vector3(side * 0.048f, 0f, 0f);
            disc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            disc.transform.localScale = new Vector3(0.1f, 0.004f, 0.1f);
            for (int k = 0; k < 3; k++)
            {
                GameObject spoke = Body(PrimitiveType.Cube, "Spoke" + side + "_" + k, wheel.transform, hot);
                spoke.transform.localPosition = new Vector3(side * 0.052f, 0f, 0f);
                spoke.transform.localRotation = Quaternion.Euler(k * 60f, 0f, 0f);
                spoke.transform.localScale = new Vector3(0.004f, 0.09f, 0.012f);
            }
        }

        // the blade: a flat bar the chain runs round, with a lighter guide line and a rounded nose
        const float runStart = 0.16f;
        const float runEnd = 1.16f;
        const float radius = 0.088f;
        GameObject bar = Body(PrimitiveType.Cube, "Blade", s, steel);
        bar.transform.localPosition = new Vector3(0f, 0f, (runStart + runEnd) * 0.5f);
        bar.transform.localScale = new Vector3(0.024f, 2f * radius - 0.02f, runEnd - runStart);
        GameObject nose = Body(PrimitiveType.Cylinder, "Nose", s, steel);
        nose.transform.localPosition = new Vector3(0f, 0f, runEnd);
        nose.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        nose.transform.localScale = new Vector3(2f * radius - 0.02f, 0.012f, 2f * radius - 0.02f);
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject line = Body(PrimitiveType.Cube, "Guide" + side, s, edge);
            line.transform.localPosition = new Vector3(side * 0.0125f, 0f, (runStart + runEnd) * 0.5f);
            line.transform.localScale = new Vector3(0.002f, 0.03f, runEnd - runStart - 0.06f);
        }

        // the chain: teeth round the loop, every fourth one orange so its running reads at a glance.
        // EwChainBlade puts each in its place when the game starts.
        const int count = 56;
        Transform[] teeth = new Transform[count];
        for (int t = 0; t < count; t++)
        {
            GameObject tooth = new GameObject("Tooth" + t);
            tooth.transform.SetParent(s, false);
            tooth.layer = BodyLayer;
            GameObject link = Body(PrimitiveType.Cube, "Link", tooth.transform, t % 4 == 0 ? hot : chain);
            link.transform.localScale = new Vector3(0.034f, 0.016f, 0.03f);
            GameObject cutter = Body(PrimitiveType.Cube, "Cutter", tooth.transform, t % 4 == 0 ? hot : chain);
            cutter.transform.localPosition = new Vector3(t % 2 == 0 ? 0.008f : -0.008f, 0.011f, 0.004f);
            cutter.transform.localRotation = Quaternion.Euler(-25f, 0f, 0f);
            cutter.transform.localScale = new Vector3(0.012f, 0.012f, 0.02f);
            teeth[t] = tooth.transform;
        }

        if (asPickup)
        {
            AddPickup(root);
        }
        if (withScript)
        {
            EwProgramAssets.Ensure(typeof(EwChainBlade));
            blade = root.AddUdonSharpComponent<EwChainBlade>();
            blade.teeth = teeth;
            blade.runStart = runStart;
            blade.runEnd = runEnd;
            blade.radius = radius;
            blade.sprocket = wheel.transform;
            blade.sprocketRadius = 0.05f;
            blade.shaker = s;
            blade.scripted = !asPickup;
            EditorUtility.SetDirty(blade);
        }

        // the teeth in their resting places, so the sword looks right in the editor too
        PlaceTeeth(teeth, runStart, runEnd, radius);
        return root;
    }

    /// <summary>The sword as a VRChat pickup: a kinematic body and a box round it, held by the grip.</summary>
    private static void AddPickup(GameObject root)
    {
        // the point the hand holds: on the grip, just under the guard, pointing along the blade
        GameObject hold = new GameObject("ExactGrip");
        hold.transform.SetParent(root.transform, false);
        hold.transform.localPosition = new Vector3(0f, 0f, -0.08f);
        BoxCollider collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0f, 0f, 0.42f);
        collider.size = new Vector3(0.1f, 0.36f, 1.66f);
        Rigidbody body = root.AddComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        System.Type pickupType = FindType("VRC.SDK3.Components.VRCPickup");
        if (pickupType == null) pickupType = FindType("VRC.SDKBase.VRC_Pickup");
        if (pickupType != null)
        {
            Component pickup = root.AddComponent(pickupType);
            SetField(pickup, "AutoHold", "Yes");
            SetField(pickup, "orientation", "Grip");
            SetField(pickup, "ExactGrip", hold.transform);
            SetField(pickup, "InteractionText", "Chain-greatsword");
            SetField(pickup, "UseText", "Rev the chain");
            SetField(pickup, "DisallowTheft", true);
            EditorUtility.SetDirty(pickup);
        }
        else Debug.LogWarning("[Edenward] The VRC Pickup component was not found, so the chain-greatsword cannot be picked up. Tell Claude.");
    }

    private static void PlaceTeeth(Transform[] teeth, float runStart, float runEnd, float radius)
    {
        int count = teeth.Length;
        float straight = runEnd - runStart;
        float arc = Mathf.PI * radius;
        float loop = 2f * straight + 2f * arc;
        for (int t = 0; t < count; t++)
        {
            float d = loop * t / count;
            Vector3 p;
            Vector3 tangent;
            Vector3 outward;
            if (d < straight) { p = new Vector3(0f, radius, runStart + d); tangent = Vector3.forward; outward = Vector3.up; }
            else if (d < straight + arc)
            {
                float a = (d - straight) / radius;
                p = new Vector3(0f, radius * Mathf.Cos(a), runEnd + radius * Mathf.Sin(a));
                tangent = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
                outward = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            }
            else if (d < 2f * straight + arc) { p = new Vector3(0f, -radius, runEnd - (d - straight - arc)); tangent = Vector3.back; outward = Vector3.down; }
            else
            {
                float a = Mathf.PI + (d - 2f * straight - arc) / radius;
                p = new Vector3(0f, radius * Mathf.Cos(a), runStart + radius * Mathf.Sin(a));
                tangent = new Vector3(0f, -Mathf.Sin(a), Mathf.Cos(a));
                outward = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
            }
            teeth[t].localPosition = p;
            teeth[t].localRotation = Quaternion.LookRotation(tangent, outward);
        }
    }

    /// <summary>Sets a field on a component by name, from a value or an enum's name. Says so if the field is not there.</summary>
    private static void SetField(Component target, string field, object value)
    {
        System.Reflection.FieldInfo info = target.GetType().GetField(field);
        if (info == null)
        {
            Debug.LogWarning("[Edenward] " + target.GetType().Name + " has no field " + field + ". Tell Claude.");
            return;
        }
        if (info.FieldType.IsEnum && value is string) value = System.Enum.Parse(info.FieldType, (string)value);
        info.SetValue(target, value);
    }

    /// <summary>
    /// A low stand beside the tablet post, holding the chain-greatsword upright by its guard. Using
    /// it takes the sword and makes the player a Vanguard; using it again puts the sword back.
    /// </summary>
    private static EwSwordStand SwordStand(Transform under)
    {
        const float x = 4.2f;
        const float z = 1.8f;
        Material wood = Flat("Stand_Wood", new Color(0.36f, 0.24f, 0.14f));
        Material iron = Flat("Stand_Iron", new Color(0.2f, 0.2f, 0.24f));
        GameObject stand = new GameObject("SwordStand");
        stand.transform.SetParent(under, false);
        stand.transform.localPosition = new Vector3(x, Height(x, z), z);
        GameObject foot = Body(PrimitiveType.Cube, "Foot", stand.transform, wood);
        foot.transform.localPosition = new Vector3(0f, 0.04f, 0f);
        foot.transform.localScale = new Vector3(0.5f, 0.08f, 0.32f);
        for (int side = -1; side <= 1; side += 2)
        {
            GameObject post = Body(PrimitiveType.Cube, "Post" + side, stand.transform, iron);
            post.transform.localPosition = new Vector3(side * 0.16f, 0.32f, 0f);
            post.transform.localScale = new Vector3(0.04f, 0.5f, 0.04f);
        }
        GameObject cradle = Body(PrimitiveType.Cube, "Cradle", stand.transform, iron);
        cradle.transform.localPosition = new Vector3(0f, 0.56f, 0f);
        cradle.transform.localScale = new Vector3(0.36f, 0.03f, 0.05f);

        EwChainBlade blade;
        GameObject sword = ChainGreatsword(stand.transform, false, false, out blade);
        // upright, blade to the sky, its guard resting on the cradle
        sword.transform.localPosition = new Vector3(0f, 0.58f, 0f);
        sword.transform.localRotation = Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-90f, 0f, 0f);       // the guard along the cradle

        BoxCollider use = stand.AddComponent<BoxCollider>();
        use.center = new Vector3(0f, 0.85f, 0f);
        use.size = new Vector3(0.5f, 1.7f, 0.4f);
        EwProgramAssets.Ensure(typeof(EwSwordStand));
        EwSwordStand script = stand.AddUdonSharpComponent<EwSwordStand>();
        script.standSword = sword;
        EditorUtility.SetDirty(script);
        return script;
    }

    /// <summary>
    /// The Vanguard's weapons, put away until the class changes: the chain-greatsword for the main
    /// hand and the arm cannon for the off forearm, with the script that swings and fires them.
    /// </summary>
    private static EwVanguard VanguardWeapons(Transform under)
    {
        GameObject holder = new GameObject("Vanguard");
        holder.transform.SetParent(under, false);
        EwChainBlade blade;
        GameObject sword = ChainGreatsword(holder.transform, false, true, out blade);

        // the arm cannon: a housing strapped along the forearm and a short barrel past the wrist
        Material body = Flat("Cannon_Body", new Color(0.26f, 0.27f, 0.3f));
        Material trim = Flat("Cannon_Trim", new Color(0.86f, 0.62f, 0.14f));
        Material glow = Unlit("Cannon_Flash", new Color(1f, 0.72f, 0.35f));
        GameObject cannon = new GameObject("ArmCannon");
        cannon.transform.SetParent(holder.transform, false);
        cannon.layer = BodyLayer;
        GameObject housing = Body(PrimitiveType.Cube, "Housing", cannon.transform, body);
        housing.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        housing.transform.localScale = new Vector3(0.085f, 0.075f, 0.24f);
        for (int k = 0; k < 2; k++)
        {
            GameObject strap = Body(PrimitiveType.Cube, "Strap" + k, cannon.transform, trim);
            strap.transform.localPosition = new Vector3(0f, -0.004f, -0.1f + k * 0.12f);
            strap.transform.localScale = new Vector3(0.095f, 0.085f, 0.02f);
        }
        GameObject barrel = Body(PrimitiveType.Cylinder, "Barrel", cannon.transform, body);
        barrel.transform.localPosition = new Vector3(0f, 0.01f, 0.17f);
        barrel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        barrel.transform.localScale = new Vector3(0.045f, 0.08f, 0.045f);
        GameObject ring = Body(PrimitiveType.Cylinder, "Ring", cannon.transform, trim);
        ring.transform.localPosition = new Vector3(0f, 0.01f, 0.24f);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.transform.localScale = new Vector3(0.055f, 0.01f, 0.055f);
        GameObject coil = Body(PrimitiveType.Cube, "Coil", cannon.transform, trim);
        coil.transform.localPosition = new Vector3(0f, 0.045f, 0.0f);
        coil.transform.localScale = new Vector3(0.03f, 0.02f, 0.16f);
        GameObject flash = Body(PrimitiveType.Sphere, "Flash", cannon.transform, glow);
        flash.transform.localPosition = new Vector3(0f, 0.01f, 0.27f);
        flash.transform.localScale = Vector3.zero;

        EwProgramAssets.Ensure(typeof(EwVanguard));
        EwVanguard vanguard = holder.AddUdonSharpComponent<EwVanguard>();
        vanguard.sword = sword.transform;
        vanguard.chain = blade;
        vanguard.cannon = cannon.transform;
        vanguard.muzzleFlash = flash.transform;
        EditorUtility.SetDirty(vanguard);
        return vanguard;
    }
}
