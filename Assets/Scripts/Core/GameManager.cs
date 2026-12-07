using UnityEngine;
using UnityEngine.SceneManagement;

namespace ProjectXR.Core
{
    public enum GameState
    {
        Briefing,
        Playing,
        Paused,
        Feedback,
        Victory,
        Defeat
    }

    /// <summary>
    /// Module commun attribué au Membre 1 (Cahier des charges FPS).
    /// Singleton persistant gérant l'état global du jeu, le joueur, et la scène en cours.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance() => Instance = null;

        [Header("Configuration Joueur")]
        [SerializeField] private string playerName = "Secouriste";

        [Header("État Global")]
        [SerializeField] private GameState currentState = GameState.Briefing;
        [SerializeField] private string currentScenarioId = "S1";

        public string PlayerName
        {
            get => playerName;
            set => playerName = value;
        }

        public GameState CurrentState => currentState;
        public string CurrentScenarioId => currentScenarioId;

        public event System.Action<GameState> OnGameStateChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public void SetGameState(GameState newState)
        {
            if (currentState == newState) return;
            currentState = newState;
            Debug.Log($"<color=#33AAFF>[GameManager]</color> État du jeu modifié : {newState}");
            OnGameStateChanged?.Invoke(newState);
        }

        public void LoadScenario(string sceneName)
        {
            Debug.Log($"<color=#33AAFF>[GameManager]</color> Chargement de la scène : {sceneName}");
            SceneManager.LoadScene(sceneName);
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void RestartCurrentScene()
        {
            string activeScene = SceneManager.GetActiveScene().name;
            Debug.Log($"<color=#33AAFF>[GameManager]</color> Recommencement de la scène : {activeScene}");
            currentState = GameState.Briefing;
            SceneManager.LoadScene(activeScene);
        }
    }
}
