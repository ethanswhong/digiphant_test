using System;
using System.IO;
using System.Linq;
using StudentStarter.Savannah;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DigiPhant.Editor
{
    public static class SojuphantBottleVillage
    {
        const string Folder = "Assets/DigiPhant/Art/BottleVillage";
        const string RootName = "Sojuphant Bottle Village";
        const string ReflectionPath = Folder + "/Village reflection.exr";

        [MenuItem("DigiPhant/Apply Bottle Village Art to Open Scene")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded || scene.isDirty || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Open a saved Savannah scene in Edit mode before applying the village.");
            var course = scene.GetRootGameObjects().Single(root => root.name == SavannahCourseGenerator.RootName);
            var ground = course.transform.Find("Ground").GetComponent<MeshFilter>();
            var road = course.transform.Find("Open path").GetComponent<MeshFilter>();
            var refRoot = scene.GetRootGameObjects().SingleOrDefault(root => root.name == RootName);
            if (refRoot) Object.DestroyImmediate(refRoot);
            Directory.CreateDirectory(Folder + "/Materials");
            Directory.CreateDirectory(Folder + "/Prefabs");
            AssetDatabase.Refresh();

            var clay = Lit("Terracotta paving", new Color(1, .93f, .83f), .19f, surface: "Pavers");
            var steppe = Lit("Dry savannah", new Color(.93f, .96f, .81f), .12f, surface: "Steppe");
            var cedar = Lit("Cedar boards", new Color(1, .92f, .77f), .28f, surface: "Cedar");
            var stone = Lit("Sandstone", new Color(1, .96f, .84f), .24f, surface: "Sandstone");
            var brass = Lit("Brushed brass", new Color(.82f, .52f, .22f), .48f, .58f);
            var bronze = Lit("Dark bronze", new Color(.12f, .20f, .18f), .42f, .35f);
            var cream = Lit("Linen", new Color(1, .86f, .63f), .23f);
            var windows = Lit("Lit amber window", new Color(1, .69f, .26f), .62f);
            windows.SetColor("_EmissionColor", new Color(.32f, .12f, .025f));
            windows.EnableKeyword("_EMISSION");
            var green = Glass("Soju green glass", new Color(.10f, .55f, .30f, .66f));
            var amber = Glass("Maekju amber glass", new Color(.63f, .25f, .067f, .72f));
            var porcelain = Lit("Makgeolli glazed ceramic", new Color(.91f, .84f, .66f), .72f);
            var teal = Lit("Celadon fabric", new Color(.11f, .47f, .37f), .22f);
            var red = Lit("Rust fabric", new Color(.64f, .25f, .15f), .22f);

            ProjectOnGround(ground, steppe, "Textured savannah ground", 8);
            ProjectOnGround(road, clay, "Textured terracotta course", 5);
            foreach (var renderer in course.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (renderer.name is "Stone bowl") renderer.sharedMaterial = stone;
                if (renderer.name is "Timber" or "Post") renderer.sharedMaterial = cedar;
            }

            var root = new GameObject(RootName).transform;
            root.SetPositionAndRotation(course.transform.position, course.transform.rotation);
            var houseRow = Group(root, "Bottle houses", Vector3.zero);
            var profiles = new[]
            {
                Profile("Round soju bottle", new[] { (0f, .80f), (.08f, .97f), (.20f, 1f), (2.52f, 1f),
                    (2.77f, .96f), (3.12f, .76f), (3.48f, .37f), (3.66f, .30f), (4.30f, .30f), (4.38f, .35f) }),
                Profile("Fluted makgeolli bottle", new[] { (0f, .90f), (.10f, 1f), (.68f, 1.08f), (1.58f, 1.13f),
                    (2.20f, 1.08f), (2.74f, .94f), (3.17f, .70f), (3.45f, .40f), (3.86f, .36f), (3.95f, .42f) }),
                Profile("Long-neck maekju bottle", new[] { (0f, .80f), (.09f, .92f), (.25f, .96f), (2.38f, .96f),
                    (2.74f, .90f), (3.06f, .64f), (3.50f, .31f), (4.43f, .29f), (4.55f, .34f) })
            };
            var houses = new[]
            {
                SaveHouse("Soju Tea House", "소주  /  SOJU", profiles[0], green, teal, cedar, stone, brass, bronze, cream, windows, 4.39f),
                SaveHouse("Makgeolli Courtyard", "막걸리  /  MAKGEOLLI", profiles[1], porcelain, red, cedar, stone, brass, bronze, cream, windows, 3.96f),
                SaveHouse("Maekju Workshop", "맥주  /  MAEKJU", profiles[2], amber, red, cedar, stone, brass, bronze, cream, windows, 4.56f)
            };
            Place(houseRow, houses[0], "East market / Soju", 7, 1, -84, 1.47f);
            Place(houseRow, houses[1], "East market / Makgeolli", 11.1f, -1.8f, -55, 1.04f);
            Place(houseRow, houses[2], "East market / Maekju", 6.7f, -5.9f, -122, 1.12f);
            Place(houseRow, houses[1], "West row / Makgeolli", -26, -14, 81, 1.38f);
            Place(houseRow, houses[0], "West row / Soju", -25.8f, -18.8f, 73, 1f);
            Place(houseRow, houses[2], "South wharf / Maekju", 5.9f, -24.6f, 12, 1.48f);
            Place(houseRow, houses[0], "South wharf / Soju", -9.6f, -24.2f, -9, 1.26f);
            Place(houseRow, houses[1], "South wharf / Makgeolli", -14.2f, -23.9f, 21, .94f);
            Place(houseRow, houses[2], "North lane / Maekju", 1.6f, 25.7f, 180, 1.31f);
            Place(houseRow, houses[1], "North lane / Makgeolli", 6.1f, 26.4f, 175, 1.07f);
            Place(houseRow, houses[0], "Finish view / Soju", -21, 25.5f, 145, 1.38f);
            Place(houseRow, houses[2], "East bend / Maekju", 26.4f, 1f, -91, 1.33f);
            Place(houseRow, houses[1], "East bend / Makgeolli", 26.2f, -4f, -73, 1.08f);

            var game = Object.FindAnyObjectByType<SojuphantGame>();
            var view = Object.FindAnyObjectByType<DigiPhantLocomotion>()?.followCamera;
            if (game)
            {
                foreach (var station in game.stations)
                {
                    foreach (var renderer in station.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        if (renderer.name is "Basin rim") renderer.sharedMaterial = stone;
                        if (renderer.name is "Basin base") renderer.sharedMaterial = bronze;
                        if (renderer.transform.parent.name.StartsWith("Unbranded", StringComparison.Ordinal)
                            && renderer.name is "Body" or "Shoulder" or "Neck")
                            renderer.sharedMaterial = station.beverage == "Soju" ? green : station.beverage == "Maekju" ? amber : porcelain;
                    }
                    SetFont(station.signText, SojuphantTypography.Body);
                    if (view)
                    {
                        var facing = station.sign.position - view.transform.position;
                        facing.y = 0;
                        if (facing.sqrMagnitude > .001f) station.sign.rotation = Quaternion.LookRotation(facing);
                    }
                }
                var finishLabel = game.finish.GetComponentInChildren<TextMesh>();
                if (finishLabel) SetFont(finishLabel, SojuphantTypography.Display);
            }

            ApplySigns(scene);
            AddLandscape(root, houseRow, steppe);
            SetLighting(scene);
            if (view) view.clearFlags = CameraClearFlags.Skybox;
            var probe = Group(root, "Bottle village reflection probe", new Vector3(1, 5, -3)).gameObject.AddComponent<ReflectionProbe>();
            probe.size = new Vector3(62, 22, 62);
            probe.boxProjection = true;
            probe.resolution = 128;
            probe.intensity = 1.15f;
            probe.farClipPlane = 70;
            probe.hdr = true;
            probe.mode = ReflectionProbeMode.Custom;
            probe.renderDynamicObjects = true;
            AssetDatabase.SaveAssets();
            var cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && Lightmapping.BakeReflectionProbe(probe, ReflectionPath))
            {
                AssetDatabase.ImportAsset(ReflectionPath, ImportAssetOptions.ForceSynchronousImport);
                cubemap = AssetDatabase.LoadAssetAtPath<Cubemap>(ReflectionPath);
            }
            if (cubemap) probe.customBakedTexture = cubemap;
            else
            {
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
                probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.IndividualFaces;
            }

            if (root.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("Village decorations must not add collision geometry.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the village scene.");
            Debug.Log("SOJUPHANT_BOTTLE_VILLAGE_OK | 13 houses, projected pavers and terrain, bilingual fonts, "
                + (cubemap ? "baked reflection cubemap" : "one-shot realtime reflection probe"));
        }

        public static void ApplyReferenceScene()
        {
            EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
            Apply();
        }

        [MenuItem("DigiPhant/Apply Bottle Village Signs to Open Scene")]
        public static void ApplySignsToOpenScene()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded || scene.isDirty
                || !scene.GetRootGameObjects().Any(root => root.name == RootName))
                throw new InvalidOperationException("Open a saved Bottle Village scene in Edit mode first.");
            ApplySigns(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save the sign update.");
            AssetDatabase.SaveAssets();
            Debug.Log("SOJUPHANT_SIGNS_OK | three illustrated sign styles on bottle houses and station placards");
        }

        static void ApplySigns(Scene scene)
        {
            var stations = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<SojuphantStation>()).ToArray();
            var designs = new[]
            {
                (beverage: "Soju", prefab: "Soju Tea House"),
                (beverage: "Makgeolli", prefab: "Makgeolli Courtyard"),
                (beverage: "Maekju", prefab: "Maekju Workshop")
            };
            foreach (var design in designs)
            {
                var artwork = SignMaterial(design.beverage);
                var served = Texture(design.beverage + " served sign");
                string prefabPath = Folder + "/Prefabs/" + design.prefab + ".prefab";
                var house = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    PlaceSignFace(house.transform.Find("Bottle shop sign"), artwork, true);
                    var name = house.transform.Find("Bilingual name").GetComponent<TextMesh>();
                    name.text = design.beverage.ToUpperInvariant();
                    name.GetComponent<MeshRenderer>().enabled = false;
                    PrefabUtility.SaveAsPrefabAsset(house, prefabPath);
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(house);
                }

                foreach (var station in stations.Where(station => station.beverage == design.beverage && station.sign && station.signText))
                {
                    var board = station.sign.Find("Board");
                    if (!board) continue;
                    station.signArtwork = PlaceSignFace(board, artwork, false);
                    station.servedSign = served;
                    station.signText.text = design.beverage.ToUpperInvariant();
                    var textRenderer = station.signText.GetComponent<MeshRenderer>();
                    textRenderer.enabled = false;
                    var signPosition = station.sign.localPosition;
                    signPosition.y = Mathf.Max(1.37f, signPosition.y);
                    station.sign.localPosition = signPosition;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(station.sign);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(station.signText);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(textRenderer);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(station);
                }
            }
        }

        static Material SignMaterial(string beverage)
        {
            var texture = Texture(beverage + " lettered sign");
            string materialPath = Folder + "/Materials/" + beverage + " painted sign.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (!material)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = beverage + " painted sign" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", .35f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetOverrideTag("RenderType", "TransparentCutout");
            EditorUtility.SetDirty(material);
            return material;
        }

        static MeshRenderer PlaceSignFace(Transform board, Material artwork, bool faceForward)
        {
            const string name = "Illustrated sign face";
            var face = board.Find(name);
            if (!face)
                face = Part(board, name, PrimitiveType.Quad, Vector3.zero, Vector3.one, artwork);
            face.localPosition = Vector3.forward * (faceForward ? .54f : -.54f);
            face.localRotation = faceForward ? Quaternion.Euler(0, 180, 0) : Quaternion.identity;
            face.localScale = new Vector3(.982f, faceForward ? .96f : .78f, 1);
            var renderer = face.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = artwork;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        static void SetLighting(Scene scene)
        {
            var sun = scene.GetRootGameObjects().Select(root => root.GetComponent<Light>())
                .FirstOrDefault(light => light && light.type == LightType.Directional);
            if (sun)
            {
                sun.color = new Color(1, .88f, .72f);
                sun.intensity = 1.48f;
                sun.shadowStrength = .78f;
                sun.transform.rotation = Quaternion.Euler(41, -36, 0);
                RenderSettings.sun = sun;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.61f, .73f, .82f);
            RenderSettings.ambientEquatorColor = new Color(.56f, .53f, .44f);
            RenderSettings.ambientGroundColor = new Color(.31f, .29f, .25f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.77f, .80f, .73f);
            RenderSettings.fogStartDistance = 36;
            RenderSettings.fogEndDistance = 105;
            const string skyPath = Folder + "/Materials/Golden afternoon sky.mat";
            var sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (!sky)
            {
                sky = new Material(Shader.Find("Skybox/Procedural")) { name = "Golden afternoon sky" };
                AssetDatabase.CreateAsset(sky, skyPath);
            }
            sky.SetFloat("_SunSize", .027f);
            sky.SetFloat("_AtmosphereThickness", 1.13f);
            sky.SetColor("_SkyTint", new Color(.64f, .64f, .64f));
            sky.SetColor("_GroundColor", new Color(.72f, .66f, .49f));
            sky.SetFloat("_Exposure", .88f);
            EditorUtility.SetDirty(sky);
            RenderSettings.skybox = sky;
        }

        static void AddLandscape(Transform root, Transform houses, Material steppe)
        {
            var surround = Group(root, "Savannah horizon and grasses", Vector3.zero);
            var apron = Part(surround, "Terrain beyond the course", PrimitiveType.Cube,
                new Vector3(0, -.16f, 0), new Vector3(265, .20f, 265), steppe);
            ProjectOnGround(apron.GetComponent<MeshFilter>(), steppe, "Horizon terrain", 8);
            apron.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var ridge = Lit("Distant sage ridge", new Color(.59f, .62f, .43f), .12f);
            var farRidge = Lit("Distant ochre ridge", new Color(.69f, .64f, .43f), .12f);
            var random = new System.Random(791);
            for (int i = 0; i < 14; i++)
            {
                float angle = (i * 26 + random.Next(-12, 12)) * Mathf.Deg2Rad;
                float distance = random.Next(44, 66);
                var hill = Part(surround, "Distant hill", PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(angle) * distance, -.7f, Mathf.Sin(angle) * distance),
                    new Vector3(random.Next(15, 29), random.Next(5, 11), random.Next(12, 24)),
                    i % 2 == 0 ? ridge : farRidge);
                hill.localRotation = Quaternion.Euler(0, random.Next(180), 0);
                hill.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            var grass = Lit("Dry olive grasses", new Color(.55f, .52f, .25f), .19f);
            grass.SetFloat("_Cull", (float)CullMode.Off);
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 420; i++)
            {
                var point = new Vector3(random.Next(-305, 306) * .1f, .022f, random.Next(-305, 306) * .1f);
                if (RouteDistance(point) < 4.15f || Enumerable.Range(0, houses.childCount).Select(houses.GetChild)
                    .Any(house => (house.localPosition - point).sqrMagnitude < 3.7f)) continue;
                for (int blade = 0; blade < 6; blade++)
                {
                    var direction = Quaternion.Euler(0, random.Next(360), 0) * Vector3.right;
                    var offset = direction * (random.Next(2, 17) * .01f);
                    var basePoint = point + offset;
                    int start = vertices.Count;
                    vertices.Add(basePoint - direction * .036f);
                    vertices.Add(basePoint + direction * .036f);
                    vertices.Add(basePoint + offset * .75f + Vector3.up * (random.Next(12, 36) * .01f));
                    triangles.Add(start);
                    triangles.Add(start + 1);
                    triangles.Add(start + 2);
                }
            }
            var grassMesh = new Mesh();
            grassMesh.SetVertices(vertices);
            grassMesh.SetTriangles(triangles, 0);
            grassMesh.RecalculateNormals();
            var tufts = Group(surround, "Dry grass tufts", Vector3.zero);
            tufts.gameObject.AddComponent<MeshFilter>().sharedMesh = SaveMesh(grassMesh, "Village grass tufts");
            var renderer = tufts.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = grass;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static Material Lit(string name, Color color, float smoothness, float metallic = 0, string surface = null)
        {
            string path = Folder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (!shader) throw new InvalidOperationException("The village art requires URP Lit.");
                material = new Material(shader) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metallic);
            if (surface != null)
            {
                var albedo = Texture(surface + " base color");
                var normal = Texture(surface + " normal");
                material.SetTexture("_BaseMap", albedo);
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", .65f);
                material.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D Texture(string name)
        {
            string path = Folder + "/Textures/" + name + ".png";
            if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
                throw new FileNotFoundException("Missing surface texture", path);
            var type = name.EndsWith(" normal", StringComparison.Ordinal) ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool sign = name.EndsWith(" sign", StringComparison.Ordinal);
            var wrap = sign ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (importer.textureType != type || importer.anisoLevel != 8 || importer.wrapMode != wrap)
            {
                importer.textureType = type;
                importer.wrapMode = wrap;
                importer.anisoLevel = 8;
                if (sign)
                {
                    importer.alphaIsTransparency = true;
                    importer.npotScale = TextureImporterNPOTScale.None;
                }
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Glass(string name, Color tint)
        {
            var material = Lit(name, tint, .92f, .09f);
            material.SetFloat("_Surface", 1);
            material.SetFloat("_Blend", 0);
            material.SetFloat("_BlendModePreserveSpecular", 1);
            material.SetFloat("_ZWrite", 0);
            material.SetFloat("_SrcBlend", (float)BlendMode.One);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            material.SetShaderPassEnabled("ShadowCaster", false);
            return material;
        }

        static void ProjectOnGround(MeshFilter filter, Material material, string name, float repeat)
        {
            var mesh = Object.Instantiate(filter.sharedMesh);
            mesh.uv = mesh.vertices.Select(v => new Vector2(v.x * filter.transform.localScale.x, v.z * filter.transform.localScale.z) / repeat).ToArray();
            mesh.RecalculateTangents();
            filter.sharedMesh = SaveMesh(mesh, name);
            filter.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        static Mesh Profile(string name, (float height, float radius)[] rings)
        {
            const int sides = 32;
            var vertices = new Vector3[(sides + 1) * rings.Length];
            var uv = new Vector2[vertices.Length];
            var indices = new int[sides * (rings.Length - 1) * 6];
            int triangle = 0;
            for (int ring = 0; ring < rings.Length; ring++)
            for (int i = 0; i <= sides; i++)
            {
                int index = ring * (sides + 1) + i;
                float angle = 2 * Mathf.PI * i / sides;
                vertices[index] = new Vector3(Mathf.Cos(angle) * rings[ring].radius, rings[ring].height,
                    Mathf.Sin(angle) * rings[ring].radius);
                uv[index] = new Vector2(i / (float)sides, rings[ring].height * .25f);
                if (ring == 0 || i == sides) continue;
                int below = index - sides - 1;
                indices[triangle++] = below;
                indices[triangle++] = index;
                indices[triangle++] = below + 1;
                indices[triangle++] = index;
                indices[triangle++] = index + 1;
                indices[triangle++] = below + 1;
            }

            var mesh = new Mesh { vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int ring = 0; ring < rings.Length; ring++)
            {
                int seam = ring * (sides + 1);
                normals[seam] = normals[seam + sides] = (normals[seam] + normals[seam + sides]).normalized;
            }
            mesh.normals = normals;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, name);
        }

        static Mesh SaveMesh(Mesh mesh, string name)
        {
            string path = Folder + "/" + name + ".asset";
            mesh.name = name;
            var asset = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!asset)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, asset);
            Object.DestroyImmediate(mesh);
            return asset;
        }

        static GameObject SaveHouse(string name, string text, Mesh bottle, Material body, Material cloth, Material wood,
            Material stone, Material brass, Material bronze, Material cream, Material glow, float height)
        {
            var root = new GameObject(name).transform;
            Part(root, "Stone plinth", PrimitiveType.Cylinder, new Vector3(0, .08f, 0), new Vector3(2.34f, .08f, 2.34f), stone);
            var shell = Group(root, "Continuous bottle shell", Vector3.up * .12f);
            shell.gameObject.AddComponent<MeshFilter>().sharedMesh = bottle;
            var shellRenderer = shell.gameObject.AddComponent<MeshRenderer>();
            shellRenderer.sharedMaterial = body;
            if (body.renderQueue >= (int)RenderQueue.Transparent) shellRenderer.shadowCastingMode = ShadowCastingMode.Off;

            Part(root, "Metal cap", PrimitiveType.Cylinder, new Vector3(0, height + .17f, 0), new Vector3(.79f, .11f, .79f), bronze);
            Part(root, "Cap crown", PrimitiveType.Cylinder, new Vector3(0, height + .29f, 0), new Vector3(.73f, .022f, .73f), brass);
            for (int i = 0; i < 16; i++)
            {
                float angle = i * 22.5f;
                Vector3 ridge = Quaternion.Euler(0, angle, 0) * new Vector3(0, height + .17f, .39f);
                Part(root, "Cap rib", PrimitiveType.Cube, ridge, new Vector3(.036f, .17f, .025f), brass).localRotation = Quaternion.Euler(0, angle, 0);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                var window = Group(root, "Lantern window", new Vector3(side * .67f, 1.82f, .80f));
                window.localRotation = Quaternion.Euler(0, side * 34, 0);
                Window(window, bronze, glow, brass);
                var rear = Group(root, "Rear lantern window", new Vector3(side * .60f, 1.95f, -.85f));
                rear.localRotation = Quaternion.Euler(0, 180 - side * 33, 0);
                Window(rear, bronze, glow, brass);
                Part(root, "Awning post", PrimitiveType.Cube, new Vector3(side * .70f, .76f, 1.57f), new Vector3(.075f, 1.45f, .075f), wood);
                Part(root, "Door lantern", PrimitiveType.Cylinder, new Vector3(side * .62f, 1.27f, 1.10f), new Vector3(.17f, .13f, .17f), glow);
                Part(root, "Lantern cap", PrimitiveType.Cylinder, new Vector3(side * .62f, 1.42f, 1.10f), new Vector3(.20f, .024f, .20f), brass);
            }
            Part(root, "Cedar door", PrimitiveType.Cube, new Vector3(0, .67f, 1.067f), new Vector3(.73f, 1.17f, .11f), wood);
            Part(root, "Round door lintel", PrimitiveType.Cylinder, new Vector3(0, 1.22f, 1.085f), new Vector3(.73f, .055f, .73f), wood).localRotation = Quaternion.Euler(90, 0, 0);
            Part(root, "Door pull", PrimitiveType.Sphere, new Vector3(.22f, .68f, 1.14f), Vector3.one * .085f, brass);
            for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * .22f;
                var awning = Part(root, "Cloth canopy stripe", PrimitiveType.Cube, new Vector3(x, 1.55f, 1.34f),
                    new Vector3(.225f, .046f, .85f), i % 2 == 0 ? cloth : cream);
                awning.localRotation = Quaternion.Euler(15, 0, 0);
                Part(root, "Valance", PrimitiveType.Cube, new Vector3(x, 1.39f, 1.75f),
                    new Vector3(.224f, .12f, .04f), i % 2 == 0 ? cloth : cream);
            }
            Part(root, "Front step", PrimitiveType.Cube, new Vector3(0, .075f, 1.29f), new Vector3(1.56f, .15f, .57f), stone);
            Part(root, "Bottle foot ring", PrimitiveType.Cylinder, new Vector3(0, .22f, 0), new Vector3(2.06f, .062f, 2.06f), bronze);
            Part(root, "Stone planter", PrimitiveType.Cube, new Vector3(.98f, .16f, .84f), new Vector3(.58f, .33f, .43f), stone);
            for (int i = 0; i < 3; i++)
                Part(root, "Planter greenery", PrimitiveType.Sphere, new Vector3(.81f + i * .17f, .37f, .84f),
                    new Vector3(.20f, .21f + .05f * (i % 2), .19f), cloth);
            Part(root, "Bottle shop sign", PrimitiveType.Cube, new Vector3(0, 2.32f, 1.16f), new Vector3(1.78f, .29f, .08f), bronze);
            var lettering = Group(root, "Bilingual name", new Vector3(0, 2.32f, 1.208f));
            lettering.localRotation = Quaternion.Euler(0, 180, 0);
            var label = lettering.gameObject.AddComponent<TextMesh>();
            label.text = text;
            label.color = new Color(1, .88f, .64f);
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 52;
            label.characterSize = .036f;
            SetFont(label, SojuphantTypography.Body);

            for (int i = 0; i < 3; i++)
            {
                float x = -1.39f - i * .15f, z = .48f - i * .39f, size = .44f - i * .06f;
                Part(root, "Ceramic courtyard jug", PrimitiveType.Sphere, new Vector3(x, size * .46f, z), Vector3.one * size, i == 1 ? cloth : bronze);
                Part(root, "Jug rim", PrimitiveType.Cylinder, new Vector3(x, size * .94f, z), new Vector3(size * .45f, .045f, size * .45f), brass);
            }
            var prefab = PrefabUtility.SaveAsPrefabAsset(root.gameObject, Folder + "/Prefabs/" + name + ".prefab");
            Object.DestroyImmediate(root.gameObject);
            if (!prefab) throw new IOException("Could not save bottle village house " + name);
            return prefab;
        }

        static void SetFont(TextMesh text, Font font)
        {
            text.font = font;
            text.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        static void Window(Transform root, Material frame, Material glow, Material brass)
        {
            Part(root, "Window frame", PrimitiveType.Cube, Vector3.zero, new Vector3(.40f, .54f, .13f), frame);
            Part(root, "Warm pane", PrimitiveType.Cube, Vector3.forward * .074f, new Vector3(.30f, .42f, .024f), glow);
            Part(root, "Vertical glazing bar", PrimitiveType.Cube, Vector3.forward * .09f, new Vector3(.027f, .42f, .031f), brass);
            Part(root, "Horizontal glazing bar", PrimitiveType.Cube, Vector3.forward * .09f, new Vector3(.31f, .024f, .032f), brass);
            Part(root, "Window sill", PrimitiveType.Cube, new Vector3(0, -.27f, .10f), new Vector3(.49f, .053f, .20f), frame);
        }

        static void Place(Transform root, GameObject house, string name, float x, float z, float yaw, float size)
        {
            Vector3 position = new Vector3(x, 0, z);
            if (RouteDistance(position) < 3.5f + 1.75f * size)
                throw new InvalidOperationException(name + " encroaches on the course.");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(house, root);
            instance.name = name;
            instance.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            instance.transform.localScale = Vector3.one * size;
        }

        static float RouteDistance(Vector3 point)
        {
            float distance = float.MaxValue;
            for (int i = 1; i < SavannahCourseGenerator.Route.Length; i++)
            {
                var a = SavannahCourseGenerator.Route[i - 1];
                var delta = SavannahCourseGenerator.Route[i] - a;
                var nearest = a + delta * Mathf.Clamp01(Vector3.Dot(point - a, delta) / delta.sqrMagnitude);
                distance = Mathf.Min(distance, (nearest - point).sqrMagnitude);
            }
            return Mathf.Sqrt(distance);
        }

        static Transform Group(Transform parent, string name, Vector3 position)
        {
            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = position;
            return child;
        }

        static Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale, Material material)
        {
            var part = GameObject.CreatePrimitive(shape);
            part.name = name;
            Object.DestroyImmediate(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.GetComponent<MeshRenderer>().sharedMaterial = material;
            return part.transform;
        }
    }
}
