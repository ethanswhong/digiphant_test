using System;
using System.IO;
using System.Linq;
using StudentStarter.Savannah;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace DigiPhant.Editor
{
    public static class SojuphantGameplaySetup
    {
        const string Folder = "Assets/DigiPhant/Gameplay";
        const string RootName = "Sojuphant Gameplay";

        [MenuItem("DigiPhant/Update Drinking Well Prefabs")]
        public static void UpdateWellPrefabs()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            foreach (string name in new[] { "Soju", "Makgeolli", "Maekju" })
            {
                string path = Folder + "/" + name + " Station.prefab";
                var prefab = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var station = prefab.GetComponent<SojuphantStation>();
                    station.EnsureWellBarrier();
                    var material = FestivalLiquidMaterial(name);
                    if (material) station.liquid.GetComponent<Renderer>().sharedMaterial = material;
                    if (!PrefabUtility.SaveAsPrefabAsset(prefab, path)) throw new IOException("Could not update " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(prefab); }
            }
            AssetDatabase.SaveAssets();
        }

        [MenuItem("DigiPhant/Install Sojuphant Gameplay in Reference Scene")]
        public static void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Exit Play mode first.");
            var scene = EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
            if (scene.GetRootGameObjects().Any(root => root.name == RootName))
                throw new InvalidOperationException("Gameplay is already installed in the reference scene.");
            var course = scene.GetRootGameObjects().Single(root => root.name == SavannahCourseGenerator.RootName);
            var controller = Object.FindAnyObjectByType<DigiPhantController>();
            controller.simplifiedTeamControls = true;
            Directory.CreateDirectory(Folder);
            AssetDatabase.Refresh();

            var tiles = Material("Basin charcoal", new Color(.12f, .26f, .24f));
            var sand = Material("Ivory trim", new Color(.96f, .88f, .67f));
            var label = Material("Sign midnight", new Color(.035f, .11f, .12f));
            var mint = Material("Finish mint", new Color(.22f, .81f, .57f));
            var gold = Material("Finish gold", new Color(.95f, .57f, .18f));
            var rim = BasinRim();
            var soju = CreateStation("Soju", "소주", new Color(.18f, .81f, .39f),
                new Color(.56f, .89f, .89f), new Color(.07f, .48f, .20f), .35f, rim, tiles, sand, label);
            var makk = CreateStation("Makgeolli", "막걸리", new Color(.99f, .88f, .62f),
                new Color(.98f, .94f, .76f), new Color(.95f, .91f, .71f), .43f, rim, tiles, sand, label);
            var beer = CreateStation("Maekju", "맥주", new Color(1f, .68f, .24f),
                new Color(.94f, .57f, .11f), new Color(.53f, .25f, .08f), .37f, rim, tiles, sand, label);

            var rootObject = new GameObject(RootName);
            var root = rootObject.transform;
            root.SetPositionAndRotation(course.transform.position, course.transform.rotation);
            var game = rootObject.AddComponent<SojuphantGame>();
            rootObject.AddComponent<SojuphantGameHud>();
            game.controller = controller;

            SojuphantStation Place(GameObject prefab, string id, float x, float z, Vector3 offset)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root);
                instance.transform.localPosition = new Vector3(x, 0, z);
                var station = instance.GetComponent<SojuphantStation>();
                station.stationId = id;
                station.practiceOffset = offset;
                PrefabUtility.RecordPrefabInstancePropertyModifications(station);
                return station;
            }
            game.stations = new[]
            {
                Place(soju, "soju-entry", -7, 1.5f, Vector3.forward * 4.5f),
                Place(makk, "makgeolli-west", -23.5f, -6, Vector3.right * 4.5f),
                Place(beer, "maekju-south", 0, -21.5f, Vector3.forward * 4.5f),
                Place(soju, "soju-east", 23.5f, 7, Vector3.left * 4.5f)
            };

            var marker = course.transform.Find("Landmarks (4, decorative)/04 Finish marker");
            if (!marker) throw new InvalidOperationException("Savannah finish marker missing.");
            var finish = new GameObject("Sojuphant finish plane").transform;
            finish.SetParent(root, false);
            finish.SetPositionAndRotation(marker.position, marker.rotation);
            game.finish = finish;
            for (int i = 0; i < 10; i++)
            {
                Part(finish, "Finish stripe", PrimitiveType.Cube,
                    new Vector3((i - 4.5f) * .57f, .052f, 0), new Vector3(.57f, .012f, .29f), i % 2 == 0 ? mint : sand);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                Part(finish, "Finish lantern base", PrimitiveType.Cylinder,
                    new Vector3(side * 3.33f, .14f, .42f), new Vector3(.47f, .14f, .47f), tiles);
                Part(finish, "Finish lantern", PrimitiveType.Sphere,
                    new Vector3(side * 3.33f, .45f, .42f), new Vector3(.42f, .48f, .42f), gold);
            }
            Label(finish, "Finish sign", "FINISH", new Vector3(0, 4.02f, -.05f), .12f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save gameplay scene.");
            AssetDatabase.SaveAssets();
            Debug.Log("SOJUPHANT_GAME_INSTALLED | four reusable station instances and finish plane");
        }

        static GameObject CreateStation(string name, string korean, Color accent, Color liquidColor,
            Color bottleColor, float bottleWidth, Mesh rim, Material tiles, Material sand, Material label)
        {
            var root = new GameObject(name + " Station");
            var station = root.AddComponent<SojuphantStation>();
            station.beverage = name;
            station.korean = korean;
            station.accent = accent;
            station.stationId = name.ToLowerInvariant();
            var color = Material(name + " accent", accent);
            var drink = FestivalLiquidMaterial(name);
            if (!drink) drink = Material(name + " liquid", liquidColor, .63f);
            var bottle = Material(name + " bottle", bottleColor);
            Part(root.transform, "Basin base", PrimitiveType.Cylinder, new Vector3(0, .20f, 0), new Vector3(2.75f, .19f, 2.75f), tiles);
            Part(root.transform, "Trim band", PrimitiveType.Cylinder, new Vector3(0, .245f, 0), new Vector3(2.82f, .065f, 2.82f), color);
            var ring = new GameObject("Basin rim");
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0, .52f, 0);
            ring.AddComponent<MeshFilter>().sharedMesh = rim;
            ring.AddComponent<MeshRenderer>().sharedMaterial = sand;
            station.liquid = Part(root.transform, "Visible liquid", PrimitiveType.Cylinder,
                new Vector3(0, .46f, 0), new Vector3(2.52f, .015f, 2.52f), drink).transform;
            station.indicator = Part(root.transform, "Service beacon", PrimitiveType.Sphere,
                new Vector3(-.92f, .71f, .78f), Vector3.one * .24f, color);

            var bottleRoot = new GameObject("Unbranded " + name + " bottle").transform;
            bottleRoot.SetParent(root.transform, false);
            bottleRoot.localPosition = new Vector3(.91f, .38f, .68f);
            Part(bottleRoot, "Body", PrimitiveType.Cylinder, new Vector3(0, .28f, 0),
                new Vector3(bottleWidth, .28f, bottleWidth), bottle);
            Part(bottleRoot, "Shoulder", PrimitiveType.Sphere, new Vector3(0, .57f, 0),
                new Vector3(bottleWidth, .25f, bottleWidth), bottle);
            Part(bottleRoot, "Neck", PrimitiveType.Cylinder, new Vector3(0, .73f, 0), new Vector3(.15f, .16f, .15f), bottle);
            Part(bottleRoot, "Cap", PrimitiveType.Cylinder, new Vector3(0, .90f, 0), new Vector3(.20f, .034f, .20f), color);
            Part(bottleRoot, "Paper band", PrimitiveType.Cylinder, new Vector3(0, .30f, 0),
                new Vector3(bottleWidth + .012f, .105f, bottleWidth + .012f), sand);

            station.sign = new GameObject("Beverage placard").transform;
            station.sign.SetParent(root.transform, false);
            station.sign.localPosition = new Vector3(0, 1.08f, 1.02f);
            Part(station.sign, "Board", PrimitiveType.Cube, Vector3.zero, new Vector3(2.43f, .57f, .09f), label);
            Part(station.sign, "Board accent", PrimitiveType.Cube, new Vector3(0, -.25f, -.053f), new Vector3(2.35f, .05f, .012f), color);
            station.signText = Label(station.sign, "English and Korean",
                name.ToUpperInvariant() + "  " + korean, new Vector3(0, .04f, -.056f), .063f);
            station.EnsureWellBarrier();
            string path = Folder + "/" + name + " Station.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            if (!prefab) throw new IOException("Could not save " + path);
            return prefab;
        }

        static Material FestivalLiquidMaterial(string station)
        {
            string material = station == "Soju" ? "Aqua soju fountain"
                : station == "Makgeolli" ? "Ivory makgeolli fountain" : "Amber beer fountain";
            return AssetDatabase.LoadAssetAtPath<Material>("Assets/DigiPhant/Art/Festival/Materials/" + material + ".mat");
        }

        static TextMesh Label(Transform parent, string name, string text, Vector3 position, float size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var label = go.AddComponent<TextMesh>();
            label.text = text;
            label.characterSize = size;
            label.fontSize = 56;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.color = new Color(1, .95f, .79f);
            return label;
        }

        static Mesh BasinRim()
        {
            const string path = Folder + "/Basin Rim.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;
            const int segments = 40, tube = 10;
            var vertices = new Vector3[segments * tube];
            var triangles = new int[vertices.Length * 6];
            for (int i = 0; i < segments; i++)
            for (int j = 0; j < tube; j++)
            {
                float azimuth = i * 2 * Mathf.PI / segments;
                float section = j * 2 * Mathf.PI / tube;
                float width = 1.31f + Mathf.Cos(section) * .13f;
                int a = i * tube + j;
                int b = (i + 1) % segments * tube + j;
                int c = i * tube + (j + 1) % tube;
                int d = (i + 1) % segments * tube + (j + 1) % tube;
                vertices[a] = new Vector3(Mathf.Cos(azimuth) * width, Mathf.Sin(section) * .13f, Mathf.Sin(azimuth) * width);
                int index = a * 6;
                triangles[index] = a; triangles[index + 1] = c; triangles[index + 2] = b;
                triangles[index + 3] = b; triangles[index + 4] = c; triangles[index + 5] = d;
            }
            mesh = new Mesh { name = "Basin Rim", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Material Material(string name, Color color, float smoothness = .17f)
        {
            string path = Folder + "/" + name + ".mat";
            var asset = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (asset) return asset;
            asset = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            asset.SetColor("_BaseColor", color);
            asset.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static Renderer Part(Transform parent, string name, PrimitiveType type, Vector3 position,
            Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            var renderer = part.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }
    }
}
