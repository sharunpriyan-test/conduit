using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyDetailedModels()
        {
            foreach (Crawler actor in new[] { ghost, fx.Actor })
            {
                Transform skull = actor.Root.Find("Skull");
                Mesh sculpt = skull.GetComponent<MeshFilter>().sharedMesh;
                var skin = skull.GetComponent<MeshRenderer>().sharedMaterial;
                Check(sculpt.GetIndexCount(0) is > 900 and <= 1950 && sculpt.colors.Length == sculpt.vertexCount &&
                    sculpt.uv.Length == sculpt.vertexCount && skin.mainTexture != null && skin.shader.isSupported &&
                    skull.Find("Inset uneven teeth") != null && skull.Find("Tracking eye") != null &&
                    actor.Root.Find("Articulated hand silhouette") != null && actor.Root.Find("Long tapered neck") != null,
                    "A custom character lost its low-poly sculpt, recessed features or rig");
                Check(actor.Root.GetComponentsInChildren<Collider>(true).Length == 0,
                    "Decorative character details added gameplay collision");
                foreach (MeshFilter part in actor.Root.GetComponentsInChildren<MeshFilter>(true))
                {
                    Vector3 extent = part.sharedMesh.bounds.size;
                    Check(float.IsFinite(extent.x) && float.IsFinite(extent.y) && float.IsFinite(extent.z),
                        "Invalid geometry bounds for " + part.name);
                }
            }
            int cases = 0, stainBatches = 0;
            foreach (MeshFilter detail in world.Root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (detail.name == "Formed enamel front cover") cases++;
                if (detail.name == "Dried floor and wall stains" || detail.name == "Wet floor and wall stains") stainBatches++;
            }
            Check(cases >= Stations.All.Length && stainBatches == 10, "Missing service enclosures or batched stains");
            Debug.Log("VENT CUSTOM DETAILS VERIFIED | faceted heads under 650 triangles, recessed faces, slender rigs, " + cases + " service enclosures");
        }

        private void VerifyImportedMimic()
        {
            var root = creature.Root;
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Check(skin != null && skin.sharedMesh.vertexCount == 6704 && skin.bones.Length > 60 &&
                skin.sharedMaterials.Length == 2 && skin.sharedMaterials[0].mainTexture != null &&
                skin.sharedMaterials[1].mainTexture != null && root.GetComponentsInChildren<Collider>(true).Length == 0,
                "The Mimic is missing its imported mesh, rig or textures");
            Vector3 floor = layout[Point.Junction].Position - Vector3.forward * 4;
            Physics.SyncTransforms();
            root.SetPositionAndRotation(floor, Quaternion.identity);
            root.gameObject.SetActive(true);
            creature.Restart();
            Vector3 head = creature.FacePosition;
            var hip = System.Array.Find(skin.bones, bone => bone.name == "mixamorig:Hips");
            float initialDepth = hip.localPosition.z;
            var baked = new Mesh();
            Bounds fullCrawl = default;
            for (int frame = 0; frame < 40; frame++)
            {
                creature.PoseAtDistance(MimicActor.Stride * frame / 40);
                skin.BakeMesh(baked);
                Bounds bounds = baked.bounds;
                Vector3 min = root.InverseTransformPoint(skin.transform.TransformPoint(bounds.min));
                Vector3 max = root.InverseTransformPoint(skin.transform.TransformPoint(bounds.max));
                if (frame == 0) fullCrawl = new Bounds(min, Vector3.zero);
                fullCrawl.Encapsulate(min);
                fullCrawl.Encapsulate(max);
                Check(Mathf.Abs(hip.localPosition.z - initialDepth) < .25f &&
                    max.y < DuctWorld.Height && max.y * MimicActor.LowClearanceScale < .51f,
                    "The imported crawl drifts or does not fit the vent");
            }
            Debug.Log($"VENT MIMIC ENVELOPE min {fullCrawl.min:F3} max {fullCrawl.max:F3}");
            Destroy(baked);
            creature.PoseAtDistance(MimicActor.Stride * .6f);
            Check(Vector3.Distance(head, creature.FacePosition) > .07f, "Enemy Run did not animate the A-pose rig");
            creature.Restart();
            root.gameObject.SetActive(false);
            Debug.Log("VENT IMPORTED MIMIC VERIFIED | textured FBX rig, in-place crawl, standard and low duct fit");
        }

        private void VerifyMimicGrip()
        {
            Physics.SyncTransforms();
            VerifyMimicGripAt("straight", layout[Point.Junction].Position - Vector3.forward * 5.3f, Vector3.forward, 1, 120);

            var (underLiner, direction) = world.TightSection(0);
            VerifyMimicGripAt("low clearance", underLiner - direction * .72f, direction, MimicActor.LowClearanceScale, 44);

            DuctGrade grade = layout.Grades[new DuctEdge(Point.ReturnSplit, Point.West)];
            VerifyMimicGripAt("slope", grade.FloorAt(grade.FloorRampStart + .18f),
                (grade.Heading + Vector3.up).normalized, 1, 42);
        }

        private void VerifyMimicGripAt(string location, Vector3 start, Vector3 direction, float scale, int steps)
        {
            Transform root = creature.Root;
            root.SetPositionAndRotation(start, Quaternion.LookRotation(direction));
            creature.Restart(scale);
            root.gameObject.SetActive(true);
            var holdFrames = new int[4];
            var previousAnchor = new Vector3[4];
            var previousContact = new Vector3[4];
            var held = new bool[4];
            float worstGap = 0, worstSlip = 0;
            float strideStep = MimicActor.Stride / 40;
            for (int frame = 0; frame < steps; frame++)
            {
                root.position += direction * strideStep;
                creature.Advance(strideStep, 1f / 60, true);
                for (int limb = 0; limb < held.Length; limb++)
                {
                    bool holding = creature.TryGetGrip(limb, out Vector3 anchor, out Vector3 pad);
                    if (holding)
                    {
                        holdFrames[limb]++;
                        Check(Physics.Raycast(anchor + root.up * .065f, -root.up, out var floor, .10f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) &&
                            Vector3.Distance(anchor, floor.point) < .02f, "The " + location + " grip did not find the duct surface");
                        float gap = Vector3.Distance(anchor, pad);
                        if (gap > worstGap) worstGap = gap;
                        if (held[limb] && (anchor - previousAnchor[limb]).sqrMagnitude < .000001f)
                            worstSlip = Mathf.Max(worstSlip, Vector3.Distance(pad, previousContact[limb]));
                    }
                    previousAnchor[limb] = anchor;
                    previousContact[limb] = pad;
                    held[limb] = holding;
                }
            }

            root.gameObject.SetActive(false);
            Debug.Log($"VENT MIMIC CONTACTS | {location} | locked frames {string.Join(", ",holdFrames)} | maximum grip gap {worstGap:F3} m | slip per frame {worstSlip:F3} m");
            foreach (int frames in holdFrames) Check(frames >= 6, "A hand or foot failed to plant in " + location);
            Check(worstGap < .04f && worstSlip < .025f, "A planted hand or foot slipped or lifted in " + location);
        }

        private void CaptureMimic(string directory)
        {
            Begin(true, announce: false);
            hideTestUi = true;
            TestPosition(new Vector3(0, 0, 2.3f), Vector3.forward);
            Vector3 from = player.Transform.position;
            creature.Root.SetPositionAndRotation(from + Vector3.forward * 1.65f, Quaternion.Euler(0, 180, 0));
            creature.Root.gameObject.SetActive(true);
            creature.PoseAtDistance(MimicActor.Stride * .39f);

            var glint = fx.Glint;
            glint.color = new Color(.70f, .82f, .92f);
            glint.intensity = 1.15f;
            glint.range = 2.3f;
            LightFace(creature.FacePosition);
            player.LookAt(creature.FacePosition - Vector3.up * .05f);
            player.Filter.Style = DisplayStyle.PixelArt;
            CaptureWorld(directory, "60-mimic-pixel");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureWorld(directory, "61-mimic-ascii");

            player.Filter.Style = DisplayStyle.PixelArt;
            creature.Root.position = from + new Vector3(.14f, 0, 1.23f);
            creature.PoseAtDistance(MimicActor.Stride * .47f);
            LightFace(creature.FacePosition);
            player.LookAt(creature.FacePosition - Vector3.right * .28f);
            CaptureWorld(directory, "caught-portrait", 1920, 1080);

            glint.enabled = false;
            creature.Root.gameObject.SetActive(false);
        }

        private void CaptureMimicGripCycle(string directory)
        {
            hideTestUi = true;
            Vector3 origin = DuctWorld.TestRoomOrigin;
            TestPosition(origin + new Vector3(2.25f, 0, 1.10f), Vector3.left);
            player.LookAt(origin + new Vector3(0, .36f, -.21f));
            player.Filter.Style = DisplayStyle.PixelArt;
            creature.Root.SetPositionAndRotation(origin - Vector3.forward * 1.02f, Quaternion.identity);
            creature.Root.gameObject.SetActive(true);
            creature.Restart();
            Physics.SyncTransforms();
            Color tint = fx.Glint.color;
            float intensity = fx.Glint.intensity, range = fx.Glint.range;
            fx.Glint.color = new Color(.79f, .84f, .93f);
            fx.Glint.intensity = 1.3f;
            fx.Glint.range = 3.45f;
            const int frames = 32;
            float step = MimicActor.Stride / 24;
            for (int frame = 0; frame < frames; frame++)
            {
                creature.Root.position += Vector3.forward * step;
                creature.Advance(step, 1f / 30, true);
                LightFace(creature.FacePosition);
                CaptureWorld(directory, "grip-cycle-" + frame.ToString("00"), 800, 450);
            }
            fx.Glint.enabled = false;
            fx.Glint.color = tint;
            fx.Glint.intensity = intensity;
            fx.Glint.range = range;
            creature.Root.gameObject.SetActive(false);
        }
    }
}
