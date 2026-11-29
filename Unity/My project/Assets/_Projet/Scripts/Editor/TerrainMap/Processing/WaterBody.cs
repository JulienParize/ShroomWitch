using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Un plan d'eau (lac, mare) : la hauteur de sa surface et la forme plate qui la recouvre.
    /// Les sommets sont en mètres, à la hauteur 0 : l'objet d'eau est ensuite placé à la hauteur Surface.
    /// </summary>
    public sealed class WaterBody
    {
        public WaterBody(float surface, Vector2 center, float area, List<Vector3> vertices, List<int> triangles)
        {
            Surface = surface;
            Center = center;
            Area = area;
            Vertices = vertices;
            Triangles = triangles;
        }

        /// <summary>Hauteur de la surface de l'eau, en mètres.</summary>
        public float Surface { get; }

        /// <summary>Centre de la tache d'eau dessinée, en mètres.</summary>
        public Vector2 Center { get; }

        /// <summary>Surface de la tache d'eau dessinée, en mètres carrés.</summary>
        public float Area { get; }

        public List<Vector3> Vertices { get; }
        public List<int> Triangles { get; }
    }
}
