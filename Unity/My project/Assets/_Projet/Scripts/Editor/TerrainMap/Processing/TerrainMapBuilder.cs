using System;
using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Le calcul complet d'un terrain à partir des deux dessins, étape par étape :
    /// zones → relief → eau → points spéciaux → sols → arbres et rochers.
    /// Ne touche à rien dans Unity : il renvoie un TerrainMapResult que TerrainMapGenerator applique.
    /// </summary>
    public sealed class TerrainMapBuilder
    {
        // Chaque pixel de peinture des sols regarde 3 x 3 points du dessin : des bords bien lisses.
        private const int GroundSupersampling = 3;

        // Couches de détails des petites bosses.
        private const int BumpOctaves = 3;

        // Limites imposées par Unity : relief de 33 à 4097 points (2^n + 1), peinture de 16 à 4096 (2^n).
        private const int MinHeightmapPower = 5;
        private const int MaxHeightmapPower = 12;
        private const int MinGroundPower = 4;
        private const int MaxGroundPower = 12;

        // Écart de proportions toléré entre les deux dessins avant de prévenir.
        private const float ImageRatioTolerance = 0.01f;

        // Au-delà de cette part de pixels aux couleurs inconnues, on prévient.
        private const float FarColorWarningShare = 0.005f;

        private readonly MapImage colorMap;
        private readonly MapImage heightMap;
        private readonly float mapWidth;
        private readonly int seed;
        private readonly IReadOnlyList<MapZone> legend;
        private readonly ReliefSettings relief;
        private readonly GroundSettings ground;
        private readonly WaterSettings water;
        private readonly TreeSettings trees;
        private readonly RockSettings rocks;
        private readonly LandmarkSettings landmarks;
        private readonly int forestVariantCount;

        public TerrainMapBuilder(MapImage colorMap, MapImage heightMap, float mapWidth, int seed,
            IReadOnlyList<MapZone> legend, ReliefSettings relief, GroundSettings ground, WaterSettings water,
            TreeSettings trees, RockSettings rocks, LandmarkSettings landmarks, int forestVariantCount)
        {
            this.colorMap = colorMap;
            this.heightMap = heightMap;
            this.mapWidth = mapWidth;
            this.seed = seed;
            this.legend = legend;
            this.relief = relief;
            this.ground = ground;
            this.water = water;
            this.trees = trees;
            this.rocks = rocks;
            this.landmarks = landmarks;
            this.forestVariantCount = forestVariantCount;
        }

        /// <summary>Fait tout le calcul. reportProgress reçoit le nom de l'étape et l'avancement (0 à 1).</summary>
        public TerrainMapResult Build(Action<string, float> reportProgress)
        {
            var warnings = new List<string>();
            float metersPerPixel = mapWidth / colorMap.Width;
            float mapDepth = colorMap.Height * metersPerPixel;
            CheckImages(warnings);

            reportProgress?.Invoke("Lecture des couleurs du dessin", 0.05f);
            ZoneMap zoneMap = ZoneMap.Classify(colorMap, legend, metersPerPixel);
            if (zoneMap.FarColorPixels > colorMap.Pixels.Length * FarColorWarningShare)
            {
                warnings.Add($"{100f * zoneMap.FarColorPixels / colorMap.Pixels.Length:0.0} % des pixels du dessin des zones ont une couleur absente de la légende : ils ont pris la zone de la couleur la plus proche.");
            }

            zoneMap.ApplyMajorityFilter(legend.Count);
            List<MapRegion> regions = zoneMap.FindRegions(zone => zone < legend.Count && NeedsRegions(legend[zone].Kind));

            reportProgress?.Invoke("Calcul du relief", 0.25f);
            FloatGrid heights = BuildHeights(mapDepth);

            reportProgress?.Invoke("Creusement de l'eau", 0.4f);
            var shaper = new WaterShaper(zoneMap, heights, water, warnings);
            var waters = new List<WaterBody>();
            foreach (MapRegion region in RegionsOfKind(regions, MapZoneKind.Water))
            {
                if (region.Area(metersPerPixel) < water.MinArea)
                {
                    continue;
                }

                WaterBody body = shaper.Shape(region);
                if (body != null)
                {
                    waters.Add(body);
                }
            }

            reportProgress?.Invoke("Mise à plat des points spéciaux", 0.5f);
            List<LandmarkPlacement> landmarkPlacements =
                FlattenLandmarks(heights, RegionsOfKind(regions, MapZoneKind.Landmark), metersPerPixel);

            reportProgress?.Invoke("Peinture des sols", 0.6f);
            int groundResolution = ValidGroundResolution(ground.Resolution);
            float[][] groundWeights = PaintGround(zoneMap, heights, mapDepth, groundResolution);

            reportProgress?.Invoke("Plantation des arbres et des rochers", 0.8f);
            var scatter = new PropScatter(zoneMap, heights, legend, seed);
            List<TreePlacement> treePlacements =
                scatter.PlaceTrees(RegionsOfKind(regions, MapZoneKind.Forest), trees, forestVariantCount);
            List<RockPlacement> rockPlacements = scatter.PlaceRocks(RegionsOfKind(regions, MapZoneKind.Rock), rocks);

            return new TerrainMapResult(mapWidth, mapDepth, metersPerPixel, heights, groundResolution, groundWeights,
                treePlacements, waters, rockPlacements, landmarkPlacements, warnings);
        }

        // Seules ces zones ont besoin d'être découpées en taches.
        private static bool NeedsRegions(MapZoneKind kind)
        {
            return kind == MapZoneKind.Forest || kind == MapZoneKind.Water
                || kind == MapZoneKind.Rock || kind == MapZoneKind.Landmark;
        }

        private List<MapRegion> RegionsOfKind(List<MapRegion> regions, MapZoneKind kind)
        {
            return regions.FindAll(region => legend[region.Zone].Kind == kind);
        }

        private void CheckImages(List<string> warnings)
        {
            float colorRatio = (float)colorMap.Width / colorMap.Height;
            float heightRatio = (float)heightMap.Width / heightMap.Height;
            if (Mathf.Abs(colorRatio - heightRatio) > colorRatio * ImageRatioTolerance)
            {
                warnings.Add($"Les deux dessins n'ont pas les mêmes proportions ({colorMap.Width} x {colorMap.Height} et {heightMap.Width} x {heightMap.Height}) : le relief est étiré pour coller au dessin des zones.");
            }
        }

        // Gris du dessin → hauteurs en mètres, puis flou (les "dégradés"), puis petites bosses.
        private FloatGrid BuildHeights(float mapDepth)
        {
            int resolution = ValidHeightmapResolution(relief.Resolution);
            var heights = new FloatGrid(resolution, resolution, mapWidth / (resolution - 1), mapDepth / (resolution - 1));

            for (int z = 0; z < resolution; z++)
            {
                float v = (float)z / (resolution - 1);
                for (int x = 0; x < resolution; x++)
                {
                    float grey = heightMap.SampleGrey((float)x / (resolution - 1), v);
                    heights[x, z] = Mathf.LerpUnclamped(relief.HeightAtBlack, relief.HeightAtWhite, grey);
                }
            }

            heights.Blur(relief.Smoothing);

            if (relief.BumpHeight > 0f)
            {
                for (int z = 0; z < resolution; z++)
                {
                    for (int x = 0; x < resolution; x++)
                    {
                        float noise = ValueNoise.Fractal(x * heights.CellX / relief.BumpSize,
                            z * heights.CellZ / relief.BumpSize, seed, BumpOctaves);
                        heights[x, z] += (noise - 0.5f) * 2f * relief.BumpHeight;
                    }
                }
            }

            return heights;
        }

        // Met le sol à plat sous chaque tache rouge, avec une pente douce tout autour.
        private List<LandmarkPlacement> FlattenLandmarks(FloatGrid heights, List<MapRegion> regions, float metersPerPixel)
        {
            var placements = new List<LandmarkPlacement>();

            foreach (MapRegion region in regions)
            {
                if (region.Area(metersPerPixel) < landmarks.MinArea)
                {
                    continue;
                }

                Vector2 center = region.Center(metersPerPixel);
                Vector2 size = region.Size(metersPerPixel);
                float flatRadius = 0.5f * Mathf.Max(size.x, size.y) + landmarks.FlattenMargin;
                float outerRadius = flatRadius + landmarks.FlattenBlend;
                float target = AverageHeight(heights, center, flatRadius);

                ForEachCellInRadius(heights, center, outerRadius, (x, z, distance) =>
                {
                    float weight = distance <= flatRadius
                        ? 1f
                        : 1f - Mathf.SmoothStep(0f, 1f, (distance - flatRadius) / Mathf.Max(0.01f, outerRadius - flatRadius));
                    heights[x, z] = Mathf.Lerp(heights[x, z], target, weight);
                });

                bool isBuilding = Mathf.Max(size.x, size.y) >= landmarks.BuildingMinSize;
                placements.Add(new LandmarkPlacement(center, size, target, isBuilding));
            }

            return placements;
        }

        private static float AverageHeight(FloatGrid heights, Vector2 center, float radius)
        {
            float sum = 0f;
            int count = 0;
            ForEachCellInRadius(heights, center, radius, (x, z, distance) =>
            {
                sum += heights[x, z];
                count++;
            });

            return count > 0 ? sum / count : heights.SampleBilinear(center.x, center.y);
        }

        private static void ForEachCellInRadius(FloatGrid grid, Vector2 center, float radius, Action<int, int, float> action)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt((center.x - radius) / grid.CellX));
            int x1 = Mathf.Min(grid.Width - 1, Mathf.CeilToInt((center.x + radius) / grid.CellX));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((center.y - radius) / grid.CellZ));
            int z1 = Mathf.Min(grid.Height - 1, Mathf.CeilToInt((center.y + radius) / grid.CellZ));

            for (int z = z0; z <= z1; z++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x * grid.CellX - center.x;
                    float dz = z * grid.CellZ - center.y;
                    float distance = Mathf.Sqrt(dx * dx + dz * dz);
                    if (distance <= radius)
                    {
                        action(x, z, distance);
                    }
                }
            }
        }

        // Part de chaque couche de sol dans chaque pixel de peinture : d'après le dessin, puis fondu, puis pentes.
        private float[][] PaintGround(ZoneMap zoneMap, FloatGrid heights, float mapDepth, int resolution)
        {
            int layerCount = Mathf.Max(1, ground.Layers.Count);
            var weights = new float[layerCount][];
            for (int layer = 0; layer < layerCount; layer++)
            {
                weights[layer] = new float[resolution * resolution];
            }

            var layerOfZone = new int[legend.Count];
            for (int zone = 0; zone < legend.Count; zone++)
            {
                layerOfZone[zone] = Mathf.Clamp(legend[zone].GroundLayer, 0, layerCount - 1);
            }

            float texelX = mapWidth / resolution;
            float texelZ = mapDepth / resolution;
            float step = 1f / GroundSupersampling;
            float share = step * step;

            for (int tz = 0; tz < resolution; tz++)
            {
                for (int tx = 0; tx < resolution; tx++)
                {
                    int texel = tz * resolution + tx;
                    for (int sz = 0; sz < GroundSupersampling; sz++)
                    {
                        for (int sx = 0; sx < GroundSupersampling; sx++)
                        {
                            int zone = zoneMap.ZoneAt((tx + (sx + 0.5f) * step) * texelX, (tz + (sz + 0.5f) * step) * texelZ);
                            if (zone != ZoneMap.NoZone)
                            {
                                weights[layerOfZone[zone]][texel] += share;
                            }
                        }
                    }
                }
            }

            for (int layer = 0; layer < layerCount; layer++)
            {
                FloatGrid.BlurValues(weights[layer], resolution, resolution,
                    ground.BlendDistance / texelX, ground.BlendDistance / texelZ);
            }

            AddSlopeLayer(weights, heights, resolution, texelX, texelZ);
            Normalize(weights, resolution * resolution);
            return weights;
        }

        // Sur les pentes raides, la couche de pente (la roche) prend peu à peu toute la place.
        private void AddSlopeLayer(float[][] weights, FloatGrid heights, int resolution, float texelX, float texelZ)
        {
            int slopeLayer = ground.SlopeLayer;
            if (slopeLayer < 0 || slopeLayer >= weights.Length)
            {
                return;
            }

            Vector2 angles = ground.SlopeAngles;
            float range = Mathf.Max(0.01f, angles.y - angles.x);

            for (int tz = 0; tz < resolution; tz++)
            {
                for (int tx = 0; tx < resolution; tx++)
                {
                    float slope = heights.SlopeDegrees((tx + 0.5f) * texelX, (tz + 0.5f) * texelZ);
                    float rock = Mathf.SmoothStep(0f, 1f, (slope - angles.x) / range);
                    if (rock <= 0f)
                    {
                        continue;
                    }

                    int texel = tz * resolution + tx;
                    for (int layer = 0; layer < weights.Length; layer++)
                    {
                        weights[layer][texel] *= 1f - rock;
                    }

                    weights[slopeLayer][texel] += rock;
                }
            }
        }

        // Les parts de toutes les couches d'un pixel doivent faire 1 au total.
        private static void Normalize(float[][] weights, int texelCount)
        {
            for (int texel = 0; texel < texelCount; texel++)
            {
                float sum = 0f;
                for (int layer = 0; layer < weights.Length; layer++)
                {
                    sum += weights[layer][texel];
                }

                if (sum <= 0f)
                {
                    weights[0][texel] = 1f;
                    continue;
                }

                for (int layer = 0; layer < weights.Length; layer++)
                {
                    weights[layer][texel] /= sum;
                }
            }
        }

        /// <summary>Valeur valide la plus proche pour la précision du relief (2^n + 1, de 33 à 4097).</summary>
        public static int ValidHeightmapResolution(int wanted)
        {
            int power = Mathf.RoundToInt(Mathf.Log(Mathf.Max(2, wanted - 1), 2f));
            return (1 << Mathf.Clamp(power, MinHeightmapPower, MaxHeightmapPower)) + 1;
        }

        /// <summary>Valeur valide la plus proche pour la précision des sols (2^n, de 16 à 4096).</summary>
        public static int ValidGroundResolution(int wanted)
        {
            int power = Mathf.RoundToInt(Mathf.Log(Mathf.Max(1, wanted), 2f));
            return 1 << Mathf.Clamp(power, MinGroundPower, MaxGroundPower);
        }
    }
}
