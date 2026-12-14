using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private readonly Dictionary<Point, (Point exit, Transform paint)> routeMarks = new();
        private Point? tamperMark, listenJunction;
        private Point listenExit;
        private bool markWasLeft, markAltered, deferredScare;
        private Point? lastDeferredBend;
        private int deferredBends;
        private float followStepsTime;
        private float listenCharge, listenNext;
        private string listenText;

        private void ResetNavigation()
        {
            foreach (var mark in routeMarks.Values)
            {
                mark.paint.gameObject.SetActive(false);
                Destroy(mark.paint.gameObject);
            }
            routeMarks.Clear();
            tamperMark = null;
            markWasLeft = markAltered = deferredScare = false;
            lastDeferredBend = null;
            deferredBends = 0;
            followStepsTime = 0;
            audioBed.FollowWithSteps(false, Vector3.zero);
            ResetListening();
            audioBed.BleedQuiet = false;
            world.ApplyBleed(false);
        }

        private (DuctPoint point, Point exit) AimedJunction(float radius)
        {
            DuctPoint point = layout[layout.Nearest(player.Transform.position)];
            if (point.Exits.Count < 3 || (point.Position - player.Transform.position).sqrMagnitude > radius * radius)
                return (null, default);
            Vector3 heading = Vector3.ProjectOnPlane(player.Camera.transform.forward, Vector3.up).normalized;
            float best = .58f;
            Point exit = point.Id;
            foreach (Point candidate in point.Exits)
            {
                float angle = Vector3.Dot(heading, layout.HorizontalDirection(point.Id, candidate));
                if (angle <= best) continue;
                best = angle;
                exit = candidate;
            }
            return exit == point.Id ? (null, default) : (point, exit);
        }

        private void TickNavigation(float dt)
        {
            if (!radioMap && Input.GetKeyDown(KeyCode.G) && !hiding && !player.Climbing) ToggleRouteMark();
            TickMarkTamper();
            TickListening(Input.GetKey(KeyCode.L), dt);
            TickDeferredScare(dt);
            audioBed.BleedQuiet = run.PurgeEntered && (position is Point.Damper or Point.Balance);
        }

        private void ToggleRouteMark()
        {
            var (point, exit) = AimedJunction(3.25f);
            if (point == null)
            {
                Note("Face a branch at a junction to mark it.");
                return;
            }
            if (routeMarks.TryGetValue(point.Id, out var old))
            {
                old.paint.gameObject.SetActive(false);
                Destroy(old.paint.gameObject);
                routeMarks.Remove(point.Id);
                if (old.exit == exit)
                {
                    if (!markAltered && tamperMark == point.Id) tamperMark = null;
                    Note("Grease mark rubbed off.");
                    return;
                }
            }
            routeMarks.Add(point.Id, (exit, world.PaintRouteMark(transform, point.Id, exit)));
            if (!markAltered && !tamperMark.HasValue)
            {
                tamperMark = point.Id;
                markWasLeft = false;
            }
            audioBed.At("switch", player.Camera.transform.position, .23f);
            Note("Grease mark toward " + layout[exit].Mark.Substring(0, 3));
        }

        private void TickMarkTamper()
        {
            if (markAltered || !run.Enrolled || !tamperMark.HasValue || !routeMarks.TryGetValue(tamperMark.Value, out var mark)) return;
            Point junction = tamperMark.Value;
            float range = (player.Transform.position - layout[junction].Position).sqrMagnitude;
            if (range > 64) markWasLeft = true;
            if (!markWasLeft || range > 24) return;
            Point wrong = layout[junction].Exits.Find(exit => exit != mark.exit);
            mark.paint.gameObject.SetActive(false);
            Destroy(mark.paint.gameObject);
            routeMarks[junction] = (mark.exit, world.PaintRouteMark(transform, junction, wrong));
            markAltered = true;
            audioBed.At("metal2", layout[junction].Position + Vector3.up * .47f, .34f);
        }

        private void ResetListening()
        {
            listenJunction = null;
            listenCharge = listenNext = 0;
            listenText = null;
            audioBed.Listening = false;
        }

        private void TickListening(bool held, float dt)
        {
            if (!held || player.Moving || player.Climbing || radioMap || hiding)
            {
                if (audioBed.Listening) ResetListening();
                return;
            }
            var (point, exit) = AimedJunction(4.3f);
            audioBed.Listening = true;
            if (point == null)
            {
                listenJunction = null;
                listenCharge = 0;
                listenText = "LISTENING   FACE A BRANCH AT A JUNCTION";
                return;
            }
            if (listenJunction != point.Id || listenExit != exit)
            {
                listenJunction = point.Id;
                listenExit = exit;
                listenCharge = listenNext = 0;
                listenText = "LISTENING   " + layout[exit].Mark.Substring(0, 3);
            }
            listenCharge += dt;
            if (listenCharge < .62f || listenCharge < listenNext) return;
            listenNext = listenCharge + 3.5f;
            var (clip, description, loudness) = BranchSound(point.Id, exit);
            Vector3 origin = point.Position + layout.HorizontalDirection(point.Id, exit) * 4.4f + Vector3.up * .40f;
            audioBed.At(clip, origin, loudness);
            listenText = layout[exit].Mark.Substring(0, 3) + "   " + description;
        }

        private (string clip, string description, float loudness) BranchSound(Point from, Point exit)
        {
            if (layout.IsClosed(from, exit)) return ("metal2", "SHUTTER DOWN / TAKE ANOTHER BRANCH", .55f);
            if (activePursuit && layout.NextStep(from, layout.Nearest(creature.Root.position), false) == exit)
                return ("breath", "BREATHING CLOSE BY", .86f);
            if (from == Point.ExhaustSplit && run.PurgeEntered && exit == Point.Tag)
                return ("metal3", "RATTLING THROUGH THE BYPASS", .79f);
            if (from == Point.ExhaustSplit && run.PurgeEntered && exit == Point.Damper)
                return ("room", "BARELY A TRACE OF AIR", .11f);
            if (exit is Point.Interlock or Point.Damper) return ("fan", "STEADY AIR MOVEMENT", .43f);
            if (exit is Point.West or Point.Ledger or Point.Sump) return ("metal1", "SLOW SCRAPING", .61f);
            if (exit is Point.Audit or Point.East or Point.Backup) return ("metal2", "METAL TAPPING IN A REPEATING PATTERN", .47f);
            return ("outside", "MUFFLED SOUND THROUGH STEEL", .48f);
        }

        private void StartPurgeTrial()
        {
            run.PurgeEntered = true;
            world.ApplyBleed(true);
            WritePlaytest("trial", "purge entered");
            Vector3 at = layout[Point.Damper].Position;
            audioBed.At("metal3", at - Vector3.right * 4 + Vector3.up * .42f, .66f);
        }

        private bool DeferJunctionScare(int id)
        {
            if (campaign != null || crossingOverride >= 0 || deferredScare || deferredBends >= 2 || (junctionRunOffset + id) % 4 != 0)
                return false;
            deferredScare = true;
            apparitionsSeen |= 1 << id;
            return true;
        }

        private void TickDeferredScare(float dt)
        {
            if (deferredScare && layout.Bends.ContainsKey(position) && lastDeferredBend != position &&
                (player.Transform.position - layout[position].Position).sqrMagnitude < 3.2f)
            {
                lastDeferredBend = position;
                if (++deferredBends == 2)
                {
                    deferredScare = false;
                    followStepsTime = 11;
                    RecordPlaytestScare("delayed crawl");
                }
            }
            if (followStepsTime <= 0) return;
            followStepsTime -= dt;
            audioBed.FollowWithSteps(followStepsTime > 0 && player.Moving && !player.Climbing,
                player.Transform.position - player.Transform.forward * 2.35f + Vector3.up * .34f);
        }
    }
}
