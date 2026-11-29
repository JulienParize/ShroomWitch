using System;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Une grille de nombres posée sur le terrain (par exemple une hauteur en mètres par point).
    /// Le point (x, z) de la grille est à (x * CellX, z * CellZ) mètres du coin bas-gauche.
    /// </summary>
    public sealed class FloatGrid
    {
        // Un flou de Gauss (le flou "naturel") est imité par 3 flous en boîte successifs : bien plus rapide.
        private const int BoxBlurPasses = 3;

        // Distance de départ pour les cases dont on cherche encore la distance.
        private const float Unreached = 1e20f;

        public FloatGrid(int width, int height, float cellX, float cellZ)
        {
            Width = width;
            Height = height;
            CellX = cellX;
            CellZ = cellZ;
            Values = new float[width * height];
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>Écart entre deux points de la grille, en mètres, vers l'est (x) et vers le nord (z).</summary>
        public float CellX { get; }
        public float CellZ { get; }

        /// <summary>Les valeurs, rangée par rangée en partant du sud : index = z * Width + x.</summary>
        public float[] Values { get; }

        public float this[int x, int z]
        {
            get => Values[z * Width + x];
            set => Values[z * Width + x] = value;
        }

        /// <summary>Valeur en un point quelconque (en mètres), mélangée entre les 4 points de grille voisins.</summary>
        public float SampleBilinear(float xMeters, float zMeters)
        {
            float gx = Mathf.Clamp(xMeters / CellX, 0f, Width - 1);
            float gz = Mathf.Clamp(zMeters / CellZ, 0f, Height - 1);
            int x0 = (int)gx;
            int z0 = (int)gz;
            int x1 = Math.Min(x0 + 1, Width - 1);
            int z1 = Math.Min(z0 + 1, Height - 1);
            float tx = gx - x0;
            float tz = gz - z0;

            float south = Mathf.Lerp(this[x0, z0], this[x1, z0], tx);
            float north = Mathf.Lerp(this[x0, z1], this[x1, z1], tx);
            return Mathf.Lerp(south, north, tz);
        }

        /// <summary>Pente du terrain en degrés en un point (en mètres), si la grille contient des hauteurs.</summary>
        public float SlopeDegrees(float xMeters, float zMeters)
        {
            float east = SampleBilinear(xMeters + CellX, zMeters);
            float west = SampleBilinear(xMeters - CellX, zMeters);
            float north = SampleBilinear(xMeters, zMeters + CellZ);
            float south = SampleBilinear(xMeters, zMeters - CellZ);

            float gradientX = (east - west) / (2f * CellX);
            float gradientZ = (north - south) / (2f * CellZ);
            float steepness = Mathf.Sqrt(gradientX * gradientX + gradientZ * gradientZ);
            return Mathf.Atan(steepness) * Mathf.Rad2Deg;
        }

        public float Min()
        {
            float min = float.MaxValue;
            foreach (float value in Values)
            {
                if (value < min) min = value;
            }

            return min;
        }

        public float Max()
        {
            float max = float.MinValue;
            foreach (float value in Values)
            {
                if (value > max) max = value;
            }

            return max;
        }

        /// <summary>Floute la grille : chaque valeur se mélange à ses voisines sur environ "sigmaMeters" mètres.</summary>
        public void Blur(float sigmaMeters)
        {
            BlurValues(Values, Width, Height, sigmaMeters / CellX, sigmaMeters / CellZ);
        }

        /// <summary>
        /// Floute un tableau de valeurs rangées en grille. Les sigmas (largeur du flou) sont en cases.
        /// </summary>
        public static void BlurValues(float[] values, int width, int height, float sigmaX, float sigmaZ)
        {
            int radiusX = BoxRadius(sigmaX);
            int radiusZ = BoxRadius(sigmaZ);
            if (radiusX == 0 && radiusZ == 0)
            {
                return;
            }

            var temp = new float[values.Length];
            for (int pass = 0; pass < BoxBlurPasses; pass++)
            {
                BoxBlurRows(values, temp, width, height, radiusX);
                BoxBlurColumns(temp, values, width, height, radiusZ);
            }
        }

        // Rayon de boîte qui, répété BoxBlurPasses fois, donne un flou de Gauss de largeur sigma.
        private static int BoxRadius(float sigma)
        {
            if (sigma <= 0f)
            {
                return 0;
            }

            float boxWidth = Mathf.Sqrt(12f * sigma * sigma / BoxBlurPasses + 1f);
            return Mathf.Max(0, Mathf.RoundToInt((boxWidth - 1f) * 0.5f));
        }

        // Moyenne glissante le long de chaque rangée (les bords sont prolongés).
        private static void BoxBlurRows(float[] source, float[] target, int width, int height, int radius)
        {
            if (radius == 0)
            {
                Array.Copy(source, target, source.Length);
                return;
            }

            float inverse = 1f / (2 * radius + 1);
            for (int z = 0; z < height; z++)
            {
                int row = z * width;
                float sum = 0f;
                for (int k = -radius; k <= radius; k++)
                {
                    sum += source[row + Mathf.Clamp(k, 0, width - 1)];
                }

                for (int x = 0; x < width; x++)
                {
                    target[row + x] = sum * inverse;
                    int entering = Math.Min(x + radius + 1, width - 1);
                    int leaving = Math.Max(x - radius, 0);
                    sum += source[row + entering] - source[row + leaving];
                }
            }
        }

        // Moyenne glissante le long de chaque colonne (les bords sont prolongés).
        private static void BoxBlurColumns(float[] source, float[] target, int width, int height, int radius)
        {
            if (radius == 0)
            {
                Array.Copy(source, target, source.Length);
                return;
            }

            float inverse = 1f / (2 * radius + 1);
            for (int x = 0; x < width; x++)
            {
                float sum = 0f;
                for (int k = -radius; k <= radius; k++)
                {
                    sum += source[Mathf.Clamp(k, 0, height - 1) * width + x];
                }

                for (int z = 0; z < height; z++)
                {
                    target[z * width + x] = sum * inverse;
                    int entering = Math.Min(z + radius + 1, height - 1);
                    int leaving = Math.Max(z - radius, 0);
                    sum += source[entering * width + x] - source[leaving * width + x];
                }
            }
        }

        /// <summary>
        /// Pour chaque case, la distance (en mètres) jusqu'à la case "vraie" la plus proche du masque.
        /// Méthode du chanfrein : deux balayages de la grille, assez précis pour du terrain.
        /// </summary>
        public static float[] DistanceToMask(bool[] mask, int width, int height, float cellX, float cellZ)
        {
            float diagonal = Mathf.Sqrt(cellX * cellX + cellZ * cellZ);
            var distance = new float[width * height];
            for (int i = 0; i < distance.Length; i++)
            {
                distance[i] = mask[i] ? 0f : Unreached;
            }

            // Balayage du sud-ouest vers le nord-est.
            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = z * width + x;
                    float best = distance[i];
                    if (x > 0) best = Math.Min(best, distance[i - 1] + cellX);
                    if (z > 0)
                    {
                        best = Math.Min(best, distance[i - width] + cellZ);
                        if (x > 0) best = Math.Min(best, distance[i - width - 1] + diagonal);
                        if (x < width - 1) best = Math.Min(best, distance[i - width + 1] + diagonal);
                    }

                    distance[i] = best;
                }
            }

            // Balayage du nord-est vers le sud-ouest.
            for (int z = height - 1; z >= 0; z--)
            {
                for (int x = width - 1; x >= 0; x--)
                {
                    int i = z * width + x;
                    float best = distance[i];
                    if (x < width - 1) best = Math.Min(best, distance[i + 1] + cellX);
                    if (z < height - 1)
                    {
                        best = Math.Min(best, distance[i + width] + cellZ);
                        if (x < width - 1) best = Math.Min(best, distance[i + width + 1] + diagonal);
                        if (x > 0) best = Math.Min(best, distance[i + width - 1] + diagonal);
                    }

                    distance[i] = best;
                }
            }

            return distance;
        }
    }
}
