using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private bool automated, hideTestUi;

        private IEnumerator VerifyPlayer()
        {
            string captureFolder = null;
            string[] args = Environment.GetCommandLineArgs();
            int audit = Array.IndexOf(args, "-mode-audit");
            if (audit >= 0 && audit + 1 < args.Length)
            {
                yield return AuditModes(args[audit + 1]);
                yield break;
            }
            int interfaceCapture = Array.IndexOf(args, "-vent-ui-captures");
            if (interfaceCapture >= 0 && interfaceCapture + 1 < args.Length)
            {
                yield return CaptureInterfacePages(args[interfaceCapture + 1]);
                yield break;
            }
            int capture = Array.IndexOf(args, "-vent-captures");
            if (capture >= 0 && capture + 1 < args.Length)
            {
                captureFolder = args[capture + 1];
                Directory.CreateDirectory(captureFolder);
            }
            yield return FrameCapture(captureFolder, "01-menu");
            yield return VerifyAdvancedSettings();
            try
            {
                Check(player.Filter.IsAscii && player.Filter.SceneResolution.y <= 252, "ASCII display did not start within the render budget");
                Vector2Int glyphs = player.Filter.GlyphResolution;
                Check(glyphs.y >= Mathf.Min(84, Screen.height / 8), "ASCII is using a coarse character grid");
                Debug.Log($"VENT ASCII VERIFIED | {glyphs.x}x{glyphs.y} glyphs at {player.Filter.SceneResolution.y}p scene resolution");
                displayStyle = DisplayStyle.PixelArt;
                ApplySettings();
                Check(player.Filter.Style == DisplayStyle.PixelArt, "Pixel Art setting did not apply");
                VerifyInformationPages();
                VerifyHomeMenu();
                foreach (string model in new[] { "Duct", "DuctBend", "DuctTee", "DuctCross", "DuctEnd", "Grille", "DuctGate", "Fan", "FanRotor",
                    "DuctSlopeElbowSquare", "DuctSlopeElbowRectangular" })
                {
                    TextAsset mesh = Resources.Load<TextAsset>("Vent/" + model);
                    Check(mesh != null && BitConverter.ToInt32(mesh.bytes, 0) == 1, "Missing fitted kit mesh " + model);
                }
                Check(Stations.All.Length >= 24, "Missing story stations");
                VerifyDetailedModels();
                VerifyImportedMimic();
                VerifyMimicGrip();
                VerifyPlayerCrawlClips();
                Check(Resources.LoadAll<AudioClip>("Vent/Foley").Length >= 17, "Missing environmental audio");
                Check(Resources.LoadAll<AudioClip>("Vent/Voice").Length == 0, "The opening still bundles a voice clip");
                VerifyTestRoom();
                Begin(false);
                Check(!run.FanRunning && !run.Enrolled, "Fan must start at rest");
                TickOpening(0, true);
                Check(run.Enrolled && !run.FanRunning, "Skipping the wake-up did not start the trial");
                TickMotor(RunStory.AutoStartDelay - .2f);
                Check(!run.FanRunning, "The fan restarted before its timer elapsed");
                TickMotor(.25f);
                Check(run.FanRunning && wasFan, "Fan failed to start during play");

                world.SetGate(true);
                Physics.SyncTransforms();
                foreach (DuctEdge edge in layout.Edges)
                {
                    if (layout.Grades.ContainsKey(edge)) continue;
                    Vector3 a = layout[edge.A].Position;
                    Vector3 b = layout[edge.B].Position;
                    Vector3 direction = (b - a).normalized;
                    a += Vector3.up * .42f + direction * layout.PortInset(edge.A);
                    b += Vector3.up * .42f - direction * layout.PortInset(edge.B);
                    Check(!Physics.Linecast(a, b), "Blocked centerline " + edge.A + " to " + edge.B);
                }
                Check(layout.Bends.Count == 12, "Missing curved elbows");
                foreach (var (point, bend) in layout.Bends)
                {
                    VerifyBend(point, bend, reverse: false);
                    VerifyBend(point, bend, reverse: true);
                }
                Check(layout.Risers.Count == 3, "Missing service risers");
                foreach (DuctRiser riser in layout.Risers)
                {
                    VerifyRiser(riser, upper: false);
                    VerifyRiser(riser, upper: true);
                }
                VerifyRiserPursuit(layout.Risers[1], upper: false);
                VerifyRiserPursuit(layout.Risers[2], upper: true);
                Check(layout.Grades.Count == 2, "Missing slopes");
                foreach (DuctGrade grade in layout.Grades.Values)
                {
                    VerifyGrade(grade, reverse: false);
                    VerifyGrade(grade, reverse: true);
                    VerifyGradePursuit(grade, reverse: !grade.WideElbow);
                }
                int junctions = 0;
                foreach (DuctPoint point in layout.Points.Values)
                {
                    if (point.Exits.Count < 3) continue;
                    VerifyJunction(point);
                    junctions++;
                }
                VerifyStraightDuctShells();
                VerifyCoveredStrips();
                VerifyDuctLighting();
                VerifyPipeKit();
                VerifyImprovements();
                VerifyApparitions();
                VerifyGhostMotion();
                VerifySurvivalTrials();
                VerifyHorrorSequences();
                VerifyNavigationUpgrades();
                VerifySurveyMap();
                VerifyReplayUpgrades();
                world.SetGate(false);
                Physics.SyncTransforms();
                Check(Physics.Linecast(layout[Point.Interlock].Position + Vector3.up * .42f,
                    layout[Point.Fan].Position + Vector3.up * .42f), "Interlock does not physically block the fan duct");

                var tests = new (int Id, Point[] Actions)[]
                {
                    (0, new[] { Point.Ledger, Point.Tray, Point.Hatch }),
                    (1, new[] { Point.Sump, Point.Relay, Point.DeadChannel }),
                    (2, new[] { Point.Ledger, Point.Booth }),
                    (4, new[] { Point.Tag, Point.Relief }),
                    (6, new[] { Point.Backup, Point.Aerial }),
                    (7, new[] { Point.Backup, Point.Bypass, Point.Shunt }),
                    (8, new[] { Point.Tape, Point.Recorder }),
                    (10, new[] { Point.Valve, Point.Drain, Point.Pocket }),
                    (11, new[] { Point.Ledger, Point.Tape, Point.Tag, Point.Audit }),
                };
                foreach (var (id, actions) in tests)
                {
                    Begin(true);
                    TickMotor(RunStory.AutoStartDelay);
                    foreach (Point point in actions)
                    {
                        if (point == Point.Backup) ClearBlackoutForVerification();
                        else
                        {
                            Check(Stations.At(point, run).Verb != null, "Ending " + id + " blocked at " + point);
                            Operate(point);
                        }
                    }
                    if (pendingEnding >= 0) CompleteFinaleForVerification();
                    Check(ending == id, "Incorrect ending after " + actions[actions.Length - 1]);
                }

                Begin(true);
                Vector3 hall = layout[Point.North].Position + Vector3.forward * 7;
                player.Warp(hall, 0);
                activePursuit = true;
                creature.Root.position = hall + Vector3.back * .5f;
                creature.Root.gameObject.SetActive(true);
                CreatureTick(.05f);
                Check(ending == 3, "Mimic contact did not register");

                Begin(true);
                Check(Stations.At(Point.Interlock, run).Verb == null, "Fan gate opens without prerequisites");
                Operate(Point.Ledger);
                ClearBlackoutForVerification();
                Check(Stations.At(Point.Interlock, run).Verb == null, "Fan gate opens before the cycle starts");
                TickMotor(RunStory.AutoStartDelay);
                Operate(Point.Interlock);
                Check(run.Gate, "Fan gate could not open");
                player.Warp(layout[Point.Fan].Position - Vector3.forward * 3.2f, 0);
                TickCrawl(.035f);
                Check(fanPull, "Player did not enter the suction field");
                for (int step = 0; step < 180 && ending < 0; step++) TickFanPull(.033f);
                Check(ending == RunStory.TrueEnding && unlocks == (1 << RunStory.Endings.Length) - 1,
                    "True ending or ending log failed");

                float navigationSeconds = layout.Distance(Point.Hatch, Point.Junction) / RunStory.CrawlSpeed;
                Point[][] referenceRoutes = Stations.ReferenceRoutes;
                foreach (Point[] route in referenceRoutes)
                    for (int step = 1; step < route.Length; step++)
                        navigationSeconds += layout.Distance(route[step - 1], route[step]) / RunStory.CrawlSpeed;
                Check(navigationSeconds > 3600, "Reference routes come in under an hour");
                float withShortcuts = ShortestReferenceCompletion(navigationSeconds, referenceRoutes);
                Check(withShortcuts > 3600, "Unlocked shortcuts shorten the reference routes below an hour");
                Debug.Log($"VENT REPLAY LENGTH VERIFIED | {withShortcuts / 60f:F1} reference-route minutes with earned shortcuts");
                Debug.Log($"VENT VERIFIED | {layout.Points.Count} locations | {layout.Edges.Count} traversable passages | {EndingCount} endings | {navigationSeconds / 60f:F1} minutes of reference-route crawl time");
                Debug.Log($"VENT ELBOWS VERIFIED | {layout.Bends.Count} imported bends traversed in both directions");
                Debug.Log($"VENT RISERS VERIFIED | {layout.Risers.Count} enclosed shafts climbed and descended with stop, reverse, and lip checks");
                Debug.Log("VENT RISER PURSUIT VERIFIED | creature followed through an ascent and a descent");
                Debug.Log("VENT SLOPES VERIFIED | both kit 45 degree elbow variants crawled in both directions | uphill and downhill pursuit");
                Debug.Log($"VENT JUNCTIONS VERIFIED | {junctions} imported tees and crosses traversed between all connected ports");
                Debug.Log("VENT KIT VERIFIED | straight, elbow, tee, cross, end plate, grille, damper, fan housing and impeller");
                Debug.Log("VENT DISPLAY FITTINGS REMOVED | no display assets in Resources and all duct shells accounted for");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Application.Quit(1);
                yield break;
            }

            for (int step = 0; step < 90; step++) AnimateEnding(.035f);
            yield return FrameCapture(captureFolder, "05-true-ending");
            Begin(true);
            position = Point.Junction;
            action = default;
            player.Filter.Style = DisplayStyle.PixelArt;
            yield return FrameCapture(captureFolder, "02-junction");
            CaptureWorld(captureFolder, "02-ducts");
            hideTestUi = true;
            Vector3 trap = layout[Point.Sump].Position;
            player.Warp(trap + Vector3.forward * 6.2f, 180);
            CaptureWorld(captureFolder, "03-blood-trap");
            StartFanPreview();
            CaptureWorld(captureFolder, "04-extraction");
            DuctBend service = layout.Bends[Point.South];
            CaptureBend(captureFolder, "06-curved-left", service.At(0) - service.Inward * 1.9f, service.At(.96f));
            CaptureBend(captureFolder, "07-curved-right", service.At(1) + service.Outward * 1.9f, service.At(.04f));
            SetChasePreview();
            CaptureWorld(captureFolder, "08-voice-mimic");
            if (Array.IndexOf(args, "-vent-benchmark") >= 0) yield return BenchmarkDisplay();
            hideTestUi = true;
            player.Filter.Style = DisplayStyle.PixelArt;
            player.Filter.Stress = 0;
            CaptureJunction(captureFolder, "pixel-junction", Point.Junction, Point.Split);
            if (captureFolder != null)
            {
                Check(player.Filter.ActiveStyle == DisplayStyle.PixelArt, "Pixel shader not active during capture");
                var size = player.Filter.SceneResolution;
                CaptureWorld(captureFolder, "pixel-preview", size.x, size.y);
            }
            CaptureBend(captureFolder, "pixel-elbow", service.At(0) - service.Inward * 1.45f, service.At(.96f));
            CaptureJunction(captureFolder, "10-textured-tee", Point.North, Point.Junction);
            CaptureJunction(captureFolder, "13-kit-screen", Point.Shunt, Point.Bypass);
            StartFanPreview();
            CaptureWorld(captureFolder, "14-kit-extraction");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureJunction(captureFolder, "11-ascii-textured-cross", Point.Junction, Point.Split);
            StartFanPreview();
            CaptureWorld(captureFolder, "15-ascii-kit-fan");
            DuctRiser intake = layout.Risers[1];
            player.Filter.Style = DisplayStyle.PixelArt;
            CaptureRiser(captureFolder, "20-intake-riser", intake);
            Vector3 landing = intake.Landing(true);
            player.Warp(landing + intake.Heading * 1.35f, 0);
            player.LookAt(landing + Vector3.up * .61f);
            CaptureWorld(captureFolder, "22-riser-landing");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureRiser(captureFolder, "21-ascii-riser", intake);
            DuctGrade gradeView = layout.Grades[new DuctEdge(Point.ReturnSplit, Point.West)];
            player.Filter.Style = DisplayStyle.PixelArt;
            CaptureGrade(captureFolder, "23-sloped-return", gradeView, reverse: false);
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureGrade(captureFolder, "24-ascii-slope", gradeView, reverse: false);
            if (captureFolder != null)
            {
                CaptureApparitions(captureFolder);
                CaptureHorrorSequences(captureFolder);
                OpenTestSession();
                testSession.player.Filter.Style = DisplayStyle.PixelArt;
                testSession.CaptureWorld(captureFolder, "25-test-room");
                yield return FrameCapture(captureFolder, "26-test-console");
                testSession.CaptureGhostPreview(captureFolder);
                testSession.CaptureRefuge(captureFolder);
                testSession.CaptureMimicGripCycle(captureFolder);
                CloseTestSession();
                CapturePipeKit(captureFolder);
                CaptureCoveredStrip(captureFolder);
                CaptureBlendedDuct(captureFolder);
                CaptureFixtureFailure(captureFolder);
                CaptureImprovements(captureFolder);
                CaptureSurveyMap(captureFolder);
                PrepareSurveyCapture();
                yield return FrameCapture(captureFolder, "55-survey-plan-interface");
                surveyTop = false;
                CenterSurvey();
                SetSurveyPencil(true);
                yield return FrameCapture(captureFolder, "56-survey-route-pencil");
                CloseSurveyMap();
                archiveSelection = 11;
                unlocks |= 1 << archiveSelection;
                Open(View.Archive);
                yield return FrameCapture(captureFolder, "52-ending-replay");
                CaptureMimic(captureFolder);
                yield return CaptureOpeningSequence(captureFolder);
                yield return CapturePlayerCrawlClips(captureFolder);
            }
            Application.Quit(0);
        }

        private void VerifyInformationPages()
        {
            OpenAbout();
            Check(view == View.About && informationReturn == View.Menu, "About did not open from Home");
            OpenLicenses();
            Check(view == View.Licenses && noticeBody?.Contains("Third-party credits") == true, "Asset credits are missing");
            for (int i = 1; i < NoticeDocuments.Length; i++)
            {
                SelectNotice(i);
                Check(noticeBody?.Contains("SIL OPEN FONT LICENSE") == true, "Incomplete font license for " + NoticeDocuments[i].Title);
            }
            cursor(View.About);
            cursor(informationReturn);
            Check(view == View.Menu, "About did not return to Home");
            cursor(View.Pause);
            OpenSettings();
            OpenAbout();
            OpenLicenses();
            Check(AudioListener.pause && informationReturn == View.Settings && returnView == View.Pause,
                "Information pages lost the paused Settings origin");
            cursor(View.About);
            cursor(informationReturn);
            Check(view == View.Settings && AudioListener.pause, "Information pages did not return to paused Settings");
            cursor(View.Menu);
            Debug.Log("VENT INFORMATION VERIFIED | asset credits, full font notices and return to Home or paused Settings");
        }

        private IEnumerator VerifyAdvancedSettings()
        {
            yield return null;
            Check(displayStyle == DisplayStyle.PixelArt && player.Filter.ActiveStyle == DisplayStyle.PixelArt &&
                player.Filter.SceneResolution.y <= 336, "Pixel Art did not start within its scene budget");
            Check(Enum.GetValues(typeof(DisplayStyle)).Length == 2 &&
                GameplayDisplay.Toggle(DisplayStyle.PixelArt) == DisplayStyle.Ascii &&
                GameplayDisplay.Toggle(DisplayStyle.Ascii) == DisplayStyle.PixelArt, "Display styles do not toggle");
            Check(GameplayDisplay.FromSavedValue(0) == DisplayStyle.PixelArt &&
                GameplayDisplay.FromSavedValue(1) == DisplayStyle.PixelArt &&
                GameplayDisplay.FromSavedValue(2) == DisplayStyle.Ascii &&
                GameplayDisplay.FromSavedValue(-1) == DisplayStyle.PixelArt &&
                GameplayDisplay.FromSavedValue(3) == DisplayStyle.PixelArt, "Legacy display selection could not be restored");
            Check(GameplayDisplay.Resolve(DisplayStyle.PixelArt, false, true) == DisplayStyle.Ascii &&
                GameplayDisplay.Resolve(DisplayStyle.Ascii, true, false) == DisplayStyle.PixelArt &&
                GameplayDisplay.Resolve(DisplayStyle.Ascii, false, false) == DisplayStyle.PixelArt,
                "Missing shader fallback does not use an available display");
            Debug.Log("VENT DISPLAY VERIFIED | two styles, saved values, fallback selection");
            var initialSize = player.Filter.SceneResolution;
            int initialScale = renderScale;
            renderScale = 50;
            SaveSettings();
            yield return null;
            yield return null;
            Check(player.Filter.ActiveStyle == DisplayStyle.PixelArt && player.Filter.SceneResolution.y <= 168 &&
                player.Filter.SceneResolution.y <= initialSize.y && player.Filter.GlyphResolution == Vector2Int.zero,
                "Pixel Art scale or ASCII buffer isolation failed");
            renderScale = initialScale;
            Debug.Log($"VENT PIXEL ART VERIFIED | default style, selection, render scale, no glyph pass | {initialSize} scene");
            displayStyle = DisplayStyle.Ascii;
            ApplySettings();
            yield return null;
            yield return null;
            Vector2Int asciiGrid = player.Filter.GlyphResolution;
            fieldOfView = 68;
            invertY = toggleLookBack = true;
            headMotion = .5f;
            reducedMotion = true;
            signalEffects = .4f;
            renderScale = 50;
            effectsLevel = .25f;
            scareVolume = .6f;
            SaveSettings();
            yield return null;
            yield return null;
            bool applied = Mathf.Approximately(player.Camera.fieldOfView, 68) && player.InvertY &&
                player.ToggleLookBack && Mathf.Approximately(player.HeadMotion, .5f) &&
                Mathf.Approximately(player.Filter.Fidelity, .1f) && player.Filter.SceneResolution.y <= 126 &&
                player.Filter.GlyphResolution == asciiGrid &&
                Mathf.Approximately(transform.Find("Duct impacts").GetComponent<AudioSource>().volume, .25f) &&
                Mathf.Approximately(transform.Find("Jumpscare effects").GetComponent<AudioSource>().volume, .6f);
            LoadSettings();
            displayStyle = DisplayStyle.Ascii;
            ApplySettings();
            yield return null;
            yield return null;
            if (!applied)
            {
                Debug.LogError("Advanced settings did not reach an active game system");
                Application.Quit(1);
                yield break;
            }
            Debug.Log("VENT ADVANCED SETTINGS VERIFIED | render scale, display styles, input and independent audio gains");
        }

        private void VerifyTestRoom()
        {
            Begin(true);
            DuctRiser riser = layout.Risers[1];
            player.Warp(riser.Landing(false), 90);
            player.Grip(riser, false);
            for (int step = 0; step < 80; step++) player.AdvanceClimb(1, .025f);
            Vector3 savedPosition = player.Transform.position;
            RunStory savedRun = run;
            elapsed = 31;
            visited.Add(Point.Hatch);
            run.Gate = true;
            creature.Root.gameObject.SetActive(true);
            world.SetGate(true);
            world.UpdateFan(true, .25f);
            var savedExtraction = world.ExtractionState;
            int savedEndings = unlocks;
            float savedMinutes = total;
            DisplayStyle savedDisplay = player.Filter.Style;

            OpenTestSession();
            VentGame test = testSession;
            Check(test.view == View.TestPanel && test.beforeTestPanel == View.TestRoom && !enabled && !player.Transform.gameObject.activeSelf,
                "Test room did not pause the campaign controller");
            Check(test.player != player && test.run != run && AudioListener.pause, "Test room does not run in an isolated session");
            Vector3 room = DuctWorld.TestRoomOrigin + Vector3.up * .5f;
            Check(Vector3.Distance(test.player.Transform.position, DuctWorld.TestRoomSpawn) < .08f, "Test room spawn is outside the room");
            foreach (Vector3 side in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up, Vector3.down })
                Check(Physics.Linecast(room, room + side * 5), "Test room has an open wall");
            Transform workshop = test.transform.Find("Duct maintenance test chamber");
            int workshopStrips = 0;
            float workshopCenter = 0;
            foreach (Transform child in workshop)
            {
                if (child.name != DuctWorld.CoveredStripName) continue;
                Vector3 position = child.localPosition;
                Check(Mathf.Abs(position.y - 2.869f) < .001f && Mathf.Abs(position.z - 1.15f) < .001f &&
                    Mathf.Abs(Mathf.Abs(position.x) - 2) < .001f && Quaternion.Angle(child.localRotation, Quaternion.identity) < .01f,
                    "Workshop fluorescent strips do not share a ceiling line");
                workshopCenter += position.x;
                workshopStrips++;
            }
            Check(workshopStrips == 2 && Mathf.Abs(workshopCenter) < .001f, "Workshop strips are missing or asymmetric");

            foreach (var (_, trial, variant) in DuctTrials) VerifyTrialSpawn(test, trial, variant);
            foreach (var (_, trial, variant) in EncounterTrials) VerifyTrialSpawn(test, trial, variant);
            foreach (var (_, trial, variant) in HorrorTrials) VerifyTrialSpawn(test, trial, variant);
            foreach (var (_, trial, variant) in PracticeTrials) VerifyTrialSpawn(test, trial, variant);
            foreach (var (_, trial, variant) in ReplayTrials) VerifyTrialSpawn(test, trial, variant);
            for (int i = 0; i < layout.Risers.Count * 2; i++)
            {
                VerifyTrialSpawn(test, Trial.Riser, i);
                var (nearby, upper) = test.player.NearbyRiser();
                Check(nearby == layout.Risers[i / 2] && upper == (i % 2 != 0), "Wrong riser entrance for test " + i);
            }
            test.StartTrial(Trial.Opening);
            test.VerifyOpeningSequence();
            test.VerifyRefuge();
            test.StartTrial(Trial.FanStartup);
            test.TickMotor(2.9f);
            Check(!test.run.FanRunning && world.ExtractionState.speed == 0, "Test fan starts before the countdown");
            test.TickMotor(.2f);
            Check(test.run.FanRunning && test.wasFan, "Test fan does not start automatically");
            test.StartTrial(Trial.Interlock);
            Check(Stations.At(Point.Interlock, test.run).Verb != null && !world.ExtractionState.open,
                "Interlock test does not start at its closed panel");
            test.Operate(Point.Interlock);
            Check(world.ExtractionState.open, "Interlock test cannot open the gate");
            test.StartTrial(Trial.FanStrike);
            test.TestPosition(layout[Point.Fan].Position - Vector3.forward * 3.2f, Vector3.forward);
            test.TickCrawl(.03f);
            for (int frame = 0; frame < 180 && test.ending < 0; frame++) test.TickFanPull(.033f);
            Check(test.ending == RunStory.TrueEnding, "Test fan does not finish the suction sequence");

            test.player.Filter.Style = GameplayDisplay.Toggle(savedDisplay);
            for (int index = 0; index < RunStory.Endings.Length; index++)
            {
                test.StartTrial(Trial.Ending, index);
                Check(test.ending == index, "Test room did not start ending " + index);
                test.AnimateEnding(.05f);
                test.AnimateEnding(2.3f);
                Check(test.view == View.Ending, "Test room did not show ending " + index);
            }
            CloseTestSession();
            Check(enabled && view == View.Crawl && run == savedRun && elapsed == 31 && visited.Contains(Point.Hatch) &&
                player.Climbing && Vector3.Distance(player.Transform.position, savedPosition) < .004f && player.Filter.Style == savedDisplay &&
                creature.Root.gameObject.activeSelf && !test.gameObject.activeSelf && world.ExtractionState == savedExtraction,
                "Campaign location, movement, display or hardware state changed in the test room");
            Check(unlocks == savedEndings && total == savedMinutes && test.unlocks == 0 && test.total == 0,
                "Test ending previews changed campaign progress");
            OpenTestSession();
            Check(testSession == test && test.view == View.TestPanel && test.ending < 0 && test.player.Filter.Style == savedDisplay,
                "Test room could not be reopened cleanly");
            CloseTestSession();
            Debug.Log("VENT TEST ROOM VERIFIED | trial spawns, 6 ladder entries, wake-up, fan, 13 previews and campaign restoration");
        }

        private static void VerifyTrialSpawn(VentGame test, Trial trial, int variant)
        {
            test.StartTrial(trial, variant);
            Vector3 at = test.player.Transform.position;
            Check(test.view == View.Crawl && !Physics.CheckCapsule(at + Vector3.up * .22f,
                at + Vector3.up * .53f, .145f, Physics.DefaultRaycastLayers),
                $"Trial {trial} {variant} spawned within a collider at {at:F3}");
        }

        private void VerifyCoveredStrips()
        {
            Mesh shared = null;
            Texture atlas = null;
            int verified = 0;
            int emergency = 0;
            foreach (var (point, label) in Stations.All)
            {
                Transform panel = world.Root.Find(label);
                Transform fixture = panel.Find(DuctWorld.CoveredStripName);
                if (point == Point.Pocket)
                {
                    Check(fixture == null, "The lined recess has a covered strip");
                    continue;
                }

                Check(fixture != null, "Missing service strip at " + point);
                Mesh mesh = fixture.GetComponent<MeshFilter>().sharedMesh;
                Material material = fixture.GetComponent<MeshRenderer>().sharedMaterial;
                shared ??= mesh;
                atlas ??= material.mainTexture;
                Check(mesh == shared && material.mainTexture == atlas && mesh.GetIndexCount(0) == 792 * 3 &&
                    Mathf.Abs(mesh.bounds.size.x - DuctWorld.CoveredStripLength) < .001f && mesh.bounds.max.y < .001f,
                    "Covered strip mesh, size or shared atlas changed");

                DuctPoint station = layout[point];
                Vector3 along = layout.HorizontalDirection(point, station.Exits[0]);
                Vector3 center = station.Position + along * DuctWorld.ServiceStripInset;
                if (layout.Bends.TryGetValue(point, out DuctBend bend))
                {
                    center = bend.At(.5f);
                    along = Vector3.Cross(bend.Radial(.5f), Vector3.up);
                }

                Vector3 mount = center + Vector3.up * DuctWorld.CoveredStripMountHeight;
                Check((fixture.position - mount).sqrMagnitude < .00001f && Vector3.Dot(fixture.up, Vector3.up) > .999f &&
                    Mathf.Abs(Vector3.Dot(fixture.right, along)) > .999f &&
                    DuctWorld.CoveredStripMountHeight + mesh.bounds.min.y > .74f &&
                    fixture.GetComponent<Collider>() == null, "Covered strip is out of alignment at " + point);
                Vector3 underStrip = mount - Vector3.up * .12f;
                Vector3 tip = fixture.right * mesh.bounds.extents.x;
                Check(Physics.Raycast(underStrip - tip, Vector3.up, .2f) &&
                    Physics.Raycast(underStrip + tip, Vector3.up, .2f), "Covered strip extends beyond the ceiling at " + point);
                Light lamp = panel.Find("Practical light")?.GetComponent<Light>();
                Check(lamp != null && lamp.shadows == LightShadows.None &&
                    (lamp.transform.position - center - Vector3.up * DuctWorld.StripSpillHeight).sqrMagnitude < .00001f &&
                    Mathf.Approximately(lamp.range, DuctWorld.StripSpillRange) &&
                    Mathf.Approximately(lamp.intensity, DuctWorld.StripSpillIntensity(point)) &&
                    material.GetFloat("_GlowStrength") >= .5f, "Covered service strip cannot light the duct at " + point);
                if (material.name == "Emergency covered fluorescent strip") emergency++;
                verified++;
            }

            int placed = 0;
            foreach (MeshFilter source in world.Root.GetComponentsInChildren<MeshFilter>(true))
            {
                Check(source.name != "Cage lamp" && source.name != "Lamp lens", "Custom duct lamp geometry remains");
                if (source.name == DuctWorld.CoveredStripName) placed++;
            }
            Check(verified == Stations.All.Length - 1 && placed == lighting.Fixtures.Count && emergency > 0,
                "Service strips are missing or mounted away from service points");
            Debug.Log($"VENT COVERED LIGHTS VERIFIED | {verified} lengthwise service strips | {placed} total duct fixtures | shared diffuser mesh and atlas");
        }

        private void CaptureCoveredStrip(string directory)
        {
            Transform hatchStrip = world.Root.Find("ACCESS HATCH").Find(DuctWorld.CoveredStripName);
            CaptureStripAt(directory, hatchStrip, "59-covered-strip-light");
            Vector3 entryMount = layout[Point.EntryRun].Position + Vector3.up * DuctWorld.CoveredStripMountHeight;
            DuctFixture entry = lighting.Fixtures.First(source => (source.Position - entryMount).sqrMagnitude < .001f);
            CaptureStripAt(directory, entry.Mount, "69-entry-duct-strip-light");
            VerifyStripSpill(entry);
            player.Filter.Style = DisplayStyle.PixelArt;
        }

        private void CaptureStripAt(string directory, Transform fixture, string name)
        {
            Vector3 at = fixture.position - fixture.up * DuctWorld.CoveredStripMountHeight +
                fixture.right * 2.05f + fixture.forward * .16f;
            player.Filter.Style = DisplayStyle.PixelArt;
            player.Filter.Stress = 0;
            player.Warp(at, Quaternion.LookRotation(-fixture.right, Vector3.up).eulerAngles.y);
            player.LookAt(fixture.position - fixture.up * .52f);
            CaptureWorld(directory, name + "-pixel");
            player.Filter.Style = DisplayStyle.Ascii;
            CaptureWorld(directory, name + "-ascii");
            player.Filter.Style = DisplayStyle.PixelArt;
        }

        private void VerifyStripSpill(DuctFixture source)
        {
            Transform fixture = source.Mount;
            Vector3 center = fixture.position - fixture.up * DuctWorld.CoveredStripMountHeight;
            Vector3 floor = center + fixture.right * .35f + fixture.up * .008f;
            Vector3 wall = center + fixture.right * .26f - fixture.forward * (DuctWorld.Half - .012f) + fixture.up * .45f;
            Vector3 far = center - fixture.right * 4.2f + fixture.up * .04f;
            RenderTexture target = RenderTexture.GetTemporary(640, 360, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            float aspect = player.Camera.aspect;
            player.Camera.aspect = (float)target.width / target.height;
            try
            {
                foreach (DisplayStyle style in new[] { DisplayStyle.PixelArt, DisplayStyle.Ascii })
                {
                    player.Filter.Style = style;
                    Vector3 gain = Measure(true) - Measure(false);
                    float minimum = style == DisplayStyle.Ascii ? .022f : .07f;
                    Check(gain.x > minimum && gain.y > minimum && Mathf.Abs(gain.z) < .018f,
                        $"Strip spill is missing or extends too far in {style}: {gain:F3}");
                    Debug.Log($"VENT STRIP SPILL VERIFIED | {style} | floor +{gain.x:F3} | wall +{gain.y:F3} | distant floor {gain.z:F3}");
                }
            }
            finally
            {
                lighting.Refresh(player.Transform.position);
                player.Camera.aspect = aspect;
                RenderTexture.active = previous;
                Destroy(pixels);
                RenderTexture.ReleaseTemporary(target);
            }

            Vector3 Measure(bool enabled)
            {
                source.Apply(enabled ? 1 : 0, true, false);
                world.StreamDucts(player.Camera.transform.position, false);
            player.Filter.RenderCapture(target);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                return new Vector3(MeanLuma(floor), MeanLuma(wall), MeanLuma(far));
            }

            float MeanLuma(Vector3 position)
            {
                Vector3 viewport = player.Camera.WorldToViewportPoint(position);
                int x0 = Mathf.Clamp(Mathf.RoundToInt(viewport.x * target.width) - 10, 0, target.width - 21);
                int y0 = Mathf.Clamp(Mathf.RoundToInt(viewport.y * target.height) - 10, 0, target.height - 21);
                float sum = 0;
                foreach (Color sample in pixels.GetPixels(x0, y0, 21, 21))
                    sum += sample.grayscale;
                return sum / (21 * 21);
            }
        }

        private void VerifyStraightDuctShells()
        {
            Check(Resources.LoadAll<TextAsset>("Vent/Equipment").Length == 0 &&
                Resources.Load<TextAsset>("Vent/KitEquipmentBay") == null && Resources.Load<TextAsset>("Vent/KitEquipmentBack") == null,
                "Display fitting assets are still packaged");
            foreach (DuctEdge edge in layout.Edges)
            {
                Vector3 from = layout[edge.A].Position;
                Vector3 to = layout[edge.B].Position;
                if (from.y != to.y) continue;
                Transform section = world.Root.Find(edge.A + " to " + edge.B);
                Check(section != null, "Missing straight duct at " + edge.A);
                float covered = 0;
                foreach (Transform segment in section)
                {
                    if (segment.name != "Rectangular duct from kit") continue;
                    Check(Mathf.Abs(segment.localPosition.z - covered) < .005f, "Gap in duct lining at " + edge.A);
                    covered += segment.localScale.z * 1.8f;
                }
                float expected = Vector3.Distance(from, to) - layout.PortInset(edge.A) - layout.PortInset(edge.B);
                Check(Mathf.Abs(covered - expected) < .005f, "Incomplete duct lining at " + edge.A);
            }
        }

        private void SetChasePreview()
        {
            Begin(true);
            position = Point.Junction;
            Vector3 from = layout[Point.Junction].Position;
            player.Warp(from + Vector3.forward * 3, 0);
            creature.Root.SetPositionAndRotation(from + Vector3.forward * 5.5f, Quaternion.Euler(0, 180, 0));
            creature.Root.gameObject.SetActive(true);
            creature.Restart();
            creature.PoseAtDistance(.25f);
        }

        private IEnumerator BenchmarkDisplay()
        {
            Begin(true);
            player.Warp(layout[Point.EntryRun].Position + Vector3.back * 4, 0);
            yield return BenchmarkView("STRAIGHT DUCT");
            AimRiser(layout.Risers[1]);
            yield return BenchmarkView("RISER");
            TestPosition(world.LooseGrillePosition - Vector3.right * 1.25f,Vector3.right);
            player.LookAt(world.LooseGrillePosition);
            yield return BenchmarkView("INTAKE GRILLE");
            SetChasePreview();
            yield return BenchmarkView("MIMIC");
        }

        private IEnumerator BenchmarkView(string location)
        {
            hideTestUi = false;
            lighting.Refresh(player.Transform.position);
            world.StreamDucts(player.Camera.transform.position, performanceMode);
            var times = new double[72];
            bool originalProfile = performanceMode;
            var target = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            var pixel = new Texture2D(1, 1, TextureFormat.RGBA32, false);
            var sample = new Rect(target.width / 2, target.height / 2, 1, 1);
            player.Filter.SetRendering(false);
            try
            {
                foreach (bool performance in new[] { false, true })
                foreach (DisplayStyle style in new[] { DisplayStyle.PixelArt, DisplayStyle.Ascii })
                {
                    performanceMode = performance;
                    ApplyGraphicsSettings();
                    player.Filter.Style = style;
                    for (int frame = -16; frame < times.Length; frame++)
                    {
                        yield return null;
                        RenderTexture previous = RenderTexture.active;
                        long start = Stopwatch.GetTimestamp();
                        world.StreamDucts(player.Camera.transform.position, performanceMode);
                        player.Filter.RenderCapture(target);
                        // Synchronize with the rendered frame rather than timing submission to an occluded window.
                        RenderTexture.active = target;
                        pixel.ReadPixels(sample, 0, 0, false);
                        RenderTexture.active = previous;
                        if (frame >= 0) times[frame] = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                    }
                    Array.Sort(times);
                    Debug.Log($"VENT OFFSCREEN FRAME TIMES | {location} | {style} | {(performance ? "PERFORMANCE" : "STANDARD")} | " +
                        $"{target.width}x{target.height} output | {player.Filter.SceneResolution.x}x{player.Filter.SceneResolution.y} scene | " +
                        $"{SystemInfo.graphicsDeviceName} | median {times[times.Length / 2]:F2} ms | p95 {times[(int)(times.Length * .95)]:F2} ms");
                }
            }
            finally
            {
                player.Filter.SetRendering(true);
                Destroy(pixel);
                RenderTexture.ReleaseTemporary(target);
                performanceMode = originalProfile;
                ApplyGraphicsSettings();
            }
        }

        private void VerifyBend(Point point, DuctBend bend, bool reverse)
        {
            Vector3 start = reverse ? bend.At(1) + bend.Outward * .3f : bend.At(0) - bend.Inward * .3f;
            Vector3 finish = reverse ? bend.At(0) - bend.Inward * .3f : bend.At(1) + bend.Outward * .3f;
            player.Warp(start, 0);
            CharacterController body = player.Transform.GetComponent<CharacterController>();
            for (int step = 0; step <= 25; step++)
            {
                float fraction = step / 24f;
                Vector3 target = fraction <= 1 ? bend.At(reverse ? 1 - fraction : fraction) : finish;
                Vector3 delta = target - player.Transform.position;
                delta.y = -.04f;
                body.Move(delta);
                Vector3 reached = player.Transform.position;
                Check(Mathf.Abs(reached.y - target.y) < .08f && Vector2.Distance(new Vector2(reached.x, reached.z),
                    new Vector2(target.x, target.z)) < .06f,
                    $"Blocked curved elbow at {point}, reverse={reverse}, step={step}, target={target:F3}, reached={reached:F3}");
            }
            Vector3 middle = bend.At(.5f) + Vector3.up * .5f;
            Vector3 across = bend.Radial(.5f) * .9f;
            Check(Physics.Linecast(middle, middle + across) && Physics.Linecast(middle, middle - across),
                "Missing collision along the walls at " + point);
        }

        private void VerifyRiser(DuctRiser shaft, bool upper)
        {
            Vector3 entry = shaft.Landing(upper);
            Vector3 outwards = upper ? shaft.Heading : -shaft.Heading;
            Vector3 right = Vector3.Cross(Vector3.up, shaft.Heading);
            player.Warp(entry + outwards * .65f + right * .21f, 180);
            var (nearby, nearUpper) = player.NearbyRiser();
            Check(nearby == shaft && nearUpper == upper, "Cannot reach the grip at " + shaft.Code);
            Check(Vector3.Dot(DuctPlayer.StopAtRiserLip(shaft, upper, entry, -outwards), -outwards) < .01f,
                "The ungripped crawl can step over " + shaft.Code);
            Vector3 middle = Vector3.Lerp(shaft.Bottom.Corner, shaft.Top.Corner, .5f) + Vector3.up * .52f;
            foreach (Vector3 direction in new[] { outwards, -outwards, right, -right })
                Check(Physics.Linecast(middle, middle + direction), "Unsealed riser wall at " + shaft.Code);

            player.Grip(shaft, upper);
            for (int step = 0; step < 120; step++) player.AdvanceClimb(1, .025f);
            Check(player.Climbing && Mathf.Abs(player.Transform.position.y - entry.y) > .4f,
                $"Could not enter {shaft.Code}, upper={upper}, reached={player.Transform.position:F3}");
            Vector3 stopped = player.Transform.position;
            for (int step = 0; step < 15; step++) player.AdvanceClimb(0, .025f);
            Check(Vector3.Distance(stopped, player.Transform.position) < .015f, "Grip does not hold at " + shaft.Code);
            for (int step = 0; step < 20; step++) player.AdvanceClimb(-1, .025f);
            Check((player.Transform.position.y - stopped.y) * (upper ? 1 : -1) > .15f,
                "Climbing direction could not reverse at " + shaft.Code);
            for (int step = 0; step < 600 && player.Climbing; step++) player.AdvanceClimb(1, .025f);
            Check(!player.Climbing && Vector3.Distance(shaft.Landing(!upper), player.Transform.position) < .075f,
                $"Could not leave {shaft.Code}, upper={upper}, reached={player.Transform.position:F3}");
            DuctEdge shaftEdge = layout.NearestEdge(shaft.At(shaft.Length * .5f));
            Check(shaftEdge.A == shaft.Low && shaftEdge.B == shaft.High, "Survey missed riser " + shaft.Code);
        }

        private void CaptureRiser(string directory, string name, DuctRiser riser)
        {
            AimRiser(riser);
            CaptureWorld(directory, name);
        }

        private void AimRiser(DuctRiser riser)
        {
            Vector3 eye = riser.At(riser.Length * .68f) - riser.RungSide * .11f;
            player.Warp(eye - Vector3.up * .023f, 0);
            player.LookAt(eye + riser.RungSide * .51f + riser.Heading * .26f - Vector3.up * .74f);
        }

        private void VerifyRiserPursuit(DuctRiser shaft, bool upper)
        {
            Begin(true);
            Vector3 direction = upper ? -shaft.Heading : shaft.Heading;
            player.Warp(shaft.Landing(!upper) + direction * 1.2f, 0);
            Vector3 spawn = shaft.Landing(upper) - direction;
            activePursuit = true;
            creature.Root.position = spawn;
            creatureGoal = upper ? shaft.High : shaft.Low;
            creature.Root.gameObject.SetActive(true);
            for (int step = 0; step < 700 && activePursuit && ending < 0; step++) CreatureTick(.025f);
            Check(ending == 3, $"Creature could not follow through {shaft.Code}, upper={upper}, reached={creature.Root.position:F3}");
        }

        private void VerifyGrade(DuctGrade grade, bool reverse)
        {
            float start = reverse ? grade.End + 1.1f : grade.Start - 1.1f;
            float finish = reverse ? grade.Start - 1.1f : grade.End + 1.1f;
            float sign = reverse ? -1 : 1;
            Vector3 side = grade.Right * .26f;
            player.Warp(grade.FloorAt(start) + side, 0);
            for (int step = 0; step < 520; step++)
            {
                player.Crawl(grade.Heading * (sign * RunStory.CrawlSpeed * .025f), .025f);
                Vector3 reached = player.Transform.position;
                float along = Vector3.Dot(reached - grade.Origin, grade.Heading);
                Check(Mathf.Abs(reached.y - grade.FloorAt(along).y) < .22f,
                    $"Departed slope floor at {grade.Code}, reverse={reverse}, along={along:F2}, reached={reached:F3}");
                if ((along - finish) * sign >= 0) break;
            }
            Vector3 destination = grade.FloorAt(finish) + side;
            Check(Vector3.Distance(player.Transform.position, destination) < .15f,
                $"Blocked on slope {grade.Code}, reverse={reverse}, target={destination:F3}, reached={player.Transform.position:F3}");

            float middle = (grade.Start + grade.End) * .5f;
            Vector3 at = grade.FloorAt(middle);
            Vector3 center = at + Vector3.up * .66f;
            foreach (Vector3 direction in new[] { Vector3.up, Vector3.down, grade.Right, -grade.Right })
                Check(Physics.Linecast(center, center + direction * 1.5f), "Unsealed sloped shell at " + grade.Code);
            Check(layout.FromRoute(layout.ToRoute(at)) == at, "Slope projection does not preserve the crawl route at " + grade.Code);

            player.Warp(at + Vector3.up * .075f, 0);
            Vector3 held = player.Transform.position;
            for (int step = 0; step < 40; step++) player.Crawl(Vector3.zero, .025f);
            Check(Vector3.Distance(held, player.Transform.position) < .025f, "Stationary player slid on " + grade.Code);
        }

        private void VerifyGradePursuit(DuctGrade grade, bool reverse)
        {
            Begin(true);
            player.Warp(grade.FloorAt(reverse ? grade.Start - 2 : grade.End + 2), 0);
            creature.Root.position = grade.FloorAt(reverse ? grade.End + 2 : grade.Start - 2);
            creatureGoal = reverse ? grade.Low : grade.High;
            activePursuit = true;
            creature.Root.gameObject.SetActive(true);
            bool onSlope = false;
            for (int step = 0; step < 700 && activePursuit && ending < 0; step++)
            {
                CreatureTick(.025f);
                Vector3 reached = creature.Root.position;
                float along = Vector3.Dot(reached - grade.Origin, grade.Heading);
                if (along < grade.Start + 1.1f || along > grade.End - 1.1f) continue;
                onSlope = true;
                Check(Mathf.Abs(reached.y - grade.FloorAt(along).y) < .08f, "Creature left the slope floor at " + grade.Code);
            }
            Check(onSlope && ending == 3, "Creature could not follow the player on " + grade.Code);
        }

        private void CaptureGrade(string directory, string name, DuctGrade grade, bool reverse)
        {
            Vector3 from = grade.FloorAt(reverse ? grade.End + 1.43f : grade.Start - 1.43f) - grade.Right * .17f;
            Vector3 target = grade.FloorAt((grade.Start + grade.End) * .5f) + Vector3.up * .47f;
            player.Warp(from, 0);
            player.LookAt(target);
            CaptureWorld(directory, name);
        }

        private void VerifyJunction(DuctPoint junction)
        {
            CharacterController body = player.Transform.GetComponent<CharacterController>();
            float reach = layout.PortInset(junction.Id) + .4f;
            foreach (Point from in junction.Exits)
            {
                Vector3 entry = layout.HorizontalDirection(junction.Id, from);
                foreach (Point to in junction.Exits)
                {
                    if (to == from) continue;
                    Vector3 exit = layout.HorizontalDirection(junction.Id, to);
                    player.Warp(junction.Position + entry * reach, 0);
                    for (int step = 11; step >= 0; step--)
                        VerifyCrawlStep(body, junction.Position + entry * (reach * step / 12), junction.Id);
                    for (int step = 1; step <= 12; step++)
                        VerifyCrawlStep(body, junction.Position + exit * (reach * step / 12), junction.Id);
                }
            }
        }

        private static void VerifyCrawlStep(CharacterController body, Vector3 target, Point point)
        {
            Vector3 delta = target - body.transform.position;
            delta.y = -.04f;
            body.Move(delta);
            Check(Vector3.Distance(target, body.transform.position) < .085f,
                $"Blocked junction at {point}, target={target:F3}, reached={body.transform.position:F3}");
        }

        private void CaptureJunction(string directory, string name, Point id, Point from)
        {
            Vector3 center = layout[id].Position;
            Vector3 approach = layout.HorizontalDirection(id, from);
            player.Warp(center + approach * 1.37f, 0);
            player.LookAt(center + Vector3.up * .55f);
            CaptureWorld(directory, name);
        }

        private void CaptureBend(string directory, string name, Vector3 at, Vector3 target)
        {
            player.Warp(at, 0);
            player.LookAt(target + Vector3.up * .55f);
            player.Filter.Stress = .12f;
            CaptureWorld(directory, name);
        }

        private void StartFanPreview()
        {
            TickMotor(RunStory.AutoStartDelay);
            world.SetGate(true);
            world.UpdateFan(true, 2.8f);
            world.UpdateFan(true, .075f);
            player.Warp(layout[Point.Fan].Position - Vector3.forward * 2.27f, 0);
            player.Filter.Stress = .43f;
        }

        private static IEnumerator FrameCapture(string directory, string name)
        {
            if (directory == null) yield break;
            for (int frame = 0; frame < 8; frame++) yield return null;
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(directory, name + ".png"));
            yield return null;
            yield return new WaitForEndOfFrame();
        }

        private void CaptureWorld(string directory, string name, int width = 1280, int height = 720)
        {
            if (directory == null) return;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previous = RenderTexture.active;
            lighting.Refresh(player.Transform.position);
            world.StreamDucts(player.Camera.transform.position, false);
            player.Filter.RenderCapture(target);
            RenderTexture.active = target;
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), pixels.EncodeToPNG());
            Destroy(pixels);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
