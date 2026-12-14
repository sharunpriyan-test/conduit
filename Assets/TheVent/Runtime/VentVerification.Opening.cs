using System.Collections;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyOpeningSequence()
        {
            bool originalMotion = reducedMotion;
            reducedMotion = false;
            ResetOpening(true);
            Check(player.EyePosition.z < -1f, "The escape did not start at the torn entrance");
            TickOpening(EscapeLength + .01f, false);
            VerifyPlayerAvatar();
            Vector3 spawn = player.Transform.position;
            Transform camera = player.Camera.transform;
            Check(openingMotion == OpeningMotion.Waking && !run.Enrolled && leftHand.Visible && rightHand.Visible &&
                player.EyePosition.y < .20f, "The wake-up did not start on the duct floor");
            TickOpening(3.16f, false);
            VerifyEyeMount();
            Check(Vector3.Dot(camera.forward, Vector3.back) > .95f && player.EyePosition.y > .48f,
                "The wake-up did not rise and look back at the damaged entrance");
            Transform strip = world.Root.Find("ACCESS HATCH").Find(DuctWorld.CoveredStripName);
            Vector3 stripInView = player.Camera.WorldToViewportPoint(strip.position - strip.up * .025f);
            Check(stripInView.z > 0 && stripInView.y is > .5f and < .98f && stripInView.x is > .05f and < .95f,
                "The first ceiling strip was out of the wake-up glance");
            TickOpening(2f, false);
            VerifyEyeMount();
            Check(openingMotion == OpeningMotion.None && Vector3.Dot(camera.forward, Vector3.forward) > .99f &&
                (player.Transform.position - spawn).sqrMagnitude < .001f && !leftHand.Visible,
                "The wake-up did not hand back stable controls");

            TestPosition(layout[Point.EntryRun].Position, Vector3.forward);
            NearbyConsole(.2f);
            Check(run.Enrolled && action.Verb == null && action.Blocked == null,
                "The entry duct has an interaction or the wake-up did not start the trial");
            reducedMotion = originalMotion;
        }

        private IEnumerator CaptureOpeningSequence(string folder)
        {
            bool prior = reducedMotion;
            reducedMotion = false;
            Begin(false, announce: false);
            player.Filter.Style = DisplayStyle.PixelArt;
            TickOpening(EscapeLength + .97f, false);
            yield return null;
            CaptureWorld(folder, "pixel-wake");
            TickOpening(2.19f, false);
            yield return null;
            CaptureWorld(folder, "pixel-hatch");
            TickOpening(2f, false);
            TestPosition(layout[Point.EntryRun].Position - Vector3.forward * 1.7f, Vector3.forward);
            yield return null;
            CaptureWorld(folder, "pixel-entry");
            TestPosition(new Vector3(0, 0, 1.1f), Vector3.forward);
            player.LookAt(player.Transform.position + new Vector3(.075f, .04f, -.78f));
            yield return null;
            CaptureWorld(folder, "pixel-hands");
            yield return CapturePlayerBodyViews(folder);
            reducedMotion = prior;
        }

        private IEnumerator CapturePlayerBodyViews(string folder)
        {
            Transform light = world.Root.Find("ACCESS HATCH").Find(DuctWorld.CoveredStripName);
            Vector3 at = light.position + light.right * 1.05f - Vector3.up * DuctWorld.CoveredStripMountHeight;
            Vector3 facing = -light.right;
            TestPosition(at, facing);
            player.LookAt(at + facing * .34f + Vector3.up * .012f);
            player.Avatar.Pose(player.EyePosition.y, 1.08f, true, false);
            VerifyEyeMount();
            yield return null;
            CaptureWorld(folder, "player-crawl-POV");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureWorld(folder, "player-crawl-ASCII");

            player.Filter.Style = DisplayStyle.PixelArt;
            player.TryPosture(true);
            player.SetEyePose(Vector3.up * .30f, Quaternion.Euler(48, 0, 0));
            player.Avatar.Compression = 1;
            player.Avatar.Pose(player.EyePosition.y, 1.76f, true, false);
            VerifyEyeMount();
            yield return null;
            CaptureWorld(folder, "player-low-POV");

            DuctRiser shaft = layout.Risers[1];
            float progress = DuctRiser.LandingReach + DuctRiser.ArcLength + shaft.ShaftLength * .48f;
            player.Warp(shaft.At(progress), shaft.GuideYaw(progress, false));
            player.SetEyePose(new Vector3(0, .56f, .082f), Quaternion.Euler(-9, 0, 0));
            player.Avatar.SetRungPose(shaft, 1);
            player.Avatar.Pose(player.EyePosition.y, 1.20f, true, true);
            VerifyEyeMount();
            Vector3 left = player.Camera.WorldToViewportPoint(player.Avatar.Renderer.bones[4].position);
            Vector3 right = player.Camera.WorldToViewportPoint(player.Avatar.RightWrist);
            Check(Seen(left) || Seen(right), $"Riser hands were outside the eye camera. Left {left:F3} right {right:F3}");
            yield return null;
            CaptureWorld(folder, "player-riser-POV");

            static bool Seen(Vector3 view) => view.z > .045f && view.x is > .05f and < .95f && view.y is > .03f and < .97f;
            player.Avatar.SetRungPose(null, 0);
        }

        private void VerifyEyeMount()
        {
            Transform head = player.Avatar.ViewHead;
            Transform camera = player.Camera.transform;
            Vector3 left = head.Find("Left eye").position;
            Vector3 right = head.Find("Right eye").position;
            Check(camera.parent == head && Vector3.Distance(camera.position, (left + right) * .5f) < .0001f &&
                Vector3.Distance(left, right) is > .045f and < .085f &&
                Vector3.Dot(head.forward, camera.forward) > .9999f,
                "The first-person lens left the midpoint between the player model's eyes");
        }

        private void VerifyPlayerAvatar()
        {
            SkinnedMeshRenderer renderer = player.Avatar.Renderer;
            Mesh skin = renderer.sharedMesh;
            Check(renderer.transform.IsChildOf(player.Transform) && renderer.sharedMaterial.mainTexture != null &&
                renderer.bones.Length == 35 && skin.name == "Supplied FBX player body" &&
                skin.bounds.max.y < 1.43f && skin.bounds.min.y < .02f &&
                skin.GetIndexCount(0) / 3 < 55_000 && renderer.GetComponentsInChildren<Collider>(true).Length == 0,
                "The first-person body lost its trimmed geometry, fitted rig, texture or render budget");
            VerifyEyeMount();
            Debug.Log($"VENT POV BODY VERIFIED | supplied FBX | {skin.vertexCount} vertices | {skin.GetIndexCount(0) / 3} triangles | head and hair absent");
        }
    }
}
