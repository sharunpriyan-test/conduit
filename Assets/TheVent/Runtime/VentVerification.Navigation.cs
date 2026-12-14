using System.IO;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyNavigationUpgrades()
        {
            StartTrial(Trial.Practice, (int)PracticeTrial.Junction);
            TickListening(true, .67f);
            Check(listenText.StartsWith("X01") && audioBed.Listening, "Junction listening did not resolve the forward branch");
            player.LookAt(layout[Point.West].Position + Vector3.up * .56f);
            TickListening(true, .67f);
            Check(listenText == "R01   SLOW SCRAPING", "Junction listening did not switch with the camera");
            TickListening(false, 0);
            Check(!audioBed.Listening && listenText == null, "Junction listening stayed engaged after release");
            ToggleRouteMark();
            var original = routeMarks[Point.Junction];
            player.Warp(layout[Point.Junction].Position + Vector3.forward * 9, 0);
            TickMarkTamper();
            player.Warp(layout[Point.Junction].Position, 0);
            TickMarkTamper();
            var changed = routeMarks[Point.Junction];
            Check(markAltered && original.exit == Point.West && changed.exit == original.exit &&
                Vector3.Distance(changed.paint.position, original.paint.position) > .5f,
                "A replaced wall arrow altered the saved map mark");
            OpenTestSession();
            Check(!changed.paint.gameObject.activeSelf, "Practice exposed a campaign arrow");
            CloseTestSession();
            Check(changed.paint.gameObject.activeSelf, "Campaign arrow did not return after practice");

            for (int index = 0; index < 3; index++)
            {
                VerifyLowPanel(index, 1);
                VerifyLowPanel(index, -1);
            }

            StartTrial(Trial.Practice, (int)PracticeTrial.LightMimic);
            Vector3 start = creature.Root.position;
            CreatureTick(.08f);
            Check(lampWaitUsed && creature.Root.position == start, "Mimic did not hesitate at a lit fixture");
            CreatureTick(2.05f);
            CreatureTick(.12f);
            Check(Vector3.Distance(start, creature.Root.position) > .02f, "Mimic did not advance when its hesitation ended");

            StartTrial(Trial.Practice, (int)PracticeTrial.BaffleMimic);
            baffleVisits = 2;
            hiding = true;
            start = creature.Root.position;
            for (int i = 0; i < 20; i++) CreatureTick(.05f);
            float retreat = Vector3.Distance(player.Transform.position, creature.Root.position);
            Check(baffleLoopUsed && retreat > Vector3.Distance(player.Transform.position, start) + .1f,
                "Mimic did not retreat after repeated baffle use");
            for (int i = 0; i < 35; i++) CreatureTick(.05f);
            Check(Vector3.Distance(player.Transform.position, creature.Root.position) < retreat && ending < 0,
                "Mimic did not return to the baffle or caught a hidden player");

            StartTrial(Trial.Practice, (int)PracticeTrial.Purge);
            Check(BranchSound(Point.ExhaustSplit, Point.Tag).clip != "metal3", "Bypass rattle started before the purge trial");
            Operate(Point.Damper);
            position = Point.Damper;
            TickNavigation(0);
            Check(audioBed.BleedQuiet && BranchSound(Point.ExhaustSplit, Point.Tag).clip == "metal3" &&
                BranchSound(Point.ExhaustSplit, Point.Damper).description == "BARELY A TRACE OF AIR", "Purge entry did not redirect the junction audio");

            StartTrial(Trial.Practice, (int)PracticeTrial.Quiet);
            DuctBend bend = layout.Bends[Point.South];
            TestPosition(bend.At(.5f), bend.Inward);
            position = Point.South;
            TickDeferredScare(.1f);
            Check(deferredBends == 2 && followStepsTime > 0 && !audioBed.ShadowStepsAudible,
                "Quiet scare did not wait for a second bend or played while stationary");

            VerifyEvidenceAndPlaytest();
            Debug.Log("VENT NAVIGATION VERIFIED | directional listening, tampered marks, 3 two-way low panels, ceiling light and baffle behavior, damper, delayed footsteps, evidence and isolated playtest logging");
        }

        private void VerifyLowPanel(int index, int direction)
        {
            var (center, heading) = world.TightSection(index);
            Vector3 travel = heading * direction;
            player.Warp(center - travel * 2.65f, 0);
            for (int step = 0; step < 65; step++) player.Crawl(travel * .036f, .032f);
            Check(Vector3.Dot(player.Transform.position - center, travel) < -1.2f, "Normal crawl passed a low panel");
            player.TryPosture(true);
            for (int step = 0; step < 32; step++) player.Crawl(travel * .036f, .032f);
            float inside = Vector3.Dot(player.Transform.position - center, travel);
            Check(inside > -.95f && inside < .45f && !player.TryPosture(false) && player.Low,
                "Low posture was blocked or could rise into the panel");
            for (int step = 0; step < 85; step++) player.Crawl(travel * .036f, .032f);
            Check(Vector3.Dot(player.Transform.position - center, travel) > 1.7f && player.TryPosture(false),
                "Player could not clear the low panel");
        }

        private void VerifyEvidenceAndPlaytest()
        {
            Check(EndingEvidence.Length == RunStory.Endings.Length && RelatedEnding.Length == RunStory.Endings.Length,
                "The evidence file must cover every ending");
            Begin(true, false);
            using var log = new StringWriter();
            playtestLog = log;
            playtestClue = playtestScare = false;
            int savedEvidence = PlayerPrefs.GetInt(SaveKey + "caseEvidence");
            int savedEndings = PlayerPrefs.GetInt(SaveKey + "endings");
            bool previousMode = playtestMode;
            bool previousAutomation = automated;
            playtestMode = true;
            automated = false;
            try
            {
                Check(EvidenceNames.Length == 7 && EvidenceText.Length == 7 && EvidencePhotos.Length == 7 &&
                EvidenceLocations.Length == 7 && ClueBit(Clue.BadgeMatch) == 32 && ClueBit(Clue.Sent) == 512,
                "Evidence slots do not preserve saved progress");
            Operate(Point.Tag);
                Operate(Point.Tape);
                Check(HasClue(Clue.Badge) && HasClue(Clue.BadgeMatch), "The record and badge did not match");
                RecordPlaytestScare("test crossing");
                WritePlaytest("hint", "X09");
                int count = endingRuns[1];
                Finish(1);
                Check(endingRuns[1] == Mathf.Min(9999, count + 1), "Ending does not retain a repeat count");
                int suggestion = SuggestedEnding(1);
                Check((suggestion >= 0 && (unlocks & (1 << suggestion)) == 0) || EndingCount == endingRuns.Length,
                    "Repeat ending did not suggest an undiscovered route");
                string csv = log.ToString();
                Check(csv.Contains(",first_clue,") && csv.Contains(",first_scare,") && csv.Contains(",hint,") && csv.Contains(",ending,"),
                    "Playtest log is missing clue, scare, hint or ending events");
                Check(savedEvidence == PlayerPrefs.GetInt(SaveKey + "caseEvidence") &&
                    savedEndings == PlayerPrefs.GetInt(SaveKey + "endings"), "Playtest changed campaign preferences");
            }
            finally
            {
                ClosePlaytestLog("verification complete");
                playtestMode = previousMode;
                automated = previousAutomation;
            }
        }
    }
}
