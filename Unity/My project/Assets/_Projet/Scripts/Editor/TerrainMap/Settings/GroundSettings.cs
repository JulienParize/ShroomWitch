using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Réglages de la peinture des sols : les couches de sol et la façon de les mélanger.
    /// </summary>
    [Serializable]
    public class GroundSettings
    {
        [Tooltip("Précision de la peinture des sols : nombre de pixels de peinture par côté du terrain. Arrondi à une puissance de 2 (512, 1024, 2048).")]
        [SerializeField, Range(16, 4096)] private int resolution = 1024;

        [Tooltip("Largeur (en mètres) du fondu entre deux sols voisins.")]
        [SerializeField, Min(0f)] private float blendDistance = 1f;

        [Tooltip("Numéro de la couche de sol peinte automatiquement sur les pentes raides (dans la liste ci-dessous). -1 = aucune.")]
        [SerializeField, Min(-1)] private int slopeLayer = 4;

        [Tooltip("Pente (en degrés) à partir de laquelle ce sol commence à apparaître (X), et où il recouvre tout (Y).")]
        [SerializeField] private Vector2 slopeAngles = new Vector2(32f, 45f);

        [Tooltip("Les couches de sol. Les zones de la carte y font référence par leur numéro (0 = la première).")]
        [SerializeField] private GroundLayerSettings[] layers = CreateDefaultLayers();

        public int Resolution => resolution;
        public float BlendDistance => blendDistance;
        public int SlopeLayer => slopeLayer;
        public Vector2 SlopeAngles => slopeAngles;
        public IReadOnlyList<GroundLayerSettings> Layers => layers;

        /// <summary>Les sols de départ, dans l'ordre attendu par MapZone.CreateDefaults.</summary>
        public static GroundLayerSettings[] CreateDefaultLayers()
        {
            return new[]
            {
                new GroundLayerSettings("Herbe", new Color(0.42f, 0.62f, 0.27f), 4f),
                new GroundLayerSettings("Herbe haute", new Color(0.55f, 0.6f, 0.25f), 4f),
                new GroundLayerSettings("Sous-bois", new Color(0.25f, 0.33f, 0.17f), 4f),
                new GroundLayerSettings("Terre", new Color(0.52f, 0.38f, 0.25f), 3f),
                new GroundLayerSettings("Roche", new Color(0.5f, 0.49f, 0.47f), 5f),
                new GroundLayerSettings("Vase", new Color(0.36f, 0.33f, 0.24f), 4f),
            };
        }
    }
}
