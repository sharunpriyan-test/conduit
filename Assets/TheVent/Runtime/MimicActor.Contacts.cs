using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed partial class MimicActor
    {
        private const float PlantBlend = .065f;
        private const float ContactMargin = .006f;

        private sealed class LimbGrip
        {
            internal readonly Transform Upper, Lower, End, Shadow, Toes;
            internal readonly Quaternion ToeRest;
            internal readonly Vector3 Pad, Normal, ToeAxis, ToeTip, Heel;
            internal readonly float ToeOut;
            internal readonly float Start, Duration, Lead;
            internal bool Planted;
            internal Vector3 Anchor, SurfaceNormal, AnchorForward;
            internal float Weight;

            internal LimbGrip(Transform upper, Transform lower, Transform end, Transform shadow, Transform toes,
                Vector3 pad, Vector3 normal, Vector3 toeAxis, float toeOut, float start, float duration, float lead)
            {
                Upper = upper;
                Lower = lower;
                End = end;
                Shadow = shadow;
                Toes = toes;
                if (toes != null)
                {
                    Pad = toes.InverseTransformPoint(end.TransformPoint(pad));
                    ToeTip = toes.InverseTransformPoint(end.TransformPoint(pad + toeAxis * .079f));
                    Heel = pad - toeAxis * .142f;
                    ToeRest = toes.localRotation;
                }
                else Pad = pad;
                Normal = normal;
                ToeAxis = toeAxis;
                ToeOut = toeOut;
                Start = start;
                Duration = duration;
                Lead = lead;
            }

            internal Vector3 Contact => (Toes != null ? Toes : End).TransformPoint(Pad);
        }

        private readonly LimbGrip[] grips;
        private readonly Transform bodyShadow;
        private readonly RaycastHit[] surfaceHits = new RaycastHit[8];

        private LimbGrip[] MakeGrips(DuctWorld world, Transform[] bones)
        {
            LimbGrip Make(string side, bool hand, Vector3 pad, Vector3 outward, float start, float duration)
            {
                Transform Find(string suffix) => System.Array.Find(bones, bone => bone.name == "mixamorig:" + side + suffix);
                Transform shadow = world.MimicShadow(Root, side + (hand ? " palm" : " foot"),
                    hand ? new Vector2(.23f, .31f) : new Vector2(.23f, .25f), .48f);
                float sign = side == "Left" ? -1 : 1;
                Vector3 toeAxis = hand ? Vector3.zero : new Vector3(-sign * .13990f, .74551f, .65165f);
                return new LimbGrip(Find(hand ? "Arm" : "UpLeg"), Find(hand ? "ForeArm" : "Leg"),
                    Find(hand ? "Hand" : "Foot"), shadow, hand ? null : Find("ToeBase"),
                    pad, outward, toeAxis, hand ? 0 : .22f * sign,
                    start, duration, hand ? .19f : sign < 0 ? .087f : .24f);
            }

            // Contact intervals follow the original clip's slow backward strokes, including ones that wrap.
            return new[]
            {
                Make("Left", true, new Vector3(.035f, .133f, .128f), Vector3.back, .67f, .557f),
                Make("Right", true, new Vector3(.019f, .14f, .123f), Vector3.back, .255f, .429f),
                // Ball-of-foot points and sole normals measured on Enemy's A-pose.
                Make("Left", false, new Vector3(-.00766f, .154f, -.01324f), new Vector3(.15648f, -.66650f, .72890f), .245f, .391f),
                Make("Right", false, new Vector3(.00766f, .154f, -.01324f), new Vector3(-.15648f, -.66650f, .72890f), .75f, .56f)
            };
        }

        private void ReleaseGrips()
        {
            foreach (var limb in grips)
            {
                limb.Planted = false;
                limb.Weight = 0;
                limb.Shadow.gameObject.SetActive(false);
            }
            bodyShadow.gameObject.SetActive(false);
        }

        private void SetContacts(float phase)
        {
            Vector3 up = Root.up;
            bool grounded = FindSurface(Root.position, up, out RaycastHit underBody);
            // The route follows the shaft axis. Move the visible rig to the side it climbs.
            float shaftPitch = Mathf.InverseLerp(.50f, .88f, Mathf.Abs(Root.forward.y));
            float surfaceOffset = grounded
                ? Mathf.Clamp(Vector3.Dot(underBody.point - Root.position, up), -.56f, 0) * shaftPitch : 0;
            // The authored run carries its shoulders too high to support a fixed palm through a full stride.
            model.transform.localPosition = new Vector3(.062f, .026f + surfaceOffset / Root.localScale.y, 0);
            SetShadow(bodyShadow, grounded, underBody.point, underBody.normal);
            foreach (var limb in grips)
                PlantLimb(limb, phase, up);
        }

        private void PlantLimb(LimbGrip limb, float phase, Vector3 up)
        {
            float stance = Mathf.Repeat(phase - limb.Start, 1);
            Vector3 contact = limb.Contact;
            limb.Weight = 0;

            if (stance < limb.Duration)
            {
                if (limb.Planted && (Vector3.Dot(limb.SurfaceNormal, up) < .45f ||
                    Vector3.Dot(limb.AnchorForward, Root.forward) < .5f ||
                    (limb.Anchor - contact).sqrMagnitude > .50f * .50f))
                    limb.Planted = false;

                float lead = Mathf.Lerp(limb.Lead, -.036f, stance / limb.Duration);
                if (!limb.Planted && FindSurface(contact + Root.forward * lead, up, out RaycastHit hit))
                {
                    limb.Planted = true;
                    limb.Anchor = hit.point + hit.normal * ContactMargin;
                    limb.SurfaceNormal = hit.normal;
                    limb.AnchorForward = Root.forward;
                }

                if (limb.Planted)
                {
                    limb.Weight = Ease(stance / PlantBlend) * Ease((limb.Duration - stance) / PlantBlend);
                    MovePad(limb, limb.Anchor, limb.SurfaceNormal, limb.Weight);
                }
            }
            else limb.Planted = false;

            if (limb.Weight < .99f) KeepSwingClear(limb, up);

            SetShadow(limb.Shadow, limb.Planted && limb.Weight > .3f, limb.Anchor, limb.SurfaceNormal);
        }

        private void KeepSwingClear(LimbGrip limb, Vector3 up)
        {
            Vector3 contact = limb.Contact;
            if (!FindSurface(contact, up, out RaycastHit surface)) return;
            Vector3 normal = surface.normal;
            float height = Vector3.Dot(contact - surface.point, normal);
            float clearance = height;
            if (limb.Toes != null)
            {
                float toe = Vector3.Dot(limb.Toes.TransformPoint(limb.ToeTip) - surface.point, normal);
                float heel = Vector3.Dot(limb.End.TransformPoint(limb.Heel) - surface.point, normal);
                clearance = Mathf.Min(height, Mathf.Min(toe, heel));
            }
            float lift = Mathf.Max(0, ContactMargin - clearance);
            // Keep the recovering foot close to the metal instead of kicking up behind the body.
            if (limb.Toes != null && lift == 0)
                lift = Mathf.Min(0, .086f * Root.localScale.y - clearance);
            if (Mathf.Abs(lift) > .001f)
                MovePad(limb, contact + normal * lift, normal, 1, align: false);
        }

        private bool FindSurface(Vector3 around, Vector3 up, out RaycastHit surface)
        {
            int count = Physics.RaycastNonAlloc(around + up * .19f, -up, surfaceHits, .91f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            surface = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = surfaceHits[i];
                if (hit.distance >= nearest || Vector3.Dot(hit.normal, up) < .52f) continue;
                nearest = hit.distance;
                surface = hit;
            }
            return nearest < float.PositiveInfinity;
        }

        private static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3 - 2 * t);
        }

        private void SetShadow(Transform shadow, bool visible, Vector3 point, Vector3 normal)
        {
            if (shadow.gameObject.activeSelf != visible) shadow.gameObject.SetActive(visible);
            if (visible)
                shadow.SetPositionAndRotation(point + normal * .003f, Quaternion.LookRotation(normal, Root.forward));
        }

        private void MovePad(LimbGrip limb, Vector3 point, Vector3 normal, float weight, bool align = true)
        {
            // Solve in actor space so the low duct's height scaling doesn't change bone lengths.
            Vector3 blended = Vector3.Lerp(limb.Contact, point, weight);
            Quaternion flat = limb.End.rotation;
            if (align)
                flat = Quaternion.FromToRotation(limb.End.TransformDirection(limb.Normal), normal) * flat;
            if (align && limb.ToeOut != 0)
            {
                Vector3 facing = limb.Planted ? limb.AnchorForward : Root.forward;
                Vector3 outside = Vector3.Cross(normal, facing).normalized * limb.ToeOut;
                Vector3 tread = Vector3.ProjectOnPlane(facing + outside, normal).normalized;
                flat = Quaternion.LookRotation(tread, normal) * Quaternion.Inverse(Quaternion.LookRotation(limb.ToeAxis, limb.Normal));
                flat = Quaternion.AngleAxis(7f, Vector3.Cross(normal, tread)) * flat;
                limb.Toes.localRotation = Quaternion.Slerp(limb.Toes.localRotation, limb.ToeRest, weight);
            }
            Quaternion endRotation = Quaternion.Slerp(limb.End.rotation, flat, weight);
            limb.End.rotation = endRotation;
            Vector3 goal = Root.InverseTransformPoint(blended) - Root.InverseTransformVector(limb.Contact - limb.End.position);

            Vector3 shoulder = Root.InverseTransformPoint(limb.Upper.position);
            Vector3 hinge = Root.InverseTransformPoint(limb.Lower.position);
            Vector3 end = Root.InverseTransformPoint(limb.End.position);
            float proximal = Vector3.Distance(shoulder, hinge);
            float distal = Vector3.Distance(hinge, end);
            float maxReach = proximal + distal - .002f;
            Vector3 segment = goal - shoulder;
            Vector3 planeGradient = Root.localToWorldMatrix.transpose.MultiplyVector(normal);
            if (!align && limb.Toes != null)
            {
                // Sweep the recovering foot toward its hip if a long reach would lift it off the floor.
                Vector3 planeUp = planeGradient.normalized;
                float vertical = Mathf.Clamp(Vector3.Dot(segment, planeUp), -maxReach, maxReach);
                float horizontalReach = Mathf.Sqrt(Mathf.Max(0, maxReach * maxReach - vertical * vertical));
                Vector3 horizontal = Vector3.ProjectOnPlane(segment, planeUp);
                segment = planeUp * vertical + Vector3.ClampMagnitude(horizontal, horizontalReach);
            }
            if (segment.sqrMagnitude < .000001f) return;

            Vector3 axis = segment.normalized;
            float reach = Mathf.Clamp(segment.magnitude, Mathf.Abs(proximal - distal) + .001f, maxReach);
            float along = (proximal * proximal + reach * reach - distal * distal) / (2 * reach);
            float rise = Mathf.Sqrt(Mathf.Max(0, proximal * proximal - along * along));
            Vector3 pole = Vector3.ProjectOnPlane(hinge - shoulder, axis).normalized;
            Vector3 jointCenter = shoulder + axis * along;
            Vector3 raisedPole = Vector3.ProjectOnPlane(planeGradient, axis);
            if (rise > .001f && raisedPole.sqrMagnitude > .0001f)
            {
                Vector3 swingUp = raisedPole.normalized;
                float gap = Vector3.Dot(jointCenter - Root.InverseTransformPoint(point), planeGradient);
                float clearance = (limb.ToeOut == 0 ? .064f : .079f) * Root.localScale.y;
                float required = Mathf.Clamp((clearance - gap) / (rise * raisedPole.magnitude), -1, 1);
                if (Vector3.Dot(pole, swingUp) < required)
                {
                    Vector3 lateral = Vector3.ProjectOnPlane(pole, swingUp).normalized;
                    if (lateral.sqrMagnitude < .01f) lateral = Vector3.Cross(swingUp, axis);
                    pole = swingUp * required + lateral * Mathf.Sqrt(1 - required * required);
                }
            }
            Vector3 elbow = jointCenter + pole * rise;
            Aim(limb.Upper, hinge - shoulder, elbow - shoulder);

            hinge = Root.InverseTransformPoint(limb.Lower.position);
            end = Root.InverseTransformPoint(limb.End.position);
            Aim(limb.Lower, end - hinge, shoulder + axis * reach - hinge);
            limb.End.rotation = endRotation;
        }

        private void Aim(Transform bone, Vector3 from, Vector3 to)
        {
            Quaternion turn = Quaternion.FromToRotation(from, to);
            bone.rotation = Root.rotation * turn * Quaternion.Inverse(Root.rotation) * bone.rotation;
        }

        internal bool TryGetGrip(int limb, out Vector3 anchor, out Vector3 contact)
        {
            var grip = grips[limb];
            anchor = grip.Anchor;
            contact = grip.Contact;
            return grip.Planted && grip.Weight >= .99f;
        }
    }
}
