using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyHorrorSequences()
        {
            for (int i = 0; i < 2; i++)
            {
                StartTrial(Trial.Horror, (int)HorrorTrial.JunctionCross + i);
                TickApparitions(.026f);
                Check(apparitionsSeen != 0 && ghost.Root.gameObject.activeSelf == (i == 0),
                    "Wrong junction variant fired");
                if (i == 0) Check(apparitionSilent, "Silent crossing played its stinger");
            }

            StageLadderHand();
            Check(ladderEchoes == 2 && rungHand.gameObject.activeSelf && rungHand.position.y < player.Transform.position.y - .22f,
                "The ladder sequence did not play two extra steps and reveal a hand below the player");

            StartTrial(Trial.Horror, (int)HorrorTrial.SoundEcho);
            TestPosition(layout[Point.North].Position + Vector3.back * 2.8f, Vector3.forward);
            audioBed.Step(0, false);
            TickSoundEcho(.026f);
            Check(soundEchoPhase == 1, "Echo did not replay the player's sound");
            TickSoundEcho(.80f);
            audioBed.Tick(.05f, false, 0);
            Check(soundEchoPhase == 2, "The echo did not advance to its next phase");
            audioBed.Tick(12, false, 0);
            TickSoundEcho(.65f);
            audioBed.Tick(.05f, false, 0);
            Check(soundEchoPhase == 3, "The echo failed to play its final phase");

            StageFanBadge();
            float badgeZ = rowanBadge.position.z;
            TickFanBadge(.32f);
            Check(fanWarning && rowanBadge.gameObject.activeSelf && rowanBadge.position.z > badgeZ + .3f,
                "The badge did not slide toward the fan after the motor warning");
            TestPosition(rowanBadge.position + Vector3.back * 1.15f - Vector3.up * .025f, Vector3.forward);
            player.LookAt(rowanBadge.position);
            TickFanBadge(.026f);
            Check(badgeRead, "Rowan did not recognize the badge when it was in view");
            Debug.Log("VENT HORROR VERIFIED | 2 junction variants, ladder hand, footstep echo and fan badge");
        }

        private void StageLadderHand()
        {
            StartTrial(Trial.Horror, (int)HorrorTrial.Ladder);
            DuctRiser shaft = layout.Risers[0];
            player.Grip(shaft, true);
            for (int step = 0; step < 400 && player.Climbing && player.ClimbPosition > shaft.Length * .51f; step++)
            {
                player.AdvanceClimb(1, .025f);
                TickLadderEcho(.025f);
            }
            Check(player.Climbing && ladderListening && !ladderFinished, "Ladder scare did not follow the player's descent");
            for (int step = 0; step < 25; step++) TickLadderEcho(.025f);
        }

        private void StageFanBadge()
        {
            StartTrial(Trial.Horror, (int)HorrorTrial.FanBadge);
            TickFanBadge(.026f);
            Check(fanWarning && !badgeStarted, "Fan badge appeared before the player reached the rotor duct");
            TestPosition(layout[Point.Fan].Position + Vector3.back * 8.25f, Vector3.forward);
            TickFanBadge(.62f);
        }

        private void CaptureHorrorSequences(string directory)
        {
            player.Filter.Style = DisplayStyle.PixelArt;
            StageLadderHand();
            player.LookAt(rungHand.position + Vector3.up * .04f);
            CaptureWorld(directory, "36-ladder-hand");
            StageFanBadge();
            player.LookAt(rowanBadge.position);
            CaptureWorld(directory, "37-fan-badge");
        }
    }
}
