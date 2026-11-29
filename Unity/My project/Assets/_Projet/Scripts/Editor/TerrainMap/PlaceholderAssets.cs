using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ShroomWitch
{
    /// <summary>
    /// Crée (une seule fois) les éléments provisoires du terrain : sols unis, matériau d'eau, couleurs des repères.
    /// S'ils existent déjà dans le dossier, ils sont réutilisés tels quels : tu peux les retoucher,
    /// ou supprimer un fichier pour qu'il soit recréé à la prochaine génération.
    /// </summary>
    public sealed class PlaceholderAssets
    {
        private const float MatteSmoothness = 0.1f;
        private const float WaterSmoothness = 0.92f;

        // Textures de sol : petit carré uni avec un léger grain.
        private const int GroundTextureSize = 64;
        private const float GroundTextureGrain = 0.06f;

        private readonly string folder;

        public PlaceholderAssets(string folder)
        {
            this.folder = folder.Replace('\\', '/').TrimEnd('/');
        }

        /// <summary>Couche de sol unie de la couleur demandée.</summary>
        public TerrainLayer GetGroundLayer(GroundLayerSettings settings)
        {
            string name = AssetFolders.SafeFileName(settings.Name);
            string layerFolder = folder + "/Sols";
            string layerPath = $"{layerFolder}/{name}.terrainlayer";
            var existing = AssetDatabase.LoadAssetAtPath<TerrainLayer>(layerPath);
            if (existing != null)
            {
                return existing;
            }

            AssetFolders.Ensure(layerFolder);
            Texture2D texture = CreateGroundTexture($"{layerFolder}/{name}.png", settings.PlaceholderColor, StableHash(name));
            var layer = new TerrainLayer
            {
                diffuseTexture = texture,
                tileSize = new Vector2(settings.TileSize, settings.TileSize),
                smoothness = 0f,
                metallic = 0f,
            };
            AssetDatabase.CreateAsset(layer, layerPath);
            return layer;
        }

        /// <summary>Matériau mat d'une seule couleur (pour les ronds de repère).</summary>
        public Material GetColorMaterial(string name, Color color)
        {
            string materialFolder = folder + "/Materiaux";
            string path = $"{materialFolder}/{AssetFolders.SafeFileName(name)}.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            AssetFolders.Ensure(materialFolder);
            Material material = CreateLitMaterial(color, MatteSmoothness);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        /// <summary>Matériau d'eau bleu, lisse et transparent.</summary>
        public Material GetWaterMaterial(Color color)
        {
            string materialFolder = folder + "/Materiaux";
            string path = materialFolder + "/Eau.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            AssetFolders.Ensure(materialFolder);
            Material material = CreateLitMaterial(color, WaterSmoothness);
            MakeTransparent(material);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Texture2D CreateGroundTexture(string assetPath, Color color, int seed)
        {
            var texture = new Texture2D(GroundTextureSize, GroundTextureSize, TextureFormat.RGBA32, false);
            var pixels = new Color32[GroundTextureSize * GroundTextureSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                float grain = (ValueNoise.Hash01(i % GroundTextureSize, i / GroundTextureSize, seed) - 0.5f) * 2f * GroundTextureGrain;
                Color pixel = color * (1f + grain);
                pixel.a = 1f;
                pixels[i] = pixel;
            }

            texture.SetPixels32(pixels);
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            File.WriteAllBytes(AssetFolders.ToFullPath(assetPath), png);
            AssetDatabase.ImportAsset(assetPath);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // Matériau éclairé standard du pipeline de rendu (URP « Lit »), d'une seule couleur.
        private static Material CreateLitMaterial(Color color, float smoothness)
        {
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            Material template = pipeline != null ? pipeline.defaultMaterial : null;
            Material material = template != null ? new Material(template) : new Material(Shader.Find("Standard"));

            material.color = color;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            material.enableInstancing = true;
            return material;
        }

        // Les mêmes réglages que « Surface Type : Transparent » dans l'inspecteur d'un matériau URP.
        private static void MakeTransparent(Material material)
        {
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);
            if (material.HasProperty("_CastShadows")) material.SetFloat("_CastShadows", 0f);

            // Ancien pipeline (Standard) : mode « Fade ».
            if (material.HasProperty("_Mode"))
            {
                material.SetFloat("_Mode", 2f);
                material.EnableKeyword("_ALPHABLEND_ON");
            }

            material.SetOverrideTag("RenderType", "Transparent");
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);
            material.renderQueue = (int)RenderQueue.Transparent;
        }

        // Petit nombre tiré du nom, toujours le même (sert de graine pour le grain de la texture).
        private static int StableHash(string text)
        {
            unchecked
            {
                int hash = 17;
                foreach (char character in text)
                {
                    hash = hash * 31 + character;
                }

                return hash;
            }
        }
    }
}
