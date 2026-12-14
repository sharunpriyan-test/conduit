using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private bool playtestMode, playtestClue, playtestScare, playtestStall;
        private TextWriter playtestLog;
        private DuctEdge? playtestEdge;
        private readonly HashSet<DuctEdge> playtestVisitedEdges = new();
        private Vector3 playtestAnchor;
        private float playtestStill;
        private int lastPlaytestSting;

        private void BeginPlaytestLog(bool skip)
        {
            if (!playtestMode || campaign != null) return;
            try
            {
                string folder = Path.Combine(Application.persistentDataPath, "Playtests");
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, "conduit " + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)
                    + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".csv");
                playtestLog = new StreamWriter(path) { AutoFlush = true };
                playtestLog.WriteLine("seconds,event,location,detail");
                Debug.Log("VENT PLAYTEST LOG | " + path);
            }
            catch (IOException exception)
            {
                Debug.LogWarning("Could not start the local playtest log: " + exception.Message);
            }
            catch (UnauthorizedAccessException exception)
            {
                Debug.LogWarning("Could not start the local playtest log: " + exception.Message);
            }
            playtestClue = playtestScare = playtestStall = false;
            playtestEdge = null;
            playtestVisitedEdges.Clear();
            playtestAnchor = player.Transform.position;
            playtestStill = 0;
            lastPlaytestSting = audioBed.ScareCues;
            WritePlaytest("start", activeEndingReplay >= 0 ? "decisive fork: " + RunStory.Endings[activeEndingReplay].Title :
                activeStart >= 0 ? ServiceStarts[activeStart].name : skip ? "junction" : "hatch");
        }

        private void TickPlaytest(float dt)
        {
            if (playtestLog == null) return;
            Vector3 at = player.Transform.position;
            DuctEdge edge = layout.NearestEdge(at);
            if (!playtestEdge.HasValue || !playtestEdge.Value.Equals(edge))
            {
                playtestEdge = edge;
                WritePlaytest(playtestVisitedEdges.Add(edge) ? "route_entered" : "route_revisited",
                    layout[edge.A].Mark.Substring(0, 3) + " to " + layout[edge.B].Mark.Substring(0, 3));
            }
            if ((at - playtestAnchor).sqrMagnitude > .75f * .75f)
            {
                playtestAnchor = at;
                playtestStill = 0;
                playtestStall = false;
            }
            else if (!playtestStall && !hiding && !audioBed.Listening && (playtestStill += dt) >= 18)
            {
                playtestStall = true;
                WritePlaytest("dwell", action.Blocked ?? "18 seconds in the same area");
            }
            if (audioBed.ScareCues != lastPlaytestSting)
            {
                lastPlaytestSting = audioBed.ScareCues;
                if (!playtestScare) RecordPlaytestScare("sting");
            }
        }

        private void RecordPlaytestClue(string clue)
        {
            if (playtestLog == null) return;
            WritePlaytest(playtestClue ? "clue" : "first_clue", clue);
            playtestClue = true;
        }

        private void RecordPlaytestScare(string cue)
        {
            if (playtestLog == null) return;
            WritePlaytest(playtestScare ? "scare" : "first_scare", cue);
            playtestScare = true;
        }

        private void ClosePlaytestLog(string reason)
        {
            if (playtestLog == null) return;
            WritePlaytest("end_of_log", reason);
            playtestLog?.Dispose();
            playtestLog = null;
        }

        private void WritePlaytest(string kind, string detail)
        {
            if (playtestLog == null) return;
            Point current = player != null && player.Transform != null ? layout.Nearest(player.Transform.position) : position;
            string location = layout[current].Mark.Substring(0, 3);
            try
            {
                playtestLog.WriteLine(elapsed.ToString("F2", CultureInfo.InvariantCulture) + "," + kind + "," + location +
                    ",\"" + detail.Replace("\"", "\"\"").Replace('\n', ' ') + "\"");
            }
            catch (IOException exception)
            {
                Debug.LogWarning("Could not write the local playtest log: " + exception.Message);
                playtestLog.Dispose();
                playtestLog = null;
            }
        }
    }
}
