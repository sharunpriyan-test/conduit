using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum Haunt { None, Underneath, Breathing, Ceiling, Retreat, Grab, Replacement, Peek, Drag, Baffle }
        private static readonly string[] HauntNames =
        {
            "", "Something underneath", "Breathing walls", "Ceiling crawler", "Backward chase",
            "Intake grille grab", "Light replacement", "Corner peek", "The passing body", "False relief"
        };
        private Haunt haunt;
        private Vector3 sceneOrigin, sceneForward, sceneSide;
        private float hauntTime, hauntDelay, dustTime, printStep, stressBreath, pressureBreath;
        private int openingCue, printIndex;
        private bool openingTrail, falseRelief, hauntHit;
        private DuctFixture replacedLamp;

        private void ResetHaunts(bool opening)
        {
            openingTrail = opening;
            openingCue = printIndex = 0;
            falseRelief = false;
            hauntDelay = printStep = stressBreath = pressureBreath = dustTime = 0;
            foreach (Transform mark in fx.Prints) mark.gameObject.SetActive(false);
            lighting.EntryFront = opening ? 5 : float.PositiveInfinity;
            lighting.Refresh(player.Transform.position);
            player.Filter.Mist = 0;
        }

        private void TickFirstMinute(float dt)
        {
            Vector3 at = player.Transform.position;
            // Accommodate slow crawls and sprinting without cutting away from player control.
            float progress = Mathf.Max(elapsed, (at.z - 1) * .87f);
            if (openingCue == 0 && progress >= 1)
            {
                audioBed.At("approach", at + Vector3.forward * 5, .48f);
                audioBed.At("metal3", at + Vector3.forward * 6, .44f);
                openingCue++;
            }
            float front = Mathf.Max(at.z + 3.7f, 5 + Mathf.Max(0, progress - 8) * 2.25f);
            if (progress > 8 && progress < 20 && (int)(front / 4.5f) != (int)(lighting.EntryFront / 4.5f))
                audioBed.At("switch", new Vector3(0, 1, front), .54f);
            lighting.EntryFront = front;
            if (openingCue == 1 && progress >= 18 && !player.Low)
            {
                openingCue++;
                audioBed.At("crawl2", at + Vector3.left * .63f, .35f);
            }
            if (openingCue == 2)
            {
                // On the right wall the long shadow runs forward past her own hands.
                float t = progress - 18;
                fx.CastShadow(new Vector3(.682f, .49f, at.z + 1.25f + t * .39f),
                    Quaternion.Euler(0, 0, 90), t * 8.5f, at.z);
                if (t > 3.2f)
                {
                    fx.ClearShadows();
                    openingCue++;
                }
            }
            if (openingCue == 3 && progress >= 30)
            {
                openingCue++;
                audioBed.At("impact", at + Vector3.up * 1.15f, .84f);
                DropDust(at + Vector3.forward * .88f);
                scare = reducedMotion ? .11f : .55f;
            }
            Vector3 crossing = layout[Point.Split].Position;
            if (at.z < crossing.z - 8 || Mathf.Abs(at.x) > 1) return;
            lighting.EntryFront = float.PositiveInfinity;
            openingTrail = false;
            fx.ClearShadows();
            if (at.z < crossing.z - .9f && (apparitionsSeen & 1) == 0)
            {
                Vector3 side = replayRun % 2 == 0 ? Vector3.right : Vector3.left;
                StartApparition(0, crossing - side * 2.2f, crossing + side * 2.2f, side, .64f,
                    motion: "Crawl_Forward", eventName: "first crossing");
                hauntDelay = 5;
            }
        }

        private void DropDust(Vector3 where)
        {
            dustTime = 1.23f;
            fx.Dust.SetPositionAndRotation(where, Quaternion.identity);
            fx.Dust.gameObject.SetActive(true);
        }

        private void TickTraces(float dt)
        {
            if (dustTime > 0)
            {
                dustTime -= dt;
                for (int i = 0; i < fx.DustMotes.Length; i++)
                {
                    float t = Mathf.Max(0, 1.23f - dustTime - (i % 7) * .042f);
                    fx.DustMotes[i].localPosition = new Vector3(.42f * Mathf.Sin(i * 41 + t * .47f),
                        Mathf.Max(0, 1 - t * t * (1.14f + .14f * (i % 6))), Mathf.Cos(i * 27) * .48f);
                }
                if (dustTime <= 0) fx.Dust.gameObject.SetActive(false);
            }
            bool pursued = activePursuit || haunt == Haunt.Retreat;
            pressureBreath = Mathf.MoveTowards(pressureBreath, pursued ? 1 : 0, dt * (pursued ? .087f : .17f));
            player.Avatar.Fear = reducedMotion ? 0 : Mathf.Max(scare, pressureBreath);
            if (pursued && !hiding && (stressBreath -= dt) <= 0)
            {
                audioBed.Breath();
                stressBreath = Mathf.Lerp(2.4f, .86f, pressureBreath);
            }
            float wet = ordeal == Ordeal.Flood || coldLane ? .95f : pressureBreath * .77f + (player.Fast ? .24f : .05f);
            player.Filter.Mist = Mathf.MoveTowards(player.Filter.Mist, wet, dt * .22f);
            if (!player.Moving || player.Climbing || radioMap || hiding) return;
            printStep += dt * (player.Fast ? 1.5f : 1);
            if (printStep < 1.85f) return;
            printStep = 0;
            DuctEdge edge = layout.NearestEdge(player.Transform.position);
            if (layout[edge.A].Position.y != layout[edge.B].Position.y) return;
            Transform mark = fx.Prints[printIndex];
            float side = printIndex % 2 == 0 ? -1 : 1;
            Vector3 at = player.Transform.position + player.Transform.right * (.17f * side);
            at.y = layout[edge.A].Position.y + .005f;
            mark.SetPositionAndRotation(at, player.Transform.rotation * Quaternion.Euler(0, side * 9, 0));
            mark.gameObject.SetActive(true);
            printIndex = (printIndex + 1) % fx.Prints.Length;
        }

        private void TickHaunts(float dt)
        {
            TickTraces(dt);
            if (openingTrail && (campaign == null || currentTrial == Trial.Opening)) TickFirstMinute(dt);
            if (ordeal != Ordeal.None) return;
            if (haunt != Haunt.None) { MoveHaunt(dt); return; }
            hauntDelay -= dt;
            if (campaign != null || hauntDelay > 0 || openingTrail || activePursuit || player.Climbing ||
                ghost.Root.gameObject.activeSelf || activeEndingReplay >= 0 || radioMap || run.Gate) return;
            Vector3 feet = player.Transform.position;
            Vector3 facing = player.Transform.forward;
            if (falseRelief)
            {
                falseRelief = false;
                if (hiding && Available(Haunt.Baffle)) StartHaunt(Haunt.Baffle, feet, facing);
            }
            if (hiding) return;
            if (blackoutActive && Available(Haunt.Replacement))
            {
                StartHaunt(Haunt.Replacement, feet, facing);
                return;
            }
            if (blackoutActive || coldLane || purgeLane) return;
            if (Available(Haunt.Grab))
            {
                Transform grate = world.IntakeGrille;
                Vector3 local = grate.InverseTransformPoint(feet);
                if (Mathf.Abs(local.z) < .48f && Mathf.Abs(local.x) < .52f && Mathf.Abs(local.y) < .34f &&
                    player.Camera.transform.forward.y < -.4f && grilleState == GrilleState.Loose)
                {
                    StartHaunt(Haunt.Grab, grate.position, grate.forward);
                    return;
                }
            }
            if (Available(Haunt.Drag) && Approaching(Point.Junction, 3.8f, 7.4f, out Vector3 approach))
            {
                StartHaunt(Haunt.Drag, layout[Point.Junction].Position, approach);
                apparitionsSeen |= 2;
                return;
            }
            if (Available(Haunt.Peek))
                foreach (var pair in layout.Bends)
                {
                    if (!Approaching(pair.Key, 2.2f, 4.1f, out approach)) continue;
                    StartHaunt(Haunt.Peek, pair.Value.At(.46f), approach);
                    sceneSide = -pair.Value.Radial(.5f);
                    return;
                }
            DuctEdge edge = layout.NearestEdge(feet);
            if (layout[edge.A].Position.y != layout[edge.B].Position.y || !player.Moving) return;
            Vector3 ahead = InSameCorridor(7, false);
            if (ahead == Vector3.zero) return;
            Vector3 along = Vector3.ProjectOnPlane(ahead - feet, Vector3.up).normalized;
            if (Available(Haunt.Breathing) && edge.A is Point.Junction or Point.Valve or Point.Relay)
                StartHaunt(Haunt.Breathing, feet, along);
            else if (Available(Haunt.Underneath) && edge.A is Point.Split or Point.Bypass or Point.Ledger)
                StartHaunt(Haunt.Underneath, feet, along);
            else if (Available(Haunt.Ceiling) && edge.A is Point.North or Point.IntakeSplit or Point.ReturnSplit)
                StartHaunt(Haunt.Ceiling, feet, along);
            else if (Available(Haunt.Retreat) && edge.A is Point.Relay or Point.Tag or Point.PocketTurn && InSameCorridor(5, true) != Vector3.zero)
                StartHaunt(Haunt.Retreat, feet, along);
        }

        private bool Available(Haunt type) => ((previousHaunts | seenHaunts) & (1 << (int)type)) == 0;

        private bool Approaching(Point point, float min, float max, out Vector3 approach)
        {
            Vector3 offset = layout[point].Position - player.Transform.position;
            approach = Mathf.Abs(offset.x) > Mathf.Abs(offset.z) ? Vector3.right * Mathf.Sign(offset.x) : Vector3.forward * Mathf.Sign(offset.z);
            return offset.sqrMagnitude > min * min && offset.sqrMagnitude < max * max &&
                Mathf.Abs(offset.y) < .3f && Vector3.Dot(player.Camera.transform.forward, approach) > .73f;
        }

        private void StartHaunt(Haunt type, Vector3 origin, Vector3 forward)
        {
            haunt = type;
            hauntTime = 0;
            hauntHit = false;
            seenHaunts |= 1 << (int)type;
            sceneOrigin = origin;
            sceneForward = forward;
            sceneSide = Vector3.Cross(Vector3.up, forward);
            Quaternion rotation = Quaternion.LookRotation(forward);
            Transform actor = fx.Actor.Root;
            if (type is Haunt.Ceiling or Haunt.Drag)
            {
                actor.gameObject.SetActive(true);
                actor.localScale = Vector3.one;
                actor.rotation = Quaternion.LookRotation(-forward);
            }
            switch (type)
            {
                case Haunt.Underneath:
                    fx.Floor.Show(origin + forward * 3.6f + Vector3.up * .008f, rotation, 1.35f, 8);
                    audioBed.At("metal3", origin + forward * 6, .64f);
                    break;
                case Haunt.Breathing:
                    fx.Walls(origin + forward * 3.6f, rotation, 8);
                    audioBed.At("breath", origin + forward * 2, .77f);
                    break;
                case Haunt.Ceiling:
                    actor.rotation *= Quaternion.Euler(0, 0, 180);
                    DropDust(origin + forward * 2);
                    break;
                case Haunt.Retreat:
                    creature.Root.SetPositionAndRotation(origin + forward * 5.2f, Quaternion.LookRotation(-forward));
                    creature.Restart();
                    creature.Root.gameObject.SetActive(true);
                    Note("Back away. Keep crawling backward.");
                    audioBed.At("approach", origin + forward * 5, .9f);
                    break;
                case Haunt.Drag:
                    fx.Fallen.gameObject.SetActive(true);
                    actor.rotation = Quaternion.LookRotation(sceneSide);
                    break;
                case Haunt.Grab:
                    fx.Hand.gameObject.SetActive(true);
                    audioBed.At("metal0", origin, .75f);
                    break;
                case Haunt.Replacement:
                    HideReplacedLamp(true);
                    break;
            }
            RecordPlaytestScare(HauntNames[(int)type]);
            MoveHaunt(0);
        }

        private void HideReplacedLamp(bool hide)
        {
            if (hide)
            {
                float best = float.MaxValue;
                foreach (DuctFixture fixture in lighting.Fixtures)
                {
                    if (fixture.Lamp == null) continue;
                    float distance = (fixture.Position - sceneOrigin).sqrMagnitude;
                    if (distance >= best) continue;
                    replacedLamp = fixture;
                    best = distance;
                }
            }
            if (replacedLamp != null)
            {
                replacedLamp.Mount.gameObject.SetActive(!hide);
                if (!hide) replacedLamp = null;
            }
        }

        private void LightFace(Vector3 at)
        {
            Vector3 toEye = player.Camera.transform.position - at;
            fx.Glint.transform.position = at + Vector3.ClampMagnitude(toEye * .77f, .63f) + Vector3.up * .035f;
            fx.Glint.enabled = true;
        }

        private void ShowFace(Vector3 at, float roll)
        {
            fx.Face.gameObject.SetActive(true);
            Vector3 direction = player.Camera.transform.position - at;
            if (direction.sqrMagnitude > .001f)
                fx.Face.SetPositionAndRotation(at, Quaternion.LookRotation(direction) * Quaternion.Euler(0, 0, roll));
            LightFace(at);
        }

        private void Shock(float t, float moment)
        {
            if (hauntHit || t < moment) return;
            hauntHit = true;
            audioBed.Sting();
            scare = reducedMotion ? .16f : .75f;
        }

        private void MoveHaunt(float dt)
        {
            hauntTime += dt;
            float t = hauntTime;
            Transform actor = fx.Actor.Root;
            Vector3 eye = player.Camera.transform.position;
            float duration = 2.1f;
            switch (haunt)
            {
                case Haunt.Underneath:
                    duration = 2.55f;
                    fx.Floor.Flex(.18f * Mathf.Sin(Mathf.PI * t / duration), .48f - .96f * t / duration, 14);
                    Shock(t, 1.52f);
                    break;
                case Haunt.Breathing:
                    duration = 6;
                    float wave = .092f * (1 - Mathf.Cos(t * Mathf.PI));
                    fx.Left.Flex(wave, Mathf.Sin(t) * .2f, 2);
                    fx.Right.Flex(wave, Mathf.Sin(t) * .2f, 2);
                    break;
                case Haunt.Ceiling:
                    duration = 1.43f;
                    actor.position = sceneOrigin + sceneForward * Mathf.Lerp(6.8f, -1.2f, t / duration) + Vector3.up * 1.01f;
                    fx.Actor.Pose(t * 21, true);
                    LightFace(actor.position - Vector3.up * .55f);
                    Shock(t, .79f);
                    break;
                case Haunt.Retreat:
                    duration = 7;
                    float retreat = Vector3.Dot(sceneOrigin - player.Transform.position, sceneForward);
                    float distance = t * (nightmare ? 1.47f : 1.28f);
                    Vector3 before = creature.Root.position;
                    creature.Root.position = sceneOrigin + sceneForward * (5.2f - distance);
                    creature.Advance(Vector3.Distance(before, creature.Root.position), dt, true);
                    LightFace(creature.FacePosition);
                    if (retreat >= 3.2f) { Note("The scraping stops."); StopHaunt(); return; }
                    if (Vector3.Dot(creature.Root.position - player.Transform.position, sceneForward) < .95f || t >= duration)
                    {
                        Finish(3);
                        return;
                    }
                    break;
                case Haunt.Grab:
                    duration = 1.48f;
                    float grip = Ease(.03f, .35f, t) * (1 - Ease(.91f, 1.4f, t));
                    player.Avatar.WristLift = grip * .146f;
                    Vector3 wrist = player.Avatar.RightWrist;
                    Vector3 delta = wrist - sceneOrigin;
                    float slot = Mathf.Clamp(Mathf.Floor(Vector3.Dot(delta, sceneForward) / .081f) + .5f, -3.5f, 3.5f);
                    Vector3 below = sceneOrigin + sceneForward * (slot * .081f) + sceneSide * Mathf.Clamp(Vector3.Dot(delta, sceneSide), -.47f, .47f);
                    fx.Hand.SetPositionAndRotation(Vector3.Lerp(below - Vector3.up * .24f, wrist - Vector3.up * .043f, grip),
                        Quaternion.LookRotation(-sceneForward) * Quaternion.Euler(0, 0, grip * 17));
                    LightFace(wrist);
                    Shock(t, .33f);
                    break;
                case Haunt.Replacement:
                    duration = 3.6f;
                    Vector3 ceiling = replacedLamp != null ? replacedLamp.Position : sceneOrigin + Vector3.up;
                    ShowFace(ceiling - Vector3.up * (.18f + .21f * Ease(.32f, 1.2f, t)), 174);
                    if (Vector3.Dot(player.Camera.transform.forward, (fx.Face.position - eye).normalized) > .76f) Shock(t, .4f);
                    break;
                case Haunt.Peek:
                    duration = 2.06f;
                    float lean = Ease(0, 1.24f, t) * (1 - Ease(1.47f, 1.81f, t));
                    Vector3 chin = sceneOrigin + sceneSide * Mathf.Lerp(.94f, .33f, lean) + Vector3.up * .55f;
                    ShowFace(chin, -28);
                    Vector3 baseOfNeck = sceneOrigin + sceneSide * .84f + Vector3.up * .27f;
                    fx.Neck.gameObject.SetActive(true);
                    fx.Neck.SetPositionAndRotation((chin + baseOfNeck) * .5f, Quaternion.FromToRotation(Vector3.up, chin - baseOfNeck));
                    fx.Neck.localScale = new Vector3(.129f, Vector3.Distance(chin, baseOfNeck), .119f);
                    break;
                case Haunt.Drag:
                    duration = 1.48f;
                    float across = Mathf.Lerp(-2.26f, 2.32f, t / duration);
                    fx.Fallen.SetPositionAndRotation(sceneOrigin + sceneSide * across, Quaternion.LookRotation(-sceneSide));
                    actor.position = sceneOrigin + sceneSide * (across + 1.09f);
                    fx.Actor.Pose(t * 19, true);
                    LightFace(sceneOrigin + Vector3.up * .28f);
                    Shock(t, .44f);
                    break;
                case Haunt.Baffle:
                    duration = 1.02f;
                    ShowFace(sceneOrigin + Vector3.up * .53f + sceneForward * Mathf.Lerp(.72f, .355f, Ease(.12f, .59f, t)), -22);
                    Shock(t, .5f);
                    break;
            }
            if (t >= duration) StopHaunt();
        }

        private void StopHaunt()
        {
            if (haunt == Haunt.Replacement) HideReplacedLamp(false);
            if (haunt == Haunt.Retreat && ending != 3) creature.Root.gameObject.SetActive(false);
            player.Avatar.WristLift = 0;
            haunt = Haunt.None;
            hauntDelay = nightmare ? 5.5f : 10;
            fx.Clear();
        }

        private void PreviewHaunt(Haunt type)
        {
            Vector3 origin = layout[Point.EntryRun].Position - Vector3.forward * 12;
            Vector3 facing = Vector3.forward;
            TestPosition(origin, facing);
            if (type == Haunt.Drag)
            {
                origin = layout[Point.Junction].Position;
                TestPosition(origin - facing * 3.7f, facing);
            }
            if (type == Haunt.Grab)
            {
                Transform grate = world.IntakeGrille;
                origin = grate.position;
                facing = grate.forward;
                TestPosition(origin - facing * .29f, facing);
                player.LookAt(origin);
            }
            if (type == Haunt.Peek)
            {
                DuctBend bend = layout.Bends[Point.South];
                origin = bend.At(.5f);
                facing = bend.Inward;
                TestPosition(bend.Mouth - facing * 2, facing);
            }
            if (type == Haunt.Replacement)
            {
                origin = layout[Point.Backup].Position;
                TestPosition(origin - Vector3.forward * .94f, facing);
                lighting.Blackout = true;
                player.LookAt(origin + Vector3.up * .93f);
            }
            StartHaunt(type, origin, facing);
            if (type == Haunt.Peek) sceneSide = -layout.Bends[Point.South].Radial(.5f);
        }
    }
}
