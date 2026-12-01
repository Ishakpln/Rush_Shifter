using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TerrainChunk)), CanEditMultipleObjects]
public sealed class TerrainChunkDecorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (target == null) return;
        serializedObject.Update();
        using (new EditorGUI.DisabledScope(true)) EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("decor"), true);
        bool changed = serializedObject.ApplyModifiedProperties();
        bool persistent = EditorUtility.IsPersistent(target);
        if (persistent) EditorGUILayout.HelpBox("Open the level in Prefab Mode to distribute decor on its chunks.", MessageType.Info);
        using (new EditorGUI.DisabledScope(persistent))
        {
            bool rebuild = GUILayout.Button("Regenerate Surface Decor");
            if (changed || rebuild)
                foreach (TerrainChunk chunk in targets)
                    if (chunk != null) chunk.RegenerateDecor(true);
        }
        var current = (TerrainChunk)target;
        EditorGUILayout.LabelField("Placed decor", current.DecorRoot != null ? current.DecorRoot.childCount.ToString() : "0");
    }
}

[CustomPropertyDrawer(typeof(Decor.Entry))]
public sealed class DecorEntryDrawer : PropertyDrawer
{
    private static readonly string[] Fields = { "prefab", "surface", "distribution", "amount", "count", "spacing", "jitter", "minimumSpacing", "edgePadding",
        "scaleRange", "flipChance", "seed", "followSlope", "surfaceOffset", "maximumSlope", "avoidWater" };
    private static bool Visible(SerializedProperty entry, string field)
    {
        if (field == "count") return entry.FindPropertyRelative("amount").enumValueIndex == (int)Decor.Amount.Count;
        if (field == "spacing") return entry.FindPropertyRelative("amount").enumValueIndex == (int)Decor.Amount.Spacing;
        if (field == "jitter") return entry.FindPropertyRelative("distribution").enumValueIndex == (int)Decor.Distribution.Jittered;
        return true;
    }
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float height = EditorGUIUtility.singleLineHeight;
        if (property.isExpanded)
            foreach (string field in Fields) if (Visible(property, field)) height += EditorGUI.GetPropertyHeight(property.FindPropertyRelative(field), true) + EditorGUIUtility.standardVerticalSpacing;
        return height;
    }
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);
        var prefab = property.FindPropertyRelative("prefab").objectReferenceValue;
        if (prefab != null) label = new GUIContent(prefab.name);
        position.height = EditorGUIUtility.singleLineHeight;
        property.isExpanded = EditorGUI.Foldout(position, property.isExpanded, label, true);
        if (property.isExpanded)
        {
            EditorGUI.indentLevel++;
            foreach (string field in Fields)
            {
                if (!Visible(property, field)) continue;
                var value = property.FindPropertyRelative(field);
                position.y += position.height + EditorGUIUtility.standardVerticalSpacing;
                position.height = EditorGUI.GetPropertyHeight(value, true);
                EditorGUI.PropertyField(position, value, true);
            }
            EditorGUI.indentLevel--;
        }
        EditorGUI.EndProperty();
    }
}
