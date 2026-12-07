#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using System.IO;

namespace ProjectXR.Editor
{
    /// <summary>
    /// Helper automatisé pour configurer les FBX Mixamo et créer les Animator Controllers.
    /// Compatible avec tout nom de dossier (Assets/characters ou Assets/Characters).
    /// </summary>
    public static class AnimatorControllerHelper
    {
        public static string FindFbxPath(string filename)
        {
            string cleanName = Path.GetFileNameWithoutExtension(filename);
            
            // 1. Essai direct
            string p1 = $"Assets/characters/{filename}";
            if (File.Exists(p1)) return p1;
            string p2 = $"Assets/Characters/{filename}";
            if (File.Exists(p2)) return p2;

            // 2. Recherche par AssetDatabase
            string[] guids = AssetDatabase.FindAssets($"{cleanName} t:Model");
            foreach (var g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (p.EndsWith(filename, System.StringComparison.OrdinalIgnoreCase))
                    return p;
            }

            if (guids.Length > 0)
                return AssetDatabase.GUIDToAssetPath(guids[0]);

            return null;
        }

        public static void ConfigureFbx(string fbxPath, bool isHumanoid, bool loop)
        {
            if (string.IsNullOrEmpty(fbxPath)) return;
            var importer = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
            if (importer == null) return;

            bool changed = false;
            var targetAnimType = isHumanoid ? ModelImporterAnimationType.Human : ModelImporterAnimationType.Generic;

            if (importer.animationType != targetAnimType)
            {
                importer.animationType = targetAnimType;
                changed = true;
            }

            if (!importer.importAnimation)
            {
                importer.importAnimation = true;
                changed = true;
            }

            // Assurer le bouclage des clips
            var defaultClips = importer.defaultClipAnimations;
            if (defaultClips != null && defaultClips.Length > 0)
            {
                for (int i = 0; i < defaultClips.Length; i++)
                {
                    defaultClips[i].loopTime = loop;
                }
                importer.clipAnimations = defaultClips;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
                Debug.Log($"<color=#38BDF8>[FBX Config]</color> Ré-importé avec succès : {fbxPath}");
            }
        }

        public static AnimationClip ExtractClip(string fbxPath, int fallbackIndex = 0)
        {
            if (string.IsNullOrEmpty(fbxPath)) return null;

            var objs = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
            AnimationClip firstNonPreview = null;

            foreach (var o in objs)
            {
                if (o is AnimationClip c)
                {
                    if (!c.name.StartsWith("__preview"))
                    {
                        if (firstNonPreview == null) firstNonPreview = c;
                        // Préférer un clip qui contient mixamo ou anim
                        if (c.name.ToLower().Contains("mixamo") || c.name.ToLower().Contains("take"))
                            return c;
                    }
                }
            }
            return firstNonPreview;
        }

        // =====================================================================
        // VICTIM ANIMATOR CONTROLLER
        // =====================================================================
        public static AnimatorController CreateVictimController()
        {
            const string savePath = "Assets/Animations/VictimAnimator.controller";
            EnsureDirectory("Assets/Animations");

            string victimFbx = FindFbxPath("Victim.fbx");
            if (!string.IsNullOrEmpty(victimFbx))
            {
                ConfigureFbx(victimFbx, true, true);
            }

            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(savePath);
            if (existing != null)
            {
                // Vérifier si le defaultState a un motion valide
                if (existing.layers.Length > 0 && existing.layers[0].stateMachine.defaultState != null)
                {
                    if (existing.layers[0].stateMachine.defaultState.motion != null)
                        return existing;
                }
                AssetDatabase.DeleteAsset(savePath);
            }

            var ac = AnimatorController.CreateAnimatorControllerAtPath(savePath);
            var root = ac.layers[0].stateMachine;
            AnimationClip idleClip = ExtractClip(victimFbx);

            var idleState = root.AddState("Idle_LyingDown");
            idleState.motion = idleClip;
            idleState.speed = 1f;
            root.defaultState = idleState;

            AssetDatabase.SaveAssets();
            Debug.Log("<color=#00FFAA>[AnimatorController]</color> VictimAnimator.controller configuré avec succès !");
            return ac;
        }

        // =====================================================================
        // RESCUER ANIMATOR CONTROLLER
        // =====================================================================
        public static AnimatorController CreateRescuerController()
        {
            const string savePath = "Assets/Animations/RescuerAnimator.controller";
            EnsureDirectory("Assets/Animations");

            string idleFbx   = FindFbxPath("Rescuer_Idle.fbx");
            string walkFbx   = FindFbxPath("Rescuer_Walk.fbx");
            string arriveFbx = FindFbxPath("Rescuer_Arrive.fbx");

            ConfigureFbx(idleFbx,   true, true);
            ConfigureFbx(walkFbx,   true, true);
            ConfigureFbx(arriveFbx, true, false);

            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(savePath);
            if (existing != null)
            {
                if (existing.layers.Length > 0 && existing.layers[0].stateMachine.defaultState != null)
                    return existing;
                AssetDatabase.DeleteAsset(savePath);
            }

            var ac = AnimatorController.CreateAnimatorControllerAtPath(savePath);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Arrive", AnimatorControllerParameterType.Trigger);

            var root = ac.layers[0].stateMachine;

            AnimationClip idleClip   = ExtractClip(idleFbx);
            AnimationClip walkClip   = ExtractClip(walkFbx) ?? idleClip;
            AnimationClip arriveClip = ExtractClip(arriveFbx) ?? idleClip;

            // BlendTree Locomotion (Speed)
            BlendTree blendTree;
            var blendState = ac.CreateBlendTreeInController("Locomotion", out blendTree, 0);
            blendTree.blendParameter = "Speed";
            blendTree.blendType = BlendTreeType.Simple1D;

            if (idleClip != null) blendTree.AddChild(idleClip, 0f);
            if (walkClip != null) blendTree.AddChild(walkClip, 3f);

            root.defaultState = blendState;

            var arriveState = root.AddState("ArriveKneeling");
            arriveState.motion = arriveClip;
            arriveState.speed = 1f;

            var t1 = blendState.AddTransition(arriveState);
            t1.AddCondition(AnimatorConditionMode.If, 0, "Arrive");
            t1.hasExitTime = false;
            t1.duration = 0.25f;

            // Transition de retour : ArriveKneeling -> Locomotion
            var t2 = arriveState.AddTransition(blendState);
            t2.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            t2.hasExitTime = false;
            t2.duration = 0.3f;

            AssetDatabase.SaveAssets();
            Debug.Log("<color=#00FFAA>[AnimatorController]</color> RescuerAnimator.controller configuré avec succès !");
            return ac;
        }

        private static void EnsureDirectory(string path)
        {
            if (!Directory.Exists(path))
            {
                Directory.CreateDirectory(path);
                AssetDatabase.Refresh();
            }
        }
    }
}
#endif
