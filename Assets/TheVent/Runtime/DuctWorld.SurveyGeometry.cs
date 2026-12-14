using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        internal enum SurveyCut { None, Roof, Shaft, RiserLower, RiserUpper, SlopeLower, SlopeUpper }

        internal readonly struct SurveyPiece
        {
            internal readonly MeshFilter Source;
            internal readonly MeshRenderer Renderer;
            internal readonly SurveyCut Cut;

            internal SurveyPiece(Transform piece, SurveyCut cut)
            {
                Source = piece.GetComponent<MeshFilter>();
                Renderer = piece.GetComponent<MeshRenderer>();
                Cut = cut;
            }
        }

        private readonly Dictionary<DuctEdge, List<SurveyPiece>> surveyEdges = new();
        private readonly Dictionary<Point, List<SurveyPiece>> surveyFittings = new();
        private readonly HashSet<Point> surveyPoints = new();
        private List<SurveyPiece> collectingSurveyPieces;

        private void BuildSurveyedDucts()
        {
            foreach (DuctEdge edge in layout.Edges)
            {
                collectingSurveyPieces = new List<SurveyPiece>();
                surveyEdges.Add(edge, collectingSurveyPieces);
                BuildEdge(edge);
            }
            foreach (DuctPoint point in layout.Points.Values)
            {
                collectingSurveyPieces = new List<SurveyPiece>();
                surveyFittings.Add(point.Id, collectingSurveyPieces);
                BuildPoint(point);
            }
            collectingSurveyPieces = null;
        }

        internal void SurveyPieces(HashSet<DuctEdge> surveyed, List<SurveyPiece> output)
        {
            output.Clear();
            surveyPoints.Clear();
            foreach (DuctEdge edge in layout.Edges)
            {
                if (!surveyed.Contains(edge)) continue;
                output.AddRange(surveyEdges[edge]);
                if (surveyPoints.Add(edge.A)) output.AddRange(surveyFittings[edge.A]);
                if (surveyPoints.Add(edge.B)) output.AddRange(surveyFittings[edge.B]);
            }
        }

        private Transform AddSurveyMesh(string name, Transform parent, Vector3 at, Vector3 size, Quaternion rotation,
            Mesh mesh, Material material, SurveyCut cut)
        {
            Transform piece = AddMesh(name, parent, at, size, rotation, mesh, material);
            collectingSurveyPieces?.Add(new SurveyPiece(piece, cut));
            return piece;
        }

        private Transform SurveyBox(string name, Transform parent, Vector3 at, Vector3 size, Material material) =>
            AddSurveyMesh(name, parent, at, size, Quaternion.identity, cube, material, SurveyCut.None);
    }
}
