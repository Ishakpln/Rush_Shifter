using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Debug = UnityEngine.Debug;

[CustomEditor(typeof(EngineSound))]
public sealed class EngineSoundEditor : Editor
{
    private string rebuildError;
    private string rebuildResult;

    public override void OnInspectorGUI()
    {
        if (target == null) return;

        // Draw the serialized fields directly. DrawDefaultInspector also opens
        // Unity's AudioFilterGUI for OnAudioFilterRead components, which can throw
        // when selecting a playing vehicle or inspecting an inactive prefab.
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true))
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        DrawPropertiesExcluding(serializedObject, "m_Script");
        serializedObject.ApplyModifiedProperties();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Assign at least two recordings in order from idle to max. Rebuild after adding, removing or replacing clips. Only the assigned clips are included.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("Rebuild Engine Loops", GUILayout.Height(30f)))
            {
                try
                {
                    int count = RebuildLoops((EngineSound)target);
                    serializedObject.Update();
                    rebuildError = null;
                    rebuildResult = "Rebuilt " + count + " engine samples. Save your prefab or scene to keep the changes.";
                }
                catch (Exception error)
                {
                    rebuildResult = null;
                    rebuildError = error.Message;
                    Debug.LogError("Engine Sound: " + error.Message, target);
                }
            }
        }
        if (!string.IsNullOrEmpty(rebuildError)) EditorGUILayout.HelpBox(rebuildError, MessageType.Error);
        else if (!string.IsNullOrEmpty(rebuildResult)) EditorGUILayout.HelpBox(rebuildResult, MessageType.Info);
    }

    [Serializable] private sealed class BuildRequest { public string[] samples; }
    [Serializable] private sealed class BuildResult { public LoopResult[] items = Array.Empty<LoopResult>(); }
    [Serializable] private sealed class LoopResult { public string asset_path = string.Empty; public int cycles = 0; }

    internal static int RebuildLoops(EngineSound sound)
    {
        if (sound == null) throw new ArgumentNullException(nameof(sound));
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new InvalidOperationException("Stop Play mode before rebuilding engine loops.");

        var serialized = new SerializedObject(sound);
        SerializedProperty samples = serialized.FindProperty("samples");
        if (samples.arraySize < 2)
            throw new InvalidOperationException("Assign at least two recordings, ordered from idle to max.");
        var paths = new string[samples.arraySize];
        for (int i = 0; i < paths.Length; i++)
        {
            var clip = samples.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
            if (clip == null) throw new InvalidOperationException("Sample " + i + " is empty. Assign a recording or remove that entry.");
            paths[i] = AssetDatabase.GetAssetPath(clip);
            if (!paths[i].StartsWith("Assets/", StringComparison.Ordinal) || !paths[i].EndsWith(".wav", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Sample " + i + " must be a WAV recording in this project's Assets folder.");
        }

        string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        string script = Path.Combine(root, "ArtSource/prepare_engine_sounds.py");
        if (!File.Exists(script)) throw new FileNotFoundException("Cannot find ArtSource/prepare_engine_sounds.py.");
        string cache = Path.Combine(root, "Library/EngineSoundBuild");
        Directory.CreateDirectory(cache);
        string request = Path.Combine(cache, Guid.NewGuid().ToString("N") + ".request.json");
        string result = Path.ChangeExtension(request, ".result.json");
        try
        {
            File.WriteAllText(request, JsonUtility.ToJson(new BuildRequest { samples = paths }), new UTF8Encoding(false));
            EditorUtility.DisplayProgressBar("Engine Sound", "Preparing " + paths.Length + " seamless engine loops...", .25f);
            RunPreparation(root, script, request, result);
            BuildResult output = JsonUtility.FromJson<BuildResult>(File.ReadAllText(result));
            if (output == null || output.items == null || output.items.Length != paths.Length)
                throw new InvalidOperationException("Loop preparation returned an incomplete sample list.");

            EditorUtility.DisplayProgressBar("Engine Sound", "Importing rebuilt loops...", .8f);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            var clips = new AudioClip[paths.Length];
            for (int i = 0; i < clips.Length; i++)
            {
                LoopResult item = output.items[i];
                if (item == null || string.IsNullOrEmpty(item.asset_path) || !item.asset_path.StartsWith("Assets/", StringComparison.Ordinal) || item.cycles < 1)
                    throw new InvalidOperationException("Invalid prepared loop metadata at sample " + i);
                var importer = AssetImporter.GetAtPath(item.asset_path) as AudioImporter;
                if (importer == null) throw new InvalidOperationException("Could not import engine loop " + item.asset_path);
                // Reassert the playback settings when an existing loop's importer was edited.
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool needsImport = settings.loadType != AudioClipLoadType.DecompressOnLoad || settings.compressionFormat != AudioCompressionFormat.PCM || !settings.preloadAudioData || importer.forceToMono;
                if (needsImport)
                {
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    settings.compressionFormat = AudioCompressionFormat.PCM;
                    settings.preloadAudioData = true;
                    importer.defaultSampleSettings = settings;
                    importer.forceToMono = false;
                    importer.SaveAndReimport();
                }
                clips[i] = AssetDatabase.LoadAssetAtPath<AudioClip>(item.asset_path);
                if (clips[i] == null) throw new InvalidOperationException("Prepared loop is missing: " + item.asset_path);
            }

            Undo.RecordObject(sound, "Rebuild Engine Loops");
            serialized.Update();
            samples = serialized.FindProperty("samples");
            SerializedProperty cycles = serialized.FindProperty("sampleCycles");
            samples.arraySize = clips.Length;
            cycles.arraySize = clips.Length;
            for (int i = 0; i < clips.Length; i++)
            {
                samples.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
                cycles.GetArrayElementAtIndex(i).intValue = output.items[i].cycles;
            }
            serialized.ApplyModifiedProperties();
            EditorUtility.SetDirty(sound);
            if (PrefabUtility.IsPartOfPrefabInstance(sound)) PrefabUtility.RecordPrefabInstancePropertyModifications(sound);
            if (EditorUtility.IsPersistent(sound)) AssetDatabase.SaveAssetIfDirty(sound);
            else if (sound.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(sound.gameObject.scene);
            return clips.Length;
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (File.Exists(request)) File.Delete(request);
            if (File.Exists(result)) File.Delete(result);
        }
    }

    private static void RunPreparation(string root, string script, string request, string result)
    {
        var errors = new StringBuilder();
        var output = new StringBuilder();
        var start = new ProcessStartInfo
        {
            FileName = "python",
            Arguments = Quote(script) + " --request " + Quote(request) + " --result " + Quote(result),
            WorkingDirectory = root,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        start.EnvironmentVariables["PYTHONUTF8"] = "1";
        using (var process = new Process { StartInfo = start })
        {
            process.OutputDataReceived += (sender, args) => { if (args.Data != null) output.AppendLine(args.Data); };
            process.ErrorDataReceived += (sender, args) => { if (args.Data != null) errors.AppendLine(args.Data); };
            try { process.Start(); }
            catch (System.ComponentModel.Win32Exception)
            {
                throw new InvalidOperationException("Could not start Python. The rebuild tool needs Python with numpy and scipy available to Unity.");
            }
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (!process.WaitForExit(30000))
            {
                process.Kill();
                process.WaitForExit();
                throw new InvalidOperationException("Engine loop preparation took too long. Try shorter steady recordings.");
            }
            process.WaitForExit(); // Drain redirected output before inspecting the result.
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Could not prepare engine loops:\n" + (errors.Length > 0 ? errors.ToString() : output.ToString()));
            if (!File.Exists(result)) throw new InvalidOperationException("Loop preparation did not produce a result file.");
        }
    }

    private static string Quote(string path) => "\"" + path.Replace("\"", "\\\"") + "\"";
}
