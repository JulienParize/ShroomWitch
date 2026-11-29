using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Le dessin des zones traduit en numéros : pour chaque pixel, la zone de la légende
    /// (prairie, forêt, eau…) dont la couleur est la plus proche.
    /// Sait aussi regrouper les pixels voisins d'une même zone en taches (régions).
    /// </summary>
    public sealed class ZoneMap
    {
        public const int NoZone = -1;
        public const int NoRegion = -1;

        // Une couleur plus éloignée que ça de toutes les couleurs de la légende est signalée
        // (écart de 40 sur chaque canal rouge, vert, bleu, mis au carré et additionné).
        private const int FarColorDistance = 3 * 40 * 40;

        private readonly byte[] zones;
        private int[] regionIds;

        private ZoneMap(int width, int height, float metersPerPixel, byte[] zones, int farColorPixels)
        {
            Width = width;
            Height = height;
            MetersPerPixel = metersPerPixel;
            this.zones = zones;
            FarColorPixels = farColorPixels;
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>Taille d'un pixel du dessin, en mètres.</summary>
        public float MetersPerPixel { get; }

        /// <summary>Nombre de pixels dont la couleur ne ressemble à aucune couleur de la légende.</summary>
        public int FarColorPixels { get; }

        /// <summary>Donne à chaque pixel la zone de la légende dont la couleur est la plus proche.</summary>
        public static ZoneMap Classify(MapImage image, IReadOnlyList<MapZone> legend, float metersPerPixel)
        {
            if (legend == null || legend.Count == 0 || legend.Count > byte.MaxValue)
            {
                throw new ArgumentException("La légende doit contenir entre 1 et 255 couleurs.");
            }

            // Un dessin contient peu de couleurs différentes : on mémorise la réponse pour chacune.
            var nearestByColor = new Dictionary<int, byte>();
            var farColors = new HashSet<int>();
            var result = new byte[image.Pixels.Length];
            int farColorPixels = 0;

            for (int i = 0; i < result.Length; i++)
            {
                Color32 color = image.Pixels[i];
                int key = (color.r << 16) | (color.g << 8) | color.b;
                if (!nearestByColor.TryGetValue(key, out byte zone))
                {
                    zone = NearestZone(color, legend, out int distance);
                    nearestByColor.Add(key, zone);
                    if (distance > FarColorDistance)
                    {
                        farColors.Add(key);
                    }
                }

                if (farColors.Contains(key))
                {
                    farColorPixels++;
                }

                result[i] = zone;
            }

            return new ZoneMap(image.Width, image.Height, metersPerPixel, result, farColorPixels);
        }

        private static byte NearestZone(Color32 color, IReadOnlyList<MapZone> legend, out int bestDistance)
        {
            int best = 0;
            bestDistance = int.MaxValue;

            for (int zone = 0; zone < legend.Count; zone++)
            {
                Color32 reference = legend[zone].MapColor;
                int dr = color.r - reference.r;
                int dg = color.g - reference.g;
                int db = color.b - reference.b;
                int distance = dr * dr + dg * dg + db * db;

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    best = zone;
                }
            }

            return (byte)best;
        }

        /// <summary>
        /// Nettoie les bords des coups de pinceau, où les couleurs se mélangent :
        /// chaque pixel prend la zone la plus présente parmi lui et ses 8 voisins.
        /// </summary>
        public void ApplyMajorityFilter(int zoneCount)
        {
            byte[] source = (byte[])zones.Clone();
            var counts = new int[zoneCount];

            for (int y = 1; y < Height - 1; y++)
            {
                for (int x = 1; x < Width - 1; x++)
                {
                    int center = y * Width + x;
                    byte own = source[center];

                    // Raccourci : si les 4 voisins directs sont pareils, le pixel est déjà majoritaire.
                    if (source[center - 1] == own && source[center + 1] == own
                        && source[center - Width] == own && source[center + Width] == own)
                    {
                        continue;
                    }

                    Array.Clear(counts, 0, zoneCount);
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int row = center + dy * Width;
                        counts[source[row - 1]]++;
                        counts[source[row]]++;
                        counts[source[row + 1]]++;
                    }

                    int best = own;
                    for (int zone = 0; zone < zoneCount; zone++)
                    {
                        if (counts[zone] > counts[best])
                        {
                            best = zone;
                        }
                    }

                    zones[center] = (byte)best;
                }
            }
        }

        /// <summary>Zone du pixel (x, y).</summary>
        public int GetZone(int x, int y)
        {
            return zones[y * Width + x];
        }

        /// <summary>Zone sous un point en mètres (x vers l'est, z vers le nord). NoZone hors de la carte.</summary>
        public int ZoneAt(float xMeters, float zMeters)
        {
            return TryGetPixel(xMeters, zMeters, out int index) ? zones[index] : NoZone;
        }

        /// <summary>Tache sous un point en mètres. NoRegion hors de la carte ou hors des taches cherchées.</summary>
        public int RegionAt(float xMeters, float zMeters)
        {
            if (regionIds == null || !TryGetPixel(xMeters, zMeters, out int index))
            {
                return NoRegion;
            }

            return regionIds[index];
        }

        private bool TryGetPixel(float xMeters, float zMeters, out int index)
        {
            int x = Mathf.FloorToInt(xMeters / MetersPerPixel);
            int y = Mathf.FloorToInt(zMeters / MetersPerPixel);

            // Un point posé pile sur le bord nord ou est appartient encore à la dernière rangée de pixels.
            if (x == Width) x = Width - 1;
            if (y == Height) y = Height - 1;

            if (x < 0 || y < 0 || x >= Width || y >= Height)
            {
                index = -1;
                return false;
            }

            index = y * Width + x;
            return true;
        }

        /// <summary>
        /// Regroupe en taches les pixels voisins d'une même zone, pour les zones choisies.
        /// Ensuite, RegionAt dit à quelle tache appartient un point.
        /// </summary>
        public List<MapRegion> FindRegions(Predicate<int> includeZone)
        {
            var included = new bool[byte.MaxValue + 1];
            for (int zone = 0; zone < included.Length; zone++)
            {
                included[zone] = includeZone(zone);
            }

            regionIds = new int[zones.Length];
            for (int i = 0; i < regionIds.Length; i++)
            {
                regionIds[i] = NoRegion;
            }

            var regions = new List<MapRegion>();
            var stack = new Stack<int>();

            for (int start = 0; start < zones.Length; start++)
            {
                if (regionIds[start] != NoRegion || !included[zones[start]])
                {
                    continue;
                }

                // Remplissage par diffusion : on part d'un pixel et on gagne ses voisins de la même zone.
                byte zone = zones[start];
                var region = new MapRegion(regions.Count, zone);
                regionIds[start] = region.Id;
                stack.Push(start);

                while (stack.Count > 0)
                {
                    int pixel = stack.Pop();
                    int x = pixel % Width;
                    int y = pixel / Width;
                    region.Add(x, y);

                    if (x > 0) TryGrow(pixel - 1, zone, region.Id, stack);
                    if (x < Width - 1) TryGrow(pixel + 1, zone, region.Id, stack);
                    if (y > 0) TryGrow(pixel - Width, zone, region.Id, stack);
                    if (y < Height - 1) TryGrow(pixel + Width, zone, region.Id, stack);
                }

                regions.Add(region);
            }

            return regions;
        }

        private void TryGrow(int pixel, byte zone, int regionId, Stack<int> stack)
        {
            if (regionIds[pixel] == NoRegion && zones[pixel] == zone)
            {
                regionIds[pixel] = regionId;
                stack.Push(pixel);
            }
        }
    }
}
