using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // One source of truth for Captain Maximus: black hair and beard, dark jacket.
    // See Docs/Maximus appearance.docx.
    [DefaultExecutionOrder(1050)]
    internal sealed class MaximusLook : MonoBehaviour
    {
        const string HairShader = "Shader Graphs/UMA3_HairShader_URP";
        const string JacketMaterial = "male_jacket_hive";
        // Metres the jacket is pushed outward so the body no longer shows through under the arms.
        const float JacketInflate = .008f;

        readonly Dictionary<SkinnedMeshRenderer, Mesh> fitted = new();
        readonly Dictionary<Material, Material> repairedHair = new();
        MaterialPropertyBlock block;
        float nextRefresh;

        // Lets other characters' portrait lights keep off his face.
        internal static readonly List<MaximusLook> Active = new();
        void OnEnable() => Active.Add(this);
        void OnDisable() => Active.Remove(this);

        internal static void Attach(GameObject actor)
        {
            if (!actor) return;
            var look = actor.GetComponent<MaximusLook>();
            if (!look) look = actor.AddComponent<MaximusLook>();
            // Cinematic setup disables non-UMA scripts, so switch this one back on.
            look.enabled = true;
            look.nextRefresh = 0f;
        }

        // UMA builds characters asynchronously and can rebuild them, so keep checking.
        void LateUpdate()
        {
            if (Time.unscaledTime < nextRefresh) return;
            nextRefresh = Time.unscaledTime + .25f;
            block ??= new MaterialPropertyBlock();
            bool chase = gameObject.name == "Maximus Third Person Visual";
            foreach (var skin in GetComponentsInChildren<Renderer>(true))
            {
                if (!(skin is SkinnedMeshRenderer) && !(skin is MeshRenderer)) continue;
                var materials = skin.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    var material = materials[i];
                    if (!material) continue;
                    // Keep what other scripts set; only override the colours.
                    skin.GetPropertyBlock(block, i);
                    string shaderName = material.shader ? material.shader.name : "";
                    string label = (material.name + " " + shaderName + " " + skin.name).ToLowerInvariant();
                    bool hair = shaderName == HairShader || label.Contains("hair") ||
                        label.Contains("beard") || label.Contains("brow") || label.Contains("mustache") ||
                        label.Contains("moustache");
                    if (hair)
                    {
                        // The chase camera renders the generated UMA hair passes with a different
                        // lighting setup. Use the same cutout finish for scalp, brows and beard.
                        if ((chase || !material.shader || !material.shader.isSupported ||
                            shaderName == "Hidden/InternalErrorShader") && !repairedHair.ContainsValue(material))
                        {
                            if (!repairedHair.TryGetValue(material, out var replacement))
                            {
                                var lit = Shader.Find("Universal Render Pipeline/Lit");
                                if (!lit) continue;
                                replacement = new Material(lit) { name = material.name + " · hair" };
                                CopyHairTexture(material, replacement);
                                replacement.SetFloat("_SpecularHighlights", 0f);
                                replacement.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                                replacement.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
                                replacement.SetFloat("_AlphaClip", 1f);
                                replacement.EnableKeyword("_ALPHATEST_ON");
                                replacement.SetFloat("_Cutoff", .3f);
                                replacement.SetFloat("_Cull", 0f);
                                replacement.SetOverrideTag("RenderType", "TransparentCutout");
                                replacement.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
                                repairedHair.Add(material, replacement);
                            }
                            materials[i] = replacement;
                            skin.sharedMaterials = materials;
                        }
                        block.SetFloat("_Smoothness", .08f);
                        block.SetFloat("_SpecularMultiplier", .05f);
                        block.SetColor("_EmissionColor", Color.black);
                        block.SetColor("_Color", new Color(.015f, .017f, .021f));
                        block.SetColor("_BaseColor", new Color(.018f, .019f, .022f));
                        block.SetColor("_RootColor", new Color(.008f, .009f, .012f));
                        block.SetColor("_Tip_Color", new Color(.025f, .027f, .032f));
                        block.SetColor("_SpecularTint", new Color(.04f, .045f, .055f));
                    }
                    else if (material.name.Contains(JacketMaterial))
                    {
                        var economy = FreeRoamEconomy.Instance;
                        var jacket = FreeRoamEconomy.PlayerJacketColor(economy && economy.Data.playerOutfit == 1
                            ? new Color(.18f, .40f, .43f) : new Color(.055f, .085f, .13f));
                        block.SetColor("_Color", jacket);
                        block.SetColor("_BaseColor", jacket);
                        block.SetFloat("_Smoothness",.27f);
                        block.SetFloat("_BumpScale",.28f);
                        if (skin is SkinnedMeshRenderer jacketSkin) Inflate(jacketSkin, i);
                    }
                    else continue;
                    skin.SetPropertyBlock(block, i);
                }
            }
        }

        void CopyHairTexture(Material source, Material destination)
        {
            foreach (string property in new[] { "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo" })
            {
                var texture = block.GetTexture(property);
                if (!texture && source.HasProperty(property)) texture = source.GetTexture(property);
                if (!texture) continue;
                destination.mainTexture = texture;
                if (source.HasProperty(property))
                {
                    destination.mainTextureScale = source.GetTextureScale(property);
                    destination.mainTextureOffset = source.GetTextureOffset(property);
                }
                return;
            }
        }

        void OnDestroy()
        {
            foreach (var mesh in fitted.Values) if (mesh) Destroy(mesh);
            fitted.Clear();
            foreach (var material in repairedHair.Values) if (material) Destroy(material);
            repairedHair.Clear();
        }

        void Inflate(SkinnedMeshRenderer skin, int subMesh)
        {
            var source = skin.sharedMesh;
            if (!source || !source.isReadable || subMesh >= source.subMeshCount) return;
            if (fitted.TryGetValue(skin, out var done) && done == source) return;
            // Already adjusted by another copy of this component.
            if (source.name.EndsWith(" (jacket fit)")) return;

            var mesh = Instantiate(source);
            mesh.name = source.name + " (jacket fit)";
            var vertices = mesh.vertices;
            var normals = mesh.normals;
            if (normals.Length != vertices.Length) { Destroy(mesh); return; }
            var moved = new HashSet<int>();
            foreach (int index in mesh.GetTriangles(subMesh))
                if (moved.Add(index))
                    vertices[index] += normals[index] * JacketInflate;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            if (fitted.TryGetValue(skin, out var old) && old) Destroy(old);
            skin.sharedMesh = mesh;
            fitted[skin] = mesh;
        }
    }
}
