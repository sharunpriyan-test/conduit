using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HolidayMaintenance
{
    internal sealed partial class DuctSurveyMap
    {
        internal const float GridStep = 20f;
        internal const float InkHeight = .028f;
        private const int CurveSteps = 16;
        internal static readonly Color DuctColor = new(.55f, .59f, .59f);
        internal static readonly Color RiserColor = new(.38f, .52f, .64f);
        internal static readonly Color SlopeColor = new(.65f, .54f, .36f);
        internal static readonly Color InkColor = new(1f, .41f, .34f);

        internal sealed class Passage
        {
            internal readonly Vector3[] Points;
            internal readonly Vector3[] Tangents;
            internal readonly DuctGrade Grade;
            internal readonly DuctRiser Riser;
            internal Vector3 LabelAt => Riser != null ? Riser.At(Riser.Length * .5f) :
                Grade != null ? Grade.FloorAt((Grade.Start + Grade.End) * .5f) : Points[Points.Length / 2];
            internal string Code => Riser?.Code ?? Grade?.Code;

            internal Vector3 At(float progress)
            {
                int segment = Mathf.Clamp(Mathf.FloorToInt(progress), 0, Points.Length - 2);
                return Vector3.Lerp(Points[segment], Points[segment + 1], progress - segment);
            }

            internal Passage(Vector3[] points, DuctGrade grade = null, DuctRiser riser = null)
            {
                Points = points;
                Grade = grade;
                Riser = riser;
                Tangents = new Vector3[points.Length];
                for (int i = 0; i < points.Length; i++)
                {
                    Vector3 incoming = i == 0 ? Vector3.zero : (points[i] - points[i - 1]).normalized;
                    Vector3 outgoing = i == points.Length - 1 ? Vector3.zero : (points[i + 1] - points[i]).normalized;
                    Tangents[i] = (incoming + outgoing).normalized;
                }
            }

            internal Vector3 TangentAt(float progress)
            {
                int segment = Mathf.Clamp(Mathf.FloorToInt(progress), 0, Points.Length - 2);
                return Vector3.Lerp(Tangents[segment], Tangents[segment + 1], progress - segment).normalized;
            }
        }

        private static readonly Color Background = new(.042f, .076f, .127f);
        private static readonly Color Grid = new(.069f, .111f, .167f);
        private static readonly Color MajorGrid = new(.089f, .14f, .194f);
        private readonly DuctWorld world;
        private readonly Dictionary<DuctEdge, Passage> passages = new();
        private readonly HashSet<DuctEdge> rendered = new();
        private readonly List<Vector3> vertices = new();
        private readonly List<Color> colors = new();
        private readonly List<Vector3> normals = new();
        private readonly List<int> triangles = new();
        private readonly Camera camera;
        private readonly CommandBuffer commands;
        private readonly CommandBuffer inkCommands;
        private readonly Material material;
        private readonly Mesh ink;
        private readonly Mesh grid;
        private readonly List<DuctWorld.SurveyPiece> surveyPieces = new();
        private readonly Dictionary<(Material material, DuctWorld.SurveyCut cut), MaterialPropertyBlock> surveyProperties = new();
        private Bounds bounds;
        private RenderTexture target;
        private bool built;
        private SurveyPencil renderedPencil;
        private uint inkRevision;
        internal RenderTexture Texture => target;
        internal uint TriangleCount { get; private set; }
        internal IReadOnlyList<DuctWorld.SurveyPiece> VisiblePieces => surveyPieces;
        internal Passage Route(DuctEdge edge) => passages[edge];

        internal DuctSurveyMap(Transform parent, DuctLayout layout, DuctWorld world)
        {
            this.world = world;
            foreach (DuctEdge edge in layout.Edges) passages.Add(edge, BuildPassage(layout, edge));
            var rig = new GameObject("Survey map camera");
            rig.transform.SetParent(parent, false);
            camera = rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.renderingPath = RenderingPath.Forward;
            camera.cullingMask = 0;
            camera.useOcclusionCulling = false;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.allowHDR = false;
            camera.allowMSAA = true;
            camera.nearClipPlane = .1f;
            camera.farClipPlane = 1200;
            material = new Material(Resources.Load<Shader>("Vent/SurveyMap"));
            material.SetVector("_GridPaper", Background.linear);
            material.SetVector("_GridMinor", Grid.linear);
            material.SetVector("_GridMajor", MajorGrid.linear);
            material.SetFloat("_GridStep", GridStep);
            ink = new Mesh { name = "Pencil marks on duct floors" };
            ink.MarkDynamic();
            grid = new Mesh { name = "Survey grid plane" };
            grid.MarkDynamic();
            grid.vertices = new Vector3[4];
            grid.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            grid.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            commands = new CommandBuffer { name = "Draw surveyed gameplay ducts" };
            inkCommands = new CommandBuffer { name = "Draw survey pencil" };
            camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, commands);
            camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, inkCommands);
        }

        internal static Vector3 StationPoint(DuctLayout layout, Point point) =>
            layout.Bends.TryGetValue(point, out DuctBend bend) ? bend.At(.5f) : layout[point].Position;

        private static Passage BuildPassage(DuctLayout layout, DuctEdge edge)
        {
            if (layout.Grades.TryGetValue(edge, out DuctGrade grade))
            {
                var points = new List<Vector3> { grade.FloorAt(0) };
                for (int i = 0; i <= CurveSteps; i++)
                    points.Add(grade.FloorAt(Mathf.Lerp(grade.Start, grade.FloorRampStart, (float)i / CurveSteps)));
                for (int i = 0; i <= CurveSteps; i++)
                    points.Add(grade.FloorAt(Mathf.Lerp(grade.FloorRampEnd, grade.End, (float)i / CurveSteps)));
                points.Add(grade.FloorAt(grade.Run));
                return new Passage(points.ToArray(), grade);
            }

            foreach (DuctRiser riser in layout.Risers)
            {
                if (riser.Low != edge.A || riser.High != edge.B) continue;
                var points = new List<Vector3> { riser.Landing(false) };
                for (int i = 0; i <= CurveSteps; i++)
                    points.Add(riser.DuctPathAt(DuctRiser.LandingReach + DuctRiser.ArcLength * i / CurveSteps));
                for (int i = 0; i <= CurveSteps; i++)
                    points.Add(riser.DuctPathAt(DuctRiser.LandingReach + riser.ShaftLength +
                        DuctRiser.ArcLength * (1 + (float)i / CurveSteps)));
                points.Add(riser.Landing(true));
                return new Passage(points.ToArray(), riser: riser);
            }

            var path = new List<Vector3>(CurveSteps * 2 + 2);
            AddEnd(layout, edge.A, edge.B, path);
            int next = path.Count;
            AddEnd(layout, edge.B, edge.A, path);
            path.Reverse(next, path.Count - next);
            var passage = new Passage(path.ToArray());
            SetBendTangents(layout, passage, edge.A, edge.B, atStart: true);
            SetBendTangents(layout, passage, edge.B, edge.A, atStart: false);
            return passage;
        }

        private static void SetBendTangents(DuctLayout layout, Passage path, Point end, Point other, bool atStart)
        {
            if (!layout.Bends.TryGetValue(end, out DuctBend bend)) return;
            float port = BendPort(layout, end, other, bend);
            float direction = Mathf.Sign(port - .5f) * (atStart ? 1 : -1);
            for (int i = 0; i <= CurveSteps; i++)
            {
                float angle = Mathf.Lerp(.5f, port, (float)i / CurveSteps) * Mathf.PI * .5f;
                int index = atStart ? i : path.Points.Length - 1 - i;
                path.Tangents[index] = direction * (bend.Inward * Mathf.Cos(angle) + bend.Outward * Mathf.Sin(angle));
            }
        }

        private static float BendPort(DuctLayout layout, Point end, Point other, DuctBend bend) =>
            Vector3.Dot(layout.HorizontalDirection(end, other), bend.Outward) > .5f ? 1 : 0;

        private static void AddEnd(DuctLayout layout, Point end, Point other, List<Vector3> path)
        {
            if (layout.Bends.TryGetValue(end, out DuctBend bend))
            {
                float port = BendPort(layout, end, other, bend);
                for (int i = 0; i <= CurveSteps; i++) path.Add(bend.At(Mathf.Lerp(.5f, port, (float)i / CurveSteps)));
                return;
            }
            foreach (DuctRiser riser in layout.Risers)
            {
                if (end != riser.Low && end != riser.High) continue;
                path.Add(riser.Landing(end == riser.High));
                return;
            }
            path.Add(layout[end].Position);
        }

        internal void Draw(HashSet<DuctEdge> surveyed, Vector3 player, float yaw, float pitch, float zoom,
            int width, int height, Vector3 pan = default, bool centerOnPlayer = false, SurveyPencil pencil = null,
            int samples = 4, bool plan = false)
        {
            bool changed = !built || !rendered.SetEquals(surveyed);
            if (changed) Rebuild(surveyed, player);
            if (changed || pencil != renderedPencil || (pencil != null && pencil.Revision != inkRevision))
            {
                RebuildInk(pencil);
                changed = true;
            }
            changed |= EnsureTarget(width, height, samples);
            Bounds fit = bounds;
            fit.Encapsulate(player);
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 focus = (centerOnPlayer ? player : fit.center) + pan;
            Vector3 right = rotation * Vector3.right, up = rotation * Vector3.up;
            float wide = ProjectedRadius(fit.extents, right);
            float tall = ProjectedRadius(fit.extents, up);
            // Spread larger floor plans across the sheet. Cutaways retain the 3D model's real proportions.
            float aspect = (float)width / height;
            if (plan && wide > 8 && tall > 8)
                aspect = Mathf.Clamp((wide + 2) / (tall + 2), .65f, aspect);
            if (!Mathf.Approximately(camera.aspect, aspect))
            {
                camera.aspect = aspect;
                changed = true;
            }
            float size = Mathf.Max(9, Mathf.Max(tall + 1.7f, wide / camera.aspect + 1.7f) * 1.13f) / zoom;
            Vector3 cameraPosition = focus - (rotation * Vector3.forward) * 440;
            if (!changed && camera.transform.position == cameraPosition && camera.transform.rotation == rotation &&
                Mathf.Approximately(camera.orthographicSize, size)) return;
            camera.orthographicSize = size;
            camera.transform.SetPositionAndRotation(cameraPosition, rotation);
            camera.Render();
        }

        private static float ProjectedRadius(Vector3 size, Vector3 direction) =>
            Mathf.Abs(direction.x) * size.x + Mathf.Abs(direction.y) * size.y + Mathf.Abs(direction.z) * size.z;

        internal Vector2 Project(Vector3 world, Rect canvas) => ProjectModel(world, canvas);

        internal Vector2 ProjectInk(Passage route, float progress, Rect canvas)
        {
            var section = SectionAt(route, progress);
            return ProjectModel(section.Center + section.Up * InkHeight, canvas);
        }

        internal float HorizontalScale(Rect canvas) => canvas.height / (camera.orthographicSize * 2);

        internal float LocalZoom(float yaw, float pitch, float aspect, float halfHeight)
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            float tall = ProjectedRadius(bounds.extents, rotation * Vector3.up);
            float wide = ProjectedRadius(bounds.extents, rotation * Vector3.right);
            float fit = Mathf.Max(9, (Mathf.Max(tall, wide / aspect) + 1.7f) * 1.13f);
            return Mathf.Clamp(fit / halfHeight, 1f, 32f);
        }

        private float PlanStretch => camera.targetTexture.width / (camera.targetTexture.height * camera.aspect);

        internal Vector3 ScreenOffset(Vector2 delta, Rect canvas) =>
            (camera.transform.right * (delta.x / PlanStretch) - camera.transform.up * delta.y) / HorizontalScale(canvas);

        internal bool SnapInk(Vector2 pointer, Rect canvas, Passage preferred, out Passage passage, out float progress)
        {
            passage = null;
            progress = 0;
            if (!canvas.Contains(pointer)) return false;
            const float radius = 13;
            float best = radius * radius;
            float closestDepth = float.MaxValue;
            foreach (DuctEdge edge in rendered)
            {
                Passage route = Route(edge);
                Vector2 a = ProjectInk(route, 0, canvas);
                for (int i = 1; i < route.Points.Length; i++)
                {
                    Vector2 b = ProjectInk(route, i, canvas);
                    Vector2 line = b - a;
                    float t = line.sqrMagnitude > .001f
                        ? Mathf.Clamp01(Vector2.Dot(pointer - a, line) / line.sqrMagnitude) : 0;
                    float distance = (pointer - a - line * t).sqrMagnitude;
                    float score = route == preferred ? distance * .65f : distance;
                    float depth = Vector3.Dot(route.At(i - 1 + t) - camera.transform.position, camera.transform.forward);
                    if (distance <= radius * radius && (score < best - .001f ||
                        (Mathf.Abs(score - best) <= .001f && (passage == null || route == preferred || depth < closestDepth))))
                    {
                        best = score;
                        closestDepth = depth;
                        passage = route;
                        progress = i - 1 + t;
                    }
                    a = b;
                }
            }
            return passage != null;
        }

        private Vector2 ProjectModel(Vector3 point, Rect canvas)
        {
            Vector3 uv = camera.WorldToViewportPoint(point);
            return new Vector2(canvas.x + uv.x * canvas.width, canvas.y + (1 - uv.y) * canvas.height);
        }

        internal Vector2 Axis(Vector3 direction)
        {
            Vector3 local = Quaternion.Inverse(camera.transform.rotation) * direction;
            return new Vector2(local.x * PlanStretch, -local.y);
        }

        private int targetSamples;

        private bool EnsureTarget(int width, int height, int samples)
        {
            if (target != null && width == target.width && height == target.height &&
                samples == targetSamples && target.IsCreated()) return false;
            ReleaseTarget();
            targetSamples = samples;
            var descriptor = new RenderTextureDescriptor(width, height, RenderTextureFormat.ARGB32, 24) { msaaSamples = samples };
            descriptor.msaaSamples = Mathf.Max(1, SystemInfo.GetRenderTextureSupportedMSAASampleCount(descriptor));
            target = new RenderTexture(descriptor) {
                name = "Survey map", filterMode = FilterMode.Bilinear
            };
            camera.targetTexture = target;
            target.Create();
            camera.aspect = (float)width / height;
            return true;
        }

        private void Rebuild(HashSet<DuctEdge> surveyed, Vector3 player)
        {
            rendered.Clear();
            rendered.UnionWith(surveyed);
            bounds = new Bounds(player, Vector3.zero);
            foreach (DuctEdge edge in rendered)
            {
                Passage path = passages[edge];
                foreach (Vector3 at in path.Points) bounds.Encapsulate(at);
            }
            world.SurveyPieces(surveyed, surveyPieces);
            foreach (var piece in surveyPieces) bounds.Encapsulate(piece.Renderer.bounds);
            UpdateGrid();
            commands.Clear();
            commands.DrawMesh(grid, Matrix4x4.identity, material, 0, 1);
            TriangleCount = 0;
            foreach (var piece in surveyPieces)
            {
                Mesh mesh = piece.Source.sharedMesh;
                TriangleCount += mesh.GetIndexCount(0) / 3;
                commands.DrawMesh(mesh, piece.Renderer.localToWorldMatrix, material, 0, 2,
                    PropertiesFor(piece.Renderer.sharedMaterial, piece.Cut));
            }
            built = true;
        }

        private MaterialPropertyBlock PropertiesFor(Material source, DuctWorld.SurveyCut cut)
        {
            if (surveyProperties.TryGetValue((source, cut), out var properties)) return properties;
            properties = new MaterialPropertyBlock();
            properties.SetTexture("_SurveyDuctTex", source.mainTexture != null ? source.mainTexture : Texture2D.whiteTexture);
            properties.SetColor("_SurveyDuctTint", source.color);
            // Curved fittings use distance from the fitted radius instead of a flat roof plane.
            Vector4 profile = cut switch
            {
                DuctWorld.SurveyCut.Roof => new Vector4(0, 1, .082f, 0),
                DuctWorld.SurveyCut.Shaft => new Vector4(0, -1, .082f, 0),
                DuctWorld.SurveyCut.RiserLower => new Vector4(.4f, -1, .106f, 0),
                DuctWorld.SurveyCut.RiserUpper => new Vector4(.4f, 1, .106f, 0),
                DuctWorld.SurveyCut.SlopeLower => new Vector4(.3658f, -1, .071f, 0),
                DuctWorld.SurveyCut.SlopeUpper => new Vector4(.3658f, 1, .071f, 0),
                _ => new Vector4(0, 1, 1000, 0)
            };
            properties.SetVector("_SurveyDuctCut", profile);
            surveyProperties.Add((source, cut), properties);
            return properties;
        }

        private void RebuildInk(SurveyPencil pencil)
        {
            renderedPencil = pencil;
            inkRevision = pencil?.Revision ?? 0;
            ClearGeometry();
            if (pencil != null)
            {
                foreach (SurveyPencil.Trace trace in pencil.Visible)
                    AddInk(trace);
            }
            Upload(ink);
            inkCommands.Clear();
            if (triangles.Count != 0) inkCommands.DrawMesh(ink, Matrix4x4.identity, material, 0, 0);
        }

        private void UpdateGrid()
        {
            float left = Mathf.Floor((bounds.min.x - GridStep) / GridStep) * GridStep;
            float right = Mathf.Ceil((bounds.max.x + GridStep) / GridStep) * GridStep;
            float back = Mathf.Floor((bounds.min.z - GridStep) / GridStep) * GridStep;
            float front = Mathf.Ceil((bounds.max.z + GridStep) / GridStep) * GridStep;
            float y = bounds.min.y - 1.8f;
            grid.vertices = new Vector3[]
            {
                new(left, y, back), new(left, y, front), new(right, y, front), new(right, y, back)
            };
            grid.RecalculateBounds();
        }

        private void ClearGeometry()
        {
            vertices.Clear();
            colors.Clear();
            normals.Clear();
            triangles.Clear();
        }

        private void Upload(Mesh mesh)
        {
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetNormals(normals);
            mesh.SetTriangles(triangles, 0);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint)
        {
            Vector3 normal = Vector3.Cross(b - a, d - a).normalized;
            Quad(a, b, c, d, tint, normal, normal);
        }

        private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color tint, Vector3 normalA, Vector3 normalB)
        {
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int i = 0; i < 4; i++) colors.Add(tint);
            normals.Add(normalA);
            normals.Add(normalB);
            normals.Add(normalB);
            normals.Add(normalA);
            triangles.Add(start);
            triangles.Add(start + 1);
            triangles.Add(start + 2);
            triangles.Add(start);
            triangles.Add(start + 2);
            triangles.Add(start + 3);
        }

        private void ReleaseTarget()
        {
            if (target == null) return;
            camera.targetTexture = null;
            target.Release();
            Object.Destroy(target);
        }

        internal void Release()
        {
            ReleaseTarget();
            camera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, commands);
            camera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, inkCommands);
            commands.Release();
            inkCommands.Release();
            Object.Destroy(ink);
            Object.Destroy(grid);
            Object.Destroy(material);
            Object.Destroy(camera.gameObject);
        }
    }
}

