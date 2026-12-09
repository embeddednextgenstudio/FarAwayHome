using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FarAwayHomePropPlacement : EditorWindow
{
    GameObject prefab;
    Transform parent;
    bool placing;
    float yaw;

    [MenuItem("Far Away Home/Creative/Prop Placement")]
    static void Open() => GetWindow<FarAwayHomePropPlacement>("Prop Placement");

    void OnEnable() => SceneView.duringSceneGui += DrawScenePlacement;

    void OnDisable()
    {
        SceneView.duringSceneGui -= DrawScenePlacement;
        SceneView.RepaintAll();
    }

    void OnGUI()
    {
        prefab = (GameObject)EditorGUILayout.ObjectField("Prop prefab", prefab, typeof(GameObject), false);
        parent = (Transform)EditorGUILayout.ObjectField("Parent (optional)", parent, typeof(Transform), true);
        yaw = EditorGUILayout.FloatField("Starting yaw", yaw);

        bool valid = prefab && PrefabUtility.IsPartOfPrefabAsset(prefab) &&
            (!parent || parent.gameObject.scene.IsValid());
        using (new EditorGUI.DisabledScope(!valid || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button(placing ? "Finish placing" : "Place in Scene view"))
            {
                placing = !placing;
                SceneView.RepaintAll();
            }
        }

        if (placing)
            EditorGUILayout.HelpBox("Click a surface to place the prop. Esc ends placement.", MessageType.Info);
        EditorGUILayout.LabelField("Select a prop and use W to move or E to rotate.");
    }

    void DrawScenePlacement(SceneView view)
    {
        if (!placing || !prefab || !PrefabUtility.IsPartOfPrefabAsset(prefab) ||
            EditorApplication.isPlayingOrWillChangePlaymode) return;

        var input = Event.current;
        if (input.type == EventType.KeyDown && input.keyCode == KeyCode.Escape)
        {
            placing = false;
            input.Use();
            Repaint();
            view.Repaint();
            return;
        }

        if (input.alt) return;
        if (input.type == EventType.Layout)
            HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));

        var ray = HandleUtility.GUIPointToWorldRay(input.mousePosition);
        bool hasSurface = Physics.Raycast(ray, out var hit, float.PositiveInfinity,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        var scene = parent ? parent.gameObject.scene :
            hasSurface ? hit.collider.gameObject.scene : SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        Vector3 position;
        Vector3 normal = Vector3.up;
        if (hasSurface)
        {
            position = hit.point;
            normal = hit.normal;
        }
        else
        {
            float height = parent ? parent.position.y : 0f;
            if (!new Plane(Vector3.up, Vector3.up * height).Raycast(ray, out float distance)) return;
            position = ray.GetPoint(distance);
        }

        if (input.type == EventType.MouseMove) view.Repaint();
        if (input.type == EventType.Repaint)
        {
            using (new Handles.DrawingScope(new Color(.2f, .9f, .85f)))
                Handles.DrawWireDisc(position, normal, HandleUtility.GetHandleSize(position) * .17f);
        }

        if (input.type != EventType.MouseDown || input.button != 0) return;
        if (PrefabUtility.InstantiatePrefab(prefab, scene) is not GameObject prop) return;

        Undo.RegisterCreatedObjectUndo(prop, "Place prop");
        if (parent) Undo.SetTransformParent(prop.transform, parent, "Parent prop");
        Undo.RecordObject(prop.transform, "Place prop");
        prop.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        PrefabUtility.RecordPrefabInstancePropertyModifications(prop.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = prop;
        input.Use();
    }
}
