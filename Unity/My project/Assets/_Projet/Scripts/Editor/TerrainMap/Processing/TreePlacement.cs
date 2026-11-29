using UnityEngine;

namespace ShroomWitch
{
    /// <summary>Un arbre à planter : où, quel modèle, tourné et agrandi de combien.</summary>
    public readonly struct TreePlacement
    {
        /// <summary>Numéro du modèle des grands arbres isolés (les forêts utilisent les numéros suivants).</summary>
        public const int SingleTreePrototype = 0;

        public TreePlacement(Vector2 position, int prototype, float rotation, float scale)
        {
            Position = position;
            Prototype = prototype;
            Rotation = rotation;
            Scale = scale;
        }

        /// <summary>Position en mètres (x vers l'est, y du Vector2 = z vers le nord).</summary>
        public Vector2 Position { get; }

        /// <summary>Numéro du modèle d'arbre.</summary>
        public int Prototype { get; }

        /// <summary>Rotation autour de l'axe vertical, en radians.</summary>
        public float Rotation { get; }

        /// <summary>Taille par rapport au modèle (1 = taille normale).</summary>
        public float Scale { get; }
    }
}
