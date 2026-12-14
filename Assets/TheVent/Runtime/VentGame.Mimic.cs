using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private float lampWait, baffleLoop;
        private int baffleVisits;
        private bool lampWaitUsed, baffleLoopUsed;

        private void ResetMimicHabits()
        {
            baffleVisits = 0;
            creature.Restart();
            ResetMimicTactics();
        }

        private void ResetMimicTactics()
        {
            lampWait = baffleLoop = 0;
            lampWaitUsed = baffleLoopUsed = false;
        }

        private bool MimicWaitsAtLight(float dt, Vector3 creaturePosition, float range)
        {
            if (!lampWaitUsed && !hiding && lighting.IsLit(player.Transform.position) &&
                range > 4.7f && range < 11.1f && Vector3.Dot(player.Camera.transform.forward,
                    (creaturePosition - player.Camera.transform.position).normalized) > .70f)
            {
                lampWaitUsed = true;
                lampWait = temperament == Temperament.Patient ? 1.9f : .65f;
                audioBed.At("metal1", creaturePosition + Vector3.up * .44f, .64f);
            }
            if (!lighting.IsLit(player.Transform.position) || range < 2.7f) lampWait = 0;
            if (lampWait <= 0) return false;
            lampWait -= dt;
            return true;
        }

        private void MimicChecksBaffle(float dt, float range, bool sameEdge)
        {
            if (!baffleLoopUsed && (baffleVisits >= 2 || temperament == Temperament.Seeker || nightmare) && hiding && sameEdge && range > 1.1f && range < 7)
            {
                baffleLoopUsed = true;
                baffleLoop = 3.65f;
                audioBed.At("metal2", creature.Root.position + Vector3.up * .33f, .68f);
            }
            if (baffleLoop <= 0) return;
            if (baffleLoop > 1.95f && baffleLoop - dt <= 1.95f)
                audioBed.At("approach", creature.Root.position + Vector3.up * .35f, .58f);
            baffleLoop -= dt;
            quietTime = 0;
        }
    }
}
