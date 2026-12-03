using System;
using System.IO;
using System.Linq;
using StudentStarter.Savannah;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using static DigiPhant.Editor.SojuphantFestivalMeshes;
using static DigiPhant.Editor.SojuphantFestivalKit;
using Object = UnityEngine.Object;

namespace DigiPhant.Editor
{
    public static class SojuphantFestivalSetup
    {
        public const string ScenePath = "Assets/DigiPhant/Scenes/Sojuphant_Festival.unity";
        const string Reflection = AssetFolder + "/Festival reflections.exr";
        static Vector3[] route => SavannahCourseGenerator.Route;

        [MenuItem("DigiPhant/Build Festival Preview Scene")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode
                || (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()))
                return;
            var scene = EditorSceneManager.OpenScene(DigiPhantSetup.ScenePath);
            foreach (string folder in new[] { "Materials", "Meshes", "Prefabs" })
                System.IO.Directory.CreateDirectory(AssetFolder + "/" + folder);
            AssetDatabase.Refresh();
            PrepareTextures();
            var course = scene.GetRootGameObjects().Single(item => item.name == SavannahCourseGenerator.RootName);
            var game = Object.FindAnyObjectByType<SojuphantGame>();
            var locomotion = game.controller.GetComponent<DigiPhantLocomotion>();
            var art = new GameObject("Sojuphant Festival Art").transform;
            art.SetPositionAndRotation(course.transform.position, course.transform.rotation);
            var scenery = Group(art, "Festival occlusion", Vector3.zero);
            var kit = new SojuphantFestivalKit();

            game.controller.festivalTheme = true;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Sojuphant Bottle Village")
                {
                    root.transform.Find("Savannah horizon and grasses").gameObject.SetActive(false);
                    var oldProbe = root.GetComponentInChildren<ReflectionProbe>();
                    if (oldProbe) oldProbe.gameObject.SetActive(false);
                }
            course.transform.Find("Acacia trees (18)").gameObject.SetActive(false);
            course.transform.Find("Route markers").gameObject.SetActive(false);
            course.transform.Find("Landmarks (4, decorative)/01 Feeding bush").gameObject.SetActive(false);
            var unlitGround = Lit("Park cobble and moss", new Color(.86f, .91f, .90f), .27f, 0,
                Texture("Festival garden"), LegacyTexture("Steppe normal"));
            var road = Lit("Lavender route stone", new Color(.90f, .88f, 1), .69f, .09f,
                Texture("Lavender course"), LegacyTexture("Pavers normal"));
            road.SetTextureScale("_BaseMap", new Vector2(1, .35f));
            course.transform.Find("Ground").GetComponent<MeshRenderer>().sharedMaterial = unlitGround;
            course.transform.Find("Open path").gameObject.SetActive(false);
            var trackCurve = RoundedRoute();
            Part(art, "Rounded lavender road", Ribbon("Rounded festival road", trackCurve, -2.13f, 2.13f, .04f),
                road, Vector3.zero, Vector3.one);

            BuildTrack(art, kit, trackCurve);
            BuildDistrict(scenery, art, kit);
            BuildBackdrop(art, kit);
            BuildWheel(art, kit);
            DecorateStations(game, art, kit);
            BuildMarquee(game.finish, art, kit);
            SetLighting(locomotion.followCamera, art);
            AddReflection(art);

            if (art.GetComponentsInChildren<Collider>(true).Length != 0)
                throw new InvalidOperationException("Festival scenery must not add collision geometry.");
            AssetDatabase.SaveAssets();
            if (!EditorSceneManager.SaveScene(scene, ScenePath, true))
                throw new IOException("Could not save the festival scene.");
            EditorSceneManager.OpenScene(ScenePath);
            Debug.Log("SOJUPHANT_FESTIVAL_OK | saved " + ScenePath);
        }

        [MenuItem("DigiPhant/Validate Festival Preview Scene")]
        public static void Validate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode
                || (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()))
                return;
            var scene = EditorSceneManager.OpenScene(ScenePath);
            var art = scene.GetRootGameObjects().Single(item => item.name == "Sojuphant Festival Art");
            var game = Object.FindAnyObjectByType<SojuphantGame>();
            var wheel = art.GetComponentInChildren<SojuphantFestivalWheel>();
            var probe = art.GetComponentInChildren<ReflectionProbe>();
            if (!game || !game.controller.festivalTheme || !wheel || wheel.cabins.Length != 8 || !probe
                || (!probe.customBakedTexture && probe.mode != ReflectionProbeMode.Realtime)
                || !art.GetComponentInChildren<Volume>().sharedProfile
                || art.GetComponentsInChildren<Collider>(true).Length != 0
                || game.stations.Any(station => !station.signArtwork || !station.signArtwork.transform.parent.Find("Solid sign cut to the alpha silhouette")))
                throw new InvalidOperationException("The festival scene is missing expected decorative assets.");
            DigiPhantLocomotionValidation.ValidateSavannahNavigation(ScenePath);
            SojuphantGameplayValidation.Run(ScenePath);
            Debug.Log("SOJUPHANT_FESTIVAL_VALIDATION_OK | art bindings, 10 course legs, finish, drink, signs and reset");
        }

        static Vector3[] RoundedRoute()
        {
            var points = new System.Collections.Generic.List<Vector3> { route[0] };
            for (int i = 1; i < route.Length - 1; i++)
            {
                var corner = route[i];
                float turn = Vector3.Angle(corner - route[i - 1], route[i + 1] - corner);
                float radius = Mathf.Lerp(1.73f, 3.95f, Mathf.InverseLerp(38, 90, turn));
                var entry = Vector3.MoveTowards(corner, route[i - 1], radius);
                var exit = Vector3.MoveTowards(corner, route[i + 1], radius);
                for (int j = 0; j <= 8; j++)
                {
                    float t = j / 8f;
                    points.Add(Vector3.Lerp(Vector3.Lerp(entry, corner, t), Vector3.Lerp(corner, exit, t), t));
                }
            }
            points.Add(route[route.Length - 1]);
            return points.ToArray();
        }

        static void BuildTrack(Transform root, SojuphantFestivalKit kit, Vector3[] curve)
        {
            var track = Group(root, "Festival track decorations", Vector3.zero);
            var striped = Lit("Ruby and cream curb enamel", Color.white, .57f, 0, Texture("Festival curb"));
            var model = new Model();
            for (int side = -1; side <= 1; side += 2)
            {
                Part(track, "Continuous pink edge", Ribbon("Pink edge " + side, curve, side * 2.34f, side * 2.46f, .081f),
                    kit.PinkLight, Vector3.zero, Vector3.one).shadowCastingMode = ShadowCastingMode.Off;
                Part(track, "Ruby and cream shoulder", Ribbon("Lavender road shoulder " + side, curve, side * 2.04f, side * 2.34f, .077f),
                    striped, Vector3.zero, Vector3.one);
            }
            for (int i = 1; i < route.Length; i++)
            {
                var a = route[i - 1];
                var b = route[i];
                var delta = b - a;
                var facing = Quaternion.LookRotation(delta);
                var normal = Vector3.Cross(Vector3.up, delta.normalized);
                int stripes = Mathf.RoundToInt(delta.magnitude / .87f);
                for (int j = 0; j < stripes; j++)
                {
                    var point = Vector3.Lerp(a, b, (j + .5f) / stripes) + Vector3.up * .065f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        if (j % 3 == 1 && j > 1 && j < stripes - 2)
                        {
                            var ember = point + normal * (side * 2.67f) + Vector3.up * .05f;
                            model.Add(kit.Puff, kit.AmberLight, ember, new Vector3(.14f, .19f, .14f));
                        }
                    }
                    if (j % 6 == 2)
                    {
                        foreach (int sign in new[] { -1, 1 })
                            model.Add(Cube, kit.CyanLight, point + normal * (sign * .22f),
                                new Vector3(.11f, .017f, .61f), facing * Quaternion.Euler(0, -sign * 43, 0));
                    }
                }
            }
            model.Build(track, "Enamel track details");
        }

        static void BuildDistrict(Transform scenery, Transform root, SojuphantFestivalKit kit)
        {
            Vector2[] trees = { new(-4.8f, -4.1f), new(-9.2f, -10.5f), new(5.5f, -8.3f),
                new(13.0f, -4.1f), new(9.2f, 12.35f), new(-6.0f, 11.4f), new(-16.8f, 25.4f),
                new(-24.7f, 3.8f), new(-26.8f, -21.1f), new(-8, -24.8f), new(13.55f, -25.15f),
                new(26.15f, -16.5f), new(26, 13.75f), new(16.1f, 25.9f), new(7.7f, 26.5f),
                new(-27.2f, 14.1f), new(28.4f, 24.6f), new(-12.2f, 24.5f) };
            for (int i = 0; i < trees.Length; i++)
            {
                var point = new Vector3(trees[i].x, 0, trees[i].y);
                if (Clearance(point) > 3.9f) kit.Sakura(scenery, point, .69f + (i % 5) * .12f, i * 47);
            }
            kit.Pavilion(scenery, new Vector3(-6.1f, 0, -8.0f), 1.13f, -79);
            kit.Pavilion(scenery, new Vector3(5.6f, 0, 11.9f), 1.03f, 145);
            kit.Pavilion(scenery, new Vector3(-25.7f, 0, -.5f), .88f, 90);
            kit.Pavilion(scenery, new Vector3(25.8f, 0, -20.5f), .95f, -39);
            kit.Pavilion(scenery, new Vector3(10.0f, 0, -23.8f), .85f, 18);
            kit.Bunting(root, "center garden", new Vector3(-7.3f, 3.4f, -6.8f), new Vector3(5.8f, 3.7f, -8.7f));
            kit.Bunting(root, "west market", new Vector3(-25.4f, 3.3f, -.1f), new Vector3(-25.5f, 3.9f, -11.6f));
            kit.Bunting(root, "south market", new Vector3(-10.0f, 3.5f, -24.6f), new Vector3(1.3f, 3.6f, -23.5f));
            kit.Bunting(root, "east market", new Vector3(25.1f, 3.48f, 2.2f), new Vector3(25.4f, 3.65f, -10.8f));
            kit.Bunting(root, "finish market", new Vector3(-12.6f, 3.6f, 24.2f), new Vector3(.9f, 3.6f, 24.0f));
            var lanterns = Group(root, "Amber lane and market lanterns", Vector3.zero);
            var flowerbed = new Model();
            var random = new System.Random(1979);
            for (int i = 0; i < 42; i++)
            {
                int edge = i % 4;
                float across = random.Next(-279, 279) * .1f;
                float away = random.Next(49, 72) * .1f;
                var point = edge == 0 ? new Vector3(-19 - away, 0, across)
                    : edge == 1 ? new Vector3(across, 0, -17 - away)
                    : edge == 2 ? new Vector3(19 + away, 0, across)
                    : new Vector3(across, 0, 18 + away);
                if (Mathf.Abs(point.x) > 29 || Mathf.Abs(point.z) > 29) continue;
                if (i % 2 == 0) kit.Lantern(lanterns, point, .71f + (i % 3) * .08f).transform.localRotation = Quaternion.Euler(0, i * 39, 0);
                for (int j = 0; j < 5; j++)
                {
                    var offset = new Vector3(random.Next(-4, 5) * .17f, .12f, random.Next(-4, 5) * .12f);
                    flowerbed.Add(kit.Puff, kit.Moss, point + offset, new Vector3(.52f, .27f, .49f));
                    flowerbed.Add(kit.Puff, kit.Blossoms[j % 3], point + offset + Vector3.up * .17f, Vector3.one * .25f);
                }
            }
            AddPlaza(scenery, kit, new Vector3(-6, 0, -8.2f), new Vector3(6.8f, .06f, 5.3f), -21, 1);
            AddPlaza(scenery, kit, new Vector3(7.8f, 0, 11.1f), new Vector3(6.4f, .06f, 4.1f), 10, 2);
            AddPlaza(scenery, kit, new Vector3(-24.6f, 0, -1.1f), new Vector3(4.3f, .06f, 5.8f), 0, 3);
            AddPlaza(scenery, kit, new Vector3(22.9f, 0, -21.0f), new Vector3(6.8f, .06f, 5.3f), -18, 4);
            kit.Lantern(lanterns, new Vector3(-3.85f, 0, -2.55f), .85f);
            kit.Lantern(lanterns, new Vector3(3.76f, 0, -2.27f), .85f);
            flowerbed.Build(Group(root, "Flowering perimeter", Vector3.zero), "Flowering perimeter");
        }

        static void AddPlaza(Transform parent, SojuphantFestivalKit kit, Vector3 center, Vector3 size, float yaw, int id)
        {
            var plaza = Group(parent, "Festival pavilion courtyard " + id, center);
            plaza.localRotation = Quaternion.Euler(0, yaw, 0);
            var model = new Model();
            var stone = Lit("Festival courtyard pale paving", new Color(.91f, .80f, .82f), .35f, 0,
                LegacyTexture("Sandstone base color"), LegacyTexture("Sandstone normal"));
            model.Add(Cube, stone, Vector3.up * .03f, size);
            model.Add(Cube, kit.Purple, Vector3.up * .014f, size + new Vector3(.22f, 0, .22f));
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (size.x * .5f - .35f);
                for (int i = -1; i <= 1; i++)
                {
                    var location = new Vector3(x, .10f, i * size.z * .31f);
                    model.Add(kit.Puff, kit.Cliff, location, new Vector3(.88f, .25f, .73f));
                    model.Add(kit.Puff, kit.Moss, location + Vector3.up * .22f, new Vector3(.72f, .37f, .65f));
                    model.Add(kit.Puff, kit.Blossoms[(i + 1) % 3], location + Vector3.up * .40f, new Vector3(.40f, .30f, .42f));
                }
                kit.Lantern(plaza, new Vector3(x, .06f, size.z * .42f), .81f);
            }
            model.Build(plaza, "Pavilion courtyard " + id);
        }

        static void BuildBackdrop(Transform root, SojuphantFestivalKit kit)
        {
            var backdrop = Group(root, "Floating gardens and cloud banks", Vector3.zero);
            kit.Hillside(backdrop, new Vector3(-39, 3.2f, -11), new Vector3(9.1f, 9.0f, 6.6f), true, 21);
            kit.Hillside(backdrop, new Vector3(-31, 5.5f, -38), new Vector3(8.0f, 7.7f, 6.4f), true, 24);
            kit.Hillside(backdrop, new Vector3(-10, 8.5f, -49), new Vector3(8.8f, 10.4f, 7.1f), true, 26);
            kit.Hillside(backdrop, new Vector3(13, 4.0f, -43), new Vector3(11f, 9f, 7.2f), true, 31);
            kit.Hillside(backdrop, new Vector3(41, 5.8f, -12), new Vector3(8.4f, 8.8f, 7.0f), false, 37);
            kit.Hillside(backdrop, new Vector3(12, 9.2f, 52), new Vector3(10.2f, 8.7f, 6.9f), true, 45);
            kit.Hillside(backdrop, new Vector3(-42, 8.1f, 36), new Vector3(7.5f, 8.7f, 7.5f), false, 49);
            kit.Hillside(backdrop, new Vector3(5, 17.1f, -78), new Vector3(8.5f, 9f, 7.1f), false, 51);
            kit.Hillside(backdrop, new Vector3(-51, 15.5f, -52), new Vector3(7.7f, 8f, 6.2f), false, 53);
            IslandBridge(backdrop, kit, new Vector3(-35, 5.02f, -17), new Vector3(-34, 7.08f, -32), 1);
            IslandBridge(backdrop, kit, new Vector3(-24, 7.08f, -38), new Vector3(-17, 10.62f, -48), 2);
            IslandBridge(backdrop, kit, new Vector3(-3, 10.62f, -48), new Vector3(5, 5.84f, -45), 3);
            var clouds = new Model();
            var random = new System.Random(447);
            for (int i = 0; i < 92; i++)
            {
                float angle = (i * 59 + random.Next(22)) * Mathf.Deg2Rad;
                float distance = random.Next(36, 76);
                var position = new Vector3(Mathf.Cos(angle) * distance, -4.8f + random.Next(8) * .55f,
                    Mathf.Sin(angle) * distance);
                var size = new Vector3(random.Next(6, 14), random.Next(3, 7), random.Next(7, 15));
                clouds.Add(kit.Puff, kit.Cloud, position, size, Quaternion.Euler(0, random.Next(180), 0));
            }
            var cloudRoot = Group(backdrop, "Distant cloud clusters", Vector3.zero);
            clouds.Build(cloudRoot, "Cloud bank");
            foreach (var renderer in cloudRoot.GetComponentsInChildren<MeshRenderer>()) renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        static void IslandBridge(Transform backdrop, SojuphantFestivalKit kit, Vector3 from, Vector3 to, int id)
        {
            const int spans = 24;
            var model = new Model();
            Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized).normalized;
            Vector3 Curve(float t) => Vector3.Lerp(from, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * 1.54f)
                + side * (Mathf.Sin(t * Mathf.PI) * 1.7f);
            for (int i = 0; i < spans; i++)
            {
                var a = Curve(i / (float)spans);
                var b = Curve((i + 1) / (float)spans);
                Vector3 leg = b - a;
                model.Add(Cube, i % 3 == 0 ? kit.Ivory : kit.Purple, (a + b) * .5f,
                    new Vector3(1.65f, .20f, leg.magnitude * 1.11f), Quaternion.LookRotation(leg));
                foreach (int direction in new[] { -1, 1 })
                {
                    var edge = side * (direction * .77f);
                    model.Bar(a + edge + Vector3.up * .56f, b + edge + Vector3.up * .56f, .071f, kit.PinkLight);
                    if (i % 3 == 0)
                    {
                        model.Bar(a + edge, a + edge + Vector3.up * .59f, .10f, kit.Plum);
                        model.Add(kit.Puff, kit.AmberLight, a + edge + Vector3.up * .59f, Vector3.one * .14f);
                    }
                }
            }
            model.Build(Group(backdrop, "Scenic lantern bridge " + id, Vector3.zero), "Lantern bridge " + id);
        }

        static void BuildWheel(Transform root, SojuphantFestivalKit kit)
        {
            var wheel = Group(root, "Lantern wheel", new Vector3(-27, 0, -27));
            wheel.localRotation = Quaternion.Euler(0, 41, 0);
            var model = new Model();
            var post = Primitive(PrimitiveType.Cylinder);
            Vector3 center = new Vector3(0, 7.2f, 0);
            float radius = 5.35f;
            foreach (int side in new[] { -1, 1 })
            {
                model.Bar(new Vector3(side * 3.1f, .14f, -.42f), center + Vector3.forward * side * .33f, .27f, kit.Plum, post);
                model.Bar(new Vector3(side * 3.1f, .15f, 1.23f), center + Vector3.forward * side * .29f, .19f, kit.Gold, post);
                model.Add(kit.Bulb, kit.AmberLight, new Vector3(side * 3.1f, .38f, -.42f), Vector3.one * .50f);
            }
            model.Build(wheel, "Wheel pedestal");
            var rotor = Group(wheel, "Spoked rotor", center);
            model = new Model();
            const int segments = 64;
            Vector3 At(int i, float z) => new Vector3(Mathf.Cos(i * Mathf.PI * 2 / segments) * radius,
                Mathf.Sin(i * Mathf.PI * 2 / segments) * radius, z);
            var cabins = new Transform[8];
            for (int i = 0; i < segments; i++)
            {
                var rim = At(i, -.22f);
                model.Bar(rim, At(i + 1, -.22f), .095f, kit.PinkLight);
                model.Bar(At(i, .22f), At(i + 1, .22f), .095f, kit.Gold);
                if (i % 2 == 0) model.Add(kit.Bulb, kit.AmberLight, rim - Vector3.forward * .03f, Vector3.one * .19f);
                if (i % 4 == 0)
                {
                    model.Bar(Vector3.forward * .15f, At(i, .22f), .074f, kit.Ivory);
                    model.Bar(Vector3.back * .15f, rim, .064f, kit.Gold);
                }
                if (i % 8 == 0)
                {
                    var cabin = Group(rotor, "Bottle gondola " + (i / 8 + 1), At(i, .16f));
                    cabins[i / 8] = cabin;
                    Part(cabin, "Glass body", kit.Bottle, kit.Flags[(i / 8) % kit.Flags.Length], new Vector3(0, -.80f, 0),
                        new Vector3(.35f, .32f, .35f));
                    Part(cabin, "Cabin windows", kit.Bulb, kit.AmberLight, new Vector3(0, -.47f, -.26f),
                        new Vector3(.25f, .25f, .13f));
                }
            }
            model.Add(kit.Bulb, kit.AmberLight, Vector3.zero, Vector3.one * .80f);
            model.Add(kit.StarMesh, kit.AmberLight, Vector3.back * .52f, Vector3.one * 1.23f);
            model.Build(rotor, "Wheel frame");
            var driver = wheel.gameObject.AddComponent<SojuphantFestivalWheel>();
            driver.rotor = rotor;
            driver.cabins = cabins;
        }

        static void DecorateStations(SojuphantGame game, Transform art, SojuphantFestivalKit kit)
        {
            foreach (var station in game.stations)
            {
                int theme = station.beverage == "Soju" ? 0 : station.beverage == "Makgeolli" ? 1 : 2;
                var assembly = Group(art, station.stationId + " fountain trim", art.InverseTransformPoint(station.transform.position));
                assembly.rotation = station.transform.rotation;
                station.liquid.GetComponent<MeshRenderer>().sharedMaterial = kit.Drinks[theme];
                station.sign.localPosition += Vector3.up * .36f;
                var board = station.sign.Find("Board");
                var plate = station.signArtwork;
                if (board && plate)
                {
                    board.localScale = new Vector3(3.56f, .88f, .20f);
                    board.GetComponent<MeshRenderer>().enabled = false;
                    station.sign.Find("Board accent").gameObject.SetActive(false);
                    var face = plate.transform;
                    face.SetLocalPositionAndRotation(Vector3.back * .53f, Quaternion.identity);
                    face.localScale = Vector3.one;
                    var signTexture = plate.sharedMaterial.GetTexture("_BaseMap") as Texture2D;
                    var shell = SignShell(signTexture, station.beverage + " silhouette extrusion");
                    var frame = Part(board, "Solid sign cut to the alpha silhouette", shell, kit.Plum,
                        Vector3.back * .51f, Vector3.one);
                    frame.transform.localScale = new Vector3(1, 1, .86f);
                    var bulbs = new Model();
                    for (int i = 0; i < 12; i++)
                    {
                        float x = (i - 5.5f) * .083f;
                        bulbs.Add(kit.Bulb, kit.AmberLight, new Vector3(x, .48f - Mathf.Pow(Mathf.Abs(x) * 1.9f, 7) * .12f, -.59f),
                            new Vector3(.020f, .087f, .31f));
                    }
                    bulbs.Build(board, station.beverage + " sign bulbs");
                }

                var trim = new Model();
                for (int i = 0; i < 16; i++)
                {
                    float angle = i * Mathf.PI * 2 / 16;
                    var point = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * 1.38f;
                    trim.Add(kit.Bulb, theme == 0 ? kit.CyanLight : kit.AmberLight, point + Vector3.up * .32f,
                        new Vector3(.15f, .21f, .15f));
                }
                trim.Add(Primitive(PrimitiveType.Cylinder), kit.Purple, Vector3.up * .079f,
                    new Vector3(3.28f, .071f, 3.28f));
                trim.Build(assembly, station.stationId + " festival plinth");
                Vector3 farSide = art.InverseTransformDirection(station.transform.TransformVector(-station.practiceOffset)).normalized;
                Vector3 mouth = farSide * 1.06f + Vector3.up * 1.43f;
                kit.TippedBottle(assembly, farSide * 2.56f + Vector3.up * 1.84f, mouth, theme);
                var stream = Part(assembly, "Poured drink stream", Pour(station.stationId + " stream", mouth,
                    farSide * .59f + Vector3.up * .49f), kit.Streams[theme], Vector3.zero, Vector3.one);
                stream.shadowCastingMode = ShadowCastingMode.Off;
                stream.transform.SetParent(station.liquid, true);
            }
        }

        static void BuildMarquee(Transform finish, Transform art, SojuphantFestivalKit kit)
        {
            var arch = Group(art, "Festival finish marquee", art.InverseTransformPoint(finish.position));
            arch.rotation = finish.rotation;
            var model = new Model();
            for (int side = -1; side <= 1; side += 2)
            {
                model.Add(Cube, kit.Plum, new Vector3(side * 3.06f, 1.9f, .14f), new Vector3(.57f, 3.8f, .75f));
                model.Add(Cube, kit.Gold, new Vector3(side * 3.06f, 1.92f, -.27f), new Vector3(.084f, 3.8f, .09f));
                model.Add(kit.StarMesh, kit.AmberLight, new Vector3(side * 3.58f, 3.84f, -.43f), Vector3.one * .67f);
                for (int height = 1; height <= 7; height++)
                    model.Add(kit.Bulb, kit.AmberLight, new Vector3(side * 3.23f, height * .52f, -.31f), Vector3.one * .17f);
            }
            model.Add(Cube, kit.Plum, new Vector3(0, 3.70f, .15f), new Vector3(6.63f, .67f, .73f));
            for (int i = 0; i < 19; i++)
            for (int row = 0; row < 2; row++)
                model.Add(Cube, (i + row) % 2 == 0 ? kit.Ivory : kit.Plum,
                    new Vector3((i - 9) * .31f, 3.49f + row * .22f, -.23f), new Vector3(.311f, .22f, .05f));
            model.Build(arch, "Festival finish portal");
            var face = Texture("Festival marquee");
            var material = MaterialFor("Festival marquee enamel", "Universal Render Pipeline/Unlit");
            material.SetTexture("_BaseMap", face);
            material.SetFloat("_AlphaClip", 1);
            material.SetFloat("_Cutoff", .42f);
            material.EnableKeyword("_ALPHATEST_ON");
            material.renderQueue = (int)RenderQueue.AlphaTest;
            material.SetOverrideTag("RenderType", "TransparentCutout");
            var plaque = Group(arch, "Extruded SOJUPHANT marquee", new Vector3(0, 4.65f, -.44f));
            plaque.localScale = new Vector3(7.12f, 2.04f, .30f);
            Part(plaque, "Marquee shell", SignShell(face, "Festival marquee silhouette extrusion"),
                kit.Purple, Vector3.forward * .04f, Vector3.one);
            Part(plaque, "Marquee face", Primitive(PrimitiveType.Quad), material, Vector3.zero, Vector3.one);
            var previous = finish.Find("Finish sign");
            if (previous) previous.gameObject.SetActive(false);
        }

        static void PrepareTextures()
        {
            foreach (string name in new[] { "Festival garden", "Lavender course", "Moss stone", "Festival twilight sky", "Festival marquee", "Festival curb" })
            {
                string path = AssetFolder + "/Textures/" + name + ".png";
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                if (!importer) throw new FileNotFoundException("Missing festival texture", path);
                bool decal = name == "Festival marquee";
                importer.wrapMode = decal ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                importer.alphaIsTransparency = decal;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.anisoLevel = 8;
                importer.SaveAndReimport();
            }
        }

        static void SetLighting(Camera camera, Transform art)
        {
            var sky = MaterialFor("Pink lavender twilight panorama", "Skybox/Panoramic");
            sky.SetTexture("_MainTex", Texture("Festival twilight sky"));
            sky.SetColor("_Tint", new Color(.5f, .5f, .5f));
            sky.SetFloat("_Exposure", .85f);
            sky.SetFloat("_Rotation", 122);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.73f, .63f, .90f);
            RenderSettings.ambientEquatorColor = new Color(.57f, .48f, .71f);
            RenderSettings.ambientGroundColor = new Color(.32f, .30f, .43f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.74f, .56f, .79f);
            RenderSettings.fogStartDistance = 34;
            RenderSettings.fogEndDistance = 103;
            var sun = RenderSettings.sun;
            if (sun)
            {
                sun.color = new Color(1, .78f, .68f);
                sun.intensity = 1.32f;
                sun.shadowStrength = .66f;
                sun.transform.rotation = Quaternion.Euler(31, -52, 0);
            }
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            camera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            var volume = Group(art, "Festival bloom and color grade", Vector3.zero).gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            const string path = AssetFolder + "/Festival postprocessing.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (!profile)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, path);
            }
            volume.sharedProfile = profile;
            var bloom = Effect<Bloom>(profile);
            bloom.threshold.Override(.86f);
            bloom.intensity.Override(.54f);
            bloom.scatter.Override(.62f);
            var grade = Effect<ColorAdjustments>(profile);
            grade.contrast.Override(7);
            grade.saturation.Override(9);
            var tonemap = Effect<Tonemapping>(profile);
            tonemap.mode.Override(TonemappingMode.Neutral);
            EditorUtility.SetDirty(profile);
            foreach (var item in profile.components) EditorUtility.SetDirty(item);
        }

        static T Effect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var current)) return current;
            var item = profile.Add<T>(true);
            AssetDatabase.AddObjectToAsset(item, profile);
            return item;
        }

        static void AddReflection(Transform art)
        {
            var probe = Group(art, "Festival box-projected reflections", new Vector3(0, 6.2f, -4)).gameObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Custom;
            probe.resolution = 128;
            probe.hdr = true;
            probe.intensity = 1.15f;
            probe.size = new Vector3(65, 27, 65);
            probe.farClipPlane = 84;
            probe.boxProjection = true;
            probe.renderDynamicObjects = true;
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && Lightmapping.BakeReflectionProbe(probe, Reflection))
                AssetDatabase.ImportAsset(Reflection, ImportAssetOptions.ForceSynchronousImport);
            probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Cubemap>(Reflection);
            if (!probe.customBakedTexture)
            {
                probe.mode = ReflectionProbeMode.Realtime;
                probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            }
        }

        static float Clearance(Vector3 point)
        {
            float best = float.PositiveInfinity;
            for (int i = 1; i < route.Length; i++)
            {
                Vector3 a = route[i - 1], delta = route[i] - a;
                Vector3 nearest = a + Mathf.Clamp01(Vector3.Dot(point - a, delta) / delta.sqrMagnitude) * delta;
                best = Mathf.Min(best, (nearest - point).sqrMagnitude);
            }
            return Mathf.Sqrt(best);
        }
    }
}
