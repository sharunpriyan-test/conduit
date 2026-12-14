using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        internal static readonly Vector3 TestRoomOrigin = new Vector3(275, 0, 165);
        internal static Vector3 TestRoomSpawn => TestRoomOrigin + Vector3.back * 1.9f;
        internal static Vector3 TestConsole => TestRoomOrigin + Vector3.forward * 2.78f;

        internal void BuildTestRoom(Transform owner)
        {
            Transform room = Group("Duct maintenance test chamber", owner, TestRoomOrigin, Quaternion.identity);
            Surface("Workshop deck", new Vector3(0, -.12f, 0), new Vector3(8, .24f, 7.4f), asphalt);
            Surface("Ceiling", new Vector3(0, 2.96f, 0), new Vector3(8, .18f, 7.4f), painted);
            Surface("North bulkhead", new Vector3(0, 1.43f, 3.65f), new Vector3(8, 2.86f, .18f), painted);
            Surface("South bulkhead", new Vector3(0, 1.43f, -3.65f), new Vector3(8, 2.86f, .18f), painted);
            foreach (int side in new[] { -1, 1 })
            {
                Surface("Side panel", new Vector3(side * 3.95f, 1.43f, 0), new Vector3(.18f, 2.86f, 7.4f), painted);
                Box("Workshop floor stripe", room, new Vector3(side * .9f, .004f, -.40f),
                    new Vector3(.05f, .008f, 6.1f), warning, Quaternion.identity);
                for (int bay = -2; bay <= 2; bay += 2)
                    Box("Bulkhead stiffener", room, new Vector3(side * 3.82f, 1.44f, bay),
                        new Vector3(.11f, 2.86f, .09f), riserMetal, Quaternion.identity);
                AddMesh("Return grille from kit", room, new Vector3(side * 2.62f, .87f, 3.54f),
                    new Vector3(2.2f, 1.65f, 1), Quaternion.Euler(0, 180, 0), grille, ductMetal);
                MountCoveredStrip(room, new Vector3(side * 2.0f, 2.869f, 1.15f), Quaternion.identity);
                Lamp(room, new Vector3(side * 2.0f, 2.4f, 1.15f), pale.color, .95f, 5.8f);
            }
            Lamp(room, new Vector3(0, 2.18f, -2.45f), blue.color, .59f, 5.4f);
            Surface("Test console pedestal", new Vector3(0, .43f, 2.93f), new Vector3(1.64f, .86f, .62f), asphalt);
            FormedCase("Test console formed bezel", room, new Vector3(0, .66f, 2.604f),
                new Vector3(1.43f, .34f, .056f), caseFinish);
            FormedCase("Recessed control fascia", room, new Vector3(0, .66f, 2.577f),
                new Vector3(1.34f, .26f, .016f), rubberEdge);
            FormedCase("Depressed ready indicator", room, new Vector3(-.55f, .71f, 2.555f),
                new Vector3(.065f, .056f, .028f), green);
            Text(room, "E  OPEN TEST CONSOLE", new Vector3(.06f, .66f, 2.565f),
                new Color(.83f, .95f, .8f), 1.02f, .083f, route: true);
            Box("Test chamber sign", room, new Vector3(0, 1.6f, 3.526f),
                new Vector3(3.62f, .36f, .055f), asphalt, Quaternion.identity);
            Text(room, "DUCT MAINTENANCE TEST ROOM", new Vector3(0, 1.60f, 3.489f),
                new Color(.88f, .93f, .81f), 3.27f, .19f, route: true);

            void Surface(string name, Vector3 at, Vector3 size, Material material)
            {
                Box(name, room, at, size, material, Quaternion.identity);
                Collider(room, at, size);
            }
        }
    }
}
