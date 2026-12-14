using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum Trial { Room, Straight, Elbow, Tee, Cross, Slope, Riser, Chase, Hide, Opening,
            FanStartup, Interlock, FanStrike, Gore, GhostCross, Horror, Practice, Replay, GhostMotion, Ending, Improvements, Ordeal, Haunt }
        private enum TestTab { Ducts, Ladders, Encounters, Horror, Practice, Replay, Ghost, Endings, Ordeals, EncountersPlus }
        private enum PracticeTrial { Junction, LowDuct, LightMimic, BaffleMimic, Purge, Quiet, ColdRun, Blackout, FixtureFailure }

        private static readonly (string label, Trial trial, int variant)[] DuctTrials =
        {
            ("Straight crawl", Trial.Straight, 0), ("Curved elbow", Trial.Elbow, 0),
            ("Tee junction", Trial.Tee, 0), ("Four-way junction", Trial.Cross, 0),
            ("G01 Return  /  Uphill", Trial.Slope, 0), ("G01 Return  /  Downhill", Trial.Slope, 1),
            ("G02 Intake  /  Uphill", Trial.Slope, 2), ("G02 Intake  /  Downhill", Trial.Slope, 3),
        };

        private static readonly (string label, Trial trial, int variant)[] EncounterTrials =
        {
            ("Mimic chase", Trial.Chase, 0), ("Hiding baffle", Trial.Hide, 0),
            ("Wake-up sequence", Trial.Opening, 0),
            ("Automatic fan startup", Trial.FanStartup, 0), ("Fan interlock", Trial.Interlock, 0),
            ("Fan suction and strike", Trial.FanStrike, 0), ("Blood trap", Trial.Gore, 0),
            ("Ghost at four-way junction", Trial.GhostCross, 0),
            ("Exhaust route choice", Trial.Improvements, 1),
            ("Blackout stillness test", Trial.Improvements, 2),
        };

        private static readonly (string label, Trial trial, int variant)[] HorrorTrials =
        {
            ("Silent ghost crossing", Trial.Horror, (int)HorrorTrial.JunctionCross),
            ("Crawling behind you", Trial.Horror, (int)HorrorTrial.JunctionSound),
            ("Ladder footsteps", Trial.Horror, (int)HorrorTrial.Ladder),
            ("Footstep echo", Trial.Horror, (int)HorrorTrial.SoundEcho),
            ("Your badge at the fan", Trial.Horror, (int)HorrorTrial.FanBadge),
        };

        private static readonly (string label, Trial trial, int variant)[] PracticeTrials =
        {
            ("Listen and mark a branch", Trial.Practice, (int)PracticeTrial.Junction),
            ("Low-clearance crawl", Trial.Practice, (int)PracticeTrial.LowDuct),
            ("Mimic at the ceiling light", Trial.Practice, (int)PracticeTrial.LightMimic),
            ("Mimic doubles back", Trial.Practice, (int)PracticeTrial.BaffleMimic),
            ("Survive the purge", Trial.Practice, (int)PracticeTrial.Purge),
            ("Footsteps after a bend", Trial.Practice, (int)PracticeTrial.Quiet),
            ("Cold Run movement signals", Trial.Practice, (int)PracticeTrial.ColdRun),
            ("Blackout stillness", Trial.Practice, (int)PracticeTrial.Blackout),
            ("Ceiling light failure", Trial.Practice, (int)PracticeTrial.FixtureFailure),
        };

        private static readonly (string label, Trial trial, int variant)[] ReplayTrials =
        {
            ("Loose grille and mimic decoy", Trial.Replay, (int)ReplayTrial.LooseGrille),
            ("Inspection slit sequence", Trial.Replay, (int)ReplayTrial.Warning),
            ("Relief louver sequence", Trial.Replay, (int)ReplayTrial.Relief),
            ("Archive decision", Trial.Replay, (int)ReplayTrial.Archive),
        };

        private VentGame campaign, testSession;
        private (bool open, float speed, Quaternion angle, float light) campaignExtraction;
        private bool campaignCreatureVisible, campaignGhostVisible;
        private int testSwitchFrame = -1;
        private Trial currentTrial;
        private int trialVariant;
        private TestTab testTab;
        private View beforeTestPanel;

        private void OpenTestSession()
        {
            testSwitchFrame = Time.frameCount;
            CloseSurveyMap();
            if(view==View.Crawl)resumeHold=useTime>0 && action.Verb!=null;
            if(samplePlayer)samplePlayer.Stop();
            campaignExtraction = world.ExtractionState;
            campaignCreatureVisible = creature.Root.gameObject.activeSelf;
            campaignGhostVisible = ghost.Root.gameObject.activeSelf;
            if (menuHum) menuHum.Stop();
            enabled = false;
            audioBed.Suspend(true);
            player.Transform.gameObject.SetActive(false);
            creature.Root.gameObject.SetActive(false);
            ghost.Root.gameObject.SetActive(false);
            horrorRig.gameObject.SetActive(false);
            if (haunt == Haunt.Replacement) HideReplacedLamp(false);
            fx.Root.gameObject.SetActive(false);
            foreach (var mark in routeMarks.Values) mark.paint.gameObject.SetActive(false);
            if (testSession == null)
            {
                var session = new GameObject("F3 test session");
                session.SetActive(false);
                session.transform.SetParent(transform, false);
                testSession = session.AddComponent<VentGame>();
                testSession.campaign = this;
            }
            testSession.gameObject.SetActive(true);
            testSession.testStyleUntil = 0;
            testSession.revealTestEndings=false;
            testSession.sensitivity = sensitivity;
            testSession.reducedMotion = reducedMotion;
            testSession.headMotion = headMotion;
            testSession.signalEffects = signalEffects;
            testSession.largeText = largeText;
            testSession.showControlStrip = showControlStrip;
            testSession.displayStyle = player.Filter.Style;
            testSession.performanceMode = performanceMode;
            testSession.renderScale = renderScale;
            testSession.fieldOfView = fieldOfView;
            testSession.invertY = invertY;
            testSession.toggleLookBack = toggleLookBack;
            testSession.ApplyPlayerSettings();
            testSession.player.Filter.PerformanceMode = performanceMode;
            testSession.player.Camera.farClipPlane = performanceMode ? 22 : 32;
            testSession.audioBed.SetMix(ambienceLevel, effectsLevel, scareVolume);
            testSession.StartTrial(Trial.Room);
            testSession.OpenTestPanel();
        }

        private void InitializeTestSession()
        {
            automated = campaign.automated;
            layout = campaign.layout;
            world = campaign.world;
            world.BuildTestRoom(transform);
            player = new DuctPlayer(transform, layout, world);
            audioBed = new VentAudio(transform, layout[Point.Fan].Position + Vector3.up * .55f);
            creature = new MimicActor(world);
            creature.Root.SetParent(transform, false);
            CreateGhost();
            CreateHorrorProps();
            BuildEncounterPool();
        }

        private void CloseTestSession()
        {
            testSwitchFrame = Time.frameCount;
            if (testSession.haunt == Haunt.Replacement) testSession.HideReplacedLamp(false);
            testSession.gameObject.SetActive(false);
            world.RestoreExtraction(campaignExtraction);
            world.ApplyBleed(run.PurgeEntered);
            player.Transform.gameObject.SetActive(true);
            creature.Root.gameObject.SetActive(campaignCreatureVisible);
            ghost.Root.gameObject.SetActive(campaignGhostVisible);
            horrorRig.gameObject.SetActive(true);
            fx.Root.gameObject.SetActive(true);
            world.SetRoute(currentLink);
            world.MoveBreach(0, ending == 0 ? 1 : 0);
            if (haunt == Haunt.Replacement) HideReplacedLamp(true);
            foreach (var mark in routeMarks.Values) mark.paint.gameObject.SetActive(true);
            RestoreReplayWorld();
            RestoreImprovementWorld();
            lighting.Refresh(player.Transform.position);
            enabled = true;
            cursor(view);
            audioBed.Suspend(false);
            Physics.SyncTransforms();
        }

        private void OpenTestPanel()
        {
            if (view == View.TestPanel) return;
            beforeTestPanel = view;
            cursor(View.TestPanel);
        }

        private float testStyleUntil;
        private void SwitchTestStyle()
        {
            displayStyle = GameplayDisplay.Toggle(player.Filter.Style);
            player.Filter.Style = displayStyle;
            testStyleUntil = Time.unscaledTime + 2.4f;
        }

        private bool TestShortcuts()
        {
            if (Input.GetKeyDown(KeyCode.F2) || Input.GetKeyDown(KeyCode.Escape))
            {
                if (view == View.TestPanel) cursor(beforeTestPanel);
                else OpenTestPanel();
                return true;
            }
            if (Input.GetKeyDown(KeyCode.F4)) SwitchTestStyle();
            if (Input.GetKeyDown(KeyCode.F1))
            {
                if(view==View.TestPanel)StartSelectedTrial();
                else StartTrial(currentTrial, trialVariant);
                return true;
            }
            if (view == View.TestRoom && Vector3.Distance(DuctWorld.TestConsole, player.Transform.position) < 2.2f &&
                Input.GetKeyDown(KeyCode.E))
            {
                OpenTestPanel();
                return true;
            }
            return false;
        }

        private void StartTrial(Trial trial, int variant = 0)
        {
            currentTrial = trial;
            trialVariant = variant;
            Begin(trial != Trial.Opening, announce: false);
            audioBed.ResetTestMix();
            world.RestoreExtraction((false, 0, Quaternion.identity, .24f));
            eventTime = encounterTime = float.PositiveInfinity;
            Vector3 fan = layout[Point.Fan].Position;
            switch (trial)
            {
                case Trial.Room:
                    TestPosition(DuctWorld.TestRoomSpawn, Vector3.forward);
                    cursor(View.TestRoom);
                    break;
                case Trial.Straight:
                    TestPosition(layout[Point.Hatch].Position + Vector3.forward * 3, Vector3.forward);
                    Jot("Try crawling backward, looking behind you, and hurrying between ceiling lights.");
                    break;
                case Trial.Elbow:
                    DuctBend elbow = layout.Bends[Point.South];
                    TestPosition(elbow.Mouth - elbow.Inward * 1.7f, elbow.Inward);
                    Jot("Follow the curved kit elbow. Turn back and crawl it in reverse.");
                    break;
                case Trial.Tee:
                    TestJunction(Point.North, Point.Junction);
                    break;
                case Trial.Cross:
                    TestJunction(Point.Junction, Point.Split);
                    break;
                case Trial.Slope:
                    DuctGrade grade = variant < 2 ? layout.Grades[new DuctEdge(Point.ReturnSplit, Point.West)] :
                        layout.Grades[new DuctEdge(Point.Bypass, Point.Shunt)];
                    bool down = variant % 2 != 0;
                    TestPosition(grade.FloorAt(down ? grade.End + 1.4f : grade.Start - 1.4f), down ? -grade.Heading : grade.Heading);
                    Jot("Crawl through the 45-degree fittings using your normal movement keys.");
                    break;
                case Trial.Riser:
                    DuctRiser riser = layout.Risers[variant / 2];
                    bool upper = variant % 2 != 0;
                    Vector3 toward = upper ? -riser.Heading : riser.Heading;
                    TestPosition(riser.Landing(upper) - toward * .85f, toward);
                    Jot("Press E at the lip. Hold W to continue or S to reverse while on the rungs.");
                    break;
                case Trial.Chase:
                    TestPosition(layout[Point.Junction].Position + Vector3.forward * 9, Vector3.forward);
                    TestChase(player.Transform.position + Vector3.back * 6);
                    Jot("The mimic is behind you. Hurry, or stop in darkness and hold Space.");
                    break;
                case Trial.Hide:
                    TestPosition(layout[Point.North].Position + Vector3.back * .48f, Vector3.forward);
                    TestChase(layout[Point.North].Position + Vector3.back * 8);
                    Jot("Press Q at the blue-lit baffle. Wait for the scraping to move away.");
                    break;
                case Trial.Opening:
                    Jot("Escape through the broken vent and crawl toward the first junction.");
                    break;
                case Trial.FanStartup:
                    TestPosition(fan + Vector3.back * 6.9f, Vector3.forward);
                    run.TrialTime = RunStory.AutoStartDelay - 3;
                    Jot("Watch the impeller. Automatic extraction starts in three seconds.");
                    break;
                case Trial.Interlock:
                    TestPosition(layout[Point.Interlock].Position + Vector3.back * .45f, Vector3.forward);
                    run.Ledger = run.BlackoutCleared = true;
                    run.TrialTime = RunStory.AutoStartDelay;
                    Jot("Hold E to request final passage access, then follow the duct to the fan.");
                    break;
                case Trial.FanStrike:
                    TestPosition(fan + Vector3.back * 6.9f, Vector3.forward);
                    ArmTestFan();
                    Jot("Crawl toward the spinning impeller to test suction and the impact sequence.");
                    break;
                case Trial.Gore:
                    TestPosition(layout[Point.Sump].Position + Vector3.forward * 6.2f, Vector3.back);
                    Jot("Inspect the blood trap beneath the service strip.");
                    break;
                case Trial.GhostCross:
                    TestJunction(Point.Junction, Point.Split);
                    crossingOverride = 0;
                    Jot("Face the middle of the four-way junction.");
                    break;
                case Trial.Ordeal:
                    Vector3 entrance = LaneEntrance(variant, out Vector3 axis);
                    TestPosition(entrance - axis * 1.2f, axis);
                    Jot("Crawl forward to enter " + Lanes[variant].label + ".");
                    break;
                case Trial.Haunt:
                    PreviewHaunt((Haunt)variant);
                    break;
                case Trial.Horror:
                    StartHorrorTrial((HorrorTrial)variant);
                    break;
                case Trial.Practice:
                    StartPracticeTrial((PracticeTrial)variant);
                    break;
                case Trial.Replay:
                    StartReplayTrial((ReplayTrial)variant);
                    break;
                case Trial.GhostMotion:
                    StartGhostPreview(variant);
                    break;
                case Trial.Improvements:
                    StartImprovementTrial(variant);
                    break;
                case Trial.Ending:
                    PreviewTestEnding(variant);
                    break;
            }
        }

        private void StartReplayTrial(ReplayTrial trial)
        {
            switch (trial)
            {
                case ReplayTrial.LooseGrille:
                    TestPosition(world.LooseGrillePosition - Vector3.right * 1.30f, Vector3.right);
                    TestChase(layout[Point.Junction].Position - Vector3.forward * 9);
                    Jot("E latches the grille. X makes it rattle after a short delay.");
                    break;
                case ReplayTrial.Warning:
                    TestPosition(layout[Point.Aerial].Position - Vector3.forward * .82f, Vector3.forward);
                    BeginFinale(6);
                    break;
                case ReplayTrial.Relief:
                    TestPosition(layout[Point.Relief].Position - Vector3.forward * .82f, Vector3.forward);
                    BeginFinale(4);
                    break;
                case ReplayTrial.Archive:
                    TestPosition(layout[Point.Audit].Position + Vector3.right * .72f, Vector3.left);
                    BeginFinale(11);
                    break;
            }
        }

        private void StartPracticeTrial(PracticeTrial trial)
        {
            switch (trial)
            {
                case PracticeTrial.Junction:
                    TestJunction(Point.Junction, Point.Split);
                    Jot("Hold L while still to listen. Face a branch and press G to mark it.");
                    break;
                case PracticeTrial.LowDuct:
                    var (center, heading) = world.TightSection(0);
                    TestPosition(center - heading * 2.65f, heading);
                    Jot("Hold Ctrl to flatten under the panel. Try backing out with S.");
                    break;
                case PracticeTrial.LightMimic:
                    DuctFixture light = lighting.DemoFixture;
                    TestPosition(light.Position - light.Normal * DuctWorld.CoveredStripMountHeight, light.Axis);
                    TestChase(player.Transform.position + light.Axis * 5.2f);
                    Jot("Stay beneath the ceiling light and watch the mimic hesitate.");
                    break;
                case PracticeTrial.BaffleMimic:
                    TestPosition(layout[Point.North].Position + Vector3.back * .46f, Vector3.forward);
                    baffleVisits = 1;
                    TestChase(layout[Point.North].Position + Vector3.back * 4.7f);
                    Jot("Press Q. Listen for the crawl retreating, then coming back.");
                    break;
                case PracticeTrial.Purge:
                    run.TrialTime = RunStory.AutoStartDelay;
                    var (entry, facing) = world.ReplayStation(Point.Damper);
                    TestPosition(entry, facing);
                    Jot("Hold E to enter the purge. Wait for a lull before the last 5 m.");
                    break;
                case PracticeTrial.Quiet:
                    DuctBend bend = layout.Bends[Point.South];
                    TestPosition(bend.Mouth - bend.Inward * 2.4f, bend.Inward);
                    deferredScare = true;
                    deferredBends = 1;
                    Jot("Take the bend. Stop moving when you hear the footsteps.");
                    break;
                case PracticeTrial.ColdRun:
                    TestPosition(layout[Point.Isolation].Position, Vector3.back);
                    Jot("Hold E to enter Cold Run. Crawl on GO and stop on HOLD.");
                    break;
                case PracticeTrial.Blackout:
                    var (blackoutAt, blackoutHeading) = world.ReplayStation(Point.Backup);
                    TestPosition(blackoutAt, blackoutHeading);
                    Jot("Hold E to cut the lights. Map locked for six seconds. Stay still.");
                    break;
                case PracticeTrial.FixtureFailure:
                    DuctFixture fixture = lighting.DemoFixture;
                    TestPosition(fixture.Position - fixture.Normal * DuctWorld.CoveredStripMountHeight - fixture.Axis * 2.44f, fixture.Axis);
                    Jot("Crawl beneath the next ceiling strip. F1 restarts the test.");
                    break;
            }
        }

        private void StartHorrorTrial(HorrorTrial trial)
        {
            switch (trial)
            {
                case HorrorTrial.JunctionCross:
                case HorrorTrial.JunctionSound:
                    crossingOverride = trial == HorrorTrial.JunctionCross ? 0 : 2;
                    TestJunction(Point.Junction, Point.Split);
                    Jot("Face the four-way junction and listen.");
                    break;
                case HorrorTrial.Ladder:
                    DuctRiser shaft = layout.Risers[0];
                    TestPosition(shaft.Landing(true) + shaft.Heading * .62f, -shaft.Heading);
                    Jot("Grab the rungs with E. Descend halfway, then stop and look down.");
                    break;
                case HorrorTrial.SoundEcho:
                    TestPosition(layout[Point.North].Position + Vector3.back * 5.1f, Vector3.forward);
                    Jot("Make a sound and crawl toward the Exhaust junction. Listen for it again.");
                    break;
                case HorrorTrial.FanBadge:
                    TestPosition(layout[Point.Fan].Position + Vector3.back * 12.6f, Vector3.forward);
                    ArmTestFan();
                    Jot("Crawl toward the fan. Watch the floor when you hear the motor.");
                    break;
            }
        }

        private void TestPosition(Vector3 at, Vector3 facing)
        {
            float yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            player.Warp(at, yaw);
            lighting.Refresh(player.Transform.position);
            lastPosition = player.Transform.position;
            position = layout.Nearest(at);
            action = default;
        }

        private void TestJunction(Point junction, Point approach)
        {
            Vector3 facing = layout.HorizontalDirection(approach, junction);
            TestPosition(layout[junction].Position - facing * 2.1f, facing);
            Jot("Try each branch and check the survey map with Tab.");
        }

        private void TestChase(Vector3 spawn)
        {
            activePursuit = true;
            creatureGoal = layout.Nearest(spawn);
            creature.Root.SetPositionAndRotation(spawn, Quaternion.LookRotation(player.Transform.position - spawn));
            creature.Restart();
            creature.Root.gameObject.SetActive(true);
        }

        private void ArmTestFan()
        {
            run.TrialTime = RunStory.AutoStartDelay;
            run.Gate = wasFan = true;
            world.SetGate(true);
            world.UpdateFan(true, 3.2f);
        }

        private void PreviewTestEnding(int index)
        {
            Point[] route = Stations.ReferenceRoutes[index];
            Point destination = route[route.Length - 1];
            Point approach = layout[destination].Exits[0];
            Vector3 facing = layout.HorizontalDirection(approach, destination);
            TestPosition(layout[destination].Position - facing * 1.4f, facing);
            if (index == 3)
                TestChase(player.Transform.position + facing * .76f);
            else if (index == RunStory.TrueEnding)
            {
                ArmTestFan();
                TestPosition(layout[Point.Fan].Position + Vector3.back * .35f, Vector3.forward);
            }
            Finish(index);
        }
    }
}
