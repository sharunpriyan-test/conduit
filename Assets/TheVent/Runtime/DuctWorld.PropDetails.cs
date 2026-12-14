using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private readonly List<Mesh> propMeshes = new();
        private readonly List<Material> propMaterials = new();
        private Material mimicShadowMaterial;
        private Mesh mimicShadowQuad;

        internal Transform MimicShadow(Transform parent, string name, Vector2 size, float opacity)
        {
            if (mimicShadowMaterial == null)
            {
                mimicShadowMaterial = new Material(Resources.Load<Shader>("Vent/Mimic/ContactShadow"));
                propMaterials.Add(mimicShadowMaterial);
                mimicShadowQuad = Primitive(PrimitiveType.Quad);
            }
            var patch = AddMesh(name, parent, Vector3.zero, new Vector3(size.x, size.y, 1),
                Quaternion.identity, mimicShadowQuad, mimicShadowMaterial);
            var properties = new MaterialPropertyBlock();
            properties.SetFloat("_Opacity", opacity);
            patch.GetComponent<MeshRenderer>().SetPropertyBlock(properties);
            return patch;
        }
        private Mesh formedCase, wornTorso, angularCoverall, angularSleeve, angularSkin, tailoredLimb, bareLimb, humanHead, sweptHair;
        private Mesh turnedFastener, bareHand;
        private Material caseFinish, lipMetal, rubberEdge, thread, strapCloth, hairSurface, bootRubber;

        private void LoadPropDetails()
        {
            formedCase = OwnMesh(PropDetailMeshes.BeveledCase());
            wornTorso = OwnMesh(PropDetailMeshes.Torso(false));
            angularCoverall = OwnMesh(PropDetailMeshes.Faceted(PropDetailMeshes.Torso(false, 11, 12)));
            angularSleeve = OwnMesh(PropDetailMeshes.Faceted(PropDetailMeshes.Sleeve(false, 8, 9)));
            angularSkin = OwnMesh(PropDetailMeshes.Faceted(PropDetailMeshes.Sleeve(true, 8, 9)));
            tailoredLimb = OwnMesh(PropDetailMeshes.Sleeve(false));
            bareLimb = OwnMesh(PropDetailMeshes.Sleeve(true));
            humanHead = OwnMesh(PropDetailMeshes.Head("Sculpted human head"));
            sweptHair = OwnMesh(PropDetailMeshes.Faceted(PropDetailMeshes.Hair()));
            turnedFastener = OwnMesh(TurnedHardware(8, .5f, 1, .50f));
            bareHand = BuildHand();
            caseFinish = DetailMaterial("Scuffed slate enamel", new Color(.25f, .325f, .313f), .27f, "PaintedWear");
            lipMetal = DetailMaterial("Worn bright edges and fasteners", new Color(.52f, .57f, .55f), .36f, "PaintedWear");
            rubberEdge = DetailMaterial("Worn rubber trim", new Color(.13f, .15f, .138f), .10f, "PaintedWear");
            thread = DetailMaterial("Faded coverall seams", new Color(.28f, .284f, .234f), .13f, "CoverallSurface");
            strapCloth = DetailMaterial("Woven restraint and quilted liner", new Color(.26f, .29f, .25f), .12f, "CoverallSurface");
            hairSurface = DetailMaterial("Ada's dark hair", new Color(.077f, .064f, .062f), .24f, "PaintedWear");
            bootRubber = DetailMaterial("Scuffed work boots", new Color(.15f, .128f, .108f), .18f, "PaintedWear");
            SetSurface(fabric, "CoverallSurface");
            SetSurface(cadaverSkin, "SkinSurface");
            SetSurface(blood, "StainSurface");
            SetSurface(smear, "StainSurface");
            SetSurface(flesh, "SkinSurface");
        }

        private Mesh OwnMesh(Mesh mesh)
        {
            propMeshes.Add(mesh);
            return mesh;
        }

        internal Material DetailMaterial(string name, Color color, float smoothness, string surface = null, float emission = 0)
        {
            Material material = Material(name, color, smoothness, emission);
            if (surface != null) SetSurface(material, surface);
            propMaterials.Add(material);
            return material;
        }

        private static void SetSurface(Material material, string texture) =>
            material.mainTexture = Resources.Load<Texture2D>("Vent/" + texture);

        private void ReleasePropDetails()
        {
            foreach (Mesh mesh in propMeshes) Object.Destroy(mesh);
            foreach (Material material in propMaterials) Object.Destroy(material);
        }

        internal Transform FormedCase(string name, Transform parent, Vector3 at, Vector3 size, Material material) =>
            AddMesh(name, parent, at, size, Quaternion.identity, formedCase, material);

        internal Transform CharacterTorso(string name, Transform parent, Vector3 at, Vector3 size, Material material) =>
            AddMesh(name, parent, at, size, Quaternion.identity, wornTorso, material);

        internal Transform UncannyTorso(string name, Transform parent, Vector3 at, Vector3 size, Material material) =>
            AddMesh(name, parent, at, size, Quaternion.identity, angularCoverall, material);

        internal Transform CharacterLimb(string name, Transform parent, Vector3 at, Vector3 size, Material material, bool bare, bool angular = false) =>
            AddMesh(name, parent, at, size, Quaternion.identity, angular ? (bare ? angularSkin : angularSleeve) :
                (bare ? bareLimb : tailoredLimb), material);

        internal Transform CharacterHead(string name, Transform parent, Vector3 at, Vector3 size, Material material) =>
            AddMesh(name, parent, at, size, Quaternion.identity, humanHead, material);

        internal void DressCoveralls(Transform torso, bool badgeHarness)
        {
            BatchDetail("Stitched yoke and equipment tabs", torso, thread,
                (formedCase, new Vector3(0, .464f, .038f), new Vector3(.024f, .021f, .73f), Quaternion.identity),
                (formedCase, new Vector3(0, .438f, .194f), new Vector3(.58f, .025f, .023f), Quaternion.identity),
                (formedCase, new Vector3(-.174f, .437f, .108f), new Vector3(.144f, .022f, .17f), Quaternion.Euler(0, 6, 0)),
                (formedCase, new Vector3(.174f, .437f, .108f), new Vector3(.144f, .022f, .17f), Quaternion.Euler(0, -6, 0)));
            if (badgeHarness)
                Box("Reflective shoulder flash", torso, new Vector3(-.29f, .327f, .22f), new Vector3(.17f, .035f, .17f), bone,
                    Quaternion.Euler(0, 0, 24));
        }

        internal void AddAdaHair(Transform face) =>
            AddMesh("Scalp and swept fringe", face, Vector3.zero, Vector3.one, Quaternion.identity, sweptHair, hairSurface);

        private Mesh BuildHand()
        {
            var pieces = new List<CombineInstance>(11);
            Mesh digit = PropDetailMeshes.Sleeve(true, 8, 8);
            void Add(Mesh mesh, Vector3 p, Vector3 dimensions, Quaternion pose) =>
                pieces.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(p, pose, dimensions) });
            Add(sphere, new Vector3(0, .06f, .25f), new Vector3(.80f, .49f, .72f), Quaternion.identity);
            for (int i = 0; i < 4; i++)
            {
                float x = (i - 1.5f) * .212f;
                float length = 1 - .16f * Mathf.Abs(i - 1);
                Add(digit, new Vector3(x, .026f, .54f), new Vector3(.241f, length * .22f, .24f), Quaternion.Euler(84, 0, 0));
                Add(digit, new Vector3(x * 1.07f, -.075f, .75f * length), new Vector3(.202f, length * .15f, .196f), Quaternion.Euler(132, 0, 0));
            }
            Add(digit, new Vector3(.424f, -.02f, .242f), new Vector3(.28f, .251f, .233f), Quaternion.Euler(61, 24, -34));
            Mesh result = OwnMesh(new Mesh { name = "Palm, knuckles and curved digits" });
            result.CombineMeshes(pieces.ToArray());
            Object.Destroy(digit);
            return result;
        }

        internal Transform CharacterHand(Transform parent, Material material, bool left, bool oversized) =>
            AddMesh("Articulated hand silhouette", parent, Vector3.zero,
                new Vector3((left ? -1 : 1) * (oversized ? .092f : .075f), .074f, oversized ? .147f : .104f),
                Quaternion.identity, bareHand, material);

        internal void DressWearableCamera(Transform head)
        {
            FormedCase("Camera bezel", head, new Vector3(0, .34f, .408f), new Vector3(.50f, .235f, .245f), rubberEdge);
            FormedCase("Camera chassis", head, new Vector3(0, .34f, .53f), new Vector3(.385f, .168f, .15f), caseFinish);
            AddMesh("Machined camera lens ring", head, new Vector3(.044f, .34f, .616f), new Vector3(.108f, .108f, .039f),
                Quaternion.identity, turnedFastener, lipMetal);
            Oval("Recessed camera glass", head, new Vector3(.044f, .34f, .642f), new Vector3(.078f, .078f, .032f), rubberEdge);
            Box("Camera record LED", head, new Vector3(-.102f, .337f, .612f), new Vector3(.033f, .042f, .016f), ember, Quaternion.identity);
            Oval("Woven head strap", head, new Vector3(0, .33f, -.035f), new Vector3(.97f, .15f, .85f), strapCloth);
        }

        internal Transform WorkBoot(Transform parent, Vector3 at, Vector3 scale)
        {
            Transform boot = Group("Boot with welt and lug sole", parent, at, Quaternion.identity);
            boot.localScale = scale;
            FormedCase("Rubber outsole", boot, new Vector3(0, -.19f, .12f), new Vector3(.82f, .18f, 1.36f), rubberEdge);
            Oval("Scuffed toe cap", boot, new Vector3(0, -.036f, .31f), new Vector3(.77f, .46f, .91f), bootRubber);
            FormedCase("Heel and tongue", boot, new Vector3(0, .16f, -.19f), new Vector3(.67f, .69f, .66f), bootRubber);
            BatchDetail("Boot welt and laces", boot, thread,
                (formedCase, new Vector3(0, -.094f, .24f), new Vector3(.77f, .033f, 1.03f), Quaternion.identity),
                (formedCase, new Vector3(0, .279f, .069f), new Vector3(.45f, .025f, .065f), Quaternion.Euler(0, 12, 0)),
                (formedCase, new Vector3(0, .208f, .192f), new Vector3(.44f, .027f, .065f), Quaternion.Euler(0, -12, 0)));
            return boot;
        }

        private Transform BatchDetail(string name, Transform parent, Material material,
            params (Mesh mesh, Vector3 at, Vector3 size, Quaternion rotation)[] pieces)
        {
            var parts = new CombineInstance[pieces.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                var part = pieces[i];
                parts[i] = new CombineInstance { mesh = part.mesh, transform = Matrix4x4.TRS(part.at, part.rotation, part.size) };
            }
            Mesh combined = OwnMesh(new Mesh { name = name });
            combined.CombineMeshes(parts);
            return AddMesh(name, parent, Vector3.zero, Vector3.one, Quaternion.identity, combined, material);
        }

        private static Mesh TurnedHardware(int sides, float near, float length, float far)
        {
            Vector3[] vertices = new Vector3[2 * sides + 2];
            int[] triangles = new int[sides * 12];
            for (int i = 0; i < sides; i++)
            {
                float theta = i * (2 * Mathf.PI / sides);
                Vector3 radial = new(Mathf.Cos(theta), Mathf.Sin(theta), 0);
                vertices[i] = radial * near;
                vertices[i + sides] = radial * far + Vector3.forward * length;
                int j = (i + 1) % sides;
                int k = i * 12;
                triangles[k] = i; triangles[k + 1] = j; triangles[k + 2] = j + sides;
                triangles[k + 3] = i; triangles[k + 4] = j + sides; triangles[k + 5] = i + sides;
                triangles[k + 6] = j; triangles[k + 7] = i; triangles[k + 8] = 2 * sides;
                triangles[k + 9] = i + sides; triangles[k + 10] = j + sides; triangles[k + 11] = 2 * sides + 1;
            }
            vertices[2 * sides + 1] = Vector3.forward * length;
            var mesh = new Mesh { name = "Turned hardware", vertices = vertices, triangles = triangles };
            mesh.RecalculateNormals();
            return mesh;
        }

        private void BuildStationCase(Transform panel)
        {
            FormedCase("Gasketed junction box", panel, new Vector3(0, 0, -.014f), new Vector3(.485f, .372f, .072f), rubberEdge);
            FormedCase("Formed enamel front cover", panel, new Vector3(0, 0, .018f), new Vector3(.469f, .355f, .044f), caseFinish);
            FormedCase("Inset label pocket", panel, new Vector3(0, .088f, .044f), new Vector3(.407f, .104f, .013f), rubberEdge);
            BatchDetail("Four captive cover screws and rolled edge", panel, lipMetal,
                (turnedFastener, new Vector3(-.203f, .145f, .055f), new Vector3(.024f, .024f, .012f), Quaternion.identity),
                (turnedFastener, new Vector3(.203f, .145f, .055f), new Vector3(.024f, .024f, .012f), Quaternion.identity),
                (turnedFastener, new Vector3(-.203f, -.145f, .055f), new Vector3(.024f, .024f, .012f), Quaternion.identity),
                (turnedFastener, new Vector3(.203f, -.145f, .055f), new Vector3(.024f, .024f, .012f), Quaternion.identity),
                (formedCase, new Vector3(0, -.125f, .043f), new Vector3(.345f, .009f, .012f), Quaternion.identity));
            BatchDetail("Slotted screw recesses and indicator surround", panel, rubberEdge,
                (cube, new Vector3(-.203f, .145f, .069f), new Vector3(.014f, .003f, .005f), Quaternion.Euler(0, 0, 22)),
                (cube, new Vector3(.203f, .145f, .069f), new Vector3(.014f, .003f, .005f), Quaternion.Euler(0, 0, 78)),
                (cube, new Vector3(-.203f, -.145f, .069f), new Vector3(.014f, .003f, .005f), Quaternion.Euler(0, 0, 54)),
                (cube, new Vector3(.203f, -.145f, .069f), new Vector3(.014f, .003f, .005f), Quaternion.Euler(0, 0, -42)),
                (formedCase, new Vector3(-.153f, -.046f, .059f), new Vector3(.076f, .041f, .022f), Quaternion.identity));
        }

        private void DressBaffle(Transform screen)
        {
            FormedCase("Perforated sound attenuator insert", screen, new Vector3(0, 0, .46f), new Vector3(.86f, .87f, .25f), strapCloth);
            var slots = new (Mesh mesh, Vector3 at, Vector3 size, Quaternion rotation)[12];
            for (int i = 0; i < slots.Length; i++)
                slots[i] = (formedCase, new Vector3((i % 4 - 1.5f) * .19f, (i / 4 - 1) * .23f, .60f),
                    new Vector3(.125f, .035f, .031f), Quaternion.identity);
            BatchDetail("Stamped baffle slots", screen, rubberEdge, slots);
        }
    }
}
