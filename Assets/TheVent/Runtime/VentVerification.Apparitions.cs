using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyApparitions()
        {
            for (int i = 0; i < GhostCrossings.Length; i++)
            {
                Begin(true, announce: false);
                crossingOverride = 0;
                Point id = GhostCrossings[i];
                Check(layout[id].Exits.Count == 4, "Ghost crossing is outside a four-way junction");
                Vector3 side = layout.HorizontalDirection(id, layout[id].Exits[0]);
                Vector3 center = layout[id].Position;
                TestPosition(center + side * 2.4f, -side);
                TickApparitions(.025f);
                Check(ghost.Root.gameObject.activeSelf && apparitionsSeen == 1 << i, "Ghost crossing failed to start at " + id);
                Vector3 start = ghost.Root.position;
                TickApparitions(.30f);
                Check(apparitionHit && Vector3.Distance(center, ghost.Root.position) < .06f &&
                    Vector3.Distance(ghost.Root.position, start) > 1.9f, "Ghost did not cross the junction at speed");
                TickApparitions(.36f);
                TickApparitions(5);
                Check(!ghost.Root.gameObject.activeSelf && apparitionsSeen == 1 << i, "Junction scare fired more than once per run");
            }

            Debug.Log("VENT APPARITIONS VERIFIED | three moving junction crossings");
        }

        private void CaptureApparitions(string directory)
        {
            Begin(true, announce: false);
            hideTestUi = true;
            player.Filter.Style = DisplayStyle.PixelArt;
            TestPosition(layout[Point.Junction].Position - Vector3.forward * 3.12f, Vector3.forward);
            crossingOverride = 0;
            TickApparitions(.025f);
            TickApparitions(.30f);
            CaptureWorld(directory, "30-ghost-crossing");
            ghost.Root.gameObject.SetActive(false);
        }
    }
}
