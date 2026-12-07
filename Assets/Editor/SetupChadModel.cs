using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace XRRescue.Editor
{
    public static class SetupChadModel
    {
        [MenuItem("XR-Rescue/🚑 Placer Ambulance dans la Hiérarchie")]
        public static void CreateAmbulanceInHierarchy()
        {
            var allT = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            GameObject existing = null;
            foreach (var t in allT)
            {
                if (t != null && t.gameObject.name == "Ambulance_Vehicle")
                {
                    existing = t.gameObject;
                    break;
                }
            }

            if (existing != null)
            {
                existing.SetActive(true);
                Selection.activeGameObject = existing;
                EditorGUIUtility.PingObject(existing);
                Debug.Log("<color=green>[Ambulance] L'ambulance existe déjà dans la hiérarchie !</color>");
                return;
            }

            var cutscene = Object.FindFirstObjectByType<ProjectXR.Scenarios.S1.AmbulanceCutsceneController>();
            if (cutscene == null)
            {
                var go = new GameObject("AmbulanceCutsceneController");
                cutscene = go.AddComponent<ProjectXR.Scenarios.S1.AmbulanceCutsceneController>();
            }

            var amb = cutscene.EnsureAmbulanceVehicle();
            if (amb != null)
            {
                amb.transform.position = new Vector3(-2.8f, 0f, -0.6f);
                amb.transform.rotation = Quaternion.identity;
                amb.SetActive(true);

                Undo.RegisterCreatedObjectUndo(amb, "Create Ambulance_Vehicle");

                if (!System.IO.Directory.Exists("Assets/Prefabs")) System.IO.Directory.CreateDirectory("Assets/Prefabs");
                string prefabPath = "Assets/Prefabs/Ambulance_Vehicle.prefab";
                PrefabUtility.SaveAsPrefabAssetAndConnect(amb, prefabPath, InteractionMode.UserAction);

                var activeScene = SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(activeScene);

                Selection.activeGameObject = amb;
                EditorGUIUtility.PingObject(amb);
                Debug.Log("<color=green>[Ambulance] Ambulance 3D créée avec succès et enregistrée dans la hiérarchie et dans Assets/Prefabs !</color>");
            }
        }

        [MenuItem("XR-Rescue/🚨 Remplacer Secouriste par Chad (Taille Réaliste)")]
        public static void ConfigureChadAndScene()
        {
            // 1. Configurer ModelImporter de chad.fbx en Humanoid
            string[] paths = new[] { "Assets/characters/chad.fbx", "Assets/characters/Chad.fbx" };
            string chadPath = null;
            foreach (var path in paths)
            {
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer != null)
                {
                    chadPath = path;
                    bool changed = false;
                    if (importer.animationType != ModelImporterAnimationType.Human)
                    {
                        importer.animationType = ModelImporterAnimationType.Human;
                        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                        changed = true;
                    }

                    if (changed)
                    {
                        importer.SaveAndReimport();
                        Debug.Log($"<color=green>[SetupChadModel] {path} configuré en Humanoid !</color>");
                    }
                    break;
                }
            }

            if (string.IsNullOrEmpty(chadPath))
            {
                Debug.LogWarning("[SetupChadModel] chad.fbx introuvable dans Assets/characters/.");
                return;
            }

            // 2. Si la scène 01_Hemorragie est ouverte (ou s'ouvrir)
            var activeScene = SceneManager.GetActiveScene();
            if (!activeScene.name.Contains("Hemorragie") && !activeScene.name.Contains("SampleScene"))
            {
                // Vérifier si la scène est disponible
                string scenePath = "Assets/Scenes/01_Hemorragie.unity";
                if (System.IO.File.Exists(scenePath))
                {
                    activeScene = EditorSceneManager.OpenScene(scenePath);
                }
            }

            // 3. Supprimer tout ancien RescuerAgent qui utilisait le modèle de la victime
            var allObjects = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            GameObject oldRescuer = null;
            foreach (var t in allObjects)
            {
                if (t != null && t.gameObject.name == "RescuerAgent")
                {
                    oldRescuer = t.gameObject;
                    break;
                }
            }

            if (oldRescuer != null)
            {
                Debug.Log("<color=yellow>[SetupChadModel] Suppression de l'ancien RescuerAgent (qui utilisait le mesh de la victime)...</color>");
                Undo.DestroyObjectImmediate(oldRescuer);
            }

            // 4. Instancier le nouveau Chad 3D
            var chadPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(chadPath);
            if (chadPrefab == null)
            {
                Debug.LogError($"[SetupChadModel] Impossible de charger le prefab {chadPath}");
                return;
            }

            var newRescuer = PrefabUtility.InstantiatePrefab(chadPrefab) as GameObject;
            if (newRescuer == null) newRescuer = Object.Instantiate(chadPrefab);

            newRescuer.name = "RescuerAgent";
            newRescuer.transform.position = new Vector3(-1.8f, 0f, -22f);
            newRescuer.transform.rotation = Quaternion.identity;

            // 5. Calcul et normalisation exacte de la taille (hauteur réaliste = 1.78m)
            // Réinitialiser d'abord l'échelle à (1, 1, 1) pour mesurer la taille brute
            newRescuer.transform.localScale = Vector3.one;
            Bounds rawBounds = CalculateBounds(newRescuer);
            float rawHeight = rawBounds.size.y;
            Debug.Log($"[SetupChadModel] Hauteur brute mesurée de Chad: {rawHeight:F2} mètres.");

            float targetHeight = 1.78f;
            if (rawHeight > 0.05f)
            {
                float scaleFactor = targetHeight / rawHeight;
                // Si la taille est déjà d'environ 1.78m (entre 1.6m et 2.0m), laisser à 1f
                if (rawHeight >= 1.6f && rawHeight <= 2.0f)
                {
                    newRescuer.transform.localScale = Vector3.one;
                    Debug.Log($"[SetupChadModel] Taille naturelle correcte ({rawHeight:F2}m). Échelle maintenue à (1, 1, 1).");
                }
                else
                {
                    newRescuer.transform.localScale = Vector3.one * scaleFactor;
                    Debug.Log($"<color=green>[SetupChadModel] Échelle ajustée à {scaleFactor:F4} pour une hauteur humaine exacte de {targetHeight}m !</color>");
                }
            }

            // 6. Configurer l'Animator avec le RescuerAnimator
            var anim = newRescuer.GetComponent<Animator>();
            if (anim == null) anim = newRescuer.AddComponent<Animator>();
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/RescuerAnimator.controller");
            if (ctrl != null) anim.runtimeAnimatorController = ctrl;

            // 7. Collider
            var col = newRescuer.GetComponent<CapsuleCollider>();
            if (col == null) col = newRescuer.AddComponent<CapsuleCollider>();
            col.height = 1.8f;
            col.radius = 0.35f;
            col.center = new Vector3(0f, 0.9f, 0f);

            // Désactivé par défaut (l'AmbulanceCutsceneController l'active au moment où il descend de l'ambulance)
            newRescuer.SetActive(false);

            // 8. S'assurer que la route a une largeur confortable et sécurisée (9.5m)
            var road = GameObject.Find("Road") ?? GameObject.Find("Road_Asphalt");
            if (road != null)
            {
                var s = road.transform.localScale;
                road.transform.localScale = new Vector3(9.5f, s.y, s.z);
            }

            // 9. Embellir l'éclairage ambiant
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.52f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.32f, 0.28f);
            RenderSettings.ambientIntensity = 1.2f;

            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);
            Debug.Log("<color=green>[SetupChadModel] Succès complet : Scène entièrement polie, secouriste Chad intégré et sauvegardé !</color>");
        }

        private static Bounds CalculateBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.one);

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }
            return b;
        }
    }
}
