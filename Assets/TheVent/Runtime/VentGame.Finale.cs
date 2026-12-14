using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private const float SlitLimit=13f, CopyLimit=13.5f;
        private float FinaleRemaining => Mathf.Max(0,(pendingEnding==6?SlitLimit:CopyLimit)-finaleTime);

        private void BeginFinale(int id)
        {
            pendingEnding = id;
            finaleTime = finaleProgress = finaleCounter = 0;
            finaleBeat = 0;
            finalePlace = finaleLast = player.Transform.position;
            activePursuit = hiding = false;
            CloseSurveyMap();
            playerOnGrille = false;
            creature.Root.gameObject.SetActive(false);
            ghost.Root.gameObject.SetActive(false);
            HideHorrorProps();
            ResetListening();
            audioBed.FollowWithSteps(false, Vector3.zero);
            audioBed.SetDuctLoop(null, Vector3.zero, 0);
            audioBed.Clear();
            action = default;
            switch (id)
            {
                case 0:
                    audioBed.At("switch", layout[Point.Hatch].Position + Vector3.up * .50f, .88f);
                    Jot("The ladder drops into the shaft. Back away.");
                    break;
                case 4:
                    Jot("Something is under the louver. Back away. Something moves with you.");
                    break;
                case 6:
                    Jot("Hold E to keep the slit open. It closes automatically after 13 seconds.");
                    break;
                case 8:
                    Jot("Hold E before time runs out to save a copy. The ending is recorded either way.");
                    break;
                case 11:
                    Jot("Choose whether to destroy the trial record or file it.");
                    break;
            }
            WritePlaytest("finale_entered", RunStory.Endings[id].Title);
        }

        private void TickFinale(float dt)
        {
            if (pendingEnding is 0 or 4) player.Update(dt, sensitivity, false, audioBed, reducedMotion);
            AdvanceFinale(dt, Input.GetKey(KeyCode.E), Input.GetKeyDown(KeyCode.Y), Input.GetKeyDown(KeyCode.N));
        }

        private void AdvanceFinale(float dt, bool hold, bool cut, bool send)
        {
            finaleTime += dt;
            if (pendingEnding == 0) world.MoveBreach(0, Ease(.08f, .91f, finaleTime));
            switch (pendingEnding)
            {
                case 0:
                    if (finaleBeat == 0 && finaleTime > 1.05f)
                    {
                        finaleBeat = 1;
                        audioBed.At("metal2", layout[Point.Hatch].Position - Vector3.forward * .65f + Vector3.up * .46f, .80f);
                        Note("Something is climbing up.");
                    }
                    if ((finaleBeat == 1 && (player.Transform.position - finalePlace).sqrMagnitude > 1.9f) || finaleTime > 7.5f)
                        ResolveFinale();
                    break;
                case 4:
                    finaleCounter += Vector3.Distance(finaleLast, player.Transform.position);
                    finaleLast = player.Transform.position;
                    if (finaleCounter > .41f)
                    {
                        finaleCounter = 0;
                        finaleBeat++;
                        audioBed.At("crawl2", player.Transform.position - Vector3.up * .74f, .82f);
                    }
                    if ((finaleTime > 2.2f && finaleBeat >= 3) || finaleTime > 9)
                        ResolveFinale();
                    break;
                case 6:
                    if (finaleBeat == 0 && finaleTime >= 2.65f)
                    {
                        finaleBeat = 1;
                        audioBed.At("metal2", finalePlace + Vector3.up * .4f, .62f);
                    }
                    if (hold) finaleProgress += dt / 1.7f;
                    if ((finaleProgress >= 1 && finaleBeat == 1) || finaleTime >= SlitLimit) ResolveFinale();
                    break;
                case 8:
                    if (hold) finaleProgress += dt / 1.45f;
                    if (finaleProgress >= 1 || finaleTime >= CopyLimit)
                    {
                        if (finaleProgress >= 1) CollectClue(Clue.Statement);
                        ResolveFinale();
                    }
                    break;
                case 11:
                    if (!cut && !send) return;
                    archiveChoiceMade = true;
                    archiveCut = cut;
                    CollectClue(cut ? Clue.Cut : Clue.Sent);
                    WritePlaytest("archive_choice", cut ? "record destroyed" : "record filed");
                    ResolveFinale();
                    break;
            }
        }

        private void EndingSound(float previousTime)
        {
            Vector3 at = player.Transform.position + Vector3.up * .45f;
            Vector3 heading = player.Transform.forward;
            if (previousTime < .59f && sceneTime >= .59f)
            {
                switch (ending)
                {
                    case 0: audioBed.At("switch", at + heading * 1.6f, .71f); break;
                    case 1: audioBed.At("breath", at - heading * .43f, .72f); break;
                    case 2: audioBed.At("metal1", at + heading * 3.6f, .67f); break;
                    case 5: audioBed.At("metal3", at + Vector3.up * .31f, .72f); break;
                    case 7: audioBed.At("crawl4", at + heading * 1.94f, .71f); break;
                    case 8: audioBed.At("switch", at + player.Transform.right * .56f, .42f); break;
                    case 9: audioBed.At("crawl0", at + heading * .76f, .64f); break;
                    case 10: audioBed.At("breath", at - heading * .82f, .81f); break;
                }
            }
            if (ending == 9 && previousTime < 1.22f && sceneTime >= 1.22f)
                audioBed.At("crawl1", at + heading * .72f, .53f);
        }

        private void ResolveFinale()
        {
            int result = pendingEnding;
            pendingEnding = -1;
            Finish(result);
        }

        private string FinalePrompt() => pendingEnding switch
        {
            0 => "BACK AWAY FROM THE EDGE",
            4 => "BACK AWAY FROM THE LOUVER",
            6 => finaleProgress < 1 ? "Hold to keep the slit open" : "SLIT OPEN",
            8 => finaleProgress < 1 ? "Hold to copy the record" : "RECORD COPIED",
            11 => "ARCHIVE CHOICE",
            _ => null
        };
    }
}
