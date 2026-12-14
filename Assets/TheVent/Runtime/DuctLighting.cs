using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace HolidayMaintenance
{
    internal enum FixtureCondition { Steady, Off, Flicker, Broken, Adapter, Wires, Surge, Detour }

    internal sealed class DuctFixture
    {
        private static readonly int Glow = Shader.PropertyToID("_GlowStrength");
        internal readonly Transform Mount;
        internal readonly Vector3 Position, Axis, Normal;
        internal readonly FixtureCondition Condition;
        internal readonly Light Lamp;
        internal readonly Vector3 SpillOrigin;
        internal readonly float SpillRangeSquared;
        internal readonly Color SpillTint;
        private readonly MeshRenderer tube;
        private readonly Transform damage;
        private readonly List<(DuctSpillReceiver receiver, int index)> spillTargets = new();
        private readonly MaterialPropertyBlock properties = new();
        private readonly float intensity;
        private float renderedPower = -1;
        private bool visibleDamage, spillEnabled;
        internal float SpillPower => renderedPower;

        internal DuctFixture(Transform mount, Light lamp, Transform damage, FixtureCondition condition)
        {
            Mount = mount;
            Position = mount.position;
            Axis = mount.right;
            Normal = mount.up;
            Condition = condition;
            Lamp = lamp;
            this.damage = damage;
            tube = mount.GetComponent<MeshRenderer>();
            intensity = lamp != null ? lamp.intensity : 0;
            if (lamp != null)
            {
                SpillOrigin = lamp.transform.position;
                SpillRangeSquared = lamp.range * lamp.range;
                SpillTint = lamp.color.linear * intensity;
            }
        }

        internal void BindSpill(DuctSpillReceiver receiver, int index) => spillTargets.Add((receiver, index));

        internal void Apply(float power, bool nearby, bool shattered)
        {
            bool damaged = shattered || Condition is FixtureCondition.Broken or FixtureCondition.Adapter or FixtureCondition.Wires;
            bool initial = renderedPower < 0;
            if (initial || visibleDamage != damaged)
            {
                visibleDamage = damaged;
                tube.enabled = !damaged;
                if (damage != null) damage.gameObject.SetActive(damaged);
            }
            bool resetPower = Mathf.Abs(renderedPower - power) >= .004f;
            if (Lamp != null)
            {
                bool enabled = nearby && power > .002f;
                if (initial || spillEnabled != enabled)
                {
                    spillEnabled = enabled;
                    Lamp.enabled = enabled;
                }
                if (resetPower) Lamp.intensity = intensity * power;
            }
            if (!resetPower) return;
            renderedPower = power;
            properties.SetFloat(Glow, .56f * power);
            tube.SetPropertyBlock(properties);
            foreach (var (receiver, index) in spillTargets) receiver.SetPower(index, power);
        }
    }

    internal sealed class DuctLighting
    {
        internal const float SurgeDuration = .16f;
        internal const float ArcDuration = .58f;
        private const float DetourCycle = 9.2f;
        private const float DetourDark = 4.4f;
        private const float ActiveRadius = 14f;
        internal float EntryFront = float.PositiveInfinity;
        private readonly int[] closest = new int[5];
        private readonly float[] distances = new float[5];
        private readonly List<DuctFixture> fixtures;
        private readonly List<Transform> sparks;
        private readonly Vector3 blackoutCenter;
        private readonly float[] phases, tripOffsets;
        private readonly bool[] shattered;
        private float time, nextSurge, arcEnd, surgeStart;
        private int surged = -1, arc = -1;
        private bool drawArc, mutedFlashes;
        internal bool Blackout { get; set; }
        internal IReadOnlyList<DuctFixture> Fixtures => fixtures;

        internal DuctLighting(List<DuctFixture> fixtures, List<Transform> sparks, Vector3 blackoutCenter, int seed)
        {
            this.fixtures = fixtures;
            this.sparks = sparks;
            this.blackoutCenter = blackoutCenter;
            var random = new Random(seed);
            phases = new float[fixtures.Count];
            tripOffsets = new float[fixtures.Count];
            shattered = new bool[fixtures.Count];
            for (int i = 0; i < fixtures.Count; i++)
            {
                phases[i] = (float)random.NextDouble() * 13.7f;
                tripOffsets[i] = random.Next(2) == 0 ? -.85f - (float)random.NextDouble() * .95f :
                    .55f + (float)random.NextDouble() * .95f;
            }
        }

        internal DuctFixture DemoFixture => fixtures.Find(fixture => fixture.Condition == FixtureCondition.Surge);
        internal float TripOffset(int fixture) => tripOffsets[fixture];
        internal bool IsShattered(int fixture) => shattered[fixture];
        internal bool DetourLit => DetourPower > .24f;

        internal void Tick(float dt, Vector3 before, Vector3 at, float flashing, VentAudio audio, bool allowBurst = true)
        {
            time += dt;
            mutedFlashes = flashing < .35f;
            if (surged >= 0 && time - surgeStart >= SurgeDuration)
            {
                shattered[surged] = true;
                arc = surged;
                arcEnd = time + ArcDuration;
                drawArc = !mutedFlashes;
                nextSurge = time + 5.2f;
                audio.At("fixture-pop", fixtures[surged].Position, .88f);
                audio.Ring();
                surged = -1;
            }
            if (allowBurst && surged < 0 && time >= nextSurge && !Blackout && (before - at).sqrMagnitude > .000001f)
            {
                for (int i = 0; i < fixtures.Count; i++)
                {
                    if (fixtures[i].Condition != FixtureCondition.Surge || shattered[i] || !CrossedFixture(i, before, at)) continue;
                    surged = i;
                    surgeStart = time;
                    audio.At("fixture-surge", fixtures[i].Position, .33f);
                    break;
                }
            }
            Refresh(at);
        }

        private bool CrossedFixture(int index, Vector3 before, Vector3 at)
        {
            DuctFixture fixture = fixtures[index];
            Vector3 center = fixture.Position - fixture.Normal * .87f;
            Vector3 offset = at - center;
            if (offset.sqrMagnitude > 8.2f) return false;
            Vector3 axis = fixture.Axis;
            float to = Vector3.Dot(offset, axis);
            if ((offset - axis * to).sqrMagnitude > .93f * .93f) return false;
            float from = Vector3.Dot(before - center, axis);
            float direction = Mathf.Sign(to - from);
            float trigger = direction * tripOffsets[index];
            return (from - trigger) * direction < 0 && (to - trigger) * direction >= 0;
        }

        internal void Refresh(Vector3 at)
        {
            // Keep the baked wall/floor spill. Only the closest fixtures illuminate moving props.
            int count = QualitySettings.pixelLightCount <= 1 ? 3 : closest.Length;
            for (int n = 0; n < count; n++) { closest[n] = -1; distances[n] = ActiveRadius * ActiveRadius; }
            for (int i = 0; i < fixtures.Count; i++)
            {
                float d = (fixtures[i].Position - at).sqrMagnitude;
                if (d >= distances[count - 1] || Baseline(i) == 0) continue;
                int slot = count - 1;
                while (slot > 0 && d < distances[slot - 1])
                {
                    closest[slot] = closest[slot - 1];
                    distances[slot] = distances[slot - 1];
                    slot--;
                }
                closest[slot] = i;
                distances[slot] = d;
            }
            for (int i = 0; i < fixtures.Count; i++)
            {
                DuctFixture fixture = fixtures[i];
                float distanceSquared = (fixture.Position - at).sqrMagnitude;
                bool near = false;
                if (distanceSquared < ActiveRadius * ActiveRadius)
                    for (int n = 0; n < count; n++) near |= closest[n] == i;
                float power = Baseline(i);
                if (fixture.Condition == FixtureCondition.Flicker && distanceSquared < 19 * 19)
                    power = Mathf.Lerp(Power(i), power, Mathf.SmoothStep(0, 1, (distanceSquared - 12 * 12) / (19 * 19 - 12 * 12)));
                else if (i == surged) power = Power(i);
                // Keep distant covers visible while activating only nearby realtime spill lights.
                fixture.Apply(power, near, shattered[i]);
            }
            DrawSparks();
        }

        internal bool IsLit(Vector3 at)
        {
            Vector3 chest = at + Vector3.up * .42f;
            for (int i = 0; i < fixtures.Count; i++)
            {
                DuctFixture fixture = fixtures[i];
                Vector3 offset = chest - fixture.Position;
                if (fixture.Lamp != null && offset.sqrMagnitude < 2.1f * 2.1f && Power(i) > .29f) return true;
            }
            return false;
        }

        internal float Power(int index)
        {
            DuctFixture fixture = fixtures[index];
            float level = Baseline(index);
            if (level == 0) return 0;
            if (index == surged)
            {
                float ramp = Mathf.Clamp01((time - surgeStart) / SurgeDuration);
                return mutedFlashes ? Mathf.Lerp(1, .37f, ramp) : 1.6f + ramp * ramp * 5.7f;
            }
            if (fixture.Condition != FixtureCondition.Flicker || mutedFlashes) return level;
            float phase = Mathf.Repeat(time + phases[index], 4.1f);
            float dip = Mathf.Max(Pulse(phase, .9f, .21f), Pulse(phase, 2.75f, .36f));
            return Mathf.Lerp(1, .05f, dip);
        }

        private float Baseline(int index)
        {
            DuctFixture fixture = fixtures[index];
            if (fixture.Lamp == null || shattered[index] || Blackout && (fixture.Position - blackoutCenter).sqrMagnitude < 4.6f * 4.6f)
                return 0;
            if (fixture.Position.z > EntryFront && fixture.Position.z < 55 && Mathf.Abs(fixture.Position.x) < 1)
                return 0;
            return fixture.Condition == FixtureCondition.Detour ? DetourPower : 1;
        }

        private float DetourPower
        {
            get
            {
                float phase = Mathf.Repeat(time, DetourCycle);
                if (phase < DetourDark) return 0;
                return Mathf.Min(Mathf.SmoothStep(0, 1, (phase - DetourDark) * 3.3f),
                    Mathf.SmoothStep(0, 1, (DetourCycle - phase) * 3.3f));
            }
        }

        private static float Pulse(float t, float center, float width) =>
            1 - Mathf.SmoothStep(0, 1, Mathf.Abs(t - center) / width);

        private void DrawSparks()
        {
            bool active = drawArc && arc >= 0 && time < arcEnd;
            float age = ArcDuration - (arcEnd - time);
            for (int i = 0; i < sparks.Count; i++)
            {
                Transform piece = sparks[i];
                bool visible = active && age < .30f + (i % 5) * .061f;
                if (piece.gameObject.activeSelf != visible) piece.gameObject.SetActive(visible);
                if (!visible) continue;
                DuctFixture fixture = fixtures[arc];
                float bearing = i * 2.399f;
                Vector3 lateral = fixture.Axis * Mathf.Cos(bearing) + Vector3.Cross(fixture.Axis, fixture.Normal) * Mathf.Sin(bearing);
                Vector3 velocity = lateral * (.29f + (i % 4) * .21f) - fixture.Normal * (.65f + i % 3 * .19f);
                piece.position = fixture.Position - fixture.Normal * .052f + lateral * .08f +
                    velocity * age + Vector3.down * (2.1f * age * age);
                piece.rotation = Quaternion.LookRotation(velocity + Vector3.down * (4.2f * age));
                float width = .013f - age * .013f;
                piece.localScale = new Vector3(width, width, (.081f + (i % 3) * .014f) * (1 - age / ArcDuration));
            }
        }
    }
}
