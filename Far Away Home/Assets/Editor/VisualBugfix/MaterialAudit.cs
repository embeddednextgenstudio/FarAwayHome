using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;

namespace FarAwayHome.Editor.VisualBugfix
{
    public static class MaterialAudit
    {
        const string Report = "BUGFIX_MATERIAL_AUDIT.md";
        sealed class Entry
        {
            public string Path, Shader, Reason;
            public Material Material;
            public bool Editable => Path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsMainAsset(Material) ||
                Path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase) && AssetDatabase.IsSubAsset(Material);
        }

        [MenuItem("Tools/FAH Fix/1 Scan material shaders")]
        public static void Scan() => WriteReport(FindInvalid(), Report);

        [MenuItem("Tools/FAH Fix/1 Validate material shaders")]
        public static void Validate()
        {
            var invalid = FindInvalid();
            WriteReport(invalid, Report);
            if (invalid.Count != 0) throw new BuildFailedException($"{invalid.Count} invalid materials. See {Report}.");
            Debug.Log("FAH material validation passed.");
        }

        [MenuItem("Tools/FAH Fix/1 Repair material shaders")]
        public static void Repair()
        {
            var invalid = FindInvalid();
            if (!File.Exists("BUGFIX_MATERIAL_BEFORE.md")) WriteReport(invalid, "BUGFIX_MATERIAL_BEFORE.md");
            int repaired = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var e in invalid)
                {
                    if (!e.Editable) continue;
                    Convert(e.Material, e.Shader);
                    EditorUtility.SetDirty(e.Material);
                    AssetDatabase.SaveAssetIfDirty(e.Material);
                    repaired++;
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            WriteReport(FindInvalid(), Report);
            Debug.Log($"FAH repaired {repaired} writable materials. See {Report} for remaining importer-generated materials.");
        }

        [MenuItem("Tools/FAH Fix/1 Refine converted effects and foliage")]
        public static void RefineConvertedEffects()
        {
            string path = null;
            foreach (string line in File.ReadLines("BUGFIX_MATERIAL_BEFORE.md"))
            {
                if (line.StartsWith("- Asset: `")) path = line.Substring(10).TrimEnd('`');
                if (!line.StartsWith("- Shader: `") || string.IsNullOrEmpty(path) || !path.EndsWith(".mat",StringComparison.OrdinalIgnoreCase)) continue;
                string shader = line.Substring(11).TrimEnd('`');
                if (!(shader.StartsWith("Unlit/") || shader == "Projector/Multiply" || shader == "FX/Flare" || shader.Contains("Tree Creator Leaves"))) continue;
                var material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!material) continue;
                Convert(material, shader);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
            }
        }

        [MenuItem("Tools/FAH Fix/1 Restore legacy masked armor colors")]
        public static void RestoreMaskedColors()
        {
            string path=null;
            int repaired=0;
            foreach(string line in File.ReadLines("BUGFIX_MATERIAL_BEFORE.md"))
            {
                if(line.StartsWith("- Asset: `"))path=line.Substring(10).TrimEnd('`');
                if(!line.StartsWith("- Shader: `")||string.IsNullOrEmpty(path))continue;
                string shader=line.Substring(11).TrimEnd('`');
                if(shader is not ("AdvancedShader" or "Sci-Fi Space Station/PBR Basic"))continue;
                var material=AssetDatabase.LoadAssetAtPath<Material>(path);
                if(!material)continue;
                ConvertMasked(material,shader);
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
                repaired++;
            }
            Debug.Log($"Restored mask-based colors and PBR channels on {repaired} armor and rifle materials.");
        }

        static void ConvertMasked(Material material,string oldShader)
        {
            var shader=Resources.Load<Shader>("FAHMaskedCharacterLit");
            if(!shader||!shader.isSupported)throw new InvalidOperationException("Missing FAH masked character shader.");
            Undo.RecordObject(material,"Restore masked URP armor colors");
            // The original mask textures and color properties are retained in the material's saved data.
            material.shader=shader;
            material.shaderKeywords=Array.Empty<string>();
            material.SetFloat("_MaskMode",oldShader=="AdvancedShader"?0f:1f);
            material.SetColor("_BaseColor",Color.white);
            if(oldShader=="Sci-Fi Space Station/PBR Basic" && !material.GetTexture("_MainTex") && material.GetTexture("_BaseMap"))
            {
                // Some imported rifles already have their albedo saved in the URP slot.
                material.SetTexture("_MainTex",material.GetTexture("_BaseMap"));
                material.SetTextureScale("_MainTex",material.GetTextureScale("_BaseMap"));
                material.SetTextureOffset("_MainTex",material.GetTextureOffset("_BaseMap"));
            }
            material.SetOverrideTag("RenderType","Opaque");
            material.renderQueue=(int)RenderQueue.Geometry;
        }

        static List<Entry> FindInvalid()
        {
            var entries = new List<Entry>();
            foreach (var path in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
            foreach (var material in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                var shader = material.shader;
                string name = shader ? shader.name : "Missing";
                string pipeline = material.GetTag("RenderPipeline", false, "");
                string reason = !shader || name == "Hidden/InternalErrorShader" ? "Missing/error shader" :
                    !shader.isSupported ? "Unsupported shader" :
                    name.IndexOf("HDRP", StringComparison.OrdinalIgnoreCase) >= 0 ? "HDRP shader" :
                    pipeline == "UniversalPipeline" || pipeline == "UniversalRenderPipeline" || CompatibleSpecialShader(name) ? null : "No URP pipeline tag";
                if (reason != null) entries.Add(new Entry { Path = path, Material = material, Shader = name, Reason = reason });
            }
            return entries.OrderBy(e => e.Path).ThenBy(e => e.Material.name).ToList();
        }

        // These are pipeline-independent sky, text and texture-compositing passes, not surface shaders.
        static bool CompatibleSpecialShader(string name) => name.StartsWith("Skybox/", StringComparison.Ordinal) ||
            name.StartsWith("TextMeshPro/", StringComparison.Ordinal) || name.StartsWith("GUI/", StringComparison.Ordinal) ||
            name == "UMA/Atlas/AtlasShaderNew" || name == "FarAwayHome/MarsSoftCloud" ||
            name == "FarAwayHome/Companion Hologram" || name == "FarAwayHome/Omitted Submesh";

        static void WriteReport(List<Entry> invalid, string report)
        {
            var usage = invalid.Select(e => e.Path).Distinct().ToDictionary(p => p, p => new List<string>());
            var containers = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }).Concat(AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
                .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
            foreach (string container in containers)
            foreach (string dependency in AssetDatabase.GetDependencies(container, true))
                if (usage.TryGetValue(dependency, out var references)) references.Add(container);
            var output = new StringBuilder("# Material shader audit\n\n");
            output.AppendLine($"Invalid materials: {invalid.Count}. Scene/prefab containers checked: {containers.Length}.");
            foreach (var e in invalid)
            {
                output.AppendLine($"\n## {e.Material.name}\n- Asset: `{e.Path}`\n- Shader: `{e.Shader}`\n- Finding: {e.Reason}\n- Editable native material: {e.Editable}");
                foreach (string path in usage[e.Path]) output.AppendLine($"- Scene/prefab dependency: `{path}`");
                if (usage[e.Path].Count == 0) output.AppendLine("- No scene/prefab dependency found (may be loaded by code).");
            }
            File.WriteAllText(report, output.ToString());
            Debug.Log($"FAH material audit wrote {report} ({invalid.Count} findings).");
        }

        static void Convert(Material material, string oldShader)
        {
            if(oldShader is "AdvancedShader" or "Sci-Fi Space Station/PBR Basic")
            {
                ConvertMasked(material,oldShader);
                return;
            }
            var source = new SerializedObject(material);
            var textures = source.FindProperty("m_SavedProperties.m_TexEnvs");
            var colors = source.FindProperty("m_SavedProperties.m_Colors");
            var floats = source.FindProperty("m_SavedProperties.m_Floats");
            var maps = new Dictionary<string, (Texture texture, Vector2 scale, Vector2 offset)>();
            var tints = new Dictionary<string, Color>();
            var numbers = new Dictionary<string, float>();
            for (int i = 0; i < textures.arraySize; i++)
            {
                var pair = textures.GetArrayElementAtIndex(i);
                var value = pair.FindPropertyRelative("second");
                maps[pair.FindPropertyRelative("first").stringValue] = ((Texture)value.FindPropertyRelative("m_Texture").objectReferenceValue,
                    value.FindPropertyRelative("m_Scale").vector2Value, value.FindPropertyRelative("m_Offset").vector2Value);
            }
            for (int i = 0; i < colors.arraySize; i++)
            {
                var pair = colors.GetArrayElementAtIndex(i);
                tints[pair.FindPropertyRelative("first").stringValue] = pair.FindPropertyRelative("second").colorValue;
            }
            for (int i = 0; i < floats.arraySize; i++)
            {
                var pair = floats.GetArrayElementAtIndex(i);
                numbers[pair.FindPropertyRelative("first").stringValue] = pair.FindPropertyRelative("second").floatValue;
            }
            bool particle = oldShader.Contains("Particles/") || oldShader.StartsWith("VolumetricLine/", StringComparison.Ordinal) || oldShader == "FX/Flare";
            bool unlit = oldShader.StartsWith("Unlit/", StringComparison.Ordinal) || oldShader == "Projector/Multiply";
            bool additive = oldShader.Contains("Additive") || oldShader == "FX/Flare";
            bool foliage = oldShader.Contains("Tree Creator Leaves");
            bool alpha = additive || oldShader.Contains("Transparent") || oldShader.Contains("Alpha Blended") || oldShader == "Projector/Multiply" || numbers.GetValueOrDefault("_SurfaceType") > .5f || numbers.GetValueOrDefault("_Mode") >= 2;
            bool cutout = foliage || oldShader.Contains("Cutout") || numbers.GetValueOrDefault("_Mode") == 1 || numbers.GetValueOrDefault("_AlphaCutoffEnable") > .5f;
            string targetName = oldShader.Contains("TMP_SDF-HDRP") ? "TextMeshPro/SRP/TMP_SDF-URP Unlit" : particle ? "Universal Render Pipeline/Particles/Unlit" : unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit";
            var target = Shader.Find(targetName);
            if (!target || !target.isSupported) throw new InvalidOperationException("Missing target shader: " + targetName);
            if (targetName.StartsWith("TextMeshPro/", StringComparison.Ordinal)) { material.shader = target; return; }
            Undo.RecordObject(material, "Repair URP material");
            material.shader = target;
            material.shaderKeywords = Array.Empty<string>();
            void CopyMap(string property, params string[] aliases)
            {
                if (!material.HasProperty(property)) return;
                foreach (string alias in aliases)
                    if (maps.TryGetValue(alias, out var map) && map.texture)
                    {
                        material.SetTexture(property,map.texture);
                        material.SetTextureScale(property,map.scale);
                        material.SetTextureOffset(property,map.offset);
                        return;
                    }
            }
            Color Tint(Color fallback, params string[] aliases)
            {
                foreach (string alias in aliases) if (tints.TryGetValue(alias, out var color)) return color;
                return fallback;
            }
            void Set(string property, float value) { if (material.HasProperty(property)) material.SetFloat(property,value); }
            CopyMap("_BaseMap", "_BaseMap", "_BaseColorMap", "_MainTex", "_DiffuseTex", "_Albedo", "_ShadowTex");
            CopyMap("_BumpMap", "_BumpMap", "_NormalMap", "_NormalTex");
            CopyMap("_MetallicGlossMap", "_MetallicGlossMap", "_MaskMap");
            CopyMap("_OcclusionMap", "_OcclusionMap");
            CopyMap("_EmissionMap", "_EmissionMap", "_EmissiveColorMap");
            material.SetColor("_BaseColor",Tint(Color.white,"_BaseColor","_Color","_TintColor"));
            if (material.HasProperty("_EmissionColor"))
            {
                Color emission = Tint(Color.black,"_EmissionColor","_EmissiveColor");
                material.SetColor("_EmissionColor",emission);
                if (emission.maxColorComponent > .001f || material.GetTexture("_EmissionMap")) material.EnableKeyword("_EMISSION");
            }
            Set("_BumpScale", numbers.GetValueOrDefault("_BumpScale",numbers.GetValueOrDefault("_NormalScale",1f)));
            Set("_Smoothness", numbers.GetValueOrDefault("_Smoothness",numbers.GetValueOrDefault("_Glossiness",.35f)));
            Set("_Metallic", numbers.GetValueOrDefault("_Metallic",0f));
            Set("_Cutoff",numbers.GetValueOrDefault("_Cutoff",numbers.GetValueOrDefault("_AlphaCutoff",.5f)));
            Set("_AlphaClip",cutout ? 1f : 0f);
            Set("_Surface",alpha ? 1f : 0f); Set("_Blend",additive ? 2f : 0f);
            Set("_SrcBlend",alpha ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            Set("_DstBlend",additive ? (float)BlendMode.One : alpha ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            Set("_ZWrite",alpha ? 0f : 1f);
            Set("_Cull",foliage || oldShader.Contains("Double-sided") || oldShader.Contains("DoubleSided") ? 0f : numbers.GetValueOrDefault("_Cull",2f));
            material.SetOverrideTag("RenderType",alpha ? "Transparent" : cutout ? "TransparentCutout" : "Opaque");
            material.renderQueue=alpha ? (int)RenderQueue.Transparent : cutout ? (int)RenderQueue.AlphaTest : (int)RenderQueue.Geometry;
            if(alpha) material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if(cutout) material.EnableKeyword("_ALPHATEST_ON");
            if(material.HasProperty("_BumpMap") && material.GetTexture("_BumpMap"))material.EnableKeyword("_NORMALMAP");
            if(material.HasProperty("_MetallicGlossMap") && material.GetTexture("_MetallicGlossMap"))material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.SetShaderPassEnabled("ShadowCaster",!alpha);
        }
    }
}
