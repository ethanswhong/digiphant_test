using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DigiPhant.Editor
{
    internal static class SojuphantFestivalMeshes
    {
        public const string AssetFolder = "Assets/DigiPhant/Art/Festival";
        static readonly Dictionary<string, Mesh> primitives = new Dictionary<string, Mesh>();
        public static Mesh Cube => Primitive(PrimitiveType.Cube);
        public static Mesh Ball => Primitive(PrimitiveType.Sphere);

        public static Mesh Primitive(PrimitiveType type)
        {
            if (primitives.TryGetValue(type.ToString(), out var cached) && cached) return cached;
            var sample = GameObject.CreatePrimitive(type);
            var mesh = sample.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(sample);
            primitives[type.ToString()] = mesh;
            return mesh;
        }

        // The same radial mesh is reused for capitals, tile roof ornaments and fountain vessels.
        public static Mesh Lathe(string name, (float y, float radius)[] rings, int sides, float warp = 0)
        {
            var vertices = new Vector3[rings.Length * (sides + 1)];
            var uv = new Vector2[vertices.Length];
            var faces = new List<int>();
            for (int r = 0; r < rings.Length; r++)
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                float radius = rings[r].radius * (1 + warp * (.58f * Mathf.Sin(angle * 5 + r * .35f) + .42f * Mathf.Cos(angle * 9)));
                int p = r * (sides + 1) + i;
                vertices[p] = new Vector3(Mathf.Cos(angle) * radius, rings[r].y, Mathf.Sin(angle) * radius);
                uv[p] = new Vector2(i / (float)sides, r / (float)(rings.Length - 1));
                if (r == 0 || i == sides) continue;
                int a = p - sides - 1;
                faces.AddRange(new[] { a, p, a + 1, p, p + 1, a + 1 });
            }
            var mesh = Create(vertices, uv, faces.ToArray());
            var normals = mesh.normals;
            for (int i = 0; i < rings.Length; i++)
            {
                int first = i * (sides + 1);
                normals[first] = normals[first + sides] = (normals[first] + normals[first + sides]).normalized;
            }
            mesh.normals = normals;
            mesh.RecalculateTangents();
            return Save(mesh, name);
        }

        public static Mesh Roof(string name)
        {
            const int sections = 20;
            var vertices = new Vector3[(sections + 1) * (sections + 1)];
            var uv = new Vector2[vertices.Length];
            var faces = new List<int>();
            for (int z = 0; z <= sections; z++)
            for (int x = 0; x <= sections; x++)
            {
                float u = x / (float)sections;
                float v = z / (float)sections;
                float side = Mathf.Abs(u * 2 - 1), edge = Mathf.Abs(v * 2 - 1);
                float height = (1 - Mathf.Pow(edge, .72f)) * .83f
                    + Mathf.Pow(edge * side, 5) * .27f
                    + Mathf.Cos(u * sections * Mathf.PI) * .024f;
                int i = z * (sections + 1) + x;
                vertices[i] = new Vector3(u * 2 - 1, height, v * 2 - 1);
                uv[i] = new Vector2(u, v);
                if (x == sections || z == sections) continue;
                faces.AddRange(new[] { i, i + sections + 1, i + 1, i + 1, i + sections + 1, i + sections + 2 });
            }
            return Save(Create(vertices, uv, faces.ToArray()), name);
        }

        public static Mesh Ribbon(string name, Vector3[] route, float inner, float outer, float height)
        {
            var positions = new Vector3[route.Length * 2];
            var uv = new Vector2[positions.Length];
            var faces = new List<int>();
            float distance = 0;
            for (int i = 0; i < route.Length; i++)
            {
                Vector3 incoming = (route[i] - route[Mathf.Max(0, i - 1)]).normalized;
                Vector3 outgoing = (route[Mathf.Min(route.Length - 1, i + 1)] - route[i]).normalized;
                if (incoming == Vector3.zero) incoming = outgoing;
                if (outgoing == Vector3.zero) outgoing = incoming;
                Vector3 normal = Vector3.Cross(Vector3.up, outgoing);
                Vector3 miter = (Vector3.Cross(Vector3.up, incoming) + normal).normalized;
                Vector3 stretch = miter / Vector3.Dot(normal, miter);
                int a = i * 2;
                if (i > 0) distance += Vector3.Distance(route[i - 1], route[i]);
                positions[a] = route[i] + stretch * inner + Vector3.up * height;
                positions[a + 1] = route[i] + stretch * outer + Vector3.up * height;
                uv[a] = new Vector2(0, distance / 1.56f);
                uv[a + 1] = new Vector2(1, distance / 1.56f);
                if (i == route.Length - 1) continue;
                if (inner > outer) faces.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });
                else faces.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            return Save(Create(positions, uv, faces.ToArray()), name);
        }

        public static Mesh SignShell(Texture2D face, string name)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!image.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(face))))
                    throw new InvalidOperationException("Cannot read sign silhouette " + face.name);
                var pixels = image.GetPixels32();
                var top = new List<Vector2>();
                var bottom = new List<Vector2>();
                const int samples = 80;
                for (int i = 0; i <= samples; i++)
                {
                    int x = i * (image.width - 1) / samples;
                    int low = image.height, high = -1;
                    for (int y = 0; y < image.height; y++)
                    {
                        if (pixels[y * image.width + x].a < 128) continue;
                        low = Mathf.Min(low, y);
                        high = Mathf.Max(high, y);
                    }
                    if (high < 0) continue;
                    float u = x / (float)(image.width - 1) - .5f;
                    top.Add(new Vector2(u, high / (float)(image.height - 1) - .5f));
                    bottom.Add(new Vector2(u, low / (float)(image.height - 1) - .5f));
                }
                if (top.Count < 2) throw new InvalidOperationException("Empty sign silhouette " + face.name);
                bottom.Reverse();
                top.AddRange(bottom);
                var vertices = new List<Vector3>();
                var uv = new List<Vector2>();
                var faces = new List<int>();
                for (int i = 0; i < top.Count; i++)
                {
                    var a = top[i];
                    var b = top[(i + 1) % top.Count];
                    int start = vertices.Count;
                    vertices.Add(new Vector3(a.x, a.y, 0));
                    vertices.Add(new Vector3(b.x, b.y, 0));
                    vertices.Add(new Vector3(a.x, a.y, 1));
                    vertices.Add(new Vector3(b.x, b.y, 1));
                    for (int j = 0; j < 4; j++) uv.Add(Vector2.zero);
                    faces.AddRange(new[] { start, start + 2, start + 1, start + 1, start + 2, start + 3 });
                    vertices.Add(new Vector3(0, 0, 1));
                    uv.Add(Vector2.zero);
                    faces.AddRange(new[] { start + 4, start + 3, start + 2 });
                }
                return Save(Create(vertices.ToArray(), uv.ToArray(), faces.ToArray()), name);
            }
            finally { Object.DestroyImmediate(image); }
        }

        public static Mesh Star()
        {
            var vertices = new Vector3[12];
            var uv = new Vector2[12];
            var indices = new List<int>();
            for (int i = 0; i < 10; i++)
            {
                float angle = i * Mathf.PI / 5;
                float radius = i % 2 == 0 ? .5f : .23f;
                vertices[i + 1] = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle)) * radius;
                indices.AddRange(new[] { 0, i + 1, (i + 1) % 10 + 1 });
            }
            return Save(Create(vertices, uv, indices.ToArray()), "Five point festival star");
        }

        public static Mesh Pour(string name, Vector3 start, Vector3 end)
        {
            const int segments = 17, sides = 10;
            var points = new Vector3[(segments + 1) * (sides + 1)];
            var uv = new Vector2[points.Length];
            var faces = new List<int>();
            for (int i = 0; i <= segments; i++)
            {
                float t = i / (float)segments;
                var center = Vector3.Lerp(start, end, t);
                center.y = Mathf.Lerp(start.y, end.y, t * t);
                var slope = end - start;
                slope.y *= Mathf.Max(.12f, 2 * t);
                var frame = Quaternion.FromToRotation(Vector3.up, slope);
                for (int j = 0; j <= sides; j++)
                {
                    float angle = j * (2 * Mathf.PI / sides);
                    int index = i * (sides + 1) + j;
                    float width = Mathf.Lerp(.105f, .065f, t);
                    points[index] = center + frame * new Vector3(Mathf.Cos(angle) * width, 0, Mathf.Sin(angle) * width);
                    uv[index] = new Vector2(j / (float)sides, t * 2);
                    if (i == 0 || j == sides) continue;
                    int before = index - sides - 1;
                    faces.AddRange(new[] { before, index, before + 1, index, index + 1, before + 1 });
                }
            }
            return Save(Create(points, uv, faces.ToArray()), name);
        }

        public static Mesh Create(Vector3[] points, Vector2[] uv, int[] faces)
        {
            var mesh = new Mesh { vertices = points, uv = uv, triangles = faces };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Mesh Save(Mesh mesh, string name)
        {
            string path = AssetFolder + "/Meshes/" + name + ".asset";
            mesh.name = name;
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }

        // Group by material within a prop or small district to keep geometry rich and draw calls bounded.
        public sealed class Model
        {
            readonly Dictionary<Material, List<CombineInstance>> groups = new Dictionary<Material, List<CombineInstance>>();
            public void Add(Mesh mesh, Material surface, Vector3 position, Vector3 size, Quaternion rotation = default)
            {
                if (!groups.TryGetValue(surface, out var parts)) groups[surface] = parts = new List<CombineInstance>();
                var matrix = Matrix4x4.TRS(position, rotation == default ? Quaternion.identity : rotation, size);
                parts.Add(new CombineInstance { mesh = mesh, transform = matrix });
            }

            public void Bar(Vector3 a, Vector3 b, float width, Material surface, Mesh mesh = null)
            {
                Vector3 delta = b - a;
                var rotation = Quaternion.FromToRotation(Vector3.up, delta);
                Vector3 scale = new Vector3(width, delta.magnitude, width);
                if (mesh) scale.y *= .5f; // Unity cylinder primitive has height 2.
                Add(mesh ? mesh : Cube, surface, (a + b) * .5f, scale, rotation);
            }

            public void Build(Transform root, string name)
            {
                foreach (var (surface, parts) in groups)
                {
                    var result = new Mesh { indexFormat = IndexFormat.UInt32 };
                    result.CombineMeshes(parts.ToArray(), true, true);
                    var mesh = Save(result, name + " - " + surface.name);
                    Part(root, surface.name, mesh, surface, Vector3.zero, Vector3.one);
                }
            }
        }

        public static MeshRenderer Part(Transform parent, string name, Mesh mesh, Material material, Vector3 position, Vector3 size)
        {
            var item = Group(parent, name, position);
            item.localScale = size;
            item.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = item.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            return renderer;
        }

        public static Transform Group(Transform parent, string name, Vector3 position)
        {
            var result = new GameObject(name).transform;
            result.SetParent(parent, false);
            result.localPosition = position;
            return result;
        }
    }
}
