using System.Linq;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace FarAwayHome.EditorTools
{
    [InitializeOnLoad]
    public static class WorldCinematicAtmospherePreview
    {
        const string EnabledKey = "FAH.WorldCinematicAtmosphere.Preview";

        static WorldCinematicAtmospherePreview()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            AssemblyReloadEvents.beforeAssemblyReload += ClearPreview;
            EditorApplication.delayCall += RestorePreview;
        }

        [MenuItem("Tools/Far Away Home/World/Preview Whole-Game Atmosphere")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            var scene = SceneManager.GetActiveScene();
            ClearPreview();
            if (WorldCinematicAtmosphere.Create(scene, true) == null)
            {
                SessionState.SetBool(EnabledKey, false);
                Debug.LogWarning("Open a supported Far Away Home gameplay scene to preview its atmosphere.");
                return;
            }

            SessionState.SetBool(EnabledKey, true);
            SceneView.RepaintAll();
        }

        [MenuItem("Tools/Far Away Home/World/Remove Whole-Game Atmosphere Preview")]
        public static void Remove()
        {
            SessionState.SetBool(EnabledKey, false);
            ClearPreview();
            SceneView.RepaintAll();
        }

        static void ClearPreview()
        {
            foreach (var preview in Resources.FindObjectsOfTypeAll<WorldCinematicAtmosphere>().Where(p => p.IsEditorPreview))
                preview.RemoveEditorPreview();
        }

        static void RestorePreview()
        {
            if (SessionState.GetBool(EnabledKey, false) && !EditorApplication.isPlayingOrWillChangePlaymode)
                Apply();
        }

        static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode) ClearPreview();
            if (state == PlayModeStateChange.EnteredEditMode) EditorApplication.delayCall += RestorePreview;
        }
    }
}
