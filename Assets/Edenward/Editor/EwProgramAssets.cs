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
    /// <summary>
    /// Runs each time Unity loads the project's scripts, so a script that has just arrived from
    /// the repository gets its program asset without anyone choosing the menu item. Until a
    /// script has one, UdonSharp leaves it out and every script that names it fails with
    /// "The name ... does not exist in the current context".
    /// </summary>
    [InitializeOnLoadMethod]
    private static void OnScriptsLoaded()
    {
        EditorApplication.delayCall += CreateMissingQuietly;
    }

    private static void CreateMissingQuietly()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        int made = MakeAllMissing();
        if (made > 0) Debug.Log("[Edenward] Made " + made + " missing Udon program asset(s) and compiled again. Errors above this line that say a name does not exist are from before, and can be cleared.");
    }

    [MenuItem("Edenward/Create missing Udon program assets")]
    public static void CreateMissing()
    {
        int made = MakeAllMissing();
        Debug.Log("[Edenward] Udon program assets: " + made + " created. Every Edenward behaviour now has one.");
    }

    private static int MakeAllMissing()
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
        return made;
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
