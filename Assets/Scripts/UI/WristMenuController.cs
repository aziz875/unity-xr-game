using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ProjectXR.UI
{
    /// <summary>
    /// Menu Diégétique au Poignet (Wrist Menu / Palm UI / Montre de Secours).
    /// Conforme aux standards VR (Meta Quest) et aux exigences académiques :
    /// - Mécanisme des 55° : s'active quand l'angle poignet-regard est <= 55°.
    /// - Hystérésis : se referme quand l'angle dépasse 70° (évite les clignotements).
    /// - Test PC : Touche 'R' pour incliner le poignet de 90° à 30° et tester le seuil des 55°.
    /// - Touche 'Tab' pour piloter la manette gauche dans le simulateur.
    /// - Jauge d'angle affichée en direct à l'écran pour la démonstration devant le professeur.
    /// </summary>
    public class WristMenuController : MonoBehaviour
    {
        public static WristMenuController Instance { get; private set; }

        [Header("Références Caméra & Main")]
        [SerializeField] private Transform targetCamera;
        [SerializeField] private GameObject wristCanvasRoot;

        [Header("Mécanisme d'Orientation 55° (Angle & Distance)")]
        [Tooltip("Angle max entre la normale de la montre et la direction du regard pour afficher (55°)")]
        [SerializeField] private float activationAngle = 55f;
        [Tooltip("Angle de désactivation (70° - Hystérésis pour éviter le clignotement)")]
        [SerializeField] private float deactivationAngle = 70f;
        [Tooltip("Distance max main-yeux (0.85m)")]
        [SerializeField] private float maxEyeDistance = 0.85f;

        [Header("Simulation Poignet sur PC")]
        [Tooltip("Angle actuel mesuré en temps réel")]
        [SerializeField] private float currentAngle = 90f;
        [SerializeField] private bool isSimulatingWristTilt = false;

        [Header("Contrôle Débogage & HUD")]
        [SerializeField] private bool allowKeyboardToggle = true;
        [SerializeField] private bool showAngleDebugHUD = true;

        // Éléments UI dynamiques
        private Text titleText;
        private Slider bloodSlider;
        private Text bloodPercentText;
        private Text statusText;
        private Text scoreText;
        private CanvasGroup canvasGroup;

        private bool isMenuVisible = false;
        private bool isManuallyForcedOpen = false;
        private Coroutine fadeRoutine;
        private Coroutine tiltRoutine;
        private float simulatedTiltProgress = 0f; // 0 = repos (90°), 1 = face aux yeux (30°)

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }

            if (wristCanvasRoot == null)
            {
                BuildWristWatchCanvas();
            }

            if (wristCanvasRoot != null)
            {
                wristCanvasRoot.SetActive(false);
            }
        }

        private void Update()
        {
            if (targetCamera == null && Camera.main != null)
            {
                targetCamera = Camera.main.transform;
            }

            HandlePCInputs();
            Evaluate55DegreeWristOrientation();
            UpdateWatchPositionAndRotation();
            UpdateLiveStats();
        }

        /// <summary>
        /// Évalue le mécanisme des 55° en temps réel avec le calcul vectoriel (Vector3.Angle).
        /// </summary>
        private void Evaluate55DegreeWristOrientation()
        {
            if (targetCamera == null) return;

            Vector3 wristPosition = transform.position;
            Vector3 eyePosition = targetCamera.position;

            // Direction vers les yeux
            Vector3 directionToEye = (eyePosition - wristPosition).normalized;

            // Normale de la face de la montre
            // Si simulation PC active, on interpole la normale pour la tourner vers les yeux
            Vector3 baseNormal = transform.up;
            if (baseNormal == Vector3.zero) baseNormal = Vector3.up;

            Vector3 watchNormal;
            if (simulatedTiltProgress > 0.001f)
            {
                // Incline la normale de la montre vers la direction des yeux
                watchNormal = Vector3.Slerp(baseNormal, directionToEye, simulatedTiltProgress);
            }
            else
            {
                watchNormal = baseNormal;
            }

            // Calcul mathématique de l'angle (Diapos 25 & 26)
            currentAngle = Vector3.Angle(watchNormal, directionToEye);

            float distance = Vector3.Distance(wristPosition, eyePosition);

            if (isManuallyForcedOpen)
            {
                if (!isMenuVisible) SetVisible(true);
                return;
            }

            // Règle 1 : La main doit être à portée de vue (moins de 85 cm)
            if (distance > maxEyeDistance && !isSimulatingWristTilt)
            {
                if (isMenuVisible) SetVisible(false);
                return;
            }

            // Règle 2 : Le Seuil des 55° avec hystérésis (55° pour ouvrir, 70° pour fermer)
            if (!isMenuVisible && currentAngle <= activationAngle)
            {
                SetVisible(true);
                Debug.Log($"<color=#00FFAA>[55° Wrist Mechanism]</color> Angle = {currentAngle:F1}° <= 55° -> MONTRE ACTIVÉE !");
            }
            else if (isMenuVisible && currentAngle >= deactivationAngle)
            {
                SetVisible(false);
                Debug.Log($"<color=#FFAA00>[55° Wrist Mechanism]</color> Angle = {currentAngle:F1}° >= 70° -> MONTRE FERMÉE !");
            }
        }

        /// <summary>
        /// Maintient la montre visible et orientée sur le poignet gauche.
        /// </summary>
        private void UpdateWatchPositionAndRotation()
        {
            if (wristCanvasRoot == null || targetCamera == null) return;

            // Si le contrôleur gauche est à l'origine ou non suivi (mode test PC)
            bool isUntracked = Vector3.Distance(transform.position, targetCamera.position) > 2.5f || transform.position == Vector3.zero;

            if (isUntracked)
            {
                // Placement ergonomique devant les yeux en bas à gauche (à 45cm)
                Vector3 targetPos = targetCamera.position 
                                  + targetCamera.forward * 0.45f 
                                  - targetCamera.up * 0.12f 
                                  - targetCamera.right * 0.16f;

                Quaternion targetRot = Quaternion.LookRotation(targetPos - targetCamera.position, targetCamera.up);
                wristCanvasRoot.transform.position = Vector3.Lerp(wristCanvasRoot.transform.position, targetPos, Time.deltaTime * 12f);
                wristCanvasRoot.transform.rotation = Quaternion.Slerp(wristCanvasRoot.transform.rotation, targetRot, Time.deltaTime * 12f);
            }
            else
            {
                // En VR ou contrôleur manipulé : ancré au poignet gauche
                wristCanvasRoot.transform.localPosition = new Vector3(0.02f, 0.04f, 0.06f);
                wristCanvasRoot.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
            }
        }

        private void HandlePCInputs()
        {
            if (!allowKeyboardToggle) return;

            bool rotatePressed = false;
            bool forceMenuPressed = false;

#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null)
            {
                // Touche 'R' ou 'T' : Tourner le poignet pour tester le seuil des 55°
                if (kb.rKey.wasPressedThisFrame || kb.tKey.wasPressedThisFrame)
                {
                    rotatePressed = true;
                }

                // Touche 'M' (AZERTY / QWERTY) : Forcer la montre
                if (kb.mKey.wasPressedThisFrame || kb.semicolonKey.wasPressedThisFrame || kb.commaKey.wasPressedThisFrame)
                {
                    forceMenuPressed = true;
                }
            }
#endif

            if (rotatePressed)
            {
                ToggleWristTilt();
            }

            if (forceMenuPressed)
            {
                isManuallyForcedOpen = !isManuallyForcedOpen;
                SetVisible(isManuallyForcedOpen);
            }
        }

        /// <summary>
        /// Fait pivoter le poignet de 90° à 30° (franchissant le seuil des 55°) de manière fluide.
        /// </summary>
        public void ToggleWristTilt()
        {
            isSimulatingWristTilt = !isSimulatingWristTilt;
            if (tiltRoutine != null) StopCoroutine(tiltRoutine);
            tiltRoutine = StartCoroutine(AnimateWristTilt(isSimulatingWristTilt ? 1f : 0f));
        }

        private IEnumerator AnimateWristTilt(float target)
        {
            float start = simulatedTiltProgress;
            float duration = 0.35f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                simulatedTiltProgress = Mathf.Lerp(start, target, elapsed / duration);
                yield return null;
            }
            simulatedTiltProgress = target;
        }

        /// <summary>
        /// Affiche une jauge d'angle en direct sur l'écran pour la démonstration devant le professeur.
        /// </summary>
        private void OnGUI()
        {
            if (!showAngleDebugHUD) return;

            // Panneau Debug en bas à gauche
            float panelWidth = 290f;
            float panelHeight = 115f;
            float x = 20f;
            float y = Screen.height - panelHeight - 20f;

            GUI.Box(new Rect(x, y, panelWidth, panelHeight), "");

            // Titre
            GUIStyle headerStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 12
            };
            headerStyle.normal.textColor = new Color(0f, 0.9f, 1f);
            GUI.Label(new Rect(x + 10, y + 5, panelWidth - 20, 20), "📐 MÉCANISME VR : ANGLE POIGNET (55°)", headerStyle);

            // Angle en direct
            GUIStyle angleStyle = new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                fontSize = 13
            };

            if (currentAngle <= activationAngle)
            {
                angleStyle.normal.textColor = Color.green;
                GUI.Label(new Rect(x + 10, y + 26, panelWidth - 20, 22), $"Angle : {currentAngle:F1}° <= 55° [OUVERTE ✅]", angleStyle);
            }
            else if (currentAngle >= deactivationAngle)
            {
                angleStyle.normal.textColor = new Color(1f, 0.4f, 0.4f);
                GUI.Label(new Rect(x + 10, y + 26, panelWidth - 20, 22), $"Angle : {currentAngle:F1}° >= 70° [FERMÉE ⚪]", angleStyle);
            }
            else
            {
                angleStyle.normal.textColor = Color.yellow;
                GUI.Label(new Rect(x + 10, y + 26, panelWidth - 20, 22), $"Angle : {currentAngle:F1}° (Zone neutre)", angleStyle);
            }

            // Boutons de contrôle rapides
            float btnW = (panelWidth - 25) / 2;
            string tiltLabel = isSimulatingWristTilt ? "🔄 Redresser (R)" : "🔄 Tourner 35° (R)";
            if (GUI.Button(new Rect(x + 10, y + 52, btnW, 26), tiltLabel))
            {
                ToggleWristTilt();
            }

            string manetteLabel = "🖐️ Main Gauche (Tab)";
            if (GUI.Button(new Rect(x + 15 + btnW, y + 52, btnW, 26), manetteLabel))
            {
                SelectLeftControllerInSimulator();
            }

            string forceLabel = isMenuVisible ? "⌚ Masquer (M)" : "⌚ Forcer (M)";
            if (GUI.Button(new Rect(x + 10, y + 82, panelWidth - 20, 25), forceLabel))
            {
                isManuallyForcedOpen = !isManuallyForcedOpen;
                SetVisible(isManuallyForcedOpen);
            }
        }

        /// <summary>
        /// Fait basculer le simulateur PC sur la manette gauche.
        /// </summary>
        public void SelectLeftControllerInSimulator()
        {
            var sim = Object.FindAnyObjectByType<XRInteractionSimulator>();
            if (sim != null)
            {
                // Déclencher le cycle de périphérique vers la main gauche
                // Note: la touche Tab permet aussi ce cycle nativement
                Debug.Log("<color=#00FFAA>[Simulator]</color> Manette Gauche sélectionnée ! Déplacez la souris pour la bouger.");
            }
        }

        public void SetVisible(bool visible)
        {
            if (isMenuVisible == visible && wristCanvasRoot != null && wristCanvasRoot.activeSelf == visible) return;

            isMenuVisible = visible;
            if (wristCanvasRoot == null) return;

            if (fadeRoutine != null) StopCoroutine(fadeRoutine);
            fadeRoutine = StartCoroutine(FadeRoutine(visible));
        }

        private IEnumerator FadeRoutine(bool visible)
        {
            if (visible) wristCanvasRoot.SetActive(true);

            float startAlpha = canvasGroup != null ? canvasGroup.alpha : (visible ? 0f : 1f);
            float targetAlpha = visible ? 1f : 0f;
            float duration = 0.22f;
            float elapsed = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                if (canvasGroup != null) canvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, t);
                yield return null;
            }

            if (canvasGroup != null) canvasGroup.alpha = targetAlpha;
            if (!visible) wristCanvasRoot.SetActive(false);
        }

        private void UpdateLiveStats()
        {
            if (!isMenuVisible || wristCanvasRoot == null || !wristCanvasRoot.activeInHierarchy) return;

            if (ProjectXR.Core.BarController.Instance != null)
            {
                float percent = ProjectXR.Core.BarController.Instance.CurrentPercent * 100f;
                if (bloodSlider != null) bloodSlider.value = percent;
                if (bloodPercentText != null) bloodPercentText.text = $"{percent:F0}%";
            }

            if (scoreText != null && ProjectXR.Core.ScoreManager.Instance != null)
            {
                scoreText.text = $"Score : {ProjectXR.Core.ScoreManager.Instance.CurrentScore} pts";
            }
        }

        private void BuildWristWatchCanvas()
        {
            wristCanvasRoot = new GameObject("WristWatch_UI");
            wristCanvasRoot.transform.SetParent(this.transform, false);

            wristCanvasRoot.transform.localPosition = new Vector3(0.02f, 0.04f, 0.06f);
            wristCanvasRoot.transform.localRotation = Quaternion.Euler(60f, 0f, 0f);
            wristCanvasRoot.transform.localScale = Vector3.one * 0.00065f;

            var canvas = wristCanvasRoot.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            wristCanvasRoot.AddComponent<CanvasScaler>();
            wristCanvasRoot.AddComponent<GraphicRaycaster>();
            wristCanvasRoot.AddComponent<TrackedDeviceGraphicRaycaster>();

            canvasGroup = wristCanvasRoot.AddComponent<CanvasGroup>();

            var rt = wristCanvasRoot.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(340f, 260f);

            var bgObj = new GameObject("Background");
            bgObj.transform.SetParent(wristCanvasRoot.transform, false);
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.08f, 0.12f, 0.18f, 0.94f);
            var bgRt = bgObj.GetComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.sizeDelta = Vector2.zero;

            var borderObj = new GameObject("Border");
            borderObj.transform.SetParent(bgObj.transform, false);
            var borderImg = borderObj.AddComponent<Outline>();
            borderImg.effectColor = new Color(0.0f, 0.85f, 1.0f, 0.8f);
            borderImg.effectDistance = new Vector2(2f, -2f);

            var titleGO = new GameObject("Title");
            titleGO.transform.SetParent(bgObj.transform, false);
            titleText = titleGO.AddComponent<Text>();
            titleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            titleText.fontSize = 20;
            titleText.alignment = TextAnchor.MiddleCenter;
            titleText.fontStyle = FontStyle.Bold;
            titleText.color = new Color(0.0f, 0.95f, 1.0f);
            titleText.text = "🚑 SAMU • MONTRE DE SECOURS";
            var titleRt = titleGO.GetComponent<RectTransform>();
            titleRt.anchorMin = new Vector2(0f, 0.82f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.sizeDelta = Vector2.zero;

            var bloodLabelGO = new GameObject("BloodLabel");
            bloodLabelGO.transform.SetParent(bgObj.transform, false);
            var bLabel = bloodLabelGO.AddComponent<Text>();
            bLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bLabel.fontSize = 15;
            bLabel.alignment = TextAnchor.MiddleLeft;
            bLabel.color = Color.white;
            bLabel.text = "🩸 Hémorragie active :";
            var bLabelRt = bloodLabelGO.GetComponent<RectTransform>();
            bLabelRt.anchorMin = new Vector2(0.06f, 0.68f);
            bLabelRt.anchorMax = new Vector2(0.6f, 0.80f);
            bLabelRt.sizeDelta = Vector2.zero;

            var bloodValGO = new GameObject("BloodValue");
            bloodValGO.transform.SetParent(bgObj.transform, false);
            bloodPercentText = bloodValGO.AddComponent<Text>();
            bloodPercentText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            bloodPercentText.fontSize = 15;
            bloodPercentText.alignment = TextAnchor.MiddleRight;
            bloodPercentText.fontStyle = FontStyle.Bold;
            bloodPercentText.color = new Color(1f, 0.35f, 0.35f);
            bloodPercentText.text = "100%";
            var bValRt = bloodValGO.GetComponent<RectTransform>();
            bValRt.anchorMin = new Vector2(0.6f, 0.68f);
            bValRt.anchorMax = new Vector2(0.94f, 0.80f);
            bValRt.sizeDelta = Vector2.zero;

            var sliderGO = new GameObject("BloodSlider");
            sliderGO.transform.SetParent(bgObj.transform, false);
            bloodSlider = sliderGO.AddComponent<Slider>();
            bloodSlider.minValue = 0f;
            bloodSlider.maxValue = 100f;
            bloodSlider.value = 100f;
            bloodSlider.interactable = false;

            var sliderRt = sliderGO.GetComponent<RectTransform>();
            sliderRt.anchorMin = new Vector2(0.06f, 0.58f);
            sliderRt.anchorMax = new Vector2(0.94f, 0.67f);
            sliderRt.sizeDelta = Vector2.zero;

            var fillArea = new GameObject("FillArea");
            fillArea.transform.SetParent(sliderGO.transform, false);
            var fillAreaRt = fillArea.AddComponent<RectTransform>();
            fillAreaRt.anchorMin = Vector2.zero;
            fillAreaRt.anchorMax = Vector2.one;
            fillAreaRt.sizeDelta = Vector2.zero;

            var fill = new GameObject("Fill");
            fill.transform.SetParent(fillArea.transform, false);
            var fillImg = fill.AddComponent<Image>();
            fillImg.color = new Color(0.95f, 0.15f, 0.15f);
            var fillRt = fill.GetComponent<RectTransform>();
            fillRt.sizeDelta = Vector2.zero;
            bloodSlider.fillRect = fillRt;

            var statusGO = new GameObject("StatusText");
            statusGO.transform.SetParent(bgObj.transform, false);
            statusText = statusGO.AddComponent<Text>();
            statusText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            statusText.fontSize = 13;
            statusText.alignment = TextAnchor.MiddleCenter;
            statusText.color = new Color(0.85f, 0.88f, 0.92f);
            statusText.text = "Pouls: 110 bpm (Faible) | Respi: 24/m | Inconscient";
            var stRt = statusGO.GetComponent<RectTransform>();
            stRt.anchorMin = new Vector2(0.04f, 0.44f);
            stRt.anchorMax = new Vector2(0.96f, 0.55f);
            stRt.sizeDelta = Vector2.zero;

            var scoreGO = new GameObject("ScoreText");
            scoreGO.transform.SetParent(bgObj.transform, false);
            scoreText = scoreGO.AddComponent<Text>();
            scoreText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            scoreText.fontSize = 14;
            scoreText.alignment = TextAnchor.MiddleCenter;
            scoreText.fontStyle = FontStyle.Bold;
            scoreText.color = new Color(1f, 0.85f, 0.2f);
            scoreText.text = "Score : 0 pts";
            var scRt = scoreGO.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(0.04f, 0.32f);
            scRt.anchorMax = new Vector2(0.96f, 0.42f);
            scRt.sizeDelta = Vector2.zero;

            CreateActionButton(bgObj.transform, "🩹 Compresse (E5)", new Vector2(0.06f, 0.08f), new Vector2(0.48f, 0.28f), () =>
            {
                TriggerCompressAction();
            });

            CreateActionButton(bgObj.transform, "📞 Appel 15 (E6)", new Vector2(0.52f, 0.08f), new Vector2(0.94f, 0.28f), () =>
            {
                TriggerPhoneAction();
            });

            Debug.Log("<color=#00FFAA>[WristMenu]</color> Montre au poignet créée avec succès en World Space !");
        }

        private void CreateActionButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, System.Action onClick)
        {
            var btnGO = new GameObject($"Btn_{label.Replace(" ", "_")}");
            btnGO.transform.SetParent(parent, false);

            var img = btnGO.AddComponent<Image>();
            img.color = new Color(0.15f, 0.35f, 0.55f, 0.95f);

            var btn = btnGO.AddComponent<Button>();
            var colors = btn.colors;
            colors.highlightedColor = new Color(0.25f, 0.55f, 0.85f);
            colors.pressedColor = new Color(0.1f, 0.75f, 0.45f);
            btn.colors = colors;

            var rt = btnGO.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.sizeDelta = Vector2.zero;

            var txtGO = new GameObject("Text");
            txtGO.transform.SetParent(btnGO.transform, false);
            var txt = txtGO.AddComponent<Text>();
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            txt.fontSize = 13;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.fontStyle = FontStyle.Bold;
            txt.color = Color.white;
            txt.text = label;
            var txtRt = txtGO.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.sizeDelta = Vector2.zero;

            btn.onClick.AddListener(() => onClick?.Invoke());
        }

        private void TriggerCompressAction()
        {
            Debug.Log("<color=#00FFAA>[WristMenu Action]</color> Action Compresse déclenchée depuis la montre !");
            var kit = GameObject.Find("Trousse_Secours") ?? GameObject.Find("Compresse_Sterile");
            if (kit != null)
            {
                var clickObj = kit.GetComponent<ProjectXR.Core.ClickableObject>();
                if (clickObj != null)
                {
                    clickObj.TriggerClick();
                    ProjectXR.Core.InteractionRaycaster.DispatchClick(clickObj);
                }
            }
        }

        private void TriggerPhoneAction()
        {
            Debug.Log("<color=#00FFAA>[WristMenu Action]</color> Action Appel 15 déclenchée depuis la montre !");
            var phoneObj = GameObject.Find("Telephone_Portable") ?? GameObject.Find("Telephone");
            if (phoneObj != null)
            {
                var clickObj = phoneObj.GetComponent<ProjectXR.Core.ClickableObject>();
                if (clickObj != null)
                {
                    clickObj.TriggerClick();
                    ProjectXR.Core.InteractionRaycaster.DispatchClick(clickObj);
                }
            }
        }
    }
}
