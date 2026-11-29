using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Une tache du dessin : des pixels voisins de la même zone (un point d'arbre, une forêt, un lac…).
    /// Les mesures en pixels se convertissent en mètres avec la taille d'un pixel.
    /// </summary>
    public sealed class MapRegion
    {
        private long sumX;
        private long sumY;

        public MapRegion(int id, int zone)
        {
            Id = id;
            Zone = zone;
            MinX = int.MaxValue;
            MinY = int.MaxValue;
            MaxX = int.MinValue;
            MaxY = int.MinValue;
        }

        public int Id { get; }

        /// <summary>Numéro de la zone (dans la légende) de tous les pixels de la tache.</summary>
        public int Zone { get; }

        public int PixelCount { get; private set; }
        public int MinX { get; private set; }
        public int MinY { get; private set; }
        public int MaxX { get; private set; }
        public int MaxY { get; private set; }

        /// <summary>Ajoute un pixel (x, y) à la tache.</summary>
        public void Add(int x, int y)
        {
            PixelCount++;
            sumX += x;
            sumY += y;
            if (x < MinX) MinX = x;
            if (x > MaxX) MaxX = x;
            if (y < MinY) MinY = y;
            if (y > MaxY) MaxY = y;
        }

        /// <summary>Surface de la tache en mètres carrés.</summary>
        public float Area(float metersPerPixel)
        {
            return PixelCount * metersPerPixel * metersPerPixel;
        }

        /// <summary>Centre de la tache en mètres (x vers l'est, y du Vector2 = z vers le nord).</summary>
        public Vector2 Center(float metersPerPixel)
        {
            return new Vector2(
                ((float)sumX / PixelCount + 0.5f) * metersPerPixel,
                ((float)sumY / PixelCount + 0.5f) * metersPerPixel);
        }

        /// <summary>Coin bas-gauche du rectangle qui entoure la tache, en mètres.</summary>
        public Vector2 Min(float metersPerPixel)
        {
            return new Vector2(MinX * metersPerPixel, MinY * metersPerPixel);
        }

        /// <summary>Coin haut-droit du rectangle qui entoure la tache, en mètres.</summary>
        public Vector2 Max(float metersPerPixel)
        {
            return new Vector2((MaxX + 1) * metersPerPixel, (MaxY + 1) * metersPerPixel);
        }

        /// <summary>Largeur (x) et profondeur (y = z) du rectangle qui entoure la tache, en mètres.</summary>
        public Vector2 Size(float metersPerPixel)
        {
            return Max(metersPerPixel) - Min(metersPerPixel);
        }
    }
}
