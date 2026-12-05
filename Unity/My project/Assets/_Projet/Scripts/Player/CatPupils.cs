using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Ajoute des pupilles fines de chat sur l'objet des yeux (un seul objet qui contient les deux yeux).
    /// Chaque pupille est "peinte" sur la vraie surface de son œil et glisse dessus pour regarder
    /// devant, vers une cible (ennemi, objet…) ou vers un point. À poser sur le joueur.
    /// </summary>
    public class CatPupils : MonoBehaviour
    {
        private const int EyeCount = 2;

        // Nombre de points autour d'une pupille : assez pour une jolie fente pointue.
        private const int OutlinePoints = 20;

        // Nombre d'anneaux entre le centre et le contour : plus il y en a, mieux la pupille épouse l'œil.
        private const int Rings = 5;

        // Numéro du point "i" de l'anneau "ring" (le point 0 est le centre).
        private static int RingVertex(int ring, int i) => 1 + ring * OutlinePoints + i;

        [Header("Yeux")]
        [Tooltip("Le rendu des yeux. Si vide, on cherche dans les enfants un objet dont le nom commence par le texte ci-dessous.")]
        [SerializeField] private Renderer eyes = null;

        [Tooltip("Début du nom de l'objet des yeux, pour le trouver tout seul.")]
        [SerializeField] private string eyesObjectName = "Yeux";

        [Tooltip("Clignement des yeux : les pupilles sont cachées quand les paupières sont fermées. Si vide, on le cherche sur le joueur.")]
        [SerializeField] private EyeBlink eyeBlink = null;

        [Header("Forme")]
        [Tooltip("Hauteur de la pupille, par rapport à la hauteur de l'œil.")]
        [SerializeField, Range(0.1f, 1f)] private float pupilHeightRatio = 0.647f;

        [Tooltip("Largeur de la pupille par rapport à la hauteur de l'œil : fente fine (X) et pupille dilatée (Y).")]
        [SerializeField] private Vector2 widthRatio = new Vector2(0.07f, 0.35f);

        [Tooltip("0 = fente fine, 1 = pupille bien ronde (dilatée, comme dans le noir ou quand on est surpris).")]
        [SerializeField, Range(0f, 1f)] private float pupilDilation = 0.468f;

        [Tooltip("Rapidité avec laquelle la pupille s'élargit ou s'affine.")]
        [SerializeField, Min(0.1f)] private float dilationSharpness = 6f;

        [Tooltip("Décollement de la pupille au-dessus de l'œil, par rapport à la hauteur de l'œil (évite qu'elle clignote dans la surface).")]
        [SerializeField, Range(0f, 0.1f)] private float surfaceLiftRatio = 0.04f;

        [Tooltip("Matériau des pupilles. Si vide, on copie celui des yeux en noir.")]
        [SerializeField] private Material material = null;

        [Tooltip("Couleur des pupilles quand le matériau est créé tout seul.")]
        [SerializeField] private Color color = new Color(0.03f, 0.02f, 0.02f);

        [Header("Placement")]
        [Tooltip("Décale les pupilles au repos, en degrés. X : vers le nez (positif = plus rapprochées, négatif = plus écartées). Y : vers le haut (positif) ou le bas (négatif).")]
        [SerializeField] private Vector2 pupilRestOffset = new Vector2(30f, 0f);

        [Header("Regard")]
        [Tooltip("Cible à regarder (ennemi, objet…). Vide : la sorcière regarde devant elle.")]
        [SerializeField] private Transform lookTarget = null;

        [Tooltip("Angle maximal (en degrés) entre le regard et l'avant de la sorcière : les pupilles ne sortent jamais de l'œil.")]
        [SerializeField, Range(0f, 80f)] private float maxAngle = 30f;

        [Tooltip("Rapidité avec laquelle les pupilles suivent le regard (plus grand = plus vif).")]
        [SerializeField, Min(0.1f)] private float lookSharpness = 14f;

        [Tooltip("Petits mouvements au hasard des yeux, en degrés (0 = aucun).")]
        [SerializeField, Range(0f, 10f)] private float saccadeMaxAngle = 0f;

        [Tooltip("Temps minimal (X) et maximal (Y) entre deux petits mouvements, en secondes.")]
        [SerializeField] private Vector2 saccadeInterval = new Vector2(0.6f, 2.5f);

        private SkinnedMeshRenderer skinnedEyes;
        private Mesh bakedEyes;
        private readonly List<Vector3> eyeVertices = new List<Vector3>();
        private int[] eyeTriangles;
        private readonly List<int>[] trianglesOfEye = { new List<int>(), new List<int>() };
        private readonly List<int>[] verticesOfEye = { new List<int>(), new List<int>() };

        private readonly Transform[] pupils = new Transform[EyeCount];
        private readonly Mesh[] pupilMeshes = new Mesh[EyeCount];
        private readonly MeshRenderer[] pupilRenderers = new MeshRenderer[EyeCount];
        private readonly Vector3[] lookDirections = new Vector3[EyeCount];
        private readonly List<Vector3> pupilVertices = new List<Vector3>();
        private int[] frontFacingTriangles;
        private int[] backFacingTriangles;
        private Material createdMaterial;

        private bool hasLookPoint;
        private Vector3 lookPoint;
        private float currentDilation;
        private Quaternion saccade = Quaternion.identity;
        private float nextSaccadeTime;

        /// <summary>Cible regardée (null = devant).</summary>
        public Transform LookTarget
        {
            get => lookTarget;
            set
            {
                lookTarget = value;
                hasLookPoint = false;
            }
        }

        /// <summary>0 = fente fine, 1 = pupille ronde.</summary>
        public float Dilation
        {
            get => pupilDilation;
            set => pupilDilation = Mathf.Clamp01(value);
        }

        /// <summary>Regarde un point du monde (jusqu'au prochain LookAhead ou LookTarget).</summary>
        public void LookAt(Vector3 point)
        {
            lookTarget = null;
            lookPoint = point;
            hasLookPoint = true;
        }

        /// <summary>Regarde de nouveau droit devant.</summary>
        public void LookAhead()
        {
            lookTarget = null;
            hasLookPoint = false;
        }

        private void Start()
        {
            if (eyes == null)
            {
                eyes = FindEyes();
            }

            if (eyeBlink == null)
            {
                eyeBlink = GetComponentInChildren<EyeBlink>();
            }

            if (eyes == null || !ReadEyeVertices() || !SplitEyes())
            {
                Debug.LogWarning($"CatPupils : impossible de trouver les deux yeux (objet « {eyesObjectName} ») sous {name}.", this);
                enabled = false;
                return;
            }

            currentDilation = pupilDilation;
            CreatePupils();
            for (int eye = 0; eye < EyeCount; eye++)
            {
                lookDirections[eye] = transform.forward;
            }
        }

        private void OnDestroy()
        {
            if (createdMaterial != null)
            {
                Destroy(createdMaterial);
            }

            if (bakedEyes != null)
            {
                Destroy(bakedEyes);
            }
        }

        // Après les animations : les yeux sont à leur place définitive pour cette image.
        private void LateUpdate()
        {
            if (!ReadEyeVertices())
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            UpdateSaccade();
            currentDilation = Mathf.Lerp(currentDilation, pupilDilation, 1f - Mathf.Exp(-dilationSharpness * deltaTime));
            bool eyesClosed = eyeBlink != null && eyeBlink.isActiveAndEnabled && eyeBlink.IsClosed;

            for (int eye = 0; eye < EyeCount; eye++)
            {
                pupilRenderers[eye].enabled = !eyesClosed;
                UpdatePupil(eye, deltaTime);
            }
        }

        private Renderer FindEyes()
        {
            foreach (Renderer candidate in GetComponentsInChildren<Renderer>(true))
            {
                if (candidate.name.StartsWith(eyesObjectName))
                {
                    return candidate;
                }
            }

            return null;
        }

        // Position actuelle (dans le monde) de chaque point des yeux, animation comprise.
        private bool ReadEyeVertices()
        {
            if (eyes is SkinnedMeshRenderer skinned)
            {
                skinnedEyes = skinned;
                if (bakedEyes == null)
                {
                    bakedEyes = new Mesh { name = "Yeux (calcul des pupilles)" };
                }

                // Le maillage "cuit" est à l'échelle du monde, tourné et placé comme l'objet des yeux.
                skinnedEyes.BakeMesh(bakedEyes);
                bakedEyes.GetVertices(eyeVertices);
                Matrix4x4 toWorld = Matrix4x4.TRS(eyes.transform.position, eyes.transform.rotation, Vector3.one);
                ToWorld(toWorld);
                // Les triangles sont lus sur la copie cuite : elle est toujours lisible,
                // même si l'option Read/Write du FBX n'est pas cochée.
                if (eyeTriangles == null)
                {
                    eyeTriangles = bakedEyes.triangles;
                }
            }
            else
            {
                // Yeux non animés : il faut cocher Read/Write dans l'onglet Model du FBX pour pouvoir les lire.
                var filter = eyes.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !filter.sharedMesh.isReadable)
                {
                    return false;
                }

                filter.sharedMesh.GetVertices(eyeVertices);
                ToWorld(eyes.transform.localToWorldMatrix);
                if (eyeTriangles == null)
                {
                    eyeTriangles = filter.sharedMesh.triangles;
                }
            }

            return eyeTriangles != null && eyeVertices.Count > 0;
        }

        private void ToWorld(Matrix4x4 toWorld)
        {
            for (int i = 0; i < eyeVertices.Count; i++)
            {
                eyeVertices[i] = toWorld.MultiplyPoint3x4(eyeVertices[i]);
            }
        }

        // Sépare les points des deux yeux : ceux du côté du point le plus éloigné du centre, et les autres.
        private bool SplitEyes()
        {
            Vector3 center = Vector3.zero;
            foreach (Vector3 vertex in eyeVertices)
            {
                center += vertex;
            }

            center /= eyeVertices.Count;

            Vector3 farthest = center;
            foreach (Vector3 vertex in eyeVertices)
            {
                if ((vertex - center).sqrMagnitude > (farthest - center).sqrMagnitude)
                {
                    farthest = vertex;
                }
            }

            Vector3 axis = farthest - center;
            var eyeOfVertex = new int[eyeVertices.Count];
            for (int i = 0; i < eyeVertices.Count; i++)
            {
                eyeOfVertex[i] = Vector3.Dot(eyeVertices[i] - center, axis) >= 0f ? 0 : 1;
                verticesOfEye[eyeOfVertex[i]].Add(i);
            }

            for (int i = 0; i < eyeTriangles.Length; i += 3)
            {
                int eye = eyeOfVertex[eyeTriangles[i]];
                if (eyeOfVertex[eyeTriangles[i + 1]] == eye && eyeOfVertex[eyeTriangles[i + 2]] == eye)
                {
                    trianglesOfEye[eye].Add(i);
                }
            }

            return trianglesOfEye[0].Count > 0 && trianglesOfEye[1].Count > 0;
        }

        private void CreatePupils()
        {
            Material pupilMaterial = material;
            if (pupilMaterial == null)
            {
                createdMaterial = new Material(eyes.sharedMaterial) { name = "Pupilles", color = color, mainTexture = null };
                if (createdMaterial.HasProperty("_Smoothness")) createdMaterial.SetFloat("_Smoothness", 0.9f);
                pupilMaterial = createdMaterial;
            }

            // Le centre (point 0), puis des anneaux de plus en plus grands jusqu'au contour :
            // de petits triangles qui collent à la courbe de l'œil au lieu de passer dessous.
            var front = new List<int>();
            for (int ring = 0; ring < Rings; ring++)
            {
                for (int i = 0; i < OutlinePoints; i++)
                {
                    int next = (i + 1) % OutlinePoints;
                    int outerCurrent = RingVertex(ring, i);
                    int outerNext = RingVertex(ring, next);
                    if (ring == 0)
                    {
                        front.AddRange(new[] { 0, outerCurrent, outerNext });
                        continue;
                    }

                    int innerCurrent = RingVertex(ring - 1, i);
                    int innerNext = RingVertex(ring - 1, next);
                    front.AddRange(new[] { innerCurrent, outerCurrent, outerNext, innerCurrent, outerNext, innerNext });
                }
            }

            frontFacingTriangles = front.ToArray();
            backFacingTriangles = new int[frontFacingTriangles.Length];
            for (int i = 0; i < frontFacingTriangles.Length; i += 3)
            {
                backFacingTriangles[i] = frontFacingTriangles[i];
                backFacingTriangles[i + 1] = frontFacingTriangles[i + 2];
                backFacingTriangles[i + 2] = frontFacingTriangles[i + 1];
            }

            for (int eye = 0; eye < EyeCount; eye++)
            {
                var pupil = new GameObject($"Pupille {eye + 1}", typeof(MeshFilter), typeof(MeshRenderer));
                pupil.transform.SetParent(eyes.transform, false);
                pupilMeshes[eye] = new Mesh { name = pupil.name };
                pupilMeshes[eye].MarkDynamic();
                pupil.GetComponent<MeshFilter>().sharedMesh = pupilMeshes[eye];
                pupilRenderers[eye] = pupil.GetComponent<MeshRenderer>();
                pupilRenderers[eye].sharedMaterial = pupilMaterial;
                pupilRenderers[eye].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                pupils[eye] = pupil.transform;
            }
        }

        // De temps en temps, le regard bouge un tout petit peu, comme de vrais yeux.
        private void UpdateSaccade()
        {
            if (saccadeMaxAngle <= 0f || Time.time < nextSaccadeTime)
            {
                return;
            }

            Vector2 offset = Random.insideUnitCircle * saccadeMaxAngle;
            saccade = Quaternion.Euler(offset.y, offset.x, 0f);
            nextSaccadeTime = Time.time + Random.Range(saccadeInterval.x, saccadeInterval.y);
        }

        private void UpdatePupil(int eye, float deltaTime)
        {
            Vector3 center = EyeCenter(eye);
            Vector3 up = transform.up;
            Vector3 forward = RestDirection(eye, center, transform.forward, up);

            // Direction voulue, petits mouvements compris, sans dépasser l'angle maximal.
            Vector3 wanted = forward;
            if (lookTarget != null)
            {
                wanted = lookTarget.position - center;
            }
            else if (hasLookPoint)
            {
                wanted = lookPoint - center;
            }

            wanted = transform.rotation * saccade * Quaternion.Inverse(transform.rotation) * wanted.normalized;
            wanted = Vector3.RotateTowards(forward, wanted, maxAngle * Mathf.Deg2Rad, 0f);
            lookDirections[eye] = Vector3.Slerp(lookDirections[eye], wanted, 1f - Mathf.Exp(-lookSharpness * deltaTime)).normalized;

            // Le centre de la pupille : là où le regard, parti du centre de l'œil, traverse sa surface.
            if (!RaycastEye(eye, center, center, lookDirections[eye], out Vector3 point, out Vector3 normal))
            {
                return;
            }

            float eyeHeight = EyeHeight(eye, up);
            float halfHeight = eyeHeight * pupilHeightRatio * 0.5f;
            float halfWidth = eyeHeight * Mathf.Lerp(widthRatio.x, widthRatio.y, currentDilation) * 0.5f;
            float lift = eyeHeight * surfaceLiftRatio;
            Vector3 pupilUp = Vector3.ProjectOnPlane(up, normal).normalized;
            Vector3 pupilRight = Vector3.Cross(pupilUp, normal);

            // Contour en forme de fente de chat : large au milieu, pointu en haut et en bas.
            // Chaque point est reposé sur la surface de l'œil, pour épouser sa courbe.
            pupilVertices.Clear();
            pupilVertices.Add(pupils[eye].InverseTransformPoint(point + normal * lift));
            for (int ring = 0; ring < Rings; ring++)
            {
                float scale = (ring + 1f) / Rings;
                for (int i = 0; i < OutlinePoints; i++)
                {
                    float angle = i * Mathf.PI * 2f / OutlinePoints;
                    float y = Mathf.Cos(angle);
                    float x = Mathf.Sign(Mathf.Sin(angle)) * (1f - y * y);
                    Vector3 flat = point + (pupilRight * (x * halfWidth) + pupilUp * (y * halfHeight)) * scale;

                    Vector3 onSurface = RaycastEye(eye, center, flat + normal * eyeHeight, -normal, out Vector3 hit, out Vector3 hitNormal)
                        ? hit + hitNormal * lift
                        : flat + normal * lift;
                    pupilVertices.Add(pupils[eye].InverseTransformPoint(onSurface));
                }
            }

            Mesh mesh = pupilMeshes[eye];
            mesh.SetVertices(pupilVertices);

            // La face visible doit regarder vers l'extérieur de l'œil.
            Vector3 a = pupils[eye].TransformPoint(pupilVertices[0]);
            Vector3 b = pupils[eye].TransformPoint(pupilVertices[1]);
            Vector3 c = pupils[eye].TransformPoint(pupilVertices[2]);
            bool front = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0f;
            mesh.SetTriangles(front ? frontFacingTriangles : backFacingTriangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        // Regard "au repos" d'un œil : devant, tourné un peu vers le nez et vers le haut selon le réglage de placement.
        // (RotateTowards avec un angle négatif tourne dans l'autre sens.)
        private Vector3 RestDirection(int eye, Vector3 center, Vector3 forward, Vector3 up)
        {
            Vector3 otherCenter = EyeCenter(1 - eye);
            Vector3 towardNose = Vector3.ProjectOnPlane(otherCenter - center, forward);
            Vector3 direction = forward;
            if (towardNose.sqrMagnitude > 1e-8f)
            {
                direction = Vector3.RotateTowards(direction, towardNose.normalized, pupilRestOffset.x * Mathf.Deg2Rad, 0f);
            }

            return Vector3.RotateTowards(direction, up, pupilRestOffset.y * Mathf.Deg2Rad, 0f).normalized;
        }

        private Vector3 EyeCenter(int eye)
        {
            Vector3 sum = Vector3.zero;
            foreach (int index in verticesOfEye[eye])
            {
                sum += eyeVertices[index];
            }

            return sum / verticesOfEye[eye].Count;
        }

        private float EyeHeight(int eye, Vector3 up)
        {
            float min = float.MaxValue;
            float max = float.MinValue;
            foreach (int index in verticesOfEye[eye])
            {
                float height = Vector3.Dot(eyeVertices[index], up);
                min = Mathf.Min(min, height);
                max = Mathf.Max(max, height);
            }

            return max - min;
        }

        // Cherche où un rayon touche la surface d'un œil (le point touché le plus proche).
        private bool RaycastEye(int eye, Vector3 eyeCenter, Vector3 origin, Vector3 direction, out Vector3 point, out Vector3 normal)
        {
            float best = float.MaxValue;
            point = Vector3.zero;
            normal = Vector3.zero;

            foreach (int start in trianglesOfEye[eye])
            {
                Vector3 a = eyeVertices[eyeTriangles[start]];
                Vector3 b = eyeVertices[eyeTriangles[start + 1]];
                Vector3 c = eyeVertices[eyeTriangles[start + 2]];
                if (RayTriangle(origin, direction, a, b, c, out float distance) && distance < best)
                {
                    best = distance;
                    point = origin + direction * distance;
                    normal = Vector3.Cross(b - a, c - a).normalized;
                }
            }

            if (best == float.MaxValue)
            {
                return false;
            }

            // La normale doit pointer vers l'extérieur de l'œil (à l'opposé de son centre).
            if (Vector3.Dot(normal, point - eyeCenter) < 0f)
            {
                normal = -normal;
            }

            return true;
        }

        // Intersection rayon / triangle (méthode de Möller-Trumbore), des deux côtés du triangle.
        private static bool RayTriangle(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c, out float distance)
        {
            const float Epsilon = 1e-9f;
            distance = 0f;
            Vector3 edge1 = b - a;
            Vector3 edge2 = c - a;
            Vector3 p = Vector3.Cross(direction, edge2);
            float determinant = Vector3.Dot(edge1, p);
            if (Mathf.Abs(determinant) < Epsilon)
            {
                return false;
            }

            float inverse = 1f / determinant;
            Vector3 t = origin - a;
            float u = Vector3.Dot(t, p) * inverse;
            if (u < 0f || u > 1f)
            {
                return false;
            }

            Vector3 q = Vector3.Cross(t, edge1);
            float v = Vector3.Dot(direction, q) * inverse;
            if (v < 0f || u + v > 1f)
            {
                return false;
            }

            distance = Vector3.Dot(edge2, q) * inverse;
            return distance > 0f;
        }
    }
}
