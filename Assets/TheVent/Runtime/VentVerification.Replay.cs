using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyReplayUpgrades()
        {
            Begin(true, false);
            TestPosition(world.LooseGrillePosition - Vector3.right * .29f, Vector3.right);
            player.LookAt(world.LooseGrillePosition);
            hauntDelay = 0;
            previousHaunts = 0;
            TickHaunts(.05f);
            Check(haunt == Haunt.Grab, "Loose intake grille did not trigger the wrist grab");
            StopHaunt();
            Vector3 main = layout[Point.Junction].Position;
            Begin(true, false);
            Vector3 grille = world.LooseGrillePosition;
            TestPosition(grille - Vector3.right * 1.3f, Vector3.right);
            UseLooseGrille(true, false);
            TestPosition(grille, Vector3.right);
            TickGrille(.04f);
            Check(grilleState == GrilleState.Secured && grilleShake == 0, "Secured floor grille rattled under the player");
            UseLooseGrille(true, false);
            TestPosition(grille - Vector3.right * 1.3f, Vector3.right);
            TickGrille(.05f);
            TestPosition(grille, Vector3.right);
            TickGrille(.06f);
            Check(grilleShake > 0, "An unsecured grille did not rattle under the player");
            UseLooseGrille(false, true);
            TestPosition(main - Vector3.forward * 4, Vector3.forward);
            TestChase(main - Vector3.forward * 9);
            TickGrille(1.3f);
            CreatureTick(.10f);
            Check(grilleState == GrilleState.Rattling && mimicFollowingDecoy && MimicDestination(player.Transform.position) == grille,
                "An armed grille did not redirect the pursuing mimic");
            TickGrille(9f);
            CreatureTick(.10f);
            Check(!mimicFollowingDecoy, "The mimic kept following an expired grille decoy");

            Begin(true, false);
            TestPosition(layout[Point.Relief].Position - Vector3.forward, Vector3.forward);
            BeginFinale(4);
            for (int step = 1; step <= 4; step++)
            {
                TestPosition(layout[Point.Relief].Position - Vector3.forward * (1 + step * .5f), Vector3.forward);
                AdvanceFinale(.72f, false, false, false);
            }
            Check(ending == 4 && finaleBeat >= 3, "The louver did not respond to each move away");

            Begin(true, false);
            TestPosition(layout[Point.Aerial].Position - Vector3.forward, Vector3.forward);
            BeginFinale(6);
            audioBed.Tick(.1f, false, 0);
            AdvanceFinale(2.75f, false, false, false);
            audioBed.Tick(.1f, false, 0);
            Check(ending < 0, "The inspection slit resolved before the scene finished");
            CompleteFinaleForVerification();
            Check(ending == 6 && finaleProgress >= 1, "Holding the slit open did not resolve the scene");

            Begin(true, false);
            BeginFinale(8);
            CompleteFinaleForVerification();
            Check(ending == 8 && HasClue(Clue.Statement), "Holding the input did not copy the trial record");

            foreach (bool cut in new[] { false, true })
            {
                Begin(true, false);
                BeginFinale(11);
                AdvanceFinale(.016f, false, cut, !cut);
                Check(ending == 11 && archiveCut == cut && HasClue(cut ? Clue.Cut : Clue.Sent), "Archive choice did not resolve or save its evidence");
            }

            int savedUnlocks = unlocks;
            unlocks = 0;
            for (int index = 0; index < ServiceStarts.Length; index++)
            {
                Check(!ServiceStartAvailable(index), "An untouched campaign can skip to a locked branch");
                unlocks |= 1 << System.Array.IndexOf(EndingServiceStart, index);
                Check(ServiceStartAvailable(index), "Finishing a branch did not unlock its shortcut");
                Begin(true, false, index);
                Vector3 at = player.Transform.position;
                Check(activeStart == index && run.Enrolled && !run.Ledger && !run.BlackoutCleared && !run.Tape && !run.Gate &&
                    !Physics.CheckCapsule(at + Vector3.up * .22f, at + Vector3.up * .53f, .145f, Physics.DefaultRaycastLayers),
                    "Shortcut did not start a fresh run at a safe duct landing");
            }
            unlocks = savedUnlocks;
            Debug.Log("VENT REPLAY VERIFIED | intake grab, grille latch and mimic diversion, playable endings, archive choice, five gated starts");
        }

        private void CompleteFinaleForVerification()
        {
            for (int frame = 0; frame < 160 && pendingEnding >= 0; frame++)
            {
                AdvanceFinale(.10f, true, false, true);
                audioBed.Tick(.10f, run.FanRunning, 0);
            }
        }

        private float ShortestReferenceCompletion(float fullRouteSeconds, Point[][] routes)
        {
            int[] startsForRoute = { 0, 0, 0, 2, 2, 2, 1, 1, 1, 3, 4, 0, 0 };
            var secondsSaved = new float[ServiceStarts.Length];
            var unlockMasks = new int[ServiceStarts.Length];
            for (int i = 0; i < ServiceStarts.Length; i++)
            {
                secondsSaved[i] = (layout.Distance(Point.Junction, ServiceStarts[i].branch) - 3.4f) / RunStory.CrawlSpeed;
                for (int id = 0; id < EndingServiceStart.Length; id++)
                    if (EndingServiceStart[id] == i) unlockMasks[i] |= 1 << id;
            }
            var savings = new float[1 << routes.Length];
            for (int seen = 0; seen < savings.Length; seen++)
            for (int id = 0; id < routes.Length; id++)
            {
                int bit = 1 << id;
                if ((seen & bit) != 0) continue;
                int start = startsForRoute[id];
                float shortcut = (seen & unlockMasks[start]) == 0 ? 0 : secondsSaved[start];
                savings[seen | bit] = Mathf.Max(savings[seen | bit], savings[seen] + shortcut);
            }
            return fullRouteSeconds - savings[savings.Length - 1];
        }
    }
}
