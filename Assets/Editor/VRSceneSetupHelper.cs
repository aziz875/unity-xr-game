using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace XRRescue.Editor
{
    public static class VRSceneSetupHelper
    {
        private const string XROriginPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        private const string SimulatorPrefabPath = "Assets/Samples/XR Interaction Toolkit/3.6.1/XR Interaction Simulator/XR Interaction Simulator.prefab";

        [MenuItem("XR-Rescue/🥽 1. Dupliquer la Scène pour la VR (01_Hemorragie_VR)")]
        public static void DuplicateSceneForVR()
        {
            string sourcePath = "Assets/Scenes/01_Hemorragie.unity";
            string targetPath = "Assets/Scenes/01_Hemorragie_VR.unity";

            if (AssetDatabase.CopyAsset(sourcePath, targetPath))
            {
                AssetDatabase.Refresh();
                EditorSceneManager.OpenScene(targetPath);
                Debug.Log("<color=#00FFAA>[VR Setup]</color> Scène dupliquée avec succès : Assets/Scenes/01_Hemorragie_VR.unity !");
                EditorUtility.DisplayDialog("Scène VR Créée", 
                    "La scène a été dupliquée sous :\nAssets/Scenes/01_Hemorragie_VR.unity\n\nVous travaillez maintenant dans la copie VR en toute sécurité sans modifier la scène originale !", 
                    "Continuer");
            }
            else
            {
                Debug.LogWarning("[VR Setup] La copie de scène a échoué ou 01_Hemorragie_VR existe déjà.");
                EditorSceneManager.OpenScene(targetPath);
            }
        }

        [MenuItem("XR-Rescue/🥽 2. Configurer le Rig VR (XR Origin) + Simulateur PC")]
        public static void SetupVREssentialsInScene()
        {
            // 1. Charger les prefabs
            var xrOriginPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(XROriginPrefabPath);
            var simulatorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefabPath);

            if (xrOriginPrefab == null)
            {
                Debug.LogError($"[VR Setup] Prefab XR Origin introuvable à : {XROriginPrefabPath}");
                return;
            }

            // 2. Instancier XR Origin s'il n'est pas déjà présent
            GameObject xrOriginInstance = GameObject.Find("XR Origin (XR Rig)");
            if (xrOriginInstance == null)
            {
                xrOriginInstance = (GameObject)PrefabUtility.InstantiatePrefab(xrOriginPrefab);
                Undo.RegisterCreatedObjectUndo(xrOriginInstance, "Instantiate XR Origin");
                xrOriginInstance.name = "XR Origin (XR Rig)";
                // Placer le rig au point de départ au niveau du sol
                xrOriginInstance.transform.position = new Vector3(0f, 0f, -4.0f);
                xrOriginInstance.transform.rotation = Quaternion.identity;
                Debug.Log("<color=#00FFAA>[VR Setup]</color> XR Origin (XR Rig) ajouté à la scène !");
            }

            // 3. Désactiver l'ancienne caméra solo pour éviter les conflits de rendu (Diapositive 11)
            var allCams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var cam in allCams)
            {
                if (cam.transform.root != xrOriginInstance.transform)
                {
                    // Ancienne caméra : la désactiver
                    cam.gameObject.SetActive(false);
                    Debug.Log($"<color=#FFAA00>[VR Setup]</color> Ancienne caméra '{cam.name}' désactivée au profit du rig VR.");
                }
            }

            // 4. Ajouter le Simulateur PC (Diapositive 17)
            if (simulatorPrefab != null)
            {
                GameObject simulatorInstance = GameObject.Find("XR Interaction Simulator") ?? GameObject.Find("XR Device Simulator");
                if (simulatorInstance == null)
                {
                    simulatorInstance = (GameObject)PrefabUtility.InstantiatePrefab(simulatorPrefab);
                    Undo.RegisterCreatedObjectUndo(simulatorInstance, "Instantiate XR Simulator");
                    simulatorInstance.name = "XR Interaction Simulator";
                    Debug.Log("<color=#00FFAA>[VR Setup]</color> XR Interaction Simulator ajouté pour test PC sans casque !");
                }
            }

            // 4b. Attacher le Menu Poignet (Wrist Menu) sur la main gauche du rig
            Transform leftCtrl = xrOriginInstance.transform.Find("Camera Offset/Left Controller");
            if (leftCtrl != null && leftCtrl.GetComponent<ProjectXR.UI.WristMenuController>() == null)
            {
                leftCtrl.gameObject.AddComponent<ProjectXR.UI.WristMenuController>();
                Debug.Log("<color=#00FFAA>[VR Setup]</color> Menu poignet (WristMenuController) configuré sur la main gauche !");
            }

            // 5. Mini-TP : Créer un cube test saisissable avec XR Grab Interactable (Diapositives 16 & 21-22)
            GameObject testCube = GameObject.Find("VR_TestCube_Interactable");
            if (testCube == null)
            {
                testCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
                testCube.name = "VR_TestCube_Interactable";
                testCube.transform.position = new Vector3(0.4f, 0.85f, -3.2f);
                testCube.transform.localScale = new Vector3(0.25f, 0.25f, 0.25f);

                var rb = testCube.GetComponent<Rigidbody>() ?? testCube.AddComponent<Rigidbody>();
                rb.mass = 0.5f;

                var grab = testCube.GetComponent<XRGrabInteractable>() ?? testCube.AddComponent<XRGrabInteractable>();
                grab.movementType = XRBaseInteractable.MovementType.Instantaneous;

                var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Cube_AccentMat.mat");
                if (mat != null) testCube.GetComponent<Renderer>().material = mat;

                Undo.RegisterCreatedObjectUndo(testCube, "Create VR Test Cube");
                Debug.Log("<color=#00FFAA>[VR Setup]</color> Objet test VR (XR Grab Interactable) créé à portée de main !");
            }

            // Sauvegarder la scène active
            var activeScene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log("<color=#00FF88>[VR Setup] ✅ CONFIGURATION VR TERMINÉE AVEC SUCCÈS !</color>");
            EditorUtility.DisplayDialog(
                "Configuration VR Réussie !",
                "Votre scène est maintenant prête pour la Réalité Virtuelle :\n\n" +
                "1. XR Origin (XR Rig) installé au sol (Position x=0, z=-4.0)\n" +
                "2. Ancienne caméra désactivée\n" +
                "3. XR Interaction Simulator activé pour jouer à la souris/clavier sur PC sans casque\n" +
                "4. Un cube interactif (XR Grab Interactable) a été placé devant vous\n\n" +
                "Appuyez sur Play (▶️) pour tester votre scène VR !",
                "C'est parti !"
            );
        }
    }
}
