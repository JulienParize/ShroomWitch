using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Réglages des points spéciaux (les taches rouges) : hutte, panneaux, bâtiments…
    /// Le sol est mis à plat dessous et un rond marque l'endroit, pour y poser tes propres objets.
    /// </summary>
    [Serializable]
    public class LandmarkSettings
    {
        [Tooltip("Les taches rouges plus petites que cette surface (en m²) sont ignorées.")]
        [SerializeField, Min(0f)] private float minArea = 2f;

        [Tooltip("Une tache rouge plus large que ça (en mètres) est un bâtiment (rond rouge) ; plus petite, c'est un simple repère (rond jaune).")]
        [SerializeField, Min(0f)] private float buildingMinSize = 6f;

        [Tooltip("Le sol est mis à plat autour du point spécial, jusqu'à cette distance (en mètres) de son bord.")]
        [SerializeField, Min(0f)] private float flattenMargin = 3f;

        [Tooltip("Largeur (en mètres) de la pente douce qui raccorde la zone mise à plat au reste du terrain.")]
        [SerializeField, Min(0f)] private float flattenBlend = 8f;

        public float MinArea => minArea;
        public float BuildingMinSize => buildingMinSize;
        public float FlattenMargin => flattenMargin;
        public float FlattenBlend => flattenBlend;
    }
}
