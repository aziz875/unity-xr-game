using UnityEngine;

namespace ProjectXR.Core
{
    /// <summary>
    /// Gère les points du joueur, les pénalités et le seuil de validation (70% du maximum).
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        public static ScoreManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance() => Instance = null;

        [Header("Paramètres du Score")]
        [SerializeField] private int currentScore = 0;
        [SerializeField] private int maxPossibleScore = 60;
        [SerializeField] private float validationThresholdRatio = 0.70f; // 70% requis

        public int CurrentScore => currentScore;
        public int MaxPossibleScore => maxPossibleScore;
        public float ValidationThresholdRatio => validationThresholdRatio;

        public event System.Action<int> OnScoreChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void ResetScore()
        {
            currentScore = 0;
            OnScoreChanged?.Invoke(0);
        }

        public void AddPoints(int points)
        {
            currentScore += points;
            if (currentScore < 0) currentScore = 0;
            Debug.Log($"<color=#33FF55>[ScoreManager]</color> +{points} pts. Score actuel : {currentScore}");
            OnScoreChanged?.Invoke(currentScore);
        }

        public void DeductPoints(int points)
        {
            currentScore -= points;
            if (currentScore < 0) currentScore = 0;
            Debug.Log($"<color=#FF4433>[ScoreManager]</color> -{points} pts (pénalité). Score actuel : {currentScore}");
            OnScoreChanged?.Invoke(currentScore);
        }

        public bool IsScoreValidated()
        {
            float ratio = (float)currentScore / Mathf.Max(1, maxPossibleScore);
            return ratio >= validationThresholdRatio;
        }

        public float GetScorePercentage()
        {
            return Mathf.Clamp01((float)currentScore / Mathf.Max(1, maxPossibleScore)) * 100f;
        }

        public void SetMaxScore(int maxScore)
        {
            maxPossibleScore = maxScore;
        }
    }
}
