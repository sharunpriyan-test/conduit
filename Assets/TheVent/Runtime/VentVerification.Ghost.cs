using System;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyGhostMotion()
        {
            Check(adaMotion.Clips.Length == 139, "Missing unique source animations");
            int movingClips = 0;
            var start = new Vector3[AdaMotionLibrary.JointCount];
            foreach (var clip in adaMotion.Clips)
            {
                adaMotion.Sample(clip, 0, start);
                float movement = 0;
                foreach (float time in new[] { .23f, .47f, .81f, 1f })
                {
                    SampleAda(clip, time, 2.65f, 3.35f);
                    for (int i = 0; i < ghostJoints.Length; i++)
                        movement = Mathf.Max(movement, (ghostJoints[i] - start[i]).sqrMagnitude);
                    Check((ghostJoints[4] - ghostJoints[0]).sqrMagnitude > .028f &&
                        ghostJoints[5].sqrMagnitude > .7f && ghostJoints[6].sqrMagnitude > .7f,
                        "Invalid Ada joint pose in " + clip.Name);
                }
                if (movement > .001f) movingClips++;
            }
            Check(movingClips > 110, "Retargeted library lost animation keys");
            var crawl = adaMotion.Find("Crawl_Forward");
            SampleAda(crawl, .15f, .96f, .66f);
            Transform arm = ghost.Root.Find("Extended joint");
            Vector3 initial = arm.localPosition;
            SampleAda(crawl, .56f, .96f, .66f);
            Check((arm.localPosition - initial).sqrMagnitude > .0014f &&
                ghostJoints[4].z > ghostJoints[0].z + .25f && ghost.Root.Find("Skull") != null &&
                ghost.Root.Find("Blank badge clip") != null, "Imported crawl does not move Ada's original model down the duct");

            Begin(true, announce: false);
            TestJunction(Point.Junction, Point.Split);
            crossingOverride = 0;
            TickApparitions(.025f);
            Check(ghost.Root.gameObject.activeSelf && apparitionMotion.Name == "Crawl_Forward",
                "Junction crossing did not select the moving crawl");
            OpenTestSession();
            int index = Array.IndexOf(adaMotion.Clips, adaMotion.Find("PosingIdle_CreepySit01"));
            testSession.StartTrial(Trial.GhostMotion, index);
            testSession.TickGhostPreview(.33f);
            Check(testSession.view == View.TestRoom && testSession.ghost.Root.gameObject.activeSelf &&
                testSession.ghostPreviewTime > .31f && testSession.adaMotion == adaMotion,
                "Ghost preview did not play in the test room");
            CloseTestSession();
            Check(ghost.Root.gameObject.activeSelf && apparitionTime == 0,
                "Ghost preview changed the active campaign encounter");
            Debug.Log("VENT ADA MOTION VERIFIED | 139 imported sequences, original procedural model, moving crawl, isolated preview");
        }

        private void CaptureGhostPreview(string directory)
        {
            player.Filter.Style = DisplayStyle.PixelArt;
            int crawl = Array.IndexOf(adaMotion.Clips, adaMotion.Find("Crawl_Forward"));
            StartTrial(Trial.GhostMotion, crawl);
            TickGhostPreview(.49f);
            player.LookAt(ghost.Root.position + Vector3.up * .38f);
            CaptureWorld(directory, "38-ada-crawl");

            int pose = Array.IndexOf(adaMotion.Clips, adaMotion.Find("PosingIdle_CeilingCorner01"));
            StartTrial(Trial.GhostMotion, pose);
            TickGhostPreview(.38f);
            player.LookAt(ghost.Root.position + Vector3.up * .67f);
            CaptureWorld(directory, "39-ada-posed");
        }
    }
}
