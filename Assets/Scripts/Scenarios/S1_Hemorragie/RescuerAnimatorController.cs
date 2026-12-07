using UnityEngine;
using UnityEngine.AI;

namespace ProjectXR.Scenarios.S1
{
    /// <summary>
    /// Contrôle les animations du secouriste / ambulancier en fonction de sa vélocité NavMeshAgent.
    /// Synchronise automatiquement l'Animator avec le mouvement de navigation.
    /// 
    /// EXIGENCE SÉANCE : Personnages importés et animés + AI Navigation.
    /// 
    /// CONFIGURATION DANS UNITY :
    /// 1. Importer un personnage humanoïde Mixamo (ex: "Paramedic", "Ambulance Worker")
    ///    avec animations : Idle, Walk, Run (ou Walking)
    /// 2. Créer un Animator Controller "RescuerAnimator" avec :
    ///    - Paramètre Float  "Speed"   → blend tree Idle (0) → Walk (1) → Run (2)
    ///    - Paramètre Trigger "Arrive" → animation d'arrivée / accroupissement
    /// 3. Attacher ce script sur le même GameObject que RescueAgentNavigation
    /// 4. Glisser l'Animator dans le champ animator
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class RescuerAnimatorController : MonoBehaviour
    {
        [Header("Animator")]
        [SerializeField] private Animator animator;

        [Header("Paramètres Animator")]
        [SerializeField] private string speedParamName  = "Speed";
        [SerializeField] private string arriveTrigger   = "Arrive";

        [Header("Seuils de vitesse")]
        [Tooltip("Vitesse minimale pour passer de Idle à Walk")]
        [SerializeField] private float walkThreshold = 0.1f;
        [Tooltip("Vitesse à partir de laquelle on est en Run")]
        [SerializeField] private float runThreshold  = 4.0f;

        [Header("Lissage de la valeur Speed")]
        [SerializeField] private float smoothTime = 0.12f;

        private NavMeshAgent agent;
        private float smoothedSpeed = 0f;
        private bool hasArrived     = false;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();

            if (animator == null)
                animator = GetComponent<Animator>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        private void Update()
        {
            if (animator == null || agent == null) return;

            // Vitesse courante du NavMeshAgent → paramètre "Speed" lissé
            float agentSpeed = agent.velocity.magnitude;
            smoothedSpeed = Mathf.Lerp(smoothedSpeed, agentSpeed, Time.deltaTime / smoothTime);
            animator.SetFloat(speedParamName, smoothedSpeed);

            // Détection de l'arrivée (délègue à RescueAgentNavigation si disponible)
            var nav = GetComponent<RescueAgentNavigation>();
            if (!hasArrived && nav != null && nav.HasArrived)
            {
                hasArrived = true;
                TriggerArrival();
            }
        }

        /// <summary>
        /// Déclenche l'animation d'arrivée sur la scène d'accident.
        /// Peut aussi être appelé directement par RescueAgentNavigation.OnArrivedAtScene.
        /// </summary>
        public void TriggerArrival()
        {
            if (animator == null) return;

            animator.SetFloat(speedParamName, 0f);
            smoothedSpeed = 0f;

            if (!string.IsNullOrEmpty(arriveTrigger))
            {
                animator.SetTrigger(arriveTrigger);
                Debug.Log($"<color=#00FFAA>[RescuerAnimator]</color> Trigger : {arriveTrigger} — Secouriste arrivé !");
            }
        }
    }
}

