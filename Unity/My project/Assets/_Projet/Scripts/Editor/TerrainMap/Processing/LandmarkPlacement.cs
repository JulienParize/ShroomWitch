using UnityEngine;

namespace ShroomWitch
{
    /// <summary>Un point spécial (tache rouge) : son emplacement, sa taille et la hauteur du sol aplani.</summary>
    public readonly struct LandmarkPlacement
    {
        public LandmarkPlacement(Vector2 center, Vector2 size, float groundHeight, bool isBuilding)
        {
            Center = center;
            Size = size;
            GroundHeight = groundHeight;
            IsBuilding = isBuilding;
        }

        /// <summary>Centre en mètres (x vers l'est, y du Vector2 = z vers le nord).</summary>
        public Vector2 Center { get; }

        /// <summary>Largeur (x) et profondeur (y = z) de la tache, en mètres.</summary>
        public Vector2 Size { get; }

        /// <summary>Hauteur du sol mis à plat, en mètres.</summary>
        public float GroundHeight { get; }

        /// <summary>Assez grand pour être un bâtiment (sinon c'est un simple repère).</summary>
        public bool IsBuilding { get; }
    }
}
