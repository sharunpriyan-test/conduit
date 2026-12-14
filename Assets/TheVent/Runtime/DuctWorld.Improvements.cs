using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private readonly Dictionary<Point, Transform> stationPanels = new();
        private Transform choicePanel, exhaustRibbon, detourLightZone;
        private Light pulseIndicator;
        private MeshRenderer pulseLens;

        internal Transform DetourLightZone => detourLightZone;
        internal Vector3 ChoicePanelAt => choicePanel.position;
        internal Vector3 ExhaustRibbonAt => exhaustRibbon.position;

        internal (Vector3 at, Vector3 heading) ReplayStation(Point point)
        {
            Transform panel = stationPanels[point];
            Vector3 at = panel.position + panel.forward * .62f;
            at.y = layout[point].Position.y;
            return (at, panel.forward);
        }

        private void BuildExhaustApproach(Transform section, float length)
        {
            Vector3 at = Vector3.forward * (length * .5f);
            Box("Loose plate frame", section, at + Vector3.up * .012f,
                new Vector3(1.14f, .028f, 1.72f), asphalt, Quaternion.identity);
            choicePanel = Box("Loose pressure plate", section, at + Vector3.up * .033f,
                new Vector3(1.11f, .024f, 1.63f), grateMetal, Quaternion.identity);
            for (int i = -2; i <= 2; i++)
                Box("Loose plate edge marking", section, at + new Vector3(i * .179f, .046f, -.75f),
                    new Vector3(.095f, .008f, .051f), warning, Quaternion.Euler(0, -26, 0));
            Vector3 lamp = new(.651f, .39f, at.z - 1.05f);
            Box("Purge indicator casing", section, lamp, new Vector3(.067f, .076f, .16f), asphalt, Quaternion.identity);
            pulseLens = Box("Purge indicator lens", section, lamp + Vector3.left * .038f,
                new Vector3(.015f, .041f, .116f), painted, Quaternion.identity).GetComponent<MeshRenderer>();
            pulseIndicator = Lamp(section, lamp + Vector3.left * .07f, blue.color, .24f, .75f);
            pulseIndicator.enabled = false;
            var tape = Group("Tape on airflow probe", section, new Vector3(.562f, .55f, 4.1f), Quaternion.identity);
            Box("Airflow probe clamp", section, new Vector3(.617f, .55f, 4.1f),
                new Vector3(.10f, .07f, .072f), asphalt, Quaternion.identity);
            exhaustRibbon = tape;
            Box("Airflow tape", tape, new Vector3(0, -.13f, 0), new Vector3(.024f, .26f, .058f),
                warning, Quaternion.identity);
        }

        internal void SetExhaustEvent(bool fan, bool surge, float time, float panel)
        {
            exhaustRibbon.localRotation = Quaternion.Euler(fan ? -72 + Mathf.Sin(time * 23) * (surge ? 11 : 5) : -6, 0, 0);
            choicePanel.localRotation = Quaternion.Euler(panel, 0, panel * .35f);
            if (pulseIndicator.enabled != surge)
            {
                pulseLens.sharedMaterial = surge ? blue : painted;
                pulseIndicator.enabled = surge;
            }
        }

    }
}

