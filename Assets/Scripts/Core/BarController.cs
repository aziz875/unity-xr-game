using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectXR.Core
{
    /// <summary>
    /// Gère la barre de la victime (barre de sang pour S1).
    /// Décroissance temporelle, accélération sur erreur, pause sur feedback, et stabilisation sur compression.
    /// </summary>
    public class BarController : MonoBehaviour
    {
        public static BarController Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance() => Instance = null;

        [Header("Configuration de la barre")]
        [SerializeField] private Slider bloodSlider;
        [SerializeField] private float currentValue = 100f;
        [SerializeField] private float maxValue = 100f;
        [SerializeField] private float baseDrainRate = 0.55f; // Diminution douce : ~3 minutes (180 secondes) au total
        [SerializeField] private float currentMultiplier = 1f;
        [SerializeField] private bool isPaused = true; // En pause tant que le briefing n'est pas passé
        [SerializeField] private bool isStabilized = false; // Stabilisée après compression de la plaie

        public float CurrentValue => currentValue;
        public float MaxValue => maxValue;
        public bool IsStabilized => isStabilized;
        public bool IsDepleted => currentValue <= 0f;
        public float CurrentPercent => maxValue > 0f ? (currentValue / maxValue) : 0f;

        public event System.Action<float> OnBarValueChanged;
        public event System.Action OnBarDepleted;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Ajustement automatique pour garantir environ 3 minutes de temps de jeu confortable
            if (baseDrainRate > 0.7f)
            {
                baseDrainRate = 0.55f;
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Start()
        {
            currentValue = maxValue;
            UpdateSliderUI();
        }

        private void Update()
        {
            if (isPaused || isStabilized || currentValue <= 0f) return;

            float drain = baseDrainRate * currentMultiplier * Time.deltaTime;
            currentValue -= drain;

            if (currentValue <= 0f)
            {
                currentValue = 0f;
                UpdateSliderUI();
                OnBarValueChanged?.Invoke(currentValue);
                OnBarDepleted?.Invoke();
                Debug.LogWarning("<color=#FF0000>[BarController]</color> La barre de sang est épuisée ! État critique.");
            }
            else
            {
                UpdateSliderUI();
                OnBarValueChanged?.Invoke(currentValue);
            }
        }

        public void StartBar()
        {
            isPaused = false;
        }

        public void SetPaused(bool pause)
        {
            isPaused = pause;
        }

        public void Stabilize()
        {
            isStabilized = true;
            Debug.Log("<color=#00FFAA>[BarController]</color> Hémorragie stabilisée par compression ! La barre ne diminue plus.");
        }

        public void ApplyErrorSpeedMultiplier(float multiplier, float durationSeconds)
        {
            StopCoroutine(nameof(ErrorMultiplierRoutine));
            StartCoroutine(ErrorMultiplierRoutine(multiplier, durationSeconds));
        }

        private IEnumerator ErrorMultiplierRoutine(float multiplier, float duration)
        {
            currentMultiplier = multiplier;
            Debug.Log($"<color=#FF5533>[BarController]</color> Vitesse de perte de sang x{multiplier} pendant {duration} secondes !");
            yield return new WaitForSeconds(duration);
            currentMultiplier = 1f;
            Debug.Log("<color=#FFAA33>[BarController]</color> Vitesse de perte de sang revenue à la normale.");
        }

        public void SetDrainRate(float rate)
        {
            baseDrainRate = rate;
        }

        public void SetSlider(Slider slider)
        {
            bloodSlider = slider;
            UpdateSliderUI();
        }

        private void UpdateSliderUI()
        {
            if (ProjectXR.UI.ScenarioUIController.Instance != null)
            {
                ProjectXR.UI.ScenarioUIController.Instance.UpdateBloodUI(currentValue, maxValue);
            }
            else
            {
                if (bloodSlider != null)
                {
                    bloodSlider.maxValue = maxValue;
                    bloodSlider.value = currentValue;
                }
                if (ProjectXR.UI.ScenarioUI_UIToolkit.Instance != null)
                {
                    ProjectXR.UI.ScenarioUI_UIToolkit.Instance.UpdateBloodUI(currentValue, maxValue);
                }
            }
        }
    }
}
