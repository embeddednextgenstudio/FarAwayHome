using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace FarAwayHome.Editor.VisualBugfix
{
    public static class FabricRepair
    {
        const string Wardrobe = "Assets/FPS/Animations/CompanionDesigner/Imported Models";
        const string DetailTexture = "Assets/Brick Project Studio/Apartment Kit/Common/Textures/Surface/Fabric_01_N.png";
        public const float DetailTiling = 24f;

        [MenuItem("Tools/FAH Fix/3 Audit and repair fabric")]
        public static void Repair()
        {
            var detail = AssetDatabase.LoadAssetAtPath<Texture2D>(DetailTexture);
            if (!detail) throw new InvalidOperationException("Missing fine fabric normal map: " + DetailTexture);
            var materials = AssetDatabase.FindAssets("t:Material",new[]{Wardrobe}).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => Path.GetFileName(path).StartsWith("Adventures_woman_") && !path.Contains("Hair") ||
                    Path.GetFileName(path).StartsWith("Adventurer ") && path.Contains(" Top "))
                .Concat(new[]{"Assets/Bandit/Mesh/Materials/BanJacketMtl.mat"})
                .Select(AssetDatabase.LoadAssetAtPath<Material>).Where(m=>m && m.HasProperty("_BumpScale")).Distinct().ToArray();
            var report = new StringBuilder("# Fabric audit and repair\n\n");
            report.AppendLine("Fine fabric detail normal: `"+DetailTexture+"`. Original base texture atlas UVs are retained to preserve seams and trim.");
            foreach (var m in materials)
            {
                string normalPath = AssetDatabase.GetAssetPath(m.GetTexture("_BumpMap"));
                if (string.IsNullOrEmpty(normalPath))
                {
                    var reference = Regex.Match(File.ReadAllText(AssetDatabase.GetAssetPath(m)), @"- _BumpMap:\s*\r?\n\s*m_Texture: \{fileID: \d+, guid: ([a-f0-9]+)");
                    normalPath = reference.Success ? "Unresolved normal GUID " + reference.Groups[1].Value : "No base normal";
                }
                float strength = m.GetFloat("_BumpScale");
                Vector2 scale = m.GetTextureScale("_BumpMap");
                report.AppendLine($"- `{AssetDatabase.GetAssetPath(m)}`: original normal `{normalPath}`, strength {strength}, UV {scale}; now strength 0.22, detail tiling {DetailTiling}, detail normal strength 0.18.");
                Undo.RecordObject(m,"Repair fabric detail");
                if (!m.GetTexture("_BumpMap"))
                {
                    // The imported atlas reference is unresolved, so use a neutral base normal
                    // and the fine detail normal below instead of retaining a broken reference.
                    m.SetTexture("_BumpMap",null);
                    m.DisableKeyword("_NORMALMAP");
                }
                m.SetFloat("_BumpScale",.22f);
                m.SetFloat("_Smoothness",.28f);
                if (m.HasProperty("_DetailNormalMap"))
                {
                    m.SetTexture("_DetailNormalMap",detail);
                    m.SetTextureScale("_DetailNormalMap",Vector2.one*DetailTiling);
                    // URP Lit's detail normal UV is taken from the detail albedo transform.
                    m.SetTextureScale("_DetailAlbedoMap",Vector2.one*DetailTiling);
                    m.SetFloat("_DetailAlbedoMapScale",0f);
                    m.SetFloat("_DetailNormalMapScale",.18f);
                    m.DisableKeyword("_DETAIL_MULX2");
                    m.EnableKeyword("_DETAIL_SCALED");
                }
                EditorUtility.SetDirty(m);
                AssetDatabase.SaveAssetIfDirty(m);
            }
            if (!File.Exists("BUGFIX_FABRIC_AUDIT.md")) File.WriteAllText("BUGFIX_FABRIC_AUDIT.md",report.ToString());
            Debug.Log($"FAH fabric repaired {materials.Length} materials.");
        }
    }
}
