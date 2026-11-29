using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Réglages de l'eau : où poser la surface, comment creuser le fond et relever la rive.
    /// </summary>
    [Serializable]
    public class WaterSettings
    {
        [Tooltip("Les taches d'eau plus petites que cette surface (en m²) sont ignorées.")]
        [SerializeField, Min(0f)] private float minArea = 4f;

        [Tooltip("Hauteur de rive utilisée pour poser la surface de l'eau : 0 = le point le plus bas de la rive, 0,5 = la hauteur moyenne, 1 = le point le plus haut.")]
        [SerializeField, Range(0f, 1f)] private float shorePercentile = 0.25f;

        [Tooltip("La surface de l'eau est posée à cette distance (en mètres) sous la rive.")]
        [SerializeField, Min(0f)] private float surfaceBelowShore = 0.3f;

        [Tooltip("Profondeur (en mètres) juste au bord de l'eau.")]
        [SerializeField, Min(0f)] private float edgeDepth = 0.4f;

        [Tooltip("Pente du fond : mètres de profondeur gagnés par mètre parcouru vers le centre.")]
        [SerializeField, Min(0f)] private float bedSlope = 0.35f;

        [Tooltip("Profondeur maximale creusée automatiquement (en mètres). Là où le dessin du relief est déjà plus profond, il est gardé.")]
        [SerializeField, Min(0f)] private float maxCarveDepth = 2.5f;

        [Tooltip("Largeur (en mètres) de la rive relevée autour de l'eau, pour que l'eau ne déborde pas du dessin.")]
        [SerializeField, Min(0.5f)] private float bankWidth = 4f;

        [Tooltip("Pente de la rive : mètres de hauteur gagnés par mètre parcouru en s'éloignant de l'eau.")]
        [SerializeField, Min(0f)] private float bankSlope = 0.25f;

        [Tooltip("Taille (en mètres) des carreaux du maillage de la surface de l'eau.")]
        [SerializeField, Min(0.25f)] private float meshCellSize = 2f;

        [Tooltip("Matériau de l'eau. Vide : un matériau bleu transparent provisoire est créé.")]
        [SerializeField] private Material material = null;

        [Tooltip("Couleur (et transparence) du matériau d'eau provisoire.")]
        [SerializeField] private Color placeholderColor = new Color(0.18f, 0.45f, 0.62f, 0.72f);

        public float MinArea => minArea;
        public float ShorePercentile => shorePercentile;
        public float SurfaceBelowShore => surfaceBelowShore;
        public float EdgeDepth => edgeDepth;
        public float BedSlope => bedSlope;
        public float MaxCarveDepth => maxCarveDepth;
        public float BankWidth => bankWidth;
        public float BankSlope => bankSlope;
        public float MeshCellSize => meshCellSize;
        public Material Material => material;
        public Color PlaceholderColor => placeholderColor;
    }
}
