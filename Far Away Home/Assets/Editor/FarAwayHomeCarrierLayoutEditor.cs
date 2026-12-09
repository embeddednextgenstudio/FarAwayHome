using System.Collections.Generic;
using System.IO;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class FarAwayHomeCarrierLayoutEditor : EditorWindow
{
    const string ShipScenePath = "Assets/ShipInterior.unity";
    const string LayoutPath = "Assets/Resources/" + CarrierSuiteLayout.ResourceName + ".json";
    Transform preview;
    CarrierSuiteLayout.Layout defaults;

    [MenuItem("Far Away Home/Creative/Private Suite Layout")]
    static void Open()
    {
        var window = GetWindow<FarAwayHomeCarrierLayoutEditor>("Private Suite Layout");
        var scene = SceneManager.GetSceneByPath(ShipScenePath);
        if (!window.preview && scene.isLoaded && !EditorApplication.isPlayingOrWillChangePlaymode)
            window.ShowPreview(scene);
    }

    void OnEnable() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

    void OnDisable()
    {
        EditorApplication.playModeStateChanged -= OnPlayModeChanged;
        ClosePreview();
    }

    void OnPlayModeChanged(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) ClosePreview();
    }

    void OnGUI()
    {
        var scene = SceneManager.GetSceneByPath(ShipScenePath);
        using (new EditorGUI.DisabledScope(!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (!preview)
            {
                if (GUILayout.Button("Show private suite in Scene view")) ShowPreview(scene);
            }
            else
            {
                EditorGUILayout.HelpBox("Move, rotate, or scale existing props in the preview hierarchy. Save Layout applies those transforms to the game.", MessageType.Info);
                if (GUILayout.Button("Select en-suite toilet")) FocusToilet();
                if (GUILayout.Button("Save Layout")) SaveLayout();
                if (GUILayout.Button("Close Preview")) ClosePreview();
            }
        }
        if (!scene.isLoaded) EditorGUILayout.LabelField("Open ShipInterior to start.");
    }

    void ShowPreview(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name != "Ship Interior") continue;
            preview = CarrierSuiteLayout.BuildEditorPreview(root.transform);
            if (!preview) return;
            preview.name = "Captain’s quarters (layout preview)";
            foreach (var child in preview.GetComponentsInChildren<Transform>(true))
                child.gameObject.hideFlags |= HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
            defaults = CarrierSuiteLayout.Capture(preview);
            CarrierSuiteLayout.Apply(preview, CarrierSuiteLayout.ReadSaved());
            Selection.activeTransform = preview;
            SceneView.lastActiveSceneView?.FrameSelected();
            return;
        }
    }

    void FocusToilet()
    {
        var toilet = preview.Find("En suite vacuum toilet");
        if (!toilet) return;
        Selection.activeTransform = toilet;
        var view = SceneView.lastActiveSceneView;
        if (view)
            view.LookAt(toilet.position + preview.up * .5f,
                Quaternion.LookRotation(preview.TransformDirection(new Vector3(-1f, -.26f, -.32f))), 2.2f);
    }

    void SaveLayout()
    {
        var original = new Dictionary<string, CarrierSuiteLayout.Prop>();
        foreach (var item in defaults.props) original[item.key] = item;
        var current = CarrierSuiteLayout.Capture(preview);
        current.props.RemoveAll(item => !original.TryGetValue(item.key, out var baseline) ||
            ((item.position - baseline.position).sqrMagnitude < .00000001f &&
             Quaternion.Angle(item.rotation, baseline.rotation) < .001f &&
             (item.scale - baseline.scale).sqrMagnitude < .00000001f));
        Directory.CreateDirectory("Assets/Resources");
        File.WriteAllText(LayoutPath, JsonUtility.ToJson(current, true));
        AssetDatabase.ImportAsset(LayoutPath);
        ShowNotification(new GUIContent("Private suite layout saved"));
    }

    void ClosePreview()
    {
        if (preview) DestroyImmediate(preview.gameObject);
        preview = null;
        defaults = null;
    }
}
