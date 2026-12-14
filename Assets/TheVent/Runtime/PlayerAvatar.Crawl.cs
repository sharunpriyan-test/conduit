using System.IO;
using UnityEngine;

namespace HolidayMaintenance
{
    internal enum PlayerCrawl { None, Crawling, LowCrawl, Backwards }

    internal sealed class PlayerCrawlMotion
    {
        internal readonly struct Joint
        {
            internal readonly Vector3 Position;
            internal readonly Quaternion Rotation;

            internal Joint(Vector3 position, Quaternion rotation)
            {
                Position = position;
                Rotation = rotation;
            }

            internal static Joint Blend(Joint a, Joint b, float weight) =>
                new(Vector3.Lerp(a.Position, b.Position, weight), Quaternion.Slerp(a.Rotation, b.Rotation, weight));
        }

        internal sealed class Clip
        {
            private readonly int frames, joints;
            private readonly Joint[] keys;
            internal readonly float Stride, HeightScale;
            internal readonly Vector3 AverageHead;

            internal Clip(BinaryReader reader, int joints)
            {
                this.joints = joints;
                frames = reader.ReadInt32();
                Stride = reader.ReadSingle();
                HeightScale = reader.ReadSingle();
                keys = new Joint[frames * joints];
                Vector3 head = Vector3.zero;
                for (int i = 0; i < keys.Length; i++)
                {
                    var position = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    var rotation = new Quaternion(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                    keys[i] = new Joint(position, rotation);
                    if (i % joints == joints - 1) head += position;
                }
                AverageHead = head / frames;
            }

            internal Joint Sample(int joint, float phase)
            {
                float frame = phase * frames;
                int current = Mathf.FloorToInt(frame) % frames;
                int next = (current + 1) % frames;
                return Joint.Blend(keys[current * joints + joint], keys[next * joints + joint], frame - Mathf.Floor(frame));
            }
        }

        private readonly Clip[] clips;
        internal int Head { get; }

        internal PlayerCrawlMotion(int rigJoints)
        {
            var source = Resources.Load<TextAsset>("Vent/Player/CrawlMotion");
            using var reader = new BinaryReader(new MemoryStream(source.bytes));
            if (reader.ReadUInt32() != 0x314C5243 || reader.ReadInt32() != rigJoints + 1 || reader.ReadInt32() != 3)
                throw new InvalidDataException("The player crawl clips do not fit the player rig");
            Head = rigJoints;
            clips = new[] { new Clip(reader, Head + 1), new Clip(reader, Head + 1), new Clip(reader, Head + 1) };
        }

        internal Clip this[PlayerCrawl motion] => clips[(int)motion - 1];
    }

    internal sealed partial class PlayerAvatar
    {
        private PlayerCrawl crawlMotion, previousCrawl;
        private float crawlPhase, previousPhase, crawlBlend, clipBlend;
        private PlayerCrawlMotion Motion => skin.Crawl;
        internal PlayerCrawl CurrentCrawl { get; private set; }

        internal void ResetCrawl()
        {
            CurrentCrawl = crawlMotion = previousCrawl = PlayerCrawl.None;
            crawlPhase = previousPhase = crawlBlend = 0;
            clipBlend = 1;
            root.localScale = Vector3.one;
        }

        internal void AdvanceCrawl(PlayerCrawl requested, float meters, bool reverse, float dt)
        {
            CurrentCrawl = requested;
            crawlBlend = Mathf.MoveTowards(crawlBlend, requested == PlayerCrawl.None ? 0 : 1, dt * 7);
            if (requested == PlayerCrawl.None)
            {
                if (crawlBlend == 0) ResetCrawl();
                return;
            }

            if (crawlMotion != requested)
            {
                previousCrawl = crawlMotion;
                previousPhase = crawlPhase;
                crawlMotion = requested;
                clipBlend = previousCrawl != PlayerCrawl.None && crawlBlend > .2f ? 0 : 1;
                if (requested == PlayerCrawl.Backwards) crawlPhase = 0;
            }
            clipBlend = Mathf.MoveTowards(clipBlend, 1, dt * 7);
            float distance = meters * (reverse && requested != PlayerCrawl.Backwards ? -1 : 1);
            crawlPhase = Mathf.Repeat(crawlPhase + distance / Motion[crawlMotion].Stride, 1);
            // Blend out of a held retreat pose without continuing the encounter's clip.
            if (clipBlend < 1 && previousCrawl != PlayerCrawl.Backwards)
                previousPhase = Mathf.Repeat(previousPhase + distance / Motion[previousCrawl].Stride, 1);
        }

        private float CrouchScale()
        {
            float height = Motion[crawlMotion].HeightScale;
            return clipBlend < 1 ? Mathf.Lerp(Motion[previousCrawl].HeightScale, height, clipBlend) : height;
        }

        internal Vector3 CrawlEye(Vector3 procedural, Quaternion look, float animationMotion)
        {
            if (crawlMotion == PlayerCrawl.None || crawlBlend == 0) return procedural;
            Vector3 eye = Motion[crawlMotion].AverageHead;
            if (clipBlend < 1) eye = Vector3.Lerp(Motion[previousCrawl].AverageHead, eye, clipBlend);
            eye = Vector3.Lerp(eye, SampleCrawl(Motion.Head).Position, Mathf.Clamp01(animationMotion));
            eye.y *= CrouchScale();
            eye += look * EyeCenter;
            eye.y = Mathf.Clamp(eye.y, .135f, crawlMotion == PlayerCrawl.LowCrawl ? .43f : .70f);
            return Vector3.Lerp(procedural, eye, crawlBlend);
        }

        private PlayerCrawlMotion.Joint SampleCrawl(int bone)
        {
            var target = Motion[crawlMotion].Sample(bone, crawlPhase);
            if (clipBlend >= 1) return target;
            var prior = Motion[previousCrawl].Sample(bone, previousPhase);
            return PlayerCrawlMotion.Joint.Blend(prior, target, clipBlend);
        }

        private void ApplyCrawl()
        {
            if (crawlMotion == PlayerCrawl.None || crawlBlend == 0) return;
            root.localScale = new Vector3(1, Mathf.Lerp(1, CrouchScale(), crawlBlend), 1);
            for (int i = 0; i < bones.Length; i++)
            {
                var target = SampleCrawl(i);
                Set(i, Vector3.Lerp(bones[i].localPosition, target.Position, crawlBlend),
                    Quaternion.Slerp(bones[i].localRotation, target.Rotation, crawlBlend));
            }
        }
    }
}
