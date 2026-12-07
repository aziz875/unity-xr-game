using UnityEngine;

namespace ProjectXR.Scenarios.S1
{
    /// <summary>
    /// Démontre la physique et les collisions attendues par le professeur :
    /// - Utilisation de Rigidbody (gravité, forces, vélocité, rebond)
    /// - Détection de collisions (OnCollisionEnter) avec feedback
    /// - Détection de déclencheurs (OnTriggerEnter) pour la zone de sécurisation
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [RequireComponent(typeof(Collider))]
    public class PhysicsProp : MonoBehaviour
    {
        [Header("Propriétés Physiques")]
        [SerializeField] private bool applyImpactOnStart = false;
        [SerializeField] private Vector3 initialImpulse = Vector3.zero;
        [SerializeField] private string propType = "Debris";

        [Header("Zone de Sécurité")]
        [SerializeField] private bool isSafetyEquipment = false;

        private Rigidbody rb;
        private bool hasCollidedWithGround = false;

        public event System.Action<string> OnSafetyZoneSecured;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
        }

        private void Start()
        {
            if (applyImpactOnStart && rb != null)
            {
                rb.AddForce(initialImpulse, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
            }
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!hasCollidedWithGround && collision.gameObject.CompareTag("Untagged"))
            {
                hasCollidedWithGround = true;
                Debug.Log($"<color=#FFAA00>[Physique & Collision]</color> {name} ({propType}) est entré en collision avec {collision.gameObject.name} à une vitesse relative de {collision.relativeVelocity.magnitude:F1} m/s.");
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (isSafetyEquipment && other.CompareTag("SafetyZone"))
            {
                Debug.Log($"<color=#00FFAA>[Physique / Trigger]</color> {name} a été placé dans la zone de sécurité {other.gameObject.name} ! Zone sécurisée.");
                OnSafetyZoneSecured?.Invoke(propType);
            }
        }

        public void ThrowEquipment(Vector3 targetPosition)
        {
            if (rb == null) return;
            rb.isKinematic = false;
            Vector3 direction = (targetPosition - transform.position).normalized + Vector3.up * 0.4f;
            rb.AddForce(direction * 4f, ForceMode.Impulse);
        }
    }
}
