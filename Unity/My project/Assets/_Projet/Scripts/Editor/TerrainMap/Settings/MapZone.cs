using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Une couleur de la légende du dessin : ce qu'elle représente et le sol peint dessus.
    /// </summary>
    [Serializable]
    public class MapZone
    {
        [Tooltip("Nom de la zone, pour s'y retrouver.")]
        [SerializeField] private string name = "Zone";

        [Tooltip("Couleur utilisée sur le dessin. Chaque pixel prend la zone dont la couleur est la plus proche.")]
        [SerializeField] private Color32 mapColor = new Color32(255, 255, 255, 255);

        [Tooltip("Ce que devient cette zone dans le terrain (sol, forêt, chemin, eau, roche ou point spécial).")]
        [SerializeField] private MapZoneKind kind = MapZoneKind.Ground;

        [Tooltip("Numéro de la couche de sol peinte sur cette zone, dans la liste des sols (0 = la première).")]
        [SerializeField, Min(0)] private int groundLayer;

        public MapZone()
        {
        }

        public MapZone(string name, Color32 mapColor, MapZoneKind kind, int groundLayer)
        {
            this.name = name;
            this.mapColor = mapColor;
            this.kind = kind;
            this.groundLayer = groundLayer;
        }

        public string Name => name;
        public Color32 MapColor => mapColor;
        public MapZoneKind Kind => kind;
        public int GroundLayer => groundLayer;

        /// <summary>
        /// La légende de départ : les couleurs de la palette de Paint utilisées pour dessiner le refuge.
        /// Les numéros de sol correspondent aux couches de GroundSettings.CreateDefaultLayers.
        /// </summary>
        public static MapZone[] CreateDefaults()
        {
            return new[]
            {
                new MapZone("Prairie", new Color32(34, 177, 76, 255), MapZoneKind.Ground, 0),
                new MapZone("Champ de hautes herbes", new Color32(255, 242, 0, 255), MapZoneKind.Ground, 1),
                new MapZone("Forêt / grand arbre", new Color32(24, 62, 12, 255), MapZoneKind.Forest, 2),
                new MapZone("Chemin", new Color32(185, 122, 87, 255), MapZoneKind.Path, 3),
                new MapZone("Roche", new Color32(127, 127, 127, 255), MapZoneKind.Rock, 4),
                new MapZone("Eau", new Color32(0, 162, 232, 255), MapZoneKind.Water, 5),
                new MapZone("Point spécial", new Color32(136, 0, 21, 255), MapZoneKind.Landmark, 3),
            };
        }
    }
}
