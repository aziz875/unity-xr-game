using UnityEditor;
using UnityEngine;

namespace XRRescue.Editor
{
    public static class RetroCarTextureFixer
    {
        [MenuItem("XR-Rescue/🎨 Texturer la Voiture Rétro (Convertir en URP)")]
        public static void ConvertCarMaterialsToURP()
        {
            var urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null)
            {
                Debug.LogError("[RetroCarFixer] Shader 'Universal Render Pipeline/Lit' introuvable !");
                return;
            }

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets/Polyeler/Simple Retro Car/Materials" });
            if (matGuids.Length == 0)
            {
                Debug.LogWarning("[RetroCarFixer] Aucun matériau trouvé dans Assets/Polyeler/Simple Retro Car/Materials");
                return;
            }

            int count = 0;
            foreach (var guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                Undo.RecordObject(mat, "Convert Material to URP");

                Texture mainTex = null;
                if (mat.HasProperty("_MainTex")) mainTex = mat.GetTexture("_MainTex");
                if (mainTex == null && mat.HasProperty("_BaseMap")) mainTex = mat.GetTexture("_BaseMap");

                Color col = Color.white;
                if (mat.HasProperty("_Color")) col = mat.GetColor("_Color");
                else if (mat.HasProperty("_BaseColor")) col = mat.GetColor("_BaseColor");

                mat.shader = urpShader;

                if (mainTex != null)
                {
                    mat.SetTexture("_BaseMap", mainTex);
                }
                mat.SetColor("_BaseColor", col);

                // Réglage spécifique pour le pare-brise transparent
                if (mat.name.ToLower().Contains("glass"))
                {
                    mat.SetFloat("_Surface", 1); // 1 = Transparent dans URP
                    mat.SetFloat("_Blend", 0);   // Alpha blend
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.SetColor("_BaseColor", new Color(0.7f, 0.85f, 1f, 0.45f));
                    mat.SetFloat("_Smoothness", 0.9f);
                }
                else if (mat.name.ToLower().Contains("illumination"))
                {
                    // Phares / Feux
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.7f) * 2.5f);
                    mat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.8f));
                }
                else
                {
                    mat.SetFloat("_Smoothness", 0.65f);
                }

                EditorUtility.SetDirty(mat);
                count++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=green>[RetroCarFixer] Succès ! {count} matériaux convertis en URP. La voiture rétro a maintenant ses vraies textures et n'est plus violette !</color>");
        }
    }
}

