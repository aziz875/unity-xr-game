using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace ProjectXR.EditorTools
{
    /// <summary>
    /// Fenêtre d'éditeur Unity moderne développée avec UI Toolkit (UXML + USS + C#).
    /// Démontre la maîtrise d'UI Toolkit pour l'éditeur (Editor Tools / Inspector Custom).
    /// Accessible via le menu : ProjectXR > Scénario Manager (UI Toolkit)
    /// </summary>
    public class ScenarioManagerWindow : EditorWindow
    {
        [MenuItem("ProjectXR/Scénario Manager (UI Toolkit)")]
        public static void ShowWindow()
        {
            ScenarioManagerWindow wnd = GetWindow<ScenarioManagerWindow>();
            wnd.titleContent = new GUIContent("Scénario Manager (UI Toolkit)");
            wnd.minSize = new Vector2(580, 480);
        }

        public void CreateGUI()
        {
            // Chaque EditorWindow en UI Toolkit implémente CreateGUI() (remplace l'ancien OnGUI())
            VisualElement root = rootVisualElement;

            // 1. Charger l'arborescence UXML (équivalent HTML)
            VisualTreeAsset visualTree = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Editor/ScenarioManagerWindow.uxml");
            if (visualTree != null)
            {
                visualTree.CloneTree(root);
            }
            else
            {
                Label errorLabel = new Label("Impossible de trouver Assets/Editor/ScenarioManagerWindow.uxml");
                root.Add(errorLabel);
                return;
            }

            // 2. Charger la feuille de style USS (équivalent CSS)
            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/Editor/ScenarioManagerWindow.uss");
            if (styleSheet != null)
            {
                root.styleSheets.Add(styleSheet);
            }

            // 3. Liaison C# des événements (équivalent DOM / EventListeners en Web)
            Button btnOpenScene = root.Q<Button>("btn-open-scene");
            if (btnOpenScene != null)
            {
                btnOpenScene.clicked += () =>
                {
                    if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        EditorSceneManager.OpenScene("Assets/Scenes/01_Hemorragie.unity");
                        Debug.Log("<color=#38BDF8>[ScenarioManager]</color> Scène 01_Hemorragie ouverte avec succès !");
                    }
                };
            }

            Button btnSelectUI = root.Q<Button>("btn-select-ui");
            if (btnSelectUI != null)
            {
                btnSelectUI.clicked += () =>
                {
                    var uxmlAsset = AssetDatabase.LoadAssetAtPath<Object>("Assets/UI/HUD_Scenario1.uxml");
                    if (uxmlAsset != null)
                    {
                        Selection.activeObject = uxmlAsset;
                        EditorGUIUtility.PingObject(uxmlAsset);
                        Debug.Log("<color=#38BDF8>[ScenarioManager]</color> HUD_Scenario1.uxml sélectionné dans le projet !");
                    }
                };
            }

            Button btnBakeNavMesh = root.Q<Button>("btn-bake-navmesh");
            if (btnBakeNavMesh != null)
            {
                btnBakeNavMesh.clicked += () =>
                {
                    var navSurface = Object.FindAnyObjectByType<Unity.AI.Navigation.NavMeshSurface>();
                    if (navSurface != null)
                    {
                        navSurface.BuildNavMesh();
                        Debug.Log("<color=#4ADE80>[ScenarioManager]</color> NavMesh recalculé et bake effectué avec succès !");
                    }
                    else
                    {
                        Debug.LogWarning("[ScenarioManager] Aucun composant NavMeshSurface trouvé dans la scène active.");
                    }
                };
            }
        }
    }
}
