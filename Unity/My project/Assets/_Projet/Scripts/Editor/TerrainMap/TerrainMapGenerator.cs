using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ShroomWitch
{
    /// <summary>
    /// Transforme une fiche TerrainMapSettings en vrai terrain dans la scène ouverte :
    /// lit les deux dessins, lance le calcul (TerrainMapBuilder), puis crée ou met à jour
    /// le terrain Unity (relief, sols), l'eau, et des ronds au sol qui marquent
    /// l'emplacement des arbres, rochers et points spéciaux (tant qu'aucun modèle 3D n'est choisi).
    /// </summary>
    public static class TerrainMapGenerator
    {
        private const string ProgressTitle = "Génération du terrain";
        private const string TerrainObjectName = "Terrain";
        private const string WaterGroupName = "Eau";
        private const string RockGroupName = "Rochers";
        private const string MarkerGroupName = "Repères au sol";
        private const string LandmarkGroupName = "Points spéciaux";
        private const string LandmarkDiscName = "Rond";

        // Objets marqués « EditorOnly » : visibles dans l'éditeur, retirés automatiquement du jeu final.
        private const string EditorOnlyTag = "EditorOnly";

        // Couleurs des ronds de repère, bien visibles sur l'herbe.
        private static readonly Color SingleTreeMarkerColor = new Color(0.95f, 0.55f, 0.1f);
        private static readonly Color ForestTreeMarkerColor = new Color(0.45f, 0.9f, 0.35f);
        private static readonly Color RockMarkerColor = new Color(0.92f, 0.92f, 0.92f);
        private static readonly Color BuildingMarkerColor = new Color(0.85f, 0.15f, 0.15f);
        private static readonly Color PointMarkerColor = new Color(1f, 0.85f, 0.1f);

        // Marge (en mètres) au-dessus et au-dessous du relief dans la boîte du terrain Unity.
        private const float HeightPadding = 1f;

        // Une répétition de texture tous les 10 mètres sur les surfaces plates (eau).
        private const float FlatUvScale = 0.1f;

        /// <summary>Objet racine du terrain dans la scène ouverte, ou null s'il n'existe pas encore.</summary>
        public static GameObject FindRoot(string name)
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                if (root.name == name)
                {
                    return root;
                }
            }

            return null;
        }

        /// <summary>Génère (ou régénère) le terrain. Renvoie faux en cas de problème (expliqué dans une fenêtre).</summary>
        public static bool Generate(TerrainMapSettings settings)
        {
            string colorPath = AssetFolders.ResolveProjectPath(settings.ColorMapPath);
            string heightPath = AssetFolders.ResolveProjectPath(settings.HeightMapPath);
            string problem = FindSettingsProblem(settings, colorPath, heightPath);
            if (problem != null)
            {
                EditorUtility.DisplayDialog(ProgressTitle, problem, "OK");
                return false;
            }

            try
            {
                ShowProgress("Lecture des dessins", 0f);
                MapImage colorMap = LoadImage(colorPath);
                MapImage heightMap = LoadImage(heightPath);

                GameObject singleTree = settings.Trees.SingleTreePrefab;
                List<GameObject> forestTrees = NonNull(settings.Trees.ForestTreePrefabs);

                // Sans modèle de forêt, on calcule quand même les emplacements (pour les ronds).
                var builder = new TerrainMapBuilder(colorMap, heightMap, colorMap.Width * settings.MetersPerPixel,
                    settings.Seed, settings.Zones, settings.Relief, settings.Ground, settings.Water, settings.Trees,
                    settings.Rocks, settings.Landmarks, Mathf.Max(1, forestTrees.Count));
                TerrainMapResult result = builder.Build((step, progress) => ShowProgress(step, progress * 0.85f));

                ShowProgress("Création du terrain Unity", 0.88f);
                var placeholders = new PlaceholderAssets(settings.PlaceholderFolder);
                AssetFolders.Ensure(settings.OutputFolder);
                TerrainData data = LoadOrCreateTerrainData(settings);
                float baseHeight = ApplyHeights(data, result);
                ApplyGround(data, result, settings, placeholders);
                ApplyTrees(data, result, singleTree, forestTrees,
                    out List<TreePlacement> singleTreeMarkers, out List<TreePlacement> forestTreeMarkers);
                EditorUtility.SetDirty(data);

                ShowProgress("Mise en place dans la scène", 0.94f);
                GameObject root = FindRoot(settings.TerrainName);
                if (root == null)
                {
                    root = new GameObject(settings.TerrainName);
                }

                SetupTerrain(root, data, baseHeight, settings.Trees.ViewDistance);
                BuildWater(root, result, settings, placeholders);
                BuildRocks(root, result, settings);
                BuildGroundMarkers(root, result, settings, placeholders, singleTreeMarkers, forestTreeMarkers);
                BuildLandmarks(root, result, placeholders);

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(root.scene);
                Selection.activeGameObject = root;
                LogSummary(settings, result);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog(ProgressTitle, "La génération a échoué : " + exception.Message, "OK");
                return false;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static string FindSettingsProblem(TerrainMapSettings settings, string colorPath, string heightPath)
        {
            if (!File.Exists(colorPath))
            {
                return $"Dessin des zones introuvable :\n{colorPath}";
            }

            if (!File.Exists(heightPath))
            {
                return $"Dessin du relief introuvable :\n{heightPath}";
            }

            if (settings.Zones.Count == 0)
            {
                return "La légende est vide : ajoute au moins une couleur.";
            }

            if (settings.Ground.Layers.Count == 0)
            {
                return "La liste des sols est vide : ajoute au moins une couche de sol.";
            }

            if (!AssetFolders.IsAssetPath(settings.OutputFolder) || !AssetFolders.IsAssetPath(settings.PlaceholderFolder))
            {
                return "Les dossiers de sortie doivent être dans le dossier Assets (ex. « Assets/_Projet/Terrains/Refuge »).";
            }

            if (string.IsNullOrWhiteSpace(settings.TerrainName))
            {
                return "Donne un nom au terrain.";
            }

            return null;
        }

        private static void ShowProgress(string step, float progress)
        {
            EditorUtility.DisplayProgressBar(ProgressTitle, step, progress);
        }

        // Lit un PNG (ou JPG) pixel par pixel, sans passer par l'import des textures d'Unity.
        private static MapImage LoadImage(string path)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(File.ReadAllBytes(path)))
                {
                    throw new InvalidDataException($"Impossible de lire l'image « {path} » (il faut un PNG ou un JPG).");
                }

                return new MapImage(texture.width, texture.height, texture.GetPixels32());
            }
            finally
            {
                Object.DestroyImmediate(texture);
            }
        }

        private static List<GameObject> NonNull(IReadOnlyList<GameObject> prefabs)
        {
            var list = new List<GameObject>();
            if (prefabs == null)
            {
                return list;
            }

            foreach (GameObject prefab in prefabs)
            {
                if (prefab != null)
                {
                    list.Add(prefab);
                }
            }

            return list;
        }

        // Le fichier de terrain est créé avant d'être rempli : Unity y range ainsi correctement la peinture des sols.
        private static TerrainData LoadOrCreateTerrainData(TerrainMapSettings settings)
        {
            string path = $"{settings.OutputFolder.TrimEnd('/')}/{AssetFolders.SafeFileName(settings.TerrainName)}_Terrain.asset";
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(path);
            if (data != null)
            {
                return data;
            }

            data = new TerrainData();
            AssetDatabase.CreateAsset(data, path);
            return data;
        }

        // Unity range les hauteurs entre 0 et 1 dans une boîte : on choisit la boîte qui contient tout le relief.
        // Renvoie la hauteur du bas de la boîte (le terrain est posé à cette hauteur).
        private static float ApplyHeights(TerrainData data, TerrainMapResult result)
        {
            FloatGrid heights = result.Heights;
            float bottom = Mathf.Floor(heights.Min() - HeightPadding);
            float top = Mathf.Ceil(heights.Max() + HeightPadding);
            float range = Mathf.Max(1f, top - bottom);

            // La résolution doit être réglée avant la taille : la changer remet la taille à jour.
            data.heightmapResolution = heights.Width;
            data.size = new Vector3(result.Width, range, result.Depth);

            var normalized = new float[heights.Height, heights.Width];
            for (int z = 0; z < heights.Height; z++)
            {
                for (int x = 0; x < heights.Width; x++)
                {
                    normalized[z, x] = Mathf.Clamp01((heights[x, z] - bottom) / range);
                }
            }

            data.SetHeights(0, 0, normalized);
            return bottom;
        }

        private static void ApplyGround(TerrainData data, TerrainMapResult result, TerrainMapSettings settings,
            PlaceholderAssets placeholders)
        {
            int layerCount = result.GroundWeights.Length;
            var layers = new TerrainLayer[layerCount];
            for (int i = 0; i < layerCount; i++)
            {
                GroundLayerSettings layerSettings = settings.Ground.Layers[i];
                layers[i] = layerSettings.TerrainLayer != null
                    ? layerSettings.TerrainLayer
                    : placeholders.GetGroundLayer(layerSettings);
            }

            int resolution = result.GroundResolution;
            data.alphamapResolution = resolution;
            data.terrainLayers = layers;

            var maps = new float[resolution, resolution, layerCount];
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    for (int layer = 0; layer < layerCount; layer++)
                    {
                        maps[z, x, layer] = result.GroundWeights[layer][z * resolution + x];
                    }
                }
            }

            data.SetAlphamaps(0, 0, maps);
        }

        // Les arbres dont le modèle est choisi sont plantés dans le terrain ; les autres reviennent
        // dans les listes "markers" pour être marqués par un rond au sol.
        private static void ApplyTrees(TerrainData data, TerrainMapResult result, GameObject singleTree,
            List<GameObject> forestTrees, out List<TreePlacement> singleTreeMarkers, out List<TreePlacement> forestTreeMarkers)
        {
            var prototypes = new List<TreePrototype>();
            int singleIndex = -1;
            int forestStart = -1;
            if (singleTree != null)
            {
                singleIndex = prototypes.Count;
                prototypes.Add(new TreePrototype { prefab = singleTree });
            }

            if (forestTrees.Count > 0)
            {
                forestStart = prototypes.Count;
                foreach (GameObject tree in forestTrees)
                {
                    prototypes.Add(new TreePrototype { prefab = tree });
                }
            }

            singleTreeMarkers = new List<TreePlacement>();
            forestTreeMarkers = new List<TreePlacement>();
            var instances = new List<TreeInstance>();

            foreach (TreePlacement tree in result.Trees)
            {
                bool isSingle = tree.Prototype == TreePlacement.SingleTreePrototype;
                int index = isSingle ? singleIndex : (forestStart < 0 ? -1 : forestStart + tree.Prototype - 1);
                if (index < 0)
                {
                    (isSingle ? singleTreeMarkers : forestTreeMarkers).Add(tree);
                    continue;
                }

                instances.Add(new TreeInstance
                {
                    // Position en fractions de la taille du terrain (0 à 1) ; la hauteur est recalée sur le sol.
                    position = new Vector3(tree.Position.x / result.Width, 0f, tree.Position.y / result.Depth),
                    prototypeIndex = index,
                    rotation = tree.Rotation,
                    widthScale = tree.Scale,
                    heightScale = tree.Scale,
                    color = Color.white,
                    lightmapColor = Color.white,
                });
            }

            // On vide d'abord les anciens arbres : ils pourraient utiliser des modèles qui ne sont plus dans la liste.
            data.SetTreeInstances(new TreeInstance[0], false);
            data.treePrototypes = prototypes.ToArray();
            data.SetTreeInstances(instances.ToArray(), true);
        }

        private static void SetupTerrain(GameObject root, TerrainData data, float baseHeight, float viewDistance)
        {
            Terrain terrain = null;
            Transform existing = root.transform.Find(TerrainObjectName);
            if (existing != null)
            {
                terrain = existing.GetComponent<Terrain>();
            }

            if (terrain == null)
            {
                GameObject terrainObject = Terrain.CreateTerrainGameObject(data);
                terrainObject.name = TerrainObjectName;
                terrainObject.transform.SetParent(root.transform, false);
                terrain = terrainObject.GetComponent<Terrain>();
            }

            terrain.terrainData = data;
            var collider = terrain.GetComponent<TerrainCollider>();
            if (collider != null)
            {
                collider.terrainData = data;
            }

            terrain.transform.localPosition = new Vector3(0f, baseHeight, 0f);
            terrain.drawInstanced = true;
            terrain.basemapDistance = viewDistance;
            terrain.treeDistance = viewDistance;
            terrain.treeBillboardDistance = viewDistance;
            terrain.treeMaximumFullLODCount = Mathf.Max(terrain.treeMaximumFullLODCount, data.treeInstanceCount);

            // Matériau de terrain du pipeline de rendu (URP), s'il n'y en a pas encore.
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            if (terrain.materialTemplate == null && pipeline != null && pipeline.defaultTerrainMaterial != null)
            {
                terrain.materialTemplate = pipeline.defaultTerrainMaterial;
            }
        }

        private static void BuildWater(GameObject root, TerrainMapResult result, TerrainMapSettings settings,
            PlaceholderAssets placeholders)
        {
            Transform group = RecreateGroup(root, WaterGroupName);
            Material material = settings.Water.Material != null
                ? settings.Water.Material
                : placeholders.GetWaterMaterial(settings.Water.PlaceholderColor);

            string meshFolder = settings.OutputFolder.TrimEnd('/') + "/Eau";
            string prefix = AssetFolders.SafeFileName(settings.TerrainName) + "_Eau_";
            AssetFolders.Ensure(meshFolder);

            for (int i = 0; i < result.Waters.Count; i++)
            {
                WaterBody body = result.Waters[i];
                Mesh mesh = SaveFlatMesh($"{meshFolder}/{prefix}{i + 1}.asset", $"{prefix}{i + 1}", body.Vertices, body.Triangles);
                GameObject water = CreateMeshObject($"Eau {i + 1}", group, mesh, material);
                water.transform.localPosition = new Vector3(0f, body.Surface, 0f);
            }

            // Supprime les surfaces d'eau d'une génération précédente qui avait plus de plans d'eau.
            for (int index = result.Waters.Count + 1; ; index++)
            {
                string stalePath = $"{meshFolder}/{prefix}{index}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(stalePath) == null)
                {
                    break;
                }

                AssetDatabase.DeleteAsset(stalePath);
            }
        }

        // Rochers 3D seulement si un modèle est choisi (sinon ils sont marqués par des ronds).
        private static void BuildRocks(GameObject root, TerrainMapResult result, TerrainMapSettings settings)
        {
            GameObject prefab = settings.Rocks.Prefab;
            if (prefab == null || result.Rocks.Count == 0)
            {
                RemoveGroup(root, RockGroupName);
                return;
            }

            Transform group = RecreateGroup(root, RockGroupName);
            for (int i = 0; i < result.Rocks.Count; i++)
            {
                RockPlacement rock = result.Rocks[i];
                var instance = PrefabUtility.InstantiatePrefab(prefab, group) as GameObject;
                if (instance == null)
                {
                    instance = Object.Instantiate(prefab, group);
                }

                instance.name = $"Rocher {i + 1}";
                instance.transform.localPosition = new Vector3(rock.Position.x,
                    rock.GroundHeight - rock.Size * settings.Rocks.Sink, rock.Position.y);
                instance.transform.localRotation = Quaternion.Euler(rock.TiltDegrees.x, rock.YawDegrees, rock.TiltDegrees.y);
                instance.transform.localScale = Vector3.one * rock.Size;
            }
        }

        // Ronds de couleur au sol : un seul maillage par sorte (des milliers de ronds restent légers).
        private static void BuildGroundMarkers(GameObject root, TerrainMapResult result, TerrainMapSettings settings,
            PlaceholderAssets placeholders, List<TreePlacement> singleTrees, List<TreePlacement> forestTrees)
        {
            Transform group = RecreateGroup(root, MarkerGroupName);
            group.gameObject.tag = EditorOnlyTag;

            string folder = settings.OutputFolder.TrimEnd('/') + "/Reperes";
            string prefix = AssetFolders.SafeFileName(settings.TerrainName) + "_Reperes_";
            float treeRadius = settings.Trees.MarkerRadius;

            var singleDiscs = new List<(Vector2 center, float radius)>();
            foreach (TreePlacement tree in singleTrees)
            {
                singleDiscs.Add((tree.Position, treeRadius));
            }

            var forestDiscs = new List<(Vector2 center, float radius)>();
            foreach (TreePlacement tree in forestTrees)
            {
                forestDiscs.Add((tree.Position, treeRadius));
            }

            var rockDiscs = new List<(Vector2 center, float radius)>();
            if (settings.Rocks.Prefab == null)
            {
                foreach (RockPlacement rock in result.Rocks)
                {
                    rockDiscs.Add((rock.Position, rock.Size * 0.5f));
                }
            }

            AddMarkerLayer(group, "Grands arbres", $"{folder}/{prefix}Grands_arbres.asset", "Repere_grand_arbre",
                SingleTreeMarkerColor, singleDiscs, result.Heights, placeholders);
            AddMarkerLayer(group, "Arbres de forêt", $"{folder}/{prefix}Foret.asset", "Repere_foret",
                ForestTreeMarkerColor, forestDiscs, result.Heights, placeholders);
            AddMarkerLayer(group, "Rochers", $"{folder}/{prefix}Rochers.asset", "Repere_rocher",
                RockMarkerColor, rockDiscs, result.Heights, placeholders);
        }

        private static void AddMarkerLayer(Transform group, string objectName, string meshPath, string materialName,
            Color color, List<(Vector2 center, float radius)> discs, FloatGrid heights, PlaceholderAssets placeholders)
        {
            if (discs.Count == 0)
            {
                if (AssetDatabase.LoadAssetAtPath<Mesh>(meshPath) != null)
                {
                    AssetDatabase.DeleteAsset(meshPath);
                }

                return;
            }

            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            foreach ((Vector2 center, float radius) in discs)
            {
                GroundMarkerMesh.AddDisc(center, radius, heights, Vector3.zero, vertices, triangles);
            }

            AssetFolders.Ensure(Path.GetDirectoryName(meshPath));
            Mesh mesh = SaveFlatMesh(meshPath, Path.GetFileNameWithoutExtension(meshPath), vertices, triangles);
            CreateMeshObject(objectName, group, mesh, placeholders.GetColorMaterial(materialName, color));
        }

        // Un objet vide par point spécial, posé sur le sol aplani, avec un rond de la taille de la tache rouge.
        private static void BuildLandmarks(GameObject root, TerrainMapResult result, PlaceholderAssets placeholders)
        {
            Transform group = RecreateGroup(root, LandmarkGroupName);
            Material buildingMaterial = placeholders.GetColorMaterial("Repere_batiment", BuildingMarkerColor);
            Material pointMaterial = placeholders.GetColorMaterial("Repere_point", PointMarkerColor);
            int buildingCount = 0;
            int pointCount = 0;

            foreach (LandmarkPlacement landmark in result.Landmarks)
            {
                string name = landmark.IsBuilding
                    ? $"Bâtiment {++buildingCount} ({landmark.Size.x:0} x {landmark.Size.y:0} m)"
                    : $"Repère {++pointCount}";
                var marker = new GameObject(name);
                marker.transform.SetParent(group, false);
                var position = new Vector3(landmark.Center.x, landmark.GroundHeight, landmark.Center.y);
                marker.transform.localPosition = position;

                // Le rond est calculé en mètres sur le terrain, puis ramené autour de l'objet.
                var vertices = new List<Vector3>();
                var triangles = new List<int>();
                float radius = 0.5f * Mathf.Max(landmark.Size.x, landmark.Size.y);
                GroundMarkerMesh.AddDisc(landmark.Center, radius, result.Heights, -position, vertices, triangles);
                Mesh mesh = BuildFlatMesh(name, vertices, triangles);

                GameObject disc = CreateMeshObject(LandmarkDiscName, marker.transform, mesh,
                    landmark.IsBuilding ? buildingMaterial : pointMaterial);
                disc.tag = EditorOnlyTag;
            }
        }

        private static GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var gameObject = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            gameObject.transform.SetParent(parent, false);
            gameObject.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = gameObject.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return gameObject;
        }

        // Maillage tourné vers le ciel (eau, ronds), enregistré comme fichier pour ne pas alourdir la scène.
        private static Mesh SaveFlatMesh(string path, string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew)
            {
                mesh = new Mesh();
            }

            FillFlatMesh(mesh, name, vertices, triangles);
            if (isNew)
            {
                AssetDatabase.CreateAsset(mesh, path);
            }
            else
            {
                EditorUtility.SetDirty(mesh);
            }

            return mesh;
        }

        // Petit maillage gardé dans la scène (pour les quelques ronds des points spéciaux).
        private static Mesh BuildFlatMesh(string name, List<Vector3> vertices, List<int> triangles)
        {
            var mesh = new Mesh();
            FillFlatMesh(mesh, name, vertices, triangles);
            return mesh;
        }

        private static void FillFlatMesh(Mesh mesh, string name, List<Vector3> vertices, List<int> triangles)
        {
            mesh.Clear();
            mesh.name = name;
            mesh.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);

            var normals = new List<Vector3>(vertices.Count);
            var uvs = new List<Vector2>(vertices.Count);
            foreach (Vector3 vertex in vertices)
            {
                normals.Add(Vector3.up);
                uvs.Add(new Vector2(vertex.x, vertex.z) * FlatUvScale);
            }

            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.RecalculateBounds();
        }

        // Supprime l'ancien groupe d'objets générés et en crée un vide.
        private static Transform RecreateGroup(GameObject root, string name)
        {
            RemoveGroup(root, name);
            var group = new GameObject(name);
            group.transform.SetParent(root.transform, false);
            return group.transform;
        }

        private static void RemoveGroup(GameObject root, string name)
        {
            Transform old = root.transform.Find(name);
            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }
        }

        private static void LogSummary(TerrainMapSettings settings, TerrainMapResult result)
        {
            Debug.Log($"Terrain « {settings.TerrainName} » généré : {result.Width:0} x {result.Depth:0} m " +
                $"(1 pixel = {result.MetersPerPixel * 100f:0.#} cm), relief de {result.Heights.Min():0.#} à {result.Heights.Max():0.#} m, " +
                $"{result.Trees.Count} arbres, {result.Waters.Count} plan(s) d'eau, {result.Rocks.Count} rochers, " +
                $"{result.Landmarks.Count} point(s) spécial(aux).");

            foreach (string warning in result.Warnings)
            {
                Debug.LogWarning(warning);
            }
        }
    }
}
