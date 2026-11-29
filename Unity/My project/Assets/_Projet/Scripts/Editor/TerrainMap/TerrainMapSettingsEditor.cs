using System.IO;
using UnityEditor;
using UnityEngine;

namespace ShroomWitch
{
    /// <summary>
    /// Inspecteur de la fiche TerrainMapSettings : choix des dessins avec un bouton « … »,
    /// taille réelle du terrain affichée, et gros bouton pour générer le terrain.
    /// </summary>
    [CustomEditor(typeof(TerrainMapSettings))]
    public class TerrainMapSettingsEditor : Editor
    {
        private const float BrowseButtonWidth = 28f;
        private const float GenerateButtonHeight = 32f;

        private SerializedProperty colorMapPath;
        private SerializedProperty heightMapPath;
        private SerializedProperty metersPerPixel;

        private void OnEnable()
        {
            colorMapPath = serializedObject.FindProperty("colorMapPath");
            heightMapPath = serializedObject.FindProperty("heightMapPath");
            metersPerPixel = serializedObject.FindProperty("metersPerPixel");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField("Dessins (fichiers PNG)", EditorStyles.boldLabel);
            DrawImagePath(colorMapPath, "Zones (couleurs)");
            DrawImagePath(heightMapPath, "Relief (gris)");
            DrawSizeInfo();

            EditorGUILayout.Space();
            DrawPropertiesExcluding(serializedObject, "m_Script", "colorMapPath", "heightMapPath");
            serializedObject.ApplyModifiedProperties();

            EditorGUILayout.Space();
            if (GUILayout.Button("Générer le terrain dans la scène ouverte", GUILayout.Height(GenerateButtonHeight)))
            {
                GenerateWithConfirmation((TerrainMapSettings)target);

                // La génération ouvre des fenêtres : on arrête de dessiner l'inspecteur pour cette fois.
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.HelpBox(
                "Le terrain est créé dans la scène ouverte, dans un objet du nom choisi. " +
                "Régénérer remplace le relief, les sols, les arbres, l'eau, les rochers et les repères : " +
                "range tes propres objets ailleurs que dans ces groupes.",
                MessageType.None);
        }

        private static void DrawImagePath(SerializedProperty property, string label)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip));
            bool browse = GUILayout.Button("…", GUILayout.Width(BrowseButtonWidth));
            EditorGUILayout.EndHorizontal();

            string fullPath = AssetFolders.ResolveProjectPath(property.stringValue);
            if (!File.Exists(fullPath))
            {
                EditorGUILayout.HelpBox("Fichier introuvable : " + fullPath, MessageType.Error);
            }

            if (browse)
            {
                string startFolder = File.Exists(fullPath) ? Path.GetDirectoryName(fullPath) : AssetFolders.ProjectRoot;
                string chosen = EditorUtility.OpenFilePanel(label, startFolder, "png");
                if (!string.IsNullOrEmpty(chosen))
                {
                    property.stringValue = AssetFolders.ToProjectRelative(chosen);
                    property.serializedObject.ApplyModifiedProperties();
                }

                // La fenêtre de choix a interrompu le dessin de l'inspecteur : on recommence proprement.
                GUIUtility.ExitGUI();
            }
        }

        // Rappelle la taille réelle du terrain : pratique pour vérifier l'échelle (ta hutte de 8 m…).
        private void DrawSizeInfo()
        {
            string path = AssetFolders.ResolveProjectPath(colorMapPath.stringValue);
            if (!MapImage.TryReadPngSize(path, out int width, out int height))
            {
                return;
            }

            float pixelSize = metersPerPixel.floatValue;
            EditorGUILayout.HelpBox(
                $"Dessin de {width} x {height} pixels → terrain de {width * pixelSize:0} x {height * pixelSize:0} m " +
                $"(1 pixel = {pixelSize * 100f:0.#} cm).",
                MessageType.Info);
        }

        private static void GenerateWithConfirmation(TerrainMapSettings settings)
        {
            if (TerrainMapGenerator.FindRoot(settings.TerrainName) != null)
            {
                bool confirmed = EditorUtility.DisplayDialog("Régénérer le terrain ?",
                    $"« {settings.TerrainName} » existe déjà dans la scène. Le régénérer remplace son relief, ses sols, " +
                    "ses arbres, son eau, ses rochers et ses repères (les retouches faites à la main seront perdues).",
                    "Régénérer", "Annuler");
                if (!confirmed)
                {
                    return;
                }
            }

            TerrainMapGenerator.Generate(settings);
        }
    }
}
