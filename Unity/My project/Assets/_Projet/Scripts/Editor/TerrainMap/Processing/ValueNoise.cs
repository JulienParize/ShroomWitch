using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Bruit doux et répétable : des bosses au hasard, mais toujours les mêmes pour la même graine.
    /// </summary>
    public static class ValueNoise
    {
        // Grands nombres premiers qui mélangent les bits des coordonnées (fonction de hachage classique).
        private const uint PrimeX = 374761393u;
        private const uint PrimeZ = 668265263u;
        private const uint PrimeSeed = 2246822519u;
        private const uint PrimeMix = 1274126177u;
        private const int OctaveSeedStep = 1013;
        private const uint MantissaMask = 0xFFFFFF;
        private const float MantissaRange = 16777216f;

        /// <summary>
        /// Bruit entre 0 et 1, fait de plusieurs couches (octaves) de bosses de plus en plus petites.
        /// </summary>
        public static float Fractal(float x, float z, int seed, int octaves)
        {
            float sum = 0f;
            float total = 0f;
            float amplitude = 1f;
            float frequency = 1f;

            for (int octave = 0; octave < octaves; octave++)
            {
                sum += Smooth(x * frequency, z * frequency, seed + octave * OctaveSeedStep) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                frequency *= 2f;
            }

            return total > 0f ? sum / total : 0.5f;
        }

        /// <summary>Bruit entre 0 et 1 : une valeur au hasard à chaque nombre entier, lissée entre eux.</summary>
        public static float Smooth(float x, float z, int seed)
        {
            int x0 = Mathf.FloorToInt(x);
            int z0 = Mathf.FloorToInt(z);
            float tx = x - x0;
            float tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            tz = tz * tz * (3f - 2f * tz);

            float south = Mathf.Lerp(Hash01(x0, z0, seed), Hash01(x0 + 1, z0, seed), tx);
            float north = Mathf.Lerp(Hash01(x0, z0 + 1, seed), Hash01(x0 + 1, z0 + 1, seed), tx);
            return Mathf.Lerp(south, north, tz);
        }

        /// <summary>Nombre au hasard entre 0 et 1, toujours le même pour les mêmes (x, z, graine).</summary>
        public static float Hash01(int x, int z, int seed)
        {
            unchecked
            {
                uint hash = (uint)x * PrimeX + (uint)z * PrimeZ + (uint)seed * PrimeSeed;
                hash = (hash ^ (hash >> 13)) * PrimeMix;
                hash ^= hash >> 16;
                return (hash & MantissaMask) / MantissaRange;
            }
        }
    }
}
