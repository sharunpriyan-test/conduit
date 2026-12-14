using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal enum UncannyFace { Ada, Technician }

    internal static class UncannyFaces
    {
        private const int Columns = 13, Rows = 13;
        private static readonly float[] Heights =
            { -.516f, -.422f, -.373f, -.274f, -.192f, -.079f, .031f, .104f, .182f, .269f, .396f, .488f, .538f };
        private static readonly float[] Widths =
            { .123f, .272f, .371f, .413f, .447f, .466f, .473f, .460f, .447f, .452f, .402f, .27f, .116f };
        private static readonly float[] Depths =
            { .300f, .389f, .439f, .420f, .443f, .431f, .379f, .350f, .367f, .397f, .336f, .250f, .111f };

        private readonly struct Opening
        {
            public readonly int Left, Right, Bottom, Top;

            public Opening(int left, int right, int bottom, int top)
            {
                Left = left;
                Right = right;
                Bottom = bottom;
                Top = top;
            }

            public bool Covers(int col, int row) => col >= Left && col < Right && row >= Bottom && row < Top;
        }

        private static readonly Opening Mouth = new(2, 10, 2, 4);
        private static readonly Opening LeftEye = new(2, 5, 6, 8);
        private static readonly Opening RightEye = new(7, 10, 6, 8);

        internal static Mesh Create(UncannyFace face)
        {
            var model = new FaceMesh();
            for (int row = 0; row < Rows - 1; row++)
            for (int col = 0; col < Columns - 1; col++)
            {
                if (Mouth.Covers(col, row) || LeftEye.Covers(col, row) || RightEye.Covers(col, row)) continue;
                Vertex a = Front(face, row, col), b = Front(face, row, col + 1);
                Vertex c = Front(face, row + 1, col + 1), d = Front(face, row + 1, col);
                if ((row + col) % 2 == 0) model.Quad(a, b, c, d);
                else model.Quad(b, c, d, a);
            }

            const int wrap = 7;
            for (int row = 0; row < Rows - 1; row++)
            for (int section = 0; section < wrap; section++)
                model.Quad(Back(face, row, section, wrap), Back(face, row, section + 1, wrap),
                    Back(face, row + 1, section + 1, wrap), Back(face, row + 1, section, wrap));

            foreach (int row in new[] { 0, Rows - 1 })
            {
                var center = new Vertex(new Vector3(0, Heights[row], -.071f), new Vector2(.5f, row / 12f), .84f);
                for (int col = 0; col < Columns - 1; col++)
                    Cap(model, center, Front(face, row, col), Front(face, row, col + 1), row == 0);
                for (int i = 0; i < wrap; i++)
                    Cap(model, center, Back(face, row, i, wrap), Back(face, row, i + 1, wrap), row == 0);
            }

            Cavity(model, face, LeftEye, .115f, .020f, .72f, Color.white);
            Cavity(model, face, RightEye, .115f, .020f, .72f, Color.white);
            Cavity(model, face, Mouth, .127f, .027f, .80f, new Color(1f, .64f, .63f));
            return model.Finish(face + " | faceted head with inset sockets and grin");
        }

        internal static Vector3 Eye(UncannyFace face, bool left)
        {
            Opening opening = left ? LeftEye : RightEye;
            Vector3 center = Center(face, opening);
            return center + new Vector3(left ? .007f : -.007f, .007f, -.061f);
        }

        internal static Vector3 Tooth(UncannyFace face, int column)
        {
            Vector3 rim = Front(face, Mouth.Top, column).Position;
            return rim + new Vector3(0, -.032f - .005f * (column % 3), -.041f);
        }

        private static Vertex Front(UncannyFace face, int row, int col)
        {
            float u = (col - 6f) / 6;
            float width = Widths[row];
            float x = u * width + .023f * Mathf.Sin(row * .57f);
            float y = Heights[row];
            float z = Depths[row] - Mathf.Pow(Mathf.Abs(u), 1.65f) * (.14f + .04f * Mathf.Sin(row * .58f));
            float shade = .91f;
            if (row is >= 5 and <= 9)
            {
                float central = Mathf.Max(0, 1 - Mathf.Abs(col - 6) / 2f);
                float bridge = row switch { 5 => .186f, 6 => .142f, 7 => .084f, 8 => .053f, _ => .020f };
                z += bridge * central;
                if (row == 5)
                {
                    y -= .056f * central;
                    z += .062f * (col is 2 or 10 ? 1 : 0);
                }
                if (row is >= 6 and <= 8)
                {
                    bool socket = col is >= 2 and <= 5 or >= 7 and <= 10;
                    if (socket)
                    {
                        float inward = col is 5 or 7 ? 1 : 0;
                        if (col is 2 or 5 or 7 or 10)
                        {
                            y = Mathf.Lerp(y, Heights[7], inward > 0 ? .32f : .54f);
                            z += inward > 0 ? .030f : .018f;
                        }
                        y += u * (face == UncannyFace.Ada ? .027f : .062f);
                        y += row == 8 ? -.034f * inward : 0;
                        shade = row == 8 ? .35f : .42f;
                    }
                }
                if (row == 9) z += col is 3 or 4 or 8 or 9 ? .044f : 0;
            }
            if (row is >= 2 and <= 4)
            {
                const float spread = .310f;
                if (col is < 2 or > 10)
                {
                    float side = col < 2 ? -1 : 1;
                    x = .021f + side * (spread + (col is 0 or 12 ? .095f : .047f));
                    return new Vertex(new Vector3(x, y, z), new Vector2(col / 12f, row / 12f), shade);
                }
                float s = (col - 6f) / 4;
                float edge = Mathf.Abs(s);
                float lift = Mathf.Pow(edge, 1.58f) * .181f;
                float pinch = face switch
                {
                    UncannyFace.Ada => .097f,
                    UncannyFace.Technician => .060f,
                    _ => 0
                };
                float corner = face == UncannyFace.Ada ? -.020f : .037f;
                x = s * spread + .021f;
                y = row switch
                {
                    2 => -.405f + lift + .087f * edge + pinch * (1 - edge),
                    3 => -.314f + lift + pinch * .46f * (1 - edge),
                    _ => -.234f + lift * .66f
                };
                if (col is 2 or 10) y = -.134f + (row - 3) * .013f;
                y += corner * s;
                z = .451f - edge * .125f + (row == 4 ? .027f : 0);
                shade = row == 2 ? .55f : .42f;
            }
            if (row == 1) y += u * .029f;
            return new Vertex(new Vector3(x, y, z), new Vector2(col / 12f, row / 12f), shade);
        }

        private static Vertex Back(UncannyFace face, int row, int section, int sections)
        {
            if (section == 0) return Front(face, row, Columns - 1);
            if (section == sections) return Front(face, row, 0);
            float t = Mathf.PI * section / sections;
            Vector3 right = Front(face, row, Columns - 1).Position;
            Vector3 left = Front(face, row, 0).Position;
            float depth = .51f * Mathf.Sin(t) * Mathf.Lerp(.52f, 1, Widths[row] / .47f);
            Vector3 at = new(Mathf.Lerp(left.x, right.x, (1 + Mathf.Cos(t)) * .5f),
                Mathf.Lerp(right.y, left.y, (float)section / sections), (left.z + right.z) * .5f - depth);
            return new Vertex(at, new Vector2((float)section / sections, row / 12f), .79f);
        }

        private static void Cap(FaceMesh model, Vertex center, Vertex a, Vertex b, bool bottom)
        {
            if (bottom) model.Triangle(center, b, a);
            else model.Triangle(center, a, b);
        }

        private static Vector3 Center(UncannyFace face, Opening hole)
        {
            return (Front(face, hole.Bottom, hole.Left).Position + Front(face, hole.Bottom, hole.Right).Position +
                Front(face, hole.Top, hole.Left).Position + Front(face, hole.Top, hole.Right).Position +
                Front(face, hole.Bottom, (hole.Left + hole.Right) / 2).Position +
                Front(face, hole.Top, (hole.Left + hole.Right) / 2).Position) / 6f;
        }

        private static void Cavity(FaceMesh model, UncannyFace face, Opening hole, float depth, float shade, float inset, Color tint)
        {
            var rim = new List<Vertex>();
            for (int col = hole.Left; col < hole.Right; col++) rim.Add(Front(face, hole.Bottom, col));
            for (int row = hole.Bottom; row < hole.Top; row++) rim.Add(Front(face, row, hole.Right));
            for (int col = hole.Right; col > hole.Left; col--) rim.Add(Front(face, hole.Top, col));
            for (int row = hole.Top; row > hole.Bottom; row--) rim.Add(Front(face, row, hole.Left));
            Vector3 center = Center(face, hole);
            var bottom = new Vertex(center - Vector3.forward * (depth + .046f), new Vector2(.5f, .5f), .008f, tint);
            for (int i = 0; i < rim.Count; i++)
            {
                Vertex a = rim[i], b = rim[(i + 1) % rim.Count];
                Vertex aa = Recess(a), bb = Recess(b);
                model.Quad(a, b, bb, aa);
                model.Triangle(aa, bb, bottom);
            }

            Vertex Recess(Vertex v) => new(Vector3.Lerp(center, v.Position, inset) - Vector3.forward * depth, v.Uv, shade, tint);
        }

        private readonly struct Vertex
        {
            public readonly Vector3 Position;
            public readonly Vector2 Uv;
            public readonly Color Color;

            public Vertex(Vector3 position, Vector2 uv, float shade, Color? tint = null)
            {
                Position = position;
                Uv = uv;
                Color = (tint ?? UnityEngine.Color.white) * shade;
            }
        }

        private sealed class FaceMesh
        {
            private readonly List<Vector3> vertices = new();
            private readonly List<Vector2> uv = new();
            private readonly List<Color> colors = new();

            public void Quad(Vertex a, Vertex b, Vertex c, Vertex d)
            {
                Triangle(a, b, c);
                Triangle(a, c, d);
            }

            public void Triangle(Vertex a, Vertex b, Vertex c)
            {
                float facet = .94f + .09f * Mathf.Repeat(Mathf.Sin(vertices.Count * 81.7f) * 43758.45f, 1);
                Add(a, facet);
                Add(b, facet);
                Add(c, facet);
            }

            private void Add(Vertex vertex, float facet)
            {
                vertices.Add(vertex.Position);
                uv.Add(vertex.Uv);
                colors.Add(vertex.Color * facet);
            }

            public Mesh Finish(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colors);
                var indices = new int[vertices.Count];
                for (int i = 0; i < indices.Length; i++) indices[i] = i;
                mesh.SetTriangles(indices, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }
    }
}
