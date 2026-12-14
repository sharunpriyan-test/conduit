using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Random = UnityEngine.Random;

namespace HolidayMaintenance
{
    public sealed partial class VentGame : MonoBehaviour
    {
        private enum View { Menu, Episodes, Episode, Crawl, Pause, Archive, Evidence, Settings, Ending, TestRoom, TestPanel, ServiceStarts, About, Licenses }
        private const string SaveKey = "TheVent.";
        private readonly HashSet<Point> visited = new HashSet<Point>();
        private readonly HashSet<DuctEdge> surveyed = new HashSet<DuctEdge>();
        private DuctLayout layout;
        private DuctWorld world;
        private DuctLighting lighting;
        private DuctPlayer player;
        private VentAudio audioBed;
        private MimicActor creature;
        private RunStory run;
        private View view, returnView;
        private Point position, interactionPoint, creatureGoal;
        private float elapsed, traveled, total, eventTime, noticeTime, unsafeTime, encounterTime, quietTime;
        private float useTime, scare, sceneTime, firstRouteTime;
        private bool hiding, wasFan, radioMap, reducedMotion, fanPull, activePursuit, foundHatchAgain;
        private bool performanceMode;
        private int unlocks, ending = -1, archiveSelection = -1;
        private float sensitivity, volume, scareVolume, displayFade;
        private string notice, objective;
        private Vector3 lastPosition;
        private ConsoleAction action;
        private bool resumeHold;

        private void Awake()
        {
            if (campaign != null)
            {
                InitializeTestSession();
                return;
            }
            automated = Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-vent-verify");
            playtestMode = Array.Exists(Environment.GetCommandLineArgs(), arg => arg == "-vent-playtest");
            if (!automated && !playtestMode) ImportLegacySave();
            QualitySettings.antiAliasing = 0;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.16f, .18f, .18f);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.reflectionIntensity = 0;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.016f, .022f, .019f);
            RenderSettings.fogDensity = .051f;
            if (!playtestMode)
            {
                unlocks = PlayerPrefs.GetInt(SaveKey + "endings");
                total = PlayerPrefs.GetFloat(SaveKey + "minutes");
                replayRun = Mathf.Clamp(PlayerPrefs.GetInt(SaveKey + "replayRun"), 0, 29999);
                LoadEvidence();
            }
            LoadSettings();

            layout = new DuctLayout();
            world = new DuctWorld(layout);
            foreach (var (point, label) in Stations.All) world.AddStation(point, label, point == Point.Pocket);
            foreach (Point point in new[] { Point.Split, Point.ReturnSplit, Point.IntakeSplit, Point.North, Point.Audit, Point.ServiceSplit, Point.Wash, Point.Pocket })
                world.AddNiche(point);
            world.AddJunctionFixtures();
            world.BindFixtureSpill();
            world.IndexShell();
            player = new DuctPlayer(transform, layout, world);
            player.Reset(new Vector3(0, 0, 1.1f), 0);
            lighting = world.CreateLighting(0);
            lighting.Refresh(player.Transform.position);
            audioBed = new VentAudio(transform, layout[Point.Fan].Position + Vector3.up * .55f);
            ApplySettings();
            creature = new MimicActor(world);
            CreateGhost();
            CreateHorrorProps();
            BuildEncounterPool();
            LoadMemory();
            run = new RunStory();
            cursor(View.Menu);
            if (automated) StartCoroutine(VerifyPlayer());
        }

        private void Begin(bool skip, bool announce = true, int serviceStart = -1, int endingReplay = -1)
        {
            if (campaign == null && ending < 0) StoreMemory();
            // All branch starts and archived forks have a consistent difficulty.
            if (skip) nightmare = false;
            resumeHold = false;
            ClosePlaytestLog("restart");
            run = new RunStory { Enrolled = skip };
            if (skip) run.TrialTime = 34;
            world.SetGate(false);
            wasFan = hiding = fanPull = activePursuit = foundHatchAgain = false;
            elapsed = traveled = sceneTime = scare = displayFade = unsafeTime = useTime = firstRouteTime = quietTime = 0;
            encounterTime = 72;
            eventTime = 13;
            noticeTime = 0;
            ending = -1;
            CloseSurveyMap();
            surveyPencil.Clear();
            ResetSurveyView();
            visited.Clear();
            surveyed.Clear();
            creature.Root.gameObject.SetActive(false);
            ResetApparitions();
            ResetHorror();
            ResetNavigation();
            ResetMimicHabits();
            ResetReplay(announce, serviceStart);
            activeEndingReplay = endingReplay;
            ResetImprovements();
            ResetSurvival();
            audioBed.Clear();
            var at = skip ? layout[Point.Junction].Position - Vector3.forward * 2.55f : new Vector3(0, 0, 1.1f);
            Vector3 heading = Vector3.forward;
            if (serviceStart >= 0) (at, heading) = ServiceEntry(serviceStart);
            if (endingReplay >= 0) (at, heading) = PrepareEndingReplay(endingReplay);
            player.Reset(at, Quaternion.LookRotation(heading).eulerAngles.y);
            lighting = world.CreateLighting(automated ? 3471 : Environment.TickCount);
            lighting.Refresh(player.Transform.position);
            ResetVariations(skip, endingReplay);
            ResetOpening(!skip);
            if (endingReplay == 3) StartPursuit(at - heading * 7.4f);
            position = layout.Nearest(at);
            if (serviceStart >= 0) firstRouteTime = .01f;
            BeginPlaytestLog(skip);
            lastPosition = at;
            clueTime = 0;
            pendingClues.Clear();
            reviewingEndingClue=reviewingInRun=false;
            resultClue=-1;
            Jot(skip ? "Choose a route at A03." : "Get away from the torn opening.");
            if (endingReplay >= 0) Jot(EndingReplays[endingReplay].hint);
            else if (serviceStart >= 0) Jot(ServiceStarts[serviceStart].objective);
            cursor(View.Crawl);
        }

        private void cursor(View next)
        {
            if(next==View.Pause && view==View.Crawl && ending>=0)return;
            if(next==View.Pause && view==View.Crawl) resumeHold=useTime>0 && action.Verb!=null;
            if(next==View.Menu) { useTime=0; resumeHold=false; }
            if(next!=View.Settings && samplePlayer)samplePlayer.Stop();
            StartTransition(next);
            view = next;
            bool home = next is View.Menu or View.Episodes or View.Episode;
            player.Filter.SetRendering(next is View.Crawl or View.TestRoom);
            if (home) homePointerKnown = false;
            if (next == View.Crawl) ApplyCursor();
            else CloseSurveyMap();
            AudioListener.pause = view == View.Pause || view == View.TestPanel ||
                (view is View.Evidence or View.Archive && returnView == View.Crawl) ||
                ((view == View.Archive || view == View.Evidence || view == View.Settings) && returnView == View.Pause) ||
                ((view == View.About || view == View.Licenses && licensesReturn == View.About) &&
                    informationReturn == View.Settings && returnView == View.Pause);
        }

        private void ApplyCursor()
        {
            bool locked = (view == View.Crawl && !radioMap) || view == View.TestRoom;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (automated || !isActiveAndEnabled) return;
            (campaign ?? this).ApplyFramePacing(focused);
            if (focused) return;
            if (campaign != null && (view == View.Crawl || view == View.TestRoom)) OpenTestPanel();
            else if (view == View.Crawl) cursor(View.Pause);
        }

        private void OnDestroy()
        {
            ClosePlaytestLog("quit");
            if (campaign == null && ending < 0) StoreMemory();
            if (campaign == null && world != null) world.Release();
            ReleaseHomeArt();
            ReleaseInterface();
            surveyView?.Release();
            if (surveyCircle != null) Destroy(surveyCircle);
            if (surveyDiamond != null) Destroy(surveyDiamond);
        }

        private void Update()
        {
            if (automated) return;
            if (!playtestMode && Input.GetKeyDown(KeyCode.F3) && (campaign == null ? testSwitchFrame : campaign.testSwitchFrame) != Time.frameCount)
            {
                if (campaign == null) OpenTestSession();
                else campaign.CloseTestSession();
                return;
            }
            if (view is View.Menu or View.Episodes or View.Episode)
            {
                UpdateHomeInput();
                return;
            }
            if (campaign==null && view==View.Crawl && ending>=0)
            {
                TickCrawl(Time.deltaTime);
                return;
            }
            if (view == View.Crawl && radioMap && Input.GetKeyDown(KeyCode.Escape))
            {
                CloseSurveyMap();
                return;
            }
            if (campaign != null && TestShortcuts()) return;
            if (view == View.Settings && Input.GetKeyDown(KeyCode.Escape)) { LeaveOptions(); return; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                switch (view)
                {
                    case View.Crawl: cursor(View.Pause); break;
                    case View.Pause:
                        if (confirmAbandon) SetAbandon(false);
                        else cursor(View.Crawl);
                        break;
                    case View.About: cursor(informationReturn); break;
                    case View.Licenses: BackFromLicense(); break;
                    case View.Archive: cursor(returnView); break;
                    case View.Evidence: LeaveClue(); break;
                    case View.ServiceStarts: cursor(returnView); break;
                    case View.Ending: cursor(View.Menu); break;
                }
            }
            if (view == View.Crawl) TickCrawl(Time.deltaTime);
            else if (view == View.TestRoom)
            {
                player.Update(Time.deltaTime, sensitivity, false, audioBed, reducedMotion);
                if (currentTrial == Trial.GhostMotion) TickGhostPreview(Time.deltaTime);
            }
            if (!AudioListener.pause) audioBed.Tick(Time.deltaTime, run.FanRunning, scare);
            if (view != View.Pause && !AudioListener.pause) world.UpdateFan(run.FanRunning, Time.deltaTime);
        }

        private bool pendingPauseFrame;
        private void LateUpdate()
        {
            if (player != null)
            {
                if (view == View.Menu) PrepareHomeArt();
                if (view == View.Settings && settingsPage is SettingsPage.Display or SettingsPage.Input or SettingsPage.Accessibility)
                    PrepareStylePreview();
                if (pendingPauseFrame)
                {
                    pendingPauseFrame = false;
                    if (view is View.Settings or View.Pause) SnapshotPause(true);
                }
            }
            if (automated || player == null || view is not (View.Crawl or View.TestRoom)) return;
            Vector3 eye = player.Camera.transform.position;
            world.StreamDucts(eye, performanceMode);
            player.Filter.Adapt(Time.unscaledDeltaTime, fpsCap == 30 ? 30 : FrameLimit);
        }

        private void TickCrawl(float dt)
        {
            if (ending >= 0)
            {
                AnimateEnding(dt);
                return;
            }
            if (openingMotion != OpeningMotion.None)
            {
                lighting.Tick(dt, player.Transform.position, player.Transform.position, FixtureFlashing, audioBed, allowBurst: false);
                TickOpening(dt, Input.GetKeyDown(KeyCode.Space));
                return;
            }
            elapsed += dt;
            TickMotor(dt);
            TickNotifications(dt);
            scare = Mathf.MoveTowards(scare, 0, dt * .31f);
            player.Filter.Stress = Mathf.Max(scare, activePursuit ? .28f : 0);
            if (pendingEnding >= 0)
            {
                TickFinale(dt);
                TickPlaytest(dt);
                return;
            }
            bool surveyControls = UpdateSurveyView();
            if(!surveyControls && Input.GetKeyDown(KeyCode.E) && CanInspectClue())
            {
                InspectClue();
                return;
            }
            position = layout.Nearest(player.Transform.position);
            Survey();
            if (!surveyControls && Input.GetKeyDown(KeyCode.Q))
            {
                if (hiding) hiding = false;
                else if (world.Niches.TryGetValue(position, out Transform niche) &&
                    Vector3.Distance(player.Transform.position, niche.position) < .97f)
                {
                    hiding = true;
                    baffleVisits++;
                    RememberBaffle(position);
                    Note("Inside the baffle. Stay quiet.");
                }
                else Note("Find a blue-lit baffle to hide.");
            }
            if (fanPull)
            {
                TickFanBadge(dt);
                TickFanPull(dt);
                return;
            }
            Vector3 beforeMove = player.Transform.position;
            player.Update(dt, sensitivity, hiding || haunt == Haunt.Grab && hauntTime < .89f,
                audioBed, reducedMotion, surveyControls, dragEncounter: haunt == Haunt.Drag);
            lighting.Tick(dt, beforeMove, player.Transform.position, FixtureFlashing, audioBed, !surveyControls && !blackoutActive);
            TickSurvival(dt, beforeMove);
            if (ending >= 0) return;
            TickOrdeals(dt, beforeMove);
            TickHaunts(dt);
            if (ending >= 0) return;
            TickNavigation(dt);
            TickHorror(dt);
            TickReplayEncounters(dt);
            TickImprovements(dt);
            traveled += Vector3.Distance(lastPosition, player.Transform.position);
            lastPosition = player.Transform.position;
            if (player.Climbing)
            {
                action = default;
                useTime = 0;
                resumeHold=false;
            }
            else if(!surveyControls) NearbyConsole(dt);
            if (pendingEnding >= 0 || ending >= 0) return;
            if (ordeal != Ordeal.None)
            {
                TickPlaytest(dt);
                return;
            }
            if (haunt == Haunt.None && !openingTrail) Events(dt);
            if (run.Enrolled && (ghost.Root.gameObject.activeSelf || haunt == Haunt.None && !openingTrail) && (campaign == null || currentTrial == Trial.Opening || currentTrial == Trial.GhostCross || crossingOverride >= 0))
                TickApparitions(dt);
            if (activePursuit || haunt == Haunt.None && !openingTrail) CreatureTick(dt);
            TickPlaytest(dt);
            if (run.Gate && player.Transform.position.z >= layout[Point.Fan].Position.z - 3.25f &&
                Mathf.Abs(player.Transform.position.x) < DuctWorld.Half)
            {
                fanPull = true;
                CloseSurveyMap();
                audioBed.SetDuctLoop(null, Vector3.zero, 0);
                creature.Root.gameObject.SetActive(false);
                activePursuit = false;
                audioBed.FollowWithSteps(false, Vector3.zero);
                ResetListening();
            }
        }

        private void TickMotor(float dt)
        {
            if (run.Enrolled) run.TrialTime += dt;
            if (run.FanRunning && !wasFan)
            {
                wasFan = true;
                audioBed.At("metal0", player.Transform.position + Vector3.up * .5f, .70f);
                Note("Automatic extraction online. Purge lane enabled.");
                scare = Mathf.Max(.35f, scare);
            }
        }

        private void Survey()
        {
            Vector3 at = player.Transform.position;
            surveyed.Add(layout.NearestEdge(at));
            if (position == Point.Hatch && firstRouteTime > 0 && !run.Key && !foundHatchAgain &&
                Vector3.Distance(at, layout[Point.Hatch].Position) < 3.4f)
            {
                foundHatchAgain = true;
                Note("The ladder is locked up above the drop. Its key is marked R08.");
            }
            if (Vector3.Distance(at, layout[position].Position) >= 3.4f || !visited.Add(position)) return;
            if (!run.Enrolled) return;
            switch (position)
            {
                case Point.Junction:
                    Jot("Four paths. Search Return, Intake, Exhaust or the service branches.");
                    if (firstRouteTime == 0) firstRouteTime = elapsed;
                    break;
                case Point.Sump:
                case Point.Recorder:
                case Point.Wash:
                    audioBed.At("outside", at + Vector3.up, .45f);
                    break;
            }
        }

        private void NearbyConsole(float dt) => AdvanceStation(dt, Input.GetKey(KeyCode.E), Input.GetKeyDown(KeyCode.E));

        private void AdvanceStation(float dt, bool held, bool pressed)
        {
            Point nearest = layout.Nearest(player.Transform.position);
            if (nearest != interactionPoint)
            {
                interactionPoint = nearest;
                resumeHold = false;
                useTime = 0;
            }
            action = !hiding && !blackoutActive && Vector3.Distance(player.Transform.position, layout[nearest].Position) < 1.55f
                ? Stations.At(nearest, run) : default;
            if (resumeHold)
            {
                if (action.Verb!=null && useTime>0 && !held) return;
                resumeHold=false;
            }
            if (!held || action.Verb == null)
            {
                if (action.Blocked != null && pressed) WritePlaytest("blocked_station", action.Blocked);
                useTime = 0;
                return;
            }
            if (useTime < 0 || (useTime == 0 && !pressed)) return;
            useTime += dt;
            if (useTime < action.Hold) return;
            useTime = -1;
            Operate(nearest);
        }

        private void Operate(Point point)
        {
            if (Stations.At(point, run).Verb == null) return;
            audioBed.Switch();
            switch (point)
            {
                case Point.Hatch: BeginFinale(0); break;
                case Point.Relay:
                    run.SilentRoute = !run.SilentRoute;
                    if (run.SilentRoute)
                    {
                        Jot(run.ContestantTag ? "Unmarked route selected. Hold E to inspect the dead end at R04." : "Unmarked route selected. Read the tag at R07, then hold E at R04.");
                    }
                    else Jot(run.Ledger ? "Marked route selected. Inspect the mirror at R06." :
                        "Marked route selected. Read the ledger at R05 before inspecting the mirror at R06.");
                    break;
                case Point.DeadChannel: Finish(1); break;
                case Point.Ledger:
                    run.Ledger = true;
                    CollectClue(Clue.Ledger);
                    Jot("R05 gate code and crossed-out names recorded. Check R06, R08, X03 or X09.");
                    break;
                case Point.Booth: Finish(2); break;
                case Point.Sump:
                    run.ContestantTag = true;
                    Jot("Contestant tag recorded. Choose the unmarked route at R03 and hold E to inspect R04.");
                    break;
                case Point.Tray:
                    run.Key = true;
                    Jot("Ladder key recovered. Return to A00.");
                    break;
                case Point.Backup: StartBlackout(); break;
                case Point.Aerial: BeginFinale(6); break;
                case Point.Bypass:
                    run.ExitArrow = true;
                    Jot("The exit arrow points to I06.");
                    break;
                case Point.Shunt: Finish(7); break;
                case Point.Tape:
                    run.Tape = true;
                    CollectClue(Clue.Tape);
                    if (run.Tag) CollectClue(Clue.BadgeMatch);
                    Jot("Record 04 recovered. Read it at I07 or compare it at X09.");
                    break;
                case Point.Recorder: BeginFinale(8); break;
                case Point.Tag:
                    run.Tag = true;
                    CollectClue(Clue.Badge);
                    if (run.Tape) CollectClue(Clue.BadgeMatch);
                    Jot("The badge reads 04. Compare it with the records at X09.");
                    break;
                case Point.Relief: BeginFinale(4); break;
                case Point.Damper:
                    StartPurgeTrial();
                    Jot("Wait before the final 5 m. Crawl to the X08 shelter during a lull.");
                    break;
                case Point.Interlock:
                    run.Gate = true;
                    world.SetGate(true);
                    Jot("Final gate open. The passage leads into the extraction shaft.");
                    break;
                case Point.Audit: BeginFinale(11); break;
                case Point.Isolation:
                    run.ColdEntered = true;
                    coldTime = coldMovement = 0;
                    Jot("Head toward S04. Crawl on GO and stop on HOLD.");
                    break;
                case Point.Valve:
                    run.CondensateMark = true;
                    Jot("Follow the first shelter mark to S11.");
                    break;
                case Point.Drain:
                    run.ShelterMark = true;
                    Jot("Stay quiet at S06. Hold E for eight seconds.");
                    break;
                case Point.Pocket: Finish(10); break;
            }
        }

        private void Events(float dt)
        {
            if (ending >= 0 || !run.Enrolled) return;
            eventTime -= dt;
            if (eventTime > 0) return;
            eventTime = Random.Range(17, 33);
            if (activePursuit || hiding) return;
            Vector3 ahead = InSameCorridor(8, false);
            Vector3 source = ahead == Vector3.zero ? player.Transform.position - player.Transform.forward * 3.2f : ahead;
            source += Vector3.up * .61f;
            string sample = Random.value < .3f ? "outside" : "metal" + Random.Range(0, 4);
            audioBed.At(sample, source, .52f);
        }

        private Vector3 InSameCorridor(float distance, bool rear)
        {
            DuctEdge edge = layout.NearestEdge(player.Transform.position);
            Vector3 a = layout[edge.A].Position;
            Vector3 vector = layout[edge.B].Position - a;
            if (vector.y != 0) return Vector3.zero;
            Vector3 unit = vector.normalized;
            float along = Vector3.Dot(player.Transform.position - a, unit);
            int sign = Vector3.Dot(player.Transform.forward, unit) < 0 ? -1 : 1;
            float next = along + distance * sign * (rear ? -1 : 1);
            if (next < Mathf.Max(1, layout.PortInset(edge.A)) ||
                next > vector.magnitude - Mathf.Max(1, layout.PortInset(edge.B))) return Vector3.zero;
            return a + unit * next;
        }

        private void CreatureTick(float dt)
        {
            if (ending >= 0 || !run.Enrolled || run.Gate || (!activePursuit && traveled < 80)) return;
            if (!activePursuit)
            {
                encounterTime -= dt;
                if (encounterTime > 0 || hiding) return;
                Vector3 spawn = InSameCorridor(13.6f, true);
                if (spawn == Vector3.zero) return;
                StartPursuit(spawn);
            }
            unsafeTime += dt;
            Vector3 before = creature.Root.position;
            Vector3 playerPosition = player.Transform.position;
            float range = Vector3.Distance(before, playerPosition);
            Vector3 hunter = layout.ToRoute(before);
            Vector3 destinationAt = MimicDestination(playerPosition);
            bool followingDecoy = destinationAt != playerPosition;
            Vector3 target = layout.ToRoute(destinationAt);
            DuctEdge foeEdge = layout.NearestEdge(hunter);
            DuctEdge targetEdge = layout.NearestEdge(target);
            bool same = foeEdge.A == targetEdge.A && foeEdge.B == targetEdge.B;
            if (followingDecoy != mimicFollowingDecoy)
            {
                mimicFollowingDecoy = followingDecoy;
                float viaA = Vector3.Distance(hunter, layout[foeEdge.A].Position) + layout.Distance(foeEdge.A, layout.Nearest(target));
                float viaB = Vector3.Distance(hunter, layout[foeEdge.B].Position) + layout.Distance(foeEdge.B, layout.Nearest(target));
                creatureGoal = viaA < viaB ? foeEdge.A : foeEdge.B;
            }
            MimicChecksBaffle(dt, range, same);
            if (hiding || (!lighting.IsLit(playerPosition) && !player.Moving && Input.GetKey(KeyCode.Space)))
                quietTime += dt;
            else quietTime = Mathf.MoveTowards(quietTime, 0, dt * 2);
            if (quietTime > 3.1f && range > .85f || unsafeTime > 29)
            {
                creature.Root.gameObject.SetActive(false);
                activePursuit = false;
                encounterTime = nightmare ? Random.Range(27, 49) : Random.Range(61, 94);
                if (quietTime > 3.1f)
                {
                    Note("The scraping moves away.");
                    if (campaign == null && hiding) falseRelief = true;
                }
                return;
            }
            if (same && !followingDecoy && MimicWaitsAtLight(dt, before, range)) return;
            Vector3 destination = target;
            if (same)
            {
                Vector3 corridor = layout[foeEdge.B].Position - layout[foeEdge.A].Position;
                creatureGoal = Vector3.Dot(corridor, target - hunter) > 0 ? foeEdge.B : foeEdge.A;
                if (baffleLoop > 1.95f && hiding)
                    destination = layout[creatureGoal == foeEdge.B ? foeEdge.A : foeEdge.B].Position;
            }
            else
            {
                destination = layout[creatureGoal].Position;
                if (Vector3.Distance(hunter, destination) < .006f)
                {
                    hunter = destination;
                    if (creatureGoal == targetEdge.A || creatureGoal == targetEdge.B)
                    {
                        creatureGoal = creatureGoal == targetEdge.A ? targetEdge.B : targetEdge.A;
                        destination = target;
                    }
                    else
                    {
                        creatureGoal = layout.NextStep(creatureGoal, layout.Nearest(target), false);
                        destination = layout[creatureGoal].Position;
                    }
                }
            }
            float speed = hiding ? .72f : !lighting.IsLit(playerPosition) && !player.Moving ? .88f : 1.63f;
            if (unsafeTime < 3.3f) speed *= .4f;
            if (temperament == Temperament.Sprinter && unsafeTime > 3.3f) speed *= 1.14f;
            if (nightmare) speed *= 1.12f;
            Vector3 step = Vector3.MoveTowards(hunter, destination, speed * dt);
            creature.Root.position = layout.FromRoute(step);
            float clearance = world.NearTightSection(creature.Root.position, 2.05f) ? MimicActor.LowClearanceScale : 1;
            creature.Root.localScale = new Vector3(1, Mathf.MoveTowards(creature.Root.localScale.y, clearance, dt * 2.7f), 1);
            Vector3 motion = creature.Root.position - before;
            if (motion.sqrMagnitude > .00001f)
            {
                Vector3 guide = Vector3.up;
                float slope = Mathf.Abs(motion.normalized.y);
                if (slope > .70f)
                {
                    Point junction = layout.Nearest(step);
                    if (layout.RiserBends.TryGetValue(junction, out DuctBend bend))
                    {
                        Vector3 heading = bend.Inward.y > .5f ? bend.Outward : bend.Inward;
                        guide = Vector3.Slerp(Vector3.up, -heading, Mathf.InverseLerp(.70f, .99f, slope));
                    }
                }
                creature.Root.rotation = Quaternion.Slerp(creature.Root.rotation, Quaternion.LookRotation(motion, guide), dt * 11);
                creature.Advance(motion.magnitude, dt, range < 12);
            }
            if (!hiding && !followingDecoy && same && range < .91f)
                Finish(3);
        }

        private void TickFanPull(float dt)
        {
            float distance = layout[Point.Fan].Position.z - player.Transform.position.z;
            scare = .74f;
            player.PullIntoFan(dt, Mathf.Lerp(1.5f, 5.6f, 1 - Mathf.Clamp01(distance / 3.5f)));
            if (distance < .34f) Finish(RunStory.TrueEnding);
        }

        private void Finish(int index)
        {
            if (ending >= 0) return;
            ending = index;
            if(radioMap)CloseSurveyMap();
            if (campaign == null) StoreMemory();
            StopHaunt();
            audioBed.SetDuctLoop(null, Vector3.zero, 0);
            sceneTime = 0;
            if (campaign == null)
            {
                total += elapsed / 60;
                wasNewEnding = (unlocks & (1 << index)) == 0;
                unlocks |= 1 << index;
                endingRuns[index] = Mathf.Min(9999, endingRuns[index] + 1);
                WritePlaytest("ending", (index + 1) + " " + RunStory.Endings[index].Title);
                if (!automated && !playtestMode)
                {
                    PlayerPrefs.SetFloat(SaveKey + "minutes", total);
                    PlayerPrefs.SetInt(SaveKey + "endings", unlocks);
                    PlayerPrefs.SetString(SaveKey + "endingRuns", string.Join(",", endingRuns));
                    PlayerPrefs.Save();
                }
            }
            if (index == 3 || index == RunStory.TrueEnding)
            {
                audioBed.Sting();
                RecordPlaytestScare(index == 3 ? "mimic catch" : "fan strike");
            }
            if (index == RunStory.TrueEnding || index == 5) audioBed.Hit();
            if (index == 3) player.LookAt(creature.FacePosition);
            else creature.Root.gameObject.SetActive(false);
            ghost.Root.gameObject.SetActive(false);
            HideHorrorProps();
            audioBed.FollowWithSteps(false, Vector3.zero);
            ResetListening();
        }

        private void AnimateEnding(float dt)
        {
            float previousTime = sceneTime;
            sceneTime += dt;
            EndingSound(previousTime);
            bool impact = ending == 3 || ending == RunStory.TrueEnding || ending == 5;
            if (impact)
            {
                player.Filter.Damage = Mathf.Clamp01((1 - sceneTime) * .92f);
                player.Filter.Stress = 1 - Mathf.Clamp01(sceneTime * .6f);
                if (ending == RunStory.TrueEnding && sceneTime < .22f) player.PullIntoFan(dt, 2.3f);
            }
            else if (ending == 9) player.Filter.Cold = Mathf.Clamp01(sceneTime / 2);
            displayFade = Mathf.SmoothStep(0, 1, Mathf.Clamp01((sceneTime - (impact ? .37f : .75f)) / 1.25f));
            if (sceneTime > 2.25f) cursor(View.Ending);
        }

        private void Jot(string text)
        {
            objective = text;
            Note(text);
        }

        private void Note(string text)
        {
            notice = text;
            noticeTime = 6.5f;
        }

        private float FixtureFlashing => reducedMotion ? 0 : signalEffects;

        private void ApplyGraphicsSettings()
        {
            player.Filter.PerformanceMode = performanceMode;
            player.Camera.farClipPlane = performanceMode ? 22 : 32;
            QualitySettings.pixelLightCount = performanceMode ? 1 : 3;
        }
    }
}
