using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private static readonly (Point station, string hint)[] EndingReplays =
        {
            (Point.Hatch, "Release the escape ladder at A00. Back away when you hear the rungs."),
            (Point.DeadChannel, "The silent route is selected. Hold E to inspect the dead end at R04."),
            (Point.Booth, "The ledger is ready. Inspect the mirror at R06."),
            (Point.North, "The mimic is behind you. Turn around, or make for the baffle to escape."),
            (Point.Relief, "The badge is ready. Inspect the louver at X06, then back away."),
            (Point.Balance, "Purge is active. Enter the final 5 m during a surge to see this outcome."),
            (Point.Aerial, "Blackout cleared. Open the inspection slit."),
            (Point.Shunt, "The exit arrow points to I06. Try opening the grille."),
            (Point.Recorder, "Record 04 is ready. Hold E to copy it."),
            (Point.Freezer, "Cold Run is on HOLD. Move before it turns to GO to see this outcome."),
            (Point.Pocket, "The shelter marks are recorded. Hold E for eight seconds at S06."),
            (Point.Audit, "All three records are ready. Try the other choice at X09."),
            (Point.Interlock, "Hold E at X03 to open the final gate. The fan is already running.")
        };

        private const float PurgePeriod = 18f, PurgeDuration = 7f;
        private int activeEndingReplay = -1;
        private float plateBounce, lampExposure;
        private bool onChoicePlate, litDetour;
        private float disturbanceDelay, disturbanceExpiry;
        private Vector3 disturbanceOrigin;
        private bool Surge => run.FanRunning && (run.TrialTime - RunStory.AutoStartDelay) % PurgePeriod < PurgeDuration;

        private bool CanReplayEnding(int id) => id >= 0 && id < EndingReplays.Length && (unlocks & (1 << id)) != 0;

        private (Vector3 at, Vector3 heading) PrepareEndingReplay(int id)
        {
            run.TrialTime = RunStory.AutoStartDelay + 2;
            switch (id)
            {
                case 0: run.Key = true; break;
                case 1: run.ContestantTag = run.SilentRoute = true; break;
                case 2: run.Ledger = true; break;
                case 3: return (layout[Point.North].Position - Vector3.forward * 3, Vector3.forward);
                case 4: run.Tag = true; break;
                case 5:
                    run.PurgeEntered = true;
                    world.ApplyBleed(true);
                    return (layout[Point.Balance].Position - Vector3.forward * 5.6f, Vector3.forward);
                case 6: run.BlackoutCleared = true; break;
                case 7: run.BlackoutCleared = run.ExitArrow = true; break;
                case 8: run.Tape = true; break;
                case 9:
                    run.ColdEntered = true;
                    coldTime = ColdGo + .1f;
                    return (layout[Point.Freezer].Position + Vector3.forward * 6f, Vector3.back);
                case 10: run.CondensateMark = run.ShelterMark = true; break;
                case 11: run.Ledger = run.Tape = run.Tag = true; break;
                case 12: run.Ledger = run.BlackoutCleared = true; break;
            }
            return world.ReplayStation(EndingReplays[id].station);
        }

        private void StartPursuit(Vector3 spawn)
        {
            activePursuit = true;
            ResetMimicTactics();
            Vector3 toward = player.Transform.position - spawn;
            creature.Root.SetPositionAndRotation(spawn, Quaternion.LookRotation(toward));
            creature.Restart();
            creature.Root.gameObject.SetActive(true);
            creatureGoal = layout.Nearest(spawn);
            unsafeTime = quietTime = 0;
            audioBed.At("approach", spawn + Vector3.up * .35f, .85f);
        }

        private void ResetImprovements()
        {
            plateBounce = lampExposure = 0;
            onChoicePlate = litDetour = false;
            disturbanceDelay = disturbanceExpiry = 0;
            RestoreImprovementWorld();
            audioBed.SetDuctLoop(null, Vector3.zero, 0);
        }

        private void RestoreImprovementWorld()
        {
            world.SetExhaustEvent(run.FanRunning, Surge, elapsed, 0);
        }

        private void TickChoicePlate(bool crossing)
        {
            if (crossing && !onChoicePlate)
            {
                plateBounce = .52f;
                bool masked = Surge;
                audioBed.At("metal0", world.ChoicePanelAt, masked ? .20f : .89f);
                if (!masked)
                {
                    ScheduleDisturbance(world.ChoicePanelAt, 2.3f);
                    Note("The loose plate rang down the duct.");
                }
                WritePlaytest("exhaust_plate", masked ? "masked" : "audible");
            }
            onChoicePlate = crossing;
        }

        private void TickDetourExposure(bool exposed, float dt)
        {
            lampExposure = exposed ? lampExposure + dt : 0;
            if (!litDetour && lampExposure > .45f)
            {
                litDetour = true;
                Vector3 behind = world.DetourLightZone.position - world.DetourLightZone.forward * 3 + Vector3.up * .4f;
                audioBed.At("crawl2", behind, .76f);
                ScheduleDisturbance(world.DetourLightZone.position, 3.6f);
                Note("A scrape behind you. Get out of the light.");
                RecordPlaytestScare("lit archive detour");
            }
        }

        private void ScheduleDisturbance(Vector3 origin, float delay)
        {
            if (activePursuit || run.Gate) return;
            disturbanceOrigin = origin;
            disturbanceDelay = delay;
            disturbanceExpiry = delay + 6f;
        }

        private void TickDisturbance(float dt)
        {
            if (disturbanceExpiry <= 0 || ordeal != Ordeal.None || haunt != Haunt.None) return;
            if (activePursuit || run.Gate)
            {
                disturbanceExpiry = 0;
                return;
            }
            disturbanceExpiry -= dt;
            disturbanceDelay -= dt;
            if (disturbanceDelay > 0 || hiding || player.Climbing ||
                (player.Transform.position - disturbanceOrigin).sqrMagnitude > 16 * 16) return;
            Vector3 spawn = InSameCorridor(8.2f, true);
            if (spawn == Vector3.zero) spawn = InSameCorridor(10.5f, false);
            if (spawn == Vector3.zero) return;
            disturbanceExpiry = 0;
            StartPursuit(spawn);
        }

        private void TickImprovements(float dt)
        {
            bool story = campaign == null || currentTrial == Trial.Improvements;
            if (!story && ordeal == Ordeal.None)
            {
                TickDisturbance(dt);
                return;
            }

            Vector3 at = player.Transform.position;
            Vector3 panel = world.ChoicePanelAt;
            bool nearPanel = (at - panel).sqrMagnitude < 70;
            if (run.Enrolled)
            {
                bool crossing = !hiding && nearPanel && Mathf.Abs(at.z - panel.z) < .80f && Mathf.Abs(at.x - panel.x) < .60f;
                TickChoicePlate(crossing);
                Vector3 local = world.DetourLightZone.InverseTransformPoint(at);
                TickDetourExposure(!hiding && lighting.DetourLit && Mathf.Abs(local.z) < 1.20f &&
                    Mathf.Abs(local.x) < .65f && Mathf.Abs(local.y) < .60f, dt);
            }
            plateBounce = Mathf.Max(0, plateBounce - dt);
            world.SetExhaustEvent(run.FanRunning, Surge, elapsed, reducedMotion ? 0 : Mathf.Sin(plateBounce * 53) * plateBounce * 3);

            Vector3 blackout = layout[Point.Backup].Position;
            if (openingTrail && elapsed > 1 && elapsed < 8)
                audioBed.SetDuctLoop("watcher_scrape", at + Vector3.forward * 4, .43f);
            else if (ordeal == Ordeal.Silence && previousSignal == 1)
                audioBed.SetDuctLoop("purge", at + Vector3.up * .71f, .92f);
            else if (ordeal == Ordeal.Flood)
                audioBed.SetDuctLoop("runoff", at, .76f);
            else if (!run.BlackoutCleared && run.Enrolled && (at - blackout).sqrMagnitude < 24)
                audioBed.SetDuctLoop("watcher_scrape", blackout + Vector3.forward * 3 + Vector3.up * .35f, .43f);
            else if (nearPanel && Surge)
                audioBed.SetDuctLoop("purge", panel + Vector3.forward * 2, .57f);
            else
                audioBed.SetDuctLoop(null, Vector3.zero, 0);
            TickDisturbance(dt);
        }

        private (string, ControlIcon) ImprovementHint()
        {
            Vector3 at = player.Transform.position;
            if (!run.Enrolled) return (null, ControlIcon.None);
            if ((at - layout[Point.North].Position).sqrMagnitude < 19)
                return ("X02 SHORT / LOOSE PLATE     X09 DETOUR / KEEP DARK", ControlIcon.None);
            if ((at - world.ChoicePanelAt).sqrMagnitude < 33)
                return (Surge ? "FAN SURGE / PLATE NOISE MASKED" : "LOOSE PLATE / WAIT FOR THE FAN SURGE", ControlIcon.None);
            if ((at - world.DetourLightZone.position).sqrMagnitude < 13)
                return (lighting.DetourLit ? "DETOUR / WAIT FOR THE LIGHT TO CUT OUT" : "DETOUR / CROSS IN THE DARK", ControlIcon.None);
            return (null, ControlIcon.None);
        }

        private void StartImprovementTrial(int variant)
        {
            run.TrialTime = RunStory.AutoStartDelay + 2;
            switch (variant)
            {
                case 1:
                    TestPosition(layout[Point.North].Position - Vector3.forward * 1.5f, Vector3.forward);
                    Jot("Straight to X02 has a loose plate. Cross X09 when the light goes out. Check the airflow ribbon before choosing.");
                    break;
                case 2:
                    var (at, facing) = world.ReplayStation(Point.Backup);
                    TestPosition(at, facing);
                    Jot("Hold E to start Blackout. Map locks for six seconds. Stay still.");
                    break;
            }
        }
    }
}

