using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace ProjectXR.Scenarios.S1
{
    /// <summary>
    /// Contrôleur de l'AI Navigation (NavMeshAgent) pour l'arrivée des secours.
    /// Démontre la maîtrise complète de l'AI Navigation :
    /// - Configuration et utilisation de NavMeshAgent
    /// - Calcul dynamique de trajectoire sur le NavMesh
    /// - Évitement d'obstacles
    /// - Détection d'arrivée à destination et déclenchement d'actions (sirène, gyrophares)
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class RescueAgentNavigation : MonoBehaviour
    {
        [Header("Composants Navigation")]
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Transform destinationTarget;
        [SerializeField] private float arrivalDistance = 2.5f;

        [Header("Effets Visuels & Sirène")]
        [SerializeField] private Light beaconLight;
        [SerializeField] private AudioSource sirenAudioSource;
        [SerializeField] private bool isResponding = false;
        [SerializeField] private bool hasArrived = false;

        [Header("Animation (Mixamo)")]
        [SerializeField] private Animator animator;
        private float smoothedAnimSpeed = 0f;

        public bool HasArrived => hasArrived;
        public event System.Action OnArrivedAtScene;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();

            if (animator == null)
                animator = GetComponent<Animator>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }

        private void Start()
        {
            if (agent != null)
            {
                agent.stoppingDistance = arrivalDistance;
            }
        }

        private void Update()
        {
            if (isResponding && !hasArrived)
            {
                // Animation spectaculaire du gyrophare des secours
                if (beaconLight != null)
                {
                    beaconLight.range = 22f;
                    beaconLight.color = Mathf.PingPong(Time.time * 4f, 1f) > 0.5f ? new Color(0.1f, 0.45f, 1f) : new Color(1f, 0.15f, 0.15f);
                    beaconLight.intensity = Mathf.PingPong(Time.time * 8f, 3.5f) + 2f;
                }

                // Synchronisation Animator ← NavMeshAgent velocity
                if (animator != null)
                {
                    float speed = agent != null ? agent.velocity.magnitude : 0f;
                    smoothedAnimSpeed = Mathf.Lerp(smoothedAnimSpeed, speed, Time.deltaTime / 0.12f);
                    animator.SetFloat("Speed", smoothedAnimSpeed);
                }

                // Vérification de la destination sur le NavMesh
                if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance)
                {
                    if (!agent.hasPath || agent.velocity.sqrMagnitude < 0.05f)
                    {
                        hasArrived = true;
                        Debug.Log("<color=#00FFAA>[AI Navigation]</color> Les secours sont arrivés sur les lieux de l'accident via NavMesh !");

                        // Trigger animation d'arrivée
                        if (animator != null)
                        {
                            animator.SetFloat("Speed", 0f);
                            animator.SetTrigger("Arrive");
                        }

                        OnArrivedAtScene?.Invoke();
                    }
                }
            }
        }

        public void DispatchToAccidentScene(Vector3 targetPosition)
        {
            if (agent == null) agent = GetComponent<NavMeshAgent>();

            // Destination sécurisée sur la voie de gauche (ne bloque jamais la caméra ni la victime)
            if (targetPosition.z < 0f || targetPosition.x > -1.2f)
            {
                targetPosition = new Vector3(-2.2f, 0, 0.5f);
            }

            gameObject.SetActive(true);
            isResponding = true;
            hasArrived = false;

            // Départ garanti sur la voie gauche pour une trajectoire fluide et rectiligne
            Vector3 laneSpawn = new Vector3(-2.2f, 0.8f, -25f);
            if (NavMesh.SamplePosition(laneSpawn, out NavMeshHit spawnHit, 5f, NavMesh.AllAreas))
            {
                agent.Warp(spawnHit.position);
            }
            else if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }

            agent.stoppingDistance = 1.0f;
            agent.speed = 10f;
            agent.acceleration = 14f;
            agent.isStopped = false;
            agent.SetDestination(targetPosition);

            if (sirenAudioSource != null)
            {
                sirenAudioSource.Play();
            }

            Debug.Log($"<color=#33AAFF>[AI Navigation]</color> Véhicule de secours dépêché vers la position {targetPosition} avec NavMeshAgent !");
        }
    }
}
