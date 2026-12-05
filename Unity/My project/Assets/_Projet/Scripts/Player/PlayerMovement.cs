using UnityEngine;
using UnityEngine.InputSystem;

namespace ShroomWitch
{
    /// <summary>
    /// À poser sur le joueur. Fait marcher la sorcière avec ZQSD (ou les flèches, ou la manette),
    /// dans la direction où regarde la caméra, et règle l'animation (repos ↔ marche).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class PlayerMovement : MonoBehaviour
    {
        /// <summary>Nom du paramètre de l'Animator qui reçoit la vitesse (0 = arrêtée, 1 = marche).</summary>
        public const string DefaultSpeedParameter = "Speed";

        [Header("Touches")]
        [Tooltip("Déplacement. Les touches suivent leur place sur le clavier : la touche « w » d'un clavier QWERTY est la touche Z d'un clavier AZERTY.")]
        [SerializeField] private InputAction moveAction = new InputAction("Move", InputActionType.Value);

        [Header("Déplacement")]
        [Tooltip("Vitesse de marche, en mètres par seconde.")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 3.5f;

        [Tooltip("Vitesse gagnée ou perdue par seconde au démarrage et à l'arrêt (plus grand = plus vif).")]
        [SerializeField, Min(0.1f)] private float acceleration = 15f;

        [Tooltip("Vitesse à laquelle la sorcière se tourne vers sa direction de marche, en degrés par seconde.")]
        [SerializeField, Min(1f)] private float turnSpeed = 720f;

        [Tooltip("Gravité, en mètres par seconde au carré (négative = vers le bas).")]
        [SerializeField] private float gravity = -20f;

        [Tooltip("Caméra qui donne le sens « devant ». Si vide, on prend la caméra principale.")]
        [SerializeField] private Transform cameraTransform = null;

        [Header("Animation")]
        [Tooltip("Animator du modèle. Si vide, on cherche dans les enfants.")]
        [SerializeField] private Animator animator;

        [Tooltip("Nom du paramètre de vitesse dans l'Animator.")]
        [SerializeField] private string speedParameter = DefaultSpeedParameter;

        [Tooltip("Temps (en secondes) pour passer en douceur de l'animation de repos à celle de marche.")]
        [SerializeField, Min(0f)] private float animationDamping = 0.1f;

        // Petite vitesse vers le bas quand on est au sol, pour rester collé dans les descentes.
        private const float GroundedStickSpeed = -2f;

        private CharacterController controller;
        private Vector3 horizontalVelocity;
        private float verticalVelocity;
        private int speedHash;

        /// <summary>Vitesse actuelle au sol, en mètres par seconde.</summary>
        public float CurrentSpeed => horizontalVelocity.magnitude;

        // Appelé par Unity quand on ajoute le composant : met les touches par défaut.
        private void Reset()
        {
            AddDefaultBindings();
        }

        private void Awake()
        {
            controller = GetComponent<CharacterController>();
            if (animator == null)
            {
                animator = GetComponentInChildren<Animator>();
            }

            if (moveAction.bindings.Count == 0)
            {
                AddDefaultBindings();
            }

            speedHash = Animator.StringToHash(speedParameter);
        }

        private void OnEnable()
        {
            moveAction.Enable();
        }

        private void OnDisable()
        {
            moveAction.Disable();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector2 input = Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f);

            // "Devant" = là où regarde la caméra, mais à plat (sans regarder vers le ciel ou le sol).
            GetCameraAxes(out Vector3 forward, out Vector3 right);
            Vector3 wantedVelocity = (forward * input.y + right * input.x) * walkSpeed;
            horizontalVelocity = Vector3.MoveTowards(horizontalVelocity, wantedVelocity, acceleration * deltaTime);

            if (wantedVelocity.sqrMagnitude > 0.0001f)
            {
                Quaternion facing = Quaternion.LookRotation(wantedVelocity.normalized, Vector3.up);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, turnSpeed * deltaTime);
            }

            if (controller.isGrounded && verticalVelocity < 0f)
            {
                verticalVelocity = GroundedStickSpeed;
            }

            verticalVelocity += gravity * deltaTime;
            controller.Move((horizontalVelocity + Vector3.up * verticalVelocity) * deltaTime);

            if (animator != null && animator.runtimeAnimatorController != null)
            {
                animator.SetFloat(speedHash, horizontalVelocity.magnitude / walkSpeed, animationDamping, deltaTime);
            }
        }

        private void GetCameraAxes(out Vector3 forward, out Vector3 right)
        {
            Transform view = cameraTransform;
            if (view == null && Camera.main != null)
            {
                view = Camera.main.transform;
            }

            forward = view != null ? Vector3.ProjectOnPlane(view.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = view != null ? Vector3.ProjectOnPlane(view.up, Vector3.up) : Vector3.forward;
            }

            forward.Normalize();
            right = Vector3.Cross(Vector3.up, forward);
        }

        // Touches par défaut : ZQSD (position W A S D), les flèches et le stick gauche de la manette.
        private void AddDefaultBindings()
        {
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            moveAction.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow")
                .With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow")
                .With("Right", "<Keyboard>/rightArrow");
            moveAction.AddBinding("<Gamepad>/leftStick");
        }
    }
}
