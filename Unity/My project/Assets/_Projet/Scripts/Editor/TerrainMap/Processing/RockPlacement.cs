using UnityEngine;

namespace ShroomWitch
{
    /// <summary>Un rocher à poser : où, de quelle taille, et comment il est tourné.</summary>
    public readonly struct RockPlacement
    {
        public RockPlacement(Vector2 position, float size, float yawDegrees, Vector2 tiltDegrees, float groundHeight)
        {
            Position = position;
            Size = size;
            YawDegrees = yawDegrees;
            TiltDegrees = tiltDegrees;
            GroundHeight = groundHeight;
        }

        /// <summary>Position en mètres (x vers l'est, y du Vector2 = z vers le nord).</summary>
        public Vector2 Position { get; }

        /// <summary>Taille du rocher, en mètres.</summary>
        public float Size { get; }

        /// <summary>Rotation autour de l'axe vertical, en degrés.</summary>
        public float YawDegrees { get; }

        /// <summary>Petite inclinaison autour des axes x et z, en degrés.</summary>
        public Vector2 TiltDegrees { get; }

        /// <summary>Hauteur du sol sous le rocher, en mètres.</summary>
        public float GroundHeight { get; }
    }
}
