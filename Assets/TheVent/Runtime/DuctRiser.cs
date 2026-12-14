using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class DuctRiser
    {
        internal const float LandingReach = .46f;
        private const float FloorClearance = .023f;
        private const float Lift = .15f;
        private const float Radius = .4f * DuctWorld.Height / .6f;
        internal const float ArcLength = Radius * Mathf.PI * .5f;
        internal readonly Point Low, High;
        internal readonly DuctBend Bottom, Top;
        internal readonly Vector3 Heading;
        internal readonly string Code, Title;
        internal Vector3 RungSide => Vector3.Cross(Heading, Vector3.up);
        internal Vector3 ShaftMouth => Bottom.At(1) + Vector3.up * (DuctWorld.Height * .5f);
        internal const float RungFirst = .15f, RungSpacing = .29f, RungEndInset = .08f, RungFace = .545f;
        internal float ShaftLength => Top.Mouth.y - Bottom.At(1).y;
        internal float Length => (LandingReach + ArcLength) * 2 + ShaftLength;

        internal DuctRiser(Point low, Point high, Vector3 bottom, Vector3 top, Vector3 heading, string code, string title)
        {
            Low = low;
            High = high;
            Heading = heading;
            Code = code;
            Title = title;
            Bottom = new DuctBend(bottom, heading, Vector3.up, Radius);
            Top = new DuctBend(top, Vector3.up, heading, Radius);
        }

        internal Vector3 Landing(bool upper) => upper ? Top.At(1) + Heading * LandingReach : Bottom.Mouth - Heading * LandingReach;

        internal bool NearLanding(Vector3 at, bool upper)
        {
            Vector3 offset = at - Landing(upper);
            Vector3 outward = upper ? Heading : -Heading;
            float approach = Vector3.Dot(offset, outward);
            return Mathf.Abs(offset.y) < .29f && approach > -.15f && approach < 1.07f &&
                Mathf.Abs(Vector3.Dot(offset, Vector3.Cross(Vector3.up, Heading))) < .54f;
        }

        internal float GuideYaw(float distance, bool enteredAbove)
        {
            Vector3 direction = enteredAbove ? -Heading : Heading;
            float facing = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float grip = Mathf.SmoothStep(0, 1, Mathf.Min(distance, Length - distance) / (LandingReach + ArcLength));
            return facing + (enteredAbove ? 90 : -90) * grip;
        }

        internal Vector3 At(float distance)
        {
            float clearance = FloorClearance + Lift * Mathf.SmoothStep(0, 1, Mathf.Min(distance, Length - distance) / LandingReach);
            return DuctPathAt(distance) + Vector3.up * clearance;
        }

        internal Vector3 DuctPathAt(float distance)
        {
            float fromLowMouth = distance - LandingReach;
            float fromHighMouth = fromLowMouth - ArcLength - ShaftLength - ArcLength;
            Vector3 at;
            if (fromLowMouth < 0)
                at = Bottom.Mouth + Heading * fromLowMouth;
            else if (fromLowMouth < ArcLength)
                at = Bottom.At(fromLowMouth / ArcLength);
            else if (fromHighMouth < -ArcLength)
                at = Bottom.At(1) + Vector3.up * (fromLowMouth - ArcLength);
            else if (fromHighMouth < 0)
                at = Top.At(1 + fromHighMouth / ArcLength);
            else
                at = Top.At(1) + Heading * fromHighMouth;

            return at;
        }
    }
}
