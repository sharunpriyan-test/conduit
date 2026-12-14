using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private Transform escapeLadder, hangingGrille;
        internal Transform Breach { get; private set; }
        internal Transform BrokenGrille => hangingGrille;

        private void BuildBreach(Transform pivot)
        {
            Breach = Group("Torn shaft opening", pivot, Vector3.back * Half, Quaternion.identity);
            Transform shaft = Group("Lift shaft beyond the lip", Breach, Vector3.zero, Quaternion.identity);
            Box("Concrete across shaft", shaft, new Vector3(0, -.6f, -4.2f), new Vector3(5, 11, .18f), painted, Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
            {
                Box("Shaft return", shaft, new Vector3(side * 2.35f, 0, -2), new Vector3(.17f, 10, 4.5f), asphalt, Quaternion.identity);
                Box("Vertical guide", shaft, new Vector3(side * .94f, 0, -3.8f), new Vector3(.14f, 10, .13f), riserMetal, Quaternion.identity);
                Box("Bent jamb", Breach, new Vector3(side * .652f, .52f, .01f), new Vector3(.095f, 1.04f, .12f), lipMetal,
                    Quaternion.Euler(0, side * 11, side * 3));
                for (int i = 0; i < 5; i++)
                {
                    float reach = .075f + .045f * ((i * 7 + side) % 4);
                    Box("Ripped sheet metal", Breach, new Vector3(side * (.679f - reach * .28f), .11f + i * .193f, -.064f),
                        new Vector3(reach, .164f, .015f), riserMetal, Quaternion.Euler(11 * i, side * (20 + i * 11), side * (i * 13 - 15)));
                }
            }
            for (int i = -2; i <= 2; i++)
                Box("Crossbeam", shaft, new Vector3(0, i * 1.64f - .39f, -3.76f),
                    new Vector3(4.5f, .15f, .21f), caseFinish, Quaternion.Euler(0, 0, -5));
            Box("Strip behind shaft", shaft, new Vector3(-.41f, .72f, -3.66f), new Vector3(.8f, .074f, .05f), ember, Quaternion.identity);
            Lamp(shaft, new Vector3(-.32f, .68f, -3), new Color(1, .28f, .12f), 2.8f, 4.2f);
            Box("Fractured sill", Breach, new Vector3(0, .046f, .068f), new Vector3(Width, .096f, .19f), grateMetal, Quaternion.Euler(0, 3, 2));
            hangingGrille = Group("Grille twisted off its hinges", Breach, new Vector3(.58f, .95f, -.08f), Quaternion.identity);
            for (int i = 0; i < 9; i++)
                Box("Buckled slat", hangingGrille, new Vector3(-.54f, -i * .098f, .022f * i), new Vector3(1.08f, .045f, .022f),
                    grateMetal, Quaternion.Euler(i * 4, 3 * i, -i * 2));
            Box("Loose hinge", hangingGrille, new Vector3(0, -.41f, .1f), new Vector3(.061f, .91f, .053f), lipMetal, Quaternion.Euler(-13, 0, 0));
            escapeLadder = Group("Retractable escape ladder", Breach, Vector3.zero, Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
                Box("Ladder rail", escapeLadder, new Vector3(.03f + side * .27f, -1.7f, -.50f), new Vector3(.044f, 3.5f, .052f), grateMetal, Quaternion.identity);
            for (int i = 0; i < 10; i++)
                Box("Rung", escapeLadder, new Vector3(.03f, -.17f - i * .34f, -.50f), new Vector3(.53f, .038f, .05f), lipMetal, Quaternion.identity);
            MoveBreach(0, 0);
        }

        internal void MoveBreach(float swing, float drop)
        {
            hangingGrille.localRotation = Quaternion.Euler(12, -65 + 12 * swing, 39 + swing * 15);
            escapeLadder.localPosition = Vector3.up * (.15f + 4.4f * (1 - drop));
        }

        internal Transform VictimNeck(Transform chest)
        {
            Transform mount = Group("Participant collar", chest, Vector3.zero, Quaternion.identity);
            Oval("Neck", mount, Vector3.up * .136f, new Vector3(.113f, .208f, .118f), cadaverSkin);
            return mount;
        }
    }
}
