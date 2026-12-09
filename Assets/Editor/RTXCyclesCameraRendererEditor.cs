using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RTXCyclesCameraRenderer))]
public class RTXCyclesCameraRendererEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space(8);

        RTXCyclesCameraRenderer renderer = (RTXCyclesCameraRenderer)target;
        if (GUILayout.Button("Render Cycles Picture (PNG)", GUILayout.Height(32)))
        {
            renderer.RenderOnePicture();
        }

        EditorGUILayout.Space(4);
        if (GUILayout.Button("Render Cycles Video (MP4)", GUILayout.Height(32)))
        {
            renderer.RenderMP4();
        }
    }
}
