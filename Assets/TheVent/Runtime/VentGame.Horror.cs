using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum HorrorTrial { JunctionCross, JunctionSound, Ladder, SoundEcho, FanBadge }

        private Transform horrorRig, rungHand, rowanBadge;
        private int junctionRunOffset = -1, crossingOverride;
        private float ladderPosition, ladderSteps, ladderStill, ladderRevealTime;
        private int ladderEchoes;
        private bool ladderListening, ladderFinished;
        private int soundEchoPhase;
        private float soundEchoDelay;
        private Vector3 echoBehind, badgeStart, badgeEnd;
        private float badgeTime;
        private bool fanWarning, badgeStarted, badgeRead;

        private void CreateHorrorProps()
        {
            horrorRig = new GameObject("Horror encounter props").transform;
            horrorRig.SetParent(transform, false);
            rungHand = world.BuildRungHand(horrorRig);
            rowanBadge = world.BuildRowanBadge(horrorRig);
        }

        private void ResetHorror()
        {
            junctionRunOffset = (junctionRunOffset + 1) % 6;
            crossingOverride = -1;
            ladderPosition = ladderSteps = ladderStill = ladderRevealTime = 0;
            ladderEchoes = 0;
            ladderListening = ladderFinished = false;
            soundEchoPhase = 0;
            fanWarning = badgeStarted = badgeRead = false;
            HideHorrorProps();
        }

        private void HideHorrorProps()
        {
            rungHand.gameObject.SetActive(false);
            rowanBadge.gameObject.SetActive(false);
        }

        private bool IsHorrorTrial(HorrorTrial trial) => campaign != null && currentTrial == Trial.Horror && trialVariant == (int)trial;

        private void TickHorror(float dt)
        {
            bool story = campaign == null && run.Enrolled;
            if (story || IsHorrorTrial(HorrorTrial.Ladder)) TickLadderEcho(dt);
            if (story || IsHorrorTrial(HorrorTrial.SoundEcho)) TickSoundEcho(dt);
            if (story || IsHorrorTrial(HorrorTrial.FanBadge)) TickFanBadge(dt);
        }

        private void TickLadderEcho(float dt)
        {
            if (ladderFinished)
            {
                if (rungHand.gameObject.activeSelf && (!player.Climbing || (ladderRevealTime -= dt) <= 0))
                    rungHand.gameObject.SetActive(false);
                return;
            }
            DuctRiser shaft = player.ClimbShaft;
            if (shaft == null || !player.EnteredClimbFromAbove)
            {
                ladderListening = false;
                return;
            }
            float position = player.ClimbPosition;
            if (!ladderListening)
            {
                if (position / shaft.Length > .70f || position / shaft.Length < .27f) return;
                ladderListening = true;
                ladderPosition = position;
                ladderEchoes = 0;
                ladderStill = ladderSteps = 0;
                audioBed.At("metal0", HandRung(shaft), .60f);
            }
            float moved = Mathf.Abs(position - ladderPosition);
            ladderPosition = position;
            if (moved > .001f)
            {
                ladderStill = 0;
                ladderEchoes = 0;
                ladderSteps += moved;
                if (ladderSteps < .24f) return;
                ladderSteps -= .24f;
                audioBed.At("metal0", HandRung(shaft), .49f);
                return;
            }
            ladderStill += dt;
            if (ladderStill < .17f + ladderEchoes * .29f) return;
            ladderEchoes++;
            Vector3 at = HandRung(shaft) + Vector3.up * ((ladderEchoes - 1) * .29f);
            audioBed.At(ladderEchoes == 1 ? "metal0" : "metal2", at, .64f);
            if (ladderEchoes == 1) return;
            rungHand.SetPositionAndRotation(at, Quaternion.LookRotation(-shaft.RungSide));
            rungHand.gameObject.SetActive(true);
            ladderRevealTime = 3.4f;
            ladderFinished = true;
        }

        private Vector3 HandRung(DuctRiser shaft)
        {
            Vector3 lower = shaft.Bottom.At(1) + Vector3.up * (DuctWorld.Height * .5f + .15f);
            float rung = Mathf.Clamp(Mathf.Floor((player.Transform.position.y - lower.y - .76f) / .29f) * .29f,
                0, shaft.ShaftLength - .47f);
            return lower + Vector3.up * rung + shaft.RungSide * .515f;
        }

        private void TickSoundEcho(float dt)
        {
            if (soundEchoPhase == 0)
            {
                Vector3 junction = layout[Point.North].Position;
                Vector3 at = player.Transform.position;
                if (hiding || activePursuit || (at - junction).sqrMagnitude > 15.21f) return;
                Vector3 offset = at - junction;
                Vector3 branch = Mathf.Abs(offset.x) > Mathf.Abs(offset.z) ? Vector3.forward : Vector3.left;
                Vector3 source = junction + branch * 3.2f + Vector3.up * .38f;
                audioBed.ReplayPlayerSound(source);
                Vector3 behind = Vector3.ProjectOnPlane(offset, Vector3.up).normalized;
                if (behind.sqrMagnitude < .1f) behind = -player.Transform.forward;
                echoBehind = at + behind * 2.65f + Vector3.up * .48f;
                soundEchoPhase = 1;
                soundEchoDelay = .76f;
                return;
            }
            if (soundEchoPhase == 1 && (soundEchoDelay -= dt) <= 0)
            {
                audioBed.At("metal1", echoBehind, .66f);
                soundEchoDelay = .64f;
                soundEchoPhase = 2;
            }
            else if (soundEchoPhase == 2 && (soundEchoDelay -= dt) <= 0)
            {
                Vector3 rear = InSameCorridor(2.6f, true);
                audioBed.ReplayPlayerSound(rear == Vector3.zero ? echoBehind : rear + Vector3.up * .48f);
                soundEchoPhase = 3;
            }
        }

        private void TickFanBadge(float dt)
        {
            Vector3 fan = layout[Point.Fan].Position;
            Vector3 at = player.Transform.position;
            float distance = fan.z - at.z;
            bool inDuct = distance > 0 && Mathf.Abs(fan.x - at.x) < DuctWorld.Half && Mathf.Abs(fan.y - at.y) < .25f;
            if (!fanWarning && run.FanRunning && inDuct && distance < 15)
            {
                fanWarning = true;
                audioBed.At("fan", at + Vector3.forward * 3.3f + Vector3.up * .22f, .46f);
            }
            if (!badgeStarted && fanWarning && run.Gate && inDuct && distance < 9.1f)
            {
                badgeStarted = true;
                badgeTime = 0;
                badgeStart = new Vector3(-.43f, fan.y + .025f, at.z - .82f);
                badgeEnd = new Vector3(.038f, fan.y + .025f, fan.z - .21f);
                rowanBadge.gameObject.SetActive(true);
            }
            if (!rowanBadge.gameObject.activeSelf) return;
            badgeTime += dt;
            float progress = Mathf.Clamp01(badgeTime / 2.82f);
            rowanBadge.SetPositionAndRotation(Vector3.Lerp(badgeStart, badgeEnd, progress * (.58f + .42f * progress)),
                Quaternion.Euler(90, Mathf.Lerp(-28, 28, progress), 0));
            Vector3 toBadge = rowanBadge.position - player.Camera.transform.position;
            if (!badgeRead && toBadge.sqrMagnitude < 5.1f && Vector3.Dot(player.Camera.transform.forward, toBadge.normalized) > .58f)
            {
                badgeRead = true;
                Note("That's your badge.");
            }
            if (progress >= 1) rowanBadge.gameObject.SetActive(false);
        }
    }
}
