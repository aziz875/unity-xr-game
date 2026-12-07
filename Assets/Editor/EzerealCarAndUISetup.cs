using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.EventSystems;
using ProjectXR.UI;
using ProjectXR.Core;
using ProjectXR.Scenarios.S1;

namespace XRRescue.Editor
{
    [InitializeOnLoad]
    public static class EzerealCarAndUISetup
    {
        private const string EzerealCarWithoutCamPath = "Assets/Ezereal Assets/Ezereal Car Controller/Prefabs/More Prefabs/Without Cameras/Electric Truck - Ready To Drive.prefab";
        private const string EzerealCarTruckOnlyPath = "Assets/Ezereal Assets/Ezereal Car Controller/Prefabs/More Prefabs/Truck only/Electric Truck.prefab";
        private const string EzerealCarReadyPath = "Assets/Ezereal Assets/Ezereal Car Controller/Prefabs/Electric Truck - Ready To Drive.prefab";

        private const string PanelSettingsPath = "Assets/UI/PanelSettings.asset";
        private const string HUDUxmlPath = "Assets/UI/HUD_Scenario1.uxml";
        private const string HUDPrefabPath = "Assets/Prefabs/UI_Toolkit_HUD.prefab";

        static EzerealCarAndUISetup()
        {
            EditorApplication.delayCall += OnEditorReady;
        }

        [InitializeOnLoadMethod]
        private static void OnInitialize()
        {
            EditorApplication.delayCall += OnEditorReady;
        }

        private static void OnEditorReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.isLoaded && (scene.name.Contains("Hemorragie") || scene.name.Contains("VR")))
            {
                ApplySetupToScene(scene, false);
            }
        }

        [MenuItem("XR-Rescue/🚗 Remplacer la voiture par Ezereal Car & Fixer UI Toolkit dans la Hiérarchie", false, 10)]
        public static void ExecuteMenuCommand()
        {
            var scene = EditorSceneManager.GetActiveScene();
            ApplySetupToScene(scene, true);
        }

        [MenuItem("XR-Rescue/🚗 Appliquer Ezereal Car & UI Toolkit sur les 2 Scènes (VR & Non-VR)", false, 11)]
        public static void ApplyToAllScenes()
        {
            string[] scenePaths = new string[]
            {
                "Assets/Scenes/01_Hemorragie_VR.unity",
                "Assets/Scenes/01_Hemorragie.unity"
            };

            foreach (var path in scenePaths)
            {
                if (File.Exists(path))
                {
                    var scene = EditorSceneManager.OpenScene(path);
                    ApplySetupToScene(scene, false);
                }
            }

            // Ré-ouvrir la scène VR comme scène de travail
            if (File.Exists("Assets/Scenes/01_Hemorragie_VR.unity"))
            {
                EditorSceneManager.OpenScene("Assets/Scenes/01_Hemorragie_VR.unity");
            }

            EditorUtility.DisplayDialog("Configuration Terminée ! 🚗✨",
                "1. La nouvelle Ezereal Car (Electric Truck réaliste) a remplacé l'ancienne voiture dans vos scènes !\n\n" +
                "2. 'UI_Toolkit_HUD' existe désormais en tant que GameObject visible dans votre Hiérarchie !\n\n" +
                "3. Les Managers et EventSystem sont également fixés dans la Hiérarchie.", "Super !");
        }

        public static void ApplySetupToScene(UnityEngine.SceneManagement.Scene scene, bool showDialog)
        {
            bool modified = false;

            // =========================================================================
            // 1. REMPLACEMENT DE LA VOITURE PAR L'EZEREAL CAR
            // =========================================================================
            GameObject ezerealPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(EzerealCarWithoutCamPath)
                                    ?? AssetDatabase.LoadAssetAtPath<GameObject>(EzerealCarTruckOnlyPath)
                                    ?? AssetDatabase.LoadAssetAtPath<GameObject>(EzerealCarReadyPath);

            if (ezerealPrefab != null)
            {
                var oldCar = GameObject.Find("Car");
                Transform envParent = null;
                Vector3 carPos = new Vector3(2.4f, 0.05f, 2.7f);
                Quaternion carRot = Quaternion.Euler(0f, -15f, 0f);

                bool needReplace = false;

                if (oldCar != null)
                {
                    bool isPrimitive = oldCar.transform.Find("CarBody") != null ||
                                       oldCar.transform.Find("CarRoof") != null ||
                                       oldCar.name.Contains("Primitive");

                    // Vérifier si oldCar est déjà l'Ezereal car
                    bool isAlreadyEzereal = oldCar.transform.Find("Body") != null ||
                                            oldCar.GetComponentInChildren<Ezereal.EzerealCarController>() != null ||
                                            oldCar.transform.Find("Lights") != null;

                    if (isPrimitive || !isAlreadyEzereal)
                    {
                        carPos = oldCar.transform.position;
                        carRot = oldCar.transform.rotation;
                        envParent = oldCar.transform.parent;
                        Undo.DestroyObjectImmediate(oldCar);
                        needReplace = true;
                        Debug.Log("<color=#00FFAA>[EzerealCarSetup]</color> Ancienne voiture primitive supprimée avec succès.");
                    }
                }
                else
                {
                    needReplace = true;
                }

                if (needReplace)
                {
                    if (envParent == null)
                    {
                        var env = GameObject.Find("Environment");
                        if (env != null) envParent = env.transform;
                    }

                    var newCar = (GameObject)PrefabUtility.InstantiatePrefab(ezerealPrefab);
                    Undo.RegisterCreatedObjectUndo(newCar, "Instantiate Ezereal Car");
                    newCar.name = "Car";
                    if (envParent != null) newCar.transform.SetParent(envParent, true);

                    newCar.transform.position = carPos;
                    newCar.transform.rotation = carRot;

                    // Sécuriser la voiture pour le scénario de secours
                    var rbs = newCar.GetComponentsInChildren<Rigidbody>();
                    foreach (var rb in rbs)
                    {
                        rb.isKinematic = true;
                    }

                    var carCtrl = newCar.GetComponentInChildren<Ezereal.EzerealCarController>();
                    if (carCtrl != null)
                    {
                        carCtrl.isStarted = false;
                        carCtrl.stationary = true;
                    }

                    var carCams = newCar.GetComponentsInChildren<Camera>(true);
                    foreach (var c in carCams)
                    {
                        c.gameObject.SetActive(false);
                    }

                    // Aligner la fumée (Danger_Fumee) sur le capot avant
                    var smoke = GameObject.Find("Danger_Fumee");
                    if (smoke != null)
                    {
                        smoke.transform.position = newCar.transform.position + newCar.transform.forward * 1.8f + Vector3.up * 0.85f;
                    }

                    // Aligner la flaque (Danger_Carburant)
                    var fuel = GameObject.Find("Danger_Carburant");
                    if (fuel != null)
                    {
                        fuel.transform.position = new Vector3(newCar.transform.position.x - 0.3f, 0.02f, newCar.transform.position.z - 0.5f);
                    }

                    modified = true;
                    Debug.Log("<color=#00FF88>[EzerealCarSetup] ✅ Nouvelle Ezereal Car (Electric Truck) installée avec succès !</color>");
                }
            }
            else
            {
                Debug.LogWarning("[EzerealCarSetup] Prefab Ezereal Car introuvable.");
            }

            // =========================================================================
            // 2. UI TOOLKIT HUD DANS LA HIÉRARCHIE
            // =========================================================================
            var uiGO = GameObject.Find("UI_Toolkit_HUD");
            if (uiGO == null)
            {
                uiGO = new GameObject("UI_Toolkit_HUD");
                Undo.RegisterCreatedObjectUndo(uiGO, "Create UI_Toolkit_HUD");
                modified = true;
            }

            var doc = uiGO.GetComponent<UIDocument>() ?? uiGO.AddComponent<UIDocument>();
            var psAsset = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (psAsset != null && doc.panelSettings == null)
            {
                doc.panelSettings = psAsset;
                modified = true;
            }

            var uxmlAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(HUDUxmlPath);
            if (uxmlAsset != null && doc.visualTreeAsset == null)
            {
                doc.visualTreeAsset = uxmlAsset;
                modified = true;
            }

            if (uiGO.GetComponent<ScenarioUI_UIToolkit>() == null)
            {
                uiGO.AddComponent<ScenarioUI_UIToolkit>();
                modified = true;
            }

            // Sauvegarder comme prefab réutilisable dans Assets/Prefabs/
            if (!Directory.Exists("Assets/Prefabs")) Directory.CreateDirectory("Assets/Prefabs");
            PrefabUtility.SaveAsPrefabAssetAndConnect(uiGO, HUDPrefabPath, InteractionMode.AutomatedAction);

            // =========================================================================
            // 3. S'ASSURER QUE L'EVENTSYSTEM EST DANS LA HIÉRARCHIE
            // =========================================================================
            var es = Object.FindAnyObjectByType<EventSystem>();
            if (es == null)
            {
                var esGO = new GameObject("EventSystem");
                Undo.RegisterCreatedObjectUndo(esGO, "Create EventSystem");
                esGO.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                esGO.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                esGO.AddComponent<StandaloneInputModule>();
#endif
                modified = true;
            }

            // =========================================================================
            // 4. S'ASSURER QUE LES MANAGERS SONT DANS LA HIÉRARCHIE
            // =========================================================================
            var mgrGO = GameObject.Find("--- MANAGERS ---");
            if (mgrGO == null)
            {
                mgrGO = new GameObject("--- MANAGERS ---");
                Undo.RegisterCreatedObjectUndo(mgrGO, "Create --- MANAGERS ---");
                mgrGO.AddComponent<GameManager>();
                mgrGO.AddComponent<ScoreManager>();
                mgrGO.AddComponent<BarController>();
                mgrGO.AddComponent<ScenarioUIController>();
                modified = true;
            }

            var sc1GO = GameObject.Find("Scenario1Controller");
            if (sc1GO == null)
            {
                sc1GO = new GameObject("Scenario1Controller");
                Undo.RegisterCreatedObjectUndo(sc1GO, "Create Scenario1Controller");
                sc1GO.AddComponent<Scenario1Controller>();
                modified = true;
            }

            // =========================================================================
            // SAUVEGARDE DE LA SCÈNE
            // =========================================================================
            if (modified)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                Debug.Log($"<color=#00FF88>[EzerealCarSetup] ✅ Scène '{scene.name}' sauvegardée avec succès !</color>");
            }

            if (showDialog)
            {
                EditorUtility.DisplayDialog("Configuration Terminée ! 🚗✨",
                    "1. La voiture a été remplacée par l'Ezereal Car (Electric Truck).\n\n" +
                    "2. 'UI_Toolkit_HUD' est maintenant physiquement présent dans votre Hiérarchie !\n\n" +
                    "3. Les Managers et EventSystem sont également dans la Hiérarchie.", "Super !");
            }
        }
    }
}
