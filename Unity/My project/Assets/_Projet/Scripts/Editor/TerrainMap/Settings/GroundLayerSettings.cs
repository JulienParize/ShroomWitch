using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Une couche de sol du terrain (herbe, terre, roche…).
    /// Sans couche Unity choisie, une couche provisoire unie est créée avec la couleur indiquée.
    /// </summary>
    [Serializable]
    public class GroundLayerSettings
    {
        [Tooltip("Nom de la couche (sert aussi de nom de fichier pour la couche provisoire).")]
        [SerializeField] private string name = "Sol";

        [Tooltip("Couche de sol Unity (Terrain Layer) à utiliser. Vide : une couche provisoire unie est créée.")]
        [SerializeField] private TerrainLayer terrainLayer = null;

        [Tooltip("Couleur de la couche provisoire.")]
        [SerializeField] private Color placeholderColor = Color.green;

        [Tooltip("Taille (en mètres) d'une répétition de la texture sur le sol.")]
        [SerializeField, Min(0.1f)] private float tileSize = 4f;

        public GroundLayerSettings()
        {
        }

        public GroundLayerSettings(string name, Color placeholderColor, float tileSize)
        {
            this.name = name;
            this.placeholderColor = placeholderColor;
            this.tileSize = tileSize;
        }

        public string Name => name;
        public TerrainLayer TerrainLayer => terrainLayer;
        public Color PlaceholderColor => placeholderColor;
        public float TileSize => tileSize;
    }
}
