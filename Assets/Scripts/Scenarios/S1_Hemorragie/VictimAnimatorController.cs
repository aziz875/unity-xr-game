using UnityEngine;

namespace ProjectXR.Scenarios.S1
{
    /// <summary>
    /// Contrôle les animations de la victime (personnage importé Mixamo ou équivalent).
    /// Supporte Mecanim (Animator Controller) avec états Idle/Lying, réaction à la douleur.
    /// 
    /// EXIGENCE SÉANCE : Personnages importés et animés.
    /// 
    /// CONFIGURATION DANS UNITY :
    /// 1. Importer un personnage humanoïde depuis Mixamo (fbx + animations)
    /// 2. Créer un Animator Controller avec les états :
    ///    - "Idle_LyingDown"  (par défaut, en boucle)
    ///    - "PainReaction"    (trigger : "Pain")
    ///    - "Stabilized"      (trigger : "Stabilized")
    /// 3. Attacher ce script sur le GameObject Victime
    /// 4. Glisser l'Animator dans le champ animator
    /// </summary>
    public class VictimAnimatorController : MonoBehaviour
    {
        [Header("Composant Animator (Mixamo / Humanoid)")]
        [SerializeField] private Animator animator;

        [Header("Noms des paramètres Animator")]
        [SerializeField] private string layingDownStateName = "Idle_LyingDown";
        [SerializeField] private string painTriggerName    = "Pain";
        [SerializeField] private string stabilizedTriggerName = "Stabilized";

        [Header("Debug")]
        [SerializeField] private bool logAnimations = true;

        private bool isStabilized = false;

        private void Awake()
        {
            if (animator == null)
                animator = GetComponent<Animator>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        private void Start()
        {
            // La victime est allongée au sol dès le début
            PlayLyingIdle();
        }

        /// <summary>
        /// Joue l'animation de repos allongé (état par défaut, victime au sol).
        /// </summary>
        public void PlayLyingIdle()
        {
            if (animator == null) return;

            if (!string.IsNullOrEmpty(layingDownStateName))
            {
                animator.Play(layingDownStateName, 0, 0f);
                if (logAnimations)
                    Debug.Log($"<color=#00FFAA>[VictimAnimator]</color> Animation démarrée : {layingDownStateName}");
            }
        }

        /// <summary>
        /// Déclenche la réaction à la douleur (clic sur la victime, mauvaise manipulation).
        /// </summary>
        public void PlayPainReaction()
        {
            if (animator == null || isStabilized) return;

            if (!string.IsNullOrEmpty(painTriggerName))
            {
                animator.SetTrigger(painTriggerName);
                if (logAnimations)
                    Debug.Log($"<color=#FF5533>[VictimAnimator]</color> Trigger : {painTriggerName}");
            }
        }

        /// <summary>
        /// Déclenche l'animation de stabilisation (hémorragie maîtrisée — étape E5 validée).
        /// </summary>
        public void PlayStabilized()
        {
            if (animator == null) return;
            isStabilized = true;

            if (!string.IsNullOrEmpty(stabilizedTriggerName))
            {
                animator.SetTrigger(stabilizedTriggerName);
                if (logAnimations)
                    Debug.Log($"<color=#00FFAA>[VictimAnimator]</color> Trigger : {stabilizedTriggerName} — Hémorragie stabilisée !");
            }
        }
    }
}

