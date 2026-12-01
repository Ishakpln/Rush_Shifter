using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

[CreateAssetMenu(menuName = "Project Shift/Build Assets")]
public sealed class ProjectBuildAssets : ScriptableObject
{
    [Serializable] public sealed class Reference
    {
        public string id;
        public Object asset;
        [Tooltip("Output folder and filename are used only when the output asset has not been created yet.")]
        public DefaultAsset outputFolder;
        public string outputFileName;
    }
    [SerializeField] private Reference[] references = Array.Empty<Reference>();
    [Tooltip("External Python tool, relative to the project root or an absolute path.")]
    [SerializeField] private string enginePreparationScript;
    private static ProjectBuildAssets current;

    public static ProjectBuildAssets Current
    {
        get
        {
            if (current != null) return current;
            var matches = AssetDatabase.FindAssets("t:" + nameof(ProjectBuildAssets));
            if (matches.Length != 1) throw new InvalidOperationException("Assign exactly one Project Build Assets settings asset.");
            return current = AssetDatabase.LoadAssetAtPath<ProjectBuildAssets>(AssetDatabase.GUIDToAssetPath(matches[0]));
        }
    }
    private Reference Entry(string id)
    {
        var matches = references.Where(r => r != null && r.id == id).ToArray();
        if (matches.Length != 1) throw new InvalidOperationException("Assign one build reference named " + id + " in " + name + ".");
        return matches[0];
    }
    public static T Get<T>(string id) where T : Object
    {
        Object value = Current.Entry(id).asset;
        if (value is T typed) return typed;
        if (value is GameObject go && typeof(Component).IsAssignableFrom(typeof(T)) && go.GetComponent(typeof(T)) is T component) return component;
        throw new InvalidOperationException("Assign " + id + " as " + typeof(T).Name + " in " + Current.name + ".");
    }
    public static string Path(string id)
    {
        var entry = Current.Entry(id);
        if (entry.asset != null) return AssetDatabase.GetAssetPath(entry.asset);
        string folder = AssetDatabase.GetAssetPath(entry.outputFolder);
        string file = entry.outputFileName;
        if (!AssetDatabase.IsValidFolder(folder) || string.IsNullOrWhiteSpace(file) || file.Contains("..")
            || file.IndexOfAny(new[] { '/', '\\' }) >= 0 || System.IO.Path.IsPathRooted(file))
            throw new InvalidOperationException("Assign an asset or a valid output folder and filename for " + id + ".");
        return folder + "/" + file;
    }
    public static string Folder(string id)
    {
        string path = AssetDatabase.GetAssetPath(Get<DefaultAsset>(id));
        if (!AssetDatabase.IsValidFolder(path)) throw new InvalidOperationException(id + " must reference a project folder.");
        return path;
    }
    public static void Track(string id, Object asset)
    {
        Current.Entry(id).asset = asset;
        EditorUtility.SetDirty(Current);
    }
    public static GameObject SavePrefab(GameObject root, string id)
    {
        var asset = PrefabUtility.SaveAsPrefabAsset(root, Path(id)); Track(id, asset); return asset;
    }
    public static void Create(Object asset, string id)
    { AssetDatabase.CreateAsset(asset, Path(id)); Track(id, asset); }
    public static string EnginePreparationScript
    {
        get
        {
            string script = Current.enginePreparationScript;
            if (string.IsNullOrWhiteSpace(script)) throw new InvalidOperationException("Assign Engine Preparation Script in Project Build Assets.");
            return System.IO.Path.GetFullPath(System.IO.Path.Combine(Application.dataPath, "..", script));
        }
    }
    [MenuItem("Tools/Project/Edit Build Asset References")]
    public static void SelectSettings() { Selection.activeObject = Current; EditorGUIUtility.PingObject(Current); }
    [MenuItem("Tools/Project/Edit Runtime Asset References")]
    public static void SelectRuntimeSettings() { Selection.activeObject = ProjectAssets.Current; EditorGUIUtility.PingObject(Selection.activeObject); }
}

[CustomEditor(typeof(ProjectBuildAssets))]
public sealed class ProjectBuildAssetsEditor : Editor
{
    private string search = "";
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("Assign project assets here. Moving an assigned asset keeps its reference. IDs identify builder inputs; keep them unchanged.", MessageType.Info);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("enginePreparationScript"));
        search = EditorGUILayout.TextField("Filter references", search);
        var entries = serializedObject.FindProperty("references"); string group = null;
        for (int i = 0; i < entries.arraySize; i++)
        {
            var entry = entries.GetArrayElementAtIndex(i); string id = entry.FindPropertyRelative("id").stringValue;
            if (!string.IsNullOrEmpty(search) && id.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
            int split = id.IndexOf('/'); string section = split < 0 ? id : id.Substring(0, split);
            if (section != group) { EditorGUILayout.Space(); EditorGUILayout.LabelField(section, EditorStyles.boldLabel); group = section; }
            var asset = entry.FindPropertyRelative("asset");
            EditorGUILayout.PropertyField(asset, new GUIContent(split < 0 ? id : id.Substring(split + 1)));
            if (asset.objectReferenceValue == null)
            {
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("outputFolder"));
                EditorGUILayout.PropertyField(entry.FindPropertyRelative("outputFileName"));
            }
        }
        serializedObject.ApplyModifiedProperties();
    }
}
