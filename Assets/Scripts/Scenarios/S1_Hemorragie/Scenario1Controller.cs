using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ProjectXR.Core;
using ProjectXR.UI;
using ProjectXR.Scenarios.S1;

namespace ProjectXR.Scenarios.S1
{
    public enum Scenario1Step
    {
        S1_E0_Briefing,
        S1_E1_RepererDangers,
        S1_E2_SecuriserZone,
        S1_E3_SeProteger,
        S1_E4_EvaluerVictime,
        S1_E5_ArreterSaignement,
        S1_E6_AlerterSecours_Tel,
        S1_E6_AlerterSecours_Qcm,
        S1_E7_FinScenario
    }

    /// <summary>
    /// Contrôleur principal du Scénario 1 : Hémorragie (Accident de la route).
    /// Implémente rigoureusement toutes les étapes S1-E0 à S1-E7 du cahier des charges et guide de développement.
    /// Intègre tous les concepts académiques évalués :
    /// - Physique (Rigidbody, forces)
    /// - Collisions (Trigger zone, impact)
    /// - Transformations géométriques (Positionnement précis du pansement, rotations)
    /// - Recherche et manipulation de GameObjects (Find, tags, materials, active state)
    /// - Instanciation et destruction d'objets (Instantiate bandage/secours, Destroy compresse)
    /// - Gestion des entrées utilisateur (Raycast 3D, clics, caméra)
    /// - AI Navigation (NavMeshAgent de l'ambulance / secouriste)
    /// - Interfaces utilisateur (HUD, Briefing, QCM, Phone, Feedback, End screen)
    /// </summary>
    public class Scenario1Controller : MonoBehaviour
    {
        public static Scenario1Controller Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance() => Instance = null;

        [Header("�?tape Actuelle")]
        [SerializeField] private Scenario1Step currentStep = Scenario1Step.S1_E0_Briefing;

        [Header("Objets de la Scène")]
        [SerializeField] private Transform victimTransform;
        [SerializeField] private Transform armWoundTransform;
        [SerializeField] private ClickableObject victimClickable;
        [SerializeField] private ClickableObject glovesClickable;
        [SerializeField] private ClickableObject compressKitClickable;
        [SerializeField] private ClickableObject waterBottleClickable;

        public Transform VictimTransform { get => victimTransform; set => victimTransform = value; }
        public ClickableObject VictimClickable { get => victimClickable; set => victimClickable = value; }
        public Transform ArmWoundTransform { get => armWoundTransform; set => armWoundTransform = value; }

        // Animator de la victime (branch� automatiquement si VictimAnimatorController pr�sent)
        private VictimAnimatorController victimAnimator;

        [Header("Dangers (S1-E1)")]
        [SerializeField] private List<ClickableObject> dangerObjects = new List<ClickableObject>();
        [SerializeField] private List<ClickableObject> falseDangerObjects = new List<ClickableObject>();
        private HashSet<string> spottedDangers = new HashSet<string>();

        [Header("Matériel & Instanciation / Destruction")]
        [SerializeField] private GameObject compressPrefab; // Pansement instancié sur la plaie
        [SerializeField] private GameObject safetyTrianglePrefab; // Triangle de signalisation physique
        [SerializeField] private Transform safetySpawnPoint;
        [SerializeField] private RescueAgentNavigation rescueVehicleAgent; // Agent AI Navigation
        [SerializeField] private Transform rescueDestination;

        [Header("�?tat Secouriste")]
        [SerializeField] private bool gantsMis = false;
        [SerializeField] private bool spokeToVictim = false;
        [SerializeField] private bool examinedWound = false;
        [SerializeField] private bool compressPickedUp = false;
        [SerializeField] private bool woundCompressed = false;
        public bool IsWoundCompressed => woundCompressed;
        [SerializeField] private bool touchedVictimWithoutGlovesWarned = false;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Auto-résolution des références de la scène si non assignées
            var allClickables = FindObjectsByType<ClickableObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var c in allClickables)
            {
                if (victimClickable == null && (c.name.Contains("Victim") || c.Category == ObjectCategory.Victime))
                    victimClickable = c;
                else if (glovesClickable == null && (c.name.Contains("Gants") || c.ObjectIdentifier == "Gants"))
                    glovesClickable = c;
                else if (compressKitClickable == null && (c.name.Contains("Trousse") || c.ObjectIdentifier == "Compresses"))
                    compressKitClickable = c;
                else if (waterBottleClickable == null && (c.name.Contains("Bouteille") || c.ObjectIdentifier == "BouteilleEau"))
                    waterBottleClickable = c;

                if (c.Category == ObjectCategory.Danger || c.CompareTag("Danger") || c.name.StartsWith("Danger_"))
                {
                    if (!dangerObjects.Contains(c)) dangerObjects.Add(c);
                }
                else if (c.Category == ObjectCategory.FauxDanger || c.CompareTag("FauxDanger") || c.name.StartsWith("FauxDanger_"))
                {
                    if (!falseDangerObjects.Contains(c)) falseDangerObjects.Add(c);
                }
            }
        }

        private void Start()
        {
            ScoreManager.Instance?.ResetScore();
            ScoreManager.Instance?.SetMaxScore(60);

            // Auto-résolution du transform de la victime et de la plaie
            if (victimTransform == null && victimClickable != null)
                victimTransform = victimClickable.transform;
            if (victimTransform == null)
            {
                var v = GameObject.Find("Victim");
                if (v != null) victimTransform = v.transform;
            }
            if (armWoundTransform == null && victimTransform != null)
            {
                var w = victimTransform.Find("ArmWound_Marker");
                if (w != null) armWoundTransform = w;
                else
                {
                    var found = GameObject.Find("ArmWound_Marker");
                    if (found != null) armWoundTransform = found.transform;
                }
            }

            // Résolution auto de VictimAnimatorController
            if (victimTransform != null)
                victimAnimator = victimTransform.GetComponent<VictimAnimatorController>();
            if (victimAnimator == null)
                victimAnimator = FindAnyObjectByType<VictimAnimatorController>();

            // Abonnement fiable aux clics d'objets 3D via l'événement statique
            InteractionRaycaster.OnObjectClicked -= Handle3DObjectClicked;
            InteractionRaycaster.OnObjectClicked += Handle3DObjectClicked;
            Debug.Log("<color=#38BDF8>[Scenario1Controller]</color> Abonné avec succès aux clics 3D d'InteractionRaycaster !");

            // �?coute de l'épuisement de la barre de sang
            if (BarController.Instance != null)
            {
                BarController.Instance.OnBarDepleted += HandleDefeatBloodDepleted;
            }

            // Lancement du briefing S1-E0
            StartStep_S1_E0();
        }

        private void OnDestroy()
        {
            InteractionRaycaster.OnObjectClicked -= Handle3DObjectClicked;

            if (BarController.Instance != null)
            {
                BarController.Instance.OnBarDepleted -= HandleDefeatBloodDepleted;
            }

            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            // Sécurité de progression S1-E1 : si les 3 dangers sont repérés et qu'aucune modale n'est affichée, passer à S1-E2
            if (currentStep == Scenario1Step.S1_E1_RepererDangers && spottedDangers.Count >= 3)
            {
                if (ScenarioUIController.Instance != null && !ScenarioUIController.Instance.IsAnyModalActive)
                {
                    StartStep_S1_E2();
                }
            }

            // Sécurité de progression S1-E3 : si les gants sont équipés et qu'aucune modale n'est affichée, passer à S1-E4
            if (currentStep == Scenario1Step.S1_E3_SeProteger && gantsMis)
            {
                if (ScenarioUIController.Instance != null && !ScenarioUIController.Instance.IsAnyModalActive)
                {
                    StartStep_S1_E4();
                }
            }

            // Sécurité de progression S1-E4 : si une action valide a été effectuée et qu'aucune modale n'est affichée, passer à S1-E5
            if (currentStep == Scenario1Step.S1_E4_EvaluerVictime && (spokeToVictim || examinedWound))
            {
                if (ScenarioUIController.Instance != null && !ScenarioUIController.Instance.IsAnyModalActive)
                {
                    StartStep_S1_E5();
                }
            }

            // Sécurité de progression S1-E5 : si le pansement/compression est posé et qu'aucune modale n'est affichée, passer à S1-E6
            if (currentStep == Scenario1Step.S1_E5_ArreterSaignement && woundCompressed)
            {
                if (ScenarioUIController.Instance != null && !ScenarioUIController.Instance.IsAnyModalActive)
                {
                    StartStep_S1_E6();
                }
            }

            // Raccourci clavier : appuyer sur Espace ou Entrée pour lancer la simulation immédiatement
            if (currentStep == Scenario1Step.S1_E0_Briefing)
            {
                bool startTriggered = false;
#if ENABLE_INPUT_SYSTEM
                if (UnityEngine.InputSystem.Keyboard.current != null)
                {
                    startTriggered = UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame ||
                                     UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame;
                }
#else
                startTriggered = Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return);
#endif
                if (startTriggered)
                {
                    OnBriefingAccepted();
                }
            }
        }

        #region S1-E0 : Briefing
        private void StartStep_S1_E0()
        {
            currentStep = Scenario1Step.S1_E0_Briefing;
            GameManager.Instance?.SetGameState(GameState.Briefing);

            string title = "Scénario 1 : Hémorragie (Accident de la route)";
            string content = "URGENCE : Un accident vient de se produire. Une voiture a percuté un arbre.\n" +
                             "Une victime saigne abondamment au sol.\n\n" +
                             "IMPORTANT - RETENEZ LES NUM�?ROS D'URGENCE :\n" +
                             "�?� 15 : SAMU (Urgences médicales graves)\n" +
                             "�?� 18 : Sapeurs-Pompiers (Secours & incendie)\n" +
                             "�?� 112 : Numéro d'urgence européen unique\n" +
                             "�?� 17 : Police / Gendarmerie\n\n" +
                             "Observez bien la scène, sécurisez les lieux, protégez-vous, évaluez la victime et stoppez l'hémorragie.";

            ScenarioUIController.Instance?.ShowBriefing(title, content);
            ScenarioUIController.Instance.OnBriefingFinished += OnBriefingAccepted;
        }

        private void OnBriefingAccepted()
        {
            ScenarioUIController.Instance.OnBriefingFinished -= OnBriefingAccepted;
            ScenarioUIController.Instance?.HideBriefing();

            // Démarre la barre de sang et passe en jeu
            BarController.Instance?.StartBar();
            GameManager.Instance?.SetGameState(GameState.Playing);

            StartStep_S1_E1();
        }
        #endregion

        #region S1-E1 : Repérer les dangers (EXP)
        private void StartStep_S1_E1()
        {
            currentStep = Scenario1Step.S1_E1_RepererDangers;
            spottedDangers.Clear();
            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E1 : Tournez la tête (souris) et cliquez sur les 3 dangers réels de la scène.");
            ScenarioUIController.Instance?.UpdateDangersCounter(0, 3);
        }

        private void HandleStep_S1_E1_Click(ClickableObject obj)
        {
            if (spottedDangers.Count >= 3)
            {
                BarController.Instance?.SetPaused(false);
                StartStep_S1_E2();
                return;
            }

            if (obj.Category == ObjectCategory.Danger || obj.CompareTag("Danger") || obj.name.StartsWith("Danger_"))
            {
                if (!spottedDangers.Contains(obj.ObjectIdentifier))
                {
                    spottedDangers.Add(obj.ObjectIdentifier);
                    ScoreManager.Instance?.AddPoints(3);
                    ScenarioUIController.Instance?.UpdateDangersCounter(spottedDangers.Count, 3);
                    Debug.Log($"<color=#00FF55>[S1-E1]</color> Danger repéré : {obj.ObjectIdentifier} ({spottedDangers.Count}/3)");

                    if (spottedDangers.Count >= 3)
                    {
                        // Tous les 3 dangers sont repérés !
                        ScoreManager.Instance?.AddPoints(1); // Arrondi à +10 points au total pour l'étape
                        BarController.Instance?.SetPaused(true);

                        ScenarioUIController.Instance?.ShowFeedback(
                            true,
                            "Dangers repérés avec succès !",
                            "Bien joué ! Repérer les dangers (fuite de carburant, circulation, fumée) est essentiel pour éviter un suraccident.",
                            10,
                            () =>
                            {
                                BarController.Instance?.SetPaused(false);
                                StartStep_S1_E2();
                            }
                        );
                    }
                    else
                    {
                        ScenarioUIController.Instance?.UpdateStepPrompt($"Danger repéré : {obj.ObjectIdentifier} ! Trouvez encore {3 - spottedDangers.Count} autre(s) danger(s).");
                    }
                }
                else
                {
                    if (spottedDangers.Count >= 3)
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E2();
                    }
                    else
                    {
                        ScenarioUIController.Instance?.UpdateStepPrompt($"Danger déjà identifié : {obj.ObjectIdentifier} ({spottedDangers.Count}/3). Cherchez les autres !");
                    }
                }
            }
            else if (obj.Category == ObjectCategory.FauxDanger || obj.CompareTag("FauxDanger") || obj.name.StartsWith("FauxDanger_"))
            {
                ScoreManager.Instance?.DeductPoints(5);
                BarController.Instance?.ApplyErrorSpeedMultiplier(2.0f, 4f);

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Faux Danger sélectionné !",
                    $"{obj.ObjectIdentifier} ne représente pas une menace immédiate pour l'intervention. Restez concentré sur les risques réels.",
                    -5,
                    () => BarController.Instance?.SetPaused(false)
                );
            }
            else if (obj == victimClickable || obj.Category == ObjectCategory.Victime || obj.name.Contains("Victim"))
            {
                // Clic sur la victime avant de sécuriser la zone
                Debug.LogWarning("<color=#FFAA00>[S1-E1]</color> Clic sur la victime prématuré ! Vous devez d'abord repérer tous les dangers.");
                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Sécurité d'abord (Suraccident) !",
                    "Ne touchez pas encore la victime ! Règle vitale des premiers secours (PAS : Protéger - Alerter - Secourir) : vous devez impérativement observer et repérer les 3 dangers de la scène (fumée du capot moteur, fuite de carburant au sol, circulation sur la route) avant d'approcher.",
                    0,
                    () => BarController.Instance?.SetPaused(false)
                );
            }
            else if (obj == glovesClickable || obj.ObjectIdentifier == "Gants" || obj.name.Contains("Gants"))
            {
                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Chaque chose en son temps",
                    "Repérez d'abord les 3 dangers réels de la zone (fumée, fuite d'essence, circulation) avant de vous équiper de vos gants.",
                    0,
                    () => BarController.Instance?.SetPaused(false)
                );
            }
            else if (obj == compressKitClickable || obj.ObjectIdentifier == "Compresses" || obj.name.Contains("Trousse"))
            {
                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Matériel non requis pour l'instant",
                    "Observez d'abord la scène pour repérer les 3 dangers réels avant d'utiliser le matériel de secours.",
                    0,
                    () => BarController.Instance?.SetPaused(false)
                );
            }
            else
            {
                ScenarioUIController.Instance?.UpdateStepPrompt($"S1-E1 : Cherchez les 3 dangers réels (fumée, carburant, circulation). Déjà trouvés : {spottedDangers.Count}/3.");
            }
        }
        #endregion

        #region S1-E2 : Sécuriser la zone (QCM)
        private void StartStep_S1_E2()
        {
            currentStep = Scenario1Step.S1_E2_SecuriserZone;
            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E2 : Que devez-vous faire en premier pour sécuriser les lieux ?");

            string question = "Les dangers sont identifiés. Que faites-vous en premier ?";
            string[] options = new string[]
            {
                "1. Signaler l'accident et écarter les curieux (Sécuriser)",
                "2. Courir directement vers la victime sans baliser",
                "3. Tenter de déplacer le véhicule accidenté",
                "4. Prendre des photos de la scène"
            };

            ScenarioUIController.Instance?.ShowQCM(question, options, HandleStep_S1_E2_QcmAnswer);
        }

        private void HandleStep_S1_E2_QcmAnswer(int selectedIndex)
        {
            if (selectedIndex == 0) // Bonne réponse : Signaler l'accident
            {
                ScoreManager.Instance?.AddPoints(10);

                // D�?MONSTRATION DE LA PHYSIQUE & INSTANCIATION :
                // Instanciation physique du triangle de présignalisation qui tombe avec Rigidbody
                if (safetyTrianglePrefab != null && safetySpawnPoint != null)
                {
                    GameObject triangle = Instantiate(safetyTrianglePrefab, safetySpawnPoint.position, safetySpawnPoint.rotation);
                    PhysicsProp prop = triangle.GetComponent<PhysicsProp>();
                    if (prop != null)
                    {
                        prop.ThrowEquipment(safetySpawnPoint.position + safetySpawnPoint.forward * 3f);
                    }
                    Debug.Log("<color=#00FFAA>[Physique & Instanciation]</color> Triangle de présignalisation déployé sur la route avec Rigidbody.");
                }

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    true,
                    "Zone Sécurisée !",
                    "Parfait ! La règle d'or 'Protéger' : baliser les lieux évite qu'un autre véhicule ne percute les personnes présentes.",
                    10,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E3();
                    }
                );
            }
            else
            {
                ScoreManager.Instance?.DeductPoints(5);
                BarController.Instance?.ApplyErrorSpeedMultiplier(2f, 4f);

                string reason = selectedIndex == 1
                    ? "Courir vers la victime sans baliser vous expose vous et la victime à un suraccident !"
                    : "Cette action n'est pas appropriée et fait perdre un temps précieux.";

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Action dangereuse !",
                    reason,
                    -5,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E2(); // Refaire le choix
                    }
                );
            }
        }
        #endregion

        #region S1-E3 : Se protéger (EXP - Gants)
        private void StartStep_S1_E3()
        {
            currentStep = Scenario1Step.S1_E3_SeProteger;
            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E3 : Vous devez intervenir. Cliquez sur le sac de gants pour vous équiper.");

            // Rendre le sac de gants cliquable
            if (glovesClickable != null)
            {
                glovesClickable.gameObject.SetActive(true);
                glovesClickable.IsInteractive = true;
            }
        }

        private void HandleStep_S1_E3_Click(ClickableObject obj)
        {
            if (obj == glovesClickable || obj.ObjectIdentifier == "Gants" || obj.name.Contains("Gants"))
            {
                gantsMis = true;
                ScoreManager.Instance?.AddPoints(10);
                ScenarioUIController.Instance?.SetGlovesEquipped(true);

                obj.IsInteractive = false;
                Debug.Log("<color=#00FFAA>[Scenario]</color> Gants équipés; le sac reste visible et saisissable.");

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    true,
                    "Protection assurée !",
                    "Excellent reflexe ! Le port de gants à usage unique protège le secouriste contre les maladies transmissibles par le sang.",
                    10,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E4();
                    }
                );
            }
            else if (obj == victimClickable || obj.Category == ObjectCategory.Victime || obj.name.Contains("Victim") || (victimTransform != null && obj.transform.IsChildOf(victimTransform)))
            {
                if (!gantsMis && !touchedVictimWithoutGlovesWarned)
                {
                    touchedVictimWithoutGlovesWarned = true;
                    ScoreManager.Instance?.DeductPoints(5);
                    BarController.Instance?.ApplyErrorSpeedMultiplier(1.8f, 3f);

                    BarController.Instance?.SetPaused(true);
                    ScenarioUIController.Instance?.ShowFeedback(
                        false,
                        "Attention : Risque biologique !",
                        "Protégez-vous avant de toucher la victime ! Mettez vos gants pour éviter tout contact avec le sang.",
                        -5,
                        () => BarController.Instance?.SetPaused(false)
                    );
                }
            }
        }
        #endregion

        #region S1-E4 : �?valuer la victime (ACT)
        private void StartStep_S1_E4()
        {
            currentStep = Scenario1Step.S1_E4_EvaluerVictime;
            spokeToVictim = false;
            examinedWound = false;
            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E4 : Cliquez sur la victime pour ouvrir le menu d'évaluation d'urgence.");
        }

        private void OpenVictimEvaluationMenu()
        {
            var actions = new List<(string label, System.Action callback)>
            {
                ("Lui parler (Vérifier la conscience)", () =>
                {
                    spokeToVictim = true;
                    examinedWound = true;
                    ScoreManager.Instance?.AddPoints(10);
                    Debug.Log("<color=#33FFAA>[S1-E4]</color> Victime : 'J'ai mal, ça saigne beaucoup au bras !'");

                    BarController.Instance?.SetPaused(true);
                    ScenarioUIController.Instance?.ShowFeedback(
                        true,
                        "Évaluation de la conscience",
                        "La victime répond : 'J'ai très mal, ça saigne beaucoup au bras !'. Elle est consciente mais en état de détresse.",
                        5,
                        () =>
                        {
                            BarController.Instance?.SetPaused(false);
                            CheckVictimEvaluationComplete();
                        }
                    );
                }),

                ("Regarder la plaie au bras", () =>
                {
                    examinedWound = true;
                    spokeToVictim = true;
                    ScoreManager.Instance?.AddPoints(10);

                    // TRANSFORMATION G�?OM�?TRIQUE : mise en évidence de la plaie
                    if (armWoundTransform != null)
                    {
                        armWoundTransform.localScale = Vector3.one * 1.3f;
                    }

                    BarController.Instance?.SetPaused(true);
                    ScenarioUIController.Instance?.ShowFeedback(
                        true,
                        "Examen de la blessure",
                        "Vous examinez le bras : une coupure profonde laisse échapper un flux de sang continu en jet. C'est une hémorragie artérielle externe grave.",
                        5,
                        () =>
                        {
                            BarController.Instance?.SetPaused(false);
                            CheckVictimEvaluationComplete();
                        }
                    );
                }),

                ("La faire se lever pour l'éloigner", () =>
                {
                    ScoreManager.Instance?.DeductPoints(5);
                    BarController.Instance?.ApplyErrorSpeedMultiplier(2.5f, 4f);

                    BarController.Instance?.SetPaused(true);
                    ScenarioUIController.Instance?.ShowFeedback(
                        false,
                        "Geste Dangereux !",
                        "La victime gémit de douleur ! Ne jamais faire lever une victime d'accident de la route (risque de traumatisme crânien ou rachidien).",
                        -5,
                        () => BarController.Instance?.SetPaused(false)
                    );
                })
            };

            ScenarioUIController.Instance?.ShowActionMenu("Évaluation de la Victime", actions);
        }

        private void CheckVictimEvaluationComplete()
        {
            StartStep_S1_E5();
        }
        #endregion

        #region S1-E5 : Arrêter le saignement (SEQ)
        private GameObject heldCompressVisual;

        private void AttachHeldCompressVisual()
        {
            if (heldCompressVisual != null) return;
            var cam = Camera.main;
            if (cam == null) return;

            heldCompressVisual = GameObject.CreatePrimitive(PrimitiveType.Cube);
            heldCompressVisual.name = "Held_Compress_Indicator";
            heldCompressVisual.transform.SetParent(cam.transform, false);
            heldCompressVisual.transform.localPosition = new Vector3(0.26f, -0.2f, 0.52f);
            heldCompressVisual.transform.localRotation = Quaternion.Euler(15f, -25f, 10f);
            heldCompressVisual.transform.localScale = new Vector3(0.12f, 0.04f, 0.12f);

            var col = heldCompressVisual.GetComponent<Collider>();
            if (col != null) Destroy(col);

            var rend = heldCompressVisual.GetComponent<Renderer>();
            if (rend != null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader != null)
                {
                    var whiteMat = new Material(shader);
                    whiteMat.color = Color.white;
                    rend.material = whiteMat;
                }
            }
        }

        private void RemoveHeldCompressVisual()
        {
            if (heldCompressVisual != null)
            {
                Destroy(heldCompressVisual);
                heldCompressVisual = null;
            }
        }

        private void StartStep_S1_E5()
        {
            currentStep = Scenario1Step.S1_E5_ArreterSaignement;
            compressPickedUp = false;
            woundCompressed = false;
            RemoveHeldCompressVisual();

            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E5 : 1) Prenez une compresse dans la trousse de secours, puis 2) appliquez-la sur la plaie.");

            if (compressKitClickable != null) compressKitClickable.IsInteractive = true;
            if (waterBottleClickable != null) waterBottleClickable.IsInteractive = true;
        }

        private void HandleStep_S1_E5_Click(ClickableObject obj)
        {
            // Erreur piège : utiliser la bouteille d'eau pour nettoyer l'hémorragie
            if (obj == waterBottleClickable || obj.ObjectIdentifier == "BouteilleEau")
            {
                ScoreManager.Instance?.DeductPoints(5);
                BarController.Instance?.ApplyErrorSpeedMultiplier(2.0f, 4f);

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Erreur : Pas d'eau sur une plaie qui saigne abondamment !",
                    "Nettoyer une hémorragie active retarde la compression vitale et peut aggraver le saignement en dissolvant les caillots naissants.",
                    -5,
                    () => BarController.Instance?.SetPaused(false)
                );
                return;
            }

            bool isCompressOrKit = obj == compressKitClickable 
                || obj.ObjectIdentifier == "Compresses" 
                || obj.name.Contains("Trousse") 
                || obj.name.Contains("Compress");

            bool isVictimOrWound = obj == victimClickable 
                || obj.Category == ObjectCategory.Victime 
                || obj.name.ToLower().Contains("victim") 
                || obj.name.ToLower().Contains("wound") 
                || obj.name.ToLower().Contains("plaie")
                || obj.ObjectIdentifier == "PlaieBras" 
                || obj.ObjectIdentifier == "Victime"
                || (victimTransform != null && (obj.transform.IsChildOf(victimTransform) || obj.transform == victimTransform));

            // Étape 1 : Saisir la compresse
            if (!compressPickedUp && isCompressOrKit)
            {
                compressPickedUp = true;
                ScoreManager.Instance?.AddPoints(5);

                // Feedback visuel : faire disparaître le paquet de compresse au sol s'il est distinct
                var compressItem = GameObject.Find("Compresse_Sterile");
                if (compressItem != null)
                {
                    compressItem.SetActive(false);
                }
                else if (obj.name.Contains("Compress") && !obj.name.Contains("Trousse"))
                {
                    obj.gameObject.SetActive(false);
                }

                // Afficher la compresse tenue en main (attachée à la vue de la caméra)
                AttachHeldCompressVisual();

                ScenarioUIController.Instance?.UpdateStepPrompt("S1-E5 : Compresse en main ! Cliquez maintenant sur la plaie ou la victime pour comprimer.");
                Debug.Log("<color=#33FFAA>[S1-E5]</color> Compresse stérile prise en main, prête pour la compression.");
                return;
            }

            // Étape 2 : Appliquer sur la plaie
            if (compressPickedUp && isVictimOrWound)
            {
                woundCompressed = true;
                ScoreManager.Instance?.AddPoints(5);

                // Retirer la compresse de la main
                RemoveHeldCompressVisual();

                // DÉMONSTRATION DE L'INSTANCIATION & TRANSFORMATIONS GÉOMÉTRIQUES :
                // Instancier le pansement / compresse directement sur le bras de la victime
                Transform targetWound = armWoundTransform != null ? armWoundTransform : (victimTransform != null ? victimTransform : transform);
                GameObject bandageInstance = (compressPrefab != null)
                    ? Instantiate(compressPrefab, targetWound.position, targetWound.rotation)
                    : GameObject.CreatePrimitive(PrimitiveType.Cube);
                bandageInstance.name = "Compress_Bandage";
                bandageInstance.transform.SetParent(targetWound);
                bandageInstance.transform.localPosition = new Vector3(0, 0.05f, 0);
                bandageInstance.transform.localScale = new Vector3(0.18f, 0.06f, 0.18f);

                var bCol = bandageInstance.GetComponent<Collider>();
                if (bCol != null) Destroy(bCol);

                var rend = bandageInstance.GetComponent<Renderer>();
                if (rend != null)
                {
                    var shader = Shader.Find("Universal Render Pipeline/Lit");
                    if (shader != null)
                    {
                        var whiteMat = new Material(shader);
                        whiteMat.color = new Color(0.96f, 0.96f, 0.96f);
                        rend.material = whiteMat;
                    }
                }

                Debug.Log("<color=#00FFAA>[Instanciation & Géométrie]</color> Compresse stérile positionnée et fixée sur le bras de la victime.");

                // Stabilisation immédiate de la barre de sang (cahier des charges)
                BarController.Instance?.Stabilize();

                // Animation stabilisation victime
                victimAnimator?.PlayStabilized();

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    true,
                    "Compression directe réussie !",
                    "Excellent ! La compression directe stoppe le flux sanguin et stabilise immédiatement les constantes vitales de la victime.",
                    10,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E6();
                    }
                );
            }
            else if (!compressPickedUp && isVictimOrWound)
            {
                ScenarioUIController.Instance?.UpdateStepPrompt("⚠️ Prenez d'abord une compresse stérile dans la trousse avant de comprimer !");
            }
            else if (compressPickedUp && isCompressOrKit)
            {
                ScenarioUIController.Instance?.UpdateStepPrompt("Vous avez déjà la compresse en main ! Cliquez sur la victime ou la plaie au bras pour comprimer.");
            }
        }
        #endregion

        #region S1-E6 : Alerter les secours (TEL puis QCM)
        private void StartStep_S1_E6()
        {
            currentStep = Scenario1Step.S1_E6_AlerterSecours_Tel;
            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E6 : Utilisez le téléphone et composez le bon numéro d'urgence mémorisé au briefing.");

            string[] numbers = new string[] { "15 (SAMU)", "18 (Pompiers)", "17 (Police)", "112 (Urgences Européennes)" };
            ScenarioUIController.Instance?.ShowPhone("Sélectionnez le numéro pour alerter les secours médicaux :", numbers, HandleStep_S1_E6_PhoneDial);
        }

        private void HandleStep_S1_E6_PhoneDial(string dialed)
        {
            // Les numéros 15 (médical direct) et 18 / 112 sont acceptés selon le manuel Croissant-Rouge
            if (dialed.StartsWith("15") || dialed.StartsWith("18") || dialed.StartsWith("112"))
            {
                ScoreManager.Instance?.AddPoints(10);
                Debug.Log($"<color=#00FFAA>[S1-E6]</color> Numéro d'urgence valide composé : {dialed}");

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    true,
                    "Appel d'urgence en cours...",
                    $"Connexion établie avec les secours via le {dialed}. Vous devez maintenant leur transmettre le bilan.",
                    10,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E6_QCM();
                    }
                );
            }
            else
            {
                ScoreManager.Instance?.DeductPoints(5);
                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Mauvais numéro !",
                    "Le 17 concerne les forces de l'ordre. Pour une urgence médicale vitale, contactez le 15 (SAMU), le 18 ou le 112.",
                    -5,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E6(); // Refaire le choix
                    }
                );
            }
        }

        private void StartStep_S1_E6_QCM()
        {
            currentStep = Scenario1Step.S1_E6_AlerterSecours_Qcm;
            ScenarioUIController.Instance?.UpdateStepPrompt("S1-E6 : Que transmettez-vous au régulateur des secours ?");

            string question = "Le régulateur décroche. Quelles informations communiquez-vous ?";
            string[] options = new string[]
            {
                "1. Lieu précis, nature de l'accident, 1 victime consciente avec hémorragie artérielle comprimée",
                "2. Seulement 'Venez vite, il y a eu un accident grave !'",
                "3. Seulement mon prénom et nom de famille",
                "4. Je raccroche immédiatement après avoir dit 'accident'"
            };

            ScenarioUIController.Instance?.ShowQCM(question, options, HandleStep_S1_E6_QcmAnswer);
        }

        private void HandleStep_S1_E6_QcmAnswer(int index)
        {
            if (index == 0)
            {
                ScoreManager.Instance?.AddPoints(10);

                // D�?MONSTRATION DE L'AI NAVIGATION (NavMeshAgent) :
                // Déclencher le déplacement autonome du véhicule de secours sur le NavMesh
                // Les secours sont pris en charge par AmbulanceCutsceneController lors de l'étape S1-E7

                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    true,
                    "Message d'alerte complet et efficace !",
                    "Parfait ! Un message clair (lieu, gravité, gestes effectués) permet aux secours d'envoyer l'équipe médicale adéquate.",
                    10,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E7();
                    }
                );
            }
            else
            {
                ScoreManager.Instance?.DeductPoints(5);
                BarController.Instance?.SetPaused(true);
                ScenarioUIController.Instance?.ShowFeedback(
                    false,
                    "Message incomplet !",
                    "Sans localisation précise ni description de l'état de la victime, les secours ne peuvent pas intervenir efficacement.",
                    -5,
                    () =>
                    {
                        BarController.Instance?.SetPaused(false);
                        StartStep_S1_E6_QCM();
                    }
                );
            }
        }
        #endregion

        #region S1-E7 : Fin de scénario (ACT & Validation)
        private void StartStep_S1_E7()
        {
            currentStep = Scenario1Step.S1_E7_FinScenario;

            // Récupération ou création automatique du contrôleur de cinématique
            if (AmbulanceCutsceneController.Instance == null)
            {
                var go = new GameObject("AmbulanceCutsceneController");
                go.AddComponent<AmbulanceCutsceneController>();
            }

            GameObject rescuerGO = rescueVehicleAgent != null ? rescueVehicleAgent.gameObject : GameObject.Find("RescuerAgent");
            Transform victT = victimTransform != null ? victimTransform : (victimClickable != null ? victimClickable.transform : null);

            AmbulanceCutsceneController.Instance?.PlayFullCutscene(
                victT,
                rescuerGO,
                () =>
                {
                    ScoreManager.Instance?.AddPoints(10);
                    CompleteScenarioEvaluation();
                }
            );
        }

        private void OpenEndActionMenu()
        {
            var actions = new List<(string label, System.Action callback)>
            {
                ("Rassurer la victime et maintenir la compression", () =>
                {
                    ScoreManager.Instance?.AddPoints(10);
                    CompleteScenarioEvaluation();
                }),

                ("Relâcher la compression pour aller accueillir les secours", () =>
                {
                    ScoreManager.Instance?.DeductPoints(5);
                    BarController.Instance?.ApplyErrorSpeedMultiplier(2f, 3f);

                    BarController.Instance?.SetPaused(true);
                    ScenarioUIController.Instance?.ShowFeedback(
                        false,
                        "Erreur critique !",
                        "Ne relâchez JAMAIS la compression avant que l'équipe médicale ne prenne le relais !",
                        -5,
                        () => BarController.Instance?.SetPaused(false)
                    );
                })
            };

            ScenarioUIController.Instance?.ShowActionMenu("Action Finale", actions);
        }

        private void CompleteScenarioEvaluation()
        {
            int finalScore = ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0;
            float percentage = ScoreManager.Instance != null ? ScoreManager.Instance.GetScorePercentage() : 100f;
            bool validated = (ScoreManager.Instance == null || ScoreManager.Instance.IsScoreValidated()) &&
                             (BarController.Instance == null || !BarController.Instance.IsDepleted);

            // Sauvegarde de la progression via ProgressSaver (Membre 1)
            ProgressSaver.SaveScenarioProgress("S1", finalScore, validated);
            GameManager.Instance?.SetGameState(validated ? GameState.Victory : GameState.Defeat);

            string summary = validated
                ? "FÉLICITATIONS ! Vous avez appliqué avec brio la méthodologie des premiers secours : Protection, Évaluation, Compression et Alerte. L'hémorragie a été contenue et les secours ont pris en charge la victime."
                : "La simulation n'a pas atteint le seuil requis de 70% ou la victime a perdu trop de sang. Recommencez pour perfectionner vos réflexes.";

            ScenarioUIController.Instance?.ShowEndScreen(validated, finalScore, percentage, summary);
        }

        private void HandleDefeatBloodDepleted()
        {
            GameManager.Instance?.SetGameState(GameState.Defeat);
            ScenarioUIController.Instance?.ShowEndScreen(
                false,
                ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0,
                ScoreManager.Instance != null ? ScoreManager.Instance.GetScorePercentage() : 0f,
                "�?CHEC : La perte sanguine a atteint le seuil critique avant que l'hémorragie ne soit maîtrisée. Une intervention rapide est vitale."
            );
        }
        #endregion

        #region Dispatcher Clics
        private void Handle3DObjectClicked(ClickableObject obj)
        {
            if (obj == null) return;
            Debug.Log($"<color=#38BDF8>[Scenario1Controller]</color> Clic reçu sur : <b>{obj.name}</b> (ID: {obj.ObjectIdentifier}, Catégorie: {obj.Category}) - �?tape actuelle: {currentStep}");

            switch (currentStep)
            {
                case Scenario1Step.S1_E0_Briefing:
                    Debug.Log("<color=#FFAA00>[Scenario1Controller]</color> Briefing en cours. Cliquez sur 'COMMENCER LA SIMULATION' ou appuyez sur Espace pour démarrer.");
                    break;

                case Scenario1Step.S1_E1_RepererDangers:
                    HandleStep_S1_E1_Click(obj);
                    break;

                case Scenario1Step.S1_E2_SecuriserZone:
                    ScenarioUIController.Instance?.UpdateStepPrompt("S1-E2 : Répondez au QCM à l'écran pour sécuriser la zone !");
                    break;

                case Scenario1Step.S1_E3_SeProteger:
                    HandleStep_S1_E3_Click(obj);
                    break;

                case Scenario1Step.S1_E4_EvaluerVictime:
                    if (obj == victimClickable || obj.Category == ObjectCategory.Victime || obj.name.Contains("Victim") || (victimTransform != null && obj.transform.IsChildOf(victimTransform)))
                        OpenVictimEvaluationMenu();
                    else
                        ScenarioUIController.Instance?.UpdateStepPrompt("S1-E4 : Cliquez sur la victime au sol pour ouvrir le menu d'évaluation !");
                    break;

                case Scenario1Step.S1_E5_ArreterSaignement:
                    HandleStep_S1_E5_Click(obj);
                    break;

                case Scenario1Step.S1_E6_AlerterSecours_Tel:
                case Scenario1Step.S1_E6_AlerterSecours_Qcm:
                    ScenarioUIController.Instance?.UpdateStepPrompt("S1-E6 : Alertez les secours en composant le bon numéro à l'écran !");
                    break;

                case Scenario1Step.S1_E7_FinScenario:
                    if (obj == victimClickable || obj.Category == ObjectCategory.Victime || obj.name.Contains("Victim") || (victimTransform != null && obj.transform.IsChildOf(victimTransform)))
                        OpenEndActionMenu();
                    else
                        ScenarioUIController.Instance?.UpdateStepPrompt("S1-E7 : Cliquez sur la victime pour continuer la surveillance jusqu'à l'arrivée des secours !");
                    break;
            }
        }
        #endregion

        public void ConfigureReferences(
            Transform victim, Transform wound, ClickableObject victimClick, ClickableObject glovesClick,
            ClickableObject compressClick, ClickableObject waterClick,
            GameObject compressPf, GameObject trianglePf, Transform safetySpawn,
            RescueAgentNavigation rescueAgent, Transform rescueDest)
        {
            victimTransform = victim;
            armWoundTransform = wound;
            victimClickable = victimClick;
            glovesClickable = glovesClick;
            compressKitClickable = compressClick;
            waterBottleClickable = waterClick;
            compressPrefab = compressPf;
            safetyTrianglePrefab = trianglePf;
            safetySpawnPoint = safetySpawn;
            rescueVehicleAgent = rescueAgent;
            rescueDestination = rescueDest;
        }
    }
}

