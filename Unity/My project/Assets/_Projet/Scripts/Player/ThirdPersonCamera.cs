using UnityEngine;
using UnityEngine.InputSystem;

namespace ShroomWitch
{
    /// <summary>
    /// À poser sur la caméra. Suit la sorcière par derrière ; la souris (ou le stick droit)
    /// fait tourner la caméra autour d'elle. La caméra se rapproche si un mur ou le sol la gêne.
    /// Échap libère le curseur de la souris, un clic le reprend.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        [Header("Cible")]
        [Tooltip("Le personnage à suivre.")]
        [SerializeField] private Transform target;

        [Tooltip("Point visé, par rapport aux pieds du personnage (en mètres) : à peu près la hauteur des épaules.")]
        [SerializeField] private Vector3 targetOffset = new Vector3(0f, 1.4f, 0f);

        [Header("Commandes")]
        [SerializeField] private InputAction mouseLookAction = new InputAction("MouseLook", InputActionType.Value, "<Mouse>/delta");
        [SerializeField] private InputAction stickLookAction = new InputAction("StickLook", InputActionType.Value, "<Gamepad>/rightStick");

        [Tooltip("Degrés tournés par pixel de souris.")]
        [SerializeField, Min(0.001f)] private float mouseSensitivity = 0.12f;

        [Tooltip("Degrés tournés par seconde avec le stick poussé à fond.")]
        [SerializeField, Min(1f)] private float stickSpeed = 180f;

        [Tooltip("Inverser le haut et le bas.")]
        [SerializeField] private bool invertY = false;

        [Header("Position")]
        [Tooltip("Distance entre la caméra et le point visé, en mètres.")]
        [SerializeField, Min(0.5f)] private float distance = 5f;

        [Tooltip("Angle vers le bas (X) et vers le haut (Y) maximal, en degrés.")]
        [SerializeField] private Vector2 pitchLimits = new Vector2(-30f, 70f);

        [Tooltip("Angle de départ (en degrés, positif = caméra au-dessus).")]
        [SerializeField] private float startPitch = 15f;

        [Tooltip("Rapidité avec laquelle la caméra rattrape le personnage (plus grand = plus collé).")]
        [SerializeField, Min(0.1f)] private float followSharpness = 15f;

        [Header("Collisions")]
        [Tooltip("Ce qui peut gêner la caméra (le sol, les murs…).")]
        [SerializeField] private LayerMask collisionMask = ~0;

        [Tooltip("Rayon de la petite sphère qui teste les obstacles, en mètres.")]
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.25f;

        [Tooltip("Distance minimale à la cible quand un obstacle oblige la caméra à se rapprocher.")]
        [SerializeField, Min(0f)] private float minDistance = 0.6f;

        [Header("Curseur")]
        [Tooltip("Cacher et bloquer le curseur pendant le jeu (Échap pour le libérer, clic pour le reprendre).")]
        [SerializeField] private bool lockCursor = true;

        [SerializeField] private InputAction unlockCursorAction = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
        [SerializeField] private InputAction lockCursorAction = new InputAction("LockCursor", InputActionType.Button, "<Mouse>/leftButton");

        private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];

        private float yaw;
        private float pitch;
        private Vector3 smoothedPivot;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void OnEnable()
        {
            mouseLookAction.Enable();
            stickLookAction.Enable();
            unlockCursorAction.Enable();
            lockCursorAction.Enable();
            SnapBehindTarget();
            if (lockCursor && Application.isPlaying)
            {
                SetCursorLocked(true);
            }
        }

        private void OnDisable()
        {
            mouseLookAction.Disable();
            stickLookAction.Disable();
            unlockCursorAction.Disable();
            lockCursorAction.Disable();
            if (lockCursor)
            {
                SetCursorLocked(false);
            }
        }

        /// <summary>Place tout de suite la caméra derrière la cible, sans glissement.</summary>
        public void SnapBehindTarget()
        {
            if (target == null)
            {
                return;
            }

            yaw = target.eulerAngles.y;
            pitch = startPitch;
            smoothedPivot = target.position + targetOffset;
            PlaceCamera(distance);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            UpdateCursor();
            ReadLookInput();

            // Le point visé suit la cible en douceur (sans à-coups quand elle accélère).
            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            smoothedPivot = Vector3.Lerp(smoothedPivot, target.position + targetOffset, blend);

            PlaceCamera(ClearDistance());
        }

        private void UpdateCursor()
        {
            if (!lockCursor)
            {
                return;
            }

            if (unlockCursorAction.WasPressedThisFrame())
            {
                SetCursorLocked(false);
            }
            else if (lockCursorAction.WasPressedThisFrame())
            {
                SetCursorLocked(true);
            }
        }

        private void ReadLookInput()
        {
            // Curseur libéré : la souris sert à cliquer ailleurs, elle ne tourne pas la caméra.
            Vector2 look = Vector2.zero;
            if (!lockCursor || Cursor.lockState == CursorLockMode.Locked)
            {
                look += mouseLookAction.ReadValue<Vector2>() * mouseSensitivity;
            }

            look += stickLookAction.ReadValue<Vector2>() * (stickSpeed * Time.deltaTime);

            yaw += look.x;
            pitch += (invertY ? look.y : -look.y);
            pitch = Mathf.Clamp(pitch, pitchLimits.x, pitchLimits.y);
        }

        // Distance possible sans traverser un obstacle (on ignore le personnage lui-même).
        private float ClearDistance()
        {
            Vector3 backward = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            int count = Physics.SphereCastNonAlloc(smoothedPivot, collisionRadius, backward, HitBuffer, distance,
                collisionMask, QueryTriggerInteraction.Ignore);

            float clear = distance;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = HitBuffer[i];
                if (hit.transform.IsChildOf(target) || hit.distance <= 0f)
                {
                    continue;
                }

                clear = Mathf.Min(clear, hit.distance);
            }

            return Mathf.Max(minDistance, clear);
        }

        private void PlaceCamera(float currentDistance)
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(smoothedPivot + rotation * Vector3.back * currentDistance, rotation);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
