using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum GrilleState { Loose, Secured, Armed, Rattling }
        private enum ReplayTrial { LooseGrille, Warning, Relief, Archive }

        private static readonly (string name, Point branch, Point approach, string objective)[] ServiceStarts =
        {
            ("Return  /  R01", Point.West, Point.Junction, "Look for the ledger at R05, the route choice at R03, or the key cache at R08."),
            ("Intake  /  I01", Point.East, Point.Junction, "Follow the riser to I02. Try Blackout at I03 or look for the record at I08."),
            ("Exhaust  /  X01", Point.North, Point.Junction, "Look for the numbered badge at X05, the purge at X07, or the archive at X09."),
            ("Service  /  S01", Point.South, Point.Split, "Find the cold drop at S02. Its lower landing leads to S03."),
            ("Condensate  /  S07", Point.SouthWest, Point.Split, "Follow the shelter marks at S08 and S11."),
        };
        private static readonly int[] EndingServiceStart = { 0, 0, 0, -1, 2, 2, 1, 1, 1, 3, 4, 2, 2 };
        private const string CutReport = "You destroy the archive. The recording lamps go dark. Deeper in the duct, a fresh set of trial lights switches on.";
        private const string SendReport = "You submit the record. The archive prints the names of the previous participants, then files your name beneath theirs.";

        private int replayRun, activeStart = -1;
        private bool archiveChoiceMade, archiveCut;
        private GrilleState grilleState;
        private float grilleShake, grilleTime;
        private bool playerOnGrille, mimicOnGrille, mimicFollowingDecoy;
        private int pendingEnding = -1;
        private float finaleTime, finaleProgress, finaleCounter;
        private int finaleBeat;
        private Vector3 finalePlace, finaleLast;

        private bool ReplayPractice(ReplayTrial trial) =>
            campaign != null && currentTrial == Trial.Replay && trialVariant == (int)trial;

        private bool ServiceStartAvailable(int index)
        {
            for (int id = 0; id < EndingServiceStart.Length; id++)
                if (EndingServiceStart[id] == index && (unlocks & (1 << id)) != 0) return true;
            return false;
        }

        private (Vector3 at, Vector3 direction) ServiceEntry(int index)
        {
            var entry = ServiceStarts[index];
            Vector3 direction = layout.HorizontalDirection(entry.approach, entry.branch);
            return (layout[entry.branch].Position - direction * 3.4f, direction);
        }

        private void ResetReplay(bool countRun, int serviceStart)
        {
            if (countRun && campaign == null && !automated)
            {
                replayRun = (replayRun + 1) % 30000;
                junctionRunOffset = (replayRun + 5) % 6;
                if (!playtestMode)
                {
                    PlayerPrefs.SetInt(SaveKey + "replayRun", replayRun);
                    PlayerPrefs.Save();
                }
            }
            activeStart = serviceStart;
            archiveChoiceMade = archiveCut = false;
            grilleState = GrilleState.Loose;
            grilleShake = grilleTime = 0;
            playerOnGrille = mimicOnGrille = mimicFollowingDecoy = false;
            pendingEnding = -1;
            RestoreReplayWorld();
        }

        private void RestoreReplayWorld()
        {
            world.SetLooseGrille(grilleState == GrilleState.Secured, grilleShake > 0 ? Mathf.Sin(grilleShake * 81) * 2 : 0);
        }

        private bool UseLooseGrille(bool secure, bool distract)
        {
            if (!secure && !distract) return false;
            if (secure)
            {
                bool latched = grilleState == GrilleState.Secured;
                grilleState = latched ? GrilleState.Loose : GrilleState.Secured;
                grilleTime = 0;
                audioBed.Switch();
                world.SetLooseGrille(!latched, 0);
                Note(latched ? "Latch released. The grille will rattle under weight." : "Grille secured. You can pass quietly.");
                WritePlaytest("grille", latched ? "released" : "secured");
            }
            else if (grilleState == GrilleState.Loose)
            {
                grilleState = GrilleState.Armed;
                grilleTime = 1.25f;
                Note("Spring cocked. Move clear before it rattles.");
                WritePlaytest("grille", "decoy armed");
            }
            return true;
        }

        private void RattleGrille(float volume)
        {
            audioBed.At("metal2", world.LooseGrillePosition + Vector3.up * .12f, volume);
            grilleShake = .36f;
        }

        private void TickGrille(float dt)
        {
            Vector3 grille = world.LooseGrillePosition;
            Vector3 at = player.Transform.position;
            bool near = (at - grille).sqrMagnitude < 3.5f;
            if (near && !hiding && !radioMap && !player.Climbing)
                UseLooseGrille(Input.GetKeyDown(KeyCode.E), Input.GetKeyDown(KeyCode.X));
            bool on = (at - grille).sqrMagnitude < .23f;
            bool mimic = activePursuit && (creature.Root.position - grille).sqrMagnitude < .40f;
            if (grilleState == GrilleState.Loose && ((on && !playerOnGrille) || (mimic && !mimicOnGrille)))
                RattleGrille(mimic ? .87f : .54f);
            if (grilleState == GrilleState.Rattling && mimic && !mimicOnGrille) RattleGrille(.94f);
            playerOnGrille = on;
            mimicOnGrille = mimic;
            if (grilleState is GrilleState.Armed or GrilleState.Rattling)
            {
                grilleTime -= dt;
                if (grilleTime <= 0)
                {
                    if (grilleState == GrilleState.Armed)
                    {
                        grilleState = GrilleState.Rattling;
                        grilleTime = 8.4f;
                        RattleGrille(.91f);
                    }
                    else grilleState = GrilleState.Loose;
                }
            }
            if (near || grilleShake > 0)
            {
                grilleShake = Mathf.Max(0, grilleShake - dt);
                world.SetLooseGrille(grilleState == GrilleState.Secured, Mathf.Sin(grilleShake * 81) * grilleShake * 7);
            }
        }

        private Vector3 MimicDestination(Vector3 playerPosition)
        {
            if (grilleState != GrilleState.Rattling || (creature.Root.position - world.LooseGrillePosition).sqrMagnitude > 26 * 26 ||
                (creature.Root.position - playerPosition).sqrMagnitude < 2.2f * 2.2f) return playerPosition;
            return world.LooseGrillePosition;
        }

        private void TickReplayEncounters(float dt)
        {
            bool story = campaign == null && run.Enrolled;
            if (story || ReplayPractice(ReplayTrial.LooseGrille)) TickGrille(dt);
        }
    }
}
