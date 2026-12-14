using System;
using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal enum Point
    {
        Hatch, EntryRun, Split, Junction,
        West, ReturnSplit, Relay, DeadChannel, Ledger, Booth, Sump, Tray,
        East, IntakeSplit, Backup, Aerial, Bypass, Shunt, Recorder, Tape,
        North, ExhaustSplit, Interlock, Fan, Tag, Relief, Damper, Balance, Audit,
        South, ServiceSplit, Isolation, Freezer, PocketTurn, Pocket,
        SouthWest, Valve, Wash, Flood, Drain,
        IntakeRiserLow, IntakeRiserHigh, RelayRiserLow, RelayRiserHigh, ColdRiserLow, ColdRiserHigh
    }

    internal sealed class DuctPoint
    {
        internal readonly Point Id;
        internal readonly Vector3 Position;
        internal readonly string Mark;
        internal readonly List<Point> Exits = new List<Point>();

        internal DuctPoint(Point id, Vector3 position, string mark)
        {
            Id = id;
            Position = position;
            Mark = mark;
        }
    }

    internal readonly struct DuctEdge
    {
        internal readonly Point A;
        internal readonly Point B;

        internal DuctEdge(Point a, Point b)
        {
            A = a;
            B = b;
        }
    }

    internal readonly struct DuctBend
    {
        // The kit elbow is fitted to a .4 m radius and a .6 m opening.
        internal const float Radius = .4f * (DuctWorld.Width / .6f);
        internal readonly Vector3 Corner, Inward, Outward;
        internal readonly float CurveRadius;
        internal Vector3 Mouth => Corner - Inward * CurveRadius;
        internal Vector3 Center => Mouth + Outward * CurveRadius;

        internal DuctBend(Vector3 corner, Vector3 inward, Vector3 outward, float radius = Radius)
        {
            Corner = corner;
            Inward = inward;
            Outward = outward;
            CurveRadius = radius;
        }

        internal Vector3 Radial(float fraction)
        {
            float angle = fraction * Mathf.PI * .5f;
            return Inward * Mathf.Sin(angle) - Outward * Mathf.Cos(angle);
        }

        internal Vector3 At(float fraction) => Center + Radial(fraction) * CurveRadius;

        internal Vector3 ToRoute(Vector3 position)
        {
            Vector3 offset = position - Center;
            float x = Vector3.Dot(offset, -Outward);
            float z = Vector3.Dot(offset, Inward);
            if (x < 0 || z < 0) return position;
            float progress = Mathf.Atan2(z, x) / (Mathf.PI * .25f) - 1;
            return Corner + (progress < 0 ? Inward : Outward) * (progress * CurveRadius);
        }

        internal Vector3 FromRoute(Vector3 position)
        {
            Vector3 offset = position - Corner;
            float before = -Vector3.Dot(offset, Inward);
            float after = Vector3.Dot(offset, Outward);
            if (Mathf.Max(before, after) > CurveRadius) return position;
            float progress = after > before ? after : -before;
            return At(.5f + progress / (2 * CurveRadius));
        }
    }

    internal sealed class DuctLayout
    {
        internal const float Scale = 2.30f;
        internal readonly Dictionary<Point, DuctPoint> Points = new Dictionary<Point, DuctPoint>();
        internal readonly List<DuctEdge> Edges = new List<DuctEdge>();
        internal readonly Dictionary<Point, DuctBend> Bends = new Dictionary<Point, DuctBend>();
        internal readonly Dictionary<Point, DuctBend> RiserBends = new Dictionary<Point, DuctBend>();
        internal readonly List<DuctRiser> Risers = new List<DuctRiser>();
        internal readonly Dictionary<DuctEdge, DuctGrade> Grades = new Dictionary<DuctEdge, DuctGrade>();

        // Each removable connection belongs to a loop with an independent return path.
        internal static readonly DuctEdge[] Switchable =
        {
            new(Point.Flood, Point.Drain), new(Point.Recorder, Point.Tape),
            new(Point.Audit, Point.Tag), new(Point.Tray, Point.ReturnSplit)
        };
        internal int ClosedLink = -1;
        internal bool IsClosed(Point a, Point b)
        {
            if (ClosedLink < 0) return false;
            DuctEdge link = Switchable[ClosedLink];
            return a == link.A && b == link.B || a == link.B && b == link.A;
        }

        internal DuctLayout()
        {
            Add(Point.Hatch,          0,   0, "A00  TORN ENTRANCE");
            Add(Point.EntryRun,        0,  12, "A01  ENTRY DUCT");
            Add(Point.Split,          0,  25, "A02  SERVICE TEE");
            Add(Point.Junction,       0,  42, "A03  MAIN JUNCTION");
            Add(Point.West,         -18,  42, "R01  RETURN");
            Add(Point.ReturnSplit,  -35,  42, "R02  RETURN TEE", -3.4f);
            Add(Point.Relay,        -35,  62, "R03  ROUTE CHOICE", 4.6f);
            Add(Point.DeadChannel,  -35,  82, "R04  BLIND RETURN", 4.6f);
            Add(Point.Ledger,       -54,  42, "R05  TRIAL LEDGER", -3.4f);
            Add(Point.Booth,        -54,  70, "R06  MIRROR", -3.4f);
            Add(Point.Sump,         -54,  16, "R07  BLOOD TRAP", -3.4f);
            Add(Point.Tray,         -35,  16, "R08  KEY CACHE", -3.4f);
            Add(Point.East,          18,  42, "I01  INTAKE");
            Add(Point.IntakeSplit,   36,  42, "I02  INTAKE TEE", 5.8f);
            Add(Point.Backup,        36,  63, "I03  BLACKOUT", 5.8f);
            Add(Point.Aerial,        36,  90, "I04  INSPECTION SLIT", 5.8f);
            Add(Point.Bypass,        57,  42, "I05  EXIT ARROW", 5.8f);
            Add(Point.Shunt,         57,  67, "I06  FALSE EXIT", 9.5f);
            Add(Point.Recorder,      57,  19, "I07  READING BAY", 5.8f);
            Add(Point.Tape,          36,  19, "I08  TRIAL RECORD", 5.8f);
            Add(Point.North,          0,  60, "X01  EXHAUST");
            Add(Point.ExhaustSplit,   0,  77, "X02  EXHAUST TEE");
            Add(Point.Interlock,      0,  96, "X03  FINAL GATE");
            Add(Point.Fan,            0, 112, "X04  AUTOMATIC EXHAUST");
            Add(Point.Tag,          -17,  77, "X05  DUCT INSPECTION");
            Add(Point.Relief,       -17, 101, "X06  RELIEF LOUVER");
            Add(Point.Damper,        18,  77, "X07  PURGE ENTRY");
            Add(Point.Balance,       18, 104, "X08  PURGE SHELTER");
            Add(Point.Audit,        -17,  60, "X09  TRIAL ARCHIVE");
            Add(Point.South,         14,  25, "S01  SERVICE");
            Add(Point.ServiceSplit,  14,  10, "S02  SERVICE TEE");
            Add(Point.Isolation,     32,  10, "S03  COLD RUN", -3.8f);
            Add(Point.Freezer,       32, -16, "S04  COLD SHELTER", -3.8f);
            Add(Point.PocketTurn,    14, -13, "S05  LINED RETURN");
            Add(Point.Pocket,        14, -33, "S06  QUIET POCKET");
            Add(Point.SouthWest,    -14,  25, "S07  CONDENSATE");
            Add(Point.Valve,        -14,   4, "S08  FIRST MARK");
            Add(Point.Wash,         -32,   4, "S09  FILTER WASH");
            Add(Point.Flood,        -32, -19, "S10  OVERFLOW");
            Add(Point.Drain,        -14, -19, "S11  SECOND MARK");

            Link(Point.Hatch, Point.EntryRun, Point.Split, Point.Junction);
            Link(Point.Junction, Point.West);
            LinkGrade(Point.ReturnSplit, Point.West, "G01", wideElbow: false);
            LinkRiser(Point.ReturnSplit, Point.RelayRiserLow, Point.RelayRiserHigh, Point.Relay, "V01", "RETURN RISER");
            Link(Point.Relay, Point.DeadChannel);
            Link(Point.ReturnSplit, Point.Ledger, Point.Booth);
            Link(Point.Ledger, Point.Sump, Point.Tray, Point.ReturnSplit);
            Link(Point.Junction, Point.East);
            LinkRiser(Point.East, Point.IntakeRiserLow, Point.IntakeRiserHigh, Point.IntakeSplit, "V02", "INTAKE RISER");
            Link(Point.IntakeSplit, Point.Backup, Point.Aerial);
            Link(Point.IntakeSplit, Point.Bypass);
            LinkGrade(Point.Bypass, Point.Shunt, "G02", wideElbow: true);
            Link(Point.Bypass, Point.Recorder, Point.Tape, Point.IntakeSplit);
            Link(Point.Junction, Point.North, Point.ExhaustSplit, Point.Interlock, Point.Fan);
            Link(Point.North, Point.Audit, Point.Tag, Point.Relief);
            Link(Point.ExhaustSplit, Point.Tag);
            Link(Point.ExhaustSplit, Point.Damper, Point.Balance);
            Link(Point.Split, Point.South, Point.ServiceSplit);
            LinkRiser(Point.Isolation, Point.ColdRiserLow, Point.ColdRiserHigh, Point.ServiceSplit, "V03", "COLD DROP");
            Link(Point.Isolation, Point.Freezer);
            Link(Point.ServiceSplit, Point.PocketTurn, Point.Pocket);
            Link(Point.Split, Point.SouthWest, Point.Valve, Point.Wash, Point.Flood, Point.Drain, Point.Valve);

            foreach (DuctPoint point in Points.Values)
            {
                if (point.Exits.Count != 2 || RiserBends.ContainsKey(point.Id)) continue;
                Vector3 inward = -HorizontalDirection(point.Id, point.Exits[0]);
                Vector3 outward = HorizontalDirection(point.Id, point.Exits[1]);
                if (Mathf.Abs(Vector3.Dot(inward, outward)) > .01f) continue;
                // Enter from whichever side makes the original left-hand mesh fit.
                if (Vector3.Dot(Vector3.Cross(Vector3.up, inward), outward) > 0)
                    (inward, outward) = (-outward, -inward);
                Bends.Add(point.Id, new DuctBend(point.Position, inward, outward));
            }
        }

        internal DuctPoint this[Point id] => Points[id];

        internal Vector3 HorizontalDirection(Point from, Point to) =>
            Vector3.ProjectOnPlane(this[to].Position - this[from].Position, Vector3.up).normalized;

        internal float CollisionInset(Point point) => RiserBends.TryGetValue(point, out DuctBend bend) ? bend.CurveRadius :
            Bends.ContainsKey(point) ? DuctBend.Radius : DuctWorld.Half;

        internal float PortInset(Point point) => this[point].Exits.Count >= 3 ? DuctWorld.JunctionInset : CollisionInset(point);

        internal Vector3 ToRoute(Vector3 position)
        {
            Point point = Nearest(position);
            if (Bends.TryGetValue(point, out DuctBend bend))
                return bend.ToRoute(position);
            if (RiserBends.TryGetValue(point, out bend) && (position - bend.Corner).sqrMagnitude < 1.15f)
                return bend.ToRoute(position);
            foreach (DuctGrade grade in Grades.Values)
                if (grade.TryMap(position, true, out Vector3 mapped)) return mapped;
            return position;
        }

        internal Vector3 FromRoute(Vector3 position)
        {
            Point point = Nearest(position);
            if (Bends.TryGetValue(point, out DuctBend bend) || RiserBends.TryGetValue(point, out bend))
                return bend.FromRoute(position);
            foreach (DuctGrade grade in Grades.Values)
                if (grade.TryMap(position, false, out Vector3 mapped)) return mapped;
            return position;
        }

        private void Add(Point id, int x, int z, string mark, float height = 0) =>
            Points.Add(id, new DuctPoint(id, new Vector3(x * Scale, height, z * Scale), mark));

        private void LinkRiser(Point lowerDuct, Point low, Point high, Point upperDuct, string code, string title)
        {
            Vector3 lower = this[lowerDuct].Position;
            Vector3 upper = this[upperDuct].Position;
            Vector3 middle = (lower + upper) * .5f;
            Vector3 lowCorner = new Vector3(middle.x, lower.y, middle.z);
            Vector3 highCorner = new Vector3(middle.x, upper.y, middle.z);
            Vector3 heading = Vector3.ProjectOnPlane(upper - lower, Vector3.up).normalized;
            var riser = new DuctRiser(low, high, lowCorner, highCorner, heading, code, title);
            Risers.Add(riser);
            RiserBends.Add(low, riser.Bottom);
            RiserBends.Add(high, riser.Top);
            Points.Add(low, new DuctPoint(low, lowCorner, code + "  " + title));
            Points.Add(high, new DuctPoint(high, highCorner, code + "  " + title));
            Link(lowerDuct, low, high, upperDuct);
        }

        private void LinkGrade(Point low, Point high, string code, bool wideElbow)
        {
            Link(low, high);
            Grades.Add(new DuctEdge(low, high), new DuctGrade(this[low], this[high], code, wideElbow));
        }

        private void Link(params Point[] path)
        {
            for (int i = 1; i < path.Length; i++)
            {
                Point a = path[i - 1];
                Point b = path[i];
                Points[a].Exits.Add(b);
                Points[b].Exits.Add(a);
                Edges.Add(new DuctEdge(a, b));
            }
        }

        internal Point Nearest(Vector3 position)
        {
            float best = float.MaxValue;
            Point nearest = Point.Hatch;
            foreach (DuctPoint point in Points.Values)
            {
                float distance = (point.Position - position).sqrMagnitude;
                if (distance >= best) continue;
                nearest = point.Id;
                best = distance;
            }
            return nearest;
        }

        internal DuctEdge NearestEdge(Vector3 position)
        {
            float best = float.MaxValue;
            DuctEdge nearest = Edges[0];
            foreach (DuctEdge edge in Edges)
            {
                Vector3 a = this[edge.A].Position;
                Vector3 ab = this[edge.B].Position - a;
                float t = Mathf.Clamp01(Vector3.Dot(position - a, ab) / ab.sqrMagnitude);
                float distance = (position - a - ab * t).sqrMagnitude;
                if (distance >= best) continue;
                nearest = edge;
                best = distance;
            }
            return nearest;
        }

        internal Point NextStep(Point from, Point to, bool fanOpen)
        {
            if (from == to) return to;
            var seen = new HashSet<Point> { from };
            var queue = new Queue<(Point node, Point first)>();
            foreach (Point exit in this[from].Exits)
            {
                if (IsClosed(from, exit) || exit == Point.Fan && !fanOpen) continue;
                queue.Enqueue((exit, exit));
                seen.Add(exit);
            }
            while (queue.Count != 0)
            {
                var (node, first) = queue.Dequeue();
                if (node == to) return first;
                foreach (Point exit in this[node].Exits)
                {
                    if (IsClosed(node, exit) || exit == Point.Fan && !fanOpen) continue;
                    if (seen.Add(exit)) queue.Enqueue((exit, first));
                }
            }
            return from;
        }

        internal float Distance(Point from, Point to)
        {
            var remaining = new HashSet<Point>(Points.Keys);
            var distances = new Dictionary<Point, float>();
            foreach (Point point in remaining) distances[point] = float.PositiveInfinity;
            distances[from] = 0;
            while (remaining.Count > 0)
            {
                Point next = from;
                float best = float.PositiveInfinity;
                foreach (Point candidate in remaining)
                {
                    if (distances[candidate] >= best) continue;
                    next = candidate;
                    best = distances[candidate];
                }
                if (float.IsPositiveInfinity(best) || next == to) return best;
                remaining.Remove(next);
                foreach (Point exit in this[next].Exits)
                {
                    if (IsClosed(next, exit)) continue;
                    float length = Vector3.Distance(this[next].Position, this[exit].Position);
                    if (Grades.TryGetValue(new DuctEdge(next, exit), out DuctGrade grade) ||
                        Grades.TryGetValue(new DuctEdge(exit, next), out grade)) length = grade.RouteLength;
                    length -= BendCut(next) + BendCut(exit);
                    distances[exit] = Mathf.Min(distances[exit], best + length);
                }
            }
            return float.PositiveInfinity;
        }

        private float BendCut(Point point) => Bends.ContainsKey(point) || RiserBends.ContainsKey(point)
            ? CollisionInset(point) * (1 - Mathf.PI * .25f) : 0;
    }
}
