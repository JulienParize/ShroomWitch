using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Réglages du relief : comment les gris du dessin deviennent des hauteurs.
    /// </summary>
    [Serializable]
    public class ReliefSettings
    {
        [Tooltip("Précision du relief : nombre de points de hauteur par côté du terrain. 513 = rapide, 1025 = conseillé, 2049 = très fin mais lourd. Arrondi à la valeur valide la plus proche (une puissance de 2, plus 1).")]
        [SerializeField, Range(33, 4097)] private int resolution = 1025;

        [Tooltip("Hauteur (en mètres) du noir sur le dessin du relief.")]
        [SerializeField] private float heightAtBlack = 0f;

        [Tooltip("Hauteur (en mètres) du blanc sur le dessin du relief.")]
        [SerializeField] private float heightAtWhite = 50f;

        [Tooltip("Douceur des pentes : distance (en mètres) sur laquelle deux gris voisins se mélangent. Plus grand = pentes plus douces, mais les petits détails s'effacent.")]
        [SerializeField, Min(0f)] private float smoothing = 8f;

        [Tooltip("Hauteur (en mètres) des petites bosses ajoutées partout pour que le sol ne soit pas parfaitement plat. 0 = aucune.")]
        [SerializeField, Min(0f)] private float bumpHeight = 0.6f;

        [Tooltip("Largeur moyenne (en mètres) de ces petites bosses.")]
        [SerializeField, Min(1f)] private float bumpSize = 30f;

        public int Resolution => resolution;
        public float HeightAtBlack => heightAtBlack;
        public float HeightAtWhite => heightAtWhite;
        public float Smoothing => smoothing;
        public float BumpHeight => bumpHeight;
        public float BumpSize => bumpSize;
    }
}
