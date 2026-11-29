using System.Collections.Generic;

namespace ShroomWitch
{
    /// <summary>
    /// Tout ce que le calcul a produit, prêt à être transformé en terrain Unity :
    /// hauteurs, peinture des sols, arbres, eau, rochers et points spéciaux.
    /// </summary>
    public sealed class TerrainMapResult
    {
        public TerrainMapResult(float width, float depth, float metersPerPixel, FloatGrid heights,
            int groundResolution, float[][] groundWeights, List<TreePlacement> trees, List<WaterBody> waters,
            List<RockPlacement> rocks, List<LandmarkPlacement> landmarks, List<string> warnings)
        {
            Width = width;
            Depth = depth;
            MetersPerPixel = metersPerPixel;
            Heights = heights;
            GroundResolution = groundResolution;
            GroundWeights = groundWeights;
            Trees = trees;
            Waters = waters;
            Rocks = rocks;
            Landmarks = landmarks;
            Warnings = warnings;
        }

        /// <summary>Largeur (vers l'est) et profondeur (vers le nord) du terrain, en mètres.</summary>
        public float Width { get; }
        public float Depth { get; }

        /// <summary>Taille d'un pixel du dessin, en mètres.</summary>
        public float MetersPerPixel { get; }

        /// <summary>Hauteurs du sol, en mètres.</summary>
        public FloatGrid Heights { get; }

        /// <summary>Nombre de pixels de peinture des sols par côté du terrain.</summary>
        public int GroundResolution { get; }

        /// <summary>
        /// Pour chaque couche de sol, sa part (0 à 1) dans chaque pixel de peinture.
        /// GroundWeights[couche][z * GroundResolution + x].
        /// </summary>
        public float[][] GroundWeights { get; }

        public List<TreePlacement> Trees { get; }
        public List<WaterBody> Waters { get; }
        public List<RockPlacement> Rocks { get; }
        public List<LandmarkPlacement> Landmarks { get; }

        /// <summary>Problèmes repérés sur les dessins, à signaler dans la console.</summary>
        public List<string> Warnings { get; }
    }
}
