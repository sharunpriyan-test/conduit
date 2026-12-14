using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        internal const float Width = 1.38f;
        internal const float Height = 1.04f;
        internal const float Half = Width * .5f;
        internal const float JunctionInset = .4f * Width / .6f;
        private static readonly Vector3[] Sides = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        internal readonly Transform Root;
        internal readonly Dictionary<Point, Transform> Niches = new Dictionary<Point, Transform>();
        private readonly DuctLayout layout;
        private readonly Random random = new Random(11845);
        private readonly Mesh duct, ductBend, ductTee, ductCross, ductEnd, grille, damper, fan, fanRotor;
        private readonly Mesh cube, sphere, capsule, bendCollision;
        private readonly Mesh gradeSquare, gradeRectangular, gradeCollision;
        private readonly Mesh[] spatters = new Mesh[6];
        private readonly Material ductMetal, asphalt, painted, ember, green, pale, blue, warning, blood, smear, flesh, bone, fabric;
        private readonly Material riserMetal, grateMetal, cadaverSkin;
        private readonly Font signs, routeFont;
        private readonly Material routeInk;
        private readonly Material lettering;
        private Transform rotary;
        private Transform gate;
        private Renderer gateStatus;
        private Light fanLight;
        private float fanSpeed;

        internal DuctWorld(DuctLayout layout)
        {
            this.layout = layout;
            Root = new GameObject("Ventilation system").transform;
            signs = Resources.Load<Font>("Vent/BarlowCondensed-SemiBold");
            if (signs == null) signs = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            lettering = new Material(Resources.Load<Shader>("Vent/DuctLettering")) { name = "Duct sign lettering" };
            routeFont = Resources.Load<Font>("Vent/IBMPlexMono-Regular") ?? signs;
            routeInk = new Material(Resources.Load<Shader>("Vent/RouteInk")) { name = "Route lettering" };
            Font.textureRebuilt += RefreshAtlas;
            routeFont.RequestCharactersInTexture("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 <>^", 64);
            RefreshAtlas(routeFont);
            signs.RequestCharactersInTexture("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 <>^", 64);
            RefreshAtlas(signs);
            cube = Primitive(PrimitiveType.Cube);
            sphere = Primitive(PrimitiveType.Sphere);
            capsule = Primitive(PrimitiveType.Capsule);
            duct = ReadMesh("Duct");
            ductBend = ReadMesh("DuctBend");
            gradeSquare = ReadMesh("DuctSlopeElbowSquare");
            gradeRectangular = ReadMesh("DuctSlopeElbowRectangular");
            gradeCollision = BuildGradeCollision();
            ductTee = ReadMesh("DuctTee");
            ductCross = ReadMesh("DuctCross");
            ductEnd = ReadMesh("DuctEnd");
            bendCollision = BuildBendCollision();
            grille = ReadMesh("Grille");
            damper = ReadMesh("DuctGate");
            fan = ReadMesh("Fan");
            fanRotor = ReadMesh("FanRotor");
            ductMetal = Metal("DuctWalls", new Color(.70f, .74f, .75f), .23f);
            riserMetal = Metal("DuctWalls", new Color(.39f, .43f, .44f), .13f);
            grateMetal = Metal("DuctWalls", new Color(.16f, .19f, .18f), .16f);
            cadaverSkin = Material("Cold skin", new Color(.32f, .28f, .225f), .105f);
            asphalt = Material("Acoustic rubber", new Color(.032f, .042f, .04f), .05f);
            painted = Material("Utility enamel", new Color(.22f, .24f, .19f), .23f);
            ember = Material("Fault indicator", new Color(1f, .21f, .075f), .2f, .8f);
            green = Material("Service indicator", new Color(.57f, .91f, .63f), .1f, .52f);
            pale = Material("Aged fluorescent tube", new Color(.71f, .88f, .78f), .25f, .65f);
            blue = Material("Intake indicator", new Color(.29f, .66f, .83f), .15f, .54f);
            warning = Material("Safety yellow", new Color(.63f, .43f, .13f), .24f);
            blood = Material("Congealed blood", new Color(.198f, .018f, .021f), .28f);
            smear = Material("Wet blood", new Color(.36f, .029f, .03f), .53f);
            flesh = Material("Torn tissue", new Color(.29f, .072f, .058f), .34f);
            bone = Material("Exposed bone", new Color(.66f, .55f, .42f), .23f);
            fabric = Material("Maintenance coveralls", new Color(.17f, .18f, .12f), .04f);
            LoadPropDetails();

            LoadPipeKit();
            LoadCoveredStrips();
            BuildSurveyedDucts();
            foreach (DuctRiser riser in layout.Risers) DressRiser(riser);
            BuildFan();
            MarkTrialLine("Purge danger line", layout[Point.Balance].Position - Vector3.forward * 5f, warning);
            MarkTrialLine("Purge shelter line", layout[Point.Balance].Position - Vector3.forward * .9f, green);
            MarkTrialLine("Cold shelter line", layout[Point.Freezer].Position + Vector3.forward * .95f, green);
            BuildFlowIndicator();
            BuildLooseGrille();
            BuildReliefFloorGrille();
            for (int i = 0; i < spatters.Length; i++) spatters[i] = CutSpatter();
            AddGore(Point.Sump, 11, true);
            AddGore(Point.Recorder, 7, true);
            AddGore(Point.Interlock, 6, false);
            AddGore(Point.Wash, 9, true);
            AddGore(Point.Fan, 7, false);
            for (int i = 0; i < 9; i++)
            {
                Transform lining = FormedCase("Quilted acoustic lining", Root,
                    layout[Point.Pocket].Position + new Vector3(i % 2 == 0 ? -.643f : .643f, .45f, 2 + i * .55f),
                    new Vector3(.08f, .86f, .49f), strapCloth);
                lining.localRotation = Quaternion.Euler(0, 0, i % 2 == 0 ? 1.5f : -1.5f);
                var seams = new (Mesh mesh, Vector3 at, Vector3 size, Quaternion rotation)[4];
                for (int seam = 0; seam < seams.Length; seam++)
                    seams[seam] = (formedCase, new Vector3(i % 2 == 0 ? .508f : -.508f, (seam - 1.5f) * .21f, 0),
                        new Vector3(.049f, .023f, .91f), Quaternion.identity);
                BatchDetail("Stitched acoustic liner seams", lining, rubberEdge, seams);
            }
            BuildFixtureSparks();
            BuildRouteShutters();
        }

        internal Material Material(string name, Color color, float smoothness, float brightness = 0)
        {
            var material = new Material(Shader.Find("Standard")) { name = name, color = color };
            material.SetFloat("_Glossiness", smoothness);
            if (brightness > 0)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * brightness);
            }
            return material;
        }

        private void RefreshAtlas(Font font)
        {
            if (font == signs) lettering.mainTexture = signs.material.mainTexture;
            if (font == routeFont) routeInk.mainTexture = routeFont.material.mainTexture;
        }

        internal void Release()
        {
            Font.textureRebuilt -= RefreshAtlas;
            Object.Destroy(lettering);
            Object.Destroy(routeInk);
            Object.Destroy(riserMetal);
            Object.Destroy(grateMetal);
            Object.Destroy(cadaverSkin);
            Object.Destroy(gradeSquare);
            Object.Destroy(gradeRectangular);
            Object.Destroy(gradeCollision);
            Object.Destroy(coveredStrip);
            Object.Destroy(coveredStripCool);
            Object.Destroy(coveredStripEmergency);
            Object.Destroy(fixtureSparkMaterial);
            ReleasePipeKit();
            ReleasePropDetails();
            playerSkin?.Release();
            victimSkin?.Release();
        }

        private Material Metal(string texture, Color tint, float smoothness)
        {
            var material = new Material(Resources.Load<Shader>("Vent/DuctSurface")) { name = texture, color = tint };
            material.mainTexture = Resources.Load<Texture2D>("Vent/" + texture);
            material.SetFloat("_Glossiness", smoothness);
            material.SetFloat("_Metallic", .23f);
            return material;
        }

        private static Mesh Primitive(PrimitiveType type)
        {
            GameObject temporary = GameObject.CreatePrimitive(type);
            Mesh mesh = temporary.GetComponent<MeshFilter>().sharedMesh;
            temporary.SetActive(false);
            Object.Destroy(temporary);
            return mesh;
        }

        private static Mesh ReadMesh(string name, bool tangents = false)
        {
            TextAsset data = Resources.Load<TextAsset>("Vent/" + name);
            using var input = new BinaryReader(new MemoryStream(data.bytes));
            if (input.ReadInt32() != 1)
                throw new InvalidDataException(name + " needs a fitted mesh from the ducting kit");
            int count = input.ReadInt32();
            var indices = new int[input.ReadInt32()];
            var positions = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            for (int vertex = 0; vertex < count; vertex++)
            {
                positions[vertex] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                normals[vertex] = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                uv[vertex] = new Vector2(input.ReadSingle(), input.ReadSingle());
            }
            for (int index = 0; index < indices.Length; index++) indices[index] = input.ReadInt32();
            var mesh = new Mesh { name = name, vertices = positions, normals = normals, uv = uv, triangles = indices };
            if (tangents) mesh.RecalculateTangents();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private Transform AddMesh(string name, Transform parent, Vector3 at, Vector3 size, Quaternion rotation, Mesh mesh, Material material)
        {
            var piece = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            Transform tr = piece.transform;
            tr.SetParent(parent, false);
            tr.localPosition = at;
            tr.localRotation = rotation;
            tr.localScale = size;
            piece.GetComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = piece.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return tr;
        }

        internal Transform Box(string name, Transform parent, Vector3 p, Vector3 size, Material material, Quaternion rotation) =>
            AddMesh(name, parent, p, size, rotation, cube, material);

        internal Transform Oval(string name, Transform parent, Vector3 p, Vector3 size, Material material) =>
            AddMesh(name, parent, p, size, Quaternion.identity, sphere, material);

        internal Transform Limb(string name, Transform parent, Vector3 p, Vector3 size, Material material) =>
            AddMesh(name, parent, p, size, Quaternion.identity, capsule, material);

        private static Transform Group(string name, Transform parent, Vector3 at, Quaternion rotation)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.SetLocalPositionAndRotation(at, rotation);
            return group;
        }

        private static void Collider(Transform parent, Vector3 center, Vector3 size)
        {
            var bounds = parent.gameObject.AddComponent<BoxCollider>();
            bounds.center = center;
            bounds.size = size;
        }

        private void AddStraightDuct(Transform parent, Vector3 mouth, Vector3 direction, float length)
        {
            AddSurveyMesh("Rectangular duct from kit", parent, mouth + Vector3.up * (Height * .5f),
                new Vector3(Width / .6f, Height / .45f, length / 1.8f),
                Quaternion.LookRotation(direction), duct, ductMetal, SurveyCut.Roof);
        }

        private void AddStraightRun(Transform parent, float start, float end)
        {
            float length = end - start;
            int units = StraightUnitCount(length);
            float span = length / units;
            for (int i = 0; i < units; i++)
                AddStraightDuct(parent, Vector3.forward * (start + i * span), Vector3.forward, span);
        }

        internal static int StraightUnitCount(float length) => Mathf.Max(1, Mathf.RoundToInt(length / 4.1f));

        private void BuildEdge(DuctEdge edge)
        {
            if (layout.Grades.TryGetValue(edge, out DuctGrade grade))
            {
                BuildGrade(grade);
                return;
            }
            Vector3 a = layout[edge.A].Position;
            Vector3 b = layout[edge.B].Position;
            if (a.y != b.y)
            {
                BuildRiserShaft(layout.Risers.Find(riser => riser.Low == edge.A && riser.High == edge.B));
                return;
            }
            Vector3 direction = (b - a).normalized;
            float inset = layout.PortInset(edge.A);
            float endInset = layout.PortInset(edge.B);
            float length = Vector3.Distance(a, b) - inset - endInset;
            var section = Group(edge.A + " to " + edge.B, Root, a + direction * inset, Quaternion.LookRotation(direction));
            AddStraightRun(section, 0, length);
            if (edge.A == Point.North && edge.B == Point.Audit)
                detourLightZone = Group("Archive light zone", section, Vector3.forward * (length * .5f), Quaternion.identity);
            if (edge.A == Point.North && edge.B == Point.ExhaustSplit) BuildExhaustApproach(section, length);
            AddTightSection(section, edge, length);
            AddDuctConduit(section, length);
            AddPassageFixtures(section, edge, length);
            float before = inset - layout.CollisionInset(edge.A);
            float collisionLength = length + before + endInset - layout.CollisionInset(edge.B);
            float collisionCenter = collisionLength * .5f - before;
            Collider(section, new Vector3(0, -.07f, collisionCenter), new Vector3(Width + .05f, .14f, collisionLength + .05f));
            Collider(section, new Vector3(0, Height + .07f, collisionCenter), new Vector3(Width + .09f, .14f, collisionLength + .05f));
            Collider(section, new Vector3(-Half - .05f, Height * .5f, collisionCenter), new Vector3(.1f, Height, collisionLength + .02f));
            Collider(section, new Vector3(Half + .05f, Height * .5f, collisionCenter), new Vector3(.1f, Height, collisionLength + .02f));
            // Advance the seeded dressing sequence by the old run light count.
            int samples = Mathf.Max(1, Mathf.RoundToInt(length / 15f));
            for (int i = 0; i < samples; i++) random.Next(4);
        }

        private void BuildPoint(DuctPoint point)
        {
            Transform pivot = Group(point.Mark, Root, point.Position, Quaternion.identity);
            if (layout.RiserBends.TryGetValue(point.Id, out DuctBend riserBend))
            {
                BuildRiserBend(pivot, riserBend);
                return;
            }
            var exits = new List<Vector3>();
            foreach (Point id in point.Exits) exits.Add(layout.HorizontalDirection(point.Id, id));
            if (layout.Bends.TryGetValue(point.Id, out DuctBend bend))
                BuildBend(pivot, bend);
            else
                BuildJunction(pivot, point, exits);
            for (int entry = 0; entry < exits.Count; entry++)
            {
                Vector3 outward = exits[entry];
                Transform marquee = Group("Direction plate", pivot, outward * 1.63f, Quaternion.LookRotation(-outward));
                FormedCase("Folded direction plate", marquee, new Vector3(0, .918f, .014f),
                    new Vector3(1.27f, .185f, .035f), caseFinish);
                FormedCase("Recessed direction plate face", marquee, new Vector3(0, .918f, -.002f),
                    new Vector3(1.196f, .158f, .006f), rubberEdge);
                BatchDetail("Direction plate rivets", marquee, lipMetal,
                    (turnedFastener, new Vector3(-.62f, .919f, -.012f), new Vector3(.018f, .018f, .008f), Quaternion.identity),
                    (turnedFastener, new Vector3(.62f, .919f, -.012f), new Vector3(.018f, .018f, .008f), Quaternion.identity));
                Text(marquee, point.Mark, new Vector3(0, .951f, -.009f), new Color(.94f, .90f, .75f), 1.17f, .077f, route: true);
                string directions = "";
                for (int exit = 0; exit < exits.Count; exit++)
                {
                    if (exit == entry) continue;
                    float turn = Vector3.Dot(Vector3.Cross(Vector3.up, -outward), exits[exit]);
                    string arrow = turn > .5f ? ">" : turn < -.5f ? "<" : "^";
                    string destination = layout[point.Exits[exit]].Mark.Split(' ')[0];
                    directions += (directions.Length == 0 ? "" : "     ") + arrow + " " + destination;
                }
                if (directions.Length != 0)
                    Text(marquee, directions, new Vector3(0, .882f, -.009f), new Color(.64f, .81f, .72f), 1.13f, .064f, route: true);
            }
        }

        private void BuildBend(Transform pivot, DuctBend bend)
        {
            Vector3 at = bend.Mouth - bend.Corner + Vector3.up * (Height * .5f);
            Vector3 scale = new Vector3(Width / .6f, Height / .45f, Width / .6f);
            Quaternion rotation = Quaternion.LookRotation(bend.Inward);
            AddSurveyMesh("Curved elbow from kit", pivot, at, scale, rotation, ductBend, ductMetal, SurveyCut.Roof);
            Transform hull = Group("Curved walkable shell", pivot, bend.Mouth - bend.Corner, rotation);
            hull.gameObject.AddComponent<MeshCollider>().sharedMesh = bendCollision;
        }

        private static Mesh BuildBendCollision()
        {
            const int subdivisions = 20;
            const float overlap = .025f;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            var bend = new DuctBend(Vector3.forward * DuctBend.Radius, Vector3.forward, Vector3.left);
            for (int section = -1; section <= subdivisions + 1; section++)
            {
                float fraction = Mathf.Clamp01((float)section / subdivisions);
                Vector3 at = bend.At(fraction);
                if (section < 0) at -= bend.Inward * overlap;
                if (section > subdivisions) at += bend.Outward * overlap;
                Vector3 normal = bend.Radial(fraction) * Half;
                vertices.Add(at - normal);
                vertices.Add(at + normal);
                vertices.Add(at + normal + Vector3.up * Height);
                vertices.Add(at - normal + Vector3.up * Height);
            }
            for (int section = 0; section < vertices.Count - 4; section += 4)
            {
                for (int side = 0; side < 4; side++)
                {
                    int a = section + side;
                    int b = section + (side + 1) % 4;
                    triangles.Add(a);
                    triangles.Add(a + 4);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(a + 4);
                    triangles.Add(b + 4);
                }
            }
            var mesh = new Mesh { name = "Seamless curved duct collision" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }

        private void BuildJunction(Transform pivot, DuctPoint point, List<Vector3> exits)
        {
            bool branch = exits.Count >= 3;
            if (branch)
            {
                Vector3 stem = exits.Count == 3 ? -Array.Find(Sides, side => !exits.Contains(side)) : Vector3.forward;
                Vector3 scale = new Vector3(Width / .6f, Height / .45f, Width / .6f);
                AddSurveyMesh(exits.Count == 3 ? "Retextured rectangular tee" : "Retextured rectangular cross", pivot,
                    Vector3.up * (Height * .5f), scale, Quaternion.LookRotation(stem), exits.Count == 3 ? ductTee : ductCross,
                    ductMetal, SurveyCut.Roof);
            }
            else
            {
                Vector3 axis = exits[0];
                AddStraightDuct(pivot, -axis * Half, axis, Width);
                if (point.Id == Point.Hatch) BuildBreach(pivot);
                else if (exits.Count == 1) BuildClosure(pivot, -axis, point.Id != Point.Fan);
            }
            Collider(pivot, new Vector3(0, -.07f, 0), new Vector3(Width + .01f, .14f, Width + .01f));
            Collider(pivot, new Vector3(0, Height + .07f, 0), new Vector3(Width + .01f, .14f, Width + .01f));
            foreach (Vector3 face in Sides)
            {
                if (exits.Contains(face)) continue;
                var dimensions = new Vector3(Width + .08f, Height, .12f);
                Quaternion rotation = Quaternion.LookRotation(face);
                Vector3 at = face * (Half + .057f) + Vector3.up * (Height * .5f);
                bool ledge = point.Id == Point.Hatch && face == Vector3.back;
                if (ledge)
                {
                    dimensions.y = .16f;
                    at.y = .078f;
                }
                Collider(Group(ledge ? "Broken sill" : "Sealed duct wall collision", pivot, at, rotation), Vector3.zero, dimensions);
            }
        }

        private void BuildClosure(Transform pivot, Vector3 face, bool screened)
        {
            Vector3 scale = new Vector3(Width / .6f, Height / .45f, Width / .6f);
            Vector3 center = Vector3.up * (Height * .5f);
            Quaternion rotation = Quaternion.LookRotation(face);
            AddSurveyMesh("Duct end plate from kit", pivot, center + face * (Half - .002f), scale, rotation, ductEnd,
                ductMetal, SurveyCut.Roof);
            if (screened)
                AddSurveyMesh("Rectangular screen from kit", pivot, center + face * (Half - .035f), scale, rotation, grille,
                    ductMetal, SurveyCut.Roof);
        }

        private void MarkTrialLine(string name, Vector3 at, Material color)
        {
            Box(name, Root, at + Vector3.up * .012f, new Vector3(Width - .09f, .012f, .1f),
                color, Quaternion.identity);
        }

        internal void AddStation(Point id, string title, bool hide = false)
        {
            DuctPoint node = layout[id];
            Vector3 toward = layout.HorizontalDirection(id, node.Exits[0]);
            Vector3 forward = -toward;
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 center = node.Position;
            bool curved = layout.Bends.TryGetValue(id, out DuctBend bend);
            if (curved)
            {
                center = bend.At(.5f);
                right = bend.Radial(.5f);
            }
            Vector3 at = center + right * .625f + Vector3.up * .48f;
            Transform panel = Group(title, Root, at, Quaternion.LookRotation(-right));
            stationPanels.Add(id, panel);
            BuildStationCase(panel);
            Transform label = Group("Label", panel, new Vector3(0, .089f, .054f), Quaternion.Euler(0, 180, 0));
            Text(label, title, Vector3.zero, new Color(.87f, .9f, .75f), .385f, .048f, route: true);
            FormedCase("Inset status lens", panel, new Vector3(-.153f, -.046f, .075f), new Vector3(.053f, .024f, .022f), hide ? blue : green);
            if (hide)
                Lamp(panel, new Vector3(0, 0, .24f), blue.color, .45f, 2.2f);
            else
                MountServiceStrip(panel, curved ? center : center + toward * ServiceStripInset,
                    curved ? Vector3.Cross(right, Vector3.up) : toward, node.Mark.StartsWith("S", StringComparison.Ordinal), id);
        }

        internal void AddNiche(Point id)
        {
            DuctPoint point = layout[id];
            Vector3 toward = layout.HorizontalDirection(id, point.Exits[0]);
            Vector3 right = Vector3.Cross(Vector3.up, toward);
            Vector3 center = point.Position;
            if (layout.Bends.TryGetValue(id, out DuctBend bend))
            {
                // Leave a clear sightline to the station at the midpoint of a shared bend.
                float fraction = stationPanels.ContainsKey(id) ? .16f : .5f;
                center = bend.At(fraction);
                right = bend.Radial(fraction);
                toward = Vector3.Cross(right, Vector3.up);
            }
            Transform niche = Group("Recessed baffle", Root, center, Quaternion.identity);
            Niches.Add(id, niche);
            Transform screen = FormedCase("Folded baffle screen", niche, right * .47f + Vector3.up * .59f,
                new Vector3(.59f, .83f, .05f), caseFinish);
            screen.localRotation = Quaternion.LookRotation(toward);
            DressBaffle(screen);
            Lamp(niche, Vector3.up * .20f, blue.color, .47f, 1.2f);
        }

        private void Text(Transform parent, string content, Vector3 at, Color color, float width, float height, bool route = false)
        {
            Transform holder = Group(content, parent, at, Quaternion.identity);
            var text = holder.gameObject.AddComponent<TextMesh>();
            if (route) holder.gameObject.layer = GameplayDisplay.LetterLayer;
            text.font = route ? routeFont : signs;
            text.GetComponent<MeshRenderer>().sharedMaterial = route ? routeInk : lettering;
            text.text = content;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = .07f;
            text.color = color;
            Bounds bounds = text.GetComponent<MeshRenderer>().localBounds;
            float scale = Mathf.Min(width / Mathf.Max(.001f, bounds.size.x), height / Mathf.Max(.001f, bounds.size.y));
            holder.localScale = Vector3.one * scale;
        }

        private static Light Lamp(Transform parent, Vector3 at, Color color, float intensity, float range)
        {
            var source = Group("Practical light", parent, at, Quaternion.identity).gameObject.AddComponent<Light>();
            source.type = LightType.Point;
            source.color = color;
            source.intensity = intensity;
            source.range = range;
            source.shadows = LightShadows.None;
            return source;
        }

        private void BuildFan()
        {
            Vector3 shaft = layout[Point.Fan].Position + Vector3.up * .52f;
            Transform housing = Group("Automatic extraction", Root, shaft - Vector3.forward * .065f, Quaternion.identity);
            Vector3 scale = Vector3.one * 2.67f;
            collectingSurveyPieces = surveyFittings[Point.Fan];
            AddSurveyMesh("Inline fan housing from kit", housing, Vector3.zero, scale, Quaternion.identity, fan, ductMetal, SurveyCut.None);
            rotary = Group("Motor-driven impeller", housing, Vector3.zero, Quaternion.identity);
            // Darken only the moving surfaces so they separate from the housing under red light.
            var bladeFinish = Metal("DuctWalls", new Color(.26f, .29f, .30f), .16f);
            AddMesh("Six-blade impeller from kit", rotary, Vector3.zero, scale, Quaternion.identity, fanRotor, bladeFinish);
            collectingSurveyPieces = null;
            fanLight = Lamp(housing, Vector3.back * .68f, ember.color, 1.7f, 6);
            Vector3 barrier = layout[Point.Interlock].Position + new Vector3(0, .52f, 2.15f);
            gate = Group("Extraction interlock", Root, barrier, Quaternion.identity);
            Collider(gate, Vector3.zero, new Vector3(Width, Height, .18f));
            AddMesh("Extraction damper from kit", gate, Vector3.zero,
                new Vector3(Width / .62f, Height / .46f, Width / .6f), Quaternion.identity, damper, ductMetal);
            FormedCase("Cast interlock indicator surround", Root, barrier + new Vector3(.54f, .38f, -.112f),
                new Vector3(.093f, .078f, .05f), rubberEdge);
            Transform status = FormedCase("Gate warning lamp", Root, barrier + new Vector3(.54f, .38f, -.143f),
                new Vector3(.063f, .041f, .023f), ember);
            gateStatus = status.GetComponent<Renderer>();
        }

        internal void SetGate(bool open)
        {
            gate.gameObject.SetActive(!open);
            gateStatus.sharedMaterial = open ? green : ember;
        }

        internal (bool open, float speed, Quaternion angle, float light) ExtractionState =>
            (!gate.gameObject.activeSelf, fanSpeed, rotary.localRotation, fanLight.intensity);

        internal void RestoreExtraction((bool open, float speed, Quaternion angle, float light) state)
        {
            SetGate(state.open);
            fanSpeed = state.speed;
            rotary.localRotation = state.angle;
            fanLight.intensity = state.light;
        }

        internal void UpdateFan(bool active, float dt)
        {
            fanSpeed = Mathf.MoveTowards(fanSpeed, active ? 7950 : 0, dt * 2590);
            rotary.Rotate(0, 0, fanSpeed * dt);
            fanLight.intensity = active ? 1.75f + .35f * Mathf.Sin(Time.time * 26) : .24f;
        }

        private float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        private Mesh CutSpatter()
        {
            const int rim = 28;
            var vertices = new Vector3[rim + 1];
            var uv = new Vector2[rim + 1];
            var triangles = new int[rim * 3];
            uv[0] = Vector2.one * .5f;
            for (int i = 0; i < rim; i++)
            {
                float angle = i * (2 * Mathf.PI / rim);
                float radius = Range(.29f, .54f) + .085f * Mathf.Sin(angle * 5);
                vertices[i + 1] = new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                uv[i + 1] = uv[0] + new Vector2(vertices[i + 1].x, vertices[i + 1].z) * .73f;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = (i + 1) % rim + 1;
                triangles[i * 3 + 2] = i + 1;
            }
            var mesh = new Mesh { name = "Irregular spatter outline", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            return OwnMesh(mesh);
        }

        private void AddGore(Point point, int rows, bool remains)
        {
            DuctPoint node = layout[point];
            Vector3 forward = (node.Position - layout[node.Exits[0]].Position).normalized;
            Vector3 mouth = node.Position - forward * (layout.Bends.ContainsKey(point) ? DuctBend.Radius : 0);
            Transform spill = Group("Blood trail and remains", Root, mouth, Quaternion.LookRotation(forward));
            var dried = new List<(Mesh mesh, Vector3 at, Vector3 size, Quaternion rotation)>();
            var wet = new List<(Mesh mesh, Vector3 at, Vector3 size, Quaternion rotation)>();
            for (int i = 0; i < rows * 5; i++)
            {
                float z = Range(-rows * .51f, .51f);
                float x = Range(-.56f, .56f);
                var stains = i % 4 == 0 ? wet : dried;
                stains.Add((spatters[i % spatters.Length], new Vector3(x, .005f + (i % 4) * .0004f, z),
                    new Vector3(Range(.043f, .44f), 1, Range(.11f, .84f)), Quaternion.Euler(0, Range(-39, 39), 0)));
                if (i % 3 == 0 && z < -.9f)
                {
                    float side = i % 2 == 0 ? -1 : 1;
                    stains.Add((spatters[i % spatters.Length], new Vector3(side * .683f, Range(.09f, .74f), z),
                        new Vector3(Range(.022f, .22f), 1, Range(.038f, .32f)),
                        Quaternion.Euler(Range(-32, 32), 0, side * 90f)));
                }
            }
            BatchDetail("Dried floor and wall stains", spill, blood, dried.ToArray());
            BatchDetail("Wet floor and wall stains", spill, smear, wet.ToArray());
            if (!remains) return;
            var body = CharacterTorso("Torn coveralls", spill, new Vector3(-.34f, .095f, -1.9f), new Vector3(.44f, .21f, .74f), fabric);
            body.localRotation = Quaternion.Euler(0, -17, 0);
            DressCoveralls(body, false);
            for (int i = 0; i < 16; i++)
            {
                var tissue = Oval("Tissue fragment", spill, new Vector3(Range(-.56f, .04f), Range(.025f, .10f), Range(-2.62f, -1.26f)),
                    new Vector3(Range(.09f, .22f), Range(.047f, .12f), Range(.09f, .32f)), i % 4 == 0 ? smear : flesh);
                tissue.localRotation = Quaternion.Euler(Range(-10, 10), Range(-180, 180), 0);
            }
            for (int rib = 0; rib < 6; rib++)
            {
                Transform fracture = Limb("Exposed rib", spill, new Vector3(-.34f + .033f * rib, .12f, -2.45f + rib * .114f),
                    new Vector3(.028f, .14f, .035f), bone);
                fracture.localRotation = Quaternion.Euler(22, 8, -65);
            }
            for (int finger = 0; finger < 5; finger++)
            {
                Transform fragment = Limb("Severed hand", spill, new Vector3(.32f + .031f * finger, .037f, -.89f + .023f * finger),
                    new Vector3(.025f, .089f - Mathf.Abs(2 - finger) * .012f, .028f), flesh);
                fragment.localRotation = Quaternion.Euler(74, -15 + 6 * finger, 0);
            }
            Oval("Severed palm", spill, new Vector3(.378f, .037f, -.98f), new Vector3(.145f, .06f, .15f), flesh);
        }
    }
}
