using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

internal static class FitPlayerFbx
{
    private const string Source = "Assets/TheVent/PlayerSource/1.fbx";
    private const string Target = "Assets/TheVent/Resources/Vent/Player/SubjectBody.bytes";
    private const float Scale = .95f;

    private struct Vertex
    {
        internal Vector3 Position, Normal;
        internal Vector2 UV;
        internal BoneWeight Weights;
    }

    [MenuItem("conduit/Fit supplied player FBX")]
    internal static void Bake()
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
        if (model == null) throw new FileNotFoundException("The supplied player FBX is required.", Source);
        var actor = UnityEngine.Object.Instantiate(model);
        try { BakeBody(actor); }
        finally { UnityEngine.Object.DestroyImmediate(actor); }
        AssetDatabase.ImportAsset(Target);
    }

    private static void BakeBody(GameObject actor)
    {
        var renders = actor.GetComponentsInChildren<SkinnedMeshRenderer>();
        var joints = actor.GetComponentsInChildren<Transform>().Where(t => t.name.Contains(':'))
            .ToDictionary(t => JointName(t), t => t);
        var poses = new List<Vector3>(35);
        var weightsByJoint = new Dictionary<string, int>();

        void Bind(string joint)
        {
            weightsByJoint.Add(joint, poses.Count);
            poses.Add(joints[joint].position * Scale);
        }

        Bind("Hips");
        Bind("Spine2");
        foreach (string side in new[] { "Left", "Right" })
        {
            Bind(side + "Arm");
            Bind(side + "ForeArm");
            Bind(side + "Hand");
        }
        foreach (string side in new[] { "Left", "Right" })
        {
            Bind(side + "UpLeg");
            Bind(side + "Leg");
            Bind(side + "Foot");
            weightsByJoint.Add(side + "ToeBase", poses.Count - 1);
            weightsByJoint.Add(side + "Toe_End", poses.Count - 1);
            weightsByJoint.Add(side + "Shoulder", 1);
        }
        foreach (string side in new[] { "Left", "Right" })
        foreach (string digit in new[] { "Thumb", "Index", "Middle", "Ring", "Pinky" })
        {
            string name = side + "Hand" + digit;
            Bind(name + "1");
            Bind(name + "2");
            weightsByJoint.Add(name + "3", poses.Count - 1);
            weightsByJoint.Add(name + "4", poses.Count - 1);
        }
        Bind("Neck");
        weightsByJoint.Add("Head", poses.Count - 1);
        weightsByJoint.Add("HeadTop_End", poses.Count - 1);
        weightsByJoint.Add("Spine1", 1);

        Vector3 sourceHead = joints["Head"].position;
        var (leftEye, rightEye) = FindEyes(renders.Single(r => r.name == "Ch22_Eyelashes"), sourceHead);
        float neckline = (joints["Neck"].position.y + .034f) * Scale;
        var output = new List<Vertex>();
        var triangles = new List<int>();
        var seam = new List<Vertex>();
        int[] corners = new int[3], clipped = new int[4];

        foreach (var render in renders.Where(r => r.name is "Ch22_Body" or "Ch22_Pants" or "Ch22_Shirt" or "Ch22_Sneakers"))
        {
            Mesh baked = new();
            try
            {
                render.BakeMesh(baked);
                var vertices = baked.vertices;
                var normals = baked.normals;
                var uv = baked.uv;
                var skin = render.sharedMesh.boneWeights;
                var mapped = render.bones.Select(b => JointName(b)).ToArray();
                var outputIds = Enumerable.Repeat(-1, vertices.Length).ToArray();
                var uniq = new Vertex[vertices.Length];
                var influences = new float[poses.Count];
                for (int i = 0; i < uniq.Length; i++)
                {
                    Array.Clear(influences, 0, influences.Length);
                    BoneWeight w = skin[i];
                    AddInfluence(mapped[w.boneIndex0], w.weight0);
                    AddInfluence(mapped[w.boneIndex1], w.weight1);
                    AddInfluence(mapped[w.boneIndex2], w.weight2);
                    AddInfluence(mapped[w.boneIndex3], w.weight3);
                    uniq[i] = new Vertex
                    {
                        Position = render.transform.TransformPoint(vertices[i]) * Scale,
                        Normal = render.transform.TransformDirection(normals[i]).normalized,
                        UV = uv[i],
                        Weights = TopWeights(influences)
                    };
                }

                void AddInfluence(string name, float weight)
                {
                    if (weight <= 0) return;
                    if (name == "Spine")
                    {
                        influences[0] += weight * .58f;
                        influences[1] += weight * .42f;
                    }
                    else if (weightsByJoint.TryGetValue(name, out int target)) influences[target] += weight;
                    else throw new InvalidDataException("Unmapped source joint " + name);
                }

                int Registered(int source)
                {
                    if (outputIds[source] < 0) outputIds[source] = Store(uniq[source]);
                    return outputIds[source];
                }

                int[] sourceIndices = baked.triangles;
                for (int face = 0; face < sourceIndices.Length; face += 3)
                {
                    Array.Copy(sourceIndices, face, corners, 0, 3);
                    int count = 0;
                    for (int j = 0; j < 3; j++)
                    {
                        int from = corners[j], to = corners[(j + 1) % 3];
                        Vertex a = uniq[from], b = uniq[to];
                        bool below = a.Position.y <= neckline;
                        if (below) clipped[count++] = Registered(from);
                        if (below == (b.Position.y <= neckline)) continue;
                        float t = (neckline - a.Position.y) / (b.Position.y - a.Position.y);
                        var edge = new Vertex
                        {
                            Position = Vector3.Lerp(a.Position, b.Position, t),
                            Normal = Vector3.Lerp(a.Normal, b.Normal, t).normalized,
                            UV = Vector2.Lerp(a.UV, b.UV, t),
                            Weights = t < .5f ? a.Weights : b.Weights
                        };
                        clipped[count++] = Store(edge);
                        if (render.name == "Ch22_Body") seam.Add(edge);
                    }
                    for (int j = 1; j < count - 1; j++) Triangle(clipped[0], clipped[j], clipped[j + 1]);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(baked); }
        }

        if (seam.Count > 2)
        {
            var center = seam.Aggregate(Vector3.zero, (sum, v) => sum + v.Position) / seam.Count;
            var cap = seam.GroupBy(v => v.Position).Select(g => g.First())
                .OrderBy(v => Mathf.Atan2(v.Position.z - center.z, v.Position.x - center.x)).ToArray();
            BoneWeight neck = new() { boneIndex0 = poses.Count - 1, weight0 = 1 };
            int middle = Store(new Vertex { Position = center, Normal = Vector3.up, UV = cap[0].UV, Weights = neck });
            int ring = output.Count;
            foreach (var vertex in cap)
                Store(new Vertex { Position = vertex.Position, Normal = Vector3.up, UV = vertex.UV, Weights = vertex.Weights });
            for (int i = 0; i < cap.Length; i++) Triangle(middle, ring + (i + 1) % cap.Length, ring + i);
        }

        using var stream = new BinaryWriter(File.Create(Target));
        stream.Write(0x33564F50u);
        stream.Write(poses.Count);
        stream.Write(output.Count);
        stream.Write(triangles.Count);
        foreach (Vector3 joint in poses) WriteVector(stream, joint);
        WriteVector(stream, leftEye);
        WriteVector(stream, rightEye);
        WriteVector(stream, sourceHead * Scale);
        foreach (var v in output)
        {
            WriteVector(stream, v.Position);
            WriteVector(stream, v.Normal);
            stream.Write(v.UV.x); stream.Write(v.UV.y);
            var w = v.Weights;
            stream.Write((byte)w.boneIndex0); stream.Write((byte)w.boneIndex1);
            stream.Write((byte)w.boneIndex2); stream.Write((byte)w.boneIndex3);
            stream.Write(w.weight0); stream.Write(w.weight1); stream.Write(w.weight2); stream.Write(w.weight3);
        }
        foreach (int index in triangles) stream.Write(index);
        Debug.Log($"VENT PLAYER BAKE | {output.Count} vertices, {triangles.Count / 3} triangles | head {sourceHead:F3} | eyes {leftEye:F3} {rightEye:F3}");

        int Store(Vertex vertex) { output.Add(vertex); return output.Count - 1; }
        void Triangle(int a, int b, int c) { triangles.Add(a); triangles.Add(b); triangles.Add(c); }
    }

    private static (Vector3, Vector3) FindEyes(SkinnedMeshRenderer lashes, Vector3 head)
    {
        var mesh = new Mesh();
        try
        {
            lashes.BakeMesh(mesh);
            Vector3 Eye(float side)
            {
                var points = mesh.vertices.Where(v => lashes.transform.TransformPoint(v).x * side > .009f)
                    .Select(v => lashes.transform.TransformPoint(v)).ToArray();
                var bounds = new Bounds(points[0], Vector3.zero);
                foreach (var point in points) bounds.Encapsulate(point);
                // The FBX has no eye bones. Set the lens through the eye plane beneath the lashes.
                return (new Vector3(bounds.center.x, bounds.center.y, bounds.center.z - .014f) - head) * Scale;
            }
            return (Eye(-1), Eye(1));
        }
        finally { UnityEngine.Object.DestroyImmediate(mesh); }
    }

    private static string JointName(Transform bone) => bone.name[(bone.name.LastIndexOf(':') + 1)..];

    private static BoneWeight TopWeights(float[] influences)
    {
        int[] index = Enumerable.Range(0, influences.Length).OrderByDescending(i => influences[i]).Take(4).ToArray();
        float total = index.Sum(i => influences[i]);
        if (total <= 0) return new BoneWeight { boneIndex0 = 1, weight0 = 1 };
        return new BoneWeight
        {
            boneIndex0 = index[0], boneIndex1 = index[1], boneIndex2 = index[2], boneIndex3 = index[3],
            weight0 = influences[index[0]] / total, weight1 = influences[index[1]] / total,
            weight2 = influences[index[2]] / total, weight3 = influences[index[3]] / total
        };
    }

    private static void WriteVector(BinaryWriter stream, Vector3 v)
    {
        stream.Write(v.x); stream.Write(v.y); stream.Write(v.z);
    }
}
