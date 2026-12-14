using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private readonly Dictionary<UncannyFace, (Mesh skull, Mesh teeth, Material skin)> uncannyModels = new();
        private Material pinprickIris, pinprickPupil, dullEnamel;

        internal Transform AttachUncannyHead(string name, Transform parent, Vector3 at, Vector3 dimensions, UncannyFace shape)
        {
            if (!uncannyModels.TryGetValue(shape, out var model))
            {
                Color tone = shape switch
                {
                    UncannyFace.Ada => new Color(.22f, .216f, .239f),
                    UncannyFace.Technician => new Color(.212f, .222f, .191f),
                    _ => new Color(.214f, .231f, .261f)
                };
                var skin = new Material(Resources.Load<Shader>("Vent/UncannySkin"))
                {
                    color = tone,
                    name = shape + " | mottled faceted skin",
                    mainTexture = Resources.Load<Texture2D>("Vent/SkinSurface")
                };
                propMaterials.Add(skin);
                model = (OwnMesh(UncannyFaces.Create(shape)), CreateTeeth(shape), skin);
                uncannyModels.Add(shape, model);
            }

            dullEnamel ??= DetailMaterial("Worn muted enamel", new Color(.204f, .169f, .126f), .14f, "SkinSurface");
            Transform head = AddMesh(name, parent, at, dimensions, Quaternion.identity, model.skull, model.skin);
            AddMesh("Inset uneven teeth", head, Vector3.zero, Vector3.one, Quaternion.identity, model.teeth, dullEnamel);
            return head;
        }

        internal Transform AttachUncannyEye(Transform parent, UncannyFace shape, bool left, Vector3 modelScale)
        {
            pinprickIris ??= DetailMaterial("Dim cold pinprick", new Color(.32f, .46f, .53f), .29f, emission: .105f);
            pinprickPupil ??= DetailMaterial("Near-black pinprick pupil", new Color(.019f, .024f, .025f), .12f);
            Transform aim = Group("Tracking eye", parent, Vector3.Scale(UncannyFaces.Eye(shape, left), modelScale), Quaternion.identity);
            const float point = .028f;
            Oval("Small recessed glint", aim, Vector3.zero, Vector3.Scale(new Vector3(point, point, .017f), modelScale), pinprickIris);
            Oval("Dark pupil", aim, Vector3.forward * (.009f * modelScale.z),
                Vector3.Scale(new Vector3(.011f, .012f, .006f), modelScale), pinprickPupil);
            return aim;
        }

        private Mesh CreateTeeth(UncannyFace shape)
        {
            var parts = new List<CombineInstance>(7);
            for (int tooth = 3; tooth < 10; tooth++)
            {
                if (shape == UncannyFace.Ada && (tooth is 3 or 9)) continue;
                float size = shape == UncannyFace.Ada ? .038f : .052f;
                float height = size * (.85f + .13f * (tooth % 3));
                parts.Add(new CombineInstance
                {
                    mesh = formedCase,
                    transform = Matrix4x4.TRS(UncannyFaces.Tooth(shape, tooth), Quaternion.Euler(13, 7 * (tooth - 6), 8 * (tooth - 6)),
                        new Vector3(size, height, size * .70f))
                });
            }
            Mesh teeth = OwnMesh(new Mesh { name = shape + " | inset row of teeth" });
            teeth.CombineMeshes(parts.ToArray());
            return teeth;
        }
    }
}
