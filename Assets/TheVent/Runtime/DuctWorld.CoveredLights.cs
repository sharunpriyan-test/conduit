using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        internal const string CoveredStripName = "Covered fluorescent strip";
        internal const float CoveredStripLength = .55f;
        internal const float CoveredStripMountHeight = Height - .002f;
        internal const float ServiceStripInset = .40f;
        internal const float StripSpillHeight = .80f;
        internal const float StripSpillRange = 2.2f;
        private Mesh coveredStrip;
        private Material coveredStripCool, coveredStripEmergency, fixtureSparkMaterial;
        private readonly List<DuctFixture> ductFixtures = new();
        private readonly List<Transform> fixtureSparks = new();

        private void LoadCoveredStrips()
        {
            coveredStrip = ReadMesh("CoveredStripLight");
            Shader shader = Resources.Load<Shader>("Vent/CoveredStripSurface");
            Texture2D atlas = Resources.Load<Texture2D>("Vent/CoveredStripLightAtlas");
            coveredStripCool = new Material(shader) { name = "Covered fluorescent strip", mainTexture = atlas };
            coveredStripCool.SetColor("_GlowColor", pale.color);
            coveredStripEmergency = new Material(coveredStripCool) { name = "Emergency covered fluorescent strip" };
            coveredStripEmergency.SetColor("_GlowColor", ember.color);
        }

        private Transform MountCoveredStrip(Transform parent, Vector3 mount, Quaternion rotation, bool emergency = false) =>
            AddMesh(CoveredStripName, parent, mount, Vector3.one, rotation, coveredStrip,
                emergency ? coveredStripEmergency : coveredStripCool);

        internal static float StripSpillIntensity(Point station) => station switch
        {
            Point.Hatch => 3.4f,
            Point.Backup => .70f,
            _ => 2.1f
        };

        private void MountServiceStrip(Transform panel, Vector3 center, Vector3 along, bool emergency, Point station)
        {
            // The fixture's local X follows the duct, including the tangent at a bend.
            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up);
            Vector3 mount = center + Vector3.up * CoveredStripMountHeight;
            Transform strip = MountCoveredStrip(panel, panel.InverseTransformPoint(mount),
                Quaternion.Inverse(panel.rotation) * rotation, emergency);
            Light light = Lamp(panel, panel.InverseTransformPoint(center + Vector3.up * StripSpillHeight),
                emergency ? ember.color : pale.color, StripSpillIntensity(station), StripSpillRange);
            AddDuctFixture(strip, light, FixtureCondition.Steady);
        }

        private void MountDuctFixture(Transform parent, Vector3 mount, Vector3 along, Vector3 surfaceNormal,
            FixtureCondition condition, bool emergency = false)
        {
            Quaternion rotation = Quaternion.LookRotation(Vector3.Cross(along, surfaceNormal), surfaceNormal);
            Transform strip = MountCoveredStrip(parent, parent.InverseTransformPoint(mount),
                Quaternion.Inverse(parent.rotation) * rotation, emergency);
            Light light = null;
            if (condition is FixtureCondition.Steady or FixtureCondition.Flicker or FixtureCondition.Surge or FixtureCondition.Detour)
                light = Lamp(strip, Vector3.down * .238f, emergency ? ember.color : pale.color,
                    condition == FixtureCondition.Detour ? 2.5f : 1.85f, 3.05f);
            AddDuctFixture(strip, light, condition);
        }

        private void AddDuctFixture(Transform strip, Light light, FixtureCondition condition)
        {
            Transform damage = null;
            if (condition is FixtureCondition.Broken or FixtureCondition.Adapter or FixtureCondition.Wires or FixtureCondition.Surge)
            {
                damage = Group("Fixture damage", strip, Vector3.zero, Quaternion.identity);
                BuildFixtureDamage(damage, condition);
            }
            var fixture = new DuctFixture(strip, light, damage, condition);
            ductFixtures.Add(fixture);
            fixture.Apply(light == null ? 0 : 1, light != null, false);
        }

        private void BuildFixtureDamage(Transform damage, FixtureCondition condition)
        {
            if (condition != FixtureCondition.Wires)
            {
                Box("Ballast mounting plate", damage, Vector3.down * .009f,
                    new Vector3(.38f, .016f, .105f), riserMetal, Quaternion.identity);
                FormedCase("Exposed ballast adapter", damage, new Vector3(-.115f, -.031f, 0),
                    new Vector3(.14f, .046f, .084f), caseFinish);
                Box("Empty socket", damage, new Vector3(.14f, -.023f, 0), new Vector3(.042f, .035f, .058f),
                    rubberEdge, Quaternion.identity);
            }
            if (condition is FixtureCondition.Broken or FixtureCondition.Surge)
            {
                for (int chip = 0; chip < 4; chip++)
                    Box("Chipped diffuser", damage, new Vector3(-.18f + chip * .112f, -.028f - (chip % 2) * .021f, .032f),
                        new Vector3(.083f, .016f, .026f), grateMetal, Quaternion.Euler(8, chip * 13 - 16, 11 - chip * 12));
                Box("Dark burn mark", damage, new Vector3(.032f, -.018f, 0), new Vector3(.18f, .006f, .083f),
                    rubberEdge, Quaternion.identity);
            }
            if (condition != FixtureCondition.Wires) return;
            for (int wire = 0; wire < 2; wire++)
            {
                float z = wire == 0 ? -.031f : .028f;
                Vector3 outlet = new Vector3(-.12f, -.008f, z);
                Vector3 slack = new Vector3(-.035f, -.08f, z + .028f);
                Vector3 tip = new Vector3(.115f, -.13f + wire * .042f, z + .015f);
                Material insulation = wire == 0 ? rubberEdge : warning;
                Wire(outlet, slack, insulation);
                Wire(slack, tip, insulation);
                Wire(tip, tip + new Vector3(.02f, -.018f, -.004f), lipMetal);
            }

            void Wire(Vector3 a, Vector3 b, Material material)
            {
                Vector3 line = b - a;
                Box("Cut fixture wire", damage, (a + b) * .5f, new Vector3(.007f, .007f, line.magnitude),
                    material, Quaternion.LookRotation(line));
            }
        }

        private void AddPassageFixtures(Transform section, DuctEdge edge, float length)
        {
            int bays = Mathf.Max(1, Mathf.CeilToInt(length / 4.65f));
            bool opening = edge.A == Point.Hatch && edge.B == Point.EntryRun;
            bool detour = edge.A == Point.North && edge.B == Point.Audit;
            int pattern = (int)edge.A * 37 + (int)edge.B * 11;
            for (int bay = 0; bay < bays; bay++)
            {
                Vector3 center = section.TransformPoint(Vector3.forward * (length * (bay + .5f) / bays));
                FixtureCondition condition = ((pattern + bay * 7) % 15) switch
                {
                    1 or 14 => FixtureCondition.Flicker,
                    3 => FixtureCondition.Off,
                    5 => FixtureCondition.Broken,
                    8 => FixtureCondition.Adapter,
                    10 => FixtureCondition.Wires,
                    12 => FixtureCondition.Surge,
                    _ => FixtureCondition.Steady
                };
                if (bays >= 4 && pattern % 3 == 0 && (bay == bays / 2 || bay == bays / 2 - 1))
                    condition = bay == bays / 2 ? FixtureCondition.Off : FixtureCondition.Wires;
                if (opening) condition = bay == 1 ? FixtureCondition.Surge : FixtureCondition.Steady;
                if (detour && (center - detourLightZone.position).sqrMagnitude < 22) condition = FixtureCondition.Off;
                if ((center - layout[Point.Pocket].Position).sqrMagnitude < 21) condition = FixtureCondition.Wires;
                MountDuctFixture(section, center + Vector3.up * CoveredStripMountHeight, section.forward, Vector3.up, condition,
                    emergency: layout[edge.A].Mark.StartsWith("S", System.StringComparison.Ordinal));
            }
            if (detour)
                MountDuctFixture(section, detourLightZone.position + Vector3.up * CoveredStripMountHeight,
                    section.forward, Vector3.up, FixtureCondition.Detour);
        }

        internal void AddJunctionFixtures()
        {
            foreach (DuctPoint point in layout.Points.Values)
            {
                if (stationPanels.ContainsKey(point.Id) || layout.RiserBends.ContainsKey(point.Id)) continue;
                Vector3 at = point.Position;
                Vector3 along = layout.HorizontalDirection(point.Id, point.Exits[0]);
                if (layout.Bends.TryGetValue(point.Id, out DuctBend bend))
                {
                    at = bend.At(.5f);
                    along = Vector3.Cross(bend.Radial(.5f), Vector3.up);
                }
                MountDuctFixture(Root, at + Vector3.up * CoveredStripMountHeight, along, Vector3.up, FixtureCondition.Steady);
            }
        }

        internal DuctLighting CreateLighting(int seed) => new DuctLighting(ductFixtures, fixtureSparks, layout[Point.Backup].Position, seed);

        private void BuildFixtureSparks()
        {
            fixtureSparkMaterial = new Material(coveredStripCool) { name = "Hot arc fragments", mainTexture = Texture2D.whiteTexture };
            fixtureSparkMaterial.SetColor("_GlowColor", new Color(1, .46f, .10f));
            fixtureSparkMaterial.SetFloat("_GlowStrength", 2.4f);
            for (int spark = 0; spark < 14; spark++)
            {
                Transform piece = AddMesh("Arc spark", Root, Vector3.zero, Vector3.one, Quaternion.identity, cube, fixtureSparkMaterial);
                piece.gameObject.SetActive(false);
                fixtureSparks.Add(piece);
            }
        }
    }
}
