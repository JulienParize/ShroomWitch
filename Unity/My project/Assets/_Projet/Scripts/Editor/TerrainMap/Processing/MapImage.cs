using System;
using System.IO;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Un dessin de carte en mémoire : une simple liste de pixels.
    /// Les lignes vont du bas vers le haut (comme dans Unity) : le haut du dessin est le nord (+Z).
    /// </summary>
    public sealed class MapImage
    {
        // Poids de chaque couleur dans la luminosité perçue par l'œil (formule standard).
        private const float RedWeight = 0.299f;
        private const float GreenWeight = 0.587f;
        private const float BlueWeight = 0.114f;

        // Un fichier PNG commence par 8 octets de signature, puis la largeur et la hauteur (4 octets chacune).
        private const int PngHeaderLength = 24;
        private const int PngWidthOffset = 16;
        private const int PngHeightOffset = 20;

        public MapImage(int width, int height, Color32[] pixels)
        {
            if (width <= 0 || height <= 0 || pixels == null || pixels.Length != width * height)
            {
                throw new ArgumentException("Le nombre de pixels ne correspond pas à la taille de l'image.");
            }

            Width = width;
            Height = height;
            Pixels = pixels;
        }

        public int Width { get; }
        public int Height { get; }
        public Color32[] Pixels { get; }

        /// <summary>
        /// Gris (luminosité) entre 0 et 1 au point (u, v), lissé entre les pixels voisins.
        /// u et v vont de 0 à 1 : (0, 0) = coin en bas à gauche, (1, 1) = coin en haut à droite.
        /// </summary>
        public float SampleGrey(float u, float v)
        {
            float x = Mathf.Clamp01(u) * (Width - 1);
            float y = Mathf.Clamp01(v) * (Height - 1);
            int x0 = (int)x;
            int y0 = (int)y;
            int x1 = Math.Min(x0 + 1, Width - 1);
            int y1 = Math.Min(y0 + 1, Height - 1);
            float tx = x - x0;
            float ty = y - y0;

            float bottom = Mathf.Lerp(Grey(x0, y0), Grey(x1, y0), tx);
            float top = Mathf.Lerp(Grey(x0, y1), Grey(x1, y1), tx);
            return Mathf.Lerp(bottom, top, ty);
        }

        private float Grey(int x, int y)
        {
            Color32 color = Pixels[y * Width + x];
            return (color.r * RedWeight + color.g * GreenWeight + color.b * BlueWeight) / 255f;
        }

        /// <summary>Lit la largeur et la hauteur d'un fichier PNG sans charger toute l'image.</summary>
        public static bool TryReadPngSize(string path, out int width, out int height)
        {
            width = 0;
            height = 0;

            try
            {
                using (FileStream stream = File.OpenRead(path))
                {
                    byte[] header = new byte[PngHeaderLength];
                    if (stream.Read(header, 0, header.Length) < header.Length)
                    {
                        return false;
                    }

                    bool isPng = header[0] == 0x89 && header[1] == 'P' && header[2] == 'N' && header[3] == 'G';
                    if (!isPng)
                    {
                        return false;
                    }

                    width = ReadBigEndian(header, PngWidthOffset);
                    height = ReadBigEndian(header, PngHeightOffset);
                    return width > 0 && height > 0;
                }
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static int ReadBigEndian(byte[] bytes, int offset)
        {
            return (bytes[offset] << 24) | (bytes[offset + 1] << 16) | (bytes[offset + 2] << 8) | bytes[offset + 3];
        }
    }
}
