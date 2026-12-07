using System.Collections;
using UnityEngine;
using ProjectXR.Core;
using ProjectXR.UI;

namespace ProjectXR.Scenarios.S1
{
    /// <summary>
    /// Contrôleur de la cinématique finale de l'ambulance et des secours :
    /// 1. L'ambulance arrive sur les lieux avec gyrophares stroboscopiques et sirène SAMU 2-tons.
    /// 2. L'ambulance se gare proprement à côté de l'accident sur la voie de gauche.
    /// 3. Le secouriste 3D descend de l'ambulance et marche jusqu'à la victime (Mixamo Walk).
    /// 4. Le secouriste s'accroupit au chevet de la victime pour vérifier ses constantes vitales (Mixamo ArriveKneeling).
    /// 5. Dialogue de transmission médicale et prise en charge.
    /// 6. Évacuation : la victime sur brancard et le secouriste montent dans l'ambulance.
    /// 7. L'ambulance repart en trombe vers le CHU dans le lointain.
    /// 8. Déclenchement de l'écran de fin et validation avec succès du scénario !
    /// </summary>
    public class AmbulanceCutsceneController : MonoBehaviour
    {
        public static AmbulanceCutsceneController Instance { get; private set; }

        [Header("Références")]
        [SerializeField] private GameObject ambulanceObject;
        [SerializeField] private GameObject rescuerObject;
        [SerializeField] private GameObject victimObject;

        private AudioSource sirenAudio;
        private Light blueBeacon;
        private Light redBeacon;
        private bool isCutsceneRunning = false;

        public bool IsCutsceneRunning => isCutsceneRunning;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            ResolveReferences();
            if (ambulanceObject != null && !isCutsceneRunning)
            {
                ambulanceObject.SetActive(false);
            }
        }

        public void ResolveReferences()
        {
            if (victimObject == null)
            {
                var v = GameObject.Find("Victim");
                if (v != null) victimObject = v;
                else
                {
                    var allT = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var t in allT)
                    {
                        if (t != null && t.gameObject.name == "Victim")
                        {
                            victimObject = t.gameObject;
                            break;
                        }
                    }
                }
            }

            if (rescuerObject == null)
            {
                var r = GameObject.Find("RescuerAgent");
                if (r != null) rescuerObject = r;
                else
                {
                    var allT = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var t in allT)
                    {
                        if (t != null && t.gameObject.name == "RescuerAgent")
                        {
                            rescuerObject = t.gameObject;
                            break;
                        }
                    }
                }
            }

            if (ambulanceObject == null)
            {
                var amb = GameObject.Find("Ambulance_Vehicle");
                if (amb != null) ambulanceObject = amb;
                else
                {
                    var allT = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var t in allT)
                    {
                        if (t != null && t.gameObject.name == "Ambulance_Vehicle")
                        {
                            ambulanceObject = t.gameObject;
                            break;
                        }
                    }
                }
            }
        }

        /// <summary>
        /// S'assure que le secouriste 3D existe, a le bon contrôleur d'animation et est prêt.
        /// </summary>
        public GameObject EnsureRescuerAgent()
        {
            ResolveReferences();

#if UNITY_EDITOR
            // 1. Chercher le modèle FBX dédié du secouriste (chad.fbx, Chad.fbx, Rescuer.fbx...)
            GameObject chadPrefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/characters/chad.fbx")
                                 ?? UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/characters/Chad.fbx")
                                 ?? UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/characters/Rescuer.fbx");

            // 2. Si un secouriste existe déjà dans la scène mais qu'il est basé sur la victime (ancien setup Remy), le détruire
            if (rescuerObject != null && chadPrefab != null)
            {
                bool isOldVictimMesh = false;
                foreach (var smr in rescuerObject.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.sharedMesh != null && (smr.sharedMesh.name.Contains("Remy") || smr.sharedMesh.name.Contains("Victim")))
                    {
                        isOldVictimMesh = true;
                        break;
                    }
                }

                if (isOldVictimMesh)
                {
                    Debug.Log("<color=yellow>[AmbulanceCutscene] Remplacement de l'ancien secouriste (clone de la victime) par le nouveau Chad 3D !</color>");
                    if (Application.isPlaying) Destroy(rescuerObject);
                    else DestroyImmediate(rescuerObject);
                    rescuerObject = null;
                }
            }

            if (rescuerObject != null)
            {
                NormalizeRescuerScale(rescuerObject);
                return rescuerObject;
            }

            GameObject prefab = chadPrefab;
            if (prefab == null)
            {
                var candidateGuids = UnityEditor.AssetDatabase.FindAssets("t:Model", new[] { "Assets/characters" });
                foreach (var guid in candidateGuids)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
                    if (path.EndsWith("Victim.fbx", System.StringComparison.OrdinalIgnoreCase)) continue;
                    if (path.Contains("Arrive") || path.Contains("Idle") || path.Contains("Walk")) continue;

                    var candidate = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (candidate != null && candidate.GetComponentInChildren<SkinnedMeshRenderer>() != null)
                    {
                        prefab = candidate;
                        break;
                    }
                }
            }

            bool isFallbackVictim = false;
            // Si aucun FBX dédié n'est présent, fallback sur la victime
            if (prefab == null)
            {
                prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/characters/Victim.fbx");
                isFallbackVictim = true;
            }

            if (prefab != null)
            {
                rescuerObject = Object.Instantiate(prefab);
                rescuerObject.name = "RescuerAgent";
                rescuerObject.SetActive(false);

                var anim = rescuerObject.GetComponent<Animator>();
                var ctrl = UnityEditor.AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/RescuerAnimator.controller");
                if (anim != null && ctrl != null)
                {
                    anim.runtimeAnimatorController = ctrl;
                }

                // Si c'est un fallback sur le modèle de victime, appliquer la tenue de secouriste pour le différencier
                if (isFallbackVictim)
                {
                    var matUniform = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_RescuerUniform.mat")
                                     ?? UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_NPC.mat");
                    if (matUniform != null)
                    {
                        foreach (var rend in rescuerObject.GetComponentsInChildren<Renderer>())
                        {
                            rend.material = matUniform;
                        }
                    }
                }

                NormalizeRescuerScale(rescuerObject);
            }
#endif
            return rescuerObject;
        }

        /// <summary>
        /// Normalise automatiquement l'échelle du secouriste pour qu'il ait une vraie taille humaine adulte (1m78),
        /// rigoureusement identique au gabarit de la victime.
        /// </summary>
        private static void NormalizeRescuerScale(GameObject go)
        {
            if (go == null) return;

            bool wasActive = go.activeSelf;
            if (!wasActive) go.SetActive(true);

            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                go.transform.localScale = Vector3.one;
                if (!wasActive) go.SetActive(false);
                return;
            }

            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                b.Encapsulate(renderers[i].bounds);
            }

            float currentHeight = b.size.y;
            if (currentHeight < 0.1f)
            {
                var smr = go.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (smr != null && smr.sharedMesh != null)
                {
                    currentHeight = smr.sharedMesh.bounds.size.y;
                }
            }

            // Hauteur adulte normale : 1.78m (correspondant exactement aux proportions de la victime)
            float targetHeight = 1.78f;

            if (currentHeight > 0.1f)
            {
                if (currentHeight >= 1.65f && currentHeight <= 1.95f)
                {
                    go.transform.localScale = Vector3.one;
                    Debug.Log($"<color=green>[AmbulanceCutscene] Chad a une taille adulte naturelle ({currentHeight:F2}m). Échelle fixée à 1.0.</color>");
                }
                else
                {
                    float currentScale = go.transform.localScale.y;
                    if (currentScale < 0.001f) currentScale = 1.0f;
                    float factor = (targetHeight / currentHeight) * currentScale;
                    go.transform.localScale = Vector3.one * factor;
                    Debug.Log($"<color=green>[AmbulanceCutscene] Échelle de Chad ajustée pour correspondre parfaitement à la victime : hauteur={targetHeight:F2}m (facteur={factor:F3})</color>");
                }
            }
            else
            {
                go.transform.localScale = Vector3.one;
            }

            if (!wasActive) go.SetActive(false);
        }

        /// <summary>
        /// Construit procéduralement le véhicule ambulance 3D complet avec gyrophares et sirène.
        /// </summary>
        public GameObject EnsureAmbulanceVehicle()
        {
            if (ambulanceObject != null) return ambulanceObject;
            ResolveReferences();
            if (ambulanceObject != null) return ambulanceObject;

            Material matWhite = Resources.Load<Material>("Mat_Ambulance");
            Material matRed   = Resources.Load<Material>("Mat_AmbulanceRed");
            Material matDark  = Resources.Load<Material>("Mat_CarRoof");

#if UNITY_EDITOR
            if (matWhite == null) matWhite = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_Ambulance.mat");
            if (matRed == null)   matRed   = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_AmbulanceRed.mat");
            if (matDark == null)  matDark  = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CarRoof.mat");
#endif

            var amb = new GameObject("Ambulance_Vehicle");
            amb.transform.position = new Vector3(-2.2f, 0f, -36f);
            amb.transform.rotation = Quaternion.identity;

            // 1. Corps principal du fourgon (Blanc)
            var vanBody = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vanBody.name = "Van_Body";
            vanBody.transform.SetParent(amb.transform, false);
            vanBody.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            vanBody.transform.localScale = new Vector3(2.15f, 1.85f, 4.8f);
            if (matWhite != null) vanBody.GetComponent<Renderer>().sharedMaterial = matWhite;
            Destroy(vanBody.GetComponent<Collider>());

            // 2. Capot avant moteur (Blanc)
            var hood = GameObject.CreatePrimitive(PrimitiveType.Cube);
            hood.name = "Van_Hood";
            hood.transform.SetParent(amb.transform, false);
            hood.transform.localPosition = new Vector3(0f, 0.92f, 2.95f);
            hood.transform.localScale = new Vector3(2.05f, 1.15f, 1.3f);
            if (matWhite != null) hood.GetComponent<Renderer>().sharedMaterial = matWhite;
            Destroy(hood.GetComponent<Collider>());

            // 3. Pare-brise (Foncé)
            var windshield = GameObject.CreatePrimitive(PrimitiveType.Cube);
            windshield.name = "Windshield";
            windshield.transform.SetParent(amb.transform, false);
            windshield.transform.localPosition = new Vector3(0f, 1.65f, 2.38f);
            windshield.transform.localScale = new Vector3(2.08f, 0.72f, 0.15f);
            if (matDark != null) windshield.GetComponent<Renderer>().sharedMaterial = matDark;
            Destroy(windshield.GetComponent<Collider>());

            // 4. Vitres latérales (Foncé)
            foreach (var (wName, xPos) in new (string, float)[] { ("Win_L", -1.09f), ("Win_R", 1.09f) })
            {
                var win = GameObject.CreatePrimitive(PrimitiveType.Cube);
                win.name = wName;
                win.transform.SetParent(amb.transform, false);
                win.transform.localPosition = new Vector3(xPos, 1.65f, 0.3f);
                win.transform.localScale = new Vector3(0.04f, 0.6f, 2.2f);
                if (matDark != null) win.GetComponent<Renderer>().sharedMaterial = matDark;
                Destroy(win.GetComponent<Collider>());
            }

            // 5. Bandes rouges et croix médicale d'urgence
            foreach (var (cSide, xPos) in new (string, float)[] { ("Cross_L", -1.09f), ("Cross_R", 1.09f) })
            {
                // Barre horizontale croix
                var ch = GameObject.CreatePrimitive(PrimitiveType.Cube);
                ch.name = $"{cSide}_H";
                ch.transform.SetParent(amb.transform, false);
                ch.transform.localPosition = new Vector3(xPos, 1.15f, -0.6f);
                ch.transform.localScale = new Vector3(0.04f, 0.32f, 0.95f);
                if (matRed != null) ch.GetComponent<Renderer>().sharedMaterial = matRed;
                Destroy(ch.GetComponent<Collider>());

                // Barre verticale croix
                var cv = GameObject.CreatePrimitive(PrimitiveType.Cube);
                cv.name = $"{cSide}_V";
                cv.transform.SetParent(amb.transform, false);
                cv.transform.localPosition = new Vector3(xPos, 1.15f, -0.6f);
                cv.transform.localScale = new Vector3(0.04f, 0.95f, 0.32f);
                if (matRed != null) cv.GetComponent<Renderer>().sharedMaterial = matRed;
                Destroy(cv.GetComponent<Collider>());

                // Bande d'urgence
                var stripe = GameObject.CreatePrimitive(PrimitiveType.Cube);
                stripe.name = $"{cSide}_Stripe";
                stripe.transform.SetParent(amb.transform, false);
                stripe.transform.localPosition = new Vector3(xPos, 0.45f, 0.2f);
                stripe.transform.localScale = new Vector3(0.04f, 0.16f, 4.2f);
                if (matRed != null) stripe.GetComponent<Renderer>().sharedMaterial = matRed;
                Destroy(stripe.GetComponent<Collider>());
            }

            // 6. Roues (4 cylindres noirs)
            foreach (var (wName, wPos) in new (string, Vector3)[]
            {
                ("Wheel_FL", new Vector3( 1.12f, 0.38f,  2.0f)),
                ("Wheel_FR", new Vector3(-1.12f, 0.38f,  2.0f)),
                ("Wheel_RL", new Vector3( 1.12f, 0.38f, -1.6f)),
                ("Wheel_RR", new Vector3(-1.12f, 0.38f, -1.6f)),
            })
            {
                var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = wName;
                wheel.transform.SetParent(amb.transform, false);
                wheel.transform.localPosition = wPos;
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.68f, 0.18f, 0.68f);
                if (matDark != null) wheel.GetComponent<Renderer>().sharedMaterial = matDark;
                Destroy(wheel.GetComponent<Collider>());
            }

            // 7. Barre de gyrophares sur le toit
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "LightBar";
            bar.transform.SetParent(amb.transform, false);
            bar.transform.localPosition = new Vector3(0f, 2.22f, 1.4f);
            bar.transform.localScale = new Vector3(1.4f, 0.14f, 0.3f);
            if (matDark != null) bar.GetComponent<Renderer>().sharedMaterial = matDark;
            Destroy(bar.GetComponent<Collider>());

            // Gyrophare Bleu (Gauche)
            var blueGO = new GameObject("Beacon_Blue");
            blueGO.transform.SetParent(amb.transform, false);
            blueGO.transform.localPosition = new Vector3(-0.55f, 2.35f, 1.4f);
            blueBeacon = blueGO.AddComponent<Light>();
            blueBeacon.type = LightType.Point;
            blueBeacon.color = new Color(0.1f, 0.5f, 1f);
            blueBeacon.range = 22f;
            blueBeacon.intensity = 4f;

            // Gyrophare Rouge (Droite)
            var redGO = new GameObject("Beacon_Red");
            redGO.transform.SetParent(amb.transform, false);
            redGO.transform.localPosition = new Vector3(0.55f, 2.35f, 1.4f);
            redBeacon = redGO.AddComponent<Light>();
            redBeacon.type = LightType.Point;
            redBeacon.color = new Color(1f, 0.15f, 0.15f);
            redBeacon.range = 22f;
            redBeacon.intensity = 4f;

            // 8. Sirène audio SAMU synthétisée
            sirenAudio = amb.AddComponent<AudioSource>();
            sirenAudio.clip = CreateSirenClip();
            sirenAudio.loop = true;
            sirenAudio.spatialBlend = 0.6f;
            sirenAudio.minDistance = 3f;
            sirenAudio.maxDistance = 60f;
            sirenAudio.volume = 0.55f;

            ambulanceObject = amb;
            return ambulanceObject;
        }

        /// <summary>
        /// Génère un clip audio procédural de sirène SAMU 2-tons (Ta-Tu-Ta-Tu).
        /// </summary>
        private static AudioClip CreateSirenClip()
        {
            int sampleRate = 44100;
            float duration = 1.6f;
            int sampleCount = (int)(sampleRate * duration);
            float[] samples = new float[sampleCount];

            float freqHigh = 554.37f; // C#5
            float freqLow  = 440.00f; // A4

            for (int i = 0; i < sampleCount; i++)
            {
                float t = (float)i / sampleRate;
                float freq = (t < 0.8f) ? freqHigh : freqLow;
                samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * 0.4f;
            }

            AudioClip clip = AudioClip.Create("SAMU_Siren", sampleCount, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        /// <summary>
        /// Lance la séquence complète cinématique d'arrivée, de prise en charge et d'évacuation.
        /// </summary>
        public void PlayFullCutscene(Transform victimTrans, GameObject rescuerGO, System.Action onComplete)
        {
            if (isCutsceneRunning) return;
            StopAllCoroutines();
            StartCoroutine(FullCutsceneRoutine(victimTrans, rescuerGO, onComplete));
        }

        private IEnumerator FullCutsceneRoutine(Transform victimTrans, GameObject rescuerGO, System.Action onComplete)
        {
            isCutsceneRunning = true;
            if (victimTrans != null) victimObject = victimTrans.gameObject;
            if (rescuerGO != null) rescuerObject = rescuerGO;

            EnsureRescuerAgent();
            EnsureAmbulanceVehicle();

            if (ambulanceObject == null)
            {
                Debug.LogWarning("[Cutscene] Ambulance introuvable, fin immédiate.");
                isCutsceneRunning = false;
                onComplete?.Invoke();
                yield break;
            }

            // Couper immédiatement toute physique, ZQSD et rotation souris sur TOUTES les caméras
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                var camRb = mainCam.GetComponent<Rigidbody>();
                if (camRb != null)
                {
                    camRb.isKinematic = true;
                    camRb.detectCollisions = false;
#if UNITY_6000_0_OR_NEWER
                    camRb.linearVelocity = Vector3.zero;
#else
                    camRb.velocity = Vector3.zero;
#endif
                }
                var camCol = mainCam.GetComponent<Collider>();
                if (camCol != null) camCol.enabled = false;
            }

            var allCamLooks = Object.FindObjectsByType<CameraLook>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var cl in allCamLooks)
            {
                if (cl != null)
                {
                    cl.SetCutsceneMode(true);
                    cl.enabled = false;
                }
            }

            // Désactiver les composants de navigation pour un contrôle direct parfait des animations
            if (rescuerObject != null)
            {
                var navAgent = rescuerObject.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (navAgent != null) navAgent.enabled = false;

                var rescueNav = rescuerObject.GetComponent<RescueAgentNavigation>();
                if (rescueNav != null) rescueNav.enabled = false;

                var animCtrl = rescuerObject.GetComponent<RescuerAnimatorController>();
                if (animCtrl != null) animCtrl.enabled = false;

                rescuerObject.SetActive(false);
            }

            // Position de départ de l'ambulance (sur la voie gauche élargie)
            ambulanceObject.SetActive(true);
            Vector3 startAmbPos = new Vector3(-2.8f, 0f, -48f);
            Vector3 parkAmbPos  = new Vector3(-2.8f, 0f, -0.6f);
            ambulanceObject.transform.position = startAmbPos;
            ambulanceObject.transform.rotation = Quaternion.identity;

            if (sirenAudio != null) sirenAudio.Play();

            Vector3 camStartPos = mainCam != null ? mainCam.transform.position : new Vector3(0f, 1.62f, -4.2f);
            Quaternion camStartRot = mainCam != null ? mainCam.transform.rotation : Quaternion.identity;

            // =========================================================================
            // ACTE 1 : L'AMBULANCE ARRIVE SUR LES LIEUX ET SE GARE (3.6s)
            // Cadrage cinématographique large et ultra-fluide (sans aucune secousse)
            // =========================================================================
            ScenarioUIController.Instance?.UpdateStepPrompt("🚨 Les secours d'urgence (SAMU / SMUR) arrivent sur les lieux !");

            Vector3 shot1CamPos = new Vector3(-0.8f, 2.5f, -7.5f);
            Quaternion shot1CamRot = Quaternion.Euler(13f, 14f, 0f);

            float arriveDuration = 3.6f;
            float elapsed = 0f;

            while (elapsed < arriveDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / arriveDuration);

                // Déplacement très fluide de l'ambulance
                ambulanceObject.transform.position = Vector3.Lerp(startAmbPos, parkAmbPos, t);

                // Gyrophares : pulsation lumineuse sinusoïdale réaliste (pas de stroboscope saccadé)
                if (blueBeacon != null && redBeacon != null)
                {
                    float flash = (Mathf.Sin(elapsed * 7.5f) + 1f) * 0.5f;
                    blueBeacon.intensity = Mathf.Lerp(0.8f, 3.2f, flash);
                    redBeacon.intensity  = Mathf.Lerp(3.2f, 0.8f, flash);
                }

                // Transition douce et stable de la caméra vers le plan d'ensemble
                if (mainCam != null)
                {
                    float camBlend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / 1.6f));
                    mainCam.transform.position = Vector3.Lerp(camStartPos, shot1CamPos, camBlend);
                    mainCam.transform.rotation = Quaternion.Slerp(camStartRot, shot1CamRot, camBlend);
                }

                yield return null;
            }

            ambulanceObject.transform.position = parkAmbPos;
            yield return new WaitForSeconds(0.3f);

            // =========================================================================
            // ACTE 2 : PLAN RAPPROCHÉ - LE SECOURISTE DESCEND ET MARCHE VERS LA VICTIME (2.8s)
            // =========================================================================
            ScenarioUIController.Instance?.UpdateStepPrompt("🚑 L'équipe médicale descend de l'ambulance et rejoint la victime...");

            // Position de la porte latérale de l'ambulance (à distance de sécurité)
            Vector3 rescuerSpawn = new Vector3(-1.75f, 0.02f, -0.4f);

            // Déterminer la position au sol de la victime
            Vector3 victimPos = victimObject != null ? victimObject.transform.position : new Vector3(0.55f, 0.05f, 1.4f);
            Vector3 rescuerTargetPos = new Vector3(victimPos.x - 0.55f, 0.02f, victimPos.z - 0.15f);

            // Plan de cadrage moyen montrant l'ambulance, Chad et la victime
            Vector3 shot2CamPos = new Vector3(-0.9f, 1.75f, -2.6f);
            Quaternion shot2CamRot = Quaternion.Euler(11f, 22f, 0f);

            if (rescuerObject != null)
            {
                rescuerObject.SetActive(true);
                rescuerObject.transform.position = rescuerSpawn;
                Vector3 toTarget = (rescuerTargetPos - rescuerSpawn).normalized;
                toTarget.y = 0f;
                if (toTarget != Vector3.zero)
                {
                    rescuerObject.transform.rotation = Quaternion.LookRotation(toTarget);
                }

                var rAnim = rescuerObject.GetComponent<Animator>();
                if (rAnim == null) rAnim = rescuerObject.GetComponentInChildren<Animator>();
                if (rAnim != null)
                {
                    rAnim.SetFloat("Speed", 2.0f); // Déclenche la marche (Rescuer_Walk.fbx)
                }

                float walkElapsed = 0f;
                float walkDuration = 2.6f;
                Vector3 camFromPos = mainCam != null ? mainCam.transform.position : shot2CamPos;
                Quaternion camFromRot = mainCam != null ? mainCam.transform.rotation : shot2CamRot;

                while (walkElapsed < walkDuration)
                {
                    walkElapsed += Time.deltaTime;
                    float wt = Mathf.Clamp01(walkElapsed / walkDuration);
                    float smoothWt = Mathf.SmoothStep(0f, 1f, wt);

                    rescuerObject.transform.position = Vector3.Lerp(rescuerSpawn, rescuerTargetPos, smoothWt);

                    // Caméra transitionne doucement vers le plan d'action
                    if (mainCam != null)
                    {
                        float ct = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(walkElapsed / 1.2f));
                        mainCam.transform.position = Vector3.Lerp(camFromPos, shot2CamPos, ct);
                        mainCam.transform.rotation = Quaternion.Slerp(camFromRot, shot2CamRot, ct);
                    }

                    if (blueBeacon != null && redBeacon != null)
                    {
                        float flash = (Mathf.Sin(walkElapsed * 7.5f) + 1f) * 0.5f;
                        blueBeacon.intensity = Mathf.Lerp(0.8f, 2.5f, flash);
                        redBeacon.intensity  = Mathf.Lerp(2.5f, 0.8f, flash);
                    }

                    yield return null;
                }

                rescuerObject.transform.position = rescuerTargetPos;

                // =========================================================================
                // ACTE 3 : LE SECOURISTE S'ACCROUPIT AU CHEVET DE LA VICTIME (3.5s)
                // =========================================================================
                if (rAnim != null)
                {
                    rAnim.SetFloat("Speed", 0f);
                    rAnim.SetTrigger("Arrive"); // Déclenche ArriveKneeling (Rescuer_Arrive.fbx)
                }

                // Cadrage rapproché fluide sur le geste de secours (transition douce sans secousse)
                Vector3 shot3CamPos = new Vector3(-0.25f, 1.35f, -0.5f);
                Quaternion shot3CamRot = Quaternion.Euler(15f, 16f, 0f);
                if (mainCam != null)
                {
                    Vector3 fromP = mainCam.transform.position;
                    Quaternion fromR = mainCam.transform.rotation;
                    float blendElapsed = 0f;
                    float blendDur = 0.7f;
                    while (blendElapsed < blendDur)
                    {
                        blendElapsed += Time.deltaTime;
                        float bt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blendElapsed / blendDur));
                        mainCam.transform.position = Vector3.Lerp(fromP, shot3CamPos, bt);
                        mainCam.transform.rotation = Quaternion.Slerp(fromR, shot3CamRot, bt);
                        yield return null;
                    }
                    mainCam.transform.position = shot3CamPos;
                    mainCam.transform.rotation = shot3CamRot;
                }

                // Pivoter face à la victime (thorax / tête)
                Vector3 lookAtVictim = (victimPos - rescuerObject.transform.position);
                lookAtVictim.y = 0f;
                if (lookAtVictim != Vector3.zero)
                {
                    rescuerObject.transform.rotation = Quaternion.LookRotation(lookAtVictim);
                }

                ScenarioUIController.Instance?.UpdateStepPrompt("🩺 Équipe SMUR : « Pouls présent, constantes stabilisées grâce à votre compression ! Préparation du brancard d'évacuation. »");
                yield return new WaitForSeconds(3.5f);
            }

            // =========================================================================
            // ACTE 4 : ÉVACUATION SUR BRANCARD ET CHARGEMENT DANS L'AMBULANCE (2.5s)
            // =========================================================================
            ScenarioUIController.Instance?.UpdateStepPrompt("🩺 Conditionnement sur brancard et chargement de la victime dans l'ambulance...");

            Vector3 ambDoorPos = new Vector3(-1.75f, 0.4f, -0.4f);
            Vector3 vStartPos = victimObject != null ? victimObject.transform.position : Vector3.zero;
            Vector3 vStartScale = victimObject != null ? victimObject.transform.localScale : Vector3.one;
            Vector3 rStartPos = rescuerObject != null ? rescuerObject.transform.position : Vector3.zero;

            // Le secouriste se redresse
            if (rescuerObject != null)
            {
                var rAnim = rescuerObject.GetComponent<Animator>();
                if (rAnim == null) rAnim = rescuerObject.GetComponentInChildren<Animator>();
                if (rAnim != null)
                {
                    rAnim.Play("Locomotion", 0, 0f);
                    rAnim.SetFloat("Speed", 1.2f);
                }
            }

            float loadElapsed = 0f;
            float loadDuration = 2.0f;
            while (loadElapsed < loadDuration)
            {
                loadElapsed += Time.deltaTime;
                float lt = Mathf.SmoothStep(0f, 1f, loadElapsed / loadDuration);

                if (victimObject != null)
                {
                    victimObject.transform.position = Vector3.Lerp(vStartPos, ambDoorPos, lt);
                    victimObject.transform.localScale = Vector3.Lerp(vStartScale, Vector3.zero, lt * 0.9f);
                }

                if (rescuerObject != null)
                {
                    rescuerObject.transform.position = Vector3.Lerp(rStartPos, ambDoorPos, lt);
                }

                yield return null;
            }

            if (victimObject != null)
            {
                victimObject.transform.localScale = vStartScale;
                victimObject.SetActive(false);
            }
            if (rescuerObject != null)
            {
                rescuerObject.SetActive(false);
            }

            ScenarioUIController.Instance?.UpdateStepPrompt("🚪 Portes arrière sécurisées. Évacuation d'urgence en cours vers le CHU !");
            yield return new WaitForSeconds(0.6f);

            // =========================================================================
            // ACTE 5 : DÉPART DE L'AMBULANCE VERS L'HÔPITAL (3.8s)
            // =========================================================================
            Vector3 ambDepartStart = parkAmbPos;
            Vector3 ambDepartEnd   = new Vector3(-2.8f, 0f, 65f);

            // Transition douce de la caméra vers le plan de départ
            Vector3 departCamPos = new Vector3(-0.6f, 2.2f, -4.5f);
            Quaternion departCamRot = Quaternion.Euler(12f, 10f, 0f);
            if (mainCam != null)
            {
                Vector3 fromP = mainCam.transform.position;
                Quaternion fromR = mainCam.transform.rotation;
                float blendElapsed = 0f;
                float blendDur = 0.8f;
                while (blendElapsed < blendDur)
                {
                    blendElapsed += Time.deltaTime;
                    float bt = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(blendElapsed / blendDur));
                    mainCam.transform.position = Vector3.Lerp(fromP, departCamPos, bt);
                    mainCam.transform.rotation = Quaternion.Slerp(fromR, departCamRot, bt);
                    yield return null;
                }
                mainCam.transform.position = departCamPos;
                mainCam.transform.rotation = departCamRot;
            }

            float departElapsed = 0f;
            float departDuration = 3.6f;

            while (departElapsed < departDuration)
            {
                departElapsed += Time.deltaTime;
                float dt = Mathf.SmoothStep(0f, 1f, departElapsed / departDuration);

                ambulanceObject.transform.position = Vector3.Lerp(ambDepartStart, ambDepartEnd, dt);

                if (blueBeacon != null && redBeacon != null)
                {
                    float flash = (Mathf.Sin(departElapsed * 8f) + 1f) * 0.5f;
                    blueBeacon.intensity = Mathf.Lerp(0.8f, 3.2f, flash);
                    redBeacon.intensity  = Mathf.Lerp(3.2f, 0.8f, flash);
                }

                // La caméra pivote doucement et stablement pour suivre l'ambulance s'éloignant
                if (mainCam != null)
                {
                    Vector3 lookTarget = ambulanceObject.transform.position + Vector3.up * 1.4f;
                    Vector3 toTarget = (lookTarget - mainCam.transform.position).normalized;
                    if (toTarget != Vector3.zero)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(toTarget);
                        mainCam.transform.rotation = Quaternion.Slerp(mainCam.transform.rotation, targetRot, Mathf.Clamp01(Time.deltaTime * 3.0f));
                    }
                }

                yield return null;
            }

            if (sirenAudio != null) sirenAudio.Stop();
            ambulanceObject.SetActive(false);

            Debug.Log("<color=#00FFAA>[Cutscene]</color> Cinématique d'évacuation terminée avec succès !");

            // Rétablir la caméra à la normale pour toutes les instances
            if (mainCam != null)
            {
                var camLook = mainCam.GetComponent<CameraLook>();
                if (camLook != null)
                {
                    camLook.SetCutsceneMode(false);
                    camLook.enabled = true;
                }
            }
            foreach (var cl in allCamLooks)
            {
                if (cl != null)
                {
                    cl.SetCutsceneMode(false);
                    cl.enabled = true;
                }
            }

            isCutsceneRunning = false;

            // =========================================================================
            // ACTE 6 : AFFICHAGE DE LA VICTOIRE & STATISTIQUES FINALES DU SCÉNARIO
            // =========================================================================
            onComplete?.Invoke();
        }
    }
}
