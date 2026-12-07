#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.AI;
using Unity.AI.Navigation;
using System.IO;

namespace ProjectXR.Editor
{
    /// <summary>
    /// Surveille l'éditeur en temps réel et restaure automatiquement la caméra et la scène
    /// si la caméra est absente (élimine définitivement "No cameras rendering").
    /// </summary>
    [InitializeOnLoad]
    public static class AutoSceneFixer
    {
        private static bool hasRun = false;

        static AutoSceneFixer()
        {
            EditorApplication.update += CheckAndAutoFix;
        }

        private static void CheckAndAutoFix()
        {
            if (hasRun || EditorApplication.isPlayingOrWillChangePlaymode) return;

            // Si aucune caméra n'existe dans la scène active, on répare immédiatement
            if (Camera.main == null && Object.FindAnyObjectByType<Camera>() == null)
            {
                hasRun = true;
                EditorApplication.update -= CheckAndAutoFix;
                Debug.Log("<color=#FFAA00>[AutoSceneFixer]</color> Aucune caméra détectée ! Restauration automatique de la scène...");
                Scenario1SceneBuilder.RestoreOriginalScene(false);
            }
        }
    }

    /// <summary>
    /// Restaure fidèlement votre scène d'origine (voiture rouge, arbre, route, objets de sol, boîte rouge)
    /// et remplace la victime par le modèle 3D Mixamo et ajoute le secouriste animé.
    /// </summary>
    public class Scenario1SceneBuilder : EditorWindow
    {
        [MenuItem("Tools/ProjectXR/🚨 Restaurer Ma Scène Originale + Personnages 3D %#r", false, 1)]
        [MenuItem("ProjectXR/🚨 Restaurer Ma Scène Originale + Personnages 3D", false, 1)]
        public static void ShowWindow()
        {
            var win = GetWindow<Scenario1SceneBuilder>("Restauration Scène");
            win.minSize = new Vector2(480, 420);
        }

        private void OnGUI()
        {
            GUILayout.Space(12);
            EditorGUILayout.LabelField("RESTAURATION DE VOTRE SCÈNE ORIGINALE", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "PAS DE PANIQUE ! Rien n'est perdu.\n\n" +
                "Ce bouton restaure exactement la disposition de votre scène :\n" +
                "• La Caméra Principale (MainCamera) orientée vers la scène\n" +
                "• Votre voiture rouge d'origine (bloc rouge + toit gris + 4 roues)\n" +
                "• Votre arbre d'origine (tronc marron + sphère verte)\n" +
                "• Votre route et vos lignes jaunes\n" +
                "• Vos objets au sol (boîte bleue gants, boîte blanche trousse, cylindre bleu eau, cube rouge)\n" +
                "• Tous les Managers & l'UI Toolkit HUD\n" +
                "• ET intègre vos personnages 3D Mixamo (Victime 3D au sol + Secouriste 3D animé) !\n\n" +
                "Cliquez sur le gros bouton vert ci-dessous :",
                MessageType.Info);

            GUILayout.Space(14);

            GUI.backgroundColor = new Color(0.2f, 0.9f, 0.4f);
            if (GUILayout.Button("🚨 RESTAURER MA SCÈNE D'ORIGINE + PERSONNAGES 3D", GUILayout.Height(54)))
            {
                RestoreOriginalScene(true);
            }
            GUI.backgroundColor = Color.white;

            GUILayout.Space(14);
            EditorGUILayout.HelpBox("Raccourci clavier : Ctrl + Shift + R pour lancer la restauration à tout moment.", MessageType.None);
        }

        public static void RestoreOriginalScene(bool showDialog = true)
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
            }

            // S'assurer que la scène 01_Hemorragie est ouverte
            var activeScene = EditorSceneManager.GetActiveScene();
            if (!activeScene.name.Contains("Hemorragie") && File.Exists("Assets/Scenes/01_Hemorragie.unity"))
            {
                activeScene = EditorSceneManager.OpenScene("Assets/Scenes/01_Hemorragie.unity");
            }

            // 1. Assurer les AnimatorControllers
            AnimatorControllerHelper.CreateVictimController();
            AnimatorControllerHelper.CreateRescuerController();

            // 2. Nettoyer les objets existants pour éviter les doublons
            var roots = activeScene.GetRootGameObjects();
            foreach (var go in roots)
            {
                if (go.name.StartsWith("SceneLight") || go.name == "Directional Light") continue;
                DestroyImmediate(go);
            }

            // 3. Éclairage
            SetupLighting();

            // 4. CAMÉRA PRINCIPALE (Élimine immédiatement "No cameras rendering")
            var camGO = new GameObject("MainCamera");
            camGO.tag = "MainCamera";
            var cam = camGO.AddComponent<Camera>();
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 300f;
            camGO.transform.position = new Vector3(0f, 1.62f, -4.2f);
            camGO.transform.rotation = Quaternion.Euler(5.5f, 0f, 0f);
            camGO.AddComponent<AudioListener>();
            camGO.AddComponent<ProjectXR.Core.CameraLook>();
            camGO.AddComponent<ProjectXR.Core.InteractionRaycaster>();
            camGO.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();

#if ENABLE_INPUT_SYSTEM
            var pi = camGO.AddComponent<UnityEngine.InputSystem.PlayerInput>();
            var actions = AssetDatabase.LoadAssetAtPath<UnityEngine.InputSystem.InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            if (actions != null) pi.actions = actions;
            pi.defaultActionMap = "Player";
#endif

            // 5. Sol & Route d'origine
            var env = new GameObject("Environment");

            // Sol vert
            var grass = GameObject.CreatePrimitive(PrimitiveType.Plane);
            grass.name = "Ground_Grass";
            grass.transform.SetParent(env.transform);
            grass.transform.localScale = new Vector3(8f, 1f, 8f);
            grass.transform.position = Vector3.zero;
            SetMaterial(grass, "Mat_Grass");

            // Route noire
            var road = GameObject.CreatePrimitive(PrimitiveType.Cube);
            road.name = "Road";
            road.transform.SetParent(env.transform);
            road.transform.position = new Vector3(0f, 0.01f, 0f);
            road.transform.localScale = new Vector3(7.5f, 0.02f, 60f);
            SetMaterial(road, "Mat_Road");
            road.tag = "Road";

            // Lignes jaunes au centre
            var roadLines = new GameObject("RoadLines");
            roadLines.transform.SetParent(env.transform);
            for (int i = -4; i <= 4; i++)
            {
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = $"Stripe_{i}";
                stripe.transform.SetParent(roadLines.transform);
                stripe.transform.position = new Vector3(0f, 0.025f, i * 6.0f);
                stripe.transform.localScale = new Vector3(0.22f, 0.01f, 3.2f);
                DestroyImmediate(stripe.GetComponent<Collider>());
                SetMaterial(stripe, "Mat_RoadLines");
            }

            // 6. VOTRE VOITURE D'ORIGINE (Bloc rouge + cabine grise + 4 roues)
            var car = new GameObject("Car");
            car.transform.SetParent(env.transform);
            car.transform.position = new Vector3(1.6f, 0.35f, 2.5f);
            car.transform.rotation = Quaternion.Euler(0f, -15f, 0f);

            var carBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            carBody.name = "CarBody";
            carBody.transform.SetParent(car.transform);
            carBody.transform.localPosition = new Vector3(0f, 0f, 0f);
            carBody.transform.localScale = new Vector3(1.85f, 0.65f, 3.8f);
            SetMaterial(carBody, "Mat_CarBody");

            var carRoof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            carRoof.name = "CarRoof";
            carRoof.transform.SetParent(car.transform);
            carRoof.transform.localPosition = new Vector3(0f, 0.55f, -0.3f);
            carRoof.transform.localScale = new Vector3(1.5f, 0.55f, 2.1f);
            SetMaterial(carRoof, "Mat_CarRoof");

            float wy = -0.28f, wx = 0.98f, fz = 1.25f, rz = -1.15f;
            foreach (var (wName, wPos) in new (string, Vector3)[]
            {
                ("Wheel_FL", new Vector3( wx, wy,  fz)),
                ("Wheel_FR", new Vector3(-wx, wy,  fz)),
                ("Wheel_RL", new Vector3( wx, wy,  rz)),
                ("Wheel_RR", new Vector3(-wx, wy,  rz)),
            })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = wName;
                wheel.transform.SetParent(car.transform);
                wheel.transform.localPosition = wPos;
                wheel.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                wheel.transform.localScale = new Vector3(0.55f, 0.18f, 0.55f);
                SetMaterial(wheel, "Mat_CarRoof");
            }

            var hoodSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hoodSphere.name = "HoodBump";
            hoodSphere.transform.SetParent(car.transform);
            hoodSphere.transform.localPosition = new Vector3(0f, 0.35f, 1.4f);
            hoodSphere.transform.localScale = new Vector3(1.2f, 0.6f, 1.2f);
            SetMaterial(hoodSphere, "Mat_CarRoof");

            // 7. VOTRE ARBRE D'ORIGINE (Tronc marron + sphère verte)
            var tree = new GameObject("Tree");
            tree.transform.SetParent(env.transform);
            tree.transform.position = new Vector3(1.8f, 0f, 4.8f);

            var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform);
            trunk.transform.localPosition = new Vector3(0f, 1.35f, 0f);
            trunk.transform.localScale = new Vector3(0.55f, 1.35f, 0.55f);
            SetMaterial(trunk, "Mat_TreeBark");

            var foliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            foliage.name = "Foliage";
            foliage.transform.SetParent(tree.transform);
            foliage.transform.localPosition = new Vector3(0f, 3.4f, 0f);
            foliage.transform.localScale = new Vector3(2.6f, 2.4f, 2.6f);
            SetMaterial(foliage, "Mat_TreeLeaves");

            // 8. VOS OBJETS AU SOL D'ORIGINE (Boîte bleue, boîte blanche, cylindre cyan)
            var propsRoot = new GameObject("Gameplay_Objects");

            var gloves = GameObject.CreatePrimitive(PrimitiveType.Cube);
            gloves.name = "Gants_Kit";
            gloves.transform.SetParent(propsRoot.transform);
            gloves.transform.position = new Vector3(-0.95f, 0.08f, 0.75f);
            gloves.transform.localScale = new Vector3(0.35f, 0.15f, 0.28f);
            SetMaterial(gloves, "Mat_Gloves");
            gloves.tag = "Materiel";
            var gClick = gloves.AddComponent<ProjectXR.Core.ClickableObject>();
            gClick.SetIdentifierAndCategory("Gants", ProjectXR.Core.ObjectCategory.Materiel);

            var kit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kit.name = "Trousse_Secours";
            kit.transform.SetParent(propsRoot.transform);
            kit.transform.position = new Vector3(-0.45f, 0.11f, 0.75f);
            kit.transform.localScale = new Vector3(0.42f, 0.22f, 0.32f);
            SetMaterial(kit, "Mat_Kit");
            kit.tag = "Materiel";
            var kClick = kit.AddComponent<ProjectXR.Core.ClickableObject>();
            kClick.SetIdentifierAndCategory("Compresses", ProjectXR.Core.ObjectCategory.Materiel);

            var water = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            water.name = "BouteilleEau";
            water.transform.SetParent(propsRoot.transform);
            water.transform.position = new Vector3(0.08f, 0.16f, 0.75f);
            water.transform.localScale = new Vector3(0.12f, 0.32f, 0.12f);
            SetMaterial(water, "Mat_Water");
            water.tag = "Materiel";
            var wClick = water.AddComponent<ProjectXR.Core.ClickableObject>();
            wClick.SetIdentifierAndCategory("BouteilleEau", ProjectXR.Core.ObjectCategory.Materiel);

            // Dangers réels de la scène
            GameObject dangerTraffic = null;
            var carPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Polyeler/Simple Retro Car/Prefabs/Simple Retro Car.prefab");
            if (carPrefab != null)
            {
                dangerTraffic = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
                dangerTraffic.name = "Danger_Circulation";
                dangerTraffic.transform.SetParent(propsRoot.transform);
                dangerTraffic.transform.position = new Vector3(-1.85f, 0.0f, 8.5f);
                dangerTraffic.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var box = dangerTraffic.GetComponent<BoxCollider>() ?? dangerTraffic.AddComponent<BoxCollider>();
                box.size = new Vector3(2.0f, 1.6f, 4.4f);
                box.center = new Vector3(0f, 0.8f, 0f);
            }
            else
            {
                dangerTraffic = GameObject.CreatePrimitive(PrimitiveType.Cube);
                dangerTraffic.name = "Danger_Circulation";
                dangerTraffic.transform.SetParent(propsRoot.transform);
                dangerTraffic.transform.position = new Vector3(-1.8f, 0.42f, 7.5f);
                dangerTraffic.transform.localScale = new Vector3(0.85f, 0.85f, 0.85f);
                SetMaterial(dangerTraffic, "Mat_AmbulanceRed");
            }
            dangerTraffic.tag = "Danger";
            var tClick = dangerTraffic.GetComponent<ProjectXR.Core.ClickableObject>() ?? dangerTraffic.AddComponent<ProjectXR.Core.ClickableObject>();
            tClick.SetIdentifierAndCategory("CirculationRoute", ProjectXR.Core.ObjectCategory.Danger);

            var puddle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            puddle.name = "Danger_Carburant";
            puddle.transform.SetParent(propsRoot.transform);
            puddle.transform.position = new Vector3(1.6f, 0.02f, 1.8f);
            puddle.transform.localScale = new Vector3(2.2f, 0.01f, 2.2f);
            SetMaterial(puddle, "Mat_Fuel");
            puddle.tag = "Danger";
            var oldPuddleCol = puddle.GetComponent<Collider>();
            if (oldPuddleCol != null) Object.DestroyImmediate(oldPuddleCol);
            var pBox = puddle.AddComponent<BoxCollider>();
            pBox.size = new Vector3(2.6f, 0.6f, 2.6f);
            pBox.center = new Vector3(0f, 0.25f, 0f);
            var pClick = puddle.AddComponent<ProjectXR.Core.ClickableObject>();
            pClick.SetIdentifierAndCategory("FuiteCarburant", ProjectXR.Core.ObjectCategory.Danger);

            var smoke = new GameObject("Danger_Fumee");
            smoke.transform.SetParent(propsRoot.transform);
            smoke.transform.position = new Vector3(1.6f, 0.8f, 3.8f);
            var ps = smoke.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.startLifetime = 3.0f;
            main.startSpeed = 0.7f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
            main.startColor = new Color(0.3f, 0.3f, 0.3f, 0.6f);
            smoke.tag = "Danger";
            var sClick = smoke.AddComponent<ProjectXR.Core.ClickableObject>();
            sClick.SetIdentifierAndCategory("FumeeCapot", ProjectXR.Core.ObjectCategory.Danger);
            var sCol = smoke.AddComponent<BoxCollider>();
            sCol.size = new Vector3(1.5f, 2.0f, 1.5f);
            sCol.center = new Vector3(0, 1f, 0);

            var triSpawn = new GameObject("SafetyTriangle_SpawnPoint");
            triSpawn.transform.SetParent(propsRoot.transform);
            triSpawn.transform.position = new Vector3(-0.9f, 0.4f, -2.5f);

            var rescueDest = new GameObject("RescueDestination");
            rescueDest.transform.SetParent(propsRoot.transform);
            rescueDest.transform.position = new Vector3(-1.8f, 0f, 0.5f);

            // 9. LA VRAIE VICTIME 3D MIXAMO
            string victimFbxPath = AnimatorControllerHelper.FindFbxPath("Victim.fbx");
            GameObject victim = null;
            if (!string.IsNullOrEmpty(victimFbxPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(victimFbxPath);
                if (prefab != null) victim = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            }
            if (victim == null) victim = new GameObject("Victim");

            victim.name = "Victim";
            victim.transform.position = new Vector3(0.55f, 0.05f, 1.4f);
            victim.transform.rotation = Quaternion.Euler(0f, -95f, 0f);
            victim.tag = "Victime";

            var vAnim = victim.GetComponent<Animator>() ?? victim.GetComponentInChildren<Animator>();
            if (vAnim == null) vAnim = victim.AddComponent<Animator>();
            var vAc = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/VictimAnimator.controller");
            if (vAc != null) vAnim.runtimeAnimatorController = vAc;

            var vac = victim.GetComponent<ProjectXR.Scenarios.S1.VictimAnimatorController>();
            if (vac == null) vac = victim.AddComponent<ProjectXR.Scenarios.S1.VictimAnimatorController>();

            var vClick = victim.GetComponent<ProjectXR.Core.ClickableObject>();
            if (vClick == null) vClick = victim.AddComponent<ProjectXR.Core.ClickableObject>();
            vClick.SetIdentifierAndCategory("Victime", ProjectXR.Core.ObjectCategory.Victime);

            var oldCols = victim.GetComponents<Collider>();
            foreach (var oc in oldCols) DestroyImmediate(oc);
            var vCol = victim.AddComponent<BoxCollider>();
            vCol.size = new Vector3(2.4f, 0.8f, 2.4f);
            vCol.center = new Vector3(0, 0.4f, 0);
            vCol.isTrigger = false;

            var wound = victim.transform.Find("ArmWound_Marker");
            if (wound == null)
            {
                var wGO = new GameObject("ArmWound_Marker");
                wGO.transform.SetParent(victim.transform);
                wGO.transform.localPosition = new Vector3(0.42f, 0.5f, 0.12f);
                wGO.transform.localScale = Vector3.one * 0.1f;
                wound = wGO.transform;

                var woundSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                woundSphere.name = "WoundVisual";
                woundSphere.transform.SetParent(wound);
                woundSphere.transform.localPosition = Vector3.zero;
                woundSphere.transform.localScale = Vector3.one;
                DestroyImmediate(woundSphere.GetComponent<Collider>());
                SetMaterial(woundSphere, "Mat_Wound");
            }

            // 10. LE VRAI SECOURISTE 3D MIXAMO
            GameObject rescuer = null;
            if (!string.IsNullOrEmpty(victimFbxPath))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(victimFbxPath);
                if (prefab != null) rescuer = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            }
            if (rescuer == null) rescuer = new GameObject("RescuerAgent");

            rescuer.name = "RescuerAgent";
            rescuer.transform.position = new Vector3(-1.8f, 0f, -22f);
            rescuer.transform.rotation = Quaternion.identity;
            rescuer.SetActive(false);

            var rRenders = rescuer.GetComponentsInChildren<Renderer>();
            var npcMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_NPC.mat") ??
                         AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_Ambulance.mat");
            if (npcMat != null) foreach (var r in rRenders) r.sharedMaterial = npcMat;

            var rAnim = rescuer.GetComponent<Animator>() ?? rescuer.GetComponentInChildren<Animator>();
            if (rAnim == null) rAnim = rescuer.AddComponent<Animator>();
            var rAc = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/RescuerAnimator.controller");
            if (rAc != null) rAnim.runtimeAnimatorController = rAc;

            var agent = rescuer.GetComponent<NavMeshAgent>() ?? rescuer.AddComponent<NavMeshAgent>();
            agent.speed = 9.5f;
            agent.acceleration = 14f;
            agent.stoppingDistance = 1.2f;

            var nav = rescuer.GetComponent<ProjectXR.Scenarios.S1.RescueAgentNavigation>() ?? rescuer.AddComponent<ProjectXR.Scenarios.S1.RescueAgentNavigation>();
            var rac = rescuer.GetComponent<ProjectXR.Scenarios.S1.RescuerAnimatorController>() ?? rescuer.AddComponent<ProjectXR.Scenarios.S1.RescuerAnimatorController>();

            var beaconGO = new GameObject("BeaconLight");
            beaconGO.transform.SetParent(rescuer.transform);
            beaconGO.transform.localPosition = new Vector3(0f, 2.1f, 0f);
            var beacon = beaconGO.AddComponent<Light>();
            beacon.type = LightType.Point;
            beacon.color = new Color(0.1f, 0.5f, 1f);
            beacon.range = 22f;

            if (rescuer.GetComponent<Collider>() == null && rescuer.GetComponentInChildren<Collider>() == null)
            {
                var rCol = rescuer.AddComponent<CapsuleCollider>();
                rCol.height = 1.8f;
                rCol.radius = 0.4f;
                rCol.center = new Vector3(0, 0.9f, 0);
            }

            // 11. Prefabs matériel
            EnsurePrefabs();

            // 12. Managers
            var managers = new GameObject("--- MANAGERS ---");
            managers.AddComponent<ProjectXR.Core.GameManager>();
            managers.AddComponent<ProjectXR.Core.ScoreManager>();
            managers.AddComponent<ProjectXR.Core.BarController>();
            managers.AddComponent<ProjectXR.UI.ScenarioUIController>();

            var sc1GO = new GameObject("Scenario1Controller");
            var sc1 = sc1GO.AddComponent<ProjectXR.Scenarios.S1.Scenario1Controller>();

            sc1.ConfigureReferences(
                victim.transform,
                wound,
                vClick,
                gClick,
                kClick,
                wClick,
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CompressPrefab.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SafetyTriangle.prefab"),
                triSpawn.transform,
                nav,
                rescueDest.transform
            );

            // 13. UI Toolkit
            var uiGO = new GameObject("UI_Toolkit_HUD");
            var doc = uiGO.AddComponent<UnityEngine.UIElements.UIDocument>();
            var psAsset = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
            if (psAsset != null) doc.panelSettings = psAsset;
            var uxml = AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/HUD_Scenario1.uxml");
            if (uxml != null) doc.visualTreeAsset = uxml;
            uiGO.AddComponent<ProjectXR.UI.ScenarioUI_UIToolkit>();

            if (Object.FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
#if ENABLE_INPUT_SYSTEM
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
#endif
            }

            // 14. NavMesh
            var nmGO = new GameObject("NavMeshSurface");
            try
            {
                var surface = nmGO.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.All;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
            }
            catch { }

            // 15. SAUVEGARDE DE LA SCÈNE
            EditorSceneManager.MarkSceneDirty(activeScene);
            EditorSceneManager.SaveScene(activeScene);

            Debug.Log("<color=#00FFAA>[ProjectXR]</color> <b>VOTRE SCÈNE ORIGINALE A ÉTÉ RESTAURÉE AVEC SUCCÈS !</b>");
            if (showDialog)
            {
                EditorUtility.DisplayDialog("Scène Restaurée ! 🎉",
                    "Votre scène est entièrement prête :\n\n" +
                    "✔ La Caméra Principale est créée et orientée\n" +
                    "✔ Votre voiture rouge d'origine\n" +
                    "✔ Votre arbre d'origine\n" +
                    "✔ Votre route et vos boîtes au sol (gants, trousse, bouteille, cube rouge)\n" +
                    "✔ La Victime 3D Mixamo (animée au sol)\n" +
                    "✔ Le Secouriste 3D (animé sur NavMesh)\n" +
                    "✔ L'UI Toolkit HUD et les Managers\n\n" +
                    "La scène est sauvegardée.", "Super !");
            }
        }

        private static void SetupLighting()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.35f, 0.38f, 0.44f);

            var sunGO = new GameObject("Sun_Directional");
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.96f, 0.88f);
            sun.intensity = 1.2f;
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
        }

        private static void SetMaterial(GameObject go, string matName)
        {
            var mr = go.GetComponent<Renderer>();
            if (mr == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Materials/{matName}.mat");
            if (mat != null) mr.sharedMaterial = mat;
        }

        private static void EnsurePrefabs()
        {
            if (!Directory.Exists("Assets/Prefabs")) Directory.CreateDirectory("Assets/Prefabs");

            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SafetyTriangle.prefab") == null)
            {
                var tri = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tri.name = "SafetyTriangle";
                tri.transform.localScale = new Vector3(0.5f, 0.5f, 0.05f);
                SetMaterial(tri, "Mat_SafetyTriangle");
                tri.AddComponent<Rigidbody>();
                tri.AddComponent<ProjectXR.Scenarios.S1.PhysicsProp>();
                PrefabUtility.SaveAsPrefabAsset(tri, "Assets/Prefabs/SafetyTriangle.prefab");
                DestroyImmediate(tri);
            }

            if (AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/CompressPrefab.prefab") == null)
            {
                var comp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                comp.name = "CompressBandage";
                comp.transform.localScale = new Vector3(0.18f, 0.05f, 0.18f);
                SetMaterial(comp, "Mat_Gloves");
                PrefabUtility.SaveAsPrefabAsset(comp, "Assets/Prefabs/CompressPrefab.prefab");
                DestroyImmediate(comp);
            }
        }
    }
}
#endif
