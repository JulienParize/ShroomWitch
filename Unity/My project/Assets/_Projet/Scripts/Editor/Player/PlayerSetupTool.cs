using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Outil en un clic : clic droit sur le FBX du personnage → « ShroomWitch > Créer le joueur à partir de ce modèle ».
    /// Il règle les animations du FBX (elles tournent en boucle), crée l'Animator (repos ↔ marche selon la vitesse),
    /// pose le joueur dans la scène avec ses scripts, et place la caméra derrière lui.
    /// </summary>
    public static class PlayerSetupTool
    {
        private const string MenuPath = "Assets/ShroomWitch/Créer le joueur à partir de ce modèle";
        private const string PlayerName = "Joueur";
        private const string LocomotionStateName = "Locomotion";

        // Mots cherchés dans le nom des animations pour reconnaître le repos et la marche.
        private static readonly string[] IdleKeywords = { "idle", "repos" };
        private static readonly string[] WalkKeywords = { "walk", "marche" };

        // Valeur du paramètre de vitesse où l'animation de marche est jouée à 100 % (voir PlayerMovement).
        private const float WalkThreshold = 1f;

        // Le point suivi par la caméra est placé à cette fraction de la taille du personnage (vers les épaules).
        private const float CameraTargetHeightRatio = 0.85f;

        // Proportions de la capsule de collision par rapport au modèle.
        private const float CapsuleRadiusRatio = 0.25f;
        private const float StepOffsetRatio = 0.25f;

        // Hauteur d'où l'on cherche le sol sous le point de vue de la scène.
        private const float GroundSearchHeight = 500f;

        [MenuItem(MenuPath, true)]
        private static bool CanCreate()
        {
            return Selection.activeObject is GameObject model
                && AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(model)) is ModelImporter;
        }

        [MenuItem(MenuPath, false, 100)]
        private static void Create()
        {
            var model = (GameObject)Selection.activeObject;
            string modelPath = AssetDatabase.GetAssetPath(model);

            List<AnimationClip> clips = PrepareClips(modelPath);
            AnimationClip idle = FindClip(clips, IdleKeywords, 0);
            AnimationClip walk = FindClip(clips, WalkKeywords, 1);
            if (idle == null || walk == null)
            {
                EditorUtility.DisplayDialog("Créer le joueur",
                    "Il faut deux animations dans le FBX (une de repos « Idle » et une de marche « Walk »). " +
                    $"Trouvées : {clips.Count}.", "OK");
                return;
            }

            AnimatorController controller = GetOrCreateController(modelPath, idle, walk);
            GameObject player = CreatePlayer(model, controller, out float modelHeight);
            Camera camera = SetupCamera(player.transform, modelHeight);

            Undo.RegisterCreatedObjectUndo(player, "Créer le joueur");
            EditorSceneManager.MarkSceneDirty(player.scene);
            Selection.activeGameObject = player;
            Debug.Log($"Joueur créé : modèle de {modelHeight:0.00} m de haut, animations « {idle.name} » et « {walk.name} », " +
                $"caméra « {camera.name} ». Lance le jeu (Play) et marche avec ZQSD.");

            if (modelHeight < 0.5f || modelHeight > 5f)
            {
                Debug.LogWarning($"Le modèle mesure {modelHeight:0.00} m : vérifie l'échelle de l'export FBX " +
                    "(Scale Factor dans l'onglet Model du FBX), la sorcière devrait mesurer environ 1,5 m.");
            }
        }

        // Les animations tournent en boucle et perdent le préfixe « rig| » ajouté par Blender.
        private static List<AnimationClip> PrepareClips(string modelPath)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            ModelImporterClipAnimation[] settings = importer.clipAnimations.Length > 0
                ? importer.clipAnimations
                : importer.defaultClipAnimations;

            foreach (ModelImporterClipAnimation clip in settings)
            {
                clip.loopTime = true;
                int separator = clip.name.LastIndexOf('|');
                if (separator >= 0 && separator < clip.name.Length - 1)
                {
                    clip.name = clip.name.Substring(separator + 1);
                }
            }

            importer.clipAnimations = settings;
            if (importer.animationType == ModelImporterAnimationType.Generic
                && importer.avatarSetup == ModelImporterAvatarSetup.NoAvatar)
            {
                importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            }

            importer.SaveAndReimport();

            var clips = new List<AnimationClip>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(modelPath))
            {
                if (asset is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                {
                    clips.Add(clip);
                }
            }

            return clips;
        }

        private static AnimationClip FindClip(List<AnimationClip> clips, string[] keywords, int fallbackIndex)
        {
            foreach (AnimationClip clip in clips)
            {
                string name = clip.name.ToLowerInvariant();
                foreach (string keyword in keywords)
                {
                    if (name.Contains(keyword))
                    {
                        return clip;
                    }
                }
            }

            return fallbackIndex < clips.Count ? clips[fallbackIndex] : null;
        }

        // Un seul état qui mélange repos et marche selon la vitesse (un « blend tree ») : pas de saut entre les deux.
        private static AnimatorController GetOrCreateController(string modelPath, AnimationClip idle, AnimationClip walk)
        {
            string path = $"{Path.GetDirectoryName(modelPath).Replace('\\', '/')}/{Path.GetFileNameWithoutExtension(modelPath)}_Animator.controller";
            var existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (existing != null)
            {
                return existing;
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            controller.AddParameter(PlayerMovement.DefaultSpeedParameter, AnimatorControllerParameterType.Float);
            controller.CreateBlendTreeInController(LocomotionStateName, out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = PlayerMovement.DefaultSpeedParameter;
            tree.useAutomaticThresholds = false;
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, WalkThreshold);
            AssetDatabase.SaveAssets();
            return controller;
        }

        // Le joueur est un objet vide (déplacement, collisions) qui porte le modèle en enfant (affichage, animations) :
        // si le modèle regarde dans le mauvais sens, il suffit de tourner l'enfant.
        private static GameObject CreatePlayer(GameObject model, AnimatorController controller, out float modelHeight)
        {
            var player = new GameObject(PlayerName);
            player.transform.position = FindSpawnPoint();

            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, player.transform);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;

            Animator animator = instance.GetComponent<Animator>();
            if (animator == null)
            {
                animator = instance.AddComponent<Animator>();
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;

            Bounds bounds = MeasureModel(instance, player.transform.position);
            modelHeight = bounds.size.y;

            var capsule = player.AddComponent<CharacterController>();
            capsule.height = Mathf.Max(0.2f, modelHeight);
            capsule.radius = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z) * CapsuleRadiusRatio, 0.05f, capsule.height * 0.5f);
            capsule.center = new Vector3(0f, bounds.center.y - player.transform.position.y, 0f);
            capsule.stepOffset = Mathf.Min(capsule.height * StepOffsetRatio, capsule.height - 2f * capsule.radius);

            player.AddComponent<PlayerMovement>();
            player.AddComponent<EyeBlink>();
            player.AddComponent<CatPupils>();
            player.AddComponent<TailMotion>();
            return player;
        }

        private static Bounds MeasureModel(GameObject instance, Vector3 fallbackCenter)
        {
            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return new Bounds(fallbackCenter + Vector3.up * 0.8f, new Vector3(0.6f, 1.6f, 0.6f));
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            return bounds;
        }

        // Le joueur apparaît au sol, au centre de la vue actuelle de la scène.
        private static Vector3 FindSpawnPoint()
        {
            Vector3 point = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
            if (Physics.Raycast(point + Vector3.up * GroundSearchHeight, Vector3.down, out RaycastHit hit, GroundSearchHeight * 2f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }

            return point;
        }

        // Caméra principale (créée si besoin) avec le script de caméra à la 3e personne.
        private static Camera SetupCamera(Transform player, float modelHeight)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
                Undo.RegisterCreatedObjectUndo(cameraObject, "Créer la caméra");
                camera = cameraObject.GetComponent<Camera>();
            }

            var follow = camera.GetComponent<ThirdPersonCamera>();
            if (follow == null)
            {
                follow = Undo.AddComponent<ThirdPersonCamera>(camera.gameObject);
            }

            var serialized = new SerializedObject(follow);
            serialized.FindProperty("target").objectReferenceValue = player;
            serialized.FindProperty("targetOffset").vector3Value = new Vector3(0f, modelHeight * CameraTargetHeightRatio, 0f);
            serialized.ApplyModifiedProperties();
            follow.SnapBehindTarget();
            return camera;
        }
    }
}
