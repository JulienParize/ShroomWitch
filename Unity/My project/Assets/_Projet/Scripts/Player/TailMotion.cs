using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Queue de chat vivante, sans animation faite à la main. La queue reste une seule courbe souple
    /// (pas un tentacule) qui ne se plie que de deux façons : sur le côté et vers le haut/bas.
    /// Elle se balance doucement, se relève quand la sorcière marche, et réagit avec un peu
    /// d'inertie aux démarrages, aux arrêts et aux virages. S'ajoute par-dessus les animations.
    /// À poser sur le joueur.
    /// </summary>
    public class TailMotion : MonoBehaviour
    {
        // Lissage de la vitesse mesurée du joueur, pour que l'accélération calculée ne tremble pas.
        private const float VelocitySmoothing = 10f;

        // Lissage du passage arrêt ↔ marche.
        private const float SpeedSmoothing = 5f;

        [Header("Os")]
        [Tooltip("Premier os de la queue (celui collé au corps). Si vide, on le cherche par son nom.")]
        [SerializeField] private Transform firstBone = null;

        [Tooltip("Début du nom du premier os de la queue, pour le trouver tout seul.")]
        [SerializeField] private string firstBoneName = "c_tail_00";

        [Tooltip("Début du nom des os suivants : la chaîne continue tant que l'enfant a un nom qui commence ainsi.")]
        [SerializeField] private string boneNamePrefix = "c_tail_";

        [Header("Souplesse")]
        [Tooltip("Part des courbures de côté prise par la base (X) et par le bout (Y) de la queue. Une queue de chat est plus raide à la base.")]
        [SerializeField] private Vector2 sideFlexibility = new Vector2(0.3f, 1f);

        [Tooltip("Part du relèvement prise par la base (X) et par le bout (Y) : un chat lève la queue surtout depuis la base.")]
        [SerializeField] private Vector2 liftFlexibility = new Vector2(1f, 0.25f);

        [Header("Balancement")]
        [Tooltip("Amplitude du balancement de toute la queue, en degrés, à l'arrêt (X) et en marche (Y).")]
        [SerializeField] private Vector2 swayTotalAngle = new Vector2(20f, 12f);

        [Tooltip("Nombre d'allers-retours par seconde, à l'arrêt (X) et en marche (Y).")]
        [SerializeField] private Vector2 swayRate = new Vector2(0.3f, 0.7f);

        [Tooltip("Retard de la vague d'un os à l'autre, en radians : un peu = jolie courbe en S, beaucoup = serpent.")]
        [SerializeField, Range(0f, 0.5f)] private float swayDelay = 0.12f;

        [Header("Port de queue")]
        [Tooltip("Relèvement de toute la queue, en degrés, à l'arrêt (X) et en marche (Y). Négatif = vers le bas.")]
        [SerializeField] private Vector2 liftTotalAngle = new Vector2(0f, 25f);

        [Tooltip("Vitesse (en m/s) considérée comme « en marche » à 100 %.")]
        [SerializeField, Min(0.1f)] private float walkSpeed = 3.5f;

        [Header("Inertie")]
        [Tooltip("Courbure de côté pendant un virage : degrés par degré/seconde de rotation du joueur.")]
        [SerializeField, Min(0f)] private float turnInfluence = 0.08f;

        [Tooltip("Courbure due aux démarrages et aux arrêts : degrés par m/s² d'accélération.")]
        [SerializeField, Min(0f)] private float accelerationInfluence = 2f;

        [Tooltip("Courbure maximale due à l'inertie, en degrés, pour toute la queue.")]
        [SerializeField, Range(0f, 90f)] private float maxInertiaAngle = 35f;

        [Tooltip("Vitesse de réaction de la queue, en oscillations par seconde (plus grand = plus vif).")]
        [SerializeField, Min(0.1f)] private float springFrequency = 1.8f;

        [Tooltip("Amortissement du rebond : 0 = rebondit longtemps, 1 = revient sans rebondir.")]
        [SerializeField, Range(0f, 1f)] private float springDamping = 0.45f;

        [Header("Humeur")]
        [Tooltip("0 = calme, 1 = agitée (la queue fouette vite et fort, comme un chat énervé). Réglable par d'autres scripts.")]
        [SerializeField, Range(0f, 1f)] private float agitation = 0f;

        [Tooltip("À agitation maximale : balancement multiplié par X, fréquence multipliée par Y.")]
        [SerializeField] private Vector2 agitationBoost = new Vector2(2f, 3f);

        private readonly List<Transform> bones = new List<Transform>();
        private float[] sideWeights;
        private float[] liftWeights;
        private Quaternion[] baseRotations;
        private Quaternion[] appliedRotations;
        private bool initialized;

        private Vector3 previousPosition;
        private float previousYaw;
        private Vector3 smoothedVelocity;
        private Vector3 previousVelocity;
        private float speed01;
        private float swayPhase;

        // Courbure due à l'inertie (degrés) : x = sur le côté, y = vers le haut, avec sa vitesse de ressort.
        private Vector2 inertiaBend;
        private Vector2 inertiaBendVelocity;

        /// <summary>0 = calme, 1 = agitée.</summary>
        public float Agitation
        {
            get => agitation;
            set => agitation = Mathf.Clamp01(value);
        }

        private void Start()
        {
            if (firstBone == null)
            {
                firstBone = FindFirstBone();
            }

            BuildChain();
            if (bones.Count < 2)
            {
                Debug.LogWarning($"TailMotion : pas de queue trouvée (os « {firstBoneName} ») sous {name}.", this);
                enabled = false;
                return;
            }

            int count = bones.Count - 1;
            baseRotations = new Quaternion[count];
            appliedRotations = new Quaternion[count];
            sideWeights = Distribute(count, sideFlexibility);
            liftWeights = Distribute(count, liftFlexibility);
            previousPosition = transform.position;
            previousYaw = transform.eulerAngles.y;
        }

        private Transform FindFirstBone()
        {
            foreach (Transform candidate in GetComponentsInChildren<Transform>(true))
            {
                if (candidate.name.StartsWith(firstBoneName))
                {
                    return candidate;
                }
            }

            return null;
        }

        // La chaîne : le premier os, puis à chaque fois l'enfant dont le nom commence par le préfixe.
        private void BuildChain()
        {
            bones.Clear();
            Transform bone = firstBone;
            while (bone != null)
            {
                bones.Add(bone);
                Transform next = null;
                foreach (Transform child in bone)
                {
                    if (child.name.StartsWith(boneNamePrefix))
                    {
                        next = child;
                        break;
                    }
                }

                bone = next;
            }
        }

        // Répartit un angle total entre les os : de "flexibility.x" à la base à "flexibility.y" au bout, total = 1.
        private static float[] Distribute(int count, Vector2 flexibility)
        {
            var weights = new float[count];
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                float along = count > 1 ? (float)i / (count - 1) : 0f;
                weights[i] = Mathf.Max(0f, Mathf.Lerp(flexibility.x, flexibility.y, along));
                sum += weights[i];
            }

            for (int i = 0; i < count; i++)
            {
                weights[i] = sum > 0f ? weights[i] / sum : 1f / count;
            }

            return weights;
        }

        // Après les animations de l'image : on part de la pose animée et on courbe la queue par-dessus.
        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
            {
                return;
            }

            UpdateInertia(deltaTime);
            RestoreBasePose();

            float frequency = Mathf.Lerp(swayRate.x, swayRate.y, speed01) * Mathf.Lerp(1f, agitationBoost.y, agitation);
            swayPhase += frequency * Mathf.PI * 2f * deltaTime;
            float swayTotal = Mathf.Lerp(swayTotalAngle.x, swayTotalAngle.y, speed01) * Mathf.Lerp(1f, agitationBoost.x, agitation);
            float liftTotal = Mathf.Lerp(liftTotalAngle.x, liftTotalAngle.y, speed01) + inertiaBend.y;
            float sideTotal = inertiaBend.x;
            Vector3 right = transform.right;

            for (int i = 0; i < bones.Count - 1; i++)
            {
                Transform bone = bones[i];
                Vector3 direction = bones[i + 1].position - bone.position;
                if (direction.sqrMagnitude < 1e-10f)
                {
                    continue;
                }

                // Axe "de côté" : perpendiculaire à l'os et à la droite du joueur (marche pour une queue
                // tendue en arrière comme pour une queue qui pend).
                Vector3 sideAxis = Vector3.Cross(right, direction.normalized);
                sideAxis = sideAxis.sqrMagnitude > 1e-6f ? sideAxis.normalized : transform.up;

                float side = (swayTotal * Mathf.Sin(swayPhase - i * swayDelay) + sideTotal) * sideWeights[i];
                float up = liftTotal * liftWeights[i];
                bone.rotation = Quaternion.AngleAxis(side, sideAxis) * Quaternion.AngleAxis(up, right) * bone.rotation;
                appliedRotations[i] = bone.localRotation;
            }

            initialized = true;
        }

        // Mouvement du joueur → courbure voulue (virages et accélérations seulement), suivie par un ressort amorti.
        private void UpdateInertia(float deltaTime)
        {
            Vector3 velocity = (transform.position - previousPosition) / deltaTime;
            previousPosition = transform.position;
            velocity.y = 0f;
            smoothedVelocity = Vector3.Lerp(smoothedVelocity, velocity, 1f - Mathf.Exp(-VelocitySmoothing * deltaTime));

            Vector3 acceleration = transform.InverseTransformDirection((smoothedVelocity - previousVelocity) / deltaTime);
            previousVelocity = smoothedVelocity;

            float yaw = transform.eulerAngles.y;
            float turnRate = Mathf.DeltaAngle(previousYaw, yaw) / deltaTime;
            previousYaw = yaw;

            float wantedSpeed = Mathf.Clamp01(smoothedVelocity.magnitude / walkSpeed);
            speed01 = Mathf.Lerp(speed01, wantedSpeed, 1f - Mathf.Exp(-SpeedSmoothing * deltaTime));

            if (!initialized)
            {
                return;
            }

            // En tournant, la queue traîne du côté opposé ; en accélérant elle s'abaisse, en freinant elle se relève.
            var wanted = new Vector2(
                -turnRate * turnInfluence - acceleration.x * accelerationInfluence,
                -acceleration.z * accelerationInfluence);
            wanted = Vector2.ClampMagnitude(wanted, maxInertiaAngle);

            float omega = springFrequency * Mathf.PI * 2f;
            Vector2 force = (wanted - inertiaBend) * (omega * omega) - inertiaBendVelocity * (2f * springDamping * omega);
            inertiaBendVelocity += force * deltaTime;
            inertiaBend += inertiaBendVelocity * deltaTime;
        }

        // Si l'animation n'a pas touché un os cette image, il a gardé notre rotation de l'image d'avant :
        // on le remet à sa pose de base, sinon la courbure s'accumulerait et la queue s'enroulerait.
        private void RestoreBasePose()
        {
            for (int i = 0; i < bones.Count - 1; i++)
            {
                Quaternion current = bones[i].localRotation;
                if (!initialized || current != appliedRotations[i])
                {
                    baseRotations[i] = current;
                }

                bones[i].localRotation = baseRotations[i];
            }
        }
    }
}
