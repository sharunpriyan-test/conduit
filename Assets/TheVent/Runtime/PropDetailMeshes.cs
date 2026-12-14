using System;
using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal static class PropDetailMeshes
    {
        internal static Mesh BeveledCase()
        {
            const float core = .425f, edge = .5f - core;
            float[] stops = { -.5f, -core, core, .5f };
            var p = new List<Vector3>(96);
            var n = new List<Vector3>(96);
            var uv = new List<Vector2>(96);
            var t = new List<int>(324);
            foreach (Vector3 front in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
            {
                Vector3 right = Mathf.Abs(front.y) > .5f ? Vector3.right : Vector3.Cross(Vector3.up, front);
                Vector3 up = Vector3.Cross(front, right);
                int start = p.Count;
                for (int row = 0; row < stops.Length; row++)
                for (int col = 0; col < stops.Length; col++)
                {
                    Vector3 point = front * .5f + right * stops[col] + up * stops[row];
                    Vector3 inside = new(Mathf.Clamp(point.x, -core, core), Mathf.Clamp(point.y, -core, core), Mathf.Clamp(point.z, -core, core));
                    Vector3 normal = (point - inside).normalized;
                    p.Add(inside + normal * edge);
                    n.Add(normal);
                    uv.Add(new Vector2(stops[col] + .5f, stops[row] + .5f));
                    if (col < stops.Length - 1 && row < stops.Length - 1)
                    {
                        int a = start + row * stops.Length + col;
                        t.AddRange(new[] { a, a + 1, a + stops.Length, a + 1, a + stops.Length + 1, a + stops.Length });
                    }
                }
            }
            Mesh mesh = Build("Radius formed case", p, uv, t);
            mesh.SetNormals(n);
            return mesh;
        }

        internal static Mesh Head(string name)
        {
            return Surface(name, 26, 40, (latitude, angle) =>
            {
                float y = Mathf.Cos(latitude);
                float r = Mathf.Sin(latitude);
                float front = Mathf.Cos(angle);
                float width = Mathf.Lerp(.33f, .49f, (1 + y) * .5f);
                float x = Mathf.Sin(angle) * r * width;
                float z = (front >= 0 ? Mathf.Pow(front, .65f) : front * .89f) * r * .414f;
                float height = y * .5f;
                if (front > 0)
                {
                    float side = Mathf.Abs(x + .014f);
                    float brow = Bump(side - .22f, height - .20f, .14f, .060f) * .062f;
                    float socket = Bump(side - .22f, height - .109f, .105f, .080f) * .093f;
                    float nose = Bump(x + .01f, height - .019f, .069f, .165f) * .113f
                        + Bump(x + .017f, height + .069f, .108f, .033f) * .055f;
                    float cheek = Bump(side - .263f, height + .077f, .097f, .107f) * .079f;
                    float mouth = Bump(x + .025f, height + .213f, .183f, .063f) * .06f;
                    float chin = Bump(x + .021f, height + .319f, .161f, .064f) * .053f;
                    z += front * (brow - socket + nose + cheek - mouth + chin);
                    x += .012f * Mathf.Sin(height * 11) * front;
                }
                z -= (1 - Mathf.Clamp01(front)) * r * .047f;
                return new Vector3(x, height, z);
            });
        }

        internal static Mesh Torso(bool ribs, int rows = 23, int sides = 24)
        {
            return Surface(ribs ? "Emaciated chest" : "Fitted coverall torso", rows, sides, (latitude, angle) =>
            {
                float t = Mathf.Cos(latitude), r = Mathf.Sin(latitude);
                float cross = Mathf.Sin(angle);
                float x = cross * r * (.42f + .16f * t + .09f * Mathf.Exp(-8 * (t - .54f) * (t - .54f)));
                float dorsal = Mathf.Cos(angle);
                float y = dorsal * r * (.41f + .09f * t);
                if (ribs)
                    y += Mathf.Max(0, dorsal) * r * (.075f * Mathf.Sin(t * 22 - Mathf.Abs(cross) * 2.3f) + .054f * (1 - Mathf.Abs(cross)));
                else
                    y += r * .053f * Mathf.Sin(t * 13 + cross * 2.7f) * cross * cross;
                return new Vector3(-x, y, t * .5f);
            });
        }

        internal static Mesh Sleeve(bool bare, int rows = 16, int sides = 14)
        {
            return Surface(bare ? "Tapered anatomical limb" : "Folded coverall limb", rows, sides, (latitude, angle) =>
            {
                float y = Mathf.Cos(latitude);
                float end = Mathf.Max(0f, Mathf.Sin(latitude));
                float radius = Mathf.Pow(end, .38f) * (.42f - y * .103f);
                radius *= 1 + (bare ? .08f : .14f) * Mathf.Sin(y * 12f + angle * 1.5f);
                return new Vector3(Mathf.Sin(angle) * radius, y, Mathf.Cos(angle) * radius * .88f);
            });
        }

        internal static Mesh Hair()
        {
            return Surface("Swept hair with a split part", 14, 32, (latitude, angle) =>
            {
                float k = latitude / Mathf.PI;
                float front = Mathf.Cos(angle);
                float bottom = 1.55f + .84f * Mathf.Max(0, -front) + .29f * Mathf.Abs(Mathf.Sin(angle));
                float t = bottom * k;
                float wave = Mathf.Sin(angle * 13 + k * 8) * .014f * k;
                return new Vector3(Mathf.Sin(angle) * Mathf.Sin(t) * (.49f + wave),
                    Mathf.Cos(t) * .47f + .067f, Mathf.Cos(angle) * Mathf.Sin(t) * (.455f + wave) - .064f);
            });
        }

        internal static Mesh Faceted(Mesh source)
        {
            Vector3[] positions = source.vertices;
            Vector2[] texcoords = source.uv;
            int[] indices = source.triangles;
            var vertices = new Vector3[indices.Length];
            var uv = new Vector2[indices.Length];
            for (int i = 0; i < indices.Length; i++)
            {
                vertices[i] = positions[indices[i]];
                uv[i] = texcoords[indices[i]];
                indices[i] = i;
            }
            var mesh = new Mesh { name = source.name + " | flat planes", vertices = vertices, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            UnityEngine.Object.Destroy(source);
            return mesh;
        }

        internal static Mesh Surface(string name, int rows, int sides, Func<float, float, Vector3> vertex)
        {
            int stride = sides + 1;
            var p = new List<Vector3>((rows + 1) * stride);
            var uv = new List<Vector2>(p.Capacity);
            var t = new List<int>(rows * sides * 6);
            for (int row = 0; row <= rows; row++)
            for (int col = 0; col <= sides; col++)
            {
                float u = (float)col / sides, v = (float)row / rows;
                p.Add(vertex(v * Mathf.PI, u * Mathf.PI * 2));
                uv.Add(new Vector2(u, 1 - v));
                if (row == rows || col == sides) continue;
                int a = row * stride + col;
                t.AddRange(new[] { a, a + stride, a + 1, a + 1, a + stride, a + stride + 1 });
            }
            Mesh mesh = Build(name, p, uv, t);
            mesh.RecalculateNormals();
            // Keep the duplicated UV seam smooth.
            Vector3[] normals = mesh.normals;
            for (int row = 0; row <= rows; row++)
            {
                int start = row * stride;
                normals[start] = normals[start + sides] = (normals[start] + normals[start + sides]).normalized;
            }
            mesh.normals = normals;
            return mesh;
        }

        private static Mesh Build(string name, List<Vector3> positions, List<Vector2> uv, List<int> indices)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(positions);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        private static float Bump(float x, float y, float width, float height) =>
            Mathf.Exp(-(x * x / (width * width) + y * y / (height * height)));
    }
}
