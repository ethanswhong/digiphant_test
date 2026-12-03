using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using static DigiPhant.Editor.SojuphantFestivalMeshes;
using Object = UnityEngine.Object;

namespace DigiPhant.Editor
{
    internal sealed class SojuphantFestivalKit
    {
        public readonly Material Purple, Plum, Ivory, Gold, Wood, RoofTile, Moss, Cliff, Cloud, PinkLight, CyanLight, AmberLight;
        public readonly Material[] Blossoms, Flags, Drinks, Streams;
        public readonly Mesh Bottle, Bulb, Rock, Crown, TileRoof, StarMesh, Puff;
        readonly GameObject lanternPrefab, blossomPrefab, pavilionPrefab;
        readonly Material Jade, Honey;

        public SojuphantFestivalKit()
        {
            Purple = Lit("Festival lilac enamel", new Color(.43f, .28f, .66f), .58f);
            Plum = Lit("Festival plum metal", new Color(.23f, .11f, .37f), .55f, .29f);
            Ivory = Lit("Festival cream enamel", new Color(1, .89f, .75f), .40f);
            Gold = Lit("Festival gold trim", new Color(.96f, .61f, .23f), .57f, .28f);
            Wood = Lit("Festival cedar", new Color(.51f, .26f, .22f), .24f, 0, LegacyTexture("Cedar base color"), LegacyTexture("Cedar normal"));
            RoofTile = Lit("Festival glazed roof tile", new Color(.24f, .25f, .49f), .59f);
            Moss = Lit("Island greenery", new Color(.40f, .63f, .30f), .21f, 0, Texture("Moss stone"));
            Cliff = Lit("Island mauve rock", new Color(.70f, .52f, .65f), .32f, 0, Texture("Moss stone"), LegacyTexture("Sandstone normal"));
            Cloud = Lit("Cloud cotton", new Color(.97f, .79f, .96f), .09f, emission: new Color(.22f, .13f, .24f));
            PinkLight = Lit("Candy pink lighting", new Color(1, .26f, .62f), .62f, emission: new Color(2.8f, .11f, .75f));
            CyanLight = Lit("Mint lighting", new Color(.21f, .94f, 1), .56f, emission: new Color(.16f, 1.7f, 2.7f));
            AmberLight = Lit("Warm carnival lighting", new Color(1, .83f, .42f), .64f, emission: new Color(3.15f, 1.33f, .27f));
            Jade = Lit("Bottle festival jade", new Color(.055f, .56f, .29f), .95f, .08f);
            Honey = Lit("Bottle festival amber", new Color(.73f, .34f, .08f), .92f, .07f);
            Blossoms = new[] {
                Lit("Sakura strawberry", new Color(.84f, .19f, .45f), .32f),
                Lit("Sakura rose", new Color(1, .43f, .66f), .31f),
                Lit("Sakura pastel", new Color(1, .66f, .80f), .29f) };
            Flags = new[] { Purple, Jade, Lit("Festival magenta cloth", new Color(.85f, .23f, .53f), .19f), Gold, Ivory };
            Drinks = new[] { Liquid("Aqua soju fountain", new Color(.12f, .76f, .72f), 0),
                Liquid("Ivory makgeolli fountain", new Color(.95f, .77f, .67f), 0),
                Liquid("Amber beer fountain", new Color(1, .65f, .14f), 0),
                Liquid("Waterfall turquoise", new Color(.29f, .78f, .92f), 1) };
            Streams = new[] { Drinks[3], Liquid("Makgeolli pour", new Color(1, .88f, .71f), 1),
                Liquid("Beer pour", new Color(1, .71f, .16f), 1) };
            Puff = Lathe("Rounded vegetation and clouds", new[] { (-.5f, 0f), (-.40f, .29f), (-.24f, .44f),
                (0f, .5f), (.24f, .44f), (.40f, .29f), (.5f, 0f) }, 14);

            Bulb = Lathe("Pleated paper lantern", new[] { (-.5f, .04f), (-.47f, .27f), (-.35f, .43f),
                (-.13f, .52f), (.17f, .52f), (.38f, .40f), (.49f, .24f), (.5f, .05f) }, 16, .08f);
            Rock = Lathe("Layered floating rock", new[] { (-1.10f, 0f), (-.88f, .24f), (-.63f, .49f), (-.39f, .57f),
                (-.30f, .75f), (-.08f, .84f), (.01f, 1.00f), (.13f, .94f), (.16f, 0f) }, 28, .18f);
            Crown = Lathe("Grassy island crown", new[] { (-.045f, .77f), (.005f, .98f), (.07f, 1f),
                (.12f, .92f), (.13f, .12f), (.135f, 0f) }, 28, .09f);
            Bottle = Lathe("Ribbed festival bottle", new[] { (0f, .02f), (.01f, .75f), (.09f, .92f),
                (.21f, 1f), (1.84f, 1f), (2.1f, .94f), (2.30f, .75f), (2.55f, .42f), (2.72f, .32f),
                (3.3f, .31f), (3.33f, .38f), (3.4f, .38f), (3.45f, .33f), (3.49f, .37f),
                (3.56f, .37f), (3.58f, .16f), (3.52f, .15f) }, 40);
            TileRoof = Roof("Curved dancheong pavilion roof");
            StarMesh = Star();
            lanternPrefab = BuildLantern();
            blossomPrefab = BuildBlossom();
            pavilionPrefab = BuildPavilion();
        }

        public GameObject Lantern(Transform parent, Vector3 point, float size) => Place(lanternPrefab, parent, point, size, 0);
        public GameObject Sakura(Transform parent, Vector3 point, float size, float yaw) => Place(blossomPrefab, parent, point, size, yaw);
        public GameObject Pavilion(Transform parent, Vector3 point, float size, float yaw) => Place(pavilionPrefab, parent, point, size, yaw);

        public void TippedBottle(Transform parent, Vector3 bottom, Vector3 mouth, int type)
        {
            var delta = mouth - bottom;
            var bottle = Part(parent, "Sculpted pouring bottle", Bottle, type == 0 ? Jade : type == 1 ? Ivory : Honey, bottom,
                new Vector3(.56f, delta.magnitude / 3.57f, .56f));
            bottle.transform.localRotation = Quaternion.FromToRotation(Vector3.up, delta);
            Part(parent, "Stone fountain cradle", Rock, Cliff, bottom + Vector3.down * .39f,
                new Vector3(.83f, 1.44f, .78f));
        }

        public void Hillside(Transform root, Vector3 position, Vector3 radius, bool water, int seed)
        {
            var island = Group(root, "Layered floating garden " + seed, position);
            Part(island, "Rock strata", Rock, Cliff, Vector3.zero, radius);
            Part(island, "Moss cap", Crown, Moss, Vector3.up * (radius.y * .08f), radius * .99f);
            var random = new System.Random(seed);
            var model = new Model();
            for (int i = 0; i < 10; i++)
            {
                float angle = i * 36 * Mathf.Deg2Rad;
                float a = .78f + .11f * (float)random.NextDouble();
                var spot = new Vector3(Mathf.Cos(angle) * radius.x * a, -radius.y * .04f,
                    Mathf.Sin(angle) * radius.z * a);
                model.Add(Rock, Cliff, spot, Vector3.Scale(radius, new Vector3(.24f, .55f, .25f)),
                    Quaternion.Euler(0, random.Next(360), 0));
            }
            model.Build(island, island.name);
            float top = radius.y * .205f;
            Sakura(island, new Vector3(-.35f * radius.x, top, .12f * radius.z), .75f + radius.x * .05f, seed * 32);
            Pavilion(island, new Vector3(.25f * radius.x, top, -.16f * radius.z), .58f + radius.x * .05f, seed * 11);
            Part(island, "Gleaming bottle spire", Bottle, Jade,
                new Vector3(.47f * radius.x, top, .33f * radius.z), Vector3.one * (.55f + radius.x * .07f));
            if (water) Waterfall(island, radius, top, seed);
        }

        void Waterfall(Transform island, Vector3 radius, float top, int seed)
        {
            var points = new Vector3[26];
            var uv = new Vector2[26];
            var faces = new System.Collections.Generic.List<int>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f;
                for (int s = 0; s <= 1; s++)
                {
                    int index = i * 2 + s;
                    points[index] = new Vector3(radius.x * .18f + (s - .5f) * (1 + t) * radius.x * .18f,
                        top - t * radius.y * 1.45f, -radius.z * (.91f + .26f * Mathf.Sin(t * 1.63f)));
                    uv[index] = new Vector2(s, t * 3f);
                }
                if (i < 12)
                {
                    int a = i * 2;
                    faces.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
                }
            }
            Part(island, "Shimmering waterfall", Save(Create(points, uv, faces.ToArray()), "Curved waterfall " + seed),
                Drinks[3], Vector3.zero, Vector3.one).shadowCastingMode = ShadowCastingMode.Off;
        }

        public void Bunting(Transform parent, string id, Vector3 start, Vector3 end)
        {
            var model = new Model();
            var front = new[] { new Vector3(-.5f, .5f, -.015f), new Vector3(.5f, .5f, -.015f), new Vector3(.5f, -.47f, -.015f),
                new Vector3(0, -.28f, -.04f), new Vector3(-.5f, -.47f, -.015f) };
            var points = new Vector3[10];
            for (int i = 0; i < 5; i++)
            {
                points[i] = front[i];
                points[i + 5] = front[i] + Vector3.forward * .03f;
            }
            var flag = Save(Create(points, new Vector2[10],
                new[] { 0, 1, 3, 1, 2, 3, 0, 3, 4, 5, 8, 6, 6, 8, 7, 5, 9, 8 }), "Swallowtail market pennant");
            Vector3 previous = start;
            float yaw = Quaternion.LookRotation(Vector3.Cross(Vector3.up, end - start)).eulerAngles.y;
            foreach (var point in new[] { start, end })
            {
                model.Bar(new Vector3(point.x, .02f, point.z), point + Vector3.up * .13f, .095f, Wood);
                model.Add(Bulb, AmberLight, point + Vector3.up * .18f, Vector3.one * .18f);
                model.Add(Cube, Cliff, new Vector3(point.x, .11f, point.z), new Vector3(.24f, .22f, .24f));
            }
            for (int i = 1; i <= 12; i++)
            {
                float t = i / 12f;
                var next = Vector3.Lerp(start, end, t) + Vector3.down * (Mathf.Sin(t * Mathf.PI) * .92f);
                model.Bar(previous, next, .046f, Wood);
                if (i < 12)
                    model.Add(flag, Flags[i % Flags.Length], next + Vector3.down * .27f,
                        new Vector3(.38f, .55f, .38f), Quaternion.Euler(0, yaw + i % 3 * 7 - 7, i % 2 * 7 - 3));
                model.Add(Bulb, AmberLight, next + Vector3.up * .07f, Vector3.one * .13f);
                previous = next;
            }
            model.Build(Group(parent, "Lantern bunting " + id, Vector3.zero), "Market bunting " + id);
        }

        GameObject BuildLantern()
        {
            var root = new GameObject("Paper lantern and timber post");
            var model = new Model();
            model.Add(Cube, Cliff, new Vector3(0, .13f, 0), new Vector3(.44f, .26f, .44f));
            model.Bar(Vector3.up * .24f, Vector3.up * 2.1f, .115f, Wood);
            model.Bar(new Vector3(0, 2.03f, 0), new Vector3(.50f, 2.03f, 0), .09f, Wood);
            model.Bar(new Vector3(0, 1.76f, 0), new Vector3(.32f, 2.01f, 0), .065f, Gold);
            model.Add(Bulb, AmberLight, new Vector3(.40f, 1.72f, 0), new Vector3(.36f, .49f, .36f));
            model.Add(Cube, Plum, new Vector3(.40f, 1.99f, 0), new Vector3(.34f, .08f, .34f));
            model.Add(Cube, Gold, new Vector3(.40f, 1.47f, 0), new Vector3(.25f, .08f, .25f));
            for (int i = 0; i < 4; i++)
            {
                var offset = Quaternion.Euler(0, 90 * i, 0) * new Vector3(.16f, 0, 0);
                model.Bar(new Vector3(.4f, 1.50f, 0) + offset, new Vector3(.4f, 1.95f, 0) + offset, .027f, Gold);
            }
            model.Build(root.transform, "Lantern prop");
            return SavePrefab(root);
        }

        GameObject BuildBlossom()
        {
            var root = new GameObject("Layered sakura tree");
            var model = new Model();
            Mesh crown = Lathe("Scalloped blossom crown", new[] { (-.52f, 0f), (-.44f, .44f), (-.26f, .89f),
                (.04f, 1f), (.30f, .81f), (.55f, .58f), (.64f, .22f), (.66f, 0f) }, 16, .21f);
            var random = new System.Random(115);
            var trunkMid = new Vector3(-.2f, 1.4f, .045f);
            model.Bar(Vector3.down * .12f, trunkMid, .39f, Wood, Primitive(PrimitiveType.Cylinder));
            model.Bar(trunkMid, new Vector3(.07f, 2.67f, -.09f), .29f, Wood, Primitive(PrimitiveType.Cylinder));
            for (int i = 0; i < 7; i++)
            {
                float angle = (i * 51 + 14) * Mathf.Deg2Rad;
                var lateral = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var baseBranch = trunkMid + Vector3.up * (i * .10f);
                var middle = lateral * (i % 2 == 0 ? .78f : .52f) + Vector3.up * (2.42f + i * .055f);
                var end = lateral * (i % 2 == 0 ? 1.55f : 1.19f) + Vector3.up * (2.88f + i * .09f);
                model.Bar(baseBranch, middle, .20f, Wood, Primitive(PrimitiveType.Cylinder));
                model.Bar(middle, end, .11f, Wood, Primitive(PrimitiveType.Cylinder));
                for (int layer = 0; layer < 5; layer++)
                {
                    float shift = (float)random.NextDouble() * .53f;
                    var offset = new Vector3(Mathf.Cos(layer * 2.4f) * shift, .06f + layer * .11f, Mathf.Sin(layer * 2.4f) * shift);
                    model.Add(crown, Blossoms[Mathf.Min(2, layer / 2)], end + offset,
                        new Vector3(.87f - layer * .08f, .62f - layer * .025f, .81f - layer * .08f),
                        Quaternion.Euler(0, random.Next(360), 0));
                }
            }
            model.Build(root.transform, "Blossom prop");
            return SavePrefab(root);
        }

        GameObject BuildPavilion()
        {
            var root = new GameObject("Curved roof market pavilion");
            var model = new Model();
            model.Add(Cube, Cliff, new Vector3(0, .12f, 0), new Vector3(3.2f, .24f, 2.6f));
            model.Add(Cube, Wood, new Vector3(0, .285f, 0), new Vector3(3.04f, .10f, 2.44f));
            for (int i = -1; i <= 1; i += 2)
            for (int j = -1; j <= 1; j += 2)
            {
                var post = new Vector3(i * 1.27f, 1.35f, j * .95f);
                model.Add(Cube, Wood, post, new Vector3(.17f, 2.16f, .17f));
                model.Add(Cube, Gold, post + Vector3.down * .86f, new Vector3(.23f, .22f, .23f));
                model.Add(Bulb, AmberLight, post + new Vector3(-i * .36f, .65f, -.16f * j), new Vector3(.23f, .34f, .23f));
            }
            for (int i = -1; i <= 1; i += 2)
            {
                model.Add(Cube, Jade, new Vector3(0, 2.35f, i * .98f), new Vector3(2.92f, .22f, .17f));
                model.Add(Cube, Gold, new Vector3(0, 2.42f, i * 1.08f), new Vector3(2.88f, .045f, .047f));
                model.Add(Cube, Purple, new Vector3(i * 1.26f, 2.36f, 0), new Vector3(.15f, .22f, 2.15f));
                for (int a = -6; a <= 6; a++)
                {
                    model.Add(Cube, Jade, new Vector3(a * .207f, .82f, i * 1.04f), new Vector3(.046f, .62f, .071f));
                    model.Add(Cube, Gold, new Vector3(a * .207f, 2.28f, i * 1.08f), new Vector3(.077f, .08f, .05f));
                }
            }
            model.Add(Cube, Wood, new Vector3(0, .61f, .12f), new Vector3(2.00f, .63f, .56f));
            model.Add(Cube, Ivory, new Vector3(0, .97f, .12f), new Vector3(2.20f, .10f, .68f));
            model.Add(TileRoof, RoofTile, Vector3.up * 2.52f, new Vector3(1.78f, .85f, 1.39f));
            model.Bar(new Vector3(-1.79f, 3.24f, 0), new Vector3(1.79f, 3.24f, 0), .13f, Gold);
            model.Add(Bulb, AmberLight, Vector3.up * 3.40f, Vector3.one * .33f);
            model.Build(root.transform, "Pavilion prop");
            return SavePrefab(root);
        }

        internal static GameObject Place(GameObject prefab, Transform parent, Vector3 point, float size, float yaw)
        {
            var item = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            item.transform.SetLocalPositionAndRotation(point, Quaternion.Euler(0, yaw, 0));
            item.transform.localScale = Vector3.one * size;
            return item;
        }

        internal static GameObject SavePrefab(GameObject root)
        {
            string asset = AssetFolder + "/Prefabs/" + root.name + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, asset);
            Object.DestroyImmediate(root);
            if (!prefab) throw new InvalidOperationException("Could not save " + asset);
            return prefab;
        }

        public static Texture2D Texture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>(AssetFolder + "/Textures/" + name + ".png");
        public static Texture2D LegacyTexture(string name) =>
            AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/DigiPhant/Art/BottleVillage/Textures/" + name + ".png");

        public static Material Lit(string name, Color color, float smoothness, float metal = 0,
            Texture2D texture = null, Texture2D normal = null, Color emission = default)
        {
            var material = MaterialFor(name, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", smoothness);
            material.SetFloat("_Metallic", metal);
            material.SetTexture("_BaseMap", texture);
            if (normal)
            {
                material.SetTexture("_BumpMap", normal);
                material.SetFloat("_BumpScale", .48f);
                material.EnableKeyword("_NORMALMAP");
            }
            if (emission.maxColorComponent > 0)
            {
                material.SetColor("_EmissionColor", emission);
                material.EnableKeyword("_EMISSION");
            }
            return material;
        }

        static Material Liquid(string name, Color color, float falling)
        {
            var material = MaterialFor(name, "DigiPhant/Festival Liquid");
            material.SetColor("_Tint", color);
            material.SetFloat("_Falling", falling);
            return material;
        }

        public static Material MaterialFor(string name, string shaderName)
        {
            string path = AssetFolder + "/Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                var shader = Shader.Find(shaderName);
                if (!shader) throw new InvalidOperationException("Missing shader " + shaderName);
                material = new Material(shader) { name = name, enableInstancing = true };
                AssetDatabase.CreateAsset(material, path);
            }
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
