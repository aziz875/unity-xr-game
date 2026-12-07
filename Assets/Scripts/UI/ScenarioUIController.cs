using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectXR.UI
{
    /// <summary>
    /// Contrôleur des interfaces utilisateur (UI) du scénario d'accident.
    /// Démontre la gestion complète des interfaces utilisateur attendue pour la validation :
    /// - Écran de Briefing
    /// - HUD dynamique (Barre de sang Slider, Score, Dangers)
    /// - Menu d'actions contextuel (ACT)
    /// - Panneaux de questions à choix multiples (QCM)
    /// - Clavier / Sélection de numéro d'urgence (TEL)
    /// - Panneau de feedback pédagogique (explications médicales)
    /// - Écran de fin (validation / échec)
    /// </summary>
    public class ScenarioUIController : MonoBehaviour
    {
        public static ScenarioUIController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance() => Instance = null;

        [Header("Mode d'Interface (UI System)")]
        [Tooltip("Si coché (défaut), utilise UI Toolkit (UXML + USS + C#) inspiré du web requis par le professeur. Si décoché, utilise l'ancien Canvas UGUI.")]
        [SerializeField] private bool useUIToolkit = true;

        public bool UseUIToolkit
        {
            get => useUIToolkit;
            set
            {
                useUIToolkit = value;
                ApplyUISystemMode();
            }
        }

        [Header("HUD")]
        [SerializeField] private Slider bloodSlider;
        [SerializeField] private Text bloodLabelText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text dangersText;
        [SerializeField] private Text stepPromptText;
        [SerializeField] private Text glovesStatusText;

        [Header("Panneau Briefing (S1-E0)")]
        [SerializeField] private GameObject briefingPanel;
        [SerializeField] private Text briefingContentText;
        [SerializeField] private Button startBriefingButton;

        [Header("Menu Contextuel d'Actions (ACT)")]
        [SerializeField] private GameObject actionMenuPanel;
        [SerializeField] private Text actionMenuTitleText;
        [SerializeField] private Transform actionButtonsContainer;
        [SerializeField] private GameObject actionButtonPrefab;

        [Header("Panneau QCM (QCM)")]
        [SerializeField] private GameObject qcmPanel;
        [SerializeField] private Text qcmQuestionText;
        [SerializeField] private Button[] qcmOptionButtons;
        [SerializeField] private Text[] qcmOptionTexts;

        [Header("Panneau Téléphone (TEL)")]
        [SerializeField] private GameObject phonePanel;
        [SerializeField] private Text phoneInstructionText;
        [SerializeField] private Button[] phoneDialButtons;
        [SerializeField] private Text[] phoneDialTexts;

        [Header("Panneau de Feedback Pédagogique")]
        [SerializeField] private GameObject feedbackPanel;
        [SerializeField] private Text feedbackTitleText;
        [SerializeField] private Text feedbackMessageText;
        [SerializeField] private Text feedbackPointsText;
        [SerializeField] private Button feedbackContinueButton;

        [Header("Panneau de Fin de Scénario")]
        [SerializeField] private GameObject endPanel;
        [SerializeField] private Text endTitleText;
        [SerializeField] private Text endSummaryText;
        [SerializeField] private Button restartButton;

        public event Action OnBriefingFinished;
        public event Action OnFeedbackDismissed;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // S'assurer qu'il n'y a qu'un seul EventSystem actif dans la scène
            var eventSystems = FindObjectsByType<UnityEngine.EventSystems.EventSystem>();
            if (eventSystems.Length > 1)
            {
                for (int i = 1; i < eventSystems.Length; i++)
                {
                    Destroy(eventSystems[i].gameObject);
                }
            }

#if ENABLE_INPUT_SYSTEM
            var uiModule = FindAnyObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (uiModule != null)
            {
                uiModule.AssignDefaultActions();
            }
#endif

            if (startBriefingButton != null)
                startBriefingButton.onClick.AddListener(() => OnBriefingFinished?.Invoke());

            if (feedbackContinueButton != null)
                feedbackContinueButton.onClick.AddListener(() => OnFeedbackDismissed?.Invoke());

            if (restartButton != null)
                restartButton.onClick.AddListener(() => ProjectXR.Core.GameManager.Instance?.RestartCurrentScene());

            useUIToolkit = true;

            // S'assurer que UI Toolkit est actif et instancié
            var existingToolkits = FindObjectsByType<ScenarioUI_UIToolkit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (existingToolkits.Length == 0)
            {
                GameObject tkGo = new GameObject("UI_Toolkit_HUD");
                var doc = tkGo.AddComponent<UnityEngine.UIElements.UIDocument>();
#if UNITY_EDITOR
                doc.panelSettings = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.PanelSettings>("Assets/UI/PanelSettings.asset");
                var uxml = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.UIElements.VisualTreeAsset>("Assets/UI/HUD_Scenario1.uxml");
                if (uxml != null) doc.visualTreeAsset = uxml;
#endif
                if (doc.panelSettings == null)
                {
                    var ps = ScriptableObject.CreateInstance<UnityEngine.UIElements.PanelSettings>();
                    ps.scaleMode = UnityEngine.UIElements.PanelScaleMode.ScaleWithScreenSize;
                    ps.referenceResolution = new Vector2Int(1920, 1080);
                    ps.screenMatchMode = UnityEngine.UIElements.PanelScreenMatchMode.MatchWidthOrHeight;
                    ps.match = 0.5f;
                    doc.panelSettings = ps;
                }
                tkGo.AddComponent<ScenarioUI_UIToolkit>();
            }
            else
            {
                foreach (var tk in existingToolkits)
                {
                    tk.gameObject.SetActive(true);
                    tk.InitializeElements();
                }
            }

            ApplyUISystemMode();
        }

        private void Start()
        {
            ApplyUISystemMode();

            if (ProjectXR.Core.ScoreManager.Instance != null)
            {
                ProjectXR.Core.ScoreManager.Instance.OnScoreChanged -= UpdateScoreUI;
                ProjectXR.Core.ScoreManager.Instance.OnScoreChanged += UpdateScoreUI;
                UpdateScoreUI(ProjectXR.Core.ScoreManager.Instance.CurrentScore);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ApplyUISystemMode()
        {
            if (useUIToolkit)
            {
                // Désactiver tous les Canvas UGUI pour éliminer tout conflit ou superposition
                var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var c in canvases)
                {
                    if (c.name.Contains("Canvas_HUD") || c.name.Contains("Canvas"))
                    {
                        c.gameObject.SetActive(false);
                    }
                }

                // S'assurer que le GameObject UI_Toolkit_HUD est actif
                var toolkits = FindObjectsByType<ScenarioUI_UIToolkit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var tk in toolkits)
                {
                    tk.gameObject.SetActive(true);
                    tk.InitializeElements();
                }
            }
            else
            {
                var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var c in canvases)
                {
                    if (c.name.Contains("Canvas_HUD"))
                    {
                        c.gameObject.SetActive(true);
                    }
                }
                var toolkits = FindObjectsByType<ScenarioUI_UIToolkit>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                foreach (var tk in toolkits)
                {
                    tk.gameObject.SetActive(false);
                }
            }
        }

        public void NotifyBriefingFinished() => OnBriefingFinished?.Invoke();
        public void NotifyFeedbackDismissed() => OnFeedbackDismissed?.Invoke();

        public bool IsAnyModalActive
        {
            get
            {
                if (useUIToolkit && ScenarioUI_UIToolkit.Instance != null)
                    return ScenarioUI_UIToolkit.Instance.IsModalActive;

                return (briefingPanel != null && briefingPanel.activeSelf) ||
                       (actionMenuPanel != null && actionMenuPanel.activeSelf) ||
                       (qcmPanel != null && qcmPanel.activeSelf) ||
                       (phonePanel != null && phonePanel.activeSelf) ||
                       (feedbackPanel != null && feedbackPanel.activeSelf) ||
                       (endPanel != null && endPanel.activeSelf);
            }
        }

        public void UpdateScoreUI(int score)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.UpdateScoreUI(score);
            }
            else if (scoreText != null)
            {
                scoreText.text = $"Score : {score} pts";
            }
        }

        public void UpdateBloodUI(float current, float max)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.UpdateBloodUI(current, max);
            }
            else if (bloodLabelText != null)
            {
                int pct = Mathf.Clamp(Mathf.RoundToInt((current / max) * 100f), 0, 100);
                bloodLabelText.text = $"ÉTAT DE LA VICTIME (RÉSERVE SANGUINE : {pct}%)";
                if (pct <= 25)
                    bloodLabelText.color = new Color(1f, 0.35f, 0.35f);
                else if (pct <= 50)
                    bloodLabelText.color = new Color(1f, 0.85f, 0.2f);
                else
                    bloodLabelText.color = Color.white;
            }
        }

        public void UpdateDangersCounter(int found, int total)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.UpdateDangersCounter(found, total);
            }
            else if (dangersText != null)
            {
                dangersText.text = $"Dangers repérés : {found}/{total}";
            }
        }

        public void UpdateStepPrompt(string prompt)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.SetStepPrompt(prompt);
            }
            else if (stepPromptText != null)
            {
                stepPromptText.text = prompt;
            }
        }

        public void SetGlovesEquipped(bool equipped)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.UpdateGlovesStatus(equipped);
            }
            else if (glovesStatusText != null)
            {
                glovesStatusText.text = equipped ? "Gants de protection : Enfilés ✔" : "Gants de protection : Non enfilés ✖";
                glovesStatusText.color = equipped ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.9f, 0.4f, 0.2f);
            }
        }

        public void ShowBriefing(string title, string content)
        {
            HideAllPanels();
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.ShowBriefing(title, content);
                return;
            }

            if (briefingPanel != null)
            {
                briefingPanel.SetActive(true);
                if (briefingContentText != null) briefingContentText.text = content;
            }
        }

        public void HideBriefing()
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.HideModal();
            }
            if (briefingPanel != null) briefingPanel.SetActive(false);
        }

        public void ShowActionMenu(string title, List<(string label, Action action)> actions)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.ShowActionMenu(title, actions);
                return;
            }

            if (actionMenuPanel == null) return;
            actionMenuPanel.SetActive(true);
            if (actionMenuTitleText != null) actionMenuTitleText.text = title;

            // S'assurer qu'un conteneur avec VerticalLayoutGroup existe
            if (actionButtonsContainer == null)
            {
                var found = actionMenuPanel.transform.Find("Buttons_Container");
                if (found != null) actionButtonsContainer = found;
                else
                {
                    GameObject containerGo = new GameObject("Buttons_Container", typeof(RectTransform));
                    containerGo.transform.SetParent(actionMenuPanel.transform, false);
                    actionButtonsContainer = containerGo.transform;
                }
            }

            VerticalLayoutGroup vLayout = actionButtonsContainer.GetComponent<VerticalLayoutGroup>();
            if (vLayout == null) vLayout = actionButtonsContainer.gameObject.AddComponent<VerticalLayoutGroup>();
            vLayout.spacing = 14;
            vLayout.childControlHeight = true;
            vLayout.childControlWidth = true;
            vLayout.childForceExpandHeight = false;
            vLayout.childAlignment = TextAnchor.UpperCenter;

            // Nettoyer les boutons existants
            foreach (Transform child in actionButtonsContainer)
            {
                Destroy(child.gameObject);
            }

            Font font = actionMenuTitleText != null ? actionMenuTitleText.font : null;

            // Générer dynamiquement les boutons d'action avec dimensions et style garantis
            foreach (var item in actions)
            {
                GameObject btnObj = null;
                if (actionButtonPrefab != null)
                {
                    btnObj = Instantiate(actionButtonPrefab, actionButtonsContainer);
                }
                else
                {
                    btnObj = new GameObject("Action_Btn", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
                    btnObj.transform.SetParent(actionButtonsContainer, false);

                    GameObject textObj = new GameObject("Label", typeof(RectTransform), typeof(Text));
                    textObj.transform.SetParent(btnObj.transform, false);
                    RectTransform textRt = textObj.GetComponent<RectTransform>();
                    textRt.anchorMin = Vector2.zero;
                    textRt.anchorMax = Vector2.one;
                    textRt.sizeDelta = Vector2.zero;
                }

                btnObj.SetActive(true);

                // Forcer une hauteur visible et confortable (62px)
                LayoutElement le = btnObj.GetComponent<LayoutElement>();
                if (le == null) le = btnObj.AddComponent<LayoutElement>();
                le.preferredHeight = 62f;
                le.minHeight = 55f;
                le.flexibleHeight = 0f;

                Image btnImg = btnObj.GetComponent<Image>();
                if (btnImg != null)
                {
                    btnImg.color = new Color(0.18f, 0.30f, 0.48f, 1f);
                }

                Button btn = btnObj.GetComponent<Button>();
                if (btn != null)
                {
                    ColorBlock cb = btn.colors;
                    cb.normalColor = new Color(0.18f, 0.30f, 0.48f, 1f);
                    cb.highlightedColor = new Color(0.28f, 0.45f, 0.70f, 1f);
                    cb.pressedColor = new Color(0.12f, 0.22f, 0.38f, 1f);
                    btn.colors = cb;
                }

                Text txt = btnObj.GetComponentInChildren<Text>();
                if (txt != null)
                {
                    txt.text = item.label;
                    txt.fontSize = 20;
                    txt.fontStyle = FontStyle.Bold;
                    txt.color = Color.white;
                    txt.alignment = TextAnchor.MiddleCenter;
                    txt.raycastTarget = false;
                    if (font != null && txt.font == null) txt.font = font;
                }

                Action callback = item.action;
                btn.onClick.RemoveAllListeners();
                btn.onClick.AddListener(() =>
                {
                    HideActionMenu();
                    callback?.Invoke();
                });
            }
            ScenarioUI_UIToolkit.Instance?.ShowActionMenu(title, actions);
        }

        public void HideActionMenu()
        {
            if (actionMenuPanel != null) actionMenuPanel.SetActive(false);
            ScenarioUI_UIToolkit.Instance?.HideModal();
        }

        public void ShowQCM(string question, string[] options, Action<int> onSelectCallback)
        {
            HideAllPanels();
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.ShowQCM(question, options, onSelectCallback);
                return;
            }

            if (qcmPanel == null) return;
            qcmPanel.SetActive(true);

            if (qcmQuestionText != null) qcmQuestionText.text = question;

            for (int i = 0; i < qcmOptionButtons.Length; i++)
            {
                if (i < options.Length)
                {
                    qcmOptionButtons[i].gameObject.SetActive(true);
                    if (qcmOptionTexts[i] != null) qcmOptionTexts[i].text = options[i];

                    int index = i;
                    qcmOptionButtons[i].onClick.RemoveAllListeners();
                    qcmOptionButtons[i].onClick.AddListener(() =>
                    {
                        HideQCM();
                        onSelectCallback?.Invoke(index);
                    });
                }
                else
                {
                    qcmOptionButtons[i].gameObject.SetActive(false);
                }
            }
        }

        public void HideQCM()
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.HideModal();
            }
            if (qcmPanel != null) qcmPanel.SetActive(false);
        }

        public void ShowPhone(string instruction, string[] numbers, Action<string> onDialCallback)
        {
            HideAllPanels();
            if (useUIToolkit)
            {
                if (ScenarioUI_UIToolkit.Instance != null)
                {
                    var phoneOpts = new (string number, bool correct)[]
                    {
                        ("15", true),
                        ("18", true),
                        ("112", true),
                        ("17", false)
                    };
                    ScenarioUI_UIToolkit.Instance.ShowPhone(instruction, phoneOpts, (correct, num) =>
                    {
                        HidePhone();
                        onDialCallback?.Invoke(num);
                    });
                }
                return;
            }

            if (phonePanel == null) return;
            phonePanel.SetActive(true);

            if (phoneInstructionText != null) phoneInstructionText.text = instruction;

            for (int i = 0; i < phoneDialButtons.Length; i++)
            {
                if (i < numbers.Length)
                {
                    phoneDialButtons[i].gameObject.SetActive(true);
                    string num = numbers[i];
                    if (phoneDialTexts[i] != null) phoneDialTexts[i].text = num;

                    phoneDialButtons[i].onClick.RemoveAllListeners();
                    phoneDialButtons[i].onClick.AddListener(() =>
                    {
                        HidePhone();
                        onDialCallback?.Invoke(num);
                    });
                }
                else
                {
                    phoneDialButtons[i].gameObject.SetActive(false);
                }
            }
        }

        public void HidePhone()
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.HideModal();
            }
            if (phonePanel != null) phonePanel.SetActive(false);
        }

        public void ShowFeedback(bool isSuccess, string title, string message, int pointDelta, Action onDismiss)
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.ShowFeedback(title, message, pointDelta, isSuccess, onDismiss);
                return;
            }

            if (feedbackPanel == null) return;
            feedbackPanel.SetActive(true);

            if (feedbackTitleText != null)
            {
                feedbackTitleText.text = title;
                feedbackTitleText.color = isSuccess ? new Color(0.15f, 0.85f, 0.35f) : new Color(0.95f, 0.3f, 0.2f);
            }

            if (feedbackMessageText != null)
                feedbackMessageText.text = message;

            if (feedbackPointsText != null)
            {
                feedbackPointsText.text = pointDelta >= 0 ? $"+{pointDelta} points" : $"{pointDelta} points";
                feedbackPointsText.color = pointDelta >= 0 ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.95f, 0.3f, 0.2f);
            }

            feedbackContinueButton.onClick.RemoveAllListeners();
            feedbackContinueButton.onClick.AddListener(() =>
            {
                HideFeedback();
                onDismiss?.Invoke();
            });
        }

        public void HideFeedback()
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.HideModal();
            }
            if (feedbackPanel != null) feedbackPanel.SetActive(false);
        }

        public void ShowEndScreen(bool isSuccess, int finalScore, float percentage, string summary)
        {
            HideAllPanels();
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.ShowEndScreen(finalScore, 100, isSuccess);
                return;
            }

            if (endPanel == null) return;
            endPanel.SetActive(true);

            if (endTitleText != null)
            {
                endTitleText.text = isSuccess ? "Scénario Validé !" : "Échec du Scénario";
                endTitleText.color = isSuccess ? new Color(0.2f, 0.9f, 0.3f) : new Color(0.95f, 0.25f, 0.2f);
            }

            if (endSummaryText != null)
            {
                endSummaryText.text = $"Score Final : {finalScore} pts ({percentage:F0}%)\n\n{summary}";
            }
        }

        public void HideAllPanels()
        {
            if (useUIToolkit)
            {
                ScenarioUI_UIToolkit.Instance?.HideModal();
            }
            if (briefingPanel != null) briefingPanel.SetActive(false);
            if (actionMenuPanel != null) actionMenuPanel.SetActive(false);
            if (qcmPanel != null) qcmPanel.SetActive(false);
            if (phonePanel != null) phonePanel.SetActive(false);
            if (feedbackPanel != null) feedbackPanel.SetActive(false);
            if (endPanel != null) endPanel.SetActive(false);
        }

        public void SetSlidersAndHUD(Slider slider, Text bloodLabel, Text score, Text dangers, Text stepPrompt, Text glovesStatus)
        {
            bloodSlider = slider;
            bloodLabelText = bloodLabel;
            scoreText = score;
            dangersText = dangers;
            stepPromptText = stepPrompt;
            glovesStatusText = glovesStatus;
        }

        public void ConfigurePanels(
            GameObject briefing, Text briefingContent, Button startBtn,
            GameObject actionMenu, Text actionTitle, Transform actionContainer, GameObject actionBtnPrefab,
            GameObject qcm, Text qcmQuestion, Button[] qcmBtns, Text[] qcmTexts,
            GameObject phone, Text phoneInstruction, Button[] phoneBtns, Text[] phoneTexts,
            GameObject feedback, Text fbTitle, Text fbMsg, Text fbPoints, Button fbBtn,
            GameObject end, Text endTitle, Text endSummary, Button restartBtn)
        {
            briefingPanel = briefing;
            briefingContentText = briefingContent;
            startBriefingButton = startBtn;
            if (startBriefingButton != null)
                startBriefingButton.onClick.AddListener(() => OnBriefingFinished?.Invoke());

            actionMenuPanel = actionMenu;
            actionMenuTitleText = actionTitle;
            actionButtonsContainer = actionContainer;
            actionButtonPrefab = actionBtnPrefab;

            qcmPanel = qcm;
            qcmQuestionText = qcmQuestion;
            qcmOptionButtons = qcmBtns;
            qcmOptionTexts = qcmTexts;

            phonePanel = phone;
            phoneInstructionText = phoneInstruction;
            phoneDialButtons = phoneBtns;
            phoneDialTexts = phoneTexts;

            feedbackPanel = feedback;
            feedbackTitleText = fbTitle;
            feedbackMessageText = fbMsg;
            feedbackPointsText = fbPoints;
            feedbackContinueButton = fbBtn;

            endPanel = end;
            endTitleText = endTitle;
            endSummaryText = endSummary;
            restartButton = restartBtn;
            if (restartButton != null)
                restartButton.onClick.AddListener(() => ProjectXR.Core.GameManager.Instance?.RestartCurrentScene());
        }
    }
}
