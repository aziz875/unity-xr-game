using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using ProjectXR.Environment;
using System.Collections.Generic;
using StringComparison = System.StringComparison;

namespace XRRescue.Editor
{
    public static class CinematicUrbanAccidentDressing
    {
        private const string ScenePath = "Assets/Scenes/01_Hemorragie_VR.unity";
        private const string RootName = "Cinematic_Urban_Accident_Dressing";
        private const string MaterialFolder = "Assets/Materials/UrbanAccident";

        [MenuItem("XR-Rescue/Apply Cinematic Urban Accident Dressing", false, 20)]
        public static void Apply()
        {
            ApplyDressing();
        }

        private static void ApplyDressing()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "Open 01_Hemorragie_VR.unity before applying this setup.", "OK");
                return;
            }

            if (GameObject.Find(RootName) != null)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "The dressing root already exists. It was left untouched to avoid deleting scene work.", "OK");
                return;
            }

            EnsureMaterialFolder();
            var materials = CreateMaterials();
            var root = new GameObject(RootName);
            SceneManager.MoveGameObjectToScene(root, scene);
            CaptureOriginalState(root.AddComponent<UrbanAccidentDressingBackup>());

            DressGroundAndRoad(materials);
            BuildSidewalks(root.transform, materials);
            BuildBuildings(root.transform, materials);
            BuildStreetFurniture(root.transform, materials);
            BuildCrossingsAndRoadDetails(root.transform, materials);
            BuildAccidentPerimeter(root.transform, materials);
            AddEmergencyLighting(root.transform, materials);
            AddSmoke(root.transform);
            SetCinematicLighting();

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CinematicUrbanAccidentDressing] Urban accident dressing added to " + ScenePath);
            EditorUtility.DisplayDialog("Urban accident dressing",
                "The urban accident environment has been added. Existing gameplay objects and interaction points were kept in place.", "OK");
        }

        [MenuItem("XR-Rescue/Revert Cinematic Urban Accident Dressing", false, 21)]
        public static void Revert()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "Open 01_Hemorragie_VR.unity before reverting this setup.", "OK");
                return;
            }

            var root = GameObject.Find(RootName);
            if (root == null)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "No generated dressing was found in this scene.", "OK");
                return;
            }

            var backup = root.GetComponent<UrbanAccidentDressingBackup>();
            if (backup == null)
            {
                Debug.LogError("[CinematicUrbanAccidentDressing] Original scene settings are unavailable; nothing was removed.");
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "The saved backup is missing, so the scene was left unchanged.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Revert urban accident dressing",
                    "Remove all objects under the generated dressing root and restore the original road, ground, and lighting? Generated material assets will be kept.",
                    "Revert", "Cancel"))
                return;

            RestoreOriginalState(backup);
            Undo.DestroyObjectImmediate(root);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("[CinematicUrbanAccidentDressing] Original scene appearance restored.");
            EditorUtility.DisplayDialog("Urban accident dressing",
                "The scene appearance has been restored. Generated materials remain in Assets/Materials/UrbanAccident.", "OK");
        }

        [MenuItem("XR-Rescue/Remove Urban Signs", false, 22)]
        public static void RemoveUrbanSigns()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "Open 01_Hemorragie_VR.unity before removing the urban signs.", "OK");
                return;
            }

            var root = GameObject.Find(RootName);
            if (root == null)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "No generated dressing was found in this scene.", "OK");
                return;
            }

            var objectsToRemove = new List<GameObject>();
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform.GetComponent<TextMesh>() == null &&
                    transform.name != "Shop Sign" &&
                    transform.name != "Street Sign Panel" &&
                    transform.name != "Street Sign Post")
                    continue;

                objectsToRemove.Add(transform.gameObject);
            }

            if (objectsToRemove.Count == 0)
            {
                EditorUtility.DisplayDialog("Urban accident dressing",
                    "No generated signs were found under the dressing root.", "OK");
                return;
            }

            foreach (var objectToRemove in objectsToRemove)
                Undo.DestroyObjectImmediate(objectToRemove);

            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("[CinematicUrbanAccidentDressing] Removed " + objectsToRemove.Count + " generated sign objects.");
            EditorUtility.DisplayDialog("Urban accident dressing",
                "Removed " + objectsToRemove.Count + " generated sign objects. Buildings and barriers were left in place. Review the scene, then save if you want to keep the change.", "OK");
        }

        private static void CaptureOriginalState(UrbanAccidentDressingBackup backup)
        {
            backup.originalGroundMaterial = GetSharedMaterial("Ground_Grass");
            backup.originalRoadMaterial = GetSharedMaterial("Road");

            var sunObject = GameObject.Find("Sun_Directional");
            backup.originalSun = sunObject != null ? sunObject.GetComponent<Light>() : null;
            if (backup.originalSun != null)
            {
                backup.originalSunColor = backup.originalSun.color;
                backup.originalSunIntensity = backup.originalSun.intensity;
                backup.originalSunRotation = backup.originalSun.transform.rotation;
            }

            backup.originalAmbientMode = RenderSettings.ambientMode;
            backup.originalAmbientSkyColor = RenderSettings.ambientSkyColor;
            backup.originalAmbientEquatorColor = RenderSettings.ambientEquatorColor;
            backup.originalAmbientGroundColor = RenderSettings.ambientGroundColor;
            backup.originalFog = RenderSettings.fog;
            backup.originalFogMode = RenderSettings.fogMode;
            backup.originalFogColor = RenderSettings.fogColor;
            backup.originalFogStartDistance = RenderSettings.fogStartDistance;
            backup.originalFogEndDistance = RenderSettings.fogEndDistance;
        }

        private static void RestoreOriginalState(UrbanAccidentDressingBackup backup)
        {
            RestoreSharedMaterial("Ground_Grass", backup.originalGroundMaterial);
            RestoreSharedMaterial("Road", backup.originalRoadMaterial);

            if (backup.originalSun != null)
            {
                backup.originalSun.color = backup.originalSunColor;
                backup.originalSun.intensity = backup.originalSunIntensity;
                backup.originalSun.transform.rotation = backup.originalSunRotation;
            }

            RenderSettings.ambientMode = backup.originalAmbientMode;
            RenderSettings.ambientSkyColor = backup.originalAmbientSkyColor;
            RenderSettings.ambientEquatorColor = backup.originalAmbientEquatorColor;
            RenderSettings.ambientGroundColor = backup.originalAmbientGroundColor;
            RenderSettings.fog = backup.originalFog;
            RenderSettings.fogMode = backup.originalFogMode;
            RenderSettings.fogColor = backup.originalFogColor;
            RenderSettings.fogStartDistance = backup.originalFogStartDistance;
            RenderSettings.fogEndDistance = backup.originalFogEndDistance;
        }

        private static Material GetSharedMaterial(string objectName)
        {
            var target = GameObject.Find(objectName);
            var renderer = target != null ? target.GetComponent<Renderer>() : null;
            return renderer != null ? renderer.sharedMaterial : null;
        }

        private static void RestoreSharedMaterial(string objectName, Material material)
        {
            var target = GameObject.Find(objectName);
            if (target == null)
                return;

            var renderer = target.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = material;
        }

        private static void EnsureMaterialFolder()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
                AssetDatabase.CreateFolder("Assets/Materials", "UrbanAccident");
        }

        private static SceneMaterials CreateMaterials()
        {
            return new SceneMaterials
            {
                ground = CreateMaterial("Urban Ground", new Color(0.20f, 0.23f, 0.27f), 0.05f, 0.18f),
                asphalt = CreateMaterial("Wet Asphalt", new Color(0.105f, 0.125f, 0.15f), 0.18f, 0.42f),
                concrete = CreateMaterial("Sidewalk Concrete", new Color(0.37f, 0.40f, 0.43f), 0.02f, 0.12f),
                curb = CreateMaterial("Curb Stone", new Color(0.57f, 0.59f, 0.60f), 0.0f, 0.1f),
                facadeA = CreateMaterial("Facade Blue Grey", new Color(0.27f, 0.33f, 0.39f), 0.0f, 0.15f),
                facadeB = CreateMaterial("Facade Warm Grey", new Color(0.42f, 0.37f, 0.33f), 0.0f, 0.12f),
                trim = CreateMaterial("Facade Trim", new Color(0.68f, 0.70f, 0.70f), 0.0f, 0.18f),
                glass = CreateMaterial("Night Window Glass", new Color(0.12f, 0.27f, 0.35f), 0.25f, 0.55f),
                windowLit = CreateMaterial("Lit Window", new Color(0.82f, 0.61f, 0.31f), 0.0f, 0.2f, new Color(0.85f, 0.43f, 0.12f)),
                metal = CreateMaterial("Urban Dark Metal", new Color(0.12f, 0.15f, 0.18f), 0.65f, 0.55f),
                white = CreateMaterial("Road Marking White", new Color(0.86f, 0.86f, 0.80f), 0.0f, 0.08f),
                yellow = CreateMaterial("Safety Yellow", new Color(1.0f, 0.53f, 0.05f), 0.0f, 0.1f),
                red = CreateMaterial("Emergency Red", new Color(0.72f, 0.025f, 0.035f), 0.0f, 0.15f, new Color(0.8f, 0.015f, 0.02f)),
                blue = CreateMaterial("Emergency Blue", new Color(0.025f, 0.15f, 0.75f), 0.0f, 0.15f, new Color(0.015f, 0.08f, 0.9f)),
                puddle = CreateMaterial("Road Puddle", new Color(0.045f, 0.065f, 0.085f), 0.35f, 0.9f)
            };
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness, Color? emission = null)
        {
            var path = MaterialFolder + "/" + name.Replace(" ", "_") + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Standard");
                if (shader == null)
                    throw new System.InvalidOperationException("Could not find a supported material shader.");

                material = new Material(shader);
                material.name = name;
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color"))
                material.SetColor("_Color", color);

            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void DressGroundAndRoad(SceneMaterials materials)
        {
            SetSharedMaterial("Ground_Grass", materials.ground);
            SetSharedMaterial("Road", materials.asphalt);
        }

        private static void SetSharedMaterial(string objectName, Material material)
        {
            var target = GameObject.Find(objectName);
            if (target == null)
            {
                Debug.LogWarning("[CinematicUrbanAccidentDressing] Could not find " + objectName + ".");
                return;
            }

            var renderer = target.GetComponent<Renderer>();
            if (renderer != null)
                renderer.sharedMaterial = material;
        }

        private static void BuildSidewalks(Transform parent, SceneMaterials materials)
        {
            for (var side = -1; side <= 1; side += 2)
            {
                var x = side * 5.85f;
                CreateBox(parent, "Sidewalk", new Vector3(x, 0.07f, 0), new Vector3(1.7f, 0.12f, 56), materials.concrete);
                CreateBox(parent, "Raised Curb", new Vector3(side * 4.98f, 0.09f, 0), new Vector3(0.22f, 0.18f, 56), materials.curb);
                CreateBox(parent, "Curb Safety Stripe", new Vector3(side * 4.84f, 0.035f, 0), new Vector3(0.045f, 0.025f, 56), materials.white);
            }
        }

        private static void BuildBuildings(Transform parent, SceneMaterials materials)
        {
            var centers = new[] { -19f, -6f, 8f, 21f };
            for (var side = -1; side <= 1; side += 2)
            {
                for (var i = 0; i < centers.Length; i++)
                {
                    var height = 8.5f + ((i + (side < 0 ? 1 : 0)) % 3) * 1.2f;
                    var center = new Vector3(side * 10.1f, height * 0.5f, centers[i]);
                    var facade = i % 2 == 0 ? materials.facadeA : materials.facadeB;
                    CreateBox(parent, "Urban Building", center, new Vector3(5.1f, height, 10.5f), facade, true);
                    CreateBox(parent, "Roof Parapet", new Vector3(center.x, height + 0.22f, center.z),
                        new Vector3(5.25f, 0.44f, 10.65f), materials.trim);
                    AddBuildingWindows(parent, side, center.x, centers[i], height, materials);
                    AddStorefront(parent, side, center.x, centers[i], materials);
                }
            }
        }

        private static void AddBuildingWindows(Transform parent, int side, float buildingX, float z, float height, SceneMaterials materials)
        {
            var frontX = buildingX - side * 2.56f;
            var floors = new[] { 2.4f, 4.9f, 7.3f };
            for (var floor = 0; floor < floors.Length; floor++)
            {
                if (floors[floor] > height - 0.5f)
                    continue;

                for (var column = -1; column <= 1; column += 2)
                {
                    var windowZ = z + column * 2.0f;
                    var lit = (floor + column + (side < 0 ? 1 : 0)) % 3 == 0;
                    CreateBox(parent, "Window Frame", new Vector3(frontX, floors[floor], windowZ),
                        new Vector3(0.12f, 1.55f, 1.55f), materials.trim);
                    CreateBox(parent, lit ? "Warm Lit Window" : "Dark Window",
                        new Vector3(frontX - side * 0.075f, floors[floor], windowZ),
                        new Vector3(0.035f, 1.3f, 1.3f), lit ? materials.windowLit : materials.glass);
                    CreateBox(parent, "Window Mullion", new Vector3(frontX - side * 0.1f, floors[floor], windowZ),
                        new Vector3(0.04f, 1.3f, 0.045f), materials.trim);
                }
            }
        }

        private static void AddStorefront(Transform parent, int side, float buildingX, float z, SceneMaterials materials)
        {
            var frontX = buildingX - side * 2.57f;
            CreateBox(parent, "Shopfront Glass", new Vector3(frontX - side * 0.1f, 0.85f, z),
                new Vector3(0.06f, 1.15f, 4.3f), materials.glass);
        }

        private static void BuildStreetFurniture(Transform parent, SceneMaterials materials)
        {
            var lampZ = new[] { -22f, -9f, 5f, 18f };
            for (var side = -1; side <= 1; side += 2)
            {
                foreach (var z in lampZ)
                    AddStreetLight(parent, side, z, materials);

                AddUtilityCabinet(parent, side, -2f, materials);
                AddTrashBin(parent, side, 10f, materials);
            }
        }

        private static void AddStreetLight(Transform parent, int side, float z, SceneMaterials materials)
        {
            var poleX = side * 6.45f;
            CreateCylinder(parent, "Streetlight Pole", new Vector3(poleX, 2.65f, z),
                new Vector3(0.09f, 2.65f, 0.09f), materials.metal);
            CreateBox(parent, "Streetlight Arm", new Vector3(side * 5.95f, 5.15f, z),
                new Vector3(1.05f, 0.09f, 0.09f), materials.metal);
            CreateBox(parent, "Streetlight Housing", new Vector3(side * 5.45f, 5.02f, z),
                new Vector3(0.5f, 0.18f, 0.32f), materials.trim);
            var lamp = CreateBox(parent, "Warm Streetlight", new Vector3(side * 5.42f, 4.91f, z),
                new Vector3(0.36f, 0.05f, 0.24f), materials.windowLit);
            var lightObject = new GameObject("Streetlight Glow");
            lightObject.transform.SetParent(parent, true);
            lightObject.transform.position = lamp.transform.position;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1.0f, 0.72f, 0.43f);
            light.intensity = 1.6f;
            light.range = 8f;
            light.shadows = LightShadows.None;
        }

        private static void AddUtilityCabinet(Transform parent, int side, float z, SceneMaterials materials)
        {
            CreateBox(parent, "Street Utility Cabinet", new Vector3(side * 6.15f, 0.65f, z),
                new Vector3(0.8f, 1.3f, 0.85f), materials.metal);
            CreateBox(parent, "Cabinet Warning Label", new Vector3(side * 5.73f, 0.72f, z),
                new Vector3(0.025f, 0.18f, 0.38f), materials.yellow);
        }

        private static void AddTrashBin(Transform parent, int side, float z, SceneMaterials materials)
        {
            CreateBox(parent, "Street Bin", new Vector3(side * 6.1f, 0.52f, z),
                new Vector3(0.58f, 1.04f, 0.62f), materials.metal);
            CreateBox(parent, "Bin Lid", new Vector3(side * 6.1f, 1.06f, z),
                new Vector3(0.65f, 0.1f, 0.68f), materials.trim);
        }

        private static void BuildCrossingsAndRoadDetails(Transform parent, SceneMaterials materials)
        {
            foreach (var z in new[] { -12f, 12f })
            {
                for (var x = -3.2f; x <= 3.21f; x += 1.05f)
                {
                    CreateBox(parent, "Pedestrian Crossing Mark", new Vector3(x, 0.035f, z),
                        new Vector3(0.62f, 0.025f, 1.6f), materials.white);
                }
            }

            var puddles = new[]
            {
                new Vector3(-3.45f, 0.027f, -10.0f),
                new Vector3(3.55f, 0.027f, 7.5f),
                new Vector3(-3.65f, 0.027f, 17.0f)
            };
            for (var i = 0; i < puddles.Length; i++)
            {
                var puddle = CreatePrimitive(parent, "Road Puddle", PrimitiveType.Sphere, puddles[i],
                    new Vector3(1.8f + i * 0.2f, 0.018f, 0.75f), materials.puddle);
            }
        }

        private static void BuildAccidentPerimeter(Transform parent, SceneMaterials materials)
        {
            var conePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Assets Storms/Cone/Prefabs/cone.prefab");
            var conePositions = new[]
            {
                new Vector3(-4.05f, 0.02f, -8.0f), new Vector3(-4.05f, 0.02f, -4.8f),
                new Vector3(-4.05f, 0.02f, -1.6f), new Vector3(4.05f, 0.02f, -8.0f),
                new Vector3(4.05f, 0.02f, -4.8f), new Vector3(4.05f, 0.02f, -1.6f),
                new Vector3(-3.55f, 0.02f, 5.8f), new Vector3(3.55f, 0.02f, 5.8f)
            };

            foreach (var position in conePositions)
            {
                if (conePrefab != null)
                {
                    var instance = PrefabUtility.InstantiatePrefab(conePrefab) as GameObject;
                    if (instance == null)
                        continue;
                    instance.name = "Accident Perimeter Cone";
                    instance.transform.SetParent(parent, true);
                    instance.transform.SetPositionAndRotation(position, Quaternion.identity);
                    instance.transform.localScale = Vector3.one * 0.68f;
                    foreach (var collider in instance.GetComponentsInChildren<Collider>())
                        collider.enabled = false;
                }
                else
                {
                    CreateCylinder(parent, "Safety Cone", position + Vector3.up * 0.35f,
                        new Vector3(0.28f, 0.35f, 0.28f), materials.yellow);
                }
            }

            foreach (var side in new[] { -1, 1 })
            {
                var x = side * 4.0f;
                CreateCylinder(parent, "Barrier Post", new Vector3(x, 0.72f, -9.2f),
                    new Vector3(0.07f, 0.72f, 0.07f), materials.metal);
                CreateCylinder(parent, "Barrier Post", new Vector3(x, 0.72f, 7.2f),
                    new Vector3(0.07f, 0.72f, 0.07f), materials.metal);
                CreateBox(parent, "Roadside Safety Barrier", new Vector3(x, 0.85f, -9.2f),
                    new Vector3(0.18f, 0.55f, 2.8f), materials.yellow);
                CreateBox(parent, "Barrier Reflector", new Vector3(x - side * 0.11f, 0.85f, -9.2f),
                    new Vector3(0.025f, 0.42f, 0.13f), materials.metal);
                CreateBox(parent, "Roadside Safety Barrier", new Vector3(x, 0.85f, 7.2f),
                    new Vector3(0.18f, 0.55f, 2.8f), materials.yellow);
                CreateBox(parent, "Barrier Reflector", new Vector3(x - side * 0.11f, 0.85f, 7.2f),
                    new Vector3(0.025f, 0.42f, 0.13f), materials.metal);
            }

        }

        private static void AddEmergencyLighting(Transform parent, SceneMaterials materials)
        {
            AddColoredEmergencyLight(parent, "Red Emergency Beacon", new Vector3(-3.2f, 2.3f, -3.0f), materials.red, new Color(1f, 0.035f, 0.02f));
            AddColoredEmergencyLight(parent, "Blue Emergency Beacon", new Vector3(3.2f, 2.3f, -3.0f), materials.blue, new Color(0.03f, 0.16f, 1f));
        }

        private static void AddColoredEmergencyLight(Transform parent, string name, Vector3 position, Material material, Color color)
        {
            CreateBox(parent, name, position, new Vector3(0.32f, 0.22f, 0.55f), material);
            var lightObject = new GameObject(name + " Glow");
            lightObject.transform.SetParent(parent, true);
            lightObject.transform.position = position;
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = 1.8f;
            light.range = 7f;
            light.shadows = LightShadows.None;
        }

        private static void AddSmoke(Transform parent)
        {
            var smoke = new GameObject("Accident Smoke Plume");
            smoke.transform.SetParent(parent, true);
            smoke.transform.position = new Vector3(2.4f, 1.6f, 4.6f);
            var system = smoke.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = 4.5f;
            main.startSpeed = 0.35f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startColor = new Color(0.25f, 0.28f, 0.31f, 0.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.rateOverTime = 5f;
            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 12f;
            shape.radius = 0.35f;
            var particleRenderer = smoke.GetComponent<ParticleSystemRenderer>();
            particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
            particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void SetCinematicLighting()
        {
            var sunObject = GameObject.Find("Sun_Directional");
            if (sunObject != null)
            {
                var sun = sunObject.GetComponent<Light>();
                if (sun != null)
                {
                    sun.color = new Color(0.68f, 0.78f, 1f);
                    sun.intensity = 0.65f;
                    sun.transform.rotation = Quaternion.Euler(38f, -32f, 0f);
                }
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.12f, 0.16f, 0.23f);
            RenderSettings.ambientEquatorColor = new Color(0.16f, 0.18f, 0.21f);
            RenderSettings.ambientGroundColor = new Color(0.055f, 0.065f, 0.08f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.16f, 0.19f, 0.24f);
            RenderSettings.fogStartDistance = 32f;
            RenderSettings.fogEndDistance = 62f;
        }

        private static GameObject CreateBox(Transform parent, string name, Vector3 position, Vector3 scale, Material material, bool solid = false)
        {
            return CreatePrimitive(parent, name, PrimitiveType.Cube, position, scale, material, solid);
        }

        private static GameObject CreateCylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material, bool solid = false)
        {
            return CreatePrimitive(parent, name, PrimitiveType.Cylinder, position, scale, material, solid);
        }

        private static GameObject CreatePrimitive(Transform parent, string name, PrimitiveType type,
            Vector3 position, Vector3 scale, Material material, bool solid = false)
        {
            var instance = GameObject.CreatePrimitive(type);
            instance.name = name;
            instance.transform.SetParent(parent, true);
            instance.transform.SetPositionAndRotation(position, Quaternion.identity);
            instance.transform.localScale = scale;
            var collider = instance.GetComponent<Collider>();
            if (collider != null && !solid)
                Object.DestroyImmediate(collider);
            var renderer = instance.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
            }
            return instance;
        }

        [MenuItem("XR-Rescue/Make Cars & Buildings Solid", false, 23)]
        public static void MakeSceneSolidsBlockPlayer()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded || scene.path != ScenePath)
            {
                EditorUtility.DisplayDialog("Scene collision",
                    "Open 01_Hemorragie_VR.unity before setting up collisions.", "OK");
                return;
            }

            var root = GameObject.Find(RootName);
            if (root == null)
            {
                EditorUtility.DisplayDialog("Scene collision",
                    "The urban dressing root was not found. Apply the urban accident dressing first.", "OK");
                return;
            }

            var changed = 0;
            foreach (var transform in root.GetComponentsInChildren<Transform>(true))
            {
                if (transform.name == "Urban Building" ||
                    transform.name == "Sidewalk" ||
                    transform.name == "Raised Curb" ||
                    transform.name == "Roadside Safety Barrier" ||
                    transform.name == "Barrier Post")
                {
                    if (EnsureBoxCollider(transform.gameObject))
                        changed++;
                }
            }

            var vehicleNames = new[] { "Car", "Ambulance_Vehicle", "Simple Retro Car" };
            foreach (var vehicleName in vehicleNames)
            {
                var vehicle = GameObject.Find(vehicleName);
                if (vehicle != null && EnsureVehicleCollider(vehicle))
                    changed++;
            }

            var overlaysRemoved = RemoveDrivingInstructionOverlays(scene);
            if (changed > 0 || overlaysRemoved > 0)
                EditorSceneManager.MarkSceneDirty(scene);

            Debug.Log("[CinematicUrbanAccidentDressing] Added " + changed +
                " solid collider(s); removed " + overlaysRemoved + " driving control overlay(s).");
            EditorUtility.DisplayDialog("Scene collision",
                "Updated " + changed + " solid collider(s) and removed " + overlaysRemoved +
                " driving control overlay(s). Review the scene, then save to keep these changes.", "OK");
        }

        private static bool EnsureBoxCollider(GameObject target)
        {
            var collider = target.GetComponent<BoxCollider>();
            if (collider == null)
            {
                Undo.AddComponent<BoxCollider>(target);
                return true;
            }

            if (!collider.enabled || collider.isTrigger)
            {
                Undo.RecordObject(collider, "Enable solid collider");
                collider.enabled = true;
                collider.isTrigger = false;
                return true;
            }

            return false;
        }

        private static bool EnsureVehicleCollider(GameObject vehicle)
        {
            var existing = vehicle.GetComponents<Collider>();
            foreach (var collider in existing)
            {
                if (collider.enabled && !collider.isTrigger)
                    return false;
            }

            var renderers = vehicle.GetComponentsInChildren<Renderer>(true);
            var hasBounds = false;
            var localBounds = new Bounds();
            foreach (var renderer in renderers)
            {
                if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer) ||
                    !renderer.enabled ||
                    renderer.GetComponentInParent<Canvas>() != null ||
                    renderer.name.IndexOf("overlay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    renderer.name.IndexOf("control", StringComparison.OrdinalIgnoreCase) >= 0)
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

            if (!hasBounds)
            {
                Debug.LogWarning("[CinematicUrbanAccidentDressing] No renderable vehicle bounds found for " + vehicle.name + ".");
                return false;
            }

            var blocker = Undo.AddComponent<BoxCollider>(vehicle);
            blocker.center = localBounds.center;
            blocker.size = Vector3.Max(localBounds.size, Vector3.one * 0.1f);
            return true;
        }

        private static int RemoveDrivingInstructionOverlays(Scene scene)
        {
            var removed = 0;
            foreach (var rootObject in scene.GetRootGameObjects())
            {
                var textComponents = rootObject.GetComponentsInChildren<TMPro.TMP_Text>(true);
                foreach (var text in textComponents)
                {
                    if (text.text.IndexOf("Start Car - Alt", StringComparison.OrdinalIgnoreCase) < 0)
                        continue;

                    var panel = text.transform.parent;
                    if (panel != null && panel.name == "Background")
                    {
                        if (!panel.gameObject.activeSelf)
                            continue;

                        Undo.RecordObject(panel.gameObject, "Remove driving control overlay");
                        panel.gameObject.SetActive(false);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(panel.gameObject);
                    }
                    else
                    {
                        if (!text.enabled)
                            continue;

                        Undo.RecordObject(text, "Remove driving control text");
                        text.enabled = false;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(text);
                    }
                    removed++;
                }
            }

            return removed;
        }

        private sealed class SceneMaterials
        {
            public Material ground;
            public Material asphalt;
            public Material concrete;
            public Material curb;
            public Material facadeA;
            public Material facadeB;
            public Material trim;
            public Material glass;
            public Material windowLit;
            public Material metal;
            public Material white;
            public Material yellow;
            public Material red;
            public Material blue;
            public Material puddle;
        }
    }
}
