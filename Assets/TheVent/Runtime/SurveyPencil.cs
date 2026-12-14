using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class SurveyPencil
    {
        internal struct Trace
        {
            internal DuctSurveyMap.Passage Passage;
            internal float Start, End;

            internal Trace(DuctSurveyMap.Passage passage, float progress)
            {
                Passage = passage;
                Start = End = progress;
            }
        }

        // A continuous drag along an edge uses a single interval, including if the player doubles back.
        private const int TraceLimit = 512;
        private readonly List<Trace> traces = new(128);
        private readonly List<int> strokes = new(64);
        private readonly List<Trace> visible = new(64);
        private bool changed = true;
        private int activeTrace = -1;
        private bool hasStroke;
        private float lastProgress;
        internal IReadOnlyList<Trace> Traces => traces;
        internal bool CanUndo => strokes.Count > 0;
        internal uint Revision { get; private set; }
        internal IReadOnlyList<Trace> Visible
        {
            get
            {
                if (changed) MergeTraces();
                return visible;
            }
        }
        internal DuctSurveyMap.Passage Preferred => activeTrace >= 0 ? traces[activeTrace].Passage : null;

        internal void Plot(DuctSurveyMap.Passage passage, float progress, float joinRadius)
        {
            if (passage == null)
            {
                activeTrace = -1;
                return;
            }
            if (Preferred == passage) Extend(progress);
            else
            {
                if (traces.Count >= TraceLimit) return;
                float start = progress;
                if (Preferred != null && TryJoin(Preferred, passage, lastProgress, progress, joinRadius, out float exit, out float entry))
                {
                    Extend(exit);
                    start = entry;
                }
                if (!hasStroke)
                {
                    strokes.Add(traces.Count);
                    hasStroke = true;
                }
                activeTrace = traces.Count;
                traces.Add(new Trace(passage, start));
                changed = true;
                Revision++;
                Extend(progress);
            }
            lastProgress = progress;
        }

        private void Extend(float progress)
        {
            Trace trace = traces[activeTrace];
            if (progress < trace.Start) trace.Start = progress;
            else if (progress > trace.End) trace.End = progress;
            else return;
            traces[activeTrace] = trace;
            changed = true;
            Revision++;
        }

        private void MergeTraces()
        {
            visible.Clear();
            foreach (Trace trace in traces)
            {
                Trace combined = trace;
                for (int i = visible.Count - 1; i >= 0; i--)
                {
                    Trace other = visible[i];
                    if (other.Passage != trace.Passage || other.End < combined.Start || other.Start > combined.End) continue;
                    combined.Start = Mathf.Min(other.Start, combined.Start);
                    combined.End = Mathf.Max(other.End, combined.End);
                    visible.RemoveAt(i);
                }
                visible.Add(combined);
            }
            changed = false;
        }

        private static bool TryJoin(DuctSurveyMap.Passage from, DuctSurveyMap.Passage to, float a, float b,
            float radius, out float exit, out float entry)
        {
            exit = Vector3.SqrMagnitude(from.At(a) - from.Points[0]) <
                Vector3.SqrMagnitude(from.At(a) - from.Points[^1]) ? 0 : from.Points.Length - 1;
            entry = Vector3.SqrMagnitude(to.At(b) - to.Points[0]) <
                Vector3.SqrMagnitude(to.At(b) - to.Points[^1]) ? 0 : to.Points.Length - 1;
            Vector3 landing = from.At(exit);
            return (landing - to.At(entry)).sqrMagnitude < .01f &&
                (landing - from.At(a)).sqrMagnitude <= radius * radius &&
                (landing - to.At(b)).sqrMagnitude <= radius * radius;
        }

        internal void Lift()
        {
            activeTrace = -1;
            hasStroke = false;
        }

        internal void Undo()
        {
            Lift();
            if (strokes.Count == 0) return;
            int start = strokes[^1];
            traces.RemoveRange(start, traces.Count - start);
            strokes.RemoveAt(strokes.Count - 1);
            changed = true;
            Revision++;
        }

        internal void Clear()
        {
            Lift();
            traces.Clear();
            strokes.Clear();
            changed = true;
            Revision++;
        }
    }
}
