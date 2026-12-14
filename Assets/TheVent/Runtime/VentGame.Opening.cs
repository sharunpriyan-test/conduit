using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum OpeningMotion { None, Waking }

        private const float WakeDuration = 5.05f;
        private OpeningMotion openingMotion;
        private float openingTime;
        private PlayerAvatar.Hand leftHand => player.Avatar.Left;
        private PlayerAvatar.Hand rightHand => player.Avatar.Right;

        private static float Ease(float from, float to, float time) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, time));

        private float EscapeLength => reducedMotion ? .92f : 2.68f;
        private float WakeLength => EscapeLength + (reducedMotion ? 1.75f : WakeDuration);

        private void ResetOpening(bool wake)
        {
            openingMotion = wake ? OpeningMotion.Waking : OpeningMotion.None;
            openingTime = 0;
            leftHand.Hide();
            rightHand.Hide();
            if (wake) PoseEscape(0);
        }

        private void PoseEscape(float t)
        {
            float rush = Ease(0, .64f, t);
            float fall = Ease(.58f, .78f, t);
            float strength = reducedMotion ? 0 : player.HeadMotion;
            Vector3 eye = new Vector3(.044f * Mathf.Sin(t * 21) * strength,
                Mathf.Lerp(.49f, .145f, fall), Mathf.Lerp(-1.79f, -.06f, rush));
            player.SetEyePose(eye,
                Quaternion.Euler(9 + fall * 11, Mathf.Sin(t * 10) * 7 * strength, strength * (Mathf.Sin(t * 21) * 5 - fall * 14)));
            // Keep the hands and shoulders under the moving camera as she scrambles inside.
            player.Avatar.CinematicShift = Vector3.forward * (eye.z + .06f);
            if (t > .38f && t < .71f)
            {
                float strike = Ease(.38f, .58f, t);
                fx.Hand.gameObject.SetActive(true);
                fx.Hand.SetPositionAndRotation(player.Camera.transform.TransformPoint(new Vector3(
                    Mathf.Lerp(.51f, -.11f, strike), .11f - strike * .14f, .32f - strike * .19f)),
                    player.Camera.transform.rotation * Quaternion.Euler(0, 18, 80));
            }
            else fx.Hand.gameObject.SetActive(false);
            player.Avatar.Pose(eye.y, 17 * t, true, false);
        }

        private void TickEscape(float prior, float time)
        {
            world.MoveBreach(Mathf.Sin(time * 18) * (1 - time), 0);
            if (prior == 0) audioBed.At("approach", player.Transform.position - Vector3.forward * 2.6f, .84f);
            if (prior < .28f && time >= .28f) audioBed.At("crawl2", player.Transform.position, .67f);
            if (prior < .56f && time >= .56f)
            {
                audioBed.Hit();
                audioBed.Ring();
                player.Filter.Stress = reducedMotion ? .06f : .72f;
            }
            PoseEscape(time);
        }

        private void TickOpening(float dt, bool skipWake)
        {
            float prior = openingTime;
            openingTime += dt;
            if (skipWake || openingTime >= WakeLength)
            {
                CompleteOpening();
                Jot("Move away from the torn opening. Reach A03, the main junction.");
                return;
            }

            if (openingTime < EscapeLength)
            {
                TickEscape(prior / EscapeLength, openingTime / EscapeLength);
                return;
            }
            fx.Hand.gameObject.SetActive(false);
            player.Avatar.CinematicShift = Vector3.zero;
            player.Filter.Stress = 0;
            prior -= EscapeLength;
            float awake = openingTime - EscapeLength;
            if (prior < .34f && awake >= .34f) audioBed.Breath();
            if (!reducedMotion && prior < 1.13f && awake >= 1.13f)
                audioBed.At("crawl0", player.Transform.position + Vector3.forward * .52f, .58f);
            if (!reducedMotion && prior < 2.78f && awake >= 2.78f)
                audioBed.At("metal1", layout[Point.Hatch].Position + Vector3.up * .39f, .68f);
            PoseWake(awake);
        }

        private void PoseWake(float t)
        {
            float motion = reducedMotion ? 0 : player.HeadMotion;
            float rise = reducedMotion ? Ease(.22f, 1.45f, t) : Ease(.75f, 2.14f, t);
            float glance = reducedMotion ? 0 : Ease(2.07f, 2.94f, t) * (1 - Ease(3.52f, 4.76f, t));
            float roll = (-14 * (1 - rise) + 5.2f * Mathf.Sin(glance * Mathf.PI)) * motion;
            float pitch = Mathf.Lerp(20, 0, rise) * motion - 14 * glance + 18 * Ease(3.15f, 3.63f, t) * (1 - Ease(3.63f, 4.42f, t)) * motion;
            float shift = (-.075f * (1 - rise) + .049f * Mathf.Sin(glance * Mathf.PI)) * motion;
            player.SetEyePose(
                new Vector3(shift, Mathf.Lerp(.145f, .56f, rise), Mathf.Lerp(-.06f, 0, rise)),
                Quaternion.Euler(pitch, 174 * glance, roll));

            float release = reducedMotion ? Ease(.65f, 1.48f, t) : Ease(1.76f, 2.39f, t);
            PoseBrace(leftHand, -1, release, rise);
            PoseBrace(rightHand, 1, release, rise);
            player.Avatar.Pose(player.EyePosition.y, 0, false, false, cinematic: true);
        }

        private void PoseBrace(PlayerAvatar.Hand hand, float side, float retract, float rise)
        {
            if (retract >= .96f) { hand.Hide(); return; }
            Vector3 feet = player.Transform.position;
            Vector3 wrist = feet + new Vector3(side * (.166f + .064f * retract), .032f, .52f - .30f * retract);
            Vector3 elbow = feet + new Vector3(side * .295f, .069f + rise * .137f, .12f - .28f * retract);
            hand.Pose(wrist, new Vector3(-side * .11f, .025f, 1), Vector3.up, elbow, .20f + retract * .54f);
        }

        private void CompleteOpening()
        {
            openingMotion = OpeningMotion.None;
            openingTime = 0;
            leftHand.Hide();
            rightHand.Hide();
            fx.Hand.gameObject.SetActive(false);
            player.Avatar.CinematicShift = Vector3.zero;
            player.Filter.Stress = 0;
            world.MoveBreach(0, 0);
            player.FaceForward();
            lastPosition = player.Transform.position;
            useTime = 0;
            if (!run.Enrolled)
            {
                run.Enrolled = true;
                WritePlaytest("trial", "registered");
            }
        }

        private void DrawOpening()
        {
            float t = openingTime - EscapeLength;
            float blink = reducedMotion ? 0 : Ease(.64f, .74f, t) * (1 - Ease(.74f, .94f, t)) * .70f;
            float cover = t < 0 ? Ease(.57f, .74f, openingTime / EscapeLength) : Mathf.Max(1 - Ease(.14f, .71f, t), blink);
            if (cover > .001f) RectBox(new Rect(0, 0, width, height), new Color(.005f, .007f, .012f, cover));
            if (openingTime > .86f && cover < .65f) ShowHint(R(width * .5f - 230, height - 104, 460, 59),
                "Skip wake-up", ControlIcon.Space, Ice, 21, 38);
        }
    }
}
