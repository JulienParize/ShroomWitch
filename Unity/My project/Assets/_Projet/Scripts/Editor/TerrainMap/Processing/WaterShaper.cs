using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Prépare chaque plan d'eau dessiné : cherche la hauteur de sa surface d'après la rive,
    /// creuse le fond, relève la rive pour que l'eau ne déborde pas du dessin, puis fabrique la surface plate.
    /// </summary>
    public sealed class WaterShaper
    {
        // Une case de terre est "sur la rive" si elle est à moins de 1,5 case d'une case d'eau.
        private const float ShoreNeighbourCells = 1.5f;

        // La surface d'eau dépasse sous la rive relevée (fraction de la largeur de rive) : aucun trou au bord.
        private const float SurfaceMarginRatio = 0.4f;

        private readonly ZoneMap zoneMap;
        private readonly FloatGrid heights;
        private readonly WaterSettings settings;
        private readonly List<string> warnings;

        public WaterShaper(ZoneMap zoneMap, FloatGrid heights, WaterSettings settings, List<string> warnings)
        {
            this.zoneMap = zoneMap;
            this.heights = heights;
            this.settings = settings;
            this.warnings = warnings;
        }

        /// <summary>Modifie le relief autour de la tache d'eau et renvoie le plan d'eau (ou null si impossible).</summary>
        public WaterBody Shape(MapRegion region)
        {
            float metersPerPixel = zoneMap.MetersPerPixel;
            Vector2 center = region.Center(metersPerPixel);

            // Morceau de grille qui couvre la tache, plus une marge pour la rive.
            float margin = settings.BankWidth + settings.MeshCellSize + 2f * Mathf.Max(heights.CellX, heights.CellZ);
            Vector2 min = region.Min(metersPerPixel) - new Vector2(margin, margin);
            Vector2 max = region.Max(metersPerPixel) + new Vector2(margin, margin);
            int x0 = Mathf.Clamp(Mathf.FloorToInt(min.x / heights.CellX), 0, heights.Width - 1);
            int z0 = Mathf.Clamp(Mathf.FloorToInt(min.y / heights.CellZ), 0, heights.Height - 1);
            int x1 = Mathf.Clamp(Mathf.CeilToInt(max.x / heights.CellX), 0, heights.Width - 1);
            int z1 = Mathf.Clamp(Mathf.CeilToInt(max.y / heights.CellZ), 0, heights.Height - 1);
            int width = x1 - x0 + 1;
            int depth = z1 - z0 + 1;

            // Quelles cases sont dans l'eau ?
            var water = new bool[width * depth];
            var land = new bool[width * depth];
            int waterCells = 0;
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = z * width + x;
                    water[i] = zoneMap.RegionAt((x0 + x) * heights.CellX, (z0 + z) * heights.CellZ) == region.Id;
                    land[i] = !water[i];
                    if (water[i]) waterCells++;
                }
            }

            if (waterCells == 0)
            {
                warnings.Add($"Tache d'eau trop petite pour la précision du relief, ignorée (vers x = {center.x:0} m, z = {center.y:0} m).");
                return null;
            }

            float[] distanceToWater = FloatGrid.DistanceToMask(water, width, depth, heights.CellX, heights.CellZ);
            float[] distanceToLand = FloatGrid.DistanceToMask(land, width, depth, heights.CellX, heights.CellZ);

            // Hauteur de la rive : on prend une rive plutôt basse, pour que l'eau ne passe jamais au-dessus.
            float shoreDistance = ShoreNeighbourCells * Mathf.Max(heights.CellX, heights.CellZ);
            var shore = new List<float>();
            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = z * width + x;
                    if (!water[i] && distanceToWater[i] <= shoreDistance && !IsMapBorder(x0 + x, z0 + z))
                    {
                        shore.Add(heights[x0 + x, z0 + z]);
                    }
                }
            }

            if (shore.Count == 0)
            {
                warnings.Add($"Plan d'eau sans rive (il couvre toute la carte ?), ignoré (vers x = {center.x:0} m, z = {center.y:0} m).");
                return null;
            }

            shore.Sort();
            float shoreHeight = shore[Mathf.RoundToInt((shore.Count - 1) * settings.ShorePercentile)];
            float surface = shoreHeight - settings.SurfaceBelowShore;

            ShapeBedAndBank(x0, z0, width, depth, water, distanceToWater, distanceToLand, surface);

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            BuildSurface(x0, z0, width, depth, water, distanceToWater, vertices, triangles);

            return new WaterBody(surface, center, region.Area(metersPerPixel), vertices, triangles);
        }

        // Creuse sous l'eau, relève la terre trop basse tout autour.
        private void ShapeBedAndBank(int x0, int z0, int width, int depth, bool[] water,
            float[] distanceToWater, float[] distanceToLand, float surface)
        {
            float halfBank = settings.BankWidth * 0.5f;

            for (int z = 0; z < depth; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    int i = z * width + x;
                    float height = heights[x0 + x, z0 + z];

                    if (water[i])
                    {
                        // Le fond descend en pente douce depuis le bord, sans dépasser la profondeur maximale.
                        float wantedDepth = Mathf.Min(settings.MaxCarveDepth,
                            settings.EdgeDepth + distanceToLand[i] * settings.BedSlope);
                        height = Mathf.Min(height, surface - wantedDepth);
                    }
                    else if (distanceToWater[i] < settings.BankWidth)
                    {
                        // La rive monte doucement depuis l'eau ; on ne relève que la terre trop basse,
                        // et l'effet s'efface sur la deuxième moitié de la rive.
                        float bank = surface + settings.SurfaceBelowShore + distanceToWater[i] * settings.BankSlope;
                        if (height < bank)
                        {
                            float fade = Mathf.SmoothStep(0f, 1f, (distanceToWater[i] - halfBank) / halfBank);
                            height = Mathf.Lerp(bank, height, fade);
                        }
                    }

                    heights[x0 + x, z0 + z] = height;
                }
            }
        }

        // Surface plate faite de carreaux, qui couvre l'eau et dépasse un peu sous la rive.
        private void BuildSurface(int x0, int z0, int width, int depth, bool[] water, float[] distanceToWater,
            List<Vector3> vertices, List<int> triangles)
        {
            float cell = settings.MeshCellSize;
            float margin = settings.BankWidth * SurfaceMarginRatio;
            float mapWidth = (heights.Width - 1) * heights.CellX;
            float mapDepth = (heights.Height - 1) * heights.CellZ;

            int firstColumn = Mathf.FloorToInt(x0 * heights.CellX / cell);
            int lastColumn = Mathf.CeilToInt((x0 + width - 1) * heights.CellX / cell);
            int firstRow = Mathf.FloorToInt(z0 * heights.CellZ / cell);
            int lastRow = Mathf.CeilToInt((z0 + depth - 1) * heights.CellZ / cell);
            int columns = lastColumn - firstColumn;
            int rows = lastRow - firstRow;

            var vertexIndex = new int[(columns + 1) * (rows + 1)];
            for (int i = 0; i < vertexIndex.Length; i++)
            {
                vertexIndex[i] = -1;
            }

            bool IsWet(float xMeters, float zMeters)
            {
                int gx = Mathf.Clamp(Mathf.RoundToInt(xMeters / heights.CellX) - x0, 0, width - 1);
                int gz = Mathf.Clamp(Mathf.RoundToInt(zMeters / heights.CellZ) - z0, 0, depth - 1);
                int i = gz * width + gx;
                return water[i] || distanceToWater[i] <= margin;
            }

            int Vertex(int column, int row)
            {
                int key = row * (columns + 1) + column;
                if (vertexIndex[key] < 0)
                {
                    float x = Mathf.Clamp((firstColumn + column) * cell, 0f, mapWidth);
                    float z = Mathf.Clamp((firstRow + row) * cell, 0f, mapDepth);
                    vertexIndex[key] = vertices.Count;
                    vertices.Add(new Vector3(x, 0f, z));
                }

                return vertexIndex[key];
            }

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    float left = (firstColumn + column) * cell;
                    float bottom = (firstRow + row) * cell;
                    bool covered = IsWet(left + cell * 0.5f, bottom + cell * 0.5f)
                        || IsWet(left, bottom) || IsWet(left + cell, bottom)
                        || IsWet(left, bottom + cell) || IsWet(left + cell, bottom + cell);
                    if (!covered)
                    {
                        continue;
                    }

                    // Deux triangles par carreau, tournés vers le ciel (sens des aiguilles d'une montre vu d'en haut).
                    int southWest = Vertex(column, row);
                    int northWest = Vertex(column, row + 1);
                    int northEast = Vertex(column + 1, row + 1);
                    int southEast = Vertex(column + 1, row);
                    triangles.Add(southWest);
                    triangles.Add(northWest);
                    triangles.Add(northEast);
                    triangles.Add(southWest);
                    triangles.Add(northEast);
                    triangles.Add(southEast);
                }
            }
        }

        private bool IsMapBorder(int x, int z)
        {
            return x == 0 || z == 0 || x == heights.Width - 1 || z == heights.Height - 1;
        }
    }
}
