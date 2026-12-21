using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Barnacle.Editor
{
    /// <summary>
    /// Automatically converts Built-in Standard / legacy materials on newly imported low-poly
    /// Asset Store models into Universal Render Pipeline/Lit (preserving base textures, normal maps,
    /// and tint colors so ZERO pink materials appear!) and enables Read/Write on vessel & whale FBXs.
    /// </summary>
    public static class UrpImportedAssetUpgrader
    {
        private static readonly string[] ScanFolders =
        {
            "Assets/Whale3D",
            "Assets/Polyeler",
            "Assets/Sci-Fi RTS pack",
            "Assets/LowPoly - Free Tools Pack",
            "Assets/LowPolyInteriorsFree",
            "Assets/HEXXX",
            "Assets/Mid Moon Studio",
            "Assets/Meadow Forest Props",
            "Assets/EmaceArt"
        };

        [MenuItem("Barnacle/Upgrade Imported Materials to URP & Enable Mesh ReadWrite")]
        public static string UpgradeAllImportedAssets()
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null) return "ERROR: URP Lit shader not found";

            var existingFolders = new List<string>();
            foreach (string f in ScanFolders)
            {
                if (AssetDatabase.IsValidFolder(f)) existingFolders.Add(f);
            }

            int upgradedMats = 0;
            if (existingFolders.Count > 0)
            {
                string[] matGuids = AssetDatabase.FindAssets("t:Material", existingFolders.ToArray());
                foreach (string guid in matGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (mat == null || mat.shader == null) continue;

                    string shName = mat.shader.name;
                    if (shName.StartsWith("Universal Render Pipeline/")) continue;

                    Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                    Color baseCol = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                    Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                    float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0f;
                    float gloss = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.25f;

                    mat.shader = urpLit;
                    if (mainTex != null) mat.SetTexture("_BaseMap", mainTex);
                    mat.SetColor("_BaseColor", baseCol);
                    if (bumpMap != null) mat.SetTexture("_BumpMap", bumpMap);
                    mat.SetFloat("_Metallic", metallic);
                    mat.SetFloat("_Smoothness", Mathf.Clamp(gloss, 0.1f, 0.75f));
                    EditorUtility.SetDirty(mat);
                    upgradedMats++;
                }

                // Enable Read/Write on vessel/whale/prop FBX models so BarnacleClusterField can sample exterior meshes directly!
                string[] modelGuids = AssetDatabase.FindAssets("t:Model", existingFolders.ToArray());
                int updatedModels = 0;
                foreach (string guid in modelGuids)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guid);
                    if (!path.ToLowerInvariant().Contains("whale") && !path.ToLowerInvariant().Contains("cruise") && !path.ToLowerInvariant().Contains("ship"))
                        continue;

                    var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                    if (importer != null && !importer.isReadable)
                    {
                        importer.isReadable = true;
                        importer.SaveAndReimport();
                        updatedModels++;
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                return $"UPGRADED_OK | Materials={upgradedMats} | ReadableModels={updatedModels}";
            }

            return "UPGRADED_OK | No folders matched yet";
        }
    }
}
