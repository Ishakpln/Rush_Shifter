using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class WebGLBuild
{
    [MenuItem("Tools/Build/Configure WebGL")]
    public static void Configure()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.initialMemorySize = 256;
        ConfigureEngineLoops();
        // Browser audio supports compressed clips in memory, not FMOD streaming.
        foreach (string guid in AssetDatabase.FindAssets("t:AudioClip"))
        {
            var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as AudioImporter;
            if (importer == null) continue;
            // Even without a saved override, this returns the browser's supported
            // sample rate/codec defaults rather than desktop-only defaults.
            var settings = importer.GetOverrideSampleSettings("WebGL");
            if (settings.loadType != AudioClipLoadType.Streaming) continue;
            settings.loadType = AudioClipLoadType.CompressedInMemory;
            settings.compressionFormat = AudioCompressionFormat.AAC;
            if (!importer.SetOverrideSampleSettings("WebGL", settings))
                throw new BuildFailedException("Cannot configure browser audio: " + importer.assetPath);
            importer.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
    }

    private static void ConfigureEngineLoops()
    {
        // Discover the Inspector-assigned engine recordings. AAC adds encoder
        // padding which turns a seamless engine cycle into a periodic dropout.
        var configured = new System.Collections.Generic.HashSet<string>();
        foreach (string prefabGuid in AssetDatabase.FindAssets("t:Prefab"))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(prefabGuid));
            if (prefab == null) continue;
            foreach (var engine in prefab.GetComponentsInChildren<EngineSound>(true))
            {
                var samples = new SerializedObject(engine).FindProperty("samples");
                for (int i = 0; i < samples.arraySize; i++)
                {
                    string path = AssetDatabase.GetAssetPath(samples.GetArrayElementAtIndex(i).objectReferenceValue);
                    if (string.IsNullOrEmpty(path) || !configured.Add(path)) continue;
                    var importer = AssetImporter.GetAtPath(path) as AudioImporter;
                    if (importer == null) continue;
                    var settings = importer.GetOverrideSampleSettings("WebGL");
                    if (importer.ContainsSampleSettingsOverride("WebGL") &&
                        settings.loadType == AudioClipLoadType.DecompressOnLoad &&
                        settings.compressionFormat == AudioCompressionFormat.PCM && settings.preloadAudioData) continue;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    settings.preloadAudioData = true;
                    if (!importer.SetOverrideSampleSettings("WebGL", settings))
                        throw new BuildFailedException("Cannot configure browser engine loop: " + path);
                    importer.SaveAndReimport();
                }
            }
        }
    }

    [MenuItem("Tools/Build/Build WebGL")]
    public static void Build()
    {
        try
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new BuildFailedException("Stop Play Mode before building WebGL.");
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
                throw new BuildFailedException("Install Unity WebGL Build Support for this Editor version.");
            Configure();
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new BuildFailedException("Enable the game scene in Build Profiles.");
            if (PlayerSettings.GetPreloadedAssets().OfType<ProjectAssets>().Count() != 1)
                throw new BuildFailedException("Assign exactly one Project Assets catalog in Preloaded Assets.");
            string[] args = Environment.GetCommandLineArgs();
            int outputArg = Array.IndexOf(args, "-webglOutput");
            string output = outputArg >= 0 && outputArg + 1 < args.Length ? args[outputArg + 1] : "Builds/WebGL";
            bool development = args.Contains("-webglDevelopment");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, target = BuildTarget.WebGL, locationPathName = output,
                options = development ? BuildOptions.Development : BuildOptions.None
            });
            Debug.Log($"WEBGL BUILD: {report.summary.result}; {report.summary.totalErrors} errors; " +
                $"{report.summary.totalWarnings} warnings; {report.summary.totalSize} bytes; {report.summary.totalTime}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("WebGL build failed. See the build log for details.");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            if (Application.isBatchMode) EditorApplication.Exit(1);
            else throw;
        }
    }
}
