using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using ProjectXR.Core;

namespace XRRescue.Editor
{
    public static class RetroCarHazardSetup
    {
        private const string PrefabPath = "Assets/Polyeler/Simple Retro Car/Prefabs/Simple Retro Car.prefab";
        private const string MaterialsFolder = "Assets/Polyeler/Simple Retro Car/Materials";
        private const string MainTexPath = "Assets/Polyeler/Simple Retro Car/Materials/Textures/Tex.png";
        private const string IllumTexPath = "Assets/Polyeler/Simple Retro Car/Materials/Textures/illumination.png";

        [MenuItem("XR-Rescue/🎨 Convertir & Texturer la Voiture Rétro (URP Lit)")]
        public static void EnsureCarMaterialsURP()
        {
            var urpShader = Shader.Find("Universal Render Pipeline/Lit");
            if (urpShader == null)
            {
                Debug.LogError("[RetroCarSetup] Shader 'Universal Render Pipeline/Lit' introuvable dans le projet !");
                return;
            }

            var mainTex = AssetDatabase.LoadAssetAtPath<Texture2D>(MainTexPath);
            var illumTex = AssetDatabase.LoadAssetAtPath<Texture2D>(IllumTexPath);

            string[] matGuids = AssetDatabase.FindAssets("t:Material", new[] { MaterialsFolder });
            int converted = 0;

            foreach (var guid in matGuids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null) continue;

                Undo.RecordObject(mat, "Convert Material to URP");

                mat.shader = urpShader;

                string matName = mat.name.ToLower();
                if (matName.Contains("glass"))
                {
                    mat.SetFloat("_Surface", 1f); // Transparent
                    mat.SetFloat("_Blend", 0f);   // Alpha
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                    mat.SetColor("_BaseColor", new Color(0.7f, 0.85f, 1f, 0.45f));
                    mat.SetFloat("_Smoothness", 0.95f);
                    mat.SetFloat("_Metallic", 0.1f);
                }
                else if (matName.Contains("illumination"))
                {
                    mat.EnableKeyword("_EMISSION");
                    if (illumTex != null)
                    {
                        mat.SetTexture("_BaseMap", illumTex);
                        mat.SetTexture("_EmissionMap", illumTex);
                    }
                    mat.SetColor("_BaseColor", new Color(1f, 0.95f, 0.8f));
                    mat.SetColor("_EmissionColor", new Color(1f, 0.9f, 0.7f) * 2.5f);
                }
                else
                {
                    // Matériau carrosserie / roues / intérieur (Tex.png)
                    if (mainTex != null)
                    {
                        mat.SetTexture("_BaseMap", mainTex);
                    }
                    mat.SetColor("_BaseColor", Color.white);
                    mat.SetFloat("_Smoothness", 0.65f);
                }

                EditorUtility.SetDirty(mat);
                converted++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"<color=#00FF88>[RetroCarSetup] Succès ! {converted} matériaux texturés et convertis en URP Lit (plus aucun rose/magenta).</color>");
        }

        [MenuItem("XR-Rescue/🚗 Remplacer le Cube Rouge par la Voiture Rétro (Danger S1-E1)")]
        public static void ReplaceRedCubeWithCar()
        {
            // 1. S'assurer que les matériaux URP sont parfaits
            EnsureCarMaterialsURP();

            // 2. Charger le Prefab de la voiture rétro
            var carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (carPrefab == null)
            {
                Debug.LogError($"[RetroCarSetup] Prefab introuvable à : {PrefabPath}");
                return;
            }

            // 3. Trouver l'ancien cube rouge Danger_Circulation dans la scène active
            GameObject oldCube = GameObject.Find("Danger_Circulation");
            Transform parentTransform = null;

            if (oldCube != null)
            {
                // Vérifier si c'est bien l'ancien cube primitif ou déjà la voiture
                var mf = oldCube.GetComponent<MeshFilter>();
                if (mf == null || (mf.sharedMesh != null && mf.sharedMesh.name.ToLower().Contains("cube")))
                {
                    parentTransform = oldCube.transform.parent;
                    Undo.DestroyObjectImmediate(oldCube);
                    Debug.Log("<color=#FFAA00>[RetroCarSetup]</color> Ancien cube rouge 'Danger_Circulation' supprimé !");
                }
                else
                {
                    Debug.Log("<color=#00FF88>[RetroCarSetup]</color> 'Danger_Circulation' est déjà un modèle 3D. Configuration vérifiée.");
                }
            }

            if (parentTransform == null)
            {
                var props = GameObject.Find("--- DANGERS & MATERIEL ---");
                if (props != null) parentTransform = props.transform;
            }

            // 4. Instancier la voiture rétro dans la scène
            GameObject carInstance = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
            if (carInstance == null)
            {
                Debug.LogError("[RetroCarSetup] Impossible d'instancier le prefab de la voiture rétro !");
                return;
            }

            Undo.RegisterCreatedObjectUndo(carInstance, "Instantiate Retro Car Danger");
            carInstance.name = "Danger_Circulation";
            carInstance.tag = "Danger";

            if (parentTransform != null)
            {
                carInstance.transform.SetParent(parentTransform, true);
            }

            // Positionnement réaliste sur la voie opposée, face à l'accident
            carInstance.transform.position = new Vector3(-1.85f, 0.0f, 8.5f);
            carInstance.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            carInstance.transform.localScale = Vector3.one;

            // BoxCollider généreux pour capter facilement les clics de la souris de loin
            var boxCol = carInstance.GetComponent<BoxCollider>();
            if (boxCol == null) boxCol = carInstance.AddComponent<BoxCollider>();
            boxCol.size = new Vector3(2.0f, 1.6f, 4.4f);
            boxCol.center = new Vector3(0f, 0.8f, 0f);

            // Configuration ClickableObject pour le scénario S1-E1
            var click = carInstance.GetComponent<ClickableObject>();
            if (click == null) click = carInstance.AddComponent<ClickableObject>();
            click.SetIdentifierAndCategory("CirculationRoute", ObjectCategory.Danger);
            click.IsInteractive = true;

            // Sélectionner la nouvelle voiture dans la hiérarchie pour feedback utilisateur
            Selection.activeGameObject = carInstance;

            // Marquer la scène sale et sauvegarder
            var activeScene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log("<color=#00FF88>[RetroCarSetup] ✅ SUCCÈS TOTAL ! Le cube rouge a été remplacé par la Voiture Rétro (Danger de Circulation) !</color>");
            EditorUtility.DisplayDialog(
                "XR-Rescue : Danger Circulation Installé",
                "Le cube rouge a été supprimé avec succès et remplacé par la Voiture Rétro 3D !\n\n" +
                "- Nom : Danger_Circulation\n" +
                "- Position : Voie gauche en approche (x = -1.85, z = 8.5)\n" +
                "- Textures : URP Lit appliquées avec succès\n" +
                "- Interaction : Cliquer sur la voiture valide le danger 'CirculationRoute' dans S1-E1.",
                "Super !"
            );
        }
    }
}

