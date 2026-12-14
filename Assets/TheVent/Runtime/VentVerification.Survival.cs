using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void ClearBlackoutForVerification()
        {
            Vector3 at = layout[Point.Backup].Position;
            TestPosition(at, Vector3.forward);
            Operate(Point.Backup);
            Check(blackoutActive && !run.BlackoutCleared && lighting.Blackout && !lighting.IsLit(at), "Blackout did not cut power at check-in");
            TickSurvival(BlackoutDuration - .25f, at);
            Check(blackoutActive && !run.BlackoutCleared, "Blackout cleared before six seconds");
            TickSurvival(.3f, at);
            Check(run.BlackoutCleared && !blackoutActive && !lighting.Blackout, "Blackout did not award clearance and restore power");
        }

        private void VerifySurvivalTrials()
        {
            Begin(true, announce: false);
            Vector3 intake = layout[Point.Backup].Position;
            TestPosition(intake, Vector3.forward);
            Operate(Point.Backup);
            Check(blackoutActive && lighting.Blackout && !lighting.IsLit(intake), "I03 remained lit during Blackout");
            TestPosition(intake + Vector3.forward * .2f, Vector3.forward);
            TickSurvival(.2f, intake);
            Check(!blackoutActive && !run.BlackoutCleared && disturbanceExpiry > 0, "Movement did not fail Blackout and attract the creature");
            ClearBlackoutForVerification();

            Begin(true, announce: false);
            Vector3 cold = layout[Point.Isolation].Position;
            Vector3 coldShelter = layout[Point.Freezer].Position;
            TestPosition(cold, Vector3.back);
            Operate(Point.Isolation);
            TestPosition(cold + Vector3.back * 5, Vector3.back);
            TickSurvival(5, cold);
            Check(coldSignal == 0 && ending < 0, "Cold Run punished movement on GO");
            TickSurvival(2.5f, player.Transform.position);
            Check(coldSignal == 2 && ending < 0, "Cold Run did not allow a stationary HOLD");
            TickSurvival(.2f, player.Transform.position + Vector3.forward * .2f);
            Check(ending == 9, "Cold Run failed to eliminate movement on HOLD");

            Begin(true, announce: false);
            TestPosition(cold, Vector3.back);
            Operate(Point.Isolation);
            TickSurvival(ColdGo + .2f, cold);
            TickSurvival(ColdCycle - ColdGo, cold);
            TestPosition(coldShelter + Vector3.forward * .5f, Vector3.back);
            TickSurvival(.1f, coldShelter + Vector3.forward * .6f);
            Check(run.ColdCleared && ending < 0, "Cold Run failed to recognize the shelter");

            Begin(true, announce: false);
            run.TrialTime = RunStory.AutoStartDelay + PurgeDuration + 1;
            Operate(Point.Damper);
            Vector3 purge = layout[Point.Balance].Position;
            TestPosition(purge - Vector3.forward * 4, Vector3.forward);
            TickSurvival(.1f, player.Transform.position);
            Check(purgeLane && ending < 0, "Purge harmed the player during a lull");
            TestPosition(purge - Vector3.forward * .5f, Vector3.forward);
            TickSurvival(.1f, player.Transform.position);
            Check(run.PurgeCleared && !purgeLane && !SurveyBlocked, "X08 shelter did not release the survey lock");
            OpenSurveyMap();
            Check(radioMap,"X08 shelter map unavailable");
            CloseSurveyMap();
            run.TrialTime = RunStory.AutoStartDelay + 1;
            TestPosition(purge - Vector3.forward * 5.5f, Vector3.forward);
            TickSurvival(.1f, player.Transform.position);
            Check(ending < 0, "Purge reached outside the marked danger zone");
            TestPosition(purge - Vector3.forward * 4, Vector3.forward);
            TickSurvival(.1f, player.Transform.position);
            Check(ending == 5, "Purge failed to eliminate the player in the danger zone");
            Check(Resources.LoadAll("Vent/Tools").Length == 0, "Repair tool assets still ship in Resources");
            Debug.Log("VENT SURVIVAL VERIFIED | registration, Blackout clearance and failure, Cold Run signals, purge timing and shelters");
        }
    }
}
