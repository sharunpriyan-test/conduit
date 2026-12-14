using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifySurveyMap()
        {
            var model = new DuctSurveyMap(transform, layout, world);
            try
            {
                foreach (DuctGrade slope in layout.Grades.Values)
                {
                    var route = model.Route(new DuctEdge(slope.Low, slope.High));
                    Check(route.Grade == slope && route.Points.Length > 12 &&
                        route.Points[0] == slope.FloorAt(0) && route.Points[^1] == slope.FloorAt(slope.Run) &&
                        route.Points[4].y > route.Points[0].y &&
                        route.Points[^4].y < route.Points[^1].y,
                        "Survey collapsed slope " + slope.Code);
                }
                foreach (DuctRiser riser in layout.Risers)
                {
                    var edge = new DuctEdge(riser.Low, riser.High);
                    var route = model.Route(edge);
                    Check(route.Riser == riser && route.Points.Length > 10 &&
                        route.Points[0] == riser.Landing(false) && route.Points[^1] == riser.Landing(true) &&
                        route.Points[^1].y - route.Points[0].y > 3f, "Survey collapsed riser " + riser.Code);
                    var approach = model.Route(layout.Edges[layout.Edges.IndexOf(edge) - 1]);
                    Check(approach.Points[^1] == route.Points[0], "Survey separated a riser from its landing");
                }
                foreach (var (point, bend) in layout.Bends)
                foreach (DuctEdge edge in SurveyEdgesAt(point))
                {
                    var route = model.Route(edge);
                    bool startsHere = edge.A == point;
                    Point other = startsHere ? edge.B : edge.A;
                    int end = startsHere ? 0 : route.Points.Length - 1;
                    float port = Vector3.Dot(layout.HorizontalDirection(point, other), bend.Outward) > .5f ? 1 : 0;
                    Vector3 joinDirection = (bend.Inward + bend.Outward).normalized;
                    Check(route.Points.Length >= 18 && route.Points[end] == bend.At(.5f) &&
                        Vector3.Distance(route.Points[startsHere ? end + 16 : end - 16], bend.At(port)) < .001f &&
                        Mathf.Abs(Vector3.Dot(route.Tangents[end], joinDirection)) > .99999f,
                        "Survey elbow does not follow the fitted game geometry at " + point);
                }

                var entireNetwork = new HashSet<DuctEdge>(layout.Edges);
                Vector3 location = layout[Point.Junction].Position;
                var canvas = new Rect(0, 0, 720, 420);
                model.Draw(entireNetwork, location, 36, 46, 1, 720, 420);
                Vector2 high = model.Project(location + Vector3.up * 6, canvas);
                Vector2 low = model.Project(location, canvas);
                float projectedHeight = -model.Axis(Vector3.up).y * model.HorizontalScale(canvas) * 6;
                Check(projectedHeight > 2 && Mathf.Abs(low.y - high.y - projectedHeight) < .06f,
                    "Survey did not project measured elevation at the same scale as the floor plan");
                foreach (DuctEdge edge in entireNetwork)
                foreach (Vector3 point in model.Route(edge).Points)
                    Check(canvas.Contains(model.Project(point, canvas)), "Survey lost a route under fit-to-map");
                float scale = (model.Project(location + Vector3.right * 20, canvas) - low).magnitude;
                Vector2 wheelAt = new(283, 261);
                Vector3 panForWheel = model.ScreenOffset(wheelAt - canvas.center, canvas) * (1 - 1 / 1.8f);
                Vector2 startAt = model.Project(location, canvas);
                model.Draw(entireNetwork, location, 36, 46, 1.8f, 720, 420, panForWheel);
                Vector2 expected = wheelAt + (startAt - wheelAt) * 1.8f;
                Check(Vector2.Distance(expected, model.Project(location, canvas)) < .06f,
                    "Survey zoom drifted from the pointer");
                model.Draw(entireNetwork, location, 36, 46, 1.8f, 720, 420);
                Check((model.Project(location + Vector3.right * 20, canvas) - model.Project(location, canvas)).magnitude > scale * 1.73f,
                    "Survey zoom did not change the projected scale");
                Vector2 axis = model.Axis(Vector3.forward);
                model.Draw(entireNetwork, location, 130, 34, 1, 720, 420);
                Check(Vector2.Distance(axis, model.Axis(Vector3.forward)) > .5f, "Survey orbit did not change orientation");
                var move = new Vector2(47, -18);
                Vector2 beforePan = model.Project(location, canvas);
                var pan = -model.ScreenOffset(move, canvas);
                model.Draw(entireNetwork, location, 130, 34, 1, 720, 420, pan);
                Check(Vector2.Distance(model.Project(location, canvas), beforePan + move) < .06f, "Survey did not pan with the pointer");
                model.Draw(entireNetwork, location, 0, 90, 2.35f, 720, 420, centerOnPlayer: true);
                Check(Vector2.Distance(model.Project(location, canvas), canvas.center) < .02f &&
                    Vector2.Distance(model.Project(location + Vector3.up * 6, canvas), canvas.center) < .02f &&
                    model.Axis(Vector3.forward).y < -.98f, "Top view or player centering tilted or shifted");

                var onePassage = new HashSet<DuctEdge> { layout.Edges[0] };
                model.Draw(onePassage, layout[Point.Hatch].Position, 36, 46, 1, 720, 420);
                int oneCount = CountRenderedSurveyPixels(model.Texture);
                uint oneTriangles = model.TriangleCount;
                Check(model.VisiblePieces.Count != 0 && !ContainsSurveyPiece(model, "Galvanized tread") &&
                    !ContainsSurveyPiece(model, "Retextured rectangular cross"), "An unsurveyed fitting was revealed");
                VerifySurveyPencil(model, canvas, layout.Edges[0]);
                model.Draw(entireNetwork, location, 36, 46, 1, 720, 420);
                int allCount = CountRenderedSurveyPixels(model.Texture);
                Check(oneCount > 100 && allCount > 100 && model.TriangleCount > oneTriangles * 4, "Survey rendered a blank view or exposed unsurveyed passages");
                VerifySharedSurveyPieces(model);
                Debug.Log($"VENT SURVEY MAP VERIFIED | {layout.Edges.Count} passages | {model.VisiblePieces.Count} shared gameplay meshes | floor plan, interior cutaway, orbit, pan, pointer zoom, player centering, exploration, floor-aligned ink and undo");
            }
            finally { model.Release(); }
        }

        private static bool ContainsSurveyPiece(DuctSurveyMap model, string name)
        {
            foreach (var piece in model.VisiblePieces)
                if (piece.Source.name == name) return true;
            return false;
        }

        private void VerifySharedSurveyPieces(DuctSurveyMap model)
        {
            foreach (string name in new[] { "Rectangular duct from kit", "Curved elbow from kit", "Retextured rectangular tee",
                "Retextured rectangular cross", "45 degree elbow from kit", "Curved riser elbow from kit",
                "Galvanized tread", "Inline fan housing from kit" })
                Check(ContainsSurveyPiece(model, name), "Survey omitted gameplay geometry for " + name);

            var unique = new HashSet<MeshFilter>();
            foreach (var piece in model.VisiblePieces)
                Check(piece.Source.transform.IsChildOf(world.Root) && piece.Source.sharedMesh != null &&
                    piece.Source.transform == piece.Renderer.transform && unique.Add(piece.Source),
                    "A survey piece is duplicated or detached from its gameplay mesh");
        }

        private void VerifySurveyPencil(DuctSurveyMap model, Rect canvas, DuctEdge edge)
        {
            var route = model.Route(edge);
            var adjoining = model.Route(layout.Edges[1]);
            var pencil = new SurveyPencil();
            Vector2 start = model.ProjectInk(route, .25f, canvas);
            Check(model.SnapInk(start, canvas, null, out var hit, out float progress) &&
                hit == route && Mathf.Abs(progress - .25f) < .002f, "Route pencil did not snap to a surveyed duct");
            pencil.Plot(hit, progress, 5);

            Vector2 hidden = model.ProjectInk(adjoining, .24f, canvas);
            Check(!model.SnapInk(hidden, canvas, route, out _, out _),
                "Route pencil could snap to an unsurveyed duct");
            Check(!model.SnapInk(canvas.max + Vector2.one, canvas, null, out _, out _),
                "Route pencil accepted a point outside the map");
            pencil.Plot(route, .9f, 5);
            pencil.Plot(adjoining, .1f, 5);
            Check(pencil.Traces.Count == 2 && pencil.Traces[0].End == route.Points.Length - 1 &&
                pencil.Traces[1].Start == 0 && route.At(pencil.Traces[0].End) == adjoining.At(pencil.Traces[1].Start),
                "Route pencil left a gap while crossing a junction");

            pencil.Plot(null, 0, 5);
            pencil.Plot(adjoining, .5f, 5);
            pencil.Lift();
            Check(pencil.Traces.Count == 3 && pencil.Traces[2].Start == .5f,
                "Route pencil joined across an off-duct drag");
            model.Draw(new HashSet<DuctEdge> { edge, layout.Edges[1] }, layout[Point.Hatch].Position, 83, 31, 1.2f, 720, 420);
            Vector2 rotated = model.ProjectInk(route, pencil.Traces[0].Start, canvas);
            Check((rotated - start).sqrMagnitude > 10 &&
                model.SnapInk(rotated, canvas, route, out hit, out progress) && hit == route &&
                Mathf.Abs(progress - pencil.Traces[0].Start) < .002f, "Route pencil detached while orbiting and zooming");
            pencil.Plot(route, .4f, 5);
            Check(pencil.Visible.Count == 3, "Overlapping pencil strokes doubled the rendered mark");
            pencil.Undo();
            Check(pencil.Traces.Count == 3, "Undo removed an earlier pencil stroke");
            pencil.Undo();
            Check(pencil.Traces.Count == 0, "Undo did not remove all portions of a stroke");
            pencil.Plot(route, .6f, 5);
            pencil.Clear();
            Check(pencil.Traces.Count == 0 && pencil.Preferred == null, "Route pencil kept traces across runs");

            var surveyedRoutes = new HashSet<DuctEdge> { edge };
            Vector3 nearHatch = route.At(.5f);
            model.Draw(surveyedRoutes, nearHatch, SurveyPlanYaw, 90, 1, 720, 420, pencil: pencil);
            Vector2 mid = model.ProjectInk(route, .5f, canvas);
            Color32 floor = SurveyPixel(model.Texture, mid);
            pencil.Plot(route, .2f, 5);
            pencil.Plot(route, .8f, 5);
            model.Draw(surveyedRoutes, nearHatch, SurveyPlanYaw, 90, 1, 720, 420, pencil: pencil);
            Color32 marked = SurveyPixel(model.Texture, mid);
            Check(marked.r > floor.r + 24 && marked.r > marked.b + 50, "Route pencil did not paint the path in the map render");
            pencil.Undo();
            model.Draw(surveyedRoutes, nearHatch, SurveyPlanYaw, 90, 1, 720, 420, pencil: pencil);
            Check(SurveyPixel(model.Texture, mid).Equals(floor), "Undo left a painted mark in the map render");
        }

        private void PrepareSurveyCapture()
        {
            Begin(true, announce: false);
            player.Warp(layout[Point.Junction].Position, 0);
            position = Point.Junction;
            surveyed.UnionWith(layout.Edges);
            visited.UnionWith(layout.Points.Keys);
            OpenSurveyMap();
            Jot("Search Return, Intake, Exhaust or the Service branches.");
            surveyView ??= new DuctSurveyMap(transform, layout, world);
            for (int i = 1; i <= 9; i++)
            {
                var route = surveyView.Route(layout.Edges[i]);
                surveyPencil.Plot(route, 0, 15);
                surveyPencil.Plot(route, route.Points.Length - 1, 15);
            }
            surveyPencil.Lift();
            hideTestUi = false;
        }

        private static Texture2D ReadSurveyImage(RenderTexture target)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture resolve = null;
            if (target.antiAliasing > 1)
            {
                resolve = RenderTexture.GetTemporary(target.width, target.height, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(target, resolve);
            }
            RenderTexture.active = resolve != null ? resolve : target;
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = previous;
            if (resolve != null) RenderTexture.ReleaseTemporary(resolve);
            return image;
        }

        private static int CountRenderedSurveyPixels(RenderTexture target)
        {
            Texture2D image = ReadSurveyImage(target);
            int count = 0;
            foreach (Color32 color in image.GetPixels32())
                if (color.b > 78 && color.g > 58) count++; // Duct mesh above the dark grid
            Destroy(image);
            return count;
        }

        private static Color32 SurveyPixel(RenderTexture target, Vector2 point)
        {
            Texture2D image = ReadSurveyImage(target);
            Color32 pixel = image.GetPixel(Mathf.Clamp(Mathf.FloorToInt(point.x), 0, target.width - 1),
                Mathf.Clamp(target.height - 1 - Mathf.FloorToInt(point.y), 0, target.height - 1));
            Destroy(image);
            return pixel;
        }

        private void CaptureSurveyMap(string directory)
        {
            var model = new DuctSurveyMap(transform, layout, world);
            try
            {
                var network = new HashSet<DuctEdge>(layout.Edges);
                model.Draw(network, layout[Point.Junction].Position, SurveyPlanYaw, 90, 1, 1040, 503);
                Texture2D image = ReadSurveyImage(model.Texture);
                File.WriteAllBytes(Path.Combine(directory, "53-floor-plan.png"), image.EncodeToPNG());
                Destroy(image);
                var starter = new HashSet<DuctEdge> { layout.Edges[0] };
                var passage = model.Route(layout.Edges[0]);
                var pencil = new SurveyPencil();
                pencil.Plot(passage, .07f, 5);
                pencil.Plot(passage, .51f, 5);
                model.Draw(starter, passage.At(.5f), 32, 52, 1.55f, 1040, 503, centerOnPlayer: true, pencil: pencil);
                image = ReadSurveyImage(model.Texture);
                File.WriteAllBytes(Path.Combine(directory, "54-hatch-cutaway.png"), image.EncodeToPNG());
                Destroy(image);

                Vector3 elbow = layout.Bends[Point.South].At(.5f);
                model.Draw(SurveyEdgesAt(Point.South), elbow, 33, 47, 5.5f, 1040, 503, centerOnPlayer: true);
                image = ReadSurveyImage(model.Texture);
                File.WriteAllBytes(Path.Combine(directory, "57-duct-elbow-cutaway.png"), image.EncodeToPNG());
                Destroy(image);

                var riser = layout.Risers[1];
                var shaftEdges = SurveyEdgesAt(riser.Low);
                shaftEdges.UnionWith(SurveyEdgesAt(riser.High));
                model.Draw(shaftEdges, riser.ShaftMouth + Vector3.up * (riser.ShaftLength * .5f),
                    147, 28, 3.5f, 1040, 503, centerOnPlayer: true);
                image = ReadSurveyImage(model.Texture);
                File.WriteAllBytes(Path.Combine(directory, "58-intake-ladder-cutaway.png"), image.EncodeToPNG());
                Destroy(image);
            }
            finally { model.Release(); }
        }

        private HashSet<DuctEdge> SurveyEdgesAt(Point point)
        {
            var found = new HashSet<DuctEdge>();
            foreach (DuctEdge edge in layout.Edges)
                if (edge.A == point || edge.B == point) found.Add(edge);
            return found;
        }
    }
}

