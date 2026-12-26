#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(LevelGenerator))]
public class LevelGeneratorEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var gen = (LevelGenerator)target;

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Level Generation / Debug", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Regenerate", GUILayout.Height(28)))
                gen.GenerateLevel();

            if (GUILayout.Button("Regenerate (Debug)", GUILayout.Height(28)))
                gen.GenerateDebugLevel();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Debug Layout Only"))
                gen.GenerateDebugLayoutOnly();

            if (GUILayout.Button("Spawn Markers Only"))
                gen.DebugSpawnMarkersOnly();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Clear Level"))
                gen.ClearLevel();

            if (GUILayout.Button("Log Placement Diagnostics"))
                gen.LogPlacementDiagnostics();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Log Prefab Pivot/Size Checks"))
                gen.LogPrefabDiagnostics();
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox(
            "Regenerate works in Edit and Play mode.\n" +
            "• Regenerate (Debug): spawns prefabs + colored cell/anchor/pivot markers.\n" +
            "• Debug Layout Only: clears level and spawns ONLY markers (no prefabs), " +
            "so you can see where the code thinks cells/centers/pivots are.\n" +
            "• Enable Scene view Gizmos to see expected cells and actual renderer bounds.\n" +
            "• 'Log Prefab Pivot/Size Checks' compares each prefab's actual mesh bounds " +
            "against its assumed footprint and pivot offset, and suggests corrected PivotOffset values.",
            MessageType.Info);

        if (GUILayout.Button("Repaint Scene View"))
            SceneView.RepaintAll();
    }
}
#endif
