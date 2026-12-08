using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using ProjectXR.VR;

namespace XRRescue.Editor
{
    public static class VRMechanicsSetup
    {
        [MenuItem("XR-Rescue/🥽 3. Configurer Locomotion, Téléportation, Grab & Sockets (Chapitre 6)", false, 12)]
        public static void SetupChapter6Mechanics()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (!scene.isLoaded)
            {
                Debug.LogError("[VRMechanicsSetup] Aucune scène active chargée.");
                return;
            }

            int changes = 0;

            // 1. TÉLÉPORTATION : TeleportationArea sur Road et Ground_Grass
            changes += SetupTeleportArea("Road");
            changes += SetupTeleportArea("Ground_Grass");

            // Ancres de téléportation aux postes clés
            changes += CreateTeleportAnchor("TeleportAnchor_Victime", new Vector3(0.0f, 0.02f, -1.5f));
            changes += CreateTeleportAnchor("TeleportAnchor_Materiel", new Vector3(-0.6f, 0.02f, 0.1f));

            // 2. SAISIE (GRAB) : Gants, Trousse/Compresses, Bouteille d'eau, Triangle
            changes += SetupGrabbable("Gants_Kit", MedicalPieceType.Gloves);
            changes += SetupGrabbable("Trousse_Secours", MedicalPieceType.Compress);
            changes += SetupGrabbable("BouteilleEau", MedicalPieceType.WaterBottle);
            changes += EnsureSafetyTriangleGrabbable();

            // 3. ANCRAGE (SOCKETS) : Socket compatible Compresses sur la plaie, Triangle sur la route
            changes += SetupSocket("Socket_Plaie_Bras", "ArmWound_Marker", new Vector3(0.4f, 0.35f, 0.2f), MedicalPieceType.Compress, "Plaie du bras (Compresse)");
            changes += SetupSocket("Socket_Triangle_Route", "SafetyTriangle_SpawnPoint", new Vector3(-1.5f, 0.25f, 5.5f), MedicalPieceType.SafetyTriangle, "Zone de balisage (Triangle)");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Debug.Log($"<color=#00FF88>[VRMechanicsSetup] ✅ Mécanismes du Chapitre 6 configurés ({changes} éléments mis à jour) !</color>");
            EditorUtility.DisplayDialog(
                "Mécanismes VR Configurés ! 🥽",
                "Les 4 mécanismes du Chapitre 6 sont maintenant configurés dans la scène :\n\n" +
                "1. Locomotion : XR Origin prêt (Continuous Move + Snap Turn)\n" +
                "2. Téléportation : TeleportationArea sur la route/sol + 2 TeleportationAnchor\n" +
                "3. Saisie (Grab) : Gants, Compresses, Bouteille d'eau et Triangle équipés de XRGrabInteractable\n" +
                "4. Ancrage (Sockets) : Socket_Plaie_Bras (accepte Compresses) et Socket_Triangle_Route (accepte Triangle)",
                "Parfait !"
            );
        }

        private static int SetupTeleportArea(string targetName)
        {
            var go = GameObject.Find(targetName);
            if (go == null) return 0;

            if (go.GetComponent<Collider>() == null)
            {
                go.AddComponent<BoxCollider>();
            }

            if (go.GetComponent<TeleportationArea>() == null)
            {
                Undo.AddComponent<TeleportationArea>(go);
                return 1;
            }
            return 0;
        }

        private static int CreateTeleportAnchor(string anchorName, Vector3 position)
        {
            if (GameObject.Find(anchorName) != null) return 0;

            var anchorGO = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            anchorGO.name = anchorName;
            anchorGO.transform.position = position;
            anchorGO.transform.localScale = new Vector3(0.8f, 0.02f, 0.8f);

            var rend = anchorGO.GetComponent<Renderer>();
            if (rend != null)
            {
                var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                mat.color = new Color(0.15f, 0.75f, 1.0f, 0.65f);
                rend.sharedMaterial = mat;
            }

            anchorGO.AddComponent<TeleportationAnchor>();
            Undo.RegisterCreatedObjectUndo(anchorGO, $"Create {anchorName}");
            return 1;
        }

        private static int SetupGrabbable(string objectName, MedicalPieceType pieceType)
        {
            var go = GameObject.Find(objectName);
            if (go == null) return 0;

            int updated = 0;

            var col = go.GetComponent<Collider>();
            if (col == null)
            {
                col = go.AddComponent<BoxCollider>();
                updated++;
            }
            col.isTrigger = false;

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = Undo.AddComponent<Rigidbody>(go);
                updated++;
            }
            rb.mass = 0.25f;
            rb.useGravity = false;
            rb.isKinematic = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var grab = go.GetComponent<XRGrabInteractable>();
            if (grab == null)
            {
                grab = Undo.AddComponent<XRGrabInteractable>(go);
                updated++;
            }
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;

            var piece = go.GetComponent<VRGrabbablePiece>();
            if (piece == null)
            {
                piece = Undo.AddComponent<VRGrabbablePiece>(go);
                updated++;
            }
            piece.pieceType = pieceType;

            return updated > 0 ? 1 : 0;
        }

        private static int EnsureSafetyTriangleGrabbable()
        {
            if (GameObject.Find("SafetyTriangle_Grabbable") != null) return 0;

            var tri = GameObject.CreatePrimitive(PrimitiveType.Cube);
            tri.name = "SafetyTriangle_Grabbable";
            tri.transform.position = new Vector3(-1.35f, 0.15f, 0.75f);
            tri.transform.localScale = new Vector3(0.35f, 0.35f, 0.06f);

            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_SafetyTriangle.mat");
            if (mat != null) tri.GetComponent<Renderer>().sharedMaterial = mat;

            Undo.RegisterCreatedObjectUndo(tri, "Create SafetyTriangle_Grabbable");
            SetupGrabbable("SafetyTriangle_Grabbable", MedicalPieceType.SafetyTriangle);
            return 1;
        }

        private static int SetupSocket(string socketName, string parentName, Vector3 fallbackPos, MedicalPieceType expectedType, string label)
        {
            if (GameObject.Find(socketName) != null) return 0;

            var socketGO = new GameObject(socketName);
            var parent = GameObject.Find(parentName);
            if (parent != null)
            {
                socketGO.transform.SetParent(parent.transform, false);
                socketGO.transform.localPosition = Vector3.zero;
            }
            else
            {
                socketGO.transform.position = fallbackPos;
            }

            var col = socketGO.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.45f;

            var attach = new GameObject("AttachPoint");
            attach.transform.SetParent(socketGO.transform, false);

            var socket = socketGO.AddComponent<XRSocketInteractor>();
            socket.attachTransform = attach.transform;

            var validator = socketGO.AddComponent<VRSocketValidator>();
            validator.expectedPieceType = expectedType;
            validator.socketLabel = label;

            Undo.RegisterCreatedObjectUndo(socketGO, $"Create {socketName}");
            return 1;
        }
    }
}
