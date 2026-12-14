using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private const float BlackoutDuration = 6f;
        private const float ColdGo = 7f, ColdCycle = 11f, ColdWarning = 1f;
        private bool blackoutActive, coldLane, purgeLane;
        private float blackoutTime, coldTime, coldMovement;
        private int coldSignal;
        private Vector3 blackoutAnchor;

        private void ResetSurvival()
        {
            blackoutActive = coldLane = purgeLane = false;
            blackoutTime = coldTime = coldMovement = 0;
            coldSignal = -1;
        }

        private void StartBlackout()
        {
            action=default;
            blackoutActive = true;
            blackoutTime = 0;
            SetBlackoutLighting(true);
            blackoutAnchor = player.Transform.position;
            Jot("Blackout. Map locked. Stay still until the signal.");
        }

        private void TickSurvival(float dt, Vector3 beforeMove)
        {
            Vector3 at = player.Transform.position;
            if (blackoutActive) TickBlackout(dt, at);
            if (run.ColdEntered && !run.ColdCleared && TickColdRun(dt, at, beforeMove)) return;
            if (run.PurgeEntered && run.FanRunning) TickPurge(at);
        }

        private void TickBlackout(float dt, Vector3 at)
        {
            if ((at - blackoutAnchor).sqrMagnitude > .12f * .12f)
            {
                blackoutActive = false;
                SetBlackoutLighting(false);
                audioBed.At("metal2", at + Vector3.forward * 3, .8f);
                ScheduleDisturbance(at, 2.15f);
                Jot("Blackout failed. It heard you. Check in again when the passage is clear.");
                WritePlaytest("trial", "blackout failed");
                return;
            }
            blackoutTime += dt;
            if (blackoutTime < BlackoutDuration) return;
            blackoutActive = false;
            SetBlackoutLighting(false);
            run.BlackoutCleared = true;
            Jot("Blackout cleared. Try the inspection slit at I04 or follow the arrow at I05.");
            WritePlaytest("trial", "blackout cleared");
        }

        private void SetBlackoutLighting(bool active)
        {
            lighting.Blackout = active;
            lighting.Refresh(player.Transform.position);
        }

        private bool TickColdRun(float dt, Vector3 at, Vector3 beforeMove)
        {
            Vector3 start = layout[Point.Isolation].Position;
            Vector3 shelter = layout[Point.Freezer].Position;
            coldLane = Mathf.Abs(at.x - start.x) < .85f && Mathf.Abs(at.y - start.y) < .65f && at.z < start.z + 1.6f;
            if (!coldLane)
            {
                coldTime = coldMovement = 0;
                coldSignal = -1;
                return false;
            }

            coldTime += dt;
            float phase = coldTime % ColdCycle;
            int signal = phase < ColdGo - ColdWarning ? 0 : phase < ColdGo ? 1 : 2;
            if (signal != coldSignal)
            {
                coldSignal = signal;
                coldMovement = 0;
                audioBed.At(signal == 2 ? "metal1" : "switch", at + Vector3.back * 2, .8f);
            }
            if (signal == 2)
            {
                coldMovement += Vector3.Distance(at, beforeMove);
                if (coldMovement > .17f)
                {
                    Finish(9);
                    WritePlaytest("trial", "cold run failed");
                    return true;
                }
            }
            if (at.z > shelter.z + .95f) return false;
            run.ColdCleared = true;
            coldLane = false;
            audioBed.Switch();
            Jot("Cold Run cleared. You can crawl back on any signal.");
            WritePlaytest("trial", "cold run cleared");
            return false;
        }

        private void TickPurge(Vector3 at)
        {
            Vector3 lane = layout[Point.Damper].Position;
            Vector3 shelter = layout[Point.Balance].Position;
            purgeLane = Mathf.Abs(at.x - lane.x) < .9f && Mathf.Abs(at.y - lane.y) < .65f && at.z > lane.z + 1.4f;
            if (!purgeLane) return;
            if (at.z >= shelter.z - .9f)
            {
                purgeLane=false;
                if (!run.PurgeCleared)
                {
                    run.PurgeCleared = true;
                    audioBed.Switch();
                    Jot("Purge cleared. Wait for a lull before crawling back.");
                    WritePlaytest("trial", "purge cleared");
                }
                return;
            }
            if (at.z < shelter.z - 5f || !Surge) return;
            Finish(5);
            WritePlaytest("trial", "purge failed");
        }

        private void DrawSurvivalStatus(Rect bounds)
        {
            string text;
            bool danger = false;
            if (laneHint != null)
            {
                text = laneHint;
                danger = laneDanger;
            }
            else if (blackoutActive)
                text = $"BLACKOUT  /  STAY STILL  {Mathf.CeilToInt(BlackoutDuration - blackoutTime)}";
            else if (coldLane)
            {
                danger = coldSignal == 2;
                text = coldSignal switch { 2 => "COLD RUN  /  HOLD STILL", 1 => "COLD RUN  /  PREPARE TO STOP", _ => "COLD RUN  /  GO" };
            }
            else if (purgeLane)
            {
                danger = Surge;
                float phase = (run.TrialTime - RunStory.AutoStartDelay) % PurgePeriod;
                int seconds = Mathf.CeilToInt((Surge ? PurgeDuration : PurgePeriod) - phase);
                text = Surge ? $"PURGE  /  WAIT  {seconds}" : $"PURGE  /  LULL  {seconds}";
            }
            else return;

            int split=text.IndexOf('/');
            string cue=split<0?text:text.Substring(split+1).Trim();
            string trial=split<0?"":text.Substring(0,split).Trim();
            if(trial=="FLOOD")trial="THE FLOOD";
            if(cue=="REACH V03")cue="Reach V03";
            Print(R(bounds.x,bounds.y,bounds.width,36),trial,23,Alert,Letter.Code,TextAnchor.MiddleCenter);
            Print(R(bounds.x,bounds.y+35,bounds.width,89),cue,74,danger?new Color(1,.84f,.82f):Ice,Letter.Display,TextAnchor.MiddleCenter);
        }
    }
}
