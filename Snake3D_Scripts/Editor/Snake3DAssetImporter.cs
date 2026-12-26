#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Snake3D.Editor
{
    /// <summary>
    /// Snake3D PBR dokularını ve HDRI gökyüzü dosyalarını otomatik doğru ayarlarla içe aktarır;
    /// SnakeBase.mat ve SnakeSkyMat.mat şablon materyallerini tek tıkla (veya otomatik) oluşturur.
    /// </summary>
    [InitializeOnLoad]
    public class Snake3DAssetImporter : AssetPostprocessor
    {
        private const string ResourcesFolder = "Assets/Snake3D_Scripts/Resources";

        static Snake3DAssetImporter()
        {
            EditorApplication.delayCall += EnsureTemplateMaterials;
        }

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            if (!path.Contains("Snake3D_Scripts/Resources/")) return;

            var imp = assetImporter as TextureImporter;
            if (imp == null) return;

            string lower = path.ToLowerInvariant();
            if (lower.EndsWith(".hdr") || lower.EndsWith(".exr") && lower.Contains("/skyboxes/"))
            {
                imp.textureType = TextureImporterType.Default;
                imp.textureShape = TextureImporterShape.Texture2D;
                imp.sRGBTexture = false;
                imp.mipmapEnabled = false;
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.maxTextureSize = 2048;
                imp.filterMode = FilterMode.Bilinear;
            }
            else if (lower.Contains("_normal.") || lower.Contains("_nor_gl."))
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.sRGBTexture = false;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.maxTextureSize = 1024;
            }
            else if (lower.Contains("_mask.") || lower.Contains("_ao.") || lower.Contains("_rough."))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = false;
                imp.alphaSource = TextureImporterAlphaSource.FromInput;
                imp.alphaIsTransparency = false;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.maxTextureSize = 1024;
            }
            else if (lower.Contains("_albedo.") || lower.Contains("_emission."))
            {
                imp.textureType = TextureImporterType.Default;
                imp.sRGBTexture = true;
                imp.wrapMode = TextureWrapMode.Repeat;
                imp.maxTextureSize = 1024;
            }
        }

        [MenuItem("Tools/Snake3D/Prepare Realistic Materials")]
        public static void EnsureTemplateMaterials()
        {
            if (!AssetDatabase.IsValidFolder(ResourcesFolder)) return;

            bool changed = false;

            string snakeMatPath = ResourcesFolder + "/SnakeBase.mat";
            if (!File.Exists(snakeMatPath))
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (shader != null)
                {
                    var mat = new Material(shader);
                    mat.EnableKeyword("_NORMALMAP");
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.EnableKeyword("_OCCLUSIONMAP");
                    mat.EnableKeyword("_EMISSION");
                    mat.EnableKeyword("_DETAIL_MULX2");
                    if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", Color.black);
                    AssetDatabase.CreateAsset(mat, snakeMatPath);
                    changed = true;
                }
            }
            else
            {
                var existingMat = AssetDatabase.LoadAssetAtPath<Material>(snakeMatPath);
                if (existingMat != null && !existingMat.IsKeywordEnabled("_DETAIL_MULX2"))
                {
                    existingMat.EnableKeyword("_DETAIL_MULX2");
                    EditorUtility.SetDirty(existingMat);
                    changed = true;
                }
            }

            string skyMatPath = ResourcesFolder + "/SnakeSkyMat.mat";
            if (!File.Exists(skyMatPath))
            {
                var pano = Shader.Find("Skybox/Panoramic");
                if (pano != null)
                {
                    var mat = new Material(pano);
                    AssetDatabase.CreateAsset(mat, skyMatPath);
                    changed = true;
                }
            }

            if (changed)
            {
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }

        [MenuItem("Tools/Snake3D/Create GameManager in Scene")]
        public static void CreateGameManagerInScene()
        {
            var existing = Object.FindAnyObjectByType<GameManager>();
            if (existing != null)
            {
                Selection.activeGameObject = existing.gameObject;
                return;
            }
            var go = new GameObject("Snake3D_GameManager");
            go.AddComponent<GameManager>();
            Undo.RegisterCreatedObjectUndo(go, "Create Snake3D GameManager");
            Selection.activeGameObject = go;
        }
    }
}
#endif
