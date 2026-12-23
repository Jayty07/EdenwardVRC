using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The part of Edenward > Build proving ground that makes the Vanguard's weapons: the chain-greatsword,
/// with a loop of teeth that EwChainBlade runs round its blade, and the arm cannon for the off forearm.
/// The models are Blender's, brought in by EwWeaponBuilder. One sword rests on a stand beside the
/// tablet post, where taking it makes the player a Vanguard; the other is the one in the Vanguard's hands.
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
        WeaponModel w = LoadWeapon("Greatsword", false);
        GameObject root = new GameObject("ChainGreatsword");
        root.transform.SetParent(under, false);
        root.layer = asPickup ? PickupLayer : BodyLayer;

        // everything that shakes when the chain revs sits under one object
        GameObject shake = new GameObject("Body");
        shake.transform.SetParent(root.transform, false);
        shake.layer = BodyLayer;
        Transform s = shake.transform;

        WeaponPart(w, "Body", "Model", s);
        // the drive wheel, on both faces of the housing, which EwChainBlade turns about X
        GameObject wheel = WeaponPart(w, "Sprocket", "Sprocket", s);

        // the chain runs up one edge of the blade, round the nose and back down the other. The model is made
        // to these three numbers, and EwVanguard's TipReach of 1.24 m is the tip they give
        const float runStart = 0.16f;
        const float runEnd = 1.16f;
        const float radius = 0.088f;
        // every fourth tooth is orange, so its running reads at a glance
        const int count = 40;
        Transform[] teeth = new Transform[count];
        for (int t = 0; t < count; t++) teeth[t] = WeaponPart(w, t % 4 == 0 ? "ToothMark" : "Tooth", "Tooth" + t, s).transform;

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
            blade.sprocketRadius = 0.062f;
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

        // the arm cannon, strapped along the forearm with its mouth past the wrist
        Material glow = Unlit("Cannon_Flash", new Color(1f, 0.72f, 0.35f));
        WeaponModel w = LoadWeapon("ArmCannon", true);
        GameObject cannon = new GameObject("ArmCannon");
        cannon.transform.SetParent(holder.transform, false);
        cannon.layer = BodyLayer;
        WeaponPart(w, "Body", "Model", cannon.transform);
        GameObject flash = Body(PrimitiveType.Sphere, "Flash", cannon.transform, glow);
        flash.transform.localPosition = w.marks.ContainsKey("Muzzle") ? w.marks["Muzzle"] : new Vector3(0f, 0.018f, 0.275f);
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
