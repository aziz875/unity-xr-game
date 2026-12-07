using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectXR.UI
{
    /// <summary>
    /// Contrôleur d'interface utilisateur moderne basé sur UI Toolkit (UXML + USS + C#).
    /// Conforme aux exigences académiques : inspiré du web (HTML = UXML, CSS = USS, JS/DOM = C#).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class ScenarioUI_UIToolkit : MonoBehaviour
    {
        public static ScenarioUI_UIToolkit Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance() => Instance = null;

        [Header("Asset UI Toolkit")]
        [SerializeField] private UIDocument uiDocument;
        [SerializeField] private StyleSheet customStyleSheet;

        // Éléments du HUD Supérieur (Query par nom UXML)
        private Label scoreLabel;
        private Label glovesLabel;
        private Label dangersLabel;
        private Label promptLabel;
        private ProgressBar bloodBar;

        // Modales et Panneaux
        private VisualElement modalOverlay;
        private VisualElement briefingPanel;
        private Label briefingTitle;
        private Label briefingContent;
        private Button startBriefingBtn;

        private VisualElement qcmPanel;
        private Label qcmQuestion;
        private Button[] qcmButtons;

        private VisualElement actionMenuPanel;
        private Label actionMenuTitle;
        private VisualElement actionButtonsContainer;

        private VisualElement phonePanel;
        private Button phoneBtn15;
        private Button phoneBtn18;
        private Button phoneBtn112;
        private Button phoneBtn17;

        private VisualElement feedbackPanel;
        private Label feedbackTitle;
        private Label feedbackPoints;
        private Label feedbackMessage;
        private Button feedbackContinueBtn;

        private VisualElement endPanel;
        private Label endTitle;
        private Label endSummary;
        private Button restartBtn;

        private Action currentFeedbackDismissCallback;
        private Action<int> currentQcmCallback;
        private List<(string label, Action action)> currentActionMenuList;
        private (string number, bool correct)[] currentPhoneOptions;
        private Action<bool, string> currentPhoneCallback;

        // Événements
        public event Action OnBriefingFinished;
        public event Action OnFeedbackDismissed;

        public bool IsModalActive
        {
            get
            {
                if (modalOverlay == null) return false;
                if (modalOverlay.ClassListContains("hidden")) return false;
                if (modalOverlay.style.display == DisplayStyle.None) return false;

                bool anyPanelOpen = (briefingPanel != null && !briefingPanel.ClassListContains("hidden")) ||
                                    (qcmPanel != null && !qcmPanel.ClassListContains("hidden")) ||
                                    (actionMenuPanel != null && !actionMenuPanel.ClassListContains("hidden")) ||
                                    (phonePanel != null && !phonePanel.ClassListContains("hidden")) ||
                                    (feedbackPanel != null && !feedbackPanel.ClassListContains("hidden")) ||
                                    (endPanel != null && !endPanel.ClassListContains("hidden"));
                return anyPanelOpen;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;

            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>();
            }

            if (uiDocument != null)
            {
#if UNITY_EDITOR
                if (uiDocument.panelSettings == null)
                {
                    uiDocument.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
                }
                if (uiDocument.visualTreeAsset == null)
                {
                    uiDocument.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/HUD_Scenario1.uxml");
                }
#endif
                if (uiDocument.panelSettings == null)
                {
                    var ps = ScriptableObject.CreateInstance<PanelSettings>();
                    ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                    ps.referenceResolution = new Vector2Int(1920, 1080);
                    ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
                    ps.match = 0.5f;
                    uiDocument.panelSettings = ps;
                }
            }
        }

        private void OnEnable()
        {
            InitializeElements();
        }

        private void Start()
        {
            InitializeElements();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void InitializeElements()
        {
            if (uiDocument == null)
            {
                uiDocument = GetComponent<UIDocument>();
            }
            if (uiDocument == null) return;

#if UNITY_EDITOR
            if (uiDocument.panelSettings == null)
            {
                uiDocument.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
            }
            if (uiDocument.visualTreeAsset == null)
            {
                uiDocument.visualTreeAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/HUD_Scenario1.uxml");
            }
#endif

            VisualElement root = uiDocument.rootVisualElement;
            if (root == null) return;

            // Cloner l'arborescence UXML si rootVisualElement est vide
            if (root.childCount == 0 && uiDocument.visualTreeAsset != null)
            {
                uiDocument.visualTreeAsset.CloneTree(root);
            }

            if (customStyleSheet != null && !root.styleSheets.Contains(customStyleSheet))
            {
                root.styleSheets.Add(customStyleSheet);
            }

            // Requêtes DOM / UXML (équivalent de document.querySelector en Web)
            scoreLabel = root.Q<Label>("score-label");
            glovesLabel = root.Q<Label>("gloves-label");
            dangersLabel = root.Q<Label>("dangers-label");
            promptLabel = root.Q<Label>("prompt-label");
            bloodBar = root.Q<ProgressBar>("blood-bar");

            modalOverlay = root.Q<VisualElement>("modal-overlay");

            // 1. Briefing
            briefingPanel = root.Q<VisualElement>("briefing-panel");
            briefingTitle = root.Q<Label>("briefing-title");
            briefingContent = root.Q<Label>("briefing-content");
            startBriefingBtn = root.Q<Button>("start-briefing-btn");
            if (startBriefingBtn != null)
            {
                startBriefingBtn.clicked -= DismissBriefing;
                startBriefingBtn.clicked += DismissBriefing;
            }

            // 2. QCM
            qcmPanel = root.Q<VisualElement>("qcm-panel");
            qcmQuestion = root.Q<Label>("qcm-question");
            qcmButtons = new Button[4];
            for (int i = 0; i < 4; i++)
            {
                qcmButtons[i] = root.Q<Button>($"qcm-btn-{i}");
            }

            // 3. Menu d'actions
            actionMenuPanel = root.Q<VisualElement>("action-menu-panel");
            actionMenuTitle = root.Q<Label>("action-menu-title");
            actionButtonsContainer = root.Q<VisualElement>("action-buttons-container");

            // 4. Téléphone
            phonePanel = root.Q<VisualElement>("phone-panel");
            phoneBtn15 = root.Q<Button>("phone-btn-15");
            phoneBtn18 = root.Q<Button>("phone-btn-18");
            phoneBtn112 = root.Q<Button>("phone-btn-112");
            phoneBtn17 = root.Q<Button>("phone-btn-17");

            // 5. Feedback
            feedbackPanel = root.Q<VisualElement>("feedback-panel");
            feedbackTitle = root.Q<Label>("feedback-title");
            feedbackPoints = root.Q<Label>("feedback-points");
            feedbackMessage = root.Q<Label>("feedback-message");
            feedbackContinueBtn = root.Q<Button>("feedback-continue-btn");
            if (feedbackContinueBtn != null)
            {
                feedbackContinueBtn.clicked -= DismissFeedback;
                feedbackContinueBtn.clicked += DismissFeedback;
            }

            if (ProjectXR.Core.ScoreManager.Instance != null)
            {
                ProjectXR.Core.ScoreManager.Instance.OnScoreChanged -= UpdateScoreUI;
                ProjectXR.Core.ScoreManager.Instance.OnScoreChanged += UpdateScoreUI;
                UpdateScoreUI(ProjectXR.Core.ScoreManager.Instance.CurrentScore);
            }

            // 6. Fin
            endPanel = root.Q<VisualElement>("end-panel");
            endTitle = root.Q<Label>("end-title");
            endSummary = root.Q<Label>("end-summary");
            restartBtn = root.Q<Button>("restart-btn");
            if (restartBtn != null)
            {
                restartBtn.clickable = new Clickable(() =>
                {
                    ProjectXR.Core.GameManager.Instance?.RestartCurrentScene();
                });
            }
        }

        public void DismissBriefing()
        {
            HideModal();
            OnBriefingFinished?.Invoke();
            ScenarioUIController.Instance?.NotifyBriefingFinished();
        }

        private void Update()
        {
            // Libérer le curseur de la souris dès qu'une modale est active pour permettre le clic en mode simulateur XR
            if (IsModalActive)
            {
                UnityEngine.Cursor.lockState = CursorLockMode.None;
                UnityEngine.Cursor.visible = true;
            }

            // 1. Briefing : Espace ou Entrée pour lancer la simulation
            if (briefingPanel != null && !briefingPanel.ClassListContains("hidden"))
            {
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                {
                    DismissBriefing();
                }
#else
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    DismissBriefing();
                }
#endif
            }

            // 2. Clavier : Touches 1, 2, 3, 4 pour répondre immédiatement au QCM sans souris
            if (qcmPanel != null && !qcmPanel.ClassListContains("hidden"))
            {
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SelectQCMOption(0);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SelectQCMOption(1);
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SelectQCMOption(2);
                    else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SelectQCMOption(3);
                }
#else
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectQCMOption(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectQCMOption(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectQCMOption(2);
                else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SelectQCMOption(3);
#endif
            }

            // 3. Clavier : Touches 1, 2, 3, 4 pour choisir une action dans le menu d'évaluation (S1-E4)
            if (actionMenuPanel != null && !actionMenuPanel.ClassListContains("hidden"))
            {
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SelectActionMenuOption(0);
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SelectActionMenuOption(1);
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SelectActionMenuOption(2);
                    else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SelectActionMenuOption(3);
                }
#else
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectActionMenuOption(0);
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectActionMenuOption(1);
                else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectActionMenuOption(2);
                else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SelectActionMenuOption(3);
#endif
            }

            // 4. Clavier : Touches 1, 2, 3, 4 pour composer le numéro d'urgence au téléphone (S1-E6)
            if (phonePanel != null && !phonePanel.ClassListContains("hidden"))
            {
#if ENABLE_INPUT_SYSTEM
                var kb = UnityEngine.InputSystem.Keyboard.current;
                if (kb != null)
                {
                    if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) DialPhoneOption("15");
                    else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) DialPhoneOption("18");
                    else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) DialPhoneOption("112");
                    else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) DialPhoneOption("17");
                }
#else
                if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) DialPhoneOption("15");
                else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) DialPhoneOption("18");
                else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) DialPhoneOption("112");
                else if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) DialPhoneOption("17");
#endif
            }

            // 5. Clavier : Espace ou Entrée pour valider immédiatement le feedback pédagogique
            if (feedbackPanel != null && !feedbackPanel.ClassListContains("hidden"))
            {
#if ENABLE_INPUT_SYSTEM
                if (UnityEngine.InputSystem.Keyboard.current != null &&
                    (UnityEngine.InputSystem.Keyboard.current.spaceKey.wasPressedThisFrame ||
                     UnityEngine.InputSystem.Keyboard.current.enterKey.wasPressedThisFrame ||
                     UnityEngine.InputSystem.Keyboard.current.numpadEnterKey.wasPressedThisFrame))
                {
                    DismissFeedback();
                }
#else
                if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                {
                    DismissFeedback();
                }
#endif
            }
        }

        private void OnGUI()
        {
            // Barre d'aide et boutons de clic direct IMGUI (garantis 100% sans conflit d'EventSystem ni de raycast XR)
            if (actionMenuPanel != null && !actionMenuPanel.ClassListContains("hidden") && currentActionMenuList != null && currentActionMenuList.Count > 0)
            {
                GUILayout.BeginArea(new Rect(Screen.width * 0.12f, Screen.height - 110, Screen.width * 0.76f, 100));
                GUILayout.BeginHorizontal("box");
                for (int i = 0; i < currentActionMenuList.Count; i++)
                {
                    int idx = i;
                    if (GUILayout.Button($"[ {idx + 1} ]  {currentActionMenuList[i].label}", GUILayout.Height(50)))
                    {
                        SelectActionMenuOption(idx);
                    }
                }
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            else if (phonePanel != null && !phonePanel.ClassListContains("hidden") && currentPhoneCallback != null)
            {
                GUILayout.BeginArea(new Rect(Screen.width * 0.15f, Screen.height - 100, Screen.width * 0.7f, 90));
                GUILayout.BeginHorizontal("box");
                if (GUILayout.Button("[ 1 ] 15 (SAMU)", GUILayout.Height(45))) DialPhoneOption("15");
                if (GUILayout.Button("[ 2 ] 18 (Pompiers)", GUILayout.Height(45))) DialPhoneOption("18");
                if (GUILayout.Button("[ 3 ] 112 (Numéro Européen)", GUILayout.Height(45))) DialPhoneOption("112");
                if (GUILayout.Button("[ 4 ] 17 (Police)", GUILayout.Height(45))) DialPhoneOption("17");
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }
            else if (feedbackPanel != null && !feedbackPanel.ClassListContains("hidden"))
            {
                GUILayout.BeginArea(new Rect(Screen.width * 0.35f, Screen.height - 90, Screen.width * 0.3f, 75));
                if (GUILayout.Button("[ ESPACE / ENTRÉE ] Continuer", GUILayout.Height(45)))
                {
                    DismissFeedback();
                }
                GUILayout.EndArea();
            }
        }

        // =========================================================================
        // MÉTHODES DE MISE À JOUR DU HUD (RUNTIME)
        // =========================================================================

        public void UpdateScoreUI(int score)
        {
            if (scoreLabel != null)
            {
                scoreLabel.text = $"Score : {score} pts";
            }
        }

        public void UpdateBloodUI(float current, float max)
        {
            if (bloodBar != null)
            {
                bloodBar.lowValue = 0f;
                bloodBar.highValue = max;
                bloodBar.value = current;

                float ratio = Mathf.Clamp01(current / max);
                int pct = Mathf.CeilToInt(ratio * 100f);
                bloodBar.title = $"{pct}%";

                // Modification dynamique de couleur dans le style CSS/USS
                var progressEl = bloodBar.Q(className: "unity-progress-bar__progress");
                if (progressEl != null)
                {
                    if (pct <= 25)
                        progressEl.style.backgroundColor = new StyleColor(new Color(0.92f, 0.15f, 0.15f));
                    else if (pct <= 55)
                        progressEl.style.backgroundColor = new StyleColor(new Color(0.95f, 0.70f, 0.15f));
                    else
                        progressEl.style.backgroundColor = new StyleColor(new Color(0.15f, 0.75f, 0.35f));
                }
            }
        }

        public void UpdateDangersCounter(int found, int total)
        {
            if (dangersLabel != null)
            {
                dangersLabel.text = $"Dangers repérés : {found}/{total}";
            }
        }

        public void UpdateGlovesStatus(bool equipped)
        {
            if (glovesLabel != null)
            {
                if (equipped)
                {
                    glovesLabel.text = "Gants : Enfilés ✔";
                    glovesLabel.RemoveFromClassList("gloves-badge");
                    glovesLabel.AddToClassList("gloves-badge-ok");
                }
                else
                {
                    glovesLabel.text = "Gants : Non enfilés ✖";
                    glovesLabel.RemoveFromClassList("gloves-badge-ok");
                    glovesLabel.AddToClassList("gloves-badge");
                }
            }
        }

        public void SetStepPrompt(string prompt)
        {
            if (promptLabel != null)
            {
                promptLabel.text = prompt;
            }
        }

        // =========================================================================
        // GESTION DES FENÊTRES MODALES CONTEXTUELLES (FLEXBOX SHOW/HIDE)
        // =========================================================================

        private void HideAllModals()
        {
            briefingPanel?.AddToClassList("hidden");
            qcmPanel?.AddToClassList("hidden");
            actionMenuPanel?.AddToClassList("hidden");
            phonePanel?.AddToClassList("hidden");
            feedbackPanel?.AddToClassList("hidden");
            endPanel?.AddToClassList("hidden");
        }

        public void HideModal()
        {
            HideAllModals();
            if (modalOverlay != null)
            {
                modalOverlay.AddToClassList("hidden");
            }
        }

        public void ShowBriefing(string title, string content)
        {
            HideAllModals();
            if (modalOverlay != null) modalOverlay.RemoveFromClassList("hidden");
            if (briefingPanel != null)
            {
                briefingPanel.RemoveFromClassList("hidden");
                if (briefingTitle != null && !string.IsNullOrEmpty(title)) briefingTitle.text = title;
                if (briefingContent != null) briefingContent.text = content;
            }
        }

        public void ShowBriefing(string content)
        {
            ShowBriefing("SCÉNARIO 1 : HÉMORRAGIE (ACCIDENT DE LA ROUTE)", content);
        }

        public void ShowQCM(string question, string[] options, Action<int> onOptionSelected)
        {
            HideAllModals();
            currentQcmCallback = onOptionSelected;
            if (modalOverlay != null) modalOverlay.RemoveFromClassList("hidden");
            if (qcmPanel != null)
            {
                qcmPanel.RemoveFromClassList("hidden");
                if (qcmQuestion != null) qcmQuestion.text = question;

                for (int i = 0; i < qcmButtons.Length; i++)
                {
                    if (qcmButtons[i] == null) continue;

                    if (options != null && i < options.Length)
                    {
                        qcmButtons[i].RemoveFromClassList("hidden");
                        qcmButtons[i].text = options[i];
                        int choiceIdx = i;

                        // Remplacement propre du callback
                        qcmButtons[i].clickable = new Clickable(() =>
                        {
                            SelectQCMOption(choiceIdx);
                        });
                    }
                    else
                    {
                        qcmButtons[i].AddToClassList("hidden");
                    }
                }
            }
        }

        public void SelectQCMOption(int index)
        {
            if (currentQcmCallback != null)
            {
                var callback = currentQcmCallback;
                currentQcmCallback = null;
                HideModal();
                callback.Invoke(index);
            }
            else
            {
                HideModal();
            }
        }

        public void ShowActionMenu(string title, List<(string label, Action action)> actions)
        {
            HideAllModals();
            currentActionMenuList = actions;
            if (modalOverlay != null) modalOverlay.RemoveFromClassList("hidden");
            if (actionMenuPanel != null)
            {
                actionMenuPanel.RemoveFromClassList("hidden");
                if (actionMenuTitle != null) actionMenuTitle.text = title;

                if (actionButtonsContainer != null)
                {
                    actionButtonsContainer.Clear();
                    if (actions != null)
                    {
                        for (int i = 0; i < actions.Count; i++)
                        {
                            int actionIdx = i;
                            var item = actions[i];
                            Button btn = new Button();
                            btn.text = $"[{actionIdx + 1}]  {item.label}";
                            btn.AddToClassList("btn");
                            btn.AddToClassList("btn-option");

                            btn.clicked += () =>
                            {
                                SelectActionMenuOption(actionIdx);
                            };
                            btn.RegisterCallback<ClickEvent>(evt =>
                            {
                                SelectActionMenuOption(actionIdx);
                            });

                            actionButtonsContainer.Add(btn);
                        }
                    }
                }
            }
        }

        public void SelectActionMenuOption(int index)
        {
            if (currentActionMenuList != null && index >= 0 && index < currentActionMenuList.Count)
            {
                var actionItem = currentActionMenuList[index];
                currentActionMenuList = null;
                HideModal();
                actionItem.action?.Invoke();
            }
            else
            {
                HideModal();
            }
        }

        public void ShowPhone(string instruction, (string number, bool correct)[] options, Action<bool, string> onNumberSelected)
        {
            HideAllModals();
            currentPhoneOptions = options;
            currentPhoneCallback = onNumberSelected;
            if (modalOverlay != null) modalOverlay.RemoveFromClassList("hidden");
            if (phonePanel != null)
            {
                phonePanel.RemoveFromClassList("hidden");

                SetupPhoneButton(phoneBtn15, "[1] 15 (SAMU)", options, onNumberSelected);
                SetupPhoneButton(phoneBtn18, "[2] 18 (Pompiers)", options, onNumberSelected);
                SetupPhoneButton(phoneBtn112, "[3] 112 (Numéro Européen)", options, onNumberSelected);
                SetupPhoneButton(phoneBtn17, "[4] 17 (Police)", options, onNumberSelected);
            }
        }

        public void DialPhoneOption(string numPrefix)
        {
            if (currentPhoneCallback != null)
            {
                var cb = currentPhoneCallback;
                currentPhoneCallback = null;
                var opts = currentPhoneOptions;
                currentPhoneOptions = null;
                HideModal();

                bool isCorrect = false;
                if (opts != null)
                {
                    foreach (var opt in opts)
                    {
                        if (opt.number.Contains(numPrefix))
                        {
                            isCorrect = opt.correct;
                            break;
                        }
                    }
                }
                cb.Invoke(isCorrect, numPrefix);
            }
            else
            {
                HideModal();
            }
        }

        private void SetupPhoneButton(Button btn, string label, (string number, bool correct)[] options, Action<bool, string> onNumberSelected)
        {
            if (btn == null) return;
            btn.text = label;
            string numPrefix = "15";
            if (label.Contains("18")) numPrefix = "18";
            else if (label.Contains("112")) numPrefix = "112";
            else if (label.Contains("17")) numPrefix = "17";

            string targetPrefix = numPrefix;
            btn.clickable = null;
            btn.clicked -= () => DialPhoneOption(targetPrefix);
            btn.clicked += () => DialPhoneOption(targetPrefix);
            btn.RegisterCallback<ClickEvent>(evt => DialPhoneOption(targetPrefix));
        }

        public void ShowFeedback(string title, string message, int pointsChange, bool isSuccess, Action onDismiss = null)
        {
            currentFeedbackDismissCallback = onDismiss;
            HideAllModals();
            if (modalOverlay != null) modalOverlay.RemoveFromClassList("hidden");
            if (feedbackPanel != null)
            {
                feedbackPanel.RemoveFromClassList("hidden");

                if (feedbackTitle != null)
                {
                    feedbackTitle.text = title;
                    feedbackTitle.style.color = isSuccess ? new StyleColor(new Color(0.15f, 0.85f, 0.40f)) : new StyleColor(new Color(0.95f, 0.25f, 0.25f));
                }

                if (feedbackPoints != null)
                {
                    string sign = pointsChange >= 0 ? "+" : "";
                    feedbackPoints.text = $"{sign}{pointsChange} points";
                    feedbackPoints.style.color = isSuccess ? new StyleColor(new Color(0.20f, 0.90f, 0.45f)) : new StyleColor(new Color(0.95f, 0.35f, 0.35f));
                }

                if (feedbackMessage != null)
                {
                    feedbackMessage.text = message;
                }

                var btn = feedbackPanel.Q<Button>("feedback-continue-btn") ?? feedbackContinueBtn;
                if (btn != null)
                {
                    btn.clicked -= DismissFeedback;
                    btn.clicked += DismissFeedback;
                }
            }
            else
            {
                DismissFeedback();
            }
        }

        public void DismissFeedback()
        {
            HideModal();
            OnFeedbackDismissed?.Invoke();
            ScenarioUIController.Instance?.NotifyFeedbackDismissed();
            var cb = currentFeedbackDismissCallback;
            currentFeedbackDismissCallback = null;
            cb?.Invoke();
        }

        public void ShowEndScreen(int finalScore, int maxScore, bool success)
        {
            HideAllModals();
            if (modalOverlay != null) modalOverlay.RemoveFromClassList("hidden");
            if (endPanel != null)
            {
                endPanel.RemoveFromClassList("hidden");
                if (endTitle != null)
                {
                    endTitle.text = success ? "SCÉNARIO VALIDÉ ! FÉLICITATIONS" : "ÉCHEC DU SCÉNARIO";
                    endTitle.style.color = success ? new StyleColor(new Color(0.20f, 0.85f, 0.45f)) : new StyleColor(new Color(0.95f, 0.25f, 0.25f));
                }
                if (endSummary != null)
                {
                    endSummary.text = $"Votre score final : {finalScore} / {maxScore} points.\n" +
                                     (success ? "Protocole de prise en charge d'hémorragie maîtrisé." : "La victime n'a pas pu être stabilisée à temps.");
                }
            }
        }
    }
}
