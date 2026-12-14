using System.Collections;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyPlayerCrawlClips()
        {
            Check(DuctPlayer.ChooseCrawl(true, false, false, false, false) == PlayerCrawl.Crawling &&
                DuctPlayer.ChooseCrawl(true, false, true, false, false) == PlayerCrawl.LowCrawl &&
                DuctPlayer.ChooseCrawl(true, false, false, true, false) == PlayerCrawl.Crawling &&
                DuctPlayer.ChooseCrawl(true, false, false, true, true) == PlayerCrawl.Backwards &&
                DuctPlayer.ChooseCrawl(true, false, false, false, true) == PlayerCrawl.Crawling &&
                DuctPlayer.ChooseCrawl(true, true, false, true, true) == PlayerCrawl.None &&
                DuctPlayer.ChooseCrawl(false, false, false, true, true) == PlayerCrawl.None,
                "A crawl clip was selected outside its movement or encounter");
            Vector3 start = layout[Point.Junction].Position - Vector3.forward * 5.6f;
            player.Warp(start, 0);
            foreach (PlayerCrawl motion in new[] { PlayerCrawl.Crawling, PlayerCrawl.LowCrawl, PlayerCrawl.Backwards })
            {
                player.Avatar.ResetCrawl();
                SamplePlayerCrawl(motion, .07f, .2f, Quaternion.Euler(21, 0, 0));
                Vector3 palm = player.Avatar.RightWrist;
                Vector3 eyes = player.Camera.transform.position;
                SamplePlayerCrawl(motion, .24f, .2f, Quaternion.Euler(21, 0, 0));
                VerifyEyeMount();
                Check(player.Avatar.CurrentCrawl == motion && Vector3.Distance(palm, player.Avatar.RightWrist) > .024f &&
                    Vector3.Distance(eyes, player.Camera.transform.position) > .009f &&
                    player.EyePosition.y < (motion == PlayerCrawl.LowCrawl ? .435f : .71f),
                    "The imported " + motion + " clip failed to move the player's hand and eye rig");
            }
            player.Avatar.AdvanceCrawl(PlayerCrawl.Crawling, .06f, false, .05f);
            Check(player.Avatar.CurrentCrawl == PlayerCrawl.Crawling, "The retreat animation outlasted the encounter");
            VerifyLowCrawlClearance();
            player.Warp(start, 0);
            Debug.Log("VENT PLAYER CRAWL VERIFIED | supplied default, low clearance, retreat gated to body drag, eye-mounted motion");
        }

        private void VerifyLowCrawlClearance()
        {
            var (at, heading) = world.TightSection(0);
            player.Warp(at, Quaternion.LookRotation(heading).eulerAngles.y);
            player.TryPosture(true);
            var mesh = new Mesh();
            var skin = player.Avatar.Renderer;
            float highest = 0;
            for (int i = 0; i < 20; i++)
            {
                SamplePlayerCrawl(PlayerCrawl.LowCrawl, .068f, i == 0 ? .2f : 1f / 60, Quaternion.identity);
                skin.BakeMesh(mesh);
                highest = Mathf.Max(highest, skin.transform.TransformPoint(mesh.bounds.max).y - at.y);
            }
            Destroy(mesh);
            Check(highest < .508f, $"The supplied low crawl reaches {highest:F3} m under a .51 m liner");
        }

        private void SamplePlayerCrawl(PlayerCrawl motion, float distance, float dt, Quaternion look)
        {
            float height = motion == PlayerCrawl.LowCrawl ? .30f : .56f;
            player.Avatar.AdvanceCrawl(motion, distance, motion == PlayerCrawl.Backwards, dt);
            player.SetEyePose(player.Avatar.CrawlEye(Vector3.up * height, look, 1), look);
            player.Avatar.Pose(height, 0, true, false, crawl: true);
        }

        private IEnumerator CapturePlayerCrawlClips(string folder)
        {
            Begin(true, announce: false);
            hideTestUi = true;
            player.Filter.Style = DisplayStyle.PixelArt;
            Transform hatchStrip = world.Root.Find("ACCESS HATCH").Find(DuctWorld.CoveredStripName);
            Vector3 at = hatchStrip.position - Vector3.up * DuctWorld.CoveredStripMountHeight;
            Vector3 facing = hatchStrip.right;
            TestPosition(at - facing * .73f, facing);
            SamplePlayerCrawl(PlayerCrawl.Crawling, .15f, .2f, Quaternion.Euler(71, 0, 0));
            yield return null;
            CaptureWorld(folder, "crawl-imported-default");

            TestPosition(at - facing * .73f, facing);
            player.TryPosture(true);
            SamplePlayerCrawl(PlayerCrawl.LowCrawl, .43f, .2f, Quaternion.Euler(54, 0, 0));
            yield return null;
            CaptureWorld(folder, "crawl-imported-low");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureWorld(folder, "crawl-imported-low-ASCII");

            player.Filter.Style = DisplayStyle.PixelArt;
            PreviewHaunt(Haunt.Drag);
            MoveHaunt(.64f);
            player.Shift(-sceneForward * .24f);
            SamplePlayerCrawl(PlayerCrawl.Backwards, .38f, .2f, Quaternion.Euler(0, 0, 0));
            yield return null;
            CaptureWorld(folder, "crawl-imported-drag");
            StopHaunt();
            player.Avatar.ResetCrawl();
        }
    }
}
