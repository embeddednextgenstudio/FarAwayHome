using UnityEditor;
using UnityEngine;

internal sealed class MartianLandscapeTextureImport : AssetPostprocessor
{
    internal const string Root = "Assets/Martian Landscape";

    private void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(Root + "/Textures/", System.StringComparison.Ordinal))
            return;

        var importer = (TextureImporter)assetImporter;
        bool normal = assetPath.EndsWith("_Normal.png", System.StringComparison.Ordinal);
        importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.sRGBTexture = assetPath.EndsWith("_BaseColor.png", System.StringComparison.Ordinal);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.anisoLevel = 8;
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
    }

    [MenuItem("Tools/Far Away Home/World/Create Martian Landscape Materials")]
    private static void CreateMaterials()
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null)
        {
            Debug.LogError("Martian landscape materials require the URP Lit shader.");
            return;
        }

        var surfaces = new (string name, float meters, float relief, float smoothness)[]
        {
            ("Regolith", 5f, 0.55f, 0.19f),
            ("Basalt", 4f, 0.8f, 0.26f),
            ("Ice", 6f, 0.5f, 0.78f),
            ("Vegetation", 2f, 0.65f, 0.27f)
        };
        const string destination = Root + "/Materials";
        if (!AssetDatabase.IsValidFolder(destination))
            AssetDatabase.CreateFolder(Root, "Materials");

        foreach (var surface in surfaces)
        {
            string source = $"{Root}/Textures/{surface.name}/{surface.name}";
            var color = AssetDatabase.LoadAssetAtPath<Texture2D>(source + "_BaseColor.png");
            var normal = AssetDatabase.LoadAssetAtPath<Texture2D>(source + "_Normal.png");
            if (color == null || normal == null)
            {
                Debug.LogError($"Missing Martian landscape textures for {surface.name}.");
                continue;
            }

            string materialPath = $"{destination}/{surface.name}.mat";
            if (AssetDatabase.LoadMainAssetAtPath(materialPath) == null)
            {
                var material = new Material(shader);
                material.SetTexture("_BaseMap", color);
                material.SetTexture("_BumpMap", normal);
                material.EnableKeyword("_NORMALMAP");
                material.SetFloat("_BumpScale", surface.relief);
                material.SetFloat("_Smoothness", surface.smoothness);
                AssetDatabase.CreateAsset(material, materialPath);
            }

            string layerPath = $"{destination}/{surface.name}.terrainlayer";
            if (AssetDatabase.LoadMainAssetAtPath(layerPath) == null)
            {
                var layer = new TerrainLayer
                {
                    diffuseTexture = color,
                    normalMapTexture = normal,
                    normalScale = surface.relief,
                    smoothness = surface.smoothness,
                    tileSize = Vector2.one * surface.meters
                };
                AssetDatabase.CreateAsset(layer, layerPath);
            }
        }

        AssetDatabase.SaveAssets();
    }
}
