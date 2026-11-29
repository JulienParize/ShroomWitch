using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Réglages des rochers posés sur les petites taches grises du dessin.
    /// </summary>
    [Serializable]
    public class RockSettings
    {
        [Tooltip("Une tache grise plus petite que cette surface (en m²) devient un tas de rochers ; plus grande, ce n'est qu'un sol de roche (montagne, falaise).")]
        [SerializeField, Min(0f)] private float maxArea = 150f;

        [Tooltip("Les taches grises plus petites que cette surface (en m²) sont ignorées.")]
        [SerializeField, Min(0f)] private float minArea = 1f;

        [Tooltip("Distance moyenne (en mètres) entre deux rochers d'un même tas.")]
        [SerializeField, Min(0.2f)] private float spacing = 2.2f;

        [Tooltip("Taille minimale (X) et maximale (Y) des rochers, en mètres.")]
        [SerializeField] private Vector2 sizeRange = new Vector2(0.8f, 1.8f);

        [Tooltip("Enfoncement dans le sol, en fraction de la taille du rocher (0 = simplement posé).")]
        [SerializeField, Range(0f, 1f)] private float sink = 0.25f;

        [Tooltip("Inclinaison maximale des rochers, au hasard, en degrés.")]
        [SerializeField, Range(0f, 45f)] private float maxTilt = 10f;

        [Tooltip("Modèle de rocher (avec son pivot à la base). Vide : chaque rocher est marqué par un rond blanc au sol.")]
        [SerializeField] private GameObject prefab = null;

        public float MaxArea => maxArea;
        public float MinArea => minArea;
        public float Spacing => spacing;
        public Vector2 SizeRange => sizeRange;
        public float Sink => sink;
        public float MaxTilt => maxTilt;
        public GameObject Prefab => prefab;
    }
}
