using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private void BuildRiserBend(Transform pivot, DuctBend bend)
        {
            Vector3 centerline = bend.Mouth - bend.Corner + Vector3.up * (Height * .5f);
            Vector3 up = Vector3.Cross(bend.Inward, -bend.Outward);
            Quaternion rotation = Quaternion.LookRotation(bend.Inward, up);
            AddSurveyMesh("Curved riser elbow from kit", pivot, centerline,
                new Vector3(Height / .6f, Width / .45f, Height / .6f), rotation, ductBend, ductMetal,
                bend.Inward.y > .5f ? SurveyCut.RiserUpper : SurveyCut.RiserLower);

            Transform hull = Group("Curved riser collision", pivot, centerline - up * Half, rotation);
            hull.localScale = new Vector3(Height / Width, Width / Height, Height / Width);
            hull.gameObject.AddComponent<MeshCollider>().sharedMesh = bendCollision;
        }

        private void BuildRiserShaft(DuctRiser riser)
        {
            Vector3 mouth = riser.ShaftMouth;
            float length = riser.ShaftLength;
            Transform shaft = Group(riser.Code + " vertical run", Root, mouth,
                Quaternion.LookRotation(Vector3.up, riser.Heading));
            int sections = Mathf.CeilToInt(length / 1.5f);
            float span = length / sections;
            for (int i = 0; i < sections; i++)
                AddSurveyMesh("Rectangular duct from kit", shaft, Vector3.forward * (span * i),
                    new Vector3(Width / .6f, Height / .45f, span / 1.8f), Quaternion.identity, duct, ductMetal, SurveyCut.Shaft);

            Vector3 center = Vector3.forward * (length * .5f);
            Vector3 face = new Vector3(Width + .08f, .12f, length + .04f);
            Vector3 side = new Vector3(.12f, Height + .08f, length + .04f);
            Collider(shaft, center + Vector3.up * (Height * .5f + .06f), face);
            Collider(shaft, center - Vector3.up * (Height * .5f + .06f), face);
            Collider(shaft, center + Vector3.right * (Half + .06f), side);
            Collider(shaft, center - Vector3.right * (Half + .06f), side);

            foreach (float y in new[] { -.345f, .345f })
                SurveyBox("Riser reinforcement rail", shaft, new Vector3(.665f, y, length * .5f),
                    new Vector3(.047f, .067f, length), riserMetal);
            for (float z = DuctRiser.RungFirst; z < length - DuctRiser.RungEndInset; z += DuctRiser.RungSpacing)
            {
                SurveyBox("Galvanized tread", shaft, new Vector3(DuctRiser.RungFace, 0, z),
                    new Vector3(.055f, .73f, .046f), riserMetal);
                foreach (float y in new[] { -.345f, .345f })
                {
                    Box("Welded rung bracket", shaft, new Vector3(.607f, y, z),
                        new Vector3(.16f, .055f, .055f), riserMetal, Quaternion.identity);
                    Box("Tread edge", shaft, new Vector3(DuctRiser.RungFace - .03f, y, z),
                        new Vector3(.015f, .05f, .05f), warning, Quaternion.identity);
                }
            }
            int fixtures = Mathf.Max(1, Mathf.CeilToInt(length / 3.6f));
            for (int i = 0; i < fixtures; i++)
                MountDuctFixture(shaft, shaft.TransformPoint(new Vector3(-Half + .002f, 0, length * (i + .5f) / fixtures)),
                    shaft.forward, -shaft.right, i % 2 == 0 ? FixtureCondition.Steady : FixtureCondition.Flicker);
        }

        private void DressRiser(DuctRiser riser)
        {
            foreach (bool upper in new[] { false, true })
            {
                Vector3 toward = upper ? -riser.Heading : riser.Heading;
                Vector3 entry = riser.Landing(upper);
                Transform approach = Group(riser.Code + " access collar", Root, entry, Quaternion.LookRotation(toward));
                Box("Reinforced sill", approach, new Vector3(0, .005f, .08f),
                    new Vector3(Width, .013f, .19f), ductMetal, Quaternion.identity);
                for (int i = -3; i <= 3; i++)
                    Box("Sill warning stripe", approach, new Vector3(i * .17f, .012f, .08f),
                        new Vector3(.075f, .003f, .17f), warning, Quaternion.Euler(0, 32, 0));
                Transform plate = Group("Riser access plate", approach, new Vector3(0, .935f, -.1f), Quaternion.identity);
                FormedCase("Rolled enamel riser plate", plate, Vector3.zero, new Vector3(1.16f, .14f, .029f), caseFinish);
                Box("Inset enamel sign face", plate, Vector3.back * .015f, new Vector3(1.063f, .112f, .009f), rubberEdge, Quaternion.identity);
                Text(plate, riser.Code + (upper ? "  DESCENT" : "  ASCENT"), new Vector3(0, 0, -.024f),
                    new Color(.96f, .81f, .49f), .98f, .08f, route: true);
                FormedCase("Marker lamp housing", approach, new Vector3(.627f, .846f, -.12f),
                    new Vector3(.072f, .078f, .24f), caseFinish);
                FormedCase("Frosted marker lamp lens", approach, new Vector3(.589f, .846f, -.12f),
                    new Vector3(.013f, .044f, .18f), pale);
                Lamp(approach, new Vector3(.42f, .65f, -.34f), pale.color, .43f, 2.3f);
            }
        }
    }
}
