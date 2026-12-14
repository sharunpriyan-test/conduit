using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class FitPlayerCrawl
{
    private const string Source = "Assets/TheVent/PlayerSource/";
    private const string Output = "Assets/TheVent/Resources/Vent/Player/CrawlMotion.bytes";
    private const float BodyScale = .95f;
    private const int TailBlendFrames = 6;

    [MenuItem("conduit/Fit supplied crawl clips")]
    internal static void Bake()
    {
        string[] names = { "Crawling", "Low Crawl", "Crawl Backwards" };
        var character = Spawn("1");
        try
        {
            var rest = Bones(character);
            string[] tracks = JointOrder();
            Quaternion[] reference = tracks.Select(name => Quaternion.Inverse(rest[name].rotation)).ToArray();
            var renderers = character.GetComponentsInChildren<SkinnedMeshRenderer>().Where(r =>
                r.name is "Ch22_Body" or "Ch22_Pants" or "Ch22_Shirt" or "Ch22_Sneakers").ToArray();
            float collar = rest["Neck"].position.y + .034f;
            var visible = new Dictionary<string, int[]>();
            var mesh = new Mesh();
            try
            {
                foreach (var part in renderers)
                {
                    part.BakeMesh(mesh);
                    visible.Add(part.name, mesh.vertices.Select((v, i) => (v, i))
                        .Where(item => part.transform.TransformPoint(item.v).y <= collar).Select(item => item.i).ToArray());
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(mesh); }

            using var writer = new BinaryWriter(File.Create(Output));
            writer.Write(0x314C5243u);
            writer.Write(tracks.Length);
            writer.Write(names.Length);
            for (int i = 0; i < names.Length; i++)
                Export(names[i], i == 1 ? .456f : .72f, tracks, reference, visible, writer);
        }
        finally { UnityEngine.Object.DestroyImmediate(character); }
        AssetDatabase.ImportAsset(Output);
    }

    private static GameObject Spawn(string file) => UnityEngine.Object.Instantiate(
        AssetDatabase.LoadAssetAtPath<GameObject>(Source + file + ".fbx"));

    private static Dictionary<string, Transform> Bones(GameObject model) =>
        model.GetComponentsInChildren<Transform>().Where(t => t.name.Contains(':'))
            .ToDictionary(t => t.name[(t.name.LastIndexOf(':') + 1)..]);

    private static string[] JointOrder()
    {
        var names = new List<string> { "Hips", "Spine2", "LeftArm", "LeftForeArm", "LeftHand",
            "RightArm", "RightForeArm", "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot",
            "RightUpLeg", "RightLeg", "RightFoot" };
        foreach (string side in new[] { "Left", "Right" })
        foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
        for (int joint = 1; joint <= 2; joint++)
            names.Add(side + "Hand" + digit + joint);
        names.Add("Neck");
        names.Add("Head");
        return names.ToArray();
    }

    private static void Export(string file, float clearance, string[] tracks, Quaternion[] rest,
        Dictionary<string, int[]> visible, BinaryWriter writer)
    {
        string path = Source + file + ".fbx";
        var importer = (ModelImporter)AssetImporter.GetAtPath(path);
        if (importer.animationType != ModelImporterAnimationType.Legacy || !importer.importAnimation)
        {
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.SaveAndReimport();
        }
        var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Single(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal));
        var model = Spawn(file);
        var mesh = new Mesh();
        try
        {
            var rig = Bones(model);
            Transform[] pose = tracks.Select(name => rig[name]).ToArray();
            var renders = model.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(r => visible.ContainsKey(r.name)).ToArray();
            int frames = Mathf.Max(24, Mathf.RoundToInt(clip.length * 60));
            int joints = pose.Length;
            var positions = new Vector3[(frames + 1) * joints];
            var rotations = new Quaternion[positions.Length];
            var floor = new float[frames + 1];
            float maxHeight = 0;
            for (int frame = 0; frame <= frames; frame++)
            {
                clip.SampleAnimation(model, clip.length * frame / frames);
                float minimum = float.PositiveInfinity, maximum = float.NegativeInfinity;
                foreach (var part in renders)
                {
                    part.BakeMesh(mesh);
                    var verts = mesh.vertices;
                    foreach (int vertex in visible[part.name])
                    {
                        float y = part.transform.TransformPoint(verts[vertex]).y * BodyScale;
                        minimum = Mathf.Min(minimum, y);
                        maximum = Mathf.Max(maximum, y);
                    }
                }
                floor[frame] = minimum;
                maxHeight = Mathf.Max(maxHeight, maximum - minimum);
                for (int bone = 0; bone < joints; bone++)
                {
                    int key = frame * joints + bone;
                    positions[key] = pose[bone].position * BodyScale;
                    rotations[key] = pose[bone].rotation * rest[bone];
                }
            }

            Vector3 drift = Vector3.ProjectOnPlane(positions[frames * joints] - positions[0], Vector3.up);
            float stride = Mathf.Max(.24f, drift.magnitude);
            Vector3 eyeCenter = Vector3.zero;
            for (int frame = 0; frame < frames; frame++)
                eyeCenter += positions[frame * joints + joints - 1] - drift * ((float)frame / frames);
            // The character controller supplies travel. Bring the neutral eye horizontally over its origin.
            eyeCenter = Vector3.ProjectOnPlane(eyeCenter / frames, Vector3.up) + Vector3.forward * .115f;
            for (int frame = 0; frame <= frames; frame++)
            {
                Vector3 shift = eyeCenter + drift * ((float)frame / frames);
                shift.y = floor[frame];
                for (int bone = 0; bone < joints; bone++) positions[frame * joints + bone] -= shift;
            }

            writer.Write(frames);
            writer.Write(stride);
            writer.Write(Mathf.Min(1, clearance / maxHeight));
            for (int frame = 0; frame < frames; frame++)
            {
                float endBlend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(frames - TailBlendFrames, frames, frame));
                for (int bone = 0; bone < joints; bone++)
                {
                    int key = frame * joints + bone;
                    Vector3 p = Vector3.Lerp(positions[key], positions[bone], endBlend);
                    Quaternion r = Quaternion.Slerp(rotations[key], rotations[bone], endBlend);
                    writer.Write(p.x); writer.Write(p.y); writer.Write(p.z);
                    writer.Write(r.x); writer.Write(r.y); writer.Write(r.z); writer.Write(r.w);
                }
            }
            Debug.Log($"VENT PLAYER CRAWL BAKE | {file} | {frames} frames | travel {drift:F3} | body height {maxHeight:F3} | clearance {clearance:F3}");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(model);
        }
    }
}
