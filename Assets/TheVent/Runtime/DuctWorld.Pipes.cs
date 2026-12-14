using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        private const string PipeFolder = "Pipes/";
        private const float ConduitModuleLength = 6f;
        internal const float ConduitEndInset = .18f, ConduitElbowReach = .062f;
        internal static readonly Vector3 ConduitMount = new(-Half + .060f, .115f, 0);
        private Mesh ductConduit, ductConduitEnd;
        private Material pipeMetal;

        private void LoadPipeKit()
        {
            ductConduit = ReadMesh(PipeFolder + "DuctConduit", tangents: true);
            ductConduitEnd = ReadMesh(PipeFolder + "DuctConduitEnd", tangents: true);
            pipeMetal = PipeSurface("Metal", new Color(.82f, .85f, .82f));
        }

        private static Material PipeSurface(string name, Color tint)
        {
            string path = "Vent/" + PipeFolder + name;
            var material = new Material(Shader.Find("Standard")) { name = "Pipe kit " + name, color = tint };
            material.mainTexture = Resources.Load<Texture2D>(path + "Color");
            material.SetTexture("_BumpMap", Resources.Load<Texture2D>(path + "Normal"));
            Texture2D surface = Resources.Load<Texture2D>(path + "Surface");
            material.SetTexture("_MetallicGlossMap", surface);
            material.SetTexture("_OcclusionMap", surface);
            material.SetFloat("_GlossMapScale", .62f);
            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICGLOSSMAP");
            return material;
        }

        private void AddDuctConduit(Transform section, float length)
        {
            float end = length - ConduitEndInset;
            float start = ConduitEndInset + ConduitElbowReach;
            float straightLength = end - ConduitElbowReach - start;
            if (straightLength <= 0) return;

            Transform run = Group("Wall conduit run", section, ConduitMount, Quaternion.identity);
            AddMesh("Conduit entry from pipe kit", run, Vector3.forward * ConduitEndInset, Vector3.one,
                Quaternion.identity, ductConduitEnd, pipeMetal);

            int count = Mathf.CeilToInt(straightLength / ConduitModuleLength);
            float span = straightLength / count;
            for (int i = 0; i < count; i++)
                AddMesh("Conduit span from pipe kit", run, Vector3.forward * (start + i * span),
                    new Vector3(1, 1, span / ConduitModuleLength), Quaternion.identity, ductConduit, pipeMetal);

            AddMesh("Conduit exit from pipe kit", run, Vector3.forward * end, Vector3.one,
                Quaternion.Euler(180, 0, 0), ductConduitEnd, pipeMetal);
        }

        private void ReleasePipeKit()
        {
            UnityEngine.Object.Destroy(ductConduit);
            UnityEngine.Object.Destroy(ductConduitEnd);
            UnityEngine.Object.Destroy(pipeMetal);
        }
    }
}

