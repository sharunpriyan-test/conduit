using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class MimicActor
    {
        // The FBX crawl advances 1.721 m per cycle before fitting it to the duct.
        private const float ModelScale = .77f;
        internal const float Stride = 1.721f * ModelScale;
        internal const float LowClearanceScale = .55f;
        internal readonly Transform Root;
        private readonly GameObject model;
        private readonly Transform head;
        private readonly AnimationClip run;
        private float distance, poseDelay;

        internal MimicActor(DuctWorld world)
        {
            Root = new GameObject("Voice mimic").transform;
            Root.SetParent(world.Root, false);
            Root.gameObject.SetActive(false);

            model = Object.Instantiate(Resources.Load<GameObject>("Vent/Mimic/Enemy"), Root);
            model.transform.localScale = Vector3.one * ModelScale;
            run = Resources.Load<AnimationClip>("Vent/Mimic/Run");
            Transform[] bones = model.GetComponentInChildren<SkinnedMeshRenderer>(true).bones;
            foreach (Transform bone in bones)
            {
                if (bone.name != "mixamorig:Head") continue;
                head = bone;
                break;
            }
            grips = MakeGrips(world, bones);
            bodyShadow = world.MimicShadow(Root, "Mimic body shadow", new Vector2(.82f, 1.48f), .39f);
            Restart();
        }

        internal Vector3 FacePosition => head.position + Root.up * .035f;

        internal void Restart(float heightScale = 1)
        {
            poseDelay = 0;
            Root.localScale = new Vector3(1, heightScale, 1);
            PoseAtDistance(Stride * .265f);
        }

        internal void PoseAtDistance(float meters)
        {
            ReleaseGrips();
            distance = Mathf.Repeat(meters, Stride);
            SampleCrawl();
        }

        internal void Advance(float meters, float dt, bool nearPlayer)
        {
            distance = Mathf.Repeat(distance + meters, Stride);
            poseDelay -= dt;
            if (nearPlayer || poseDelay <= 0)
            {
                SampleCrawl();
                poseDelay = .12f;
            }
        }

        private void SampleCrawl()
        {
            float phase = distance / Stride;
            run.SampleAnimation(model, phase * run.length);
            SetContacts(phase);
        }
    }
}
