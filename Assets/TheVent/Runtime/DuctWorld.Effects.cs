using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        // One small grid per animated surface, reused at every trigger.
        internal sealed class FlexPanel
        {
            private const int Across = 12, Along = 32;
            internal readonly Transform Root;
            private readonly Mesh mesh;
            private readonly Vector3[] vertices = new Vector3[(Across + 1) * (Along + 1)];
            private readonly float[] window;
            private float nextPose;

            internal FlexPanel(DuctWorld world, Transform parent, Material metal)
            {
                mesh = world.OwnMesh(new Mesh { name = "Rolled duct skin" });
                mesh.MarkDynamic();
                var uv = new Vector2[vertices.Length];
                window = new float[vertices.Length];
                var tri = new int[6 * Across * Along];
                int t = 0;
                for (int row = 0; row <= Along; row++)
                for (int column = 0; column <= Across; column++)
                {
                    int i = row * (Across + 1) + column;
                    float x = column / (float)Across, z = row / (float)Along;
                    vertices[i] = new Vector3(x - .5f, 0, z - .5f);
                    uv[i] = new Vector2(x, z * 4);
                    window[i] = Mathf.Sin(x * Mathf.PI) * Mathf.Clamp01(Mathf.Min(z, 1 - z) * 10);
                    if (row == Along || column == Across) continue;
                    tri[t++] = i; tri[t++] = i + Across + 1; tri[t++] = i + 1;
                    tri[t++] = i + 1; tri[t++] = i + Across + 1; tri[t++] = i + Across + 2;
                }
                mesh.vertices = vertices;
                mesh.uv = uv;
                mesh.triangles = tri;
                mesh.RecalculateNormals();
                Root = world.AddMesh("Flexing metal skin", parent, Vector3.zero, Vector3.one, Quaternion.identity, mesh, metal);
                Hide();
            }

            internal void Show(Vector3 at, Quaternion rotation, float width, float length)
            {
                Root.SetPositionAndRotation(at, rotation);
                Root.localScale = new Vector3(width, 1, length);
                Root.gameObject.SetActive(true);
                nextPose = 0;
            }

            internal void Flex(float depth, float position = 0, float spread = 0)
            {
                if (nextPose > Time.unscaledTime) return;
                nextPose = Time.unscaledTime + .027f;
                for (int i = 0; i < vertices.Length; i++)
                {
                    float delta = (vertices[i].z - position) * spread;
                    vertices[i].y = window[i] * depth / (1 + delta * delta);
                }
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
            }

            internal void Hide() => Root.gameObject.SetActive(false);
        }

        internal sealed class Effects
        {
            internal readonly Transform Root, Face, Hand, Water, Shadow, Dust, Fallen, MarkPool, Neck;
            internal readonly Transform[] Prints = new Transform[12];
            internal readonly Transform[] DustMotes = new Transform[28];
            internal readonly FlexPanel Floor, Left, Right;
            internal readonly Crawler Actor;
            internal readonly Light Glint;
            private readonly Transform[] shadowArms = new Transform[2];
            private readonly Transform ownShadow;

            internal Effects(DuctWorld world, Transform owner)
            {
                Root = Group("Encounter pool", owner, Vector3.zero, Quaternion.identity);
                Actor = new Crawler(world);
                Actor.Root.SetParent(Root, false);
                Face = Group("Ada at the bend", Root, Vector3.zero, Quaternion.identity);
                Vector3 headSize = new(.317f, .455f, .316f);
                world.AddAdaHair(world.AttachUncannyHead("Ada", Face, Vector3.zero, headSize, UncannyFace.Ada));
                world.AttachUncannyEye(Face, UncannyFace.Ada, true, headSize);
                world.AttachUncannyEye(Face, UncannyFace.Ada, false, headSize);
                Neck = world.CharacterLimb("Reaching around the bend", Root, Vector3.zero, Vector3.one, world.cadaverSkin, true, true);
                Glint = Lamp(Root, Vector3.zero, new Color(.66f, .8f, .86f), 1.24f, 1.92f);
                Hand = Group("Hand at the intake grille", Root, Vector3.zero, Quaternion.identity);
                world.CharacterLimb("Forearm", Hand, new Vector3(0, -.175f, 0), new Vector3(.074f, .365f, .074f), world.cadaverSkin, true);
                world.CharacterHand(Hand, world.cadaverSkin, true, true).localRotation = Quaternion.Euler(-64, -4, 20);
                for (int i = 0; i < 4; i++)
                    world.CharacterLimb("Crooked finger", Hand, new Vector3(-.036f + i * .023f, .072f, .039f),
                        new Vector3(.017f, .079f, .018f), world.cadaverSkin, true).localRotation = Quaternion.Euler(62 + i * 5, 0, 0);
                Fallen = Group("Dragged victim", Root, Vector3.zero, Quaternion.identity);
                PlayerAvatar victim = world.BuildPlayerAvatar(Fallen);
                victim.Pose(.23f, 0, false, false);
                Transform head = world.AttachUncannyHead("Victim", world.VictimNeck(victim.Chest), new Vector3(0, .24f, .016f),
                    new Vector3(.205f, .255f, .22f), UncannyFace.Technician);
                head.localRotation = Quaternion.Euler(-14, 68, -23);
                world.Oval("Blood trail", Fallen, new Vector3(0, .012f, .76f), new Vector3(.31f, .009f, 1.44f), world.smear);
                var metal = world.DetailMaterial("Distressed steel", new Color(.39f, .41f, .38f), .33f);
                metal.mainTexture = world.ductMetal.mainTexture;
                Floor = new FlexPanel(world, Root, metal);
                Left = new FlexPanel(world, Root, metal);
                Right = new FlexPanel(world, Root, metal);
                var water = new Material(Resources.Load<Shader>("Vent/FloodSurface")) { name = "Rising runoff" };
                world.propMaterials.Add(water);
                Water = world.Box("Rising water", Root, Vector3.zero, Vector3.one, water, Quaternion.identity);
                Dust = Group("Falling debris", Root, Vector3.zero, Quaternion.identity);
                for (int i = 0; i < DustMotes.Length; i++)
                    DustMotes[i] = world.Box("Dust", Dust, Vector3.zero, Vector3.one * (.0025f + .0012f * (i % 6)),
                        i % 3 == 0 ? world.pale : world.bone, Quaternion.Euler(i * 72, i * 39, 0));
                Shadow = Group("Unaccounted shadow", Root, Vector3.zero, Quaternion.identity);
                Material black = world.DetailMaterial("Occluded spill", new Color(.014f, .016f, .014f), .014f);
                world.Oval("Shadow head", Shadow, new Vector3(0, .001f, .41f), new Vector3(.25f, .003f, .45f), black);
                world.Oval("Shadow body", Shadow, Vector3.zero, new Vector3(.41f, .003f, .85f), black);
                for (int i = 0; i < 2; i++)
                    shadowArms[i] = world.Oval("Shadow arm", Shadow, Vector3.zero, new Vector3(.104f, .003f, .83f), black);
                ownShadow = Object.Instantiate(Shadow, Root, false);
                ownShadow.name = "Crawl shadow";
                ownShadow.localScale = new Vector3(.86f, 1, .90f);
                Mesh printMesh = Primitive(PrimitiveType.Quad);
                var wetPrint = new Material(Resources.Load<Shader>("Vent/DuctEventSurface"))
                {
                    name = "Fresh wet handprints",
                    mainTexture = Resources.Load<Texture2D>("Vent/WetPrint")
                };
                world.propMaterials.Add(wetPrint);
                MarkPool = Group("Trace pool", Root, Vector3.zero, Quaternion.identity);
                for (int i = 0; i < Prints.Length; i++)
                {
                    Transform print = Group("Handprint", MarkPool, Vector3.zero, Quaternion.identity);
                    Prints[i] = print;
                    if (i % 3 != 0)
                    {
                        world.AddMesh("Wet print", print, Vector3.zero, new Vector3(.11f, .16f, 1),
                            Quaternion.Euler(90, 0, 0), printMesh, wetPrint);
                        print.gameObject.SetActive(false);
                        continue;
                    }
                    var color = world.smear;
                    world.Oval("Palm", print, Vector3.zero, new Vector3(.081f, .002f, .098f), color);
                    for (int finger = 0; finger < 5; finger++)
                        world.Oval("Fingerprint", print, new Vector3((finger - 2) * .021f, 0, finger == 0 ? .023f : .074f),
                            new Vector3(.013f, .002f, finger == 0 ? .05f : .073f - Mathf.Abs(2 - finger) * .01f), color);
                    world.Oval("Dragged stain", print, new Vector3(.015f, 0, -.089f), new Vector3(.037f, .0015f, .21f), color);
                    print.gameObject.SetActive(false);
                }
                Clear();
            }

            internal void ClearShadows()
            {
                Shadow.gameObject.SetActive(false);
                ownShadow.gameObject.SetActive(false);
            }

            internal void CastShadow(Vector3 at, Quaternion rotation, float phase, float crawlZ)
            {
                Shadow.gameObject.SetActive(true);
                Shadow.SetPositionAndRotation(at, rotation);
                ownShadow.gameObject.SetActive(true);
                ownShadow.SetPositionAndRotation(new Vector3(-.682f, .43f, crawlZ + .74f), Quaternion.Euler(0, 0, -90));
                for (int i = 0; i < 2; i++)
                {
                    float side = i == 0 ? -1 : 1;
                    shadowArms[i].localPosition = new Vector3(.25f * side, .001f, .13f + side * Mathf.Sin(phase) * .21f);
                    shadowArms[i].localRotation = Quaternion.Euler(0, side * 16, 0);
                    ownShadow.GetChild(i + 2).SetLocalPositionAndRotation(
                        new Vector3(.25f * side, .001f, .13f + side * Mathf.Sin(crawlZ * 5.1f) * .16f), shadowArms[i].localRotation);
                }
            }

            internal void Walls(Vector3 center, Quaternion rotation, float length)
            {
                Vector3 across = rotation * Vector3.right * (Half - .009f);
                Vector3 middle = center + Vector3.up * Height * .5f;
                Left.Show(middle - across, rotation * Quaternion.Euler(0, 0, -90), Height, length);
                Right.Show(middle + across, rotation * Quaternion.Euler(0, 0, 90), Height, length);
            }

            internal void Clear()
            {
                Face.gameObject.SetActive(false);
                Neck.gameObject.SetActive(false);
                Hand.gameObject.SetActive(false);
                Water.gameObject.SetActive(false);
                Fallen.gameObject.SetActive(false);
                Actor.Root.gameObject.SetActive(false);
                ClearShadows();
                Glint.enabled = false;
                Left.Hide();
                Right.Hide();
                Floor.Hide();
                Dust.gameObject.SetActive(false);
            }
        }
    }
}
