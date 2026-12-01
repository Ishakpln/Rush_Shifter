using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(DynamicWater))]
public sealed class DynamicWaterEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("Resize the Box Collider 2D with Edit Collider to set the water rectangle. Its top is the resting surface. Keep the object horizontal; position and X/Y scale are supported. Water renders above objects and below Terrain, so the basin hides its rectangular sides and bottom.", MessageType.Info);
        EditorGUILayout.HelpBox("Water gradually darkens and becomes less transparent below the waves. Depth Tint Distance sets how soon the deep color appears; Depth Opacity controls how quickly objects become hidden. Surface/Deep Color alpha sets base clarity. Depth is measured in world units, independently of the collider's total depth.", MessageType.Info);
        var water = (DynamicWater)target;
        using (new EditorGUI.DisabledScope(!Application.IsPlaying(water.gameObject)))
        {
            if (GUILayout.Button("Test Splash")) water.Splash(water.SurfaceCenter, -4f, 1f);
            if (GUILayout.Button("Settle Surface")) water.ResetWaves();
        }
    }
}
