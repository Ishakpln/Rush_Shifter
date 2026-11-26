using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DynamicWater))]
public sealed class DynamicWaterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Resize the Box Collider 2D with Edit Collider to set the water rectangle. Its top is the resting surface. Keep the object horizontal; position and X/Y scale are supported. Place it over a terrain basin: sorting order -1 lets terrain hide the rectangular sides and bottom.", MessageType.Info);
        var water = (DynamicWater)target;
        using (new EditorGUI.DisabledScope(!Application.IsPlaying(water.gameObject)))
        {
            if (GUILayout.Button("Test Splash")) water.Splash(water.SurfaceCenter, -4f, 1f);
            if (GUILayout.Button("Settle Surface")) water.ResetWaves();
        }
    }
}
