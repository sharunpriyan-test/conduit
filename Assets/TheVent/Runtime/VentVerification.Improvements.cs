using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyImprovements()
        {
            Begin(true, announce: false);
            run.TrialTime = RunStory.AutoStartDelay + 1;
            TickChoicePlate(true);
            Check(disturbanceExpiry == 0, "Surge did not cover the loose plate");
            TickChoicePlate(false);
            run.TrialTime = RunStory.AutoStartDelay + 10;
            TickChoicePlate(true);
            Check(disturbanceExpiry > 0, "Crossing the plate in the quiet did not alert the mimic");

            Begin(true, announce: false);
            TestPosition(world.DetourLightZone.position, world.DetourLightZone.forward);
            TickImprovements(.55f);
            Check(!litDetour && disturbanceExpiry == 0, "The dark detour exposed the player");
            lighting.Tick(5f, player.Transform.position, player.Transform.position, 0, audioBed);
            TickImprovements(.55f);
            Check(litDetour && disturbanceExpiry > 0, "The lamp did not expose the detour");

            int priorUnlocks = unlocks;
            for (int i = 0; i < EndingReplays.Length; i++)
            {
                unlocks = 0;
                Check(!CanReplayEnding(i), "An undiscovered ending offered a replay");
                unlocks = 1 << i;
                Check(CanReplayEnding(i), "A recovered ending did not offer its replay");
                Begin(true, announce: false, endingReplay: i);
                Vector3 feet = player.Transform.position;
                Check(ending < 0 && run.Enrolled && !run.Gate &&
                    !Physics.CheckCapsule(feet + Vector3.up * .22f, feet + Vector3.up * .53f, .145f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), "Invalid decisive replay spawn " + i);
                if (i == 3)
                    Check(activePursuit && creature.Root.gameObject.activeSelf, "The mimic replay did not begin with a pursuit");
                else if (i == 5)
                {
                    Check(Surge && run.PurgeEntered, "Purge replay did not arm the hazard");
                    TestPosition(layout[Point.Balance].Position - Vector3.forward * 3, Vector3.forward);
                    TickSurvival(.1f, player.Transform.position);
                    Check(ending == 5, "Purge replay could not reach its ending");
                }
                else if (i == 9)
                {
                    Check(run.ColdEntered && coldTime >= ColdGo, "Cold replay did not start on HOLD");
                    TickSurvival(.3f, feet + Vector3.forward * .3f);
                    Check(ending == 9, "Cold replay could not reach its ending");
                }
                else
                {
                    Point station = EndingReplays[i].station;
                    Check(Stations.At(station, run).Verb != null, "Prerequisites missing for replay " + i);
                }
            }
            unlocks = priorUnlocks;
            Begin(false, announce: false);
            Check(activeEndingReplay < 0 && !run.BlackoutCleared && !run.Tape && !run.Ledger,
                "A replay or encounter leaked its prerequisites into a new run");
            Debug.Log("VENT IMPROVEMENTS VERIFIED | surge and dark detour | 13 gated decisive replays");
        }

        private void CaptureImprovements(string directory)
        {
            Begin(true, announce: false);
            player.Filter.Style = DisplayStyle.PixelArt;

            Vector3 plate = world.ChoicePanelAt;
            Vector3 at = new(plate.x, layout[Point.North].Position.y, plate.z - 2.8f);
            TestPosition(at, Vector3.forward);
            player.LookAt(plate);
            CaptureWorld(directory, "50-exhaust-route-plate");
            Begin(true, announce: false);
            TestPosition(world.DetourLightZone.position - world.DetourLightZone.forward * .37f, world.DetourLightZone.forward);
            player.LookAt(world.DetourLightZone.position - Vector3.up * 1.3f);
            TickDetourExposure(true, .47f);
            RestoreImprovementWorld();
            player.Filter.Style = DisplayStyle.PixelArt;
            CaptureWorld(directory, "51-exhaust-detour");
        }
    }
}

