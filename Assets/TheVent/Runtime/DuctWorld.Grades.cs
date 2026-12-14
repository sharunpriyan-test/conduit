using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private void BuildGrade(DuctGrade grade)
        {
            Transform run = Group(grade.Code + " inclined duct", Root, grade.Origin, Quaternion.LookRotation(grade.Heading));
            Transform upper = Group("Upper straight duct", run, Vector3.up * grade.Rise, Quaternion.identity);
            AddStraightRun(run, layout.PortInset(grade.Low), grade.Start);
            AddStraightRun(upper, grade.End, grade.Run - layout.PortInset(grade.High));
            AddLevelFixtures(run, layout.PortInset(grade.Low), grade.Start);
            AddLevelFixtures(upper, grade.End, grade.Run - layout.PortInset(grade.High));
            AddGradeWalls(run, layout.CollisionInset(grade.Low), grade.Start + .016f);
            AddGradeWalls(upper, grade.End - .016f, grade.Run - layout.CollisionInset(grade.High));

            BuildGradeElbow(run, grade, upper: false);
            BuildGradeElbow(run, grade, upper: true);

            Transform incline = Group("Inclined straight duct", run, grade.LowerDiagonalMouth,
                Quaternion.LookRotation(DuctGrade.Slant));
            float length = grade.StraightLength;
            int count = Mathf.CeilToInt(length / 2.3f);
            float span = length / count;
            for (int i = 0; i < count; i++)
                AddSurveyMesh("Inclined straight from kit", incline, Vector3.forward * (span * i),
                    new Vector3(Width / .6f, Height / .45f, span / 1.8f), Quaternion.identity, duct, ductMetal, SurveyCut.Roof);
            Transform floor = Group("Inclined floor datum", incline, Vector3.down * (Height * .5f), Quaternion.identity);
            AddGradeWalls(floor, -.016f, length + .016f);

            for (float z = .19f; z < length - .12f; z += .32f)
            {
                SurveyBox("Pressed anti-slip cleat", floor, new Vector3(0, .006f, z),
                    new Vector3(1.08f, .012f, .039f), riserMetal);
                Box("Tread stripe", floor, new Vector3(.43f, .014f, z),
                    new Vector3(.13f, .004f, .034f), warning, Quaternion.identity);
            }
            for (int i = 0; i < count; i++)
                MountDuctFixture(incline, incline.TransformPoint(new Vector3(0, Height * .5f - .002f, span * (i + .5f))),
                    incline.forward, incline.up, i == count / 2 ? FixtureCondition.Flicker : FixtureCondition.Steady);
            DressGradeMouth(run, grade, upper: false);
            DressGradeMouth(upper, grade, upper: true);
        }

        private void AddLevelFixtures(Transform level, float start, float end)
        {
            int count = Mathf.FloorToInt((end - start) / 3.9f);
            for (int i = 0; i < count; i++)
            {
                Vector3 mount = new Vector3(0, CoveredStripMountHeight, Mathf.Lerp(start, end, (i + .5f) / count));
                MountDuctFixture(level, level.TransformPoint(mount), level.forward, level.up,
                    i % 6 == 4 ? FixtureCondition.Adapter : FixtureCondition.Steady);
            }
        }

        private void BuildGradeElbow(Transform run, DuctGrade grade, bool upper)
        {
            Quaternion rotation = Quaternion.LookRotation(upper ? Vector3.back : Vector3.forward, Vector3.right);
            Vector3 mouth = upper ? grade.TopMouth : grade.BottomMouth;
            float crosswise = Height / .4f;
            AddSurveyMesh("45 degree elbow from kit", run, mouth,
                new Vector3(crosswise, Width / (grade.WideElbow ? .6f : .4f), crosswise),
                rotation, grade.WideElbow ? gradeRectangular : gradeSquare, ductMetal,
                upper ? SurveyCut.SlopeUpper : SurveyCut.SlopeLower);
            Group("Inclined elbow shell", run, mouth, rotation).gameObject.AddComponent<MeshCollider>().sharedMesh = gradeCollision;
        }

        private static void AddGradeWalls(Transform parent, float start, float end)
        {
            float length = end - start;
            float mid = start + length * .5f;
            Collider(parent, new Vector3(0, -.065f, mid), new Vector3(Width + .04f, .13f, length));
            Collider(parent, new Vector3(0, Height + .065f, mid), new Vector3(Width + .04f, .13f, length));
            Collider(parent, new Vector3(-Half - .05f, Height * .5f, mid), new Vector3(.1f, Height, length));
            Collider(parent, new Vector3(Half + .05f, Height * .5f, mid), new Vector3(.1f, Height, length));
        }

        private void DressGradeMouth(Transform level, DuctGrade grade, bool upper)
        {
            Vector3 position = Vector3.forward * (upper ? grade.End + .58f : grade.Start - .58f);
            Transform marker = Group("Incline marker", level, position, Quaternion.Euler(0, upper ? 180 : 0, 0));
            Box("Grade plate", marker, new Vector3(0, .935f, 0), new Vector3(1.03f, .134f, .024f), asphalt, Quaternion.identity);
            Text(marker, grade.Code + (upper ? "  SLOPE DOWN" : "  SLOPE UP"),
                new Vector3(0, .935f, -.017f), new Color(.94f, .84f, .59f), .9f, .066f, route: true);
            Box("Grade lamp housing", marker, new Vector3(.624f, .80f, -.24f),
                new Vector3(.082f, .086f, .24f), asphalt, Quaternion.identity);
            Box("Grade lamp lens", marker, new Vector3(.578f, .80f, -.24f),
                new Vector3(.015f, .057f, .18f), pale, Quaternion.identity);
            Lamp(marker, new Vector3(.42f, .66f, -.35f), pale.color, .42f, 2.7f);
        }

        private static Mesh BuildGradeCollision()
        {
            const int divisions = 16;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int section = -1; section <= divisions + 1; section++)
            {
                float angle = Mathf.Clamp01((float)section / divisions) * DuctGrade.Angle;
                var outward = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                Vector3 at = (outward - Vector3.right) * DuctGrade.Radius;
                if (section < 0) at -= Vector3.forward * .019f;
                if (section > divisions) at += new Vector3(-outward.z, 0, outward.x) * .019f;
                Vector3 radial = outward * (Height * .5f);
                Vector3 lateral = Vector3.up * Half;
                vertices.Add(at - radial - lateral);
                vertices.Add(at + radial - lateral);
                vertices.Add(at + radial + lateral);
                vertices.Add(at - radial + lateral);
            }
            for (int ring = 0; ring < vertices.Count - 4; ring += 4)
            {
                for (int side = 0; side < 4; side++)
                {
                    int a = ring + side;
                    int b = ring + (side + 1) % 4;
                    triangles.Add(a);
                    triangles.Add(a + 4);
                    triangles.Add(b);
                    triangles.Add(b);
                    triangles.Add(a + 4);
                    triangles.Add(b + 4);
                }
            }
            var mesh = new Mesh { name = "Continuous inclined elbow collision" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            return mesh;
        }
    }
}
