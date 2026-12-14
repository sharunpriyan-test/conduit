using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyRefuge()
        {
            Check(world.Breach != null && world.BrokenGrille.localRotation != Quaternion.identity,
                "The torn grille is missing or closed");
            Vector3 origin = layout[Point.Hatch].Position + Vector3.up * .5f;
            Check(!Physics.Linecast(origin, origin + Vector3.back * 2), "The opening is blocked above the sill");
            for (int posture = 0; posture < 2; posture++)
            {
                TestPosition(layout[Point.Hatch].Position + Vector3.forward, Vector3.forward);
                player.TryPosture(posture != 0);
                for (int step = 0; step < 100; step++) player.Crawl(Vector3.back * .044f, .04f);
                float setback = player.Transform.position.z - world.Breach.position.z;
                Check(setback > 0 && setback < .35f, "Crawl should reach the torn sill without falling into the shaft");
            }
            for (int i = 0; i < DuctLayout.Switchable.Length; i++)
            {
                world.SetRoute(i);
                DuctEdge link = DuctLayout.Switchable[i];
                Physics.SyncTransforms();
                Vector3 start = layout[link.A].Position + Vector3.up * .5f;
                Vector3 direction = layout.HorizontalDirection(link.A, link.B);
                Check(Physics.Linecast(start + direction * 2, start + direction * 3.4f), "Missing shutter " + i);
                Check(layout.NextStep(link.A, link.B, true) != link.B, "Pursuit used a blocked connection");
                foreach (Point point in layout.Points.Keys)
                    Check(!float.IsInfinity(layout.Distance(Point.Hatch, point)), "A shutter isolates " + point);
            }
            world.SetRoute(-1);
            for (int i = 1; i < HauntNames.Length; i++)
            {
                VerifyTrialSpawn(this, Trial.Haunt, i);
                Check((int)haunt == i, "Missing encounter " + HauntNames[i]);
                MoveHaunt(.64f);
                if (haunt == Haunt.Retreat) player.Shift(-sceneForward * 3.31f);
                MoveHaunt(8);
                Check(haunt == Haunt.None && replacedLamp == null && !fx.Actor.Root.gameObject.activeSelf,
                    "Encounter pool stayed active after " + HauntNames[i]);
            }
            Check(HauntNames.Length == 10 && HauntShots.Length == 9 && HauntNotes.Length == 9 &&
                OrdealShots.Length == Lanes.Length - 1, "Practice entries no longer match available encounters");
            Debug.Log("VENT REFUGE VERIFIED | open breach, four reroutes, nine encounters");
            for (int i = 1; i < Lanes.Length; i++)
            {
                VerifyTrialSpawn(this, Trial.Ordeal, i);
                Vector3 before = player.Transform.position;
                Vector3 entrance = LaneEntrance(i, out Vector3 direction);
                TestPosition(entrance + direction * .03f, direction);
                TickOrdeals(.02f, before);
                Check((int)ordeal == i, "Lane did not start: " + Lanes[i].label);
                if (ordeal == Ordeal.Loop)
                {
                    before = player.Transform.position;
                    player.Shift(direction * 7);
                    TickOrdeals(.03f, before);
                    Check(loopCount == 1 && Vector3.Distance(player.Transform.position, entrance) < 1, "Loop did not wrap");
                    AdvanceLane(-1.4f);
                }
                else if (ordeal == Ordeal.Blink) AdvanceLane(-4.2f);
                else if (ordeal == Ordeal.Flood)
                {
                    DuctRiser riser = layout.Risers[2];
                    TestPosition(riser.Landing(false), direction);
                    player.Grip(riser, false);
                    for (int step = 0; step < 210 && ordeal == Ordeal.Flood; step++)
                    {
                        before = player.Transform.position;
                        player.AdvanceClimb(1, .04f);
                        TickOrdeals(.04f, before);
                    }
                }
                else
                {
                    for (int step = 0; step < 500 && ordeal != Ordeal.None; step++)
                    {
                        float forward = ordeal == Ordeal.Silence && laneTime % 6.5f > 3.48f ? 0 : .057f;
                        float side = 0;
                        if (ordeal == Ordeal.Weight)
                        {
                            float desired = (markedPlate & 1) == 0 ? -.21f : .21f;
                            float current = Vector3.Dot(player.Transform.position - laneStart, Vector3.Cross(Vector3.up, laneAxis));
                            side = Mathf.Clamp(desired - current, -.035f, .035f);
                        }
                        AdvanceLane(forward, side);
                    }
                }
                Check(ordeal == Ordeal.None && completedLanes == (1 << i), "Could not clear " + Lanes[i].label);
            }

            StartTrial(Trial.Ordeal, (int)Ordeal.Silence);
            StartLane(Ordeal.Silence);
            TestPosition(laneStart, laneAxis);
            laneTime = 4.3f;
            AdvanceLane(.3f);
            Check(ordeal == Ordeal.None && completedLanes == 0 && ending < 0 && Vector3.Dot(player.Transform.position - laneStart, laneAxis) < 0,
                "Failure did not restore the lane entrance");
            Debug.Log("VENT ORDEALS VERIFIED | six challenge solutions, physical shaft ascent and local retry");
        }

        private void AdvanceLane(float forward, float sideways = 0)
        {
            Vector3 before = player.Transform.position;
            player.Crawl(laneAxis * forward + Vector3.Cross(Vector3.up, laneAxis) * sideways, .05f);
            TickOrdeals(.05f, before);
        }

        private void CaptureRefuge(string folder)
        {
            player.Filter.Style = DisplayStyle.PixelArt;
            foreach (Haunt scareType in new[] { Haunt.Ceiling, Haunt.Peek, Haunt.Grab, Haunt.Breathing, Haunt.Drag, Haunt.Replacement })
            {
                StartTrial(Trial.Haunt, (int)scareType);
                MoveHaunt(scareType switch { Haunt.Peek => 1.28f, Haunt.Drag => .72f, Haunt.Grab => .57f, _ => .91f });
                CaptureWorld(folder, "encounter-" + scareType);
            }
            StartTrial(Trial.Opening);
            TickOpening(EscapeLength * .545f, false);
            CaptureWorld(folder, "escape-impact");
            TickOpening(EscapeLength * .455f + 3.58f, false);
            CaptureWorld(folder, "opening-breach");
            StartTrial(Trial.Ordeal, (int)Ordeal.Flood);
            StartLane(Ordeal.Flood);
            TestPosition(laneStart, laneAxis);
            TickOrdeals(15, player.Transform.position);
            CaptureWorld(folder, "trial-flood");
        }
    }
}
