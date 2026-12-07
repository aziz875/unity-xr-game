using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UIElements;
using UnityEngine.XR.Interaction.Toolkit;
using ProjectXR.Scenarios.S1;
using ProjectXR.UI;

namespace ProjectXR.Core
{
    /// <summary>
    /// Filet de sécurité runtime : s'assure qu'une caméra, les managers et l'UI existent toujours
    /// dès que le jeu se lance, éliminant définitivement l'erreur "No cameras rendering".
    /// </summary>
    public static class RuntimeSceneRescue
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        public static void EnsureSceneEssentialsOnPlay()
        {
            // 1. S'assurer qu'une Caméra existe
            if (Camera.main == null && Object.FindAnyObjectByType<Camera>() == null)
            {
                Debug.LogWarning("<color=#FFAA00>[RuntimeRescue]</color> Aucune caméra trouvée ! Création automatique de la MainCamera...");
                var camGO = new GameObject("MainCamera");
                camGO.tag = "MainCamera";
                var cam = camGO.AddComponent<Camera>();
                cam.fieldOfView = 60f;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 300f;
                camGO.transform.position = new Vector3(0f, 1.62f, -4.2f);
                camGO.transform.rotation = Quaternion.Euler(5.5f, 0f, 0f);

                camGO.AddComponent<AudioListener>();
                camGO.AddComponent<CameraLook>();
                camGO.AddComponent<InteractionRaycaster>();

#if ENABLE_INPUT_SYSTEM
                var pi = camGO.AddComponent<UnityEngine.InputSystem.PlayerInput>();
#if UNITY_EDITOR
                var actions = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions");
                if (actions != null) pi.actions = actions;
#endif
                pi.defaultActionMap = "Player";
#endif
            }

            // 1b. Résolution VR : si XR Origin est présent dans la scène, désactiver l'ancienne caméra PC solo (Slide 11 Option A)
            var xrRig = GameObject.Find("XR Origin (XR Rig)");
            if (xrRig != null)
            {
                if (Object.FindAnyObjectByType<XRInteractionManager>() == null)
                {
                    var interactionManagerGO = new GameObject("XR Interaction Manager");
                    interactionManagerGO.AddComponent<XRInteractionManager>();
                    Debug.Log("<color=#00FFAA>[VR Setup]</color> XR Interaction Manager créé pour activer les interactions VR.");
                }

                var allCams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var c in allCams)
                {
                    if (c.transform.root != xrRig.transform)
                    {
                        c.gameObject.SetActive(false);
                        Debug.Log($"<color=#FFAA00>[VR Setup]</color> Ancienne caméra '{c.name}' désactivée au profit du rig VR.");
                    }
                }

                // Câbler le XR Interaction Simulator pour qu'il pilote immédiatement le Left Controller et le Right Controller
                var sim = Object.FindAnyObjectByType<UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation.XRInteractionSimulator>();
                if (sim != null)
                {
                    var leftC = xrRig.transform.Find("Camera Offset/Left Controller");
                    var rightC = xrRig.transform.Find("Camera Offset/Right Controller");
                    var vrCam = xrRig.transform.Find("Camera Offset/Main Camera");

                    if (leftC != null) sim.leftControllerTransform = leftC;
                    if (rightC != null) sim.rightControllerTransform = rightC;
                    if (vrCam != null) sim.cameraTransform = vrCam;
                    Debug.Log("<color=#00FFAA>[VR Setup]</color> XR Interaction Simulator câblé sur Left Controller et Right Controller !");
                }
            }

            EnsureMedicalCompressExists();
            EnsureSceneSolidsBlockPlayer();

            // 2. S'assurer que les Managers existent
            if (GameManager.Instance == null && Object.FindAnyObjectByType<GameManager>() == null)
            {
                var mgrGO = new GameObject("--- MANAGERS ---");
                mgrGO.AddComponent<GameManager>();
                mgrGO.AddComponent<ScoreManager>();
                mgrGO.AddComponent<BarController>();
                mgrGO.AddComponent<ScenarioUIController>();
            }

            // 3. S'assurer que l'UI Toolkit existe
            if (ScenarioUI_UIToolkit.Instance == null && Object.FindAnyObjectByType<ScenarioUI_UIToolkit>() == null)
            {
                var uiGO = new GameObject("UI_Toolkit_HUD");
                var doc = uiGO.AddComponent<UIDocument>();
#if UNITY_EDITOR
                var ps = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                if (ps != null) doc.panelSettings = ps;
                var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/HUD_Scenario1.uxml");
                if (uxml != null) doc.visualTreeAsset = uxml;
#endif
                uiGO.AddComponent<ScenarioUI_UIToolkit>();
            }

            // 4. S'assurer qu'un EventSystem existe
            if (EventSystem.current == null && Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var esGO = new GameObject("EventSystem");
                esGO.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                esGO.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                esGO.AddComponent<StandaloneInputModule>();
#endif
            }

            // 5. S'assurer que le Scenario1Controller existe
            if (Scenario1Controller.Instance == null && Object.FindAnyObjectByType<Scenario1Controller>() == null)
            {
                var sc1GO = new GameObject("Scenario1Controller");
                sc1GO.AddComponent<Scenario1Controller>();
            }

            // 5b. S'assurer que le Menu Poignet (Wrist Menu / Montre de Secours) est présent
            if (WristMenuController.Instance == null && Object.FindAnyObjectByType<WristMenuController>() == null)
            {
                var leftCtrl = GameObject.Find("Left Controller");
                if (leftCtrl == null && xrRig != null)
                {
                    var leftTransform = xrRig.transform.Find("Camera Offset/Left Controller");
                    if (leftTransform != null) leftCtrl = leftTransform.gameObject;
                }
                if (leftCtrl != null)
                {
                    leftCtrl.AddComponent<WristMenuController>();
                    Debug.Log("<color=#00FFAA>[RuntimeRescue]</color> WristMenuController attaché à Left Controller !");
                }
                else
                {
                    // En mode PC classique sans rig VR, attacher à la caméra avec décalage pour test avec la touche M
                    var mainCam = Camera.main;
                    if (mainCam != null)
                    {
                        var watchAnchor = new GameObject("WristWatch_DesktopAnchor");
                        watchAnchor.transform.SetParent(mainCam.transform, false);
                        watchAnchor.transform.localPosition = new Vector3(-0.25f, -0.18f, 0.55f);
                        watchAnchor.transform.localRotation = Quaternion.Euler(15f, 25f, -10f);
                        watchAnchor.AddComponent<WristMenuController>();
                        Debug.Log("<color=#00FFAA>[RuntimeRescue]</color> WristMenuController configuré en mode PC (Touche 'M') !");
                    }
                }
            }

            // 6. S'assurer que la flaque de carburant a un collider bien accessible au clic
            var fuelDanger = GameObject.Find("Danger_Carburant");
            if (fuelDanger != null)
            {
                var box = fuelDanger.GetComponent<BoxCollider>();
                if (box == null)
                {
                    var oldCol = fuelDanger.GetComponent<Collider>();
                    if (oldCol != null && !(oldCol is BoxCollider)) Object.Destroy(oldCol);
                    box = fuelDanger.AddComponent<BoxCollider>();
                }
                box.size = new Vector3(2.5f, 0.6f, 2.5f);
                box.center = new Vector3(0f, 0.25f, 0f);
            }

            // 7. S'assurer que la Victime est accessible au clic au sol
            GameObject victimGO = GameObject.Find("Victim");
            if (victimGO == null)
            {
                var allClick = Object.FindObjectsByType<ClickableObject>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var cv in allClick)
                {
                    if (cv.Category == ObjectCategory.Victime || cv.name.Contains("Victim") || cv.CompareTag("Victime"))
                    {
                        victimGO = cv.gameObject;
                        break;
                    }
                }
            }

            if (victimGO != null)
            {
                var vClick = victimGO.GetComponent<ClickableObject>();
                if (vClick == null) vClick = victimGO.AddComponent<ClickableObject>();
                vClick.SetIdentifierAndCategory("Victime", ObjectCategory.Victime);
                vClick.IsInteractive = true;
                vClick.SetupVictimClickZone();

                // S'assurer que la plaie du bras (ArmWound_Marker / WoundVisual) a un collider et un ClickableObject
                var woundObj = GameObject.Find("ArmWound_Marker") ?? GameObject.Find("WoundVisual");
                if (woundObj != null)
                {
                    var wCol = woundObj.GetComponent<SphereCollider>();
                    if (wCol == null) wCol = woundObj.AddComponent<SphereCollider>();
                    if (wCol != null)
                    {
                        wCol.radius = 0.5f;
                        wCol.isTrigger = false;
                    }
                    else
                    {
                        Debug.LogError("[RuntimeRescue] Could not add a SphereCollider to " + woundObj.name + ".");
                    }
                    var wClick = woundObj.GetComponent<ClickableObject>() ?? woundObj.AddComponent<ClickableObject>();
                    wClick.SetIdentifierAndCategory("PlaieBras", ObjectCategory.Victime);
                    wClick.IsInteractive = true;
                }
            }

            // 8. S'assurer que le contrôleur de cinématique d'ambulance existe
            if (AmbulanceCutsceneController.Instance == null && Object.FindAnyObjectByType<AmbulanceCutsceneController>() == null)
            {
                var cutsceneGO = new GameObject("AmbulanceCutsceneController");
                var cutsceneCtrl = cutsceneGO.AddComponent<AmbulanceCutsceneController>();
                cutsceneCtrl.EnsureAmbulanceVehicle();
                cutsceneCtrl.EnsureRescuerAgent();
            }

            // 9. S'assurer que la route a une largeur confortable et sécurisée (9.5m)
            var road = GameObject.Find("Road") ?? GameObject.Find("Road_Asphalt");
            if (road != null)
            {
                var s = road.transform.localScale;
                if (s.x < 8.5f)
                {
                    road.transform.localScale = new Vector3(9.5f, s.y, s.z);
                }
            }

            // 10. Embellissement visuel de l'éclairage ambiant (tons doux et professionnels)
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.52f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.32f, 0.28f);
            RenderSettings.ambientIntensity = 1.2f;

            // 11. S'assurer que le danger de circulation est incarné par la vraie voiture rétro 3D et non le cube rouge
            EnsureRetroCarDanger();
            EnsureSceneSolidsBlockPlayer();
        }

        private static void EnsureMedicalCompressExists()
        {
            if (GameObject.Find("Compresse_Sterile") != null) return;

            var kit = GameObject.Find("Trousse_Secours");
            if (kit == null)
            {
                Debug.LogError("[RuntimeRescue] Trousse_Secours was not found; cannot create the sterile compress.");
                return;
            }

            var compress = GameObject.CreatePrimitive(PrimitiveType.Cube);
            compress.name = "Compresse_Sterile";
            compress.transform.SetParent(kit.transform.parent != null ? kit.transform.parent : kit.transform);
            compress.transform.position = kit.transform.position + new Vector3(0.6f, -0.06f, 0f);
            compress.transform.localScale = new Vector3(0.42f, 0.1f, 0.34f);
            compress.tag = "Materiel";
            var click = compress.AddComponent<ClickableObject>();
            click.SetIdentifierAndCategory("Compresses", ObjectCategory.Materiel);
            click.IsInteractive = true;

            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null)
            {
                Debug.LogError("[RuntimeRescue] No supported shader was found for the sterile compress.");
                return;
            }

            var packageMaterial = new Material(shader) { color = new Color(0.96f, 0.96f, 0.92f) };
            compress.GetComponent<Renderer>().material = packageMaterial;

            var crossMaterial = new Material(shader) { color = new Color(0.9f, 0.08f, 0.08f) };
            CreateCompressCrossBar(compress.transform, "Cross_Vertical", new Vector3(0.32f, 0.15f, 0.68f), crossMaterial);
            CreateCompressCrossBar(compress.transform, "Cross_Horizontal", new Vector3(0.68f, 0.15f, 0.32f), crossMaterial);

            var labelObject = new GameObject("Compress_Label");
            labelObject.transform.SetParent(compress.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 0f, -0.51f);
            labelObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var compressScale = compress.transform.lossyScale;
            labelObject.transform.localScale = new Vector3(
                1f / compressScale.x,
                1f / compressScale.y,
                1f / compressScale.z);
            var label = labelObject.AddComponent<TextMesh>();
            label.text = "COMPRESSE";
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 64;
            label.characterSize = 0.03f;
            label.color = new Color(0.05f, 0.2f, 0.35f);

            Debug.Log("[RuntimeRescue] Created a visible sterile compress on the first-aid kit.");
        }

        private static void CreateCompressCrossBar(Transform parent, string name, Vector3 localScale, Material material)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = name;
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = new Vector3(0f, 0.52f, 0f);
            bar.transform.localScale = localScale;
            bar.GetComponent<Renderer>().material = material;
            Object.Destroy(bar.GetComponent<Collider>());
        }

        private static void EnsureSceneSolidsBlockPlayer()
        {
            var dressingRoot = GameObject.Find("Cinematic_Urban_Accident_Dressing");
            if (dressingRoot != null)
            {
                foreach (var child in dressingRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name != "Urban Building" &&
                        child.name != "Sidewalk" &&
                        child.name != "Raised Curb" &&
                        child.name != "Roadside Safety Barrier" &&
                        child.name != "Barrier Post")
                        continue;

                    var box = child.GetComponent<BoxCollider>();
                    if (box == null) box = child.gameObject.AddComponent<BoxCollider>();
                    box.enabled = true;
                    box.isTrigger = false;
                }
            }

            var vehicleNames = new[] { "Car", "Ambulance_Vehicle", "Simple Retro Car" };
            foreach (var vehicleName in vehicleNames)
            {
                var vehicle = GameObject.Find(vehicleName);
                if (vehicle == null) continue;

                var hasBounds = false;
                var localBounds = new Bounds();
                foreach (var renderer in vehicle.GetComponentsInChildren<Renderer>(true))
                {
                    if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer) ||
                        !renderer.enabled ||
                        renderer.GetComponentInParent<Canvas>() != null)
                        continue;

                    var bounds = renderer.bounds;
                    for (var corner = 0; corner < 8; corner++)
                    {
                        var worldPoint = new Vector3(
                            (corner & 1) == 0 ? bounds.min.x : bounds.max.x,
                            (corner & 2) == 0 ? bounds.min.y : bounds.max.y,
                            (corner & 4) == 0 ? bounds.min.z : bounds.max.z);
                        var localPoint = vehicle.transform.InverseTransformPoint(worldPoint);
                        if (!hasBounds)
                        {
                            localBounds = new Bounds(localPoint, Vector3.zero);
                            hasBounds = true;
                        }
                        else
                        {
                            localBounds.Encapsulate(localPoint);
                        }
                    }
                }

                if (!hasBounds) continue;
                var blocker = vehicle.GetComponent<BoxCollider>();
                if (blocker == null) blocker = vehicle.AddComponent<BoxCollider>();
                blocker.enabled = true;
                blocker.isTrigger = false;
                blocker.center = localBounds.center;
                blocker.size = Vector3.Max(localBounds.size, Vector3.one * 0.1f);
            }
        }

        private static void EnsureRetroCarDanger()
        {
            GameObject redCube = GameObject.Find("Danger_Circulation");
            bool redCubeIsPrimitive = false;

            if (redCube != null)
            {
                var mf = redCube.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.name.ToLower().Contains("cube"))
                {
                    redCubeIsPrimitive = true;
                }
            }

            GameObject retroCar = GameObject.Find("Danger_VoitureCirculation") 
                ?? GameObject.Find("Simple Retro Car") 
                ?? GameObject.Find("Simple Retro Car(Clone)");

            if (retroCar == null && redCube != null && !redCubeIsPrimitive)
            {
                retroCar = redCube;
            }

#if UNITY_EDITOR
            if (retroCar == null)
            {
                var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Polyeler/Simple Retro Car/Prefabs/Simple Retro Car.prefab");
                if (prefab != null)
                {
                    Transform parent = (redCube != null && redCubeIsPrimitive) ? redCube.transform.parent : null;
                    if (parent == null)
                    {
                        var props = GameObject.Find("--- DANGERS & MATERIEL ---");
                        if (props != null) parent = props.transform;
                    }

                    retroCar = Object.Instantiate(prefab, parent);
                }
            }
#endif

            if (retroCar != null)
            {
                if (redCube != null && redCube != retroCar && redCubeIsPrimitive)
                {
                    Object.Destroy(redCube);
                }

                retroCar.name = "Danger_Circulation";
                retroCar.tag = "Danger";

                // Placer sur la voie de gauche en approche si pas déjà positionné
                if (retroCar.transform.position.z < 2f || retroCar.transform.position.y > 1f)
                {
                    retroCar.transform.position = new Vector3(-1.85f, 0.0f, 8.5f);
                    retroCar.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                }

                var box = retroCar.GetComponent<BoxCollider>() ?? retroCar.AddComponent<BoxCollider>();
                box.size = new Vector3(2.0f, 1.6f, 4.4f);
                box.center = new Vector3(0f, 0.8f, 0f);

                var click = retroCar.GetComponent<ClickableObject>() ?? retroCar.AddComponent<ClickableObject>();
                click.SetIdentifierAndCategory("CirculationRoute", ObjectCategory.Danger);
                click.IsInteractive = true;
            }
        }
    }
}

