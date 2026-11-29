using System.Collections.Generic;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Fiche de réglages d'un terrain dessiné : les deux dessins (zones en couleurs, relief en gris),
    /// la taille réelle de la carte et tout ce qui guide la génération.
    /// Le bouton « Générer » de son inspecteur crée le terrain dans la scène ouverte.
    /// </summary>
    [CreateAssetMenu(fileName = "Carte_Terrain", menuName = "ShroomWitch/Carte de terrain")]
    public class TerrainMapSettings : ScriptableObject
    {
        [Tooltip("Dessin des zones vu de haut, en couleurs unies (PNG). Chemin depuis le dossier du projet Unity (« My project »), ou chemin complet.")]
        [SerializeField] private string colorMapPath = "../../Terrain/Concept.png";

        [Tooltip("Dessin du relief en niveaux de gris (PNG), avec le même cadrage que le dessin des zones : noir = le plus bas, blanc = le plus haut.")]
        [SerializeField] private string heightMapPath = "../../Terrain/Concept_carte_elevation.png";

        [Header("Taille")]
        [Tooltip("Taille réelle d'un pixel du dessin, en mètres (0,25 = 25 cm). La taille du terrain suit celle de l'image : agrandis la toile de tes dessins pour agrandir le terrain sans grossir la hutte.")]
        [SerializeField, Min(0.01f)] private float metersPerPixel = 0.248f;

        [Tooltip("Graine du hasard : la même graine redonne exactement les mêmes arbres, rochers et bosses.")]
        [SerializeField] private int seed = 1;

        [Header("Légende du dessin")]
        [Tooltip("Une ligne par couleur du dessin.")]
        [SerializeField] private MapZone[] zones = MapZone.CreateDefaults();

        [Header("Relief")]
        [SerializeField] private ReliefSettings relief = new ReliefSettings();

        [Header("Sols")]
        [SerializeField] private GroundSettings ground = new GroundSettings();

        [Header("Eau")]
        [SerializeField] private WaterSettings water = new WaterSettings();

        [Header("Arbres")]
        [SerializeField] private TreeSettings trees = new TreeSettings();

        [Header("Rochers")]
        [SerializeField] private RockSettings rocks = new RockSettings();

        [Header("Points spéciaux")]
        [SerializeField] private LandmarkSettings landmarks = new LandmarkSettings();

        [Header("Fichiers et scène")]
        [Tooltip("Nom de l'objet créé dans la scène, et début du nom des fichiers générés.")]
        [SerializeField] private string terrainName = "Refuge";

        [Tooltip("Dossier où ranger le terrain généré (relief, sols peints, surfaces d'eau).")]
        [SerializeField] private string outputFolder = "Assets/_Projet/Terrains/Refuge";

        [Tooltip("Dossier des éléments provisoires (sols unis, arbres et rochers simples), partagés entre les terrains. Supprime un fichier provisoire pour qu'il soit recréé.")]
        [SerializeField] private string placeholderFolder = "Assets/_Projet/Terrains/Provisoire";

        public string ColorMapPath => colorMapPath;
        public string HeightMapPath => heightMapPath;
        public float MetersPerPixel => metersPerPixel;
        public int Seed => seed;
        public IReadOnlyList<MapZone> Zones => zones;
        public ReliefSettings Relief => relief;
        public GroundSettings Ground => ground;
        public WaterSettings Water => water;
        public TreeSettings Trees => trees;
        public RockSettings Rocks => rocks;
        public LandmarkSettings Landmarks => landmarks;
        public string TerrainName => terrainName;
        public string OutputFolder => outputFolder;
        public string PlaceholderFolder => placeholderFolder;
    }
}
