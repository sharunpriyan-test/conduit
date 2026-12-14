using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class DuctGrade
    {
        // Radius and angle of the fitted 45 degree kit elbows.
        internal const float Radius = .3658f * (DuctWorld.Height / .4f);
        internal const float Angle = Mathf.PI * .25f;
        internal const float Diagonal = .70710678f;
        private const float HalfHeight = DuctWorld.Height * .5f;
        private const float Outer = Radius + HalfHeight;
        private const float Inner = Radius - HalfHeight;
        internal static readonly Vector3 Slant = new Vector3(0, Diagonal, Diagonal);
        internal readonly Point Low, High;
        internal readonly Vector3 Origin, Heading, Right;
        internal readonly float Run, Rise, Start, End, Span;
        internal readonly string Code;
        internal readonly bool WideElbow;

        internal DuctGrade(DuctPoint low, DuctPoint high, string code, bool wideElbow)
        {
            Low = low.Id;
            High = high.Id;
            Origin = low.Position;
            Vector3 difference = high.Position - low.Position;
            Rise = difference.y;
            Vector3 horizontal = Vector3.ProjectOnPlane(difference, Vector3.up);
            Run = horizontal.magnitude;
            Heading = horizontal / Run;
            Right = Vector3.Cross(Vector3.up, Heading);
            Span = Rise - 2 * Radius * (1 - Diagonal);
            float elbowSpan = 2 * Radius * Diagonal + Span;
            Start = (Run - elbowSpan) * .5f;
            End = Start + elbowSpan;
            Code = code;
            WideElbow = wideElbow;
        }

        internal float RouteLength => Run - (End - Start) + 2 * Radius * Angle + Span / Diagonal;
        internal float StraightLength => Span / Diagonal;
        internal float FloorRampStart => Start + Outer * Diagonal;
        internal float FloorRampEnd => End - Inner * Diagonal;
        internal Vector3 BottomMouth => new Vector3(0, HalfHeight, Start);
        internal Vector3 LowerDiagonalMouth => BottomMouth + new Vector3(0, Radius * (1 - Diagonal), Radius * Diagonal);
        internal Vector3 TopMouth => new Vector3(0, Rise + HalfHeight, End);
        internal Vector3 FloorAt(float along) => Origin + Heading * along + Vector3.up * FloorHeight(along);

        internal bool TryFloorDelta(Vector3 at, Vector3 movement, out float delta)
        {
            float along = Vector3.Dot(at - Origin, Heading);
            float floor = FloorHeight(along);
            delta = 0;
            if (along < Start - .3f || along > End + .3f || Mathf.Abs(at.y - Origin.y - floor) > .25f ||
                Mathf.Abs(Vector3.Dot(at - Origin, Right)) > DuctWorld.Half) return false;
            delta = FloorHeight(along + Vector3.Dot(movement, Heading)) - floor;
            return true;
        }

        internal bool TryMap(Vector3 position, bool toRoute, out Vector3 mapped)
        {
            Vector3 relative = position - Origin;
            float along = Vector3.Dot(relative, Heading);
            float level = Mathf.Clamp01(along / Run) * Rise;
            float floor = FloorHeight(along);
            mapped = position;
            if (along < 0 || along > Run || Mathf.Abs(Vector3.Dot(relative, Right)) > DuctWorld.Half + .15f ||
                Mathf.Abs(relative.y - (toRoute ? floor : level)) > .32f) return false;
            // Creature routing uses the same graph edge whether the crawl is flat or pitched.
            mapped = position + Vector3.up * (toRoute ? level - floor : floor - level);
            return true;
        }

        internal float FloorHeight(float along)
        {
            if (along <= Start) return 0;
            if (along >= End) return Rise;
            float fromStart = along - Start;
            if (fromStart < Outer * Diagonal)
                return Outer - Mathf.Sqrt(Outer * Outer - fromStart * fromStart);
            float fromEnd = End - along;
            if (fromEnd < Inner * Diagonal)
                return Rise - Inner + Mathf.Sqrt(Inner * Inner - fromEnd * fromEnd);
            return fromStart + Outer * (1 - 2 * Diagonal);
        }
    }
}
