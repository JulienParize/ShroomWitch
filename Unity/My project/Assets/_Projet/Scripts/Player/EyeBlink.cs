using System.Collections;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Fait cligner les yeux : l'objet des paupières est caché (yeux ouverts),
    /// puis affiché un court instant de temps en temps (yeux fermés).
    /// À poser sur le joueur ou sur le modèle.
    /// </summary>
    public class EyeBlink : MonoBehaviour
    {
        [Tooltip("Le rendu des paupières. Si vide, on cherche dans les enfants un objet dont le nom contient le texte ci-dessous.")]
        [SerializeField] private Renderer eyelids = null;

        [Tooltip("Début du nom de l'objet des paupières, pour le trouver tout seul.")]
        [SerializeField] private string eyelidsObjectName = "Paupi";

        [Tooltip("Temps minimal (X) et maximal (Y) entre deux clignements, en secondes.")]
        [SerializeField] private Vector2 intervalRange = new Vector2(2.5f, 6f);

        [Tooltip("Durée pendant laquelle les yeux restent fermés, en secondes.")]
        [SerializeField, Min(0.01f)] private float closedDuration = 0.12f;

        [Tooltip("Chance (0 à 1) de cligner deux fois de suite.")]
        [SerializeField, Range(0f, 1f)] private float doubleBlinkChance = 0.15f;

        [Tooltip("Pause entre les deux clignements d'un double clignement, en secondes.")]
        [SerializeField, Min(0.01f)] private float doubleBlinkGap = 0.1f;

        private void Awake()
        {
            if (eyelids == null)
            {
                eyelids = FindEyelids();
            }

            if (eyelids == null)
            {
                Debug.LogWarning($"EyeBlink : aucun objet dont le nom contient « {eyelidsObjectName} » sous {name}.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            if (eyelids != null)
            {
                StartCoroutine(BlinkLoop());
            }
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            SetClosed(false);
        }

        // Boucle sans fin : attendre un temps au hasard, cligner (parfois deux fois), recommencer.
        private IEnumerator BlinkLoop()
        {
            SetClosed(false);
            while (true)
            {
                yield return new WaitForSeconds(Random.Range(intervalRange.x, intervalRange.y));
                yield return Blink();

                if (Random.value < doubleBlinkChance)
                {
                    yield return new WaitForSeconds(doubleBlinkGap);
                    yield return Blink();
                }
            }
        }

        private IEnumerator Blink()
        {
            SetClosed(true);
            yield return new WaitForSeconds(closedDuration);
            SetClosed(false);
        }

        /// <summary>Vrai pendant un clignement (paupières affichées).</summary>
        public bool IsClosed { get; private set; }

        private void SetClosed(bool closed)
        {
            IsClosed = closed;
            if (eyelids != null)
            {
                eyelids.enabled = closed;
            }
        }

        private Renderer FindEyelids()
        {
            foreach (Renderer candidate in GetComponentsInChildren<Renderer>(true))
            {
                if (candidate.name.StartsWith(eyelidsObjectName))
                {
                    return candidate;
                }
            }

            return null;
        }
    }
}
