using UnityEngine;
using UnityEngine.InputSystem;

namespace ShroomWitch
{
    /// <summary>
    /// À poser sur la caméra. Suit la sorcière par derrière avec un léger retard ;
    /// la souris (ou le stick droit) fait tourner la caméra autour d'elle, la molette zoome.
    /// La caméra se rapproche aussitôt si un mur ou le sol la gêne, puis repart en douceur.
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
        [SerializeField] private InputAction zoomAction = new InputAction("Zoom", InputActionType.Value, "<Mouse>/scroll/y");

        [Tooltip("Degrés tournés par pixel de souris.")]
        [SerializeField, Min(0.001f)] private float mouseSensitivity = 0.12f;

        [Tooltip("Degrés tournés par seconde avec le stick poussé à fond.")]
        [SerializeField, Min(1f)] private float stickSpeed = 180f;

        [Tooltip("Inverser le haut et le bas.")]
        [SerializeField] private bool invertY = false;

        [Header("Position")]
        [Tooltip("Distance de départ entre la caméra et le point visé, en mètres.")]
        [SerializeField, Min(0.5f)] private float distance = 5f;

        [Tooltip("Angle vers le bas (X) et vers le haut (Y) maximal, en degrés.")]
        [SerializeField] private Vector2 pitchLimits = new Vector2(-30f, 70f);

        [Tooltip("Angle de départ (en degrés, positif = caméra au-dessus).")]
        [SerializeField] private float startPitch = 15f;

        [Header("Retard (douceur)")]
        [Tooltip("Temps (en secondes) que met la caméra à rattraper le personnage. 0 = collée, 0,3 = retard bien visible.")]
        [SerializeField, Min(0f)] private float followLag = 0.2f;

        [Tooltip("Temps (en secondes) que met la caméra à finir de tourner après un mouvement de souris. 0 = immédiat.")]
        [SerializeField, Min(0f)] private float rotationLag = 0.06f;

        [Header("Zoom (molette)")]
        [Tooltip("Distance la plus proche (X) et la plus lointaine (Y) qu'on peut atteindre avec la molette, en mètres.")]
        [SerializeField] private Vector2 zoomRange = new Vector2(1.5f, 12f);

        [Tooltip("Mètres gagnés ou perdus à chaque cran de molette.")]
        [SerializeField, Min(0.05f)] private float zoomStep = 1f;

        [Tooltip("Temps (en secondes) pour arriver en douceur à la nouvelle distance de zoom.")]
        [SerializeField, Min(0f)] private float zoomLag = 0.15f;

        [Header("Collisions")]
        [Tooltip("Ce qui peut gêner la caméra (le sol, les murs…).")]
        [SerializeField] private LayerMask collisionMask = ~0;

        [Tooltip("Rayon de la petite sphère qui teste les obstacles, en mètres.")]
        [SerializeField, Min(0.01f)] private float collisionRadius = 0.25f;

        [Tooltip("Distance minimale à la cible quand un obstacle oblige la caméra à se rapprocher.")]
        [SerializeField, Min(0f)] private float minDistance = 0.6f;

        [Tooltip("Temps (en secondes) pour repartir en arrière une fois l'obstacle passé.")]
        [SerializeField, Min(0f)] private float obstacleReleaseLag = 0.3f;

        [Header("Curseur")]
        [Tooltip("Cacher et bloquer le curseur pendant le jeu (Échap pour le libérer, clic pour le reprendre).")]
        [SerializeField] private bool lockCursor = true;

        [SerializeField] private InputAction unlockCursorAction = new InputAction("UnlockCursor", InputActionType.Button, "<Keyboard>/escape");
        [SerializeField] private InputAction lockCursorAction = new InputAction("LockCursor", InputActionType.Button, "<Mouse>/leftButton");

        private static readonly RaycastHit[] HitBuffer = new RaycastHit[16];

        // Angles voulus (suivent la souris tout de suite) et angles affichés (les rattrapent en douceur).
        private float wantedYaw;
        private float wantedPitch;
        private float yaw;
        private float pitch;
        private float yawVelocity;
        private float pitchVelocity;

        // Point suivi, avec son retard.
        private Vector3 smoothedPivot;
        private Vector3 pivotVelocity;

        // Distance choisie à la molette, distance de zoom lissée, puis distance réelle (après obstacles).
        private float wantedDistance;
        private float zoomDistance;
        private float zoomVelocity;
        private float shownDistance;
        private float shownDistanceVelocity;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        private void OnEnable()
        {
            mouseLookAction.Enable();
            stickLookAction.Enable();
            zoomAction.Enable();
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
            zoomAction.Disable();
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

            wantedYaw = yaw = target.eulerAngles.y;
            wantedPitch = pitch = startPitch;
            yawVelocity = pitchVelocity = 0f;
            smoothedPivot = target.position + targetOffset;
            pivotVelocity = Vector3.zero;
            wantedDistance = zoomDistance = shownDistance = Mathf.Clamp(distance, zoomRange.x, zoomRange.y);
            zoomVelocity = shownDistanceVelocity = 0f;
            PlaceCamera();
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            UpdateCursor();
            ReadLookInput(deltaTime);
            ReadZoomInput();

            // Rotation : les angles affichés rattrapent les angles voulus.
            yaw = Mathf.SmoothDampAngle(yaw, wantedYaw, ref yawVelocity, rotationLag, Mathf.Infinity, deltaTime);
            pitch = Mathf.SmoothDamp(pitch, wantedPitch, ref pitchVelocity, rotationLag, Mathf.Infinity, deltaTime);

            // Le point suivi rattrape le personnage avec un léger retard.
            smoothedPivot = Vector3.SmoothDamp(smoothedPivot, target.position + targetOffset, ref pivotVelocity,
                followLag, Mathf.Infinity, deltaTime);

            // Zoom lissé, puis obstacles : on se rapproche tout de suite, on repart en douceur.
            zoomDistance = Mathf.SmoothDamp(zoomDistance, wantedDistance, ref zoomVelocity, zoomLag, Mathf.Infinity, deltaTime);
            float clear = ClearDistance(zoomDistance);
            if (clear < shownDistance)
            {
                shownDistance = clear;
                shownDistanceVelocity = 0f;
            }
            else
            {
                shownDistance = Mathf.SmoothDamp(shownDistance, clear, ref shownDistanceVelocity, obstacleReleaseLag,
                    Mathf.Infinity, deltaTime);
            }

            PlaceCamera();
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

        private bool MouseControlsCamera => !lockCursor || Cursor.lockState == CursorLockMode.Locked;

        private void ReadLookInput(float deltaTime)
        {
            // Curseur libéré : la souris sert à cliquer ailleurs, elle ne tourne pas la caméra.
            Vector2 look = Vector2.zero;
            if (MouseControlsCamera)
            {
                look += mouseLookAction.ReadValue<Vector2>() * mouseSensitivity;
            }

            look += stickLookAction.ReadValue<Vector2>() * (stickSpeed * deltaTime);

            wantedYaw += look.x;
            wantedPitch += invertY ? look.y : -look.y;
            wantedPitch = Mathf.Clamp(wantedPitch, pitchLimits.x, pitchLimits.y);
        }

        // Un cran de molette vers l'avant rapproche, vers l'arrière éloigne.
        private void ReadZoomInput()
        {
            if (!MouseControlsCamera)
            {
                return;
            }

            float scroll = zoomAction.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.01f)
            {
                wantedDistance = Mathf.Clamp(wantedDistance - Mathf.Sign(scroll) * zoomStep, zoomRange.x, zoomRange.y);
            }
        }

        // Distance possible sans traverser un obstacle (on ignore le personnage lui-même).
        private float ClearDistance(float wanted)
        {
            Vector3 backward = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            int count = Physics.SphereCastNonAlloc(smoothedPivot, collisionRadius, backward, HitBuffer, wanted,
                collisionMask, QueryTriggerInteraction.Ignore);

            float clear = wanted;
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

        private void PlaceCamera()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(smoothedPivot + rotation * Vector3.back * shownDistance, rotation);
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
