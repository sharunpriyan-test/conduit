using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctSurveyMap
    {
        // The survey uses the world meshes. These sections locate pencil strokes on their floors.
        private readonly struct Section
        {
            internal readonly Vector3 Center, Right, Up, Forward;

            internal Section(Vector3 center, Vector3 forward, Vector3 right)
            {
                Center = center;
                Forward = forward;
                Right = right;
                Up = Vector3.Cross(forward, right).normalized;
            }

            internal Vector3 Surface(float across, float height) => Center + Right * across + Up * height;
        }

        private static Section SectionAt(Passage path, float progress)
        {
            Vector3 forward = path.TangentAt(progress);
            Vector3 right = Vector3.Cross(Vector3.up, path.Riser == null ? forward : path.Riser.Heading).normalized;
            Vector3 center = path.At(progress);
            if (path.Riser != null)
                center += (Vector3.up - Vector3.Cross(forward, right)) * (DuctWorld.Height * .5f);
            return new Section(center, forward, right);
        }

        private void AddInk(SurveyPencil.Trace trace)
        {
            Passage path = trace.Passage;
            Section a = SectionAt(path, trace.Start);
            Color inkColor = InkColor.linear;
            for (int i = Mathf.FloorToInt(trace.Start) + 1; i < trace.End; i++)
            {
                Section b = SectionAt(path, i);
                InkStrip(a, b, inkColor);
                a = b;
            }
            Section end = SectionAt(path, trace.End);
            InkStrip(a, end, inkColor);
            Vector3 cap = end.Surface(0, InkHeight + .002f);
            Vector3 width = end.Right * .17f, length = end.Forward * .13f;
            Quad(cap - width, cap - length, cap + width, cap + length, inkColor);
        }

        private void InkStrip(Section a, Section b, Color color) =>
            Quad(a.Surface(-.17f, InkHeight), b.Surface(-.17f, InkHeight),
                b.Surface(.17f, InkHeight), a.Surface(.17f, InkHeight), color, a.Up, b.Up);
    }
}
