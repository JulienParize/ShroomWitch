using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Réglages des arbres : grands arbres isolés (les points vert foncé) et arbres des forêts.
    /// </summary>
    [Serializable]
    public class TreeSettings
    {
        [Tooltip("Une tache vert foncé plus petite que cette surface (en m²) est un seul grand arbre ; plus grande, c'est une forêt.")]
        [SerializeField, Min(0f)] private float singleTreeMaxArea = 120f;

        [Tooltip("Les taches vert foncé plus petites que cette surface (en m²) sont ignorées (traits parasites du pinceau).")]
        [SerializeField, Min(0f)] private float minTreeArea = 2f;

        [Tooltip("Distance moyenne (en mètres) entre deux arbres de forêt.")]
        [SerializeField, Min(1f)] private float forestSpacing = 7f;

        [Tooltip("Distance minimale (en mètres) entre un arbre de forêt et un chemin, l'eau ou un point spécial.")]
        [SerializeField, Min(0f)] private float clearance = 2.5f;

        [Tooltip("Taille minimale (X) et maximale (Y) des arbres au hasard. 1 = la taille du modèle.")]
        [SerializeField] private Vector2 scaleRange = new Vector2(0.8f, 1.25f);

        [Tooltip("Distance (en mètres) jusqu'à laquelle les arbres sont affichés.")]
        [SerializeField, Min(10f)] private float viewDistance = 800f;

        [Tooltip("Rayon (en mètres) du rond posé au sol à la place de chaque arbre, quand aucun modèle n'est choisi.")]
        [SerializeField, Min(0.1f)] private float markerRadius = 1.5f;

        [Tooltip("Modèle des grands arbres isolés (les points vert foncé). Vide : chaque arbre est marqué par un rond orange au sol.")]
        [SerializeField] private GameObject singleTreePrefab = null;

        [Tooltip("Modèles des arbres de forêt, choisis au hasard. Vide : chaque arbre est marqué par un rond vert clair au sol.")]
        [SerializeField] private GameObject[] forestTreePrefabs = new GameObject[0];

        public float SingleTreeMaxArea => singleTreeMaxArea;
        public float MinTreeArea => minTreeArea;
        public float ForestSpacing => forestSpacing;
        public float Clearance => clearance;
        public Vector2 ScaleRange => scaleRange;
        public float ViewDistance => viewDistance;
        public float MarkerRadius => markerRadius;
        public GameObject SingleTreePrefab => singleTreePrefab;
        public IReadOnlyList<GameObject> ForestTreePrefabs => forestTreePrefabs;
    }
}
