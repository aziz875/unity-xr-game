using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using ProjectXR.VR;

namespace ProjectXR.Core
{
    public enum ObjectCategory
    {
        Danger,
        FauxDanger,
        Victime,
        Materiel,
        Decor
    }

    /// <summary>
    /// Composant attaché aux GameObjects cliquables de la scène (Dangers, Faux Dangers, Victime, Matériel).
    /// Gère le feedback visuel (survol) et notifie les clics.
    /// Démontre la manipulation dynamique de GameObjects et de leurs composants Renderer/Material.
    /// </summary>
    public class ClickableObject : MonoBehaviour
    {
        [Header("Classification")]
        [SerializeField] private string objectIdentifier = "Objet";
        [SerializeField] private ObjectCategory category = ObjectCategory.Decor;

        [Header("Feedback Visuel de Survol")]
        [SerializeField] private Color highlightColor = new Color(1f, 0.92f, 0.016f, 1f); // Jaune vif
        [SerializeField] private bool isInteractive = true;

        internal Renderer[] targetRenderers;
        internal Color[] originalColors;
        private bool isHighlighted = false;
        private bool victimZoneConfigured = false;
        private XRBaseInteractable xrInteractable;

        public string ObjectIdentifier => objectIdentifier;
        public ObjectCategory Category => category;
        public bool IsInteractive
        {
            get => isInteractive;
            set => isInteractive = value;
        }

        public event System.Action<ClickableObject> OnClicked;

        private void Awake()
        {
            // Récupérer tous les Renderers de cet objet et de ses enfants
            targetRenderers = GetComponentsInChildren<Renderer>();
            if (targetRenderers != null && targetRenderers.Length > 0)
            {
                originalColors = new Color[targetRenderers.Length];
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i].sharedMaterial != null)
                    {
                        targetRenderers[i].material = new Material(targetRenderers[i].sharedMaterial);
                        originalColors[i] = GetMaterialColor(targetRenderers[i].material);
                    }
                    else
                    {
                        originalColors[i] = Color.white;
                    }
                }
            }

            // S'assurer qu'au moins un Collider généreux est présent pour capter les clics
            Collider col = GetComponent<Collider>();
            if (col == null && GetComponentInChildren<Collider>() == null)
            {
                BoxCollider box = gameObject.AddComponent<BoxCollider>();
                box.size = new Vector3(1.5f, 1.5f, 1.5f);
            }
            else if (col is BoxCollider bc && bc.size.magnitude < 0.2f)
            {
                bc.size = new Vector3(1.2f, 1.2f, 1.2f);
            }
            else if (col is SphereCollider sc && sc.radius < 0.2f)
            {
                sc.radius = 0.8f;
            }

            ConfigureMedicalSupplyGrab();

            xrInteractable = GetComponent<XRBaseInteractable>();
            if (xrInteractable == null)
                xrInteractable = gameObject.AddComponent<XRSimpleInteractable>();

            xrInteractable.selectEntered.AddListener(HandleXRSelectEntered);
        }

        private void ConfigureMedicalSupplyGrab()
        {
            MedicalPieceType pieceType;
            if (name.Contains("Gants") || objectIdentifier == "Gants")
                pieceType = MedicalPieceType.Gloves;
            else if (name.Contains("Trousse") || name.Contains("Compress") || objectIdentifier == "Compresses")
                pieceType = MedicalPieceType.Compress;
            else
                return;

            var collider = GetComponent<Collider>();
            if (collider == null)
                collider = gameObject.AddComponent<BoxCollider>();
            collider.enabled = true;
            collider.isTrigger = false;

            var body = GetComponent<Rigidbody>();
            if (body == null)
                body = gameObject.AddComponent<Rigidbody>();
            body.mass = 0.25f;
            body.useGravity = false;
            body.isKinematic = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var grab = GetComponent<XRGrabInteractable>();
            if (grab == null)
                grab = gameObject.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;

            var medicalPiece = GetComponent<VRGrabbablePiece>();
            if (medicalPiece == null)
                medicalPiece = gameObject.AddComponent<VRGrabbablePiece>();
            medicalPiece.pieceType = pieceType;
        }

        private void HandleXRSelectEntered(SelectEnterEventArgs args)
        {
            if (!isInteractive) return;
            TriggerClick();
            InteractionRaycaster.DispatchClick(this);
        }

        private void Update()
        {
            if (!victimZoneConfigured && (category == ObjectCategory.Victime || name.Contains("Victim") || CompareTag("Victime")))
            {
                victimZoneConfigured = true;
                SetupVictimClickZone();
            }
        }

        public void SetupVictimClickZone()
        {
            if (name == "Victim_ClickZone") return;

            var renderers = GetComponentsInChildren<Renderer>();
            Bounds totalBounds = new Bounds();
            bool hasBounds = false;
            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!hasBounds) { totalBounds = r.bounds; hasBounds = true; }
                else { totalBounds.Encapsulate(r.bounds); }
            }

            Vector3 targetCenter;
            if (hasBounds && totalBounds.size.magnitude > 0.2f)
            {
                targetCenter = totalBounds.center;
                if (targetCenter.y < 0.35f) targetCenter.y = 0.35f;
            }
            else
            {
                targetCenter = new Vector3(transform.position.x, 0.35f, transform.position.z);
            }

            Transform clickZoneT = transform.Find("Victim_ClickZone");
            GameObject zoneGO = clickZoneT != null ? clickZoneT.gameObject : new GameObject("Victim_ClickZone");
            zoneGO.transform.SetParent(transform, false);
            zoneGO.transform.position = targetCenter;
            zoneGO.transform.rotation = Quaternion.identity;
            zoneGO.transform.localScale = Vector3.one;

            var box = zoneGO.GetComponent<BoxCollider>();
            if (box == null) box = zoneGO.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.size = new Vector3(2.6f, 0.9f, 2.6f);
            box.center = Vector3.zero;

            var childClick = zoneGO.GetComponent<ClickableObject>();
            if (childClick == null) childClick = zoneGO.AddComponent<ClickableObject>();
            childClick.SetIdentifierAndCategory("Victime", ObjectCategory.Victime);
            childClick.IsInteractive = true;
            childClick.targetRenderers = this.targetRenderers;
            childClick.originalColors = this.originalColors;
            childClick.OnClicked -= OnChildZoneClicked;
            childClick.OnClicked += OnChildZoneClicked;

            var rootCol = GetComponent<Collider>();
            if (rootCol is CapsuleCollider cap && transform.position.y < -0.3f)
            {
                Destroy(cap);
            }

            if (ProjectXR.Scenarios.S1.Scenario1Controller.Instance != null)
            {
                ProjectXR.Scenarios.S1.Scenario1Controller.Instance.VictimClickable = this;
                ProjectXR.Scenarios.S1.Scenario1Controller.Instance.VictimTransform = this.transform;
            }

            Debug.Log($"<color=#00FFAA>[ClickableObject]</color> Zone de clic Victime active et opérationnelle : position={targetCenter}");
        }

        private void OnChildZoneClicked(ClickableObject obj)
        {
            this.TriggerClick();
        }

        public void SetHighlighted(bool highlighted)
        {
            if (!isInteractive || targetRenderers == null || targetRenderers.Length == 0) return;
            if (isHighlighted == highlighted) return;

            isHighlighted = highlighted;
            for (int i = 0; i < targetRenderers.Length; i++)
            {
                if (targetRenderers[i] != null && targetRenderers[i].material != null)
                {
                    Color baseCol = (originalColors != null && i < originalColors.Length) ? originalColors[i] : Color.white;
                    Color targetCol = isHighlighted ? Color.Lerp(baseCol, highlightColor, 0.55f) : baseCol;
                    SetMaterialColor(targetRenderers[i].material, targetCol);
                }
            }
        }

        public void TriggerClick()
        {
            if (!isInteractive) return;
            Debug.Log($"<color=#FFFF00>[ClickableObject]</color> Clic validé sur : <b>{name}</b> (ID: {objectIdentifier}, Catégorie: {category})");
            OnClicked?.Invoke(this);
        }

        private void OnMouseDown()
        {
            TriggerClick();
            InteractionRaycaster.DispatchClick(this);
        }

        public void SetIdentifierAndCategory(string id, ObjectCategory cat)
        {
            objectIdentifier = id;
            category = cat;
            switch (cat)
            {
                case ObjectCategory.Danger:
                    gameObject.tag = "Danger";
                    break;
                case ObjectCategory.FauxDanger:
                    gameObject.tag = "FauxDanger";
                    break;
                case ObjectCategory.Victime:
                    gameObject.tag = "Victime";
                    break;
                case ObjectCategory.Materiel:
                    gameObject.tag = "Materiel";
                    break;
            }
        }

        private Color GetMaterialColor(Material mat)
        {
            if (mat == null) return Color.white;
            if (mat.HasProperty("_BaseColor")) return mat.GetColor("_BaseColor");
            if (mat.HasProperty("_Color")) return mat.color;
            return Color.white;
        }

        private void SetMaterialColor(Material mat, Color col)
        {
            if (mat == null) return;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
            if (mat.HasProperty("_Color")) mat.color = col;
        }

        private void OnDestroy()
        {
            if (xrInteractable != null)
                xrInteractable.selectEntered.RemoveListener(HandleXRSelectEntered);

            OnClicked = null;
            if (targetRenderers != null)
            {
                for (int i = 0; i < targetRenderers.Length; i++)
                {
                    if (targetRenderers[i] != null && targetRenderers[i].material != null)
                    {
                        Destroy(targetRenderers[i].material);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Effectue les raycasts depuis la caméra pour détecter le survol et les clics sur les objets de la scène.
    /// Démontre la gestion des entrées utilisateur et la recherche dynamique de GameObjects par Raycast 3D.
    /// Auto-instancié dès qu'il est sollicité.
    /// </summary>
    public class InteractionRaycaster : MonoBehaviour
    {
        private static InteractionRaycaster _instance;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRaycaster() => _instance = null;
        public static InteractionRaycaster Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindAnyObjectByType<InteractionRaycaster>();
                    if (_instance == null)
                    {
                        Camera cam = Camera.main;
                        if (cam != null)
                        {
                            _instance = cam.gameObject.AddComponent<InteractionRaycaster>();
                        }
                    }
                }
                return _instance;
            }
            private set => _instance = value;
        }

        [Header("Configuration")]
        [SerializeField] private Camera targetCamera;
        [SerializeField] private LayerMask interactableLayers = ~0;
        [SerializeField] private float maxDistance = 150f;
        [SerializeField] private bool raycastEnabled = true;

        private ClickableObject currentHoveredObject = null;

        public bool RaycastEnabled
        {
            get => raycastEnabled;
            set => raycastEnabled = value;
        }

        public static event System.Action<ClickableObject> OnObjectClicked;

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;

            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
                if (targetCamera == null) targetCamera = Camera.main;
            }

            if (interactableLayers.value == 0)
            {
                interactableLayers = ~0;
            }
        }

        private void Start()
        {
            if (targetCamera == null)
            {
                targetCamera = GetComponent<Camera>();
                if (targetCamera == null) targetCamera = Camera.main;
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
            ClearHover();
        }

        private void Update()
        {
            if (!raycastEnabled) return;

            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) return;
            }

            // 1. Ne pas interagir avec le monde 3D si une modale UI (Briefing, QCM, Phone, Feedback...) est ouverte
            if (ProjectXR.UI.ScenarioUI_UIToolkit.Instance != null && ProjectXR.UI.ScenarioUI_UIToolkit.Instance.IsModalActive)
            {
                ClearHover();
                return;
            }
            if (ProjectXR.UI.ScenarioUIController.Instance != null && ProjectXR.UI.ScenarioUIController.Instance.IsAnyModalActive)
            {
                ClearHover();
                return;
            }

            // 2. Détection de la position de la souris et du clic gauche
            Vector3 mousePos = Vector3.zero;
            bool leftClickDown = false;

#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Mouse.current != null)
            {
                mousePos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
                leftClickDown = UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame;
            }
#else
            mousePos = Input.mousePosition;
            leftClickDown = Input.GetMouseButtonDown(0);
#endif

            // 3. Ne pas interagir si le curseur est dans la zone très haute du bandeau HUD supérieur (75px)
            if (mousePos.y >= Screen.height - 75f)
            {
                ClearHover();
                return;
            }

            Ray ray = targetCamera.ScreenPointToRay(mousePos);

            // RaycastAll avec exclusion intelligente du joueur/caméra
            RaycastHit[] hits = Physics.RaycastAll(ray, maxDistance, interactableLayers, QueryTriggerInteraction.Ignore);
            ClickableObject clickable = null;

            if (hits != null && hits.Length > 0)
            {
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                for (int i = 0; i < hits.Length; i++)
                {
                    // Ignorer les colliders du joueur et de la caméra (distance minimale de 0.25m et exclusion de la racine de la caméra)
                    if (hits[i].distance < 0.25f ||
                        hits[i].collider.gameObject == targetCamera.gameObject ||
                        hits[i].collider.transform.root == targetCamera.transform.root)
                    {
                        continue;
                    }

                    // Recherche du composant ClickableObject sur le collider, son parent ou ses enfants
                    ClickableObject candidate = hits[i].collider.GetComponentInParent<ClickableObject>();
                    if (candidate == null)
                    {
                        candidate = hits[i].collider.GetComponentInChildren<ClickableObject>();
                    }

                    if (candidate != null && candidate.IsInteractive)
                    {
                        clickable = candidate;
                        break;
                    }
                }
            }

            if (clickable != null)
            {
                if (currentHoveredObject != clickable)
                {
                    ClearHover();
                    currentHoveredObject = clickable;
                    currentHoveredObject.SetHighlighted(true);
                }

                if (leftClickDown)
                {
                    Debug.Log($"<color=#38BDF8>[InteractionRaycaster]</color> Objet cliqué : <b>{clickable.name}</b> (ID: {clickable.ObjectIdentifier}, Catégorie: {clickable.Category})");
                    clickable.TriggerClick();
                    DispatchClick(clickable);
                }
                return;
            }

            ClearHover();
        }

        public static void DispatchClick(ClickableObject clickable)
        {
            if (clickable == null || !clickable.IsInteractive) return;
            OnObjectClicked?.Invoke(clickable);
        }

        private void ClearHover()
        {
            if (currentHoveredObject != null)
            {
                currentHoveredObject.SetHighlighted(false);
                currentHoveredObject = null;
            }
        }
    }
}
