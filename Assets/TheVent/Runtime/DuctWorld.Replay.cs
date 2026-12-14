using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private Transform looseGrille, grilleLatch;
        internal Transform IntakeGrille => looseGrille;
        internal Vector3 LooseGrillePosition => looseGrille.position;

        private void BuildLooseGrille()
        {
            Vector3 at = layout[Point.Junction].Position + Vector3.right * 4.25f;
            looseGrille = Group("Loose intake floor grille", Root, at, Quaternion.LookRotation(Vector3.right));
            Box("Inset maintenance plate", looseGrille, new Vector3(0, .017f, 0),
                new Vector3(1.30f, .031f, .79f), asphalt, Quaternion.identity);
            for (int bar = -4; bar <= 4; bar++)
                Box("Loose grille rib", looseGrille, new Vector3(0, .035f, bar * .081f),
                    new Vector3(1.25f, .023f, .023f), grateMetal, Quaternion.identity);
            grilleLatch = Box("Spring latch", looseGrille, new Vector3(.50f, .061f, -.29f),
                new Vector3(.144f, .035f, .14f), pale, Quaternion.identity);
            Transform tag = Group("Loose grille marker", looseGrille, new Vector3(.671f, .52f, 0), Quaternion.Euler(0, 90, 0));
            Text(tag, "I01   FLOOR LATCH", Vector3.back * .008f, pale.color, .60f, .060f, route: true);
        }

        internal void SetLooseGrille(bool secured, float shake)
        {
            looseGrille.localRotation = Quaternion.Euler(shake, 90, 0);
            grilleLatch.localRotation = Quaternion.Euler(0, secured ? 90 : 0, 0);
        }

        private void BuildReliefFloorGrille()
        {
            Vector3 at = layout[Point.Relief].Position - Vector3.forward * .82f;
            Transform frame = Group("Blind relief louver floor grille", Root, at, Quaternion.identity);
            Box("Black backing", frame, new Vector3(0, .011f, 0), new Vector3(1.09f, .018f, .91f), asphalt, Quaternion.identity);
            for (int i = -5; i <= 5; i++)
                Box("Relief grille blade", frame, new Vector3(0, .026f, i * .077f),
                    new Vector3(1.03f, .023f, .027f), grateMetal, Quaternion.Euler(22, 0, 0));
        }

    }
}
