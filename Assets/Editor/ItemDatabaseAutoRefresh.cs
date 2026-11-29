using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public class ItemDatabaseAutoRefresh : AssetPostprocessor, IPreprocessBuildWithReport
{
    private static bool _refreshQueued;

    public int callbackOrder => 0;

    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        bool itemChanged = importedAssets.Any(IsItemAsset) || deletedAssets.Any(IsAssetFile);
        if (!itemChanged || _refreshQueued) return;

        _refreshQueued = true;
        EditorApplication.delayCall += RunQueuedRefresh;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        Refresh();
    }

    [MenuItem("Tools/Item Database/Refresh")]
    private static void RefreshFromMenu()
    {
        Refresh();
    }

    private static void RunQueuedRefresh()
    {
        _refreshQueued = false;

        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Refresh();
    }

    private static void Refresh()
    {
        string[] guids = AssetDatabase.FindAssets("t:ItemDatabase");

        if (guids.Length == 0)
        {
            Debug.LogWarning("ItemDatabaseAutoRefresh: no ItemDatabase asset found.");
            return;
        }

        if (guids.Length > 1)
            Debug.LogWarning("ItemDatabaseAutoRefresh: more than one ItemDatabase asset found. Only the first is refreshed.");

        string path = AssetDatabase.GUIDToAssetPath(guids[0]);
        ItemDatabase database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(path);

        if (database != null && database.RefreshFromProject())
            Debug.Log($"ItemDatabaseAutoRefresh: updated {path}.", database);
    }

    private static bool IsItemAsset(string path)
    {
        if (!IsAssetFile(path)) return false;

        Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
        return type != null && typeof(IInventoryItem).IsAssignableFrom(type);
    }

    private static bool IsAssetFile(string path)
    {
        return path.EndsWith(".asset", StringComparison.OrdinalIgnoreCase);
    }
}