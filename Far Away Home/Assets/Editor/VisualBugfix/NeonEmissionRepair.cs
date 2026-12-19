using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FarAwayHome.Editor.VisualBugfix
{
    public static class NeonEmissionRepair
    {
        [MenuItem("Tools/FAH Fix/5 Repair city and prison HDR emission")]
        public static void Repair()
        {
            var report=new StringBuilder("# City and prison HDR emission\n\n");
            var dependencies=AssetDatabase.GetDependencies(new[]{"Assets/Main_Scene.unity","Assets/OrbitalPrison/OrbitalPrison.unity"},true);
            int changed=0;
            foreach(var path in dependencies.Where(p=>p.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)))
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material || !material.HasProperty("_EmissionColor"))continue;
                bool neon=material.name.Contains("Neon",StringComparison.OrdinalIgnoreCase);
                bool fixture=path.StartsWith("Assets/OrbitalPrison/",StringComparison.Ordinal) && material.name.Contains("fixture",StringComparison.OrdinalIgnoreCase);
                if(!neon&&!fixture)continue;
                Color original=material.GetColor("_EmissionColor");
                float peak=original.maxColorComponent;
                if(peak<=.01f || peak>=2.6f || original.g>original.r*1.35f&&original.g>original.b*1.35f)continue;
                Color boosted=original*(2.6f/peak);boosted.a=original.a;
                Undo.RecordObject(material,"Boost HDR neon emission");
                material.SetColor("_EmissionColor",boosted);
                material.EnableKeyword("_EMISSION");
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
                report.AppendLine($"- `{path}`: {original} → {boosted}");
                changed++;
            }
            File.WriteAllText("BUGFIX_NEON_EMISSION.md",report.ToString());
            Debug.Log($"FAH HDR emission repaired {changed} materials.");
        }
    }
}
