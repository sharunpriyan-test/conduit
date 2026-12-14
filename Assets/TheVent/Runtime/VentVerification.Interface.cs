using System.Collections;
using System.IO;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void VerifyHomeMenu()
        {
            int savedUnlocks = unlocks;
            unlocks = 0;
            cursor(View.Menu);
            Check(HomeItems.Length == 4 && HomeItems[0] == (HomeItem.Episodes, "Episodes") &&
                HomeItems[1] == (HomeItem.Options, "Options") && HomeItems[2] == (HomeItem.Credits, "Credits") &&
                HomeItems[3] == (HomeItem.Quit, "Quit") && !player.Camera.enabled, "Incorrect main-menu options");
            homeSelection = HomeItem.Episodes;
            MoveHomeSelection(-1);
            Check(homeSelection == HomeItem.Quit, "Main-menu keyboard navigation did not wrap to Quit");
            MoveHomeSelection(1);
            OpenHomeItem(homeSelection);
            Check(view == View.Episodes && MenuItems.Length == 2 && MenuItems[1].Item == HomeItem.Back && MenuItems[0] == (HomeItem.Vents, "1. vents") &&
                MenuSelection == HomeItem.Vents && !player.Camera.enabled, "Episodes did not open the episode list");
            MoveHomeSelection(1);
            Check(MenuSelection == HomeItem.Back, "Cannot focus Back from Episodes");
            MoveHomeSelection(-1);
            OpenHomeItem(MenuSelection);
            Check(view == View.Episode && episodeSelection == HomeItem.NewRun, "1. vents did not open its run options");
            MoveHomeSelection(1);
            Check(episodeSelection == HomeItem.EndingLog, "Ending log did not follow New run");
            OpenHomeItem(episodeSelection);
            Check(view == View.Archive && returnView == View.Episode, "Ending log cannot return to vents");
            cursor(returnView);
            unlocks = (1 << 0) | (1 << 3) | (1 << 8) | (1 << 11);
            Check(MenuItems.Length == 3 && MenuItems[0] == (HomeItem.NewRun, "New run") &&
                MenuItems[1] == (HomeItem.EndingLog, "Ending log") && MenuItems[2] == (HomeItem.Back, "Back"),
                "Campaign progress added options to the vents page");
            MoveHomeSelection(1);
            Check(episodeSelection == HomeItem.Back, "Back did not follow Ending log");
            OpenHomeItem(MenuSelection);
            Check(view == View.Episodes && MenuSelection == HomeItem.Vents, "Back from vents did not return to the episode list");
            OpenHomeItem(HomeItem.Back);
            Check(view == View.Menu, "Back from Episodes did not return to the main menu");
            OpenHomeItem(HomeItem.Options);
            Check(view == View.Settings && returnView == View.Menu, "Options did not open Settings from the main menu");
            Check(!OptionsDirty && ValueStep(50,500)==0 && ValueStep(480,500)==-1 && ValueStep(510,500)==1,
                "Clicking a label can change a setting");
            var initial=(volume,displayStyle,largeText);
            fpsCap=fpsCap==30?60:30;
            verticalSync=!verticalSync;
            Check(TabDirty(SettingsPage.Display),"Draft display changes were not tracked");
            bool verification=automated;
            try
            {
                // Run the production focus callbacks inside the isolated test player, without saving preferences.
                automated=false;
                OnApplicationFocus(false);
                Check(Application.targetFrameRate==15,"Background pacing not applied");
                OnApplicationFocus(true);
                Check(Application.targetFrameRate==appliedFrameCap && QualitySettings.vSyncCount==(appliedVsync?1:0),
                    "Focus recovery used pending display settings");
            }
            finally {automated=verification;ApplyFramePacing(Application.isFocused);}
            volume=.19f;displayStyle=GameplayDisplay.Toggle(displayStyle);largeText=!largeText;
            PreviewMix();
            Check(Mathf.Approximately(AudioListener.volume,volume),"Audio preview failed");
            DiscardOptions();
            Check(!OptionsDirty && appliedFrameCap==fpsCap && verticalSync==appliedVsync && initial==(volume,displayStyle,largeText) && view==View.Menu,"Options discard did not restore settings");
            OpenHomeItem(HomeItem.Credits);
            Check(view == View.Licenses && licensesReturn == View.Menu && !AudioListener.pause &&
                noticeBody?.Contains("Third-party credits") == true, "Credits did not open directly from the main menu");
            cursor(licensesReturn);
            Check(view == View.Menu, "Credits did not close to the main menu");
            unlocks = (1 << RunStory.Endings.Length) - 1;
            cursor(View.Episode);
            Check(MenuItems.Length == 4 && MenuItems[1].Item == HomeItem.Nightmare, "Nightmare did not unlock at thirteen endings");
            cursor(View.Menu);
            unlocks = savedUnlocks;
            Debug.Log("VENT MAIN MENU VERIFIED | Episodes, Options, Credits, Quit | vents shows New run, Ending log and Back");
        }

        private void CaptureEndingLocations(string folder)
        {
            Begin(true,announce:false);
            player.Filter.Style = DisplayStyle.PixelArt;
            foreach(var point in new[]{Point.Recorder,Point.Booth,Point.Aerial,Point.Relief,Point.Audit,Point.Ledger,Point.Tape,Point.Tag,Point.Isolation,Point.Pocket,Point.Interlock,Point.Damper})
            {
                var (at,normal)=world.ReplayStation(point);
                Vector3 approach=layout.HorizontalDirection(point,layout[point].Exits[0]);
                player.Filter.Cold=point==Point.Isolation?.90f:0;
                for(int i=0;i<4;i++)
                {
                    TestPosition(at+approach*(i==0?.55f:i==1?1.45f:i==2?.12f:2.4f),-approach);
                    if(i!=3)player.LookAt(at-normal*.58f+approach*(i==2?.35f:.20f)+Vector3.up*.47f);
                    CaptureWorld(folder,"location-"+point+"-"+i);
                }
            }
            player.Filter.Cold=0;
        }

        private IEnumerator CaptureInterfacePages(string folder)
        {
            Directory.CreateDirectory(folder);
            VerifyHomeMenu();
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vent-location-stills")>=0)
            {
                CaptureEndingLocations(folder);
                Debug.Log("VENT LOCATION STILLS COMPLETE");
                Application.Quit(0);
                yield break;
            }
            unlocks = 0;
            homeSelection = HomeItem.Episodes;
            yield return FrameCapture(folder, "01-home-fresh");
            OpenHomeItem(HomeItem.Episodes);
            yield return FrameCapture(folder, "02-episodes");
            OpenHomeItem(HomeItem.Vents);
            yield return FrameCapture(folder, "02-vents-fresh");
            unlocks = (1 << 0) | (1 << 3) | (1 << 8) | (1 << 11);
            total = 32.4f;
            yield return FrameCapture(folder, "02-vents-progress");
            int savedProgress=unlocks;
            unlocks=(1<<RunStory.Endings.Length)-1;
            episodeSelection=HomeItem.Nightmare;
            yield return FrameCapture(folder, "02-nightmare");
            episodeSelection=HomeItem.NewRun;
            unlocks=savedProgress;
            OpenHomeItem(HomeItem.Back);
            OpenHomeItem(HomeItem.Back);
            MoveHomeSelection(1);
            Check(homeSelection == HomeItem.Options, "Home selection did not advance to Options");
            yield return FrameCapture(folder, "02-home-progress");
            OpenHomeItem(homeSelection);
            foreach (SettingsPage page in System.Enum.GetValues(typeof(SettingsPage)))
            {
                SelectPage(page);
                yield return FrameCapture(folder, "03-settings-" + page);
            }
            SelectPage(SettingsPage.Display);
            displayStyle=GameplayDisplay.Toggle(displayStyle);
            Check(displayStyle==DisplayStyle.Ascii && TabDirty(SettingsPage.Display),"ASCII setting was not selectable");
            yield return FrameCapture(folder,"03-ascii-option");
            displayStyle=GameplayDisplay.Toggle(displayStyle);
            Check(displayStyle==DisplayStyle.PixelArt && !TabDirty(SettingsPage.Display),"Display did not return to Pixel Art");
            SelectPage(SettingsPage.Accessibility);
            reducedMotion=true;largeText=true;optionFocus=2;
            yield return FrameCapture(folder,"03-larger-type");
            optionFocus=4;
            yield return FrameCapture(folder,"03-hud-example");
            SelectPage(SettingsPage.Input);
            float previousFov=fieldOfView;
            fieldOfView=75;
            yield return FrameCapture(folder,"03-wide-fov");
            fieldOfView=previousFov;
            largeText=false;reducedMotion=false;
            SelectPage(SettingsPage.Controls);
            SelectControlGroup(1);
            yield return FrameCapture(folder,"03-settings-survival");
            SelectControlGroup(2);
            yield return FrameCapture(folder, "03-settings-map-controls");
            optionFocus=5;
            yield return FrameCapture(folder,"03-pencil");
            SelectControlGroup(3);
            yield return FrameCapture(folder, "03-settings-test");
            OpenAbout();
            yield return FrameCapture(folder, "04-about");
            OpenLicenses();
            yield return FrameCapture(folder, "05-credits");
            creditsOverview=false;
            SelectNotice(2);
            yield return FrameCapture(folder, "06-font-license");
            cursor(View.Menu);
            Open(View.Archive);
            archiveSelection = 0;
            yield return FrameCapture(folder, "07-ending-log");
            archiveSelection=1;
            yield return FrameCapture(folder,"07-locked");
            archiveSelection=11;
            evidenceFlags=ClueBit(Clue.Cut)|ClueBit(Clue.Sent);
            yield return FrameCapture(folder,"07-both-records");
            evidenceFlags=39;reviewClue=3;
            cursor(View.Evidence);
            yield return FrameCapture(folder, "08-evidence");
            cursor(View.Menu);
            Open(View.ServiceStarts);
            branchIndex=1;
            yield return FrameCapture(folder, "09-shortcuts");

            OpenHomeItem(HomeItem.Episodes);
            OpenHomeItem(HomeItem.Vents);
            OpenHomeItem(HomeItem.NewRun);
            Check(view == View.Crawl && openingMotion == OpeningMotion.Waking, "The episode could not start a new run");
            Check(player.Filter.Style==DisplayStyle.PixelArt, "New run is not using Pixel Art");
            TickOpening(.05f,true);
            Check(run.Enrolled && noticeTime>0 && notice==objective && objective.Contains("A03"),"Opening lost its objective");
            yield return FrameCapture(folder, "10-objective");
            TestPosition(layout[Point.Junction].Position, Vector3.forward);
            elapsed=41;
            noticeTime=0;
            yield return FrameCapture(folder, "10-pixel-art");
            Check(player.Filter.ActiveStyle == DisplayStyle.PixelArt, "Pixel Art failed to reach the HUD");
            player.Filter.Style = GameplayDisplay.Toggle(player.Filter.Style);
            yield return FrameCapture(folder, "11-ascii");
            Check(player.Filter.IsAscii, "Switching to ASCII failed");
            cursor(View.Pause);
            yield return FrameCapture(folder, "12-ascii-pause");
            cursor(View.Crawl);
            largeText=true;
            hiding=true;
            yield return FrameCapture(folder,"11-hiding");
            hiding=false;
            largeText=false;
            player.Filter.Style = GameplayDisplay.Toggle(player.Filter.Style);
            Check(player.Filter.Style == DisplayStyle.PixelArt, "Switching back from ASCII failed");
            evidenceFlags=0;
            TestPosition(layout[Point.Ledger].Position, Vector3.forward);
            Operate(Point.Ledger);
            Check(HasClue(Clue.Ledger) && clueNotification==(int)Clue.Ledger,"Reading the ledger did not produce a clue");
            yield return FrameCapture(folder, "11-evidence");
            Check(CanInspectClue(),"Clue prompt unavailable");
            InspectClue();
            Check(view==View.Evidence && AudioListener.pause && reviewClue==(int)Clue.Ledger,
                "Quick inspection did not open the collected entry");
            Check(!CanLaunchReplay(0),"Quick clue allows replacing the active run");
            yield return FrameCapture(folder,"08-inspect");
            LeaveClue();
            Check(view==View.Crawl && !AudioListener.pause,"Inspection did not return to the crawl");
            run.Tag=true;
            TestPosition(layout[Point.Tape].Position,Vector3.forward);
            AdvanceStation(3,true,true);
            AdvanceStation(.05f,false,false);
            Check(clueNotification==(int)Clue.Tape && pendingClues.Count==1 && CanInspectClue(),"First paired clue overwritten");
            InspectClue();LeaveClue();
            TickNotifications(.016f);
            Check(clueNotification==(int)Clue.BadgeMatch && CanInspectClue(),"Second paired clue unavailable");
            InspectClue();LeaveClue();
            TestPosition(layout[Point.Junction].Position,Vector3.forward);
            Survey();
            TickListening(true,1f);
            yield return FrameCapture(folder,"11-listening");
            ResetListening();
            cursor(View.Pause);
            Open(View.Archive);
            Check(!CanLaunchReplay(0),"Paused run can be overwritten by replay");
            yield return FrameCapture(folder,"07-paused-log");
            cursor(View.Pause);
            yield return FrameCapture(folder, "12-pause");
            SetAbandon(true);
            yield return FrameCapture(folder, "13-confirm");
            KeepPlaying();
            Check(view==View.Crawl && !confirmAbandon && !AudioListener.pause,"Keep playing did not resume the run");
            TestPosition(layout[Point.Hatch].Position+Vector3.forward*3,Vector3.forward);
            StartHaunt(Haunt.Ceiling,player.Transform.position,Vector3.forward);
            MoveHaunt(.91f);
            yield return null;
            yield return null;
            cursor(View.Pause);
            pauseItem=1;
            yield return FrameCapture(folder, "12-encounter");
            cursor(View.Crawl);
            StopHaunt();
            run.ShelterMark=true;
            TestPosition(layout[Point.Pocket].Position,Vector3.forward);
            AdvanceStation(4,true,true);
            yield return null;
            yield return null;
            cursor(View.Pause);
            Check(resumeHold && useTime==4,"Station hold lost on pause");
            yield return FrameCapture(folder,"12-station");
            cursor(View.Crawl);
            AdvanceStation(.05f,false,false);
            Check(useTime==4,"Station hold lost on resume");
            AdvanceStation(.5f,true,true);
            Check(useTime==4.5f,"Station hold failed to continue");
            OpenSurveyMap();
            Check(radioMap && resumeHold,"Survey did not suspend station hold");
            CloseSurveyMap();
            AdvanceStation(.1f,false,false);
            Check(useTime==4.5f,"Survey lost station hold");
            var (atBackup,backupNormal)=world.ReplayStation(Point.Backup);
            TestPosition(atBackup,-backupNormal);
            noticeTime=0;
            AdvanceStation(.05f,false,false);
            Check(useTime==0,"Station hold survived leaving the station");
            Check(action.Verb?.Contains("6 s")==true,"Blackout omitted its pre-start warning");
            yield return FrameCapture(folder,"11-before-blackout");
            StartBlackout();
            OpenSurveyMap();
            Check(SurveyBlocked && !radioMap && action.Verb==null,"Blackout offered an invalid action");
            yield return FrameCapture(folder,"11-blackout");
            TickBlackout(BlackoutDuration+.1f,player.Transform.position);
            Check(run.BlackoutCleared && !SurveyBlocked,"Map stayed locked after Blackout");
            StartLane(Ordeal.Flood);
            Check(SurveyBlocked,"Flood allowed map");
            TestPosition(laneStart,laneAxis);
            TickOrdeals(15,player.Transform.position);
            noticeTime=0;
            yield return FrameCapture(folder, "11-flood");
            cursor(View.Pause);
            Check(TrialObjective?.Contains("V03")==true,"Flood pause lost active objective");
            yield return FrameCapture(folder,"12-flood-pause");
            cursor(View.Crawl);
            Check(WeightDirection(Vector3.forward,-1,Vector3.forward).EndsWith("LEFT") &&
                  WeightDirection(Vector3.forward,-1,Vector3.back).EndsWith("RIGHT") &&
                  WeightDirection(Vector3.forward,-1,Vector3.left).EndsWith("FORWARD"),"Weight support cue did not track view");
            nightmare=true;
            PrepareSurveyCapture();
            Check(!nightmare,"Junction start retained Nightmare");
            SetSurveyPencil(true);
            yield return FrameCapture(folder, "14-floor-plan");
            var riser=layout.Risers[1];
            player.Warp(riser.At(riser.Length*.5f), 0);
            position=riser.Low;
            SetSurveyPencil(false);
            var shaft=surveyView.Route(new DuctEdge(riser.Low,riser.High));
            var approach=surveyView.Route(new DuctEdge(Point.East,riser.Low));
            surveyPencil.Plot(approach,0,15);
            surveyPencil.Plot(approach,approach.Points.Length-1,15);
            surveyPencil.Lift();
            surveyPencil.Plot(shaft,0,15);
            surveyPencil.Plot(shaft,(shaft.Points.Length-1)*.5f,15);
            surveyPencil.Lift();
            ShowCutaway();
            yield return FrameCapture(folder, "15-cutaway");
            Rect mapArea=R(581,231,1210,580);
            surveyPan=surveyView.ScreenOffset(new Vector2(-724,0),mapArea);
            activePursuit=true;
            yield return FrameCapture(folder,"15-pursuit");
            Check(!mapArea.Contains(surveyView.Project(player.Transform.position,mapArea)),"Pursuit test failed to pan past player");
            CenterSurvey();
            activePursuit=false;
            CloseSurveyMap();
            ending=0;
            wasNewEnding=true;
            cursor(View.Ending);
            yield return FrameCapture(folder,"16-taken-back");
            ending = RunStory.TrueEnding;
            cursor(View.Ending);
            yield return FrameCapture(folder, "16-ending");
            for(int i=1;i<RunStory.Endings.Length-1;i++)
            {
                ending=i;
                yield return FrameCapture(folder,"16-report-"+(i+1).ToString("00"));
            }
            Begin(true,false,endingReplay:12);
            var (gateAt,gateNormal)=world.ReplayStation(Point.Interlock);
            TestPosition(gateAt,-gateNormal);
            AdvanceStation(.05f,false,false);
            yield return FrameCapture(folder,"11-gate-access");
            Check(!run.Gate && objective.Contains("Hold E at X03"),"Replay sent player through a closed gate");
            Begin(true,false);
            BeginFinale(8);
            AdvanceFinale(CopyLimit+.1f,false,false,false);
            Check(ending==8 && resultClue<0 && !HasClue(Clue.Statement),"Timed-out copy awarded evidence");
            Begin(true,false);
            run.SilentRoute=true;
            Operate(Point.Relay);
            Check(objective.Contains("R05"),"Missing ledger prerequisite");
            evidenceFlags=0;
            var (atReader,readerNormal)=world.ReplayStation(Point.Recorder);
            TestPosition(atReader,-readerNormal);
            run.Tape=true;
            AdvanceStation(2.4f,true,true);
            Check(position==Point.Recorder && pendingEnding==8,"Reading bay did not start copy");
            AdvanceFinale(1,false,false,false);
            yield return FrameCapture(folder,"11-copy-clock");
            AdvanceFinale(2,true,false,false);
            Check(ending==8 && resultClue==(int)Clue.Statement,"Result lost its evidence");
            cursor(View.Pause);
            Check(view==View.Crawl,"Abandon available after recorded ending");
            cursor(View.Ending);
            yield return FrameCapture(folder,"16-new-evidence");
            OpenResultClue();
            Check(view==View.Evidence && reviewClue==(int)Clue.Statement,"Wrong result clue");
            yield return FrameCapture(folder,"08-result-clue");
            LeaveClue();
            Check(view==View.Ending && ending==8,"Clue did not return to result");
            Begin(true,false);
            var (atArchive,archiveNormal)=world.ReplayStation(Point.Audit);
            Check(Vector3.Distance(world.Niches[Point.Audit].position,atArchive)<.97f,"Archive baffle out of reach");
            TestPosition(atArchive,-archiveNormal);
            run.Ledger=run.Tape=run.Tag=true;
            AdvanceStation(3.2f,true,true);
            Check(position==Point.Audit && pendingEnding==11,"Archive station did not start decision");
            yield return FrameCapture(folder,"11-archive-choice");
            AdvanceFinale(.01f,false,true,false);
            Check(ending==11 && resultClue==(int)Clue.Cut,"First Archive keypress ignored");
            Debug.Log("VENT UI REGRESSION VERIFIED | audio and discard, live replay guard, ledger, queued evidence, Keep playing, partial station hold, trial map lock, Standard restart");

            cursor(View.Menu);
            OpenTestSession();
            testSession.testTab = TestTab.Endings;
            Check(testSession.HideTestEndings,"Practice revealed unrecovered endings");
            yield return FrameCapture(folder,"17-spoilers");
            testSession.testTab=TestTab.Encounters;
            testSession.trialIndex=System.Array.FindIndex(EncounterTrials, item=>item.trial==Trial.FanStrike);
            Check(!testSession.StartSelectedTrial() && testSession.NeedsReveal(Trial.FanStrike,0) &&
                testSession.NeedsReveal(Trial.Replay,(int)ReplayTrial.Warning) &&
                !testSession.NeedsReveal(Trial.Replay,(int)ReplayTrial.Archive),"Spoiler guard bypassed");
            yield return FrameCapture(folder,"17-guarded-test");
            testSession.revealTestEndings=true;
            Check(!testSession.NeedsReveal(Trial.FanStrike,0),"Spoiler consent did not apply to alternate tests");
            testSession.revealTestEndings=false;
            foreach (var tab in new[] { TestTab.Encounters, TestTab.Horror, TestTab.Replay, TestTab.Ordeals })
            {
                testSession.testTab = tab;
                testSession.trialIndex = 0;
                yield return FrameCapture(folder, "17-" + tab);
            }
            testSession.testTab = TestTab.EncountersPlus;
            testSession.trialIndex=2;
            yield return FrameCapture(folder, "17-test-console");
            testSession.testTab=TestTab.Practice;
            testSession.trialIndex=7;
            yield return FrameCapture(folder,"17-practice");
            Check(testSession.StartSelectedTrial() && testSession.currentTrial==Trial.Practice && testSession.trialVariant==7,"F1 started the wrong test");
            testSession.OpenTestPanel();
            testSession.testTab = TestTab.Ghost;
            yield return FrameCapture(folder, "18-ghost-picker");
            testSession.uiFocus=testSession.MotionFirst+testSession.motionMatches-1;
            testSession.largeText=true;
            yield return FrameCapture(folder,"18-ghost-last");
            Check(testSession.motionScroll.y>0 && testSession.motionMatches==testSession.adaMotion.Clips.Length,"Last motion inaccessible");
            testSession.largeText=false;
            Debug.Log("VENT 0.2.13 VERIFIED | focus callbacks, draft restore, trials, archive first frame, station map hold, evidence return, spoiler guard, F1 and ghost list");
            testSession.StartTrial(Trial.GhostMotion, 0);
            yield return FrameCapture(folder, "19-ghost-preview");
            CloseTestSession();
            Debug.Log("VENT UI CAPTURES COMPLETE");
            Application.Quit(0);
        }
    }
}
