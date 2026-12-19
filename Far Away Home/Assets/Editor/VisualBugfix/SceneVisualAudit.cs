using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace FarAwayHome.Editor.VisualBugfix
{
    public static class SceneVisualAudit
    {
        [MenuItem("Tools/FAH Fix/2 Audit prison lighting and volumes")]
        public static void Prison()
        {
            var report = new StringBuilder("# Prison lighting and color audit\n\n");
            WithScene("Assets/OrbitalPrison/OrbitalPrison.unity",scene=>
            {
                foreach (var root in scene.GetRootGameObjects())
                {
                    foreach (var light in root.GetComponentsInChildren<Light>(true))
                        report.AppendLine($"- Light `{ObjectPath(light.transform)}`: {light.color}, intensity {light.intensity}, range {light.range}, enabled {light.enabled}");
                    foreach (var volume in root.GetComponentsInChildren<Volume>(true))
                    {
                        report.AppendLine($"- Volume `{ObjectPath(volume.transform)}`: weight {volume.weight}, priority {volume.priority}");
                        if(volume.sharedProfile) AppendProfile(report,volume.sharedProfile);
                    }
                    foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    foreach (var material in renderer.sharedMaterials)
                        if (material && material.HasProperty("_EmissionColor") && material.GetColor("_EmissionColor").maxColorComponent>.01f)
                            report.AppendLine($"- Emissive `{ObjectPath(renderer.transform)}`: `{AssetDatabase.GetAssetPath(material)}` {material.GetColor("_EmissionColor")}");
                }
            });
            report.AppendLine("\n## Runtime-generated color sources\n- `OrbitalPrisonWalkthrough.Encounters.RaisePrisonAlarm`: old camera-mounted review light RGB (.40,1,.59), intensity 4.2, range 25; corrected to (.72,.86,1), 1.65, 14.\n- `PlayKaiScan`: green scan confirmation light and green beam switched to cyan; green remains on small access lamps/keycards.\n- `OrbitalPrisonWalkthrough.Presentation.TickPrisonGuidance`: green deck emission (.12,.85,.55), replaced by cyan (.12,.72,1).\n- `IndustrialArtDirection`: prison white-balance tint -2 replaced with 0; its global color filter is (.97,.99,1).\n- `FarAwayHomeRealHands.RepairUnsupportedMaterials`: only URP lit materials may pass through; other source shaders become URP/Lit.");
            File.WriteAllText("BUGFIX_PRISON_LIGHTING.md",report.ToString());
            Debug.Log("Prison lighting audit written.");
        }

        static void AppendProfile(StringBuilder report, VolumeProfile profile)
        {
            foreach(var component in profile.components)
            {
                string type=component.GetType().Name;
                if (!(type.Contains("Fog") || type.Contains("ColorAdjustments") || type.Contains("SplitToning") || type.Contains("LiftGammaGain") || type.Contains("WhiteBalance") || type.Contains("Bloom"))) continue;
                report.AppendLine($"  - {type}, active {component.active}");
                var iterator=new SerializedObject(component).GetIterator();
                while(iterator.NextVisible(true))
                {
                    if(!iterator.propertyPath.EndsWith(".m_Value"))continue;
                    string value=iterator.propertyType switch
                    {
                        SerializedPropertyType.Color=>iterator.colorValue.ToString(),
                        SerializedPropertyType.Float=>iterator.floatValue.ToString(),
                        SerializedPropertyType.Vector4=>iterator.vector4Value.ToString(),
                        SerializedPropertyType.Vector3=>iterator.vector3Value.ToString(),
                        _=>iterator.propertyType.ToString()
                    };
                    report.AppendLine($"    - {iterator.propertyPath}: {value}");
                }
            }
        }

        [MenuItem("Tools/FAH Fix/6 Audit city cameras and buildings")]
        public static void City()
        {
            var report = new StringBuilder("# City camera and building geometry audit\n\n");
            int checkedBuildings=0,tilted=0;
            void Inspect(Transform t,string asset)
            {
                if(!BuildingName(t.name))return;
                checkedBuildings++;
                float tilt=Vector3.Angle(t.up,Vector3.up);
                var scale=t.lossyScale;
                bool nonuniform=Mathf.Abs(Mathf.Abs(scale.x)-Mathf.Abs(scale.y))>.001f || Mathf.Abs(Mathf.Abs(scale.z)-Mathf.Abs(scale.y))>.001f;
                if(tilt>.1f)tilted++;
                if(tilt>.1f || nonuniform || scale.x*scale.y*scale.z<0) report.AppendLine($"- `{asset}` / `{ObjectPath(t)}`: world tilt {tilt:F2}°, rotation {t.eulerAngles}, local scale {t.localScale}, world scale {scale}");
            }
            WithScene("Assets/Main_Scene.unity",scene=>
            {
                foreach(var root in scene.GetRootGameObjects())
                {
                    foreach(var camera in root.GetComponentsInChildren<Camera>(true))
                    {
                        Vector3 horizon=Vector3.ProjectOnPlane(Vector3.up,camera.transform.forward);
                        float roll=horizon.sqrMagnitude>.0001f?Vector3.SignedAngle(horizon,camera.transform.up,camera.transform.forward):0f;
                        report.AppendLine($"- Camera `{ObjectPath(camera.transform)}`: vertical FOV {camera.fieldOfView:F1}°, roll {roll:F2}°, rotation {camera.transform.eulerAngles}");
                    }
                    foreach(var t in root.GetComponentsInChildren<Transform>(true))Inspect(t,scene.path);
                }
            });
            foreach(var path in AssetDatabase.FindAssets("t:Prefab",new[]{"Assets"}).Select(AssetDatabase.GUIDToAssetPath))
            {
                var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if(prefab && BuildingName(prefab.name)) Inspect(prefab.transform,path);
            }
            report.Insert(0,$"Buildings inspected: {checkedBuildings}; near/nonvertical roots flagged: {tilted}.\n\n");
            File.WriteAllText("BUGFIX_CAMERA_GEOMETRY.md",report.ToString());
            Debug.Log($"City geometry audit inspected {checkedBuildings} buildings, {tilted} tilted candidates.");
        }

        static bool BuildingName(string name) => name.Contains("Building",StringComparison.OrdinalIgnoreCase) || name.Contains("Tower",StringComparison.OrdinalIgnoreCase) || name.Contains("Skyscraper",StringComparison.OrdinalIgnoreCase);
        static string ObjectPath(Transform t)=> t.parent?ObjectPath(t.parent)+"/"+t.name:t.name;
        static void WithScene(string path,Action<Scene> action)
        {
            var scene=SceneManager.GetSceneByPath(path);
            if(scene.IsValid()&&scene.isLoaded){action(scene);return;}
            scene=EditorSceneManager.OpenPreviewScene(path);
            try{action(scene);}finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
