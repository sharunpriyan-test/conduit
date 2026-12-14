using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class AdaMotionLibrary
    {
        internal const int JointCount = 23;
        private const int FrameBytes = JointCount * 6;
        private const float Unit = 1f / 4096;
        private readonly byte[] data;
        private readonly Dictionary<string, Clip> byName = new(StringComparer.Ordinal);
        internal readonly Clip[] Clips;

        internal sealed class Clip
        {
            internal readonly string Name, DisplayName;
            internal readonly float Duration;
            internal readonly int FrameCount, Offset;

            internal Clip(string name, float duration, int frameCount, int offset)
            {
                Name = name;
                DisplayName = name.Replace('_', ' ');
                Duration = duration;
                FrameCount = frameCount;
                Offset = offset;
            }
        }

        private static AdaMotionLibrary library;
        internal static AdaMotionLibrary Load()
        {
            if (library != null) return library;
            TextAsset asset = Resources.Load<TextAsset>("Vent/AdaMotion");
            if (asset == null) throw new InvalidDataException("Missing Ada animation library");
            library = new AdaMotionLibrary(asset.bytes);
            Resources.UnloadAsset(asset);
            return library;
        }

        private AdaMotionLibrary(byte[] data)
        {
            this.data = data;
            using var stream = new MemoryStream(data, writable: false);
            using var reader = new BinaryReader(stream);
            if (reader.ReadUInt32() != 0x314D4741) throw new InvalidDataException("Unknown Ada animation library");
            Clips = new Clip[reader.ReadUInt16()];
            for (int i = 0; i < Clips.Length; i++)
            {
                string name = Encoding.ASCII.GetString(reader.ReadBytes(reader.ReadByte()));
                float duration = reader.ReadSingle();
                int frames = reader.ReadUInt16();
                if (string.IsNullOrEmpty(name) || !(duration > 0 && duration < 120) || frames < 2 ||
                    stream.Position + frames * FrameBytes > stream.Length)
                    throw new InvalidDataException("Invalid Ada animation clip " + name);
                var clip = new Clip(name, duration, frames, (int)stream.Position);
                Clips[i] = clip;
                byName.Add(name, clip);
                stream.Position += frames * FrameBytes;
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Unread Ada animation data");
        }

        internal Clip Find(string name) => byName[name];

        internal void Sample(Clip clip, float progress, Vector3[] pose)
        {
            float frame = Mathf.Clamp01(progress) * (clip.FrameCount - 1);
            int first = Mathf.Min((int)frame, clip.FrameCount - 2);
            float blend = frame - first;
            int at = clip.Offset + first * FrameBytes;
            for (int i = 0; i < JointCount; i++, at += 6)
            {
                Vector3 a = Joint(at);
                Vector3 b = Joint(at + FrameBytes);
                pose[i] = Vector3.LerpUnclamped(a, b, blend);
            }
        }

        private Vector3 Joint(int at) => new Vector3(Value(at), Value(at + 2), Value(at + 4));
        private float Value(int at) => unchecked((short)(data[at] | data[at + 1] << 8)) * Unit;
    }
}
