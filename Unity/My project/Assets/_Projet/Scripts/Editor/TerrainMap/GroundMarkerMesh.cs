using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Fabrique des ronds plats posés sur le relief : ils marquent l'emplacement d'un arbre,
    /// d'un rocher ou d'un bâtiment, en attendant que tu y mettes tes propres objets 3D.
    /// </summary>
    public static class GroundMarkerMesh
    {
        // Nombre de côtés d'un rond : assez pour qu'il ait l'air rond, sans alourdir.
        private const int Sides = 16;

        // Le rond flotte un peu au-dessus du sol pour ne pas disparaître dedans.
        private const float Lift = 0.1f;

        /// <summary>
        /// Ajoute un rond (en mètres) aux listes de sommets et de triangles.
        /// Chaque sommet suit la hauteur du sol, puis est décalé de "offset".
        /// </summary>
        public static void AddDisc(Vector2 center, float radius, FloatGrid heights, Vector3 offset,
            List<Vector3> vertices, List<int> triangles)
        {
            int start = vertices.Count;
            vertices.Add(GroundPoint(center.x, center.y, heights) + offset);

            for (int side = 0; side < Sides; side++)
            {
                float angle = side * Mathf.PI * 2f / Sides;
                float x = center.x + Mathf.Cos(angle) * radius;
                float z = center.y + Mathf.Sin(angle) * radius;
                vertices.Add(GroundPoint(x, z, heights) + offset);
            }

            // Triangles en éventail autour du centre, tournés vers le ciel.
            for (int side = 0; side < Sides; side++)
            {
                triangles.Add(start);
                triangles.Add(start + 1 + (side + 1) % Sides);
                triangles.Add(start + 1 + side);
            }
        }

        private static Vector3 GroundPoint(float x, float z, FloatGrid heights)
        {
            return new Vector3(x, heights.SampleBilinear(x, z) + Lift, z);
        }
    }
}
