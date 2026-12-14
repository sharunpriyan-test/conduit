using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private readonly Transform[] shutters = new Transform[DuctLayout.Switchable.Length];
        private readonly List<(Renderer renderer, Vector3 center, float radius)> shellPieces = new();
        private Vector3 lastStreamCenter = Vector3.positiveInfinity;
        private bool lastEconomy;

        private void BuildRouteShutters()
        {
            for (int i = 0; i < shutters.Length; i++)
            {
                DuctEdge link = DuctLayout.Switchable[i];
                Transform pair = Group("Reroute " + link.A, Root, Vector3.zero, Quaternion.identity);
                shutters[i] = pair;
                for (int end = 0; end < 2; end++)
                {
                    Point from = end == 0 ? link.A : link.B;
                    Point to = end == 0 ? link.B : link.A;
                    Vector3 direction = layout.HorizontalDirection(from, to);
                    Transform shutter = Group("Closed damper", pair, layout[from].Position + direction * 2.85f,
                        Quaternion.LookRotation(direction));
                    FormedCase("Steel damper", shutter, Vector3.up * .52f, new Vector3(Width, Height, .12f), caseFinish);
                    Collider(shutter, Vector3.up * .52f, new Vector3(Width, Height, .14f));
                    for (int j = 0; j < 6; j++)
                        FormedCase("Louver", shutter, new Vector3(0, .096f + j * .16f, -.078f),
                            new Vector3(1.29f, .126f, .058f), grateMetal).localRotation = Quaternion.Euler(-13, 0, 0);
                    FormedCase("Closed indicator", shutter, new Vector3(0, .58f, -.13f), new Vector3(.84f, .18f, .025f), rubberEdge);
                    Text(shutter, "DIVERT", new Vector3(0, .58f, -.152f), new Color(1, .36f, .12f), .57f, .104f, route: true);
                    for (int side = -1; side <= 1; side += 2)
                        FormedCase("Alarm lens", shutter, new Vector3(side * .49f, .58f, -.13f), new Vector3(.047f, .132f, .032f), ember);
                }
                pair.gameObject.SetActive(false);
            }
        }

        internal void SetRoute(int index)
        {
            layout.ClosedLink = index;
            for (int i = 0; i < shutters.Length; i++)
                if (shutters[i].gameObject.activeSelf != (i == index)) shutters[i].gameObject.SetActive(i == index);
        }

        internal void IndexShell()
        {
            foreach (var passage in surveyEdges.Values) Index(passage);
            foreach (var fitting in surveyFittings.Values) Index(fitting);
            void Index(List<SurveyPiece> pieces)
            {
                foreach (SurveyPiece piece in pieces)
                {
                    Bounds bounds = piece.Renderer.bounds;
                    shellPieces.Add((piece.Renderer, bounds.center, bounds.extents.magnitude));
                }
            }
        }

        internal void StreamDucts(Vector3 eye, bool economy)
        {
            // Keep collision and survey data resident. Unity frustum-culls the remaining nearby pieces.
            if ((eye - lastStreamCenter).sqrMagnitude < 4 && lastEconomy == economy) return;
            lastStreamCenter = eye;
            lastEconomy = economy;
            foreach (var (renderer, center, radius) in shellPieces)
            {
                float reach = (economy ? 25 : 35) + radius;
                bool skip = (center - eye).sqrMagnitude > reach * reach;
                if (renderer.forceRenderingOff != skip) renderer.forceRenderingOff = skip;
            }
        }
    }
}
