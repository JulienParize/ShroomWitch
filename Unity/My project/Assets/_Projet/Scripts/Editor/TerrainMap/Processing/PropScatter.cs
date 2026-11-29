using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace ShroomWitch
{
    /// <summary>
    /// Répartit les arbres et les rochers sur les taches du dessin :
    /// un petit point vert foncé = un grand arbre, une grande tache = une forêt remplie au hasard,
    /// une petite tache grise = un tas de rochers.
    /// </summary>
    public sealed class PropScatter
    {
        // Dans chaque case de la grille de plantation, l'arbre tombe au hasard entre 15 % et 85 % de la case :
        // la forêt n'a pas l'air rangée, et deux arbres ne se touchent jamais tout à fait.
        private const float JitterMin = 0.15f;
        private const float JitterMax = 0.85f;

        // Nombre de directions testées autour d'un arbre pour vérifier qu'il n'y a pas de chemin trop près.
        private const int ClearanceDirections = 8;

        // Décalage de graine pour que les rochers ne suivent pas le même tirage que les arbres.
        private const int RockSeedOffset = 7919;

        private readonly ZoneMap zoneMap;
        private readonly FloatGrid heights;
        private readonly IReadOnlyList<MapZone> legend;
        private readonly int seed;

        public PropScatter(ZoneMap zoneMap, FloatGrid heights, IReadOnlyList<MapZone> legend, int seed)
        {
            this.zoneMap = zoneMap;
            this.heights = heights;
            this.legend = legend;
            this.seed = seed;
        }

        /// <summary>Place les arbres sur les taches de forêt.</summary>
        /// <param name="forestVariantCount">Nombre de modèles d'arbres de forêt (numérotés à partir de 1).</param>
        public List<TreePlacement> PlaceTrees(IReadOnlyList<MapRegion> forestRegions, TreeSettings settings, int forestVariantCount)
        {
            var random = new Random(seed);
            var trees = new List<TreePlacement>();
            float metersPerPixel = zoneMap.MetersPerPixel;

            foreach (MapRegion region in forestRegions)
            {
                float area = region.Area(metersPerPixel);
                if (area < settings.MinTreeArea)
                {
                    continue;
                }

                if (area <= settings.SingleTreeMaxArea)
                {
                    trees.Add(new TreePlacement(region.Center(metersPerPixel), TreePlacement.SingleTreePrototype,
                        RandomAngle(random), RandomRange(random, settings.ScaleRange)));
                    continue;
                }

                FillForest(region, settings, forestVariantCount, random, trees);
            }

            return trees;
        }

        // Grille de cases de la taille de l'espacement voulu, un arbre au hasard dans chaque case.
        private void FillForest(MapRegion region, TreeSettings settings, int forestVariantCount, Random random,
            List<TreePlacement> trees)
        {
            float spacing = settings.ForestSpacing;
            Vector2 min = region.Min(zoneMap.MetersPerPixel);
            Vector2 max = region.Max(zoneMap.MetersPerPixel);
            int firstColumn = Mathf.FloorToInt(min.x / spacing);
            int lastColumn = Mathf.CeilToInt(max.x / spacing);
            int firstRow = Mathf.FloorToInt(min.y / spacing);
            int lastRow = Mathf.CeilToInt(max.y / spacing);

            for (int row = firstRow; row < lastRow; row++)
            {
                for (int column = firstColumn; column < lastColumn; column++)
                {
                    // On tire toujours les mêmes nombres, même si l'arbre est refusé ensuite :
                    // modifier un coin du dessin ne déplace pas tous les autres arbres.
                    float jitterX = Mathf.Lerp(JitterMin, JitterMax, (float)random.NextDouble());
                    float jitterZ = Mathf.Lerp(JitterMin, JitterMax, (float)random.NextDouble());
                    float angle = RandomAngle(random);
                    float scale = RandomRange(random, settings.ScaleRange);
                    int variant = random.Next(Mathf.Max(1, forestVariantCount));

                    var position = new Vector2((column + jitterX) * spacing, (row + jitterZ) * spacing);
                    if (zoneMap.RegionAt(position.x, position.y) != region.Id || !IsClear(position, settings.Clearance))
                    {
                        continue;
                    }

                    int prototype = forestVariantCount > 0 ? 1 + variant : TreePlacement.SingleTreePrototype;
                    trees.Add(new TreePlacement(position, prototype, angle, scale));
                }
            }
        }

        // Vrai si aucun chemin, point d'eau ou point spécial ne se trouve à "radius" mètres autour.
        private bool IsClear(Vector2 position, float radius)
        {
            if (radius <= 0f)
            {
                return true;
            }

            for (int direction = 0; direction < ClearanceDirections; direction++)
            {
                float angle = direction * Mathf.PI * 2f / ClearanceDirections;
                int zone = zoneMap.ZoneAt(position.x + Mathf.Cos(angle) * radius, position.y + Mathf.Sin(angle) * radius);
                if (zone == ZoneMap.NoZone)
                {
                    continue;
                }

                MapZoneKind kind = legend[zone].Kind;
                if (kind == MapZoneKind.Path || kind == MapZoneKind.Water || kind == MapZoneKind.Landmark)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Place des tas de rochers sur les petites taches de roche.</summary>
        public List<RockPlacement> PlaceRocks(IReadOnlyList<MapRegion> rockRegions, RockSettings settings)
        {
            var random = new Random(seed + RockSeedOffset);
            var rocks = new List<RockPlacement>();
            float metersPerPixel = zoneMap.MetersPerPixel;

            foreach (MapRegion region in rockRegions)
            {
                float area = region.Area(metersPerPixel);
                if (area < settings.MinArea || area > settings.MaxArea)
                {
                    continue;
                }

                int countBefore = rocks.Count;
                float spacing = settings.Spacing;
                Vector2 min = region.Min(metersPerPixel);
                Vector2 max = region.Max(metersPerPixel);

                for (int row = Mathf.FloorToInt(min.y / spacing); row < Mathf.CeilToInt(max.y / spacing); row++)
                {
                    for (int column = Mathf.FloorToInt(min.x / spacing); column < Mathf.CeilToInt(max.x / spacing); column++)
                    {
                        var position = new Vector2(
                            (column + Mathf.Lerp(JitterMin, JitterMax, (float)random.NextDouble())) * spacing,
                            (row + Mathf.Lerp(JitterMin, JitterMax, (float)random.NextDouble())) * spacing);
                        if (zoneMap.RegionAt(position.x, position.y) == region.Id)
                        {
                            AddRock(position, settings, random, rocks);
                        }
                    }
                }

                // Tache trop fine pour la grille : au moins un rocher au centre.
                if (rocks.Count == countBefore)
                {
                    AddRock(region.Center(metersPerPixel), settings, random, rocks);
                }
            }

            return rocks;
        }

        private void AddRock(Vector2 position, RockSettings settings, Random random, List<RockPlacement> rocks)
        {
            float size = RandomRange(random, settings.SizeRange);
            float yaw = (float)random.NextDouble() * 360f;
            var tilt = new Vector2(
                ((float)random.NextDouble() * 2f - 1f) * settings.MaxTilt,
                ((float)random.NextDouble() * 2f - 1f) * settings.MaxTilt);
            rocks.Add(new RockPlacement(position, size, yaw, tilt, heights.SampleBilinear(position.x, position.y)));
        }

        private static float RandomAngle(Random random)
        {
            return (float)random.NextDouble() * Mathf.PI * 2f;
        }

        private static float RandomRange(Random random, Vector2 range)
        {
            return Mathf.Lerp(range.x, range.y, (float)random.NextDouble());
        }
    }
}
