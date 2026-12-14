using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private static readonly Point[] GhostCrossings = { Point.Split, Point.Junction, Point.ReturnSplit };
        private static readonly string[] CrossingMotion = { "Crawl_Forward", "Crawl_Forward_45Up", "Crawl_Back" };
        private Crawler ghost;
        private AdaMotionLibrary adaMotion;
        private AdaMotionLibrary.Clip apparitionMotion;
        private readonly Vector3[] ghostJoints = new Vector3[AdaMotionLibrary.JointCount];
        private int apparitionsSeen;
        private float apparitionTime, apparitionDuration, apparitionCooldown, apparitionCeiling;
        private float motionStart, motionSpan;
        private Vector3 apparitionStart, apparitionEnd;
        private bool apparitionHit, apparitionSilent;

        private void CreateGhost()
        {
            ghost = new Crawler(world);
            ghost.Root.SetParent(transform, false);
            adaMotion = AdaMotionLibrary.Load();
        }

        private void ResetApparitions()
        {
            apparitionsSeen = 0;
            apparitionCooldown = 0;
            ghost.Root.gameObject.SetActive(false);
        }

        private void TickApparitions(float dt)
        {
            if (ghost.Root.gameObject.activeSelf)
            {
                MoveApparition(dt);
                return;
            }
            apparitionCooldown -= dt;
            if (apparitionCooldown > 0 || hiding || activePursuit || radioMap) return;

            Vector3 feet = player.Transform.position;
            Transform eye = player.Camera.transform;
            for (int i = 0; i < GhostCrossings.Length; i++)
            {
                if ((apparitionsSeen & (1 << i)) != 0) continue;
                Vector3 center = layout[GhostCrossings[i]].Position;
                Vector3 offset = feet - center;
                bool northSouth = Mathf.Abs(offset.z) >= Mathf.Abs(offset.x);
                float reach = Mathf.Abs(northSouth ? offset.z : offset.x);
                float lateral = Mathf.Abs(northSouth ? offset.x : offset.z);
                if (reach < 1.19f || reach > 3.35f || lateral > .60f || Mathf.Abs(offset.y) > .24f ||
                    Vector3.Dot(eye.forward, (center + Vector3.up * .44f - eye.position).normalized) < .74f) continue;
                if (DeferJunctionScare(i)) return;
                Vector3 forward = northSouth ? -Vector3.forward * Mathf.Sign(offset.z) : -Vector3.right * Mathf.Sign(offset.x);
                Vector3 cross = Vector3.Cross(Vector3.up, forward) * (i % 2 == 0 ? 1 : -1);
                int variant = crossingOverride >= 0 ? crossingOverride : (junctionRunOffset + i) % 3;
                if (variant != 2)
                {
                    int take = crossingOverride < 0 ? (replayRun + i) % CrossingMotion.Length : 0;
                    StartApparition(i, center - cross * 2.05f, center + cross * 2.05f,
                        take == 2 ? -cross : cross, duration: .60f,
                        silent: (junctionRunOffset + i) % 2 == 0 || crossingOverride == 0, motion: CrossingMotion[take]);
                }
                else
                {
                    RecordPlaytestScare("crawl behind junction");
                    apparitionsSeen |= 1 << i;
                    apparitionCooldown = 4.5f;
                    audioBed.At("approach", feet - forward * 2.65f + Vector3.up * .35f, .68f);
                }
                return;
            }
        }

        private void StartApparition(int id, Vector3 start, Vector3 end, Vector3 facing, float duration, bool silent = false,
            string motion = "Crawl_Forward", float clearance = .96f, string eventName = null)
        {
            apparitionsSeen |= 1 << id;
            RecordPlaytestScare(eventName ?? "ghost crossing");
            apparitionTime = 0;
            apparitionDuration = duration;
            apparitionMotion = adaMotion.Find(motion);
            apparitionCeiling = clearance;
            float clipLength = apparitionMotion.Duration;
            motionSpan = Mathf.Min(1, duration * 1.65f / clipLength);
            motionStart = clipLength > 3.25f ? Mathf.Min(.20f, 1 - motionSpan) : 0;
            apparitionStart = start;
            apparitionEnd = end;
            apparitionHit = false;
            apparitionSilent = silent;
            ghost.Root.SetPositionAndRotation(start, Quaternion.LookRotation(facing));
            SampleAda(apparitionMotion, motionStart, apparitionCeiling, .66f);
            ghost.Root.gameObject.SetActive(true);
            if (!silent) audioBed.At("metal2", start, .43f);
        }

        private void MoveApparition(float dt)
        {
            apparitionTime += dt;
            float progress = apparitionTime / apparitionDuration;
            ghost.Root.position = Vector3.Lerp(apparitionStart, apparitionEnd, progress);
            SampleAda(apparitionMotion, motionStart + Mathf.Clamp01(progress) * motionSpan, apparitionCeiling, .66f);
            if (!apparitionHit && progress >= .43f)
            {
                apparitionHit = true;
                if (!apparitionSilent)
                {
                    audioBed.Sting();
                    scare = Mathf.Max(scare, reducedMotion ? .21f : .72f);
                }
            }
            if (progress < 1) return;
            ghost.Root.gameObject.SetActive(false);
            apparitionCooldown = 4.5f;
        }

        private void SampleAda(AdaMotionLibrary.Clip clip, float progress, float ceiling, float halfWidth)
        {
            adaMotion.Sample(clip, progress, ghostJoints);
            ghost.PoseAda(ghostJoints, ceiling, halfWidth);
        }
    }
}
