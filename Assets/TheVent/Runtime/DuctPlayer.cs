using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class DuctPlayer
    {
        internal const float DefaultFieldOfView = 53;
        private readonly CharacterController body;
        private readonly Transform head;
        private readonly DuctLayout layout;
        private float yaw, pitch, shoulder, gait, stride, breath;
        private float eyeHeight;
        private DuctRiser riser;
        private float rungDistance, climbPitch;
        private bool upperEntry, onRungs;
        private bool toggleLookBack, lookBackLatched;
        internal bool Low { get; private set; }
        private int stepIndex;
        internal readonly Camera Camera;
        internal readonly GameplayDisplay Filter;
        internal readonly PlayerAvatar Avatar;
        internal Transform Transform => body.transform;
        internal Vector3 EyePosition => Transform.InverseTransformPoint(head.position);
        internal bool InvertY;
        internal float HeadMotion = 1;
        internal bool ToggleLookBack
        {
            get => toggleLookBack;
            set
            {
                if (toggleLookBack != value) lookBackLatched = false;
                toggleLookBack = value;
            }
        }
        internal bool Fast { get; private set; }
        internal bool Moving { get; private set; }
        internal bool Climbing => riser != null;
        internal DuctRiser ClimbShaft => riser;
        internal float ClimbPosition => rungDistance;
        internal bool EnteredClimbFromAbove => upperEntry;
        internal float Stamina { get; private set; } = 1;

        internal DuctPlayer(Transform parent, DuctLayout layout, DuctWorld world)
        {
            this.layout = layout;
            Transform root = new GameObject("Rowan / crawl controller").transform;
            root.SetParent(parent, false);
            root.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
            body = root.gameObject.AddComponent<CharacterController>();
            body.height = .74f;
            body.radius = .205f;
            body.center = new Vector3(0, .37f, 0);
            body.skinWidth = .028f;
            body.stepOffset = .035f;
            body.slopeLimit = 54;
            body.minMoveDistance = 0;
            Avatar = world.BuildPlayerAvatar(root, firstPerson: true);
            head = new GameObject("First-person camera at eye midpoint").transform;
            head.SetParent(Avatar.ViewHead, false);
            head.localPosition = Avatar.EyeCenter;
            Camera = head.gameObject.AddComponent<Camera>();
            Camera.nearClipPlane = .031f;
            Camera.farClipPlane = 32;
            Camera.fieldOfView = DefaultFieldOfView;
            Camera.backgroundColor = new Color(.009f, .012f, .014f);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.allowHDR = false;
            Camera.tag = "MainCamera";
            head.gameObject.AddComponent<AudioListener>();
            Filter = head.gameObject.AddComponent<GameplayDisplay>();
            Warp(Vector3.zero, 0);
        }

        internal void Warp(Vector3 position, float angle)
        {
            body.enabled = false;
            body.transform.position = position + Vector3.up * .023f;
            SetPosture(false);
            body.enabled = true;
            riser = null;
            climbPitch = 0;
            yaw = angle;
            pitch = shoulder = gait = stride = 0;
            lookBackLatched = false;
            eyeHeight = .56f;
            body.transform.rotation = Quaternion.Euler(0, yaw, 0);
            SetEyePose(Vector3.up * .56f, Quaternion.identity);
            Avatar.SetRungPose(null, 0);
            Avatar.ResetCrawl();
            Avatar.Pose(.56f, 0, false, false);
            Physics.SyncTransforms();
        }

        internal void Reset(Vector3 position, float angle)
        {
            Avatar.CinematicShift = Vector3.zero;
            Avatar.Fear = Avatar.Turn = Avatar.Compression = 0;
            Warp(position, angle);
            Stamina = 1;
            breath = .5f;
            Fast = Moving = false;
            Filter.ResetPacing();
            Filter.Damage = Filter.Cold = Filter.Stress = 0;
        }

        internal void Update(float dt, float sensitivity, bool hidden, VentAudio sound, bool reducedMotion,
            bool inspectingSurvey = false, bool dragEncounter = false)
        {
            float previousYaw = yaw;
            if (!inspectingSurvey)
            {
                yaw += Input.GetAxisRaw("Mouse X") * sensitivity * 1.85f;
                float vertical = Input.GetAxisRaw("Mouse Y") * sensitivity * 1.85f;
                pitch = Mathf.Clamp(pitch + (InvertY ? vertical : -vertical), -57, 78);
                if (toggleLookBack && (Input.GetKeyDown(KeyCode.C) || Input.GetMouseButtonDown(1)))
                    lookBackLatched = !lookBackLatched;
            }
            bool lookingBack = !inspectingSurvey &&
                (toggleLookBack ? lookBackLatched : Input.GetKey(KeyCode.C) || Input.GetMouseButton(1));
            shoulder = Mathf.MoveTowards(shoulder, lookingBack ? 170 : 0, dt * (reducedMotion ? 540 : 440));
            float forward = inspectingSurvey ? 0 : Key(KeyCode.W, KeyCode.UpArrow) - Key(KeyCode.S, KeyCode.DownArrow);
            float sideways = inspectingSurvey ? 0 : Key(KeyCode.D, KeyCode.RightArrow) - Key(KeyCode.A, KeyCode.LeftArrow);
            bool straining = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            if (!inspectingSurvey && !Climbing) TryPosture(Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl));
            var (nearby, upper) = NearbyRiser();
            if (!inspectingSurvey && !hidden && !Climbing && nearby != null && Input.GetKeyDown(KeyCode.E)) Grip(nearby, upper);
            bool climbing = Climbing;
            Vector3 before = body.transform.position;
            if (climbing)
            {
                Fast = false;
                AdvanceClimb(forward, dt);
            }
            else
            {
                Fast = straining && forward > 0 && Stamina > .09f && !hidden && !Low;
                Vector3 direction = Vector3.ClampMagnitude(new Vector3(sideways * .70f, 0, forward < 0 ? forward * .73f : forward), 1);
                if (hidden) direction = Vector3.zero;
                float speed = Low ? .66f : Fast ? RunStory.FastSpeed : RunStory.CrawlSpeed;
                Vector3 crawl = Quaternion.Euler(0, yaw, 0) * direction * (speed * dt);
                Crawl(crawl, dt);
            }
            body.transform.rotation = Quaternion.Euler(0, yaw, 0);
            Vector3 displacement = body.transform.position - before;
            if (!climbing) displacement.y = 0;
            float distance = displacement.magnitude;
            Moving = distance > dt * .052f;
            Stamina = Mathf.Clamp01(Stamina + dt * (Fast && Moving ? -.132f : .083f));
            gait += distance * (Fast ? 10.8f : 8.2f);
            stride += distance;
            if (stride >= (climbing ? .29f : Fast ? .47f : .59f))
            {
                stride = 0;
                sound.Step(stepIndex++, Fast);
            }
            breath -= dt;
            if (breath <= 0 && Stamina < .4f && !hidden)
            {
                sound.Breath();
                breath = 2.5f;
            }
            float bob = HeadMotion * (reducedMotion ? .003f : Fast ? .026f : .017f);
            eyeHeight = Mathf.MoveTowards(eyeHeight, Low ? .30f : .56f, dt * 2.2f);
            float shoulderYaw = Mathf.SmoothStep(0, 170, shoulder / 170);
            float turnLean = reducedMotion ? 0 : Mathf.Sin(shoulderYaw * Mathf.Deg2Rad) * HeadMotion;
            float shoulderOffset = .086f * Mathf.SmoothStep(0, 1, shoulderYaw / 170);
            float rungBlend = 0;
            if (Climbing && onRungs)
            {
                float shaftDepth = rungDistance - DuctRiser.LandingReach - DuctRiser.ArcLength;
                rungBlend = Mathf.SmoothStep(0, 1, Mathf.Min(shaftDepth, riser.ShaftLength - shaftDepth) / .44f);
            }
            Avatar.SetRungPose(riser, rungBlend);
            Vector3 eye = new Vector3(Mathf.Sin(gait * .5f) * bob * .7f + .039f * turnLean + shoulderOffset,
                eyeHeight + Mathf.Sin(gait) * bob - .026f * turnLean, -.031f * turnLean + .082f * rungBlend);
            float tilt = Climbing ? (upperEntry ? 34 : -27) *
                Mathf.SmoothStep(0, 1, Mathf.Min(rungDistance, riser.Length - rungDistance) / 1.25f) : 0;
            climbPitch = Mathf.MoveTowards(climbPitch, tilt, dt * (reducedMotion ? 85 : 135));
            Quaternion look = Quaternion.Euler(Mathf.Clamp(pitch + climbPitch, -86, 86), shoulderYaw,
                reducedMotion ? 0 : HeadMotion * Mathf.Sin(gait * .5f) * (climbing ? 1.8f : 1.15f) + 5.6f * turnLean);
            bool reversing = forward < -.1f && Vector3.Dot(displacement, Transform.forward) < -.0001f;
            Avatar.AdvanceCrawl(ChooseCrawl(Moving, climbing, Low, reversing, dragEncounter), distance, reversing, dt);
            if (!climbing)
                eye = Avatar.CrawlEye(eye, look, reducedMotion ? 0 : HeadMotion) + Vector3.right * shoulderOffset * .4f;
            SetEyePose(eye, look);
            float turnRate = Mathf.Clamp((yaw - previousYaw) / Mathf.Max(.001f, dt * 130), -1, 1);
            Avatar.Turn = Mathf.Lerp(Avatar.Turn, turnRate, dt * 9);
            Avatar.Compression = Mathf.MoveTowards(Avatar.Compression, Low ? 1 : 0, dt * 4);
            Avatar.Pose(eyeHeight, gait, Moving, Climbing, crawl: true);
        }

        internal static PlayerCrawl ChooseCrawl(bool moving, bool climbing, bool low, bool reversing, bool dragEncounter)
        {
            if (!moving || climbing) return PlayerCrawl.None;
            if (low) return PlayerCrawl.LowCrawl;
            return reversing && dragEncounter ? PlayerCrawl.Backwards : PlayerCrawl.Crawling;
        }

        internal void FaceForward()
        {
            yaw = pitch = shoulder = 0;
            lookBackLatched = false;
            body.transform.rotation = Quaternion.identity;
            SetEyePose(Vector3.up * eyeHeight, Quaternion.identity);
            Avatar.Pose(eyeHeight, 0, false, false);
        }

        private void SetPosture(bool low)
        {
            Low = low;
            float height = low ? .425f : .74f;
            body.radius = low ? .163f : .205f;
            body.height = height;
            body.center = Vector3.up * (height * .5f);
        }

        internal bool TryPosture(bool low)
        {
            if (Low == low) return true;
            if (!low)
            {
                Vector3 at = Transform.position;
                if (Physics.CheckCapsule(at + Vector3.up * .24f, at + Vector3.up * .532f,
                        .194f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) return false;
            }
            SetPosture(low);
            return true;
        }

        internal (DuctRiser riser, bool upper) NearbyRiser()
        {
            foreach (DuctRiser candidate in layout.Risers)
            {
                if (candidate.NearLanding(body.transform.position, false)) return (candidate, false);
                if (candidate.NearLanding(body.transform.position, true)) return (candidate, true);
            }
            return (null, false);
        }

        internal void Crawl(Vector3 movement, float dt)
        {
            Vector3 at = body.transform.position;
            var (shaft, upper) = NearbyRiser();
            if (shaft != null) movement = StopAtRiserLip(shaft, upper, at, movement);
            foreach (DuctGrade grade in layout.Grades.Values)
            {
                if (!grade.TryFloorDelta(at, movement, out float rise)) continue;
                movement.y = rise;
                body.Move(movement);
                return;
            }
            body.Move(movement + Vector3.down * (1.1f * dt));
        }

        internal void Shift(Vector3 offset)
        {
            body.enabled = false;
            body.transform.position += offset;
            body.enabled = true;
        }

        internal void Grip(DuctRiser shaft, bool upper)
        {
            SetPosture(false);
            riser = shaft;
            upperEntry = upper;
            rungDistance = upper ? shaft.Length : 0;
            onRungs = false;
            stride = 0;
        }

        internal void AdvanceClimb(float forward, float dt)
        {
            if (!onRungs)
            {
                float facing = riser.GuideYaw(rungDistance, upperEntry);
                yaw = Mathf.MoveTowardsAngle(yaw, facing, dt * 300);
                Vector3 grip = riser.At(rungDistance) - body.transform.position;
                body.Move(Vector3.ClampMagnitude(grip, dt * RunStory.CrawlSpeed));
                onRungs = (riser.At(rungDistance) - body.transform.position).sqrMagnitude < .0036f &&
                    Mathf.Abs(Mathf.DeltaAngle(yaw, facing)) < 8;
                return;
            }

            float movement = forward * (upperEntry ? -.82f : .72f) * dt;
            if (movement == 0) return;
            float next = Mathf.Clamp(rungDistance + movement, 0, riser.Length);
            Vector3 target = riser.At(next);
            body.Move(target - body.transform.position);
            if ((target - body.transform.position).sqrMagnitude > .0049f) return;
            yaw += Mathf.DeltaAngle(riser.GuideYaw(rungDistance, upperEntry), riser.GuideYaw(next, upperEntry));
            rungDistance = next;
            if (next == 0 || next == riser.Length) riser = null;
        }

        internal static Vector3 StopAtRiserLip(DuctRiser shaft, bool upper, Vector3 position, Vector3 crawl)
        {
            Vector3 toward = upper ? -shaft.Heading : shaft.Heading;
            float requested = Vector3.Dot(crawl, toward);
            float remaining = Mathf.Max(0, Vector3.Dot(shaft.Landing(upper) - position, toward));
            return crawl - toward * Mathf.Max(0, requested - remaining);
        }

        internal void PullIntoFan(float dt, float speed)
        {
            yaw = Mathf.LerpAngle(yaw, 0, dt * 5);
            pitch = Mathf.Lerp(pitch, 0, dt * 5);
            shoulder = Mathf.MoveTowards(shoulder, 0, dt * 480);
            body.transform.rotation = Quaternion.Euler(0, yaw, 0);
            SetEyePose(EyePosition, Quaternion.Euler(pitch, shoulder, Mathf.Sin(Time.time * 41) * 1.8f));
            body.Move(new Vector3(0, -.5f, speed) * dt);
            Avatar.Pose(eyeHeight, Time.time * speed * 3, true, false);
        }

        internal void LookAt(Vector3 target)
        {
            Vector3 direction = (target - head.position).normalized;
            if (direction.sqrMagnitude > .001f) AimEyes(Quaternion.LookRotation(direction));
        }

        internal void SetEyePose(Vector3 eyes, Quaternion look)
        {
            Avatar.ViewHead.SetLocalPositionAndRotation(eyes - look * Avatar.EyeCenter, look);
        }

        internal void AimEyes(Quaternion worldLook) =>
            SetEyePose(EyePosition, Quaternion.Inverse(Transform.rotation) * worldLook);

        private static float Key(KeyCode a, KeyCode b) => Input.GetKey(a) || Input.GetKey(b) ? 1 : 0;
    }
}
