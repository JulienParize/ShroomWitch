using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Petits outils pour les chemins de fichiers : dossier du projet, création de dossiers d'assets, noms de fichiers sûrs.
    /// </summary>
    public static class AssetFolders
    {
        private const string AssetsRoot = "Assets";

        /// <summary>Dossier du projet Unity (celui qui contient « Assets »).</summary>
        public static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

        /// <summary>Vrai si le chemin est dans le dossier Assets du projet (ex. « Assets/_Projet/... »).</summary>
        public static bool IsAssetPath(string path)
        {
            string normalized = Normalize(path);
            return normalized == AssetsRoot || normalized.StartsWith(AssetsRoot + "/");
        }

        /// <summary>Crée le dossier d'assets (et ses parents) s'il n'existe pas encore.</summary>
        public static void Ensure(string folder)
        {
            folder = Normalize(folder);
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Normalize(Path.GetDirectoryName(folder));
            Ensure(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }

        /// <summary>Chemin complet sur le disque d'un asset (« Assets/... »).</summary>
        public static string ToFullPath(string assetPath)
        {
            return Path.Combine(ProjectRoot, assetPath);
        }

        /// <summary>Chemin complet d'un fichier donné depuis le dossier du projet, ou déjà complet.</summary>
        public static string ResolveProjectPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            return Path.IsPathRooted(path) ? path : Path.GetFullPath(Path.Combine(ProjectRoot, path));
        }

        /// <summary>Chemin écrit depuis le dossier du projet (ex. « ../../Terrain/Concept.png »).</summary>
        public static string ToProjectRelative(string fullPath)
        {
            return Normalize(Path.GetRelativePath(ProjectRoot, fullPath));
        }

        /// <summary>Nom utilisable comme nom de fichier : les caractères interdits deviennent des « _ ».</summary>
        public static string SafeFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return "Sans_nom";
            }

            foreach (char invalid in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(invalid, '_');
            }

            return name.Trim();
        }

        private static string Normalize(string path)
        {
            return path.Replace('\\', '/').TrimEnd('/');
        }
    }
}
