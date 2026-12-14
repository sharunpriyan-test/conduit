using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum Temperament { Patient, Sprinter, Seeker }
        private Temperament temperament;
        private int currentLink = -1, previousHaunts, seenHaunts;
        private bool nightmare;
        private readonly byte[] hideCounts = new byte[64];
        private bool CanSaveMemory => campaign == null && !automated && !playtestMode;

        private void BuildEncounterPool()
        {
            fx = new DuctWorld.Effects(world, transform);
        }

        private void LoadMemory()
        {
            if (!CanSaveMemory) return;
            // Retire only the old movement recording. Endings, evidence and settings are independent.
            if (PlayerPrefs.HasKey(SaveKey + "trail1") || PlayerPrefs.HasKey(SaveKey + "lastOutcome"))
            {
                PlayerPrefs.DeleteKey(SaveKey + "trail1");
                PlayerPrefs.DeleteKey(SaveKey + "lastOutcome");
                PlayerPrefs.Save();
            }
            previousHaunts = PlayerPrefs.GetInt(SaveKey + "recentScares") & ((1 << HauntNames.Length) - 1);
            foreach (Point point in world.Niches.Keys)
                hideCounts[(int)point] = (byte)Mathf.Clamp(PlayerPrefs.GetInt(SaveKey + "hide." + point), 0, 9);
        }

        private void StoreMemory()
        {
            if (campaign != null || automated || activeEndingReplay >= 0 || elapsed < 2) return;
            previousHaunts = seenHaunts;
            if (!CanSaveMemory) return;
            PlayerPrefs.SetInt(SaveKey + "recentScares", previousHaunts);
            PlayerPrefs.Save();
        }

        private void RememberBaffle(Point point)
        {
            if (campaign != null || automated) return;
            int index = (int)point;
            if (hideCounts[index] >= 2) baffleVisits = Mathf.Max(2, baffleVisits);
            hideCounts[index] = (byte)Mathf.Min(9, hideCounts[index] + 1);
            if (CanSaveMemory) PlayerPrefs.SetInt(SaveKey + "hide." + point, hideCounts[index]);
        }

        private void ResetVariations(bool skip, int replay)
        {
            StopHaunt();
            ResetLanes();
            bool campaignRun = campaign == null && !automated && replay < 0;
            currentLink = -1;
            if (campaignRun)
            {
                int previous = CanSaveMemory ? PlayerPrefs.GetInt(SaveKey + "lastLink", -1) : -1;
                int options = DuctLayout.Switchable.Length;
                currentLink = previous < 0 || previous >= options ? UnityEngine.Random.Range(0, options) :
                    (previous + UnityEngine.Random.Range(1, options)) % options;
                if (CanSaveMemory) PlayerPrefs.SetInt(SaveKey + "lastLink", currentLink);
            }
            world.SetRoute(currentLink);
            world.MoveBreach(0, 0);
            temperament = campaignRun ? (Temperament)(replayRun % 3) : Temperament.Patient;
            if (nightmare) encounterTime = 32;
            seenHaunts = 0;
            ResetHaunts(!skip);
        }
    }
}
