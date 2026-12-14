using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum Ordeal { None, Loop, Silence, Blink, Flood, Narrowing, Weight }
        private static readonly (string label, Point from, Point to, float start, float length)[] Lanes =
        {
            ("", default, default, 0, 0),
            ("Impossible tunnel", Point.South, Point.ServiceSplit, 4, 7),
            ("Silence", Point.ReturnSplit, Point.Ledger, 5, 10),
            ("Don't Blink", Point.Backup, Point.Aerial, 8, 4),
            ("The Flood", Point.Isolation, Point.ColdRiserLow, 4, 0),
            ("The Narrowing", Point.ExhaustSplit, Point.Interlock, 5, 10),
            ("The Weight Test", Point.IntakeSplit, Point.Bypass, 5, 10)
        };
        private Ordeal ordeal;
        private Vector3 laneStart, laneAxis;
        private float laneTime, exposure, reverseDistance, trialRetry, laneLength;
        private int completedLanes, loopCount, previousSignal;
        private string laneHint;
        private bool laneDanger;
        private int markedPlate;
        private DuctWorld.Effects fx;

        private void ResetLanes()
        {
            ordeal = Ordeal.None;
            completedLanes = 0;
            trialRetry = 0;
            laneHint = null;
            fx.Clear();
        }

        private Vector3 LaneEntrance(int index, out Vector3 direction)
        {
            var lane = Lanes[index];
            direction = layout.HorizontalDirection(lane.from, lane.to);
            return layout[lane.from].Position + direction * lane.start;
        }

        private string TrialObjective => ordeal switch
        {
            Ordeal.Loop => loopCount>0 ? "Retrace the duct. Crawl backward past the repeating seam." : "Follow the seam and watch for a change in the duct.",
            Ordeal.Silence => "Move during the roar. Stop when the machinery falls silent.",
            Ordeal.Blink => "Keep her in sight while you crawl backward four metres.",
            Ordeal.Flood => "Reach V03. Press E to grab the rungs and climb with W before the water rises.",
            Ordeal.Narrowing => "Hurry to the far seam before the walls close.",
            Ordeal.Weight => "Move onto the supported side of each plate. Stay low and avoid rushing.",
            _ when blackoutActive => "Stay completely still until the lights return. The map is locked.",
            _ when coldLane => "Reach S04. Move on GO and stop on HOLD.",
            _ when purgeLane => "Cross the final five metres to X08 during a lull. Wait out each surge.",
            _ => null
        };

        private static string WeightDirection(Vector3 axis,int side,Vector3 facing)
        {
            Vector3 support=Vector3.Cross(Vector3.up,axis)*side;
            Vector3 ahead=Vector3.ProjectOnPlane(facing,Vector3.up).normalized;
            float lateral=Vector3.Dot(Vector3.Cross(Vector3.up,ahead),support);
            float forward=Vector3.Dot(ahead,support);
            if(Mathf.Abs(forward)>Mathf.Abs(lateral))
                return forward>0?"WEIGHT  /  MOVE FORWARD":"WEIGHT  /  MOVE BACK";
            return lateral>0?"WEIGHT  /  MOVE RIGHT":"WEIGHT  /  MOVE LEFT";
        }

        private void StartLane(Ordeal challenge)
        {
            StopHaunt();
            ordeal = challenge;
            laneStart = LaneEntrance((int)challenge, out laneAxis);
            laneLength = Lanes[(int)challenge].length;
            laneTime = exposure = reverseDistance = 0;
            loopCount = 0;
            previousSignal = markedPlate = -1;
            laneDanger = false;
            Quaternion rotation = Quaternion.LookRotation(laneAxis);
            Vector3 mid = laneStart + laneAxis * laneLength * .5f;
            switch (challenge)
            {
                case Ordeal.Loop:
                    Note("The same dent. The same scrape.");
                    break;
                case Ordeal.Silence:
                    Note("Move while the machinery roars. Freeze when it stops.");
                    break;
                case Ordeal.Blink:
                    fx.Actor.Root.SetPositionAndRotation(laneStart + laneAxis * 3.6f, Quaternion.LookRotation(-laneAxis));
                    fx.Actor.Root.gameObject.SetActive(true);
                    fx.Actor.Pose(0, false);
                    Note("Keep her in sight. Crawl backward four metres.");
                    break;
                case Ordeal.Flood:
                    fx.Water.gameObject.SetActive(true);
                    audioBed.At("outside", laneStart, .85f);
                    Note("Water rising. Reach V03, press E at the rungs and climb with W.");
                    break;
                case Ordeal.Narrowing:
                    fx.Walls(mid, rotation, laneLength + 1);
                    audioBed.At("metal2", mid, .85f);
                    Note("The walls are folding in. Hurry to the far seam.");
                    break;
                case Ordeal.Weight:
                    fx.Floor.Show(mid + Vector3.up * .064f, rotation, 1.35f, laneLength);
                    Note("Move across the weak plates toward each support. Keep low and avoid rushing.");
                    break;
            }
            WritePlaytest("trial", Lanes[(int)challenge].label + " started");
        }

        private void TickOrdeals(float dt, Vector3 before)
        {
            if (campaign != null && currentTrial != Trial.Ordeal) return;
            Vector3 at = player.Transform.position;
            if (ordeal == Ordeal.None)
            {
                trialRetry -= dt;
                if (trialRetry > 0 || hiding || activePursuit || radioMap || blackoutActive ||
                    player.Climbing || coldLane || pendingEnding >= 0 || activeEndingReplay >= 0) return;
                for (int i = 1; i < Lanes.Length; i++)
                {
                    if ((completedLanes & (1 << i)) != 0 || campaign != null && i != trialVariant) continue;
                    Vector3 offset = at - LaneEntrance(i, out Vector3 axis);
                    float along = Vector3.Dot(offset, axis);
                    if (along < 0 || along > 1.45f || (offset - axis * along).sqrMagnitude > .64f ||
                        Vector3.Dot(at - before, axis) <= 0) continue;
                    StartLane((Ordeal)i);
                    break;
                }
                if (ordeal == Ordeal.None) return;
            }
            laneTime += dt;
            float distance = Vector3.Dot(at - laneStart, laneAxis);
            float motion = Vector3.Dot(at - before, laneAxis);
            float lateral = Vector3.Dot(at - laneStart, Vector3.Cross(Vector3.up, laneAxis));
            if (distance < -1.2f && ordeal != Ordeal.Blink && ordeal != Ordeal.Loop && ordeal != Ordeal.Flood)
            {
                EndLane(false, "You backed out. Enter again when ready.");
                return;
            }
            float rate = nightmare ? 1.18f : 1;
            switch (ordeal)
            {
                case Ordeal.Loop:
                    if (distance >= laneLength)
                    {
                        // The entrance and exit are in the same straight, level duct.
                        player.Shift(-laneAxis * (laneLength - .6f));
                        lastPosition = player.Transform.position;
                        loopCount++;
                        audioBed.At("metal3", laneStart, .6f);
                        scare = .38f;
                    }
                    reverseDistance = Mathf.Max(0, reverseDistance - motion);
                    laneHint = loopCount > 0 ? "RETRACE  /  CRAWL BACKWARD" : "THE SAME SEAM";
                    if (reverseDistance >= 1.15f || distance < -1.2f) EndLane(true, "The tunnel straightens out.");
                    return;
                case Ordeal.Silence:
                    float cycle = laneTime * rate % 6.5f;
                    bool loud = cycle < 3.75f;
                    if (previousSignal != (loud ? 1 : 0))
                    {
                        previousSignal = loud ? 1 : 0;
                        if (!loud) audioBed.Switch();
                    }
                    laneDanger = cycle >= 3.1f;
                    laneHint = loud ? laneDanger ? "SILENCE  /  SLOW DOWN" : "MACHINERY  /  MOVE" : "SILENCE  /  FREEZE";
                    if (!loud && cycle > 4.02f) exposure += Vector3.ProjectOnPlane(at - before, Vector3.up).magnitude;
                    if (exposure > .16f) { FailLane("It heard you. Move only during the roar."); return; }
                    break;
                case Ordeal.Blink:
                    Vector3 skull = fx.Actor.Root.position + Vector3.up * .54f - laneAxis * .43f;
                    Transform eye = player.Camera.transform;
                    bool seen = !radioMap && Vector3.Dot(eye.forward, (skull - eye.position).normalized) > .91f;
                    exposure = seen ? Mathf.Max(0, exposure - dt) : exposure + dt * rate;
                    laneHint = seen ? "DON'T BLINK  /  BACK AWAY" : "LOOK AT HER";
                    laneDanger = !seen;
                    if (exposure > .20f) fx.Actor.Root.position = Vector3.MoveTowards(fx.Actor.Root.position, at, dt * 4.6f * rate);
                    fx.Actor.Pose(laneTime * 15, !seen);
                    LightFace(skull);
                    if ((fx.Actor.Root.position - at).sqrMagnitude < 1.15f || exposure > 1.18f)
                    {
                        FailLane("She moved when you looked away.");
                        return;
                    }
                    if (distance <= -laneLength && seen) EndLane(true, "She is gone. The way to I04 is clear.");
                    return;
                case Ordeal.Flood:
                    Vector3 landing = layout.Risers[2].Landing(false);
                    float reach = Vector3.Distance(landing, layout[Point.Isolation].Position);
                    float level = Mathf.Clamp01(laneTime * rate / 27);
                    fx.Water.position = landing - laneAxis * (reach * .5f) + Vector3.up * (level * .66f - .036f + Mathf.Sin(laneTime * 5) * .008f);
                    fx.Water.rotation = Quaternion.LookRotation(laneAxis);
                    fx.Water.localScale = new Vector3(1.37f, .08f, reach + 1.4f);
                    laneDanger = level > .68f;
                    laneHint = player.Climbing ? "FLOOD  /  CLIMB" : "FLOOD  /  REACH V03";
                    if (at.y > laneStart.y + 1.04f) EndLane(true, "Above the waterline.");
                    else if (level >= 1 || distance < -3.6f) FailLane("The passage flooded. Climb V03 before the water reaches your face.");
                    return;
                case Ordeal.Narrowing:
                    float pressure = Mathf.Clamp01(laneTime * rate / 11.9f);
                    float dent = Mathf.SmoothStep(.013f, .52f, pressure);
                    fx.Left.Flex(dent);
                    fx.Right.Flex(dent);
                    laneDanger = pressure > .67f;
                    laneHint = "NARROWING  /  HURRY";
                    float available = Mathf.Max(.022f, .447f - dent);
                    if (Mathf.Abs(lateral) > available)
                        player.Crawl(Vector3.Cross(Vector3.up, laneAxis) * (Mathf.Clamp(lateral, -available, available) - lateral), dt);
                    if (pressure >= 1) { FailLane("The walls closed in. Hurry as soon as they start moving."); return; }
                    break;
                case Ordeal.Weight:
                    int plate = Mathf.Clamp((int)(distance / 2.5f), 0, 3);
                    if (markedPlate != plate)
                    {
                        markedPlate = plate;
                        audioBed.At("metal1", at + laneAxis, .46f);
                    }
                    int side = (plate & 1) == 0 ? -1 : 1;
                    bool supported = lateral * side > .095f && !player.Fast;
                    exposure = Mathf.Clamp01(exposure + dt * (supported ? -1.7f :
                        (player.Fast ? 1.5f : player.Low ? .52f : .88f) * rate));
                    laneDanger = !supported;
                    laneHint = supported ? "WEIGHT  /  STEADY" : player.Fast?"WEIGHT  /  SLOW DOWN":
                        WeightDirection(laneAxis,side,player.Camera.transform.forward);
                    fx.Floor.Flex(-.057f * exposure, distance / laneLength - .5f, 12);
                    if (exposure >= 1) { FailLane("The plate gave way. Move toward each support."); return; }
                    break;
            }
            if (distance >= laneLength) EndLane(true, "You made it across.");
        }

        private void FailLane(string reason)
        {
            player.Filter.Mist = .76f;
            audioBed.Hit();
            scare = reducedMotion ? .15f : .84f;
            CloseSurveyMap();
            TestPosition(laneStart - laneAxis * 1.75f, laneAxis);
            EndLane(false, reason);
        }

        private void EndLane(bool cleared, string message)
        {
            if (cleared) completedLanes |= 1 << (int)ordeal;
            WritePlaytest("trial", Lanes[(int)ordeal].label + (cleared ? " cleared" : " failed"));
            ordeal = Ordeal.None;
            fx.Clear();
            laneHint = null;
            trialRetry = .45f;
            encounterTime = Mathf.Max(encounterTime, 8);
            Note(message);
        }
    }
}
