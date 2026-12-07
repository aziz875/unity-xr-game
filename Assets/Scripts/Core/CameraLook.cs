using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ProjectXR.Core
{
    /// <summary>
    /// Contrôle de la caméra fixe avec rotation restreinte par la souris.
    /// Démontre la gestion des entrées utilisateur et les transformations géométriques (Euler, Quaternion, Clamping).
    /// Version sécurisée contre les redémarrages de scène (Scene Reload / Fast Play Mode).
    /// </summary>
    public class CameraLook : MonoBehaviour
    {
#if ENABLE_INPUT_SYSTEM
        [Header("Attribution Manuelle (Input Action Asset)")]
        [Tooltip("Glissez ici l'action 'Move' de InputSystem_Actions (ex: Player/Move) pour la configuration manuelle")]
        [SerializeField] private InputActionReference moveAction;
        [Tooltip("Glissez ici l'action 'Sprint' de InputSystem_Actions (ex: Player/Sprint)")]
        [SerializeField] private InputActionReference sprintAction;

        private PlayerInput playerInput;
        private Vector2 playerInputMoveVector = Vector2.zero;
        private bool playerInputSprintState = false;

        public void OnMove(InputValue value)
        {
            playerInputMoveVector = value.Get<Vector2>();
        }

        public void OnSprint(InputValue value)
        {
            playerInputSprintState = value.isPressed;
        }
#endif

        [Header("Sensibilité de la souris")]
        [SerializeField] private float sensitivityX = 2.5f;
        [SerializeField] private float sensitivityY = 2.0f;
        [Tooltip("Si activé, il faut maintenir le clic droit pour tourner la caméra, libérant le clic gauche pour cliquer sur les objets.")]
        [SerializeField] private bool requireRightClickToRotate = true;

        [Header("Interaction & Clics 3D")]
        [SerializeField] private float maxClickDistance = 100f;

        [Header("Limites angulaires horizontales (Yaw)")]
        [SerializeField] private float minYaw = -75f;
        [SerializeField] private float maxYaw = 75f;

        [Header("Limites angulaires verticales (Pitch)")]
        [SerializeField] private float minPitch = -45f;
        [SerializeField] private float maxPitch = 75f;

        [Header("Contrôle d'activation")]
        [SerializeField] private bool canRotate = true;
        [SerializeField] private bool canMove = true;

        [Header("Déplacement ZQSD (New Input System)")]
        [SerializeField] private float moveSpeed = 4.0f;
        [SerializeField] private float sprintMultiplier = 1.6f;
        [SerializeField] private Vector2 boundsX = new Vector2(-6.0f, 6.0f);
        [SerializeField] private Vector2 boundsZ = new Vector2(-12.0f, 18.0f);
        [SerializeField] private float eyeHeight = 1.6f;

        [Header("Rotation libre 360°")]
        [SerializeField] private bool free360Rotation = true;

        [Header("Physique & Collisions (Rigidbody & Collider)")]
        [SerializeField] private bool enableCollisions = false;
        [SerializeField] private float playerRadius = 0.35f;
        [SerializeField] private float playerHeight = 1.7f;

        private CharacterController playerController;
        private Vector3 currentVelocity = Vector3.zero;

        [Header("Zoom Optique (FOV)")]
        [SerializeField] private float minFov = 30f;
        [SerializeField] private float maxFov = 65f;
        [SerializeField] private float zoomSensitivity = 4.5f;

        private float currentYaw = 0f;
        private float currentPitch = 0f;
        private Quaternion initialRotation;
        private Camera targetCam;
        private float targetFov = 60f;

        public static CameraLook Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticInstance()
        {
            Instance = null;
        }

        public bool CanRotate
        {
            get => canRotate;
            set => canRotate = value;
        }

        public bool CanMove
        {
            get => canMove;
            set => canMove = value;
        }

        private void OnEnable()
        {
#if ENABLE_INPUT_SYSTEM
            if (moveAction != null && moveAction.action != null) moveAction.action.Enable();
            if (sprintAction != null && sprintAction.action != null) sprintAction.action.Enable();
#endif
        }

        private void OnDisable()
        {
#if ENABLE_INPUT_SYSTEM
            if (moveAction != null && moveAction.action != null) moveAction.action.Disable();
            if (sprintAction != null && sprintAction.action != null) sprintAction.action.Disable();
#endif
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(Instance);
            }
            Instance = this;

            if (Time.timeScale == 0f)
            {
                Time.timeScale = 1f;
            }
            Physics.SyncTransforms();

            canRotate = true;
            canMove = true;

            targetCam = GetComponent<Camera>();
            if (targetCam == null)
            {
                targetCam = Camera.main;
            }
            if (targetCam != null)
            {
                targetFov = targetCam.fieldOfView;
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // S'assurer que le composant InteractionRaycaster est présent sur la caméra
            if (GetComponent<InteractionRaycaster>() == null)
            {
                gameObject.AddComponent<InteractionRaycaster>();
            }

#if ENABLE_INPUT_SYSTEM
            playerInput = GetComponent<PlayerInput>();
#endif

            if (boundsX == Vector2.zero && boundsZ == Vector2.zero)
            {
                boundsX = new Vector2(-6.0f, 6.0f);
                boundsZ = new Vector2(-12.0f, 18.0f);
            }
            if (moveSpeed <= 0.01f) moveSpeed = 4.0f;
            if (eyeHeight <= 0.01f) eyeHeight = transform.position.y > 0.5f ? transform.position.y : 1.6f;

            if (enableCollisions)
            {
                int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
                if (ignoreRaycastLayer != -1)
                {
                    gameObject.layer = ignoreRaycastLayer;
                }

                var oldRb = GetComponent<Rigidbody>();
                if (oldRb != null) Destroy(oldRb);
                var oldCapsule = GetComponent<CapsuleCollider>();
                if (oldCapsule != null) Destroy(oldCapsule);

                playerController = GetComponent<CharacterController>();
                if (playerController == null)
                    playerController = gameObject.AddComponent<CharacterController>();

                playerController.radius = playerRadius;
                playerController.height = Mathf.Max(playerHeight, playerRadius * 2f);
                playerController.center = new Vector3(0f, -eyeHeight + playerController.height * 0.5f, 0f);
                playerController.skinWidth = 0.08f;
                playerController.minMoveDistance = 0f;
            }
            else
            {
                var oldRb = GetComponent<Rigidbody>();
                if (oldRb != null) Destroy(oldRb);
                var oldCollider = GetComponent<CapsuleCollider>();
                if (oldCollider != null) Destroy(oldCollider);
                if (playerController == null)
                    playerController = GetComponent<CharacterController>();
                if (playerController != null) Destroy(playerController);
            }
        }

        private void Start()
        {
            initialRotation = transform.localRotation;
            currentYaw = transform.localEulerAngles.y;
            currentPitch = transform.localEulerAngles.x;
            if (currentPitch > 180f) currentPitch -= 360f;

            if (targetCam != null && targetCam.GetComponent<PhysicsRaycaster>() == null)
            {
                var raycaster = targetCam.gameObject.AddComponent<PhysicsRaycaster>();
                int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
                if (ignoreLayer != -1)
                {
                    raycaster.eventMask = ~(1 << ignoreLayer);
                }
            }
        }

        private bool isCutsceneMode = false;

        public void SetCutsceneMode(bool inCutscene)
        {
            isCutsceneMode = inCutscene;
            canRotate = !inCutscene;
            canMove = !inCutscene;
            if (playerController != null)
                playerController.enabled = !inCutscene;
            if (inCutscene)
            {
                StopAllCoroutines();
            }
        }

        private void Update()
        {
            if (isCutsceneMode) return;

            // En mode VR (XR Origin présent dans la scène), désactiver CameraLook pour laisser le contrôle complet au simulateur VR
            if (GameObject.Find("XR Origin (XR Rig)") != null && !transform.root.name.Contains("XR Origin"))
            {
                enabled = false;
                return;
            }

            if (ProjectXR.Scenarios.S1.AmbulanceCutsceneController.Instance != null && ProjectXR.Scenarios.S1.AmbulanceCutsceneController.Instance.IsCutsceneRunning)
            {
                isCutsceneMode = true;
                return;
            }

            if (targetCam == null)
            {
                targetCam = GetComponent<Camera>();
                if (targetCam == null) targetCam = Camera.main;
            }

            HandleOpticalZoom();
            HandleRotation();
            HandleMovement();
            HandleObjectClick();
        }

        private bool IsPointerOverInteractiveUI(Vector2 screenPos)
        {
            if (EventSystem.current == null) return false;

            PointerEventData eventData = new PointerEventData(EventSystem.current)
            {
                position = screenPos
            };

            List<RaycastResult> results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);

            foreach (RaycastResult result in results)
            {
                if (result.gameObject == null) continue;
                if (result.gameObject.GetComponentInParent<Selectable>() != null)
                {
                    return true;
                }
            }
            return false;
        }

        private void HandleObjectClick()
        {
            if (targetCam == null) return;

            bool leftClicked = false;
            Vector2 screenPos = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                leftClicked = true;
                screenPos = Mouse.current.position.ReadValue();
            }
#else
            if (Input.GetMouseButtonDown(0))
            {
                leftClicked = true;
                screenPos = Input.mousePosition;
            }
#endif

            if (!leftClicked) return;

            // Ne pas cliquer dans le monde 3D si une modale UI est affichée
            if (ProjectXR.UI.ScenarioUI_UIToolkit.Instance != null && ProjectXR.UI.ScenarioUI_UIToolkit.Instance.IsModalActive)
            {
                return;
            }
            if (ProjectXR.UI.ScenarioUIController.Instance != null && ProjectXR.UI.ScenarioUIController.Instance.IsAnyModalActive)
            {
                return;
            }

            if (IsPointerOverInteractiveUI(screenPos))
            {
                return;
            }

            Ray ray = targetCam.ScreenPointToRay(screenPos);

            int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
            int layerMask = ignoreLayer != -1 ? ~(1 << ignoreLayer) : Physics.DefaultRaycastLayers;

            Physics.SyncTransforms();

            if (Physics.Raycast(ray, out RaycastHit hit, maxClickDistance, layerMask, QueryTriggerInteraction.Collide))
            {
                GameObject clickedObj = hit.collider.gameObject;
                Debug.Log($"<color=#4ADE80>[CameraLook Click]</color> Objet cliqué : <b>{clickedObj.name}</b>");

                ClickableObject clickObj = clickedObj.GetComponentInParent<ClickableObject>();
                if (clickObj == null) clickObj = clickedObj.GetComponentInChildren<ClickableObject>();
                if (clickObj != null && clickObj.IsInteractive)
                {
                    clickObj.TriggerClick();
                    InteractionRaycaster.DispatchClick(clickObj);
                }

                if ((EventSystem.current == null || targetCam.GetComponent<PhysicsRaycaster>() == null) && EventSystem.current != null)
                {
                    PointerEventData pointerData = new PointerEventData(EventSystem.current)
                    {
                        position = screenPos,
                        button = PointerEventData.InputButton.Left
                    };
                    ExecuteEvents.ExecuteHierarchy(clickedObj, pointerData, ExecuteEvents.pointerClickHandler);
                }
            }
        }

        private void HandleOpticalZoom()
        {
            float scroll = 0f;
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                scroll = Mouse.current.scroll.ReadValue().y;
            }
#else
            scroll = Input.GetAxis("Mouse ScrollWheel");
#endif

            if (Mathf.Abs(scroll) > 0.01f)
            {
                targetFov -= Mathf.Sign(scroll) * zoomSensitivity;
                targetFov = Mathf.Clamp(targetFov, minFov, maxFov);
            }

            if (targetCam != null && Mathf.Abs(targetCam.fieldOfView - targetFov) > 0.01f)
            {
                targetCam.fieldOfView = Mathf.Lerp(targetCam.fieldOfView, targetFov, Time.deltaTime * 10f);
            }
        }

        private void HandleRotation()
        {
            if (!canRotate) return;

            float mouseX = 0f;
            float mouseY = 0f;

#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
            {
                bool isRightPressed = Mouse.current.rightButton.isPressed;
                Vector2 delta = Mouse.current.delta.ReadValue();

                bool shouldRotate = !requireRightClickToRotate || isRightPressed;
                if (shouldRotate && delta.sqrMagnitude > 0.001f)
                {
                    mouseX = delta.x * 0.06f;
                    mouseY = delta.y * 0.06f;
                }
            }
#else
            if (!requireRightClickToRotate || Input.GetMouseButton(1))
            {
                mouseX = Input.GetAxis("Mouse X");
                mouseY = Input.GetAxis("Mouse Y");
            }
#endif

            if (Mathf.Abs(mouseX) > 0.0001f || Mathf.Abs(mouseY) > 0.0001f)
            {
                float fovFactor = targetCam != null ? Mathf.Clamp(targetCam.fieldOfView / 60f, 0.45f, 1.2f) : 1f;

                currentYaw += mouseX * sensitivityX * fovFactor;
                currentPitch -= mouseY * sensitivityY * fovFactor;

                if (!free360Rotation)
                {
                    currentYaw = Mathf.Clamp(currentYaw, minYaw, maxYaw);
                }
                else
                {
                    if (currentYaw > 360f) currentYaw -= 360f;
                    else if (currentYaw < -360f) currentYaw += 360f;
                }

                currentPitch = Mathf.Clamp(currentPitch, minPitch, maxPitch);

                transform.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            }
        }

        private void HandleMovement()
        {
            if (!canMove) return;

            Vector2 moveInput = Vector2.zero;
            bool isSprinting = false;

#if ENABLE_INPUT_SYSTEM
            if (playerInput != null && playerInput.actions != null)
            {
                var moveAct = playerInput.actions["Move"];
                if (moveAct != null) moveInput = moveAct.ReadValue<Vector2>();
                else moveInput = playerInputMoveVector;

                var sprintAct = playerInput.actions["Sprint"];
                if (sprintAct != null) isSprinting = sprintAct.IsPressed();
                else isSprinting = playerInputSprintState;
            }
            else if (moveAction != null && moveAction.action != null)
            {
                moveInput = moveAction.action.ReadValue<Vector2>();
                if (sprintAction != null && sprintAction.action != null)
                {
                    isSprinting = sprintAction.action.IsPressed();
                }
            }
            else
            {
                moveInput = playerInputMoveVector;
                isSprinting = playerInputSprintState;
            }

            if (moveInput.sqrMagnitude < 0.001f && Keyboard.current != null)
            {
                float kx = 0f;
                float ky = 0f;
                if (Keyboard.current.zKey.isPressed || Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) ky += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) ky -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) kx += 1f;
                if (Keyboard.current.qKey.isPressed || Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) kx -= 1f;
                moveInput = new Vector2(kx, ky);

                if (Keyboard.current.leftShiftKey.isPressed) isSprinting = true;
            }
#else
            if (moveInput.sqrMagnitude < 0.001f)
            {
                moveInput = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
                if (Input.GetKey(KeyCode.LeftShift)) isSprinting = true;
            }
#endif

            if (moveInput.sqrMagnitude > 0.001f)
            {
                moveInput.Normalize();

                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                Vector3 right = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

                Vector3 moveDir = (forward * moveInput.y + right * moveInput.x).normalized;
                float currentSpeed = moveSpeed * (isSprinting ? sprintMultiplier : 1.0f);
                currentVelocity = moveDir * currentSpeed;
            }
            else
            {
                currentVelocity = Vector3.zero;
            }

            if (currentVelocity.sqrMagnitude > 0.0001f)
            {
                if (playerController != null && playerController.enabled)
                {
                    playerController.Move(currentVelocity * Time.deltaTime);

                    Vector3 position = transform.position;
                    Vector3 clampedPosition = new Vector3(
                        Mathf.Clamp(position.x, boundsX.x, boundsX.y),
                        eyeHeight,
                        Mathf.Clamp(position.z, boundsZ.x, boundsZ.y));
                    Vector3 correction = clampedPosition - position;
                    if (correction.sqrMagnitude > 0.0001f)
                        playerController.Move(correction);
                }
                else
                {
                    Vector3 newPos = transform.position + currentVelocity * Time.deltaTime;
                    newPos.x = Mathf.Clamp(newPos.x, boundsX.x, boundsX.y);
                    newPos.z = Mathf.Clamp(newPos.z, boundsZ.x, boundsZ.y);
                    newPos.y = eyeHeight;
                    transform.position = newPos;
                }
            }
        }

#if ENABLE_INPUT_SYSTEM
        public void ConfigureInputActions(InputActionReference moveRef, InputActionReference sprintRef)
        {
            moveAction = moveRef;
            sprintAction = sprintRef;
            if (isActiveAndEnabled)
            {
                moveAction?.action?.Enable();
                sprintAction?.action?.Enable();
            }
        }
#endif

        public void FocusOn(Vector3 targetWorldPosition)
        {
            Vector3 direction = (targetWorldPosition - transform.position).normalized;
            if (direction != Vector3.zero)
            {
                Quaternion targetRot = Quaternion.LookRotation(direction);
                float yaw = targetRot.eulerAngles.y > 180f ? targetRot.eulerAngles.y - 360f : targetRot.eulerAngles.y;
                float pitch = targetRot.eulerAngles.x > 180f ? targetRot.eulerAngles.x - 360f : targetRot.eulerAngles.x;

                if (!free360Rotation)
                {
                    currentYaw = Mathf.Clamp(yaw, minYaw, maxYaw);
                }
                else
                {
                    currentYaw = yaw;
                }
                currentPitch = Mathf.Clamp(pitch, minPitch, maxPitch);
                transform.localRotation = Quaternion.Euler(currentPitch, currentYaw, 0f);
            }
        }

        public void PlayAmbulanceArrivalCutscene(Transform ambulance, Transform victim, System.Action onComplete = null)
        {
            StopAllCoroutines();
            StartCoroutine(AmbulanceCutsceneRoutine(ambulance, victim, onComplete));
        }

        private System.Collections.IEnumerator AmbulanceCutsceneRoutine(Transform ambulance, Transform victim, System.Action onComplete)
        {
            canRotate = false;
            canMove = false;
            Vector3 startCamPos = transform.position;
            Quaternion startCamRot = transform.localRotation;

            Vector3 cinematicPos = new Vector3(-0.5f, 2.8f, -6.5f);

            float elapsed = 0f;
            float cutsceneDuration = 4.5f;

            while (elapsed < cutsceneDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.SmoothStep(0f, 1f, elapsed / cutsceneDuration);

                transform.position = Vector3.Lerp(startCamPos, cinematicPos, t);

                Vector3 focusPoint;
                if (ambulance != null && victim != null)
                {
                    Vector3 midPoint = (ambulance.position + victim.position) * 0.5f;
                    focusPoint = Vector3.Lerp(ambulance.position + Vector3.up * 1f, midPoint + Vector3.up * 0.6f, t);
                }
                else if (victim != null)
                {
                    focusPoint = victim.position + Vector3.up * 0.6f;
                }
                else
                {
                    focusPoint = Vector3.forward * 2f;
                }

                Vector3 dir = (focusPoint - transform.position).normalized;
                if (dir != Vector3.zero)
                {
                    Quaternion lookRot = Quaternion.LookRotation(dir);
                    transform.rotation = Quaternion.Slerp(startCamRot, lookRot, Mathf.SmoothStep(0f, 1f, elapsed / 2.8f));
                }

                yield return null;
            }

            transform.position = cinematicPos;
            if (victim != null)
            {
                Vector3 finalDir = (victim.position + Vector3.up * 0.5f - transform.position).normalized;
                if (finalDir != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(finalDir);
                }
            }

            float finalYaw = transform.localEulerAngles.y > 180f ? transform.localEulerAngles.y - 360f : transform.localEulerAngles.y;
            float finalPitch = transform.localEulerAngles.x > 180f ? transform.localEulerAngles.x - 360f : transform.localEulerAngles.x;
            currentYaw = Mathf.Clamp(finalYaw, minYaw, maxYaw);
            currentPitch = Mathf.Clamp(finalPitch, minPitch, maxPitch);

            canRotate = true;
            canMove = true;
            onComplete?.Invoke();
        }
    }
}