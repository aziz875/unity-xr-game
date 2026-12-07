using UnityEngine;

namespace ProjectXR.Core
{
    /// <summary>
    /// Module commun attribué au Membre 1 (Cahier des charges FPS).
    /// Sauvegarde et lecture de la progression du joueur via PlayerPrefs.
    /// </summary>
    public static class ProgressSaver
    {
        private const string SCENARIO_COMPLETED_PREFIX = "Scenario_Completed_";
        private const string SCENARIO_SCORE_PREFIX = "Scenario_Score_";

        public static void SaveScenarioProgress(string scenarioId, int score, bool completed)
        {
            PlayerPrefs.SetInt(SCENARIO_COMPLETED_PREFIX + scenarioId, completed ? 1 : 0);
            PlayerPrefs.SetInt(SCENARIO_SCORE_PREFIX + scenarioId, score);
            PlayerPrefs.Save();
            Debug.Log($"<color=#33FFAA>[ProgressSaver]</color> Progression sauvegardée pour {scenarioId} : Score = {score}, Validé = {completed}");
        }

        public static bool IsScenarioCompleted(string scenarioId)
        {
            return PlayerPrefs.GetInt(SCENARIO_COMPLETED_PREFIX + scenarioId, 0) == 1;
        }

        public static int GetScenarioScore(string scenarioId)
        {
            return PlayerPrefs.GetInt(SCENARIO_SCORE_PREFIX + scenarioId, 0);
        }

        public static bool IsScenarioUnlocked(string scenarioId)
        {
            // S1 est toujours débloqué par défaut
            if (scenarioId == "S1" || scenarioId == "01_Hemorragie") return true;
            if (scenarioId == "S2" || scenarioId == "02_Brulure") return IsScenarioCompleted("S1");
            if (scenarioId == "S3" || scenarioId == "03_PerteConscience") return IsScenarioCompleted("S2");
            if (scenarioId == "S4" || scenarioId == "04_ArretCardiaque") return IsScenarioCompleted("S3");
            return false;
        }

        public static void ClearAllProgress()
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
            Debug.Log("<color=#FFAA33>[ProgressSaver]</color> Toute la progression a été réinitialisée.");
        }
    }
}
