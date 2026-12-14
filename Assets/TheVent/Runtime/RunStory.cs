using UnityEngine;

namespace HolidayMaintenance
{
    internal sealed class Ending
    {
        internal readonly string Title, Report, Hint;
        internal Ending(string title, string report, string hint)
        {
            Title = title;
            Report = report;
            Hint = hint;
        }
    }

    internal sealed class RunStory
    {
        internal const int TrueEnding = 12;
        internal const float AutoStartDelay = 92;
        internal const float CrawlSpeed = 1.05f;
        internal const float FastSpeed = 1.52f;
        internal static readonly Ending[] Endings =
        {
            new Ending("Taken Back", "The escape ladder drops into the darkness. Someone climbs it from below. You recognize the hand that struck you.", "Find the ladder key at R08 after reading R05. Return to the torn entrance at A00."),
            new Ending("Blind Return", "Beyond the unmarked junction, the duct narrows to a dead end. You stop. The breathing behind you keeps getting closer.", "Read the contestant tag at R07, choose the unmarked route at R03, then hold E to inspect R04."),
            new Ending("Copy of a Copy", "The polished steel reflects your camera. You pull back. The reflection crawls out of the panel and keeps coming.", "Read R05 and inspect the mirror at R06. Leave the marked route selected at R03."),
            new Ending("Caught", "Something folds itself around you in the duct. The camera stays on after your hands stop moving.", "When the thing starts to follow you, turn around."),
            new Ending("Relief Shift", "The louver locks behind you. A fresh set of trial lights comes on. The next participant crawls past without hearing you.", "Read the numbered badge at X05 and inspect the louver at X06."),
            new Ending("Pressure Drop", "The purge catches you short of the shelter. The walls come together slowly enough to watch.", "Enter the purge lane at X07 after extraction restarts. Get caught in the final stretch during a surge."),
            new Ending("Observation", "The inspection slit opens on a row of viewing windows. Someone on the other side draws a line through your number. The slit snaps shut.", "Clear Blackout at I03 and open the inspection slit at I04."),
            new Ending("False Exit", "The lights go out as the exit grille opens. Behind it is another stretch of duct, and something is crawling toward you.", "Clear Blackout at I03. Follow the exit arrow at I05 and try the grille at I06."),
            new Ending("Record 04", "The file lists the results of the trial. Every victim fled through the same breach. There is already a space for you.", "Recover the record at I08 and inspect it at I07."),
            new Ending("Cold Work", "You move during a hold signal. The cold tunnel seals around you. Frost reaches the camera first. The last noise is the steady tapping of fingertips against the other side of the trap.", "Enter Cold Run at S03 and move during a hold signal."),
            new Ending("A Place to Hide", "You wait until the sheet metal stops vibrating. A distant ceiling strip comes back on. Something behind you takes its first breath.", "Follow the markings at S08 and S11. Stay quiet at S06. Hold E for eight seconds."),
            new Ending("The Archive", "The trial archive lists no survivors. Every page ends with the same instruction: prepare the duct for the next participant.", "Compare the ledger, record and badge from R05, I08 and X05 at X09."),
            new Ending("Full Speed", "The final gate opens into the running exhaust. The suction pulls you into the impeller. Behind you, the gate closes. The duct is ready for the next participant.", "Take the R05 ledger code and I03 Blackout clearance to X03. Crawl through the final gate.")
        };

        internal bool Enrolled, SilentRoute, ContestantTag, Ledger, Key, BlackoutCleared, ExitArrow, Tape, Tag, PurgeEntered, ColdEntered, CondensateMark, ShelterMark, Gate;
        internal bool ColdCleared, PurgeCleared;
        internal float TrialTime;
        internal bool FanRunning => Enrolled && TrialTime >= AutoStartDelay;
    }

    internal readonly struct ConsoleAction
    {
        internal readonly string Verb, Blocked;
        internal readonly float Hold;
        internal ConsoleAction(string verb, float hold = .45f, string blocked = null)
        {
            Verb = verb;
            Blocked = blocked;
            Hold = hold;
        }
    }

    internal static class Stations
    {
        internal static readonly (Point Point, string Label)[] All =
        {
            (Point.Hatch, "ACCESS HATCH"), (Point.Relay, "ROUTE CHOICE"),
            (Point.DeadChannel, "BLIND RETURN"), (Point.Ledger, "TRIAL LEDGER"), (Point.Booth, "MIRROR"),
            (Point.Sump, "CONTESTANT TAG"), (Point.Tray, "KEY CACHE"), (Point.Backup, "BLACKOUT"),
            (Point.Aerial, "INSPECTION SLIT"), (Point.Bypass, "EXIT ARROW"), (Point.Shunt, "FALSE EXIT"),
            (Point.Tape, "TRIAL RECORD"), (Point.Recorder, "READING BAY"), (Point.Tag, "NUMBERED BADGE"),
            (Point.Relief, "RELIEF LOUVER"), (Point.Damper, "PURGE ENTRY"), (Point.Balance, "PURGE SHELTER"),
            (Point.Interlock, "FINAL GATE"), (Point.Audit, "TRIAL ARCHIVE"), (Point.Isolation, "COLD RUN"),
            (Point.Freezer, "COLD SHELTER"), (Point.Valve, "FIRST MARK"), (Point.Drain, "SECOND MARK"),
            (Point.Pocket, "QUIET POCKET")
        };

        internal static ConsoleAction At(Point point, RunStory run)
        {
            switch (point)
            {
                case Point.Hatch: return run.Key ? new ConsoleAction("Release the escape ladder", 2) : default;
                case Point.Relay: return new ConsoleAction(run.SilentRoute ? "Choose the marked route" : "Choose the unmarked route");
                case Point.DeadChannel: return run.SilentRoute && run.ContestantTag ? new ConsoleAction("Inspect the dead end", 2.2f) :
                    Locked("Read the tag at R07 and choose the unmarked route at R03.");
                case Point.Ledger: return run.Ledger ? Locked("R05 gate code recorded.") : new ConsoleAction("Read the trial ledger", 1.25f);
                case Point.Booth: return run.Ledger && !run.SilentRoute ? new ConsoleAction("Look into the mirror", 2.4f) :
                    Locked("Read R05 and leave the marked route selected at R03.");
                case Point.Sump: return run.ContestantTag ? Locked("Tag recorded. Choose the unmarked route at R03 before checking R04.") : new ConsoleAction("Read the contestant tag");
                case Point.Tray: return run.Key ? Locked("Ladder key recovered.") : run.Ledger ? new ConsoleAction("Take the ladder key") : Locked("Read the cache location in the R05 ledger.");
                case Point.Backup: return run.BlackoutCleared ? Locked("Blackout cleared. Try I04 or I05.") : new ConsoleAction("start Blackout  /  stay still for 6 s  /  map locked");
                case Point.Aerial: return run.BlackoutCleared ? new ConsoleAction("Open the inspection slit", 2.6f) : Locked("Clear Blackout at I03 to open the slit.");
                case Point.Bypass: return run.ExitArrow ? Locked("The arrow points to I06.") : run.BlackoutCleared ?
                    new ConsoleAction("Read the exit arrow") : Locked("Clear Blackout at I03 first.");
                case Point.Shunt: return run.ExitArrow ? new ConsoleAction("Try the exit grille", 2) : Locked("Read the arrow at I05 first.");
                case Point.Tape: return run.Tape ? Locked("Record recovered. Reading bay at I07.") : new ConsoleAction("Take the trial record");
                case Point.Recorder: return run.Tape ? new ConsoleAction("Inspect the trial record", 2.3f) : Locked("Record missing. Check I08.");
                case Point.Tag: return run.Tag ? Locked("Badge number recorded.") : new ConsoleAction("Read the numbered badge", 1.35f);
                case Point.Relief: return run.Tag ? new ConsoleAction("Inspect the relief louver", 2.4f) : Locked("Read the numbered badge at X05 first.");
                case Point.Damper: return run.PurgeEntered ? Locked("Purge rules. Enter the last 5 m only during a lull.") :
                    run.FanRunning ? new ConsoleAction("Enter the purge lane") : Locked("Wait for automatic extraction to start.");
                case Point.Balance: return Locked(run.PurgeCleared ? "Purge cleared. Wait for a lull to crawl back." : "Check in at X07 before entering the purge lane.");
                case Point.Interlock: return run.Gate ? Locked("Final gate open. X04 impeller at speed.") :
                    run.Ledger && run.BlackoutCleared && run.FanRunning ? new ConsoleAction("Request access to the final passage", 2.35f) :
                    Locked("The final gate needs the R05 code, I03 clearance, and an active extraction cycle.");
                case Point.Audit: return run.Ledger && run.Tape && run.Tag ? new ConsoleAction("Compare the three trial records", 3.1f) :
                    Locked("Verify the ledger, record and badge from R05, I08 and X05.");
                case Point.Isolation: return run.ColdEntered ? Locked("Cold Run. Move on GO. Freeze on HOLD.") : new ConsoleAction("Enter Cold Run");
                case Point.Freezer: return Locked(run.ColdCleared ? "Cold Run cleared. The return crawl is safe." : "Check in at S03 before starting Cold Run.");
                case Point.Valve: return run.CondensateMark ? Locked("Look for the second mark at S11.") : new ConsoleAction("Read the first shelter mark");
                case Point.Drain: return run.ShelterMark ? Locked("The marks point to the quiet pocket at S06.") : run.CondensateMark ?
                    new ConsoleAction("Read the second shelter mark") : Locked("Find the first mark at S08.");
                case Point.Pocket: return run.ShelterMark ? new ConsoleAction("Stay quiet in the pocket", 8f) :
                    Locked("Follow the shelter marks at S08 and S11.");
                default: return default;
            }
        }

        private static ConsoleAction Locked(string message) => new(null, blocked: message);

        internal static Point[][] ReferenceRoutes => new[]
        {
            new[] { Point.Junction, Point.Ledger, Point.Tray, Point.Hatch },
            new[] { Point.Junction, Point.Sump, Point.Relay, Point.DeadChannel },
            new[] { Point.Junction, Point.Ledger, Point.Booth },
            new[] { Point.Junction, Point.North, Point.ExhaustSplit },
            new[] { Point.Junction, Point.Tag, Point.Relief },
            new[] { Point.Junction, Point.Damper, Point.Balance },
            new[] { Point.Junction, Point.Backup, Point.Aerial },
            new[] { Point.Junction, Point.Backup, Point.Bypass, Point.Shunt },
            new[] { Point.Junction, Point.Tape, Point.Recorder },
            new[] { Point.Junction, Point.Isolation, Point.Freezer },
            new[] { Point.Junction, Point.Valve, Point.Drain, Point.Pocket },
            new[] { Point.Junction, Point.Ledger, Point.Tape, Point.Tag, Point.Audit },
            new[] { Point.Junction, Point.Ledger, Point.Backup, Point.Interlock, Point.Fan },
        };
    }
}
