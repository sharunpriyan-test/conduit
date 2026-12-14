using System.Linq;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyDuctLighting()
        {
            Check(player.Transform.GetComponentsInChildren<Light>(true).Length == 0, "The player still carries a light");
            var kinds = lighting.Fixtures.GroupBy(fixture => fixture.Condition).ToDictionary(group => group.Key, group => group.Count());
            Check(kinds.Count == 8 && lighting.Fixtures.Count > 180, "The ducts are missing lighting stations or fixture conditions");
            VerifySpillAcrossSeams();
            foreach (DuctEdge edge in layout.Edges)
            {
                Vector3 midpoint = (layout[edge.A].Position + layout[edge.B].Position) * .5f;
                if (layout.Grades.ContainsKey(edge) || layout[edge.A].Position.y != layout[edge.B].Position.y) continue;
                Check(lighting.Fixtures.Any(fixture => (fixture.Position - midpoint).sqrMagnitude < 9),
                    $"No fixture near the midpoint of {edge.A} to {edge.B}");
            }
            foreach (FixtureCondition condition in new[] { FixtureCondition.Off, FixtureCondition.Broken, FixtureCondition.Adapter, FixtureCondition.Wires })
                Check(lighting.Fixtures.Where(fixture => fixture.Condition == condition).All(fixture => fixture.Lamp == null),
                    $"An unpowered {condition} fixture could cast light");
            Check(lighting.Fixtures.Any(fixture => fixture.Condition == FixtureCondition.Wires &&
                !lighting.IsLit(fixture.Position - fixture.Normal * DuctWorld.CoveredStripMountHeight)),
                "The active strips washed out every dark stretch");

            var prior = lighting;
            var (index, fixture) = DemoLight();
            Vector3 floor = fixture.Position - fixture.Normal * DuctWorld.CoveredStripMountHeight;
            bool before = false, after = false;
            for (int seed = 0; seed < 9 && (!before || !after); seed++)
            {
                lighting = world.CreateLighting(seed);
                float offset = lighting.TripOffset(index);
                if (offset < 0 && before || offset > 0 && after) continue;
                before |= offset < 0;
                after |= offset > 0;
                TripDemoLight(index, fixture);
                lighting.Tick(.105f, floor, floor, 1, audioBed);
                Check(lighting.Power(index) > 3 && !lighting.IsShattered(index), "The tube shattered before its surge brightened");
                lighting.Tick(.065f, floor, floor, 1, audioBed);
                Check(lighting.IsShattered(index) && lighting.Power(index) == 0 && !fixture.Lamp.enabled &&
                    !fixture.Mount.GetComponent<MeshRenderer>().enabled && fixture.Mount.Find("Fixture damage").gameObject.activeSelf,
                    "The ruptured strip left an active tube or did not reveal its damaged mount");
                lighting.Tick(.8f, floor - fixture.Axis * 2.4f, floor + fixture.Axis * 2.3f, 1, audioBed);
                Check(lighting.IsShattered(index) && lighting.Power(index) == 0, "A ruptured fixture restarted on a second crossing");
            }
            Check(before && after, "Only one side of the fixture could trigger a rupture");

            lighting = world.CreateLighting(13);
            TripDemoLight(index, fixture, 0);
            lighting.Tick(.106f, floor, floor, 0, audioBed);
            Check(lighting.Power(index) <= 1, "Reduced effects retained a bright electrical flash");
            lighting.Tick(.07f, floor, floor, 0, audioBed);
            Check(lighting.IsShattered(index) && lighting.Power(index) == 0, "Reduced effects stopped the damaged state from updating");
            OpenTestSession();
            Check(!testSession.lighting.IsShattered(index), "F3 inherited a ruptured campaign fixture");
            CloseTestSession();
            Check(lighting.IsShattered(index) && !fixture.Mount.GetComponent<MeshRenderer>().enabled,
                "F3 restored a blown tube in the campaign");
            lighting = prior;
            lighting.Refresh(player.Transform.position);
            Debug.Log($"VENT DUCT LIGHTING VERIFIED | {lighting.Fixtures.Count} fixtures | all conditions | surge before and after crossing | persistent rupture | reduced flashes and F3 isolation");
        }

        private (int index, DuctFixture fixture) DemoLight()
        {
            for (int i = 0; i < lighting.Fixtures.Count; i++)
                if (lighting.Fixtures[i].Condition == FixtureCondition.Surge) return (i, lighting.Fixtures[i]);
            throw new System.InvalidOperationException("No ceiling fixture can fail");
        }

        private void TripDemoLight(int index, DuctFixture fixture, float flashing = 1)
        {
            Vector3 at = fixture.Position - fixture.Normal * DuctWorld.CoveredStripMountHeight + fixture.Axis * lighting.TripOffset(index);
            lighting.Tick(.016f, at - fixture.Axis * .05f, at + fixture.Axis * .05f, flashing, audioBed);
        }

        private void VerifySpillAcrossSeams()
        {
            int shellLayer = LayerMask.NameToLayer("Duct shell");
            Check(shellLayer >= 0 && world.MaxSpillSources > 1 && world.MaxSpillSources <= DuctSpillReceiver.MaxSources &&
                lighting.Fixtures.Where(fixture => fixture.Lamp != null).All(fixture => (fixture.Lamp.cullingMask & (1 << shellLayer)) == 0),
                "Unity light selection still affects shell lighting or a shell exceeded its spill capacity");

            Transform run = world.Root.Find("Split to Junction");
            var shells = run.Cast<Transform>().Where(piece => piece.name == "Rectangular duct from kit")
                .OrderBy(piece => piece.localPosition.z).ToArray();
            var block = new MaterialPropertyBlock();
            int checkedPools = 0;
            for (int i = 1; i < shells.Length; i++)
            {
                float seam = shells[i].localPosition.z;
                foreach (Vector3 point in new[] { new Vector3(0, .02f, seam), new Vector3(DuctWorld.Half - .015f, .49f, seam) })
                {
                    Vector3 worldPoint = run.TransformPoint(point);
                    var left = SourcesAt(shells[i - 1], worldPoint);
                    var right = SourcesAt(shells[i], worldPoint);
                    Check(left.SequenceEqual(right), $"Fixture spill changed at A02 {worldPoint:F3}: {string.Join(", ", left)} / {string.Join(", ", right)}. " +
                        $"Shell bounds: {shells[i - 1].GetComponent<MeshRenderer>().bounds} / {shells[i].GetComponent<MeshRenderer>().bounds}");
                    if (left.Length > 0) checkedPools++;
                }
            }
            Check(checkedPools > 5, "The A02 render had no light pools crossing a seam");
            Debug.Log($"VENT LIGHT BLEND VERIFIED | {checkedPools} lit wall and floor seam samples | up to {world.MaxSpillSources} local fixtures per surface");

            Vector4[] SourcesAt(Transform piece, Vector3 point)
            {
                piece.GetComponent<MeshRenderer>().GetPropertyBlock(block);
                return (block.GetVectorArray("_FixtureOrigins") ?? System.Array.Empty<Vector4>())
                    .Where(light => light.w > 0 && ((Vector3)light - point).sqrMagnitude * light.w < .995f).ToArray();
            }
        }

        private void CaptureBlendedDuct(string directory)
        {
            Begin(true, announce: false);
            Transform run = world.Root.Find("Split to Junction");
            TestPosition(run.TransformPoint(new Vector3(-.08f, 0, 1.75f)), run.forward);
            player.LookAt(run.TransformPoint(new Vector3(0, .52f, 18f)));
            player.Filter.Style = DisplayStyle.PixelArt;
            CaptureWorld(directory, "74-blended-service-tee");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureWorld(directory, "75-ascii-blended-service-tee");
        }

        private void CaptureFixtureFailure(string directory)
        {
            StartTrial(Trial.Practice, (int)PracticeTrial.FixtureFailure);
            var (index, fixture) = DemoLight();
            player.Filter.Style = DisplayStyle.PixelArt;
            Vector3 floor = fixture.Position - fixture.Normal * DuctWorld.CoveredStripMountHeight;
            TestPosition(floor - fixture.Axis * 1.95f + fixture.Mount.forward * .16f, fixture.Axis);
            player.LookAt(fixture.Position - fixture.Normal * .48f);
            CaptureWorld(directory, "70-ceiling-fixture-lit");
            TripDemoLight(index, fixture);
            lighting.Tick(.124f, floor, floor, 1, audioBed);
            CaptureWorld(directory, "71-fixture-voltage-surge");
            lighting.Tick(.085f, floor, floor, 1, audioBed);
            CaptureWorld(directory, "72-fixture-burst");
            lighting.Tick(.55f, floor, floor, 1, audioBed);
            CaptureWorld(directory, "73-fixture-after-failure");
        }
    }
}
