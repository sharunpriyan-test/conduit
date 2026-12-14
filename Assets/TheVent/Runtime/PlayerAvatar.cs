using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HolidayMaintenance
{
    internal sealed partial class PlayerAvatar
    {
        private const int DigitsPerHand = 5;
        private const int FirstDigit = 14;
        private const int Neck = 34;

        internal sealed class Skin
        {
            internal readonly Vector3[] Rest;
            internal readonly Mesh Mesh;
            internal readonly Material Material;
            internal readonly Vector3 LeftEye, RightEye, HeadRest;
            internal readonly PlayerCrawlMotion Crawl;

            internal Skin(string resource, string name)
            {
                using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Vent/Player/" + resource + "Body").bytes));
                uint version = reader.ReadUInt32();
                if (version is not (0x32564F50 or 0x33564F50)) throw new InvalidDataException("Invalid character model data");
                Rest = new Vector3[reader.ReadInt32()];
                int count = reader.ReadInt32(), indexCount = reader.ReadInt32();
                for (int i = 0; i < Rest.Length; i++) Rest[i] = ReadVector(reader);
                if (version == 0x33564F50)
                {
                    LeftEye = ReadVector(reader);
                    RightEye = ReadVector(reader);
                    HeadRest = ReadVector(reader);
                    Crawl = new PlayerCrawlMotion(Rest.Length);
                }
                else reader.BaseStream.Position += 2 * DigitsPerHand * sizeof(int);
                var positions = new Vector3[count];
                var normals = new Vector3[count];
                var uv = new Vector2[count];
                var weights = new BoneWeight[count];
                for (int i = 0; i < count; i++)
                {
                    positions[i] = ReadVector(reader);
                    normals[i] = ReadVector(reader);
                    uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                    weights[i] = new BoneWeight
                    {
                        boneIndex0 = reader.ReadByte(), boneIndex1 = reader.ReadByte(),
                        boneIndex2 = reader.ReadByte(), boneIndex3 = reader.ReadByte(),
                        weight0 = reader.ReadSingle(), weight1 = reader.ReadSingle(),
                        weight2 = reader.ReadSingle(), weight3 = reader.ReadSingle()
                    };
                }
                var indices = new int[indexCount];
                for (int i = 0; i < indices.Length; i++) indices[i] = reader.ReadInt32();
                var transforms = new Matrix4x4[Rest.Length];
                for (int i = 0; i < Rest.Length; i++) transforms[i] = Matrix4x4.Translate(-Rest[i]);
                Mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                Mesh.vertices = positions;
                Mesh.normals = normals;
                Mesh.uv = uv;
                Mesh.triangles = indices;
                Mesh.boneWeights = weights;
                Mesh.bindposes = transforms;
                Mesh.RecalculateTangents();
                Mesh.UploadMeshData(true);

                Material = new Material(Shader.Find("Standard")) { name = name + " clothing and skin" };
                Material.mainTexture = Resources.Load<Texture2D>("Vent/Player/" + resource + "Color");
                Material.SetTexture("_BumpMap", Resources.Load<Texture2D>("Vent/Player/" + resource + "Normal"));
                Material.EnableKeyword("_NORMALMAP");
                Material.SetFloat("_BumpScale", .66f);
                Material.SetFloat("_Glossiness", .18f);
            }

            private static Vector3 ReadVector(BinaryReader input) =>
                new(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());

            internal void Release()
            {
                Object.Destroy(Material);
                Object.Destroy(Mesh);
            }
        }

        internal sealed class Hand
        {
            internal bool Visible { get; private set; }
            internal Vector3 Position, ElbowHint, Forward, Up;
            internal float Curl;

            internal void Pose(Vector3 position, Vector3 forward, Vector3 up, Vector3 elbow, float grip)
            {
                Position = position;
                ElbowHint = elbow;
                Forward = forward;
                Up = up;
                Curl = grip;
                Visible = true;
            }

            internal void Hide() => Visible = false;
        }

        private readonly Transform root;
        private readonly Transform[] bones;
        private readonly Skin skin;
        private Vector3[] rest => skin.Rest;
        internal readonly SkinnedMeshRenderer Renderer;
        internal readonly Transform ViewHead;
        internal Vector3 EyeCenter => (skin.LeftEye + skin.RightEye) * .5f;
        internal readonly Hand Left = new(), Right = new();

        private static readonly string[] BoneNames =
        {
            "Pelvis", "Chest",
            "Left upper arm", "Left forearm", "Left palm",
            "Right upper arm", "Right forearm", "Right palm",
            "Left thigh", "Left shin", "Left foot",
            "Right thigh", "Right shin", "Right foot"
        };

        private static readonly string[] DigitNames = { "thumb", "index", "middle", "ring", "little" };

        internal PlayerAvatar(Transform owner, Skin skin, bool firstPerson)
        {
            root = new GameObject("Headless player body").transform;
            root.SetParent(owner, false);
            root.gameObject.layer = owner.gameObject.layer;
            this.skin = skin;
            if (firstPerson)
            {
                ViewHead = new GameObject("Player head pivot").transform;
                ViewHead.SetParent(owner, false);
                AddEye("Left eye", skin.LeftEye);
                AddEye("Right eye", skin.RightEye);
            }
            bones = new Transform[rest.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string name = i == Neck ? "Neck" : i < FirstDigit ? BoneNames[i] :
                    $"{(i < FirstDigit + 2 * DigitsPerHand ? "Left" : "Right")} {DigitNames[((i - FirstDigit) / 2) % DigitsPerHand]} {(i % 2 == 0 ? "base" : "tip")}";
                bones[i] = new GameObject(name).transform;
                bones[i].SetParent(root, false);
                bones[i].localPosition = rest[i];
            }
            Renderer = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            Renderer.sharedMesh = skin.Mesh;
            Renderer.sharedMaterial = skin.Material;
            Renderer.bones = bones;
            Renderer.rootBone = root;
            Renderer.localBounds = new Bounds(new Vector3(0, .2f, -.22f), new Vector3(2.7f, 3, 3));
            Renderer.quality = SkinQuality.Bone4;
            Renderer.shadowCastingMode = ShadowCastingMode.Off;
            Renderer.lightProbeUsage = LightProbeUsage.Off;
        }

        private void AddEye(string name, Vector3 localPosition)
        {
            var eye = new GameObject(name).transform;
            eye.SetParent(ViewHead, false);
            eye.localPosition = localPosition;
        }

        internal Vector3 CinematicShift
        {
            set => Renderer.transform.localPosition = value;
        }

        internal Transform Chest => bones[1];
        internal Vector3 RightWrist => bones[7].position;
        internal float Fear, Turn, Compression, WristLift;
        private DuctRiser rungShaft;
        private float rungBlend;

        internal void SetRungPose(DuctRiser shaft, float blend)
        {
            rungShaft = shaft;
            rungBlend = blend;
        }

        internal void Pose(float eye, float gait, bool moving, bool climbing, bool cinematic = false, bool crawl = false)
        {
            if (crawl && !climbing && !cinematic && crawlBlend >= .999f)
            {
                ApplyCrawl();
                return;
            }
            root.localScale = Vector3.one;
            float rhythm = moving ? Mathf.Sin(gait) : 0;
            float chestDepth = climbing ? Mathf.Lerp(-.27f, .077f, rungBlend) : -.18f;
            var chest = new Vector3(.014f * rhythm, Mathf.Max(.132f, eye * .53f) + .078f * rungBlend, chestDepth);
            float glance = 0;
            if (ViewHead != null && !climbing)
            {
                Vector3 gaze = root.InverseTransformDirection(ViewHead.forward);
                float yaw = Mathf.Atan2(gaze.x, gaze.z) * Mathf.Rad2Deg;
                glance = Mathf.Sign(yaw) * 23 * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(25, 130, Mathf.Abs(yaw)));
            }
            Quaternion spine = Quaternion.Euler(climbing ? 28 : 83, rhythm * 3.4f + glance, 0);
            if (ViewHead != null)
            {
                Vector3 expected = chest + spine * (skin.HeadRest - rest[1]);
                Vector3 headAt = root.InverseTransformPoint(ViewHead.position);
                chest += Vector3.ClampMagnitude(headAt - expected, .095f) * .58f;
                Vector3 neckAt = chest + spine * (rest[Neck] - rest[1]);
                Vector3 neckToward = headAt - neckAt;
                Vector3 neutral = spine * (skin.HeadRest - rest[Neck]);
                Quaternion neckTurn = Quaternion.Slerp(Quaternion.identity,
                    Quaternion.FromToRotation(neutral, neckToward), .62f);
                Set(Neck, neckAt, neckTurn * spine);
            }
            Vector3 pelvis = chest + spine * (rest[0] - rest[1]);
            if (!climbing) pelvis.y = Mathf.Max(.155f, pelvis.y);
            Set(0, pelvis, spine);
            Set(1, chest, spine);
            PoseArm(2, -1, Left, chest, spine, gait, moving, climbing, cinematic);
            PoseArm(5, 1, Right, chest, spine, gait + Mathf.PI, moving, climbing, cinematic);
            PoseLeg(8, -1, pelvis, spine, rhythm, climbing);
            PoseLeg(11, 1, pelvis, spine, -rhythm, climbing);
            if (crawl && !climbing && !cinematic) ApplyCrawl();
        }

        internal void PoseSeated()
        {
            Vector3 pelvis = Vector3.up * .57f;
            Set(0, pelvis, Quaternion.identity);
            Set(1, pelvis + rest[1] - rest[0], Quaternion.identity);
            for (int side = -1; side <= 1; side += 2)
            {
                int arm = side < 0 ? 2 : 5;
                int leg = side < 0 ? 8 : 11;
                Vector3 hip = pelvis + rest[leg] - rest[0];
                Vector3 ankle = PoseChain(leg, hip, new Vector3(side * .16f, .103f, .37f),
                    new Vector3(side * .19f, .55f, .59f), 1.02f, false);
                Set(leg + 2, ankle, Quaternion.identity);
                Vector3 wrist = PoseChain(arm, pelvis + rest[arm] - rest[0], new Vector3(side * .19f, .67f, .26f),
                    new Vector3(side * .34f, .65f, -.03f), 1.05f);
                int start = side < 0 ? 0 : DigitsPerHand;
                Vector3 basis = rest[arm + 2];
                Quaternion palm = Quaternion.Inverse(Basis(rest[FirstDigit + 2 * (start + 2)] - basis, Vector3.up));
                Set(arm + 2, wrist, palm);
                PoseDigits(start, basis, wrist, palm, Vector3.right, .39f);
            }
        }

        private void PoseArm(int first, float side, Hand hint, Vector3 chest, Quaternion spine,
            float phase, bool moving, bool climbing, bool cinematic)
        {
            Vector3 shoulder = chest + spine * (rest[first] - rest[1]);
            float cycle = moving ? Mathf.Cos(phase) : 0;
            float lift = moving ? Mathf.Max(0, Mathf.Sin(phase)) : 0;
            Vector3 wrist, elbow, forward, up;
            float curl;
            bool directed = cinematic && hint.Visible;
            if (directed)
            {
                wrist = root.InverseTransformPoint(hint.Position);
                elbow = root.InverseTransformPoint(hint.ElbowHint);
                forward = root.InverseTransformDirection(hint.Forward);
                up = root.InverseTransformDirection(hint.Up);
                curl = hint.Curl;
            }
            else if (climbing)
            {
                wrist = new Vector3(side * .255f, .58f + .16f * cycle, .27f);
                elbow = new Vector3(side * .34f, .12f, -.02f);
                forward = new Vector3(-side * .13f, .93f, .28f);
                up = Vector3.back;
                curl = .76f - .33f * lift;
                if (rungShaft != null && rungBlend > 0)
                    GripRung(side, ref wrist, ref forward, ref curl);
            }
            else
            {
                wrist = new Vector3(side * .22f, .041f + .052f * lift, (cinematic ? .16f : .36f) + .11f * cycle);
                elbow = new Vector3(side * .35f, .065f, -.04f);
                forward = new Vector3(-side * .12f, .035f, 1);
                up = Vector3.up;
                curl = .12f + .30f * lift;
            }
            if (!directed)
            {
                float reach = Mathf.Max(0, side * Turn);
                wrist.x += side * (.075f * reach + .05f * Compression);
                wrist.z += .08f * reach + .05f * Compression;
                wrist.y += climbing ? .045f * lift : .038f * reach;
                if (side > 0)
                {
                    wrist.y += WristLift;
                    wrist.z -= WristLift * .43f;
                    curl += WristLift * 2;
                }
                wrist += Fear * new Vector3(.007f * Mathf.Sin(phase + Time.time * 43),
                    .006f * Mathf.Sin(Time.time * 37), .004f * Mathf.Cos(Time.time * 31));
                curl += .16f * Fear + .16f * Compression;
                if (climbing && rungBlend == 0) curl = Mathf.Lerp(.94f, .24f, lift);
            }
            wrist = PoseChain(first, shoulder, wrist, elbow, cinematic ? 1.42f : 1.08f);
            Quaternion wristBasis = Basis(forward, up);
            int firstDigit = side < 0 ? 0 : DigitsPerHand;
            Vector3 wristRest = rest[first + 2];
            Vector3 middleBase = rest[FirstDigit + 2 * (firstDigit + 2)];
            Quaternion palm = wristBasis * Quaternion.Inverse(Basis(middleBase - wristRest, Vector3.up));
            Set(first + 2, wrist, palm);
            PoseDigits(firstDigit, wristRest, wrist, palm, wristBasis * Vector3.right, curl);
        }

        private void GripRung(float side, ref Vector3 wrist, ref Vector3 forward, ref float curl)
        {
            DuctRiser shaft = rungShaft;
            float height = root.position.y + .77f - shaft.ShaftMouth.y - DuctRiser.RungFirst;
            float phase = Mathf.Max(0, height / DuctRiser.RungSpacing + (side < 0 ? .42f : 0));
            float last = Mathf.Max(0, Mathf.Floor((shaft.ShaftLength - DuctRiser.RungEndInset -
                DuctRiser.RungFirst - .001f) / DuctRiser.RungSpacing));
            float travel = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.69f, .99f, phase % 1));
            float rung = Mathf.Min(last, Mathf.Floor(phase) + travel);
            float lift = Mathf.Sin(travel * Mathf.PI);
            Vector3 grip = shaft.ShaftMouth + Vector3.up * (DuctRiser.RungFirst + rung * DuctRiser.RungSpacing - .014f)
                + shaft.RungSide * (DuctRiser.RungFace - .056f - .074f * lift) + shaft.Heading * (.147f * side);
            wrist = Vector3.Lerp(wrist, root.InverseTransformPoint(grip), rungBlend);
            forward = Vector3.Lerp(forward, new Vector3(-side * .07f, .52f, .86f), rungBlend);
            curl = Mathf.Lerp(curl, .84f - .53f * lift, rungBlend);
        }

        private void PoseDigits(int firstDigit, Vector3 wristRest, Vector3 wrist, Quaternion palm, Vector3 bendAxis,
            float curl)
        {
            for (int digit = 0; digit < DigitsPerHand; digit++)
            {
                int proximal = FirstDigit + 2 * (firstDigit + digit);
                Vector3 start = wrist + palm * (rest[proximal] - wristRest);
                Vector3 upper = rest[proximal + 1] - rest[proximal];
                Quaternion basePose = Quaternion.AngleAxis((digit == 0 ? 8 : 49) * curl, bendAxis) * palm;
                Quaternion tipPose = Quaternion.AngleAxis((digit == 0 ? 13 : 44) * curl, bendAxis) * basePose;
                Vector3 joint = start + basePose * upper;
                Set(proximal, start, basePose);
                Set(proximal + 1, joint, tipPose);
            }
        }

        private void PoseLeg(int first, float side, Vector3 pelvis, Quaternion spine, float sweep, bool climbing)
        {
            Vector3 hip = pelvis + spine * (rest[first] - rest[0]);
            Vector3 foot = climbing
                ? hip + new Vector3(side * .04f, -.57f + .09f * sweep, -.23f - .13f * sweep)
                : new Vector3(side * .16f, .10f, hip.z - .62f + .12f * sweep);
            Vector3 kneeGuide = climbing ? hip + new Vector3(side * .07f, -.29f, .19f) :
                hip + new Vector3(side * .28f, -.21f, -.32f);
            foot = PoseChain(first, hip, foot, kneeGuide, 1.05f, stretchX: false);
            Set(first + 2, foot, Quaternion.Euler(climbing ? -11 : 65, side * (10 + sweep * 7), side * -8));
        }

        private Vector3 PoseChain(int first, Vector3 start, Vector3 tip, Vector3 bendGuide, float limit, bool stretchX = true)
        {
            Vector3 bindUpper = rest[first + 1] - rest[first];
            Vector3 bindLower = rest[first + 2] - rest[first + 1];
            float upper = bindUpper.magnitude, lower = bindLower.magnitude;
            Vector3 axis = (tip - start).normalized;
            float distance = Mathf.Clamp(Vector3.Distance(tip, start), .055f, (upper + lower) * limit - .004f);
            float stretch = Mathf.Max(1, (distance + .004f) / (upper + lower));
            upper *= stretch;
            lower *= stretch;
            Vector3 joint = BendJoint(start, axis, distance, upper, lower, bendGuide - start);
            tip = start + axis * distance;
            Vector3 scale = stretchX ? new Vector3(stretch, 1, 1) : new Vector3(1, stretch, 1);
            Set(first, start, Align(bindUpper, joint - start), scale);
            Set(first + 1, joint, Align(bindLower, tip - joint), scale);
            return tip;
        }

        private static Vector3 BendJoint(Vector3 start, Vector3 axis, float distance, float upper, float lower, Vector3 guide)
        {
            Vector3 bend = Vector3.ProjectOnPlane(guide, axis).normalized;
            if (bend.sqrMagnitude < .1f) bend = Vector3.ProjectOnPlane(Vector3.down, axis).normalized;
            float along = (upper * upper - lower * lower + distance * distance) / (2 * distance);
            return start + axis * along + bend * Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        }

        private static Quaternion Align(Vector3 from, Vector3 to) =>
            Basis(to, Vector3.up) * Quaternion.Inverse(Basis(from, Vector3.up));

        private static Quaternion Basis(Vector3 forward, Vector3 up)
        {
            if (Mathf.Abs(Vector3.Dot(forward.normalized, up.normalized)) > .98f)
                up = Mathf.Abs(forward.normalized.z) < .98f ? Vector3.forward : Vector3.right;
            return Quaternion.LookRotation(forward, up);
        }

        private void Set(int bone, Vector3 at, Quaternion angle, Vector3? scale = null)
        {
            bones[bone].SetLocalPositionAndRotation(at, angle);
            bones[bone].localScale = scale ?? Vector3.one;
        }
    }
}
