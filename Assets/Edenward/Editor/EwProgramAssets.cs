using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;

/// <summary>
/// UdonSharp needs one program asset beside every behaviour script. Scripts that arrive
/// from the repository come without one, so this makes any that are missing.
/// </summary>
public static class EwProgramAssets
{
    [MenuItem("Edenward/Create missing Udon program assets")]
    public static void CreateMissing()
    {
        int made = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Edenward" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            if (script == null) continue;
            System.Type type = script.GetClass();
            if (type == null || !type.IsSubclassOf(typeof(UdonSharpBehaviour))) continue;
            if (Make(script, type, path)) made++;
        }
        if (made > 0)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            UdonSharpProgramAsset.CompileAllCsPrograms(true);
        }
        Debug.Log("[Edenward] Udon program assets: " + made + " created. Every Edenward behaviour now has one.");
    }

    /// <summary>Makes the program asset for one behaviour type if it has none. True when one was made.</summary>
    public static bool Ensure(System.Type type)
    {
        if (UdonSharpEditorUtility.GetUdonSharpProgramAsset(type) != null) return false;
        foreach (string guid in AssetDatabase.FindAssets(type.Name + " t:MonoScript"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
            if (script == null || script.GetClass() != type) continue;
            if (Make(script, type, path))
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                UdonSharpProgramAsset.CompileAllCsPrograms(true);
                return true;
            }
        }
        return false;
    }

    private static bool Make(MonoScript script, System.Type type, string scriptPath)
    {
        if (UdonSharpEditorUtility.GetUdonSharpProgramAsset(type) != null) return false;
        string assetPath = scriptPath.Substring(0, scriptPath.Length - ".cs".Length) + ".asset";
        if (AssetDatabase.LoadAssetAtPath<Object>(assetPath) != null)
        {
            Debug.LogWarning("[Edenward] " + assetPath + " exists but is not the program asset of " + type.Name + ". Left alone.");
            return false;
        }
        UdonSharpProgramAsset asset = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
        asset.sourceCsScript = script;
        AssetDatabase.CreateAsset(asset, assetPath);
        return true;
    }
}
