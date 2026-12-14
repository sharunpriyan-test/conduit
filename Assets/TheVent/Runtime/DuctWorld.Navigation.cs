using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private readonly List<(Vector3 center, Vector3 heading)> tightDucts = new();
        private Transform bypassVent;

        private void AddTightSection(Transform section, DuctEdge edge, float length)
        {
            if (edge.A != Point.EntryRun || edge.B != Point.Split)
                if (edge.A != Point.ServiceSplit || edge.B != Point.PocketTurn)
                    if (edge.A != Point.ExhaustSplit || edge.B != Point.Interlock) return;
            float z = length * .46f;
            const float clearance = .51f;
            const float span = 2.48f;
            tightDucts.Add((section.TransformPoint(Vector3.forward * z), section.forward));
            Transform panel = Box("Dropped liner", section, new Vector3(0, (Height + clearance) * .5f, z),
                new Vector3(Width, Height - clearance, span), grateMetal, Quaternion.identity);
            Collider(panel, Vector3.zero, Vector3.one);
            foreach (float side in new[] { -1f, 1f })
            {
                Transform plate = Group("Clearance warning", section, new Vector3(0, .85f, z + side * (span * .5f + .022f)),
                    Quaternion.LookRotation(-Vector3.forward * side));
                Text(plate, "LOW CLEARANCE", Vector3.back * .012f, Color.white, .86f, .084f, route: true);
                for (int bar = -2; bar <= 2; bar++)
                    Box("Raised direction bar", section, new Vector3(bar * .226f, .57f, z + side * (span * .5f + .012f)),
                        new Vector3(.12f, .062f, .025f), bar % 2 == 0 ? pale : asphalt, Quaternion.Euler(0, 0, bar % 2 == 0 ? 28 : -28));
            }
        }

        internal (Vector3 center, Vector3 heading) TightSection(int index) => tightDucts[index];

        internal bool NearTightSection(Vector3 at, float reach)
        {
            foreach (var (center, heading) in tightDucts)
            {
                Vector3 delta = at - center;
                float along = Vector3.Dot(delta, heading);
                if (Mathf.Abs(along) < reach && (delta - heading * along).sqrMagnitude < .83f * .83f) return true;
            }
            return false;
        }

        internal Transform PaintRouteMark(Transform owner, Point junction, Point exit)
        {
            Vector3 direction = layout.HorizontalDirection(junction, exit);
            Vector3 side = Vector3.Cross(Vector3.up, direction);
            Vector3 at = layout[junction].Position + direction * 1.62f + side * .679f + Vector3.up * .56f;
            Transform mark = Group("Grease-pencil arrow", owner, at, Quaternion.LookRotation(direction));
            Box("Pencil shaft", mark, Vector3.zero, new Vector3(.008f, .025f, .36f), pale, Quaternion.identity);
            foreach (int sign in new[] { -1, 1 })
                Box("Pencil arrowhead", mark, new Vector3(0, sign * .053f, .104f),
                    new Vector3(.008f, .025f, .17f), pale, Quaternion.Euler(sign * 41, 0, 0));
            return mark;
        }

        private void BuildFlowIndicator()
        {
            Vector3 intoDamper = layout.HorizontalDirection(Point.ExhaustSplit, Point.Damper);
            Vector3 at = layout[Point.Damper].Position - intoDamper * 1.9f;
            Transform detail = Group("Exhaust flow indicator", Root, at, Quaternion.LookRotation(intoDamper));
            Box("Bypass regulator casing", detail, new Vector3(.642f, .63f, 0), new Vector3(.09f, .31f, .44f), asphalt, Quaternion.identity);
            bypassVent = Box("Bypass flow status", detail, new Vector3(.591f, .63f, .03f), new Vector3(.025f, .07f, .19f), pale, Quaternion.identity);
        }

        internal void ApplyBleed(bool closed) => bypassVent.GetComponent<MeshRenderer>().sharedMaterial = closed ? ember : pale;
    }
}
