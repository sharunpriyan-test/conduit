using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class DuctWorld
    {
        internal int MaxSpillSources { get; private set; }

        internal void BindFixtureSpill()
        {
            int shellLayer = LayerMask.NameToLayer("Duct shell");
            if (shellLayer < 0) return;
            ductMetal.EnableKeyword("DUCT_FIXTURE_SPILL");
            riserMetal.EnableKeyword("DUCT_FIXTURE_SPILL");
            grateMetal.EnableKeyword("DUCT_FIXTURE_SPILL");
            foreach (DuctFixture fixture in ductFixtures)
                if (fixture.Lamp != null) fixture.Lamp.cullingMask &= ~(1 << shellLayer);

            var nearby = new List<DuctFixture>();
            foreach (MeshRenderer renderer in Root.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material material = renderer.sharedMaterial;
                if (material != ductMetal && material != riserMetal && material != grateMetal) continue;
                renderer.gameObject.layer = shellLayer;
                Bounds bounds = renderer.bounds;
                // Select conservatively near a kit seam. The shader still uses the exact light radius.
                bounds.Expand(.24f);
                nearby.Clear();
                foreach (DuctFixture fixture in ductFixtures)
                {
                    if (fixture.Lamp != null && bounds.SqrDistance(fixture.SpillOrigin) < fixture.SpillRangeSquared)
                        nearby.Add(fixture);
                }
                MaxSpillSources = Mathf.Max(MaxSpillSources, nearby.Count);
                if (nearby.Count > DuctSpillReceiver.MaxSources)
                    nearby.Sort((a, b) => bounds.SqrDistance(a.SpillOrigin).CompareTo(bounds.SqrDistance(b.SpillOrigin)));
                if (nearby.Count > 0) new DuctSpillReceiver(renderer, nearby);
            }
        }
    }

    internal sealed class DuctSpillReceiver
    {
        internal const int MaxSources = 12;
        private static readonly int OriginsId = Shader.PropertyToID("_FixtureOrigins");
        private static readonly int EnergyId = Shader.PropertyToID("_FixtureEnergy");
        private static readonly int CountId = Shader.PropertyToID("_FixtureCount");
        private readonly MeshRenderer renderer;
        private readonly MaterialPropertyBlock properties = new();
        private readonly Vector4[] energy;
        private readonly Vector4[] tint;

        internal DuctSpillReceiver(MeshRenderer renderer, List<DuctFixture> fixtures)
        {
            this.renderer = renderer;
            int count = Mathf.Min(fixtures.Count, MaxSources);
            var origins = new Vector4[MaxSources];
            energy = new Vector4[MaxSources];
            tint = new Vector4[count];
            for (int i = 0; i < count; i++)
            {
                DuctFixture fixture = fixtures[i];
                Vector3 at = fixture.SpillOrigin;
                origins[i] = new Vector4(at.x, at.y, at.z, 1 / fixture.SpillRangeSquared);
                tint[i] = fixture.SpillTint;
                energy[i] = tint[i] * fixture.SpillPower;
                fixture.BindSpill(this, i);
            }
            renderer.GetPropertyBlock(properties);
            properties.SetFloat(CountId, count);
            properties.SetVectorArray(OriginsId, origins);
            ApplyEnergy();
        }

        internal void SetPower(int index, float power)
        {
            energy[index] = tint[index] * power;
            ApplyEnergy();
        }

        private void ApplyEnergy()
        {
            properties.SetVectorArray(EnergyId, energy);
            renderer.SetPropertyBlock(properties);
        }
    }
}
