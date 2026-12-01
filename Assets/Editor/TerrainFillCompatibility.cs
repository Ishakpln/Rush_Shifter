using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
internal static class TerrainFillCompatibility
{
    static TerrainFillCompatibility()
    {
        EditorApplication.delayCall += RefreshLoadedChunks;
        EditorSceneManager.sceneOpened += (_, __) => EditorApplication.delayCall += RefreshLoadedChunks;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode || state == PlayModeStateChange.EnteredEditMode)
                EditorApplication.delayCall += RefreshLoadedChunks;
        };
    }

    private static void RefreshLoadedChunks()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += RefreshLoadedChunks;
            return;
        }
        // Also update an unsaved working level after script reload, without
        // rebuilding chunks or requiring a restart of the terrain workshop.
        foreach (var chunk in Object.FindObjectsByType<TerrainChunk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (chunk != null && chunk.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(chunk))
                TerrainChunkBuilder.UseStableFill(chunk.Shape);
    }
}
