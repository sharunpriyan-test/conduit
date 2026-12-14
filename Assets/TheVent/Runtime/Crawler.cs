using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class Crawler
    {
        internal readonly Transform Root;
        private readonly Transform[] arms = new Transform[8];
        private readonly Transform[] hands = new Transform[2];
        private readonly Transform[] boots = new Transform[2];
        private readonly Transform skull, neck, chest, waist, ghostBadge;

        internal Crawler(DuctWorld world)
        {
            Root = new GameObject("Ada Moreno's ghost").transform;
            Root.SetParent(world.Root, false);
            Material skin = world.DetailMaterial("Cold mottled skin", new Color(.248f, .252f, .274f), .15f, "SkinSurface");
            Material clothing = world.DetailMaterial("Faded coveralls", new Color(.165f, .223f, .265f), .10f, "CoverallSurface");
            chest = world.UncannyTorso("Chest", Root, new Vector3(0, .365f, .06f),
                new Vector3(.312f, .209f, .69f), clothing);
            waist = world.UncannyTorso("Waist", Root, new Vector3(0, .28f, -.337f),
                new Vector3(.216f, .134f, .39f), clothing);
            world.DressCoveralls(chest, false);
            skull = world.AttachUncannyHead("Skull", Root, new Vector3(0, .55f, .401f),
                new Vector3(.196f, .271f, .23f), UncannyFace.Ada);
            neck = world.CharacterLimb("Long tapered neck", Root, Vector3.zero, Vector3.one, skin, bare: true, angular: true);
            world.AttachUncannyEye(skull, UncannyFace.Ada, true, Vector3.one);
            world.AttachUncannyEye(skull, UncannyFace.Ada, false, Vector3.one);
            world.AddAdaHair(skull);
            var badge = world.DetailMaterial("Faded employee badge", new Color(.52f, .53f, .44f), .17f, "PaintedWear");
            ghostBadge = world.FormedCase("Blank badge clip", Root, new Vector3(.10f, .468f, .23f),
                new Vector3(.059f, .014f, .084f), badge);
            for (int i = 0; i < arms.Length; i++)
            {
                bool bare = i < 4 && i % 2 != 0;
                arms[i] = world.CharacterLimb("Extended joint", Root, Vector3.zero, Vector3.one, bare ? skin : clothing,
                    bare, angular: true);
            }
            for (int i = 0; i < hands.Length; i++)
            {
                hands[i] = world.CharacterHand(Root, skin, i == 0, false);
                boots[i] = world.WorkBoot(Root, Vector3.zero, new Vector3(.085f, .094f, .157f));
            }
            Pose(0, false);
            Root.gameObject.SetActive(false);
        }

        internal void PoseAda(Vector3[] joints, float clearance, float halfWidth)
        {
            float height = .01f;
            float width = .01f;
            for (int i = 0; i < joints.Length; i++)
            {
                if (i is 5 or 6) continue;
                height = Mathf.Max(height, joints[i].y);
                width = Mathf.Max(width, Mathf.Abs(joints[i].x));
            }
            float fit = Mathf.Min(1, Mathf.Min(clearance / (height + .13f), halfWidth / (width + .075f)));
            Root.localScale = Vector3.one * fit;
            Vector3 hips = joints[0];
            Vector3 center = joints[1];
            Vector3 spine = (joints[3] - hips).normalized;
            Vector3 right = (joints[11] - joints[7]).normalized;
            Vector3 back = Vector3.Cross(spine, right).normalized;
            Quaternion torso = Quaternion.LookRotation(spine, back);
            chest.SetLocalPositionAndRotation(Vector3.Lerp(center, joints[2], .21f), torso);
            chest.localScale = new Vector3(.285f, .192f, Mathf.Clamp(Vector3.Distance(hips, joints[3]) * 1.19f, .29f, .56f));
            waist.SetLocalPositionAndRotation(Vector3.Lerp(hips, center, .19f), torso);
            waist.localScale = new Vector3(.209f, .144f, .27f);
            ghostBadge.SetLocalPositionAndRotation(chest.localPosition - back * .086f + right * .073f +
                spine * .082f, torso);

            Vector3 face = joints[5].normalized;
            Vector3 up = joints[6].normalized;
            skull.SetLocalPositionAndRotation(joints[4] + up * .043f + face * .023f, Quaternion.LookRotation(face, up));
            SetBone(neck, joints[3] - spine * .063f, skull.localPosition - up * .067f, .069f);
            for (int side = 0; side < 2; side++)
            {
                int arm = 7 + side * 4;
                SetBone(arms[side * 2], joints[arm], joints[arm + 1], .064f);
                SetBone(arms[side * 2 + 1], joints[arm + 1], joints[arm + 2], .053f);
                PoseEnd(hands[side], joints[arm + 2], joints[arm + 3] - joints[arm + 2]);
                int leg = 15 + side * 4;
                SetBone(arms[4 + side * 2], joints[leg], joints[leg + 1], .071f);
                SetBone(arms[5 + side * 2], joints[leg + 1], joints[leg + 2], .059f);
                PoseEnd(boots[side], joints[leg + 2], joints[leg + 3] - joints[leg + 2]);
            }
        }

        internal void Pose(float phase, bool moving)
        {
            float sway = moving ? Mathf.Sin(phase) : 0;
            chest.localPosition = new Vector3(.026f * sway, .37f + .027f * Mathf.Abs(sway), .06f);
            skull.localPosition = new Vector3(.06f * sway, .54f + sway * .019f, .427f);
            skull.localRotation = Quaternion.Euler(-6 + sway * 8, sway * 12, sway * 9);
            SetBone(neck, chest.localPosition + new Vector3(0, .013f, .242f), skull.localPosition - Vector3.up * .082f, .073f);
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1 : 1;
                float reach = sway * sign;
                Vector3 shoulder = new Vector3(sign * .108f, .40f, .28f);
                Vector3 elbow = new Vector3(sign * .43f, .24f + .045f * reach, .20f + .21f * reach);
                Vector3 hand = new Vector3(sign * .49f, .078f, .48f + .33f * reach);
                SetBone(arms[side * 2], shoulder, elbow, .074f);
                SetBone(arms[side * 2 + 1], elbow, hand, .058f);
                PoseEnd(hands[side], hand, new Vector3(sign * .115f, 0, .7f));
                Vector3 hip = new Vector3(sign * .080f, .25f, -.34f);
                Vector3 knee = new Vector3(sign * .35f, .15f, -.57f - .16f * reach);
                Vector3 foot = new Vector3(sign * .35f, .066f, -.81f - .25f * reach);
                SetBone(arms[4 + side * 2], hip, knee, .075f);
                SetBone(arms[5 + side * 2], knee, foot, .062f);
                PoseEnd(boots[side], foot, new Vector3(sign * .2f, 0, -1f));
            }
        }

        private static void PoseEnd(Transform part, Vector3 position, Vector3 direction)
        {
            if (part == null || direction.sqrMagnitude < .00001f) return;
            Vector3 up = Mathf.Abs(direction.normalized.y) > .94f ? Vector3.forward : Vector3.up;
            part.SetLocalPositionAndRotation(position, Quaternion.LookRotation(direction, up));
        }

        private static void SetBone(Transform limb, Vector3 a, Vector3 b, float girth)
        {
            limb.localPosition = (a + b) * .5f;
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, b - a);
            limb.localScale = new Vector3(girth, Vector3.Distance(a, b) * .58f, girth);
        }
    }
}
