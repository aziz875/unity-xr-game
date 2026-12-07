using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace ProjectXR.VR
{
    /// <summary>
    /// Catégories d'objets manipulables dans le scénario secourisme (cf. Chapitre 6 - Slide 14).
    /// </summary>
    public enum MedicalPieceType
    {
        None = 0,
        Gloves = 1,
        Compress = 2,
        WaterBottle = 3,
        SafetyTriangle = 4
    }

    /// <summary>
    /// Composant attaché aux objets saisissables (XR Grab Interactable).
    /// Journalise la saisie et le relâchement (cf. GrabLogger - Slides 9-10).
    /// </summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public class VRGrabbablePiece : MonoBehaviour
    {
        [Header("Compatibilité Socket")]
        public MedicalPieceType pieceType = MedicalPieceType.None;

        private XRGrabInteractable grab;

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            if (grab != null)
            {
                grab.selectEntered.AddListener(OnGrab);
                grab.selectExited.AddListener(OnRelease);
            }
        }

        private void OnGrab(SelectEnterEventArgs args)
        {
            Debug.Log($"<color=#38BDF8>[VR Grab]</color> Objet saisi : {gameObject.name} ({pieceType})");
        }

        private void OnRelease(SelectExitEventArgs args)
        {
            Debug.Log($"<color=#94A3B8>[VR Grab]</color> Objet relâché : {gameObject.name}");
        }

        private void OnDestroy()
        {
            if (grab == null) return;
            grab.selectEntered.RemoveListener(OnGrab);
            grab.selectExited.RemoveListener(OnRelease);
        }
    }

    /// <summary>
    /// Filtre et validateur d'ancrage pour XRSocketInteractor (cf. Chapitre 6 - Slides 13-15).
    /// Accepte uniquement la catégorie attendue et refuse les autres pièces sans bloquer leur manipulation.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    public class VRSocketValidator : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [Header("Règle de compatibilité")]
        public MedicalPieceType expectedPieceType = MedicalPieceType.Compress;
        public string socketLabel = "Emplacement";

        private XRSocketInteractor socket;

        public bool canProcess => isActiveAndEnabled;

        private void Awake()
        {
            socket = GetComponent<XRSocketInteractor>();
            if (socket != null)
            {
                socket.selectFilters.Add(this);
                socket.hoverFilters.Add(this);
                socket.selectEntered.AddListener(OnPieceInserted);
                socket.selectExited.AddListener(OnPieceRemoved);
            }
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
        {
            return IsCompatible(interactable);
        }

        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
        {
            return IsCompatible(interactable);
        }

        private bool IsCompatible(IXRInteractable interactable)
        {
            if (interactable == null || interactable.transform == null) return false;
            var piece = interactable.transform.GetComponent<VRGrabbablePiece>();
            if (piece == null) return false;

            bool match = piece.pieceType == expectedPieceType;
            if (!match)
            {
                Debug.Log($"<color=#F87171>[VR Socket]</color> '{socketLabel}' refuse '{interactable.transform.name}' (attendu : {expectedPieceType}).");
            }
            return match;
        }

        private void OnPieceInserted(SelectEnterEventArgs args)
        {
            Debug.Log($"<color=#4ADE80>[VR Socket]</color> '{args.interactableObject.transform.name}' ancré avec succès dans '{socketLabel}' !");
        }

        private void OnPieceRemoved(SelectExitEventArgs args)
        {
            Debug.Log($"<color=#FBBF24>[VR Socket]</color> '{args.interactableObject.transform.name}' retiré de '{socketLabel}'.");
        }

        private void OnDestroy()
        {
            if (socket == null) return;
            socket.selectFilters.Remove(this);
            socket.hoverFilters.Remove(this);
            socket.selectEntered.RemoveListener(OnPieceInserted);
            socket.selectExited.RemoveListener(OnPieceRemoved);
        }
    }
}
