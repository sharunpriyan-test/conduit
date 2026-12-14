using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyPipeKit()
        {
            foreach (Transform item in world.Root.GetComponentsInChildren<Transform>(true))
            {
                Check(item.name is not ("Cable run" or "Power conduit" or "Shielded pipe" or "Insulated lead"),
                    "An original boxed wire or pipe is still present: " + item.name);
                Check(item.name != "Terminal conduit from pipe kit", "A repair terminal conduit remained in the trial network");
                if (!item.name.EndsWith("from pipe kit", System.StringComparison.Ordinal)) continue;
                var mesh = item.GetComponent<MeshFilter>().sharedMesh;
                var material = item.GetComponent<MeshRenderer>().sharedMaterial;
                Check(mesh.vertexCount > 100 && mesh.GetIndexCount(0) / 3 <= 2400 && material.mainTexture != null &&
                    material.GetTexture("_BumpMap") != null && material.GetTexture("_MetallicGlossMap") != null &&
                    item.GetComponent<Collider>() == null, "Pipe kit prop lost its fitted mesh, textures or collision settings");
            }

            int runs = 0;
            foreach (DuctEdge edge in layout.Edges)
            {
                Vector3 from = layout[edge.A].Position, to = layout[edge.B].Position;
                if (from.y != to.y || layout.Grades.ContainsKey(edge)) continue;
                Transform section = world.Root.Find(edge.A + " to " + edge.B);
                float length = Vector3.Distance(from, to) - layout.PortInset(edge.A) - layout.PortInset(edge.B);
                VerifyConduitRun(section, length);
                runs++;
            }

            Check(runs > 30,
                "One or more replaced pipes are missing from the world");
            Debug.Log($"VENT PIPES VERIFIED | {runs} continuous straight-duct runs with matched mounts and endpoints");
        }

        private static void VerifyConduitRun(Transform section, float length)
        {
            const float tolerance = .0002f;
            float inset = DuctWorld.ConduitEndInset;
            float elbow = DuctWorld.ConduitElbowReach;
            Transform run = section.Find("Wall conduit run");
            Check(run != null && (run.localPosition - DuctWorld.ConduitMount).sqrMagnitude < tolerance * tolerance,
                "Conduit is missing or mounted out of alignment at " + section.name);
            Transform entry = run.GetChild(0);
            Transform exit = run.GetChild(run.childCount - 1);
            Check(entry.name == "Conduit entry from pipe kit" && exit.name == "Conduit exit from pipe kit" &&
                Mathf.Abs(entry.localPosition.z - inset) < tolerance && Mathf.Abs(exit.localPosition.z - (length - inset)) < tolerance &&
                Quaternion.Angle(entry.localRotation, Quaternion.identity) < .01f &&
                Quaternion.Angle(exit.localRotation, Quaternion.Euler(180, 0, 0)) < .01f,
                "Conduit ends missed their matching sheet-metal mount points at " + section.name);

            float end = inset + elbow;
            float firstSpan = -1;
            for (int i = 1; i < run.childCount - 1; i++)
            {
                Transform piece = run.GetChild(i);
                Mesh mesh = piece.GetComponent<MeshFilter>().sharedMesh;
                float span = mesh.bounds.size.z * piece.localScale.z;
                if (firstSpan < 0) firstSpan = span;
                Check(piece.name == "Conduit span from pipe kit" && Mathf.Abs(piece.localPosition.z - end) < tolerance &&
                    Mathf.Abs(span - firstSpan) < tolerance && span <= 6f + tolerance &&
                    run.localPosition.x + mesh.bounds.max.x < -.57f && run.localPosition.y + mesh.bounds.min.y > 0,
                    "Conduit modules left a gap, changed spacing or entered the crawlway at " + section.name);
                end += span;
            }
            Check(Mathf.Abs(end - (length - inset - elbow)) < tolerance,
                "Conduit spans failed to meet the far elbow at " + section.name);
        }

        private void CapturePipeKit(string directory)
        {
            Begin(false, announce: false);
            player.Filter.Style = DisplayStyle.PixelArt;
            Transform entry = world.Root.Find($"{Point.Hatch} to {Point.EntryRun}");
            TestPosition(entry.TransformPoint(new Vector3(.15f, 0, 2.1f)), -entry.forward);
            player.LookAt(entry.TransformPoint(new Vector3(-.63f, .115f, .45f)));
            CaptureWorld(directory, "45-conduit-start");

            Transform junction = world.Root.Find("Split to Junction");
            float end = junction.Find("Wall conduit run/Conduit exit from pipe kit").localPosition.z;
            TestPosition(junction.TransformPoint(new Vector3(.13f, 0, end - 2.2f)), junction.forward);
            player.LookAt(junction.TransformPoint(new Vector3(-.50f, .16f, end)));
            CaptureWorld(directory, "46-conduit-junction-end");
        }
    }
}

