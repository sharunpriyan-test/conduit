using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private readonly Color paper = new Color(.97f, .946f, .89f);
        private readonly Color instrument = new Color(.73f, .83f, .88f);
        private readonly Color soft = new Color(.61f, .73f, .80f);
        private readonly Color fill = new Color(.039f, .067f, .088f, .94f);
        private readonly Color rule = new Color(.38f, .52f, .61f, .63f);
        private GUIStyle label, boldLabel, title;
        private float width, height;
        private Point previousJunction;
        private int previousHeading = -1;
        private string exitReadout;

        private int EndingCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < RunStory.Endings.Length; i++)
                    if ((unlocks & (1 << i)) != 0) count++;
                return count;
            }
        }

        private string lastFallback;
        private float fallbackUntil;
        private void ShowDisplayNotice()
        {
            var filter = player.Filter;
            string warning = filter.Fallback(filter.Style);
            if (lastFallback != warning)
            {
                lastFallback = warning;
                fallbackUntil = Time.unscaledTime + 5;
            }
            string message = warning != null && Time.unscaledTime < fallbackUntil ? warning :
                campaign != null && Time.unscaledTime < testStyleUntil ?
                filter.RendererName(filter.Style).ToUpperInvariant() + "  /  TEST SESSION ONLY" : null;
            if (message == null) return;
            float w = Measure(message, 22, Letter.Code) + 46;
            Rect at = R((width-w)*.5f, 68, w, 52);
            RectBox(at, new Color(.012f,.021f,.032f,.88f));
            Print(R(at.x+23,at.y,w-30,at.height), message, 22, Ice, Letter.Code);
        }

        private void OnGUI()
        {
            if (player == null || (automated && hideTestUi)) return;
            MakeStyles();
            Matrix4x4 original = GUI.matrix;
            BuildInterface();
            bool playing = view == View.Crawl && !radioMap || view == View.TestRoom;
            float scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            width = playing ? Screen.width / scale : 1920;
            height = playing ? Screen.height / scale : 1080;
            if (!playing) RectBox(R(0,0,Screen.width,Screen.height),new Color(.015f,.029f,.051f));
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * scale)/2,
                (Screen.height - height * scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));
            StartInput();
            View drawing = view;
            switch (view)
            {
                case View.Menu: Menu(); break;
                case View.Episodes:
                case View.Episode: EpisodeScreens(); break;
                case View.Crawl: HUD(); break;
                case View.Pause: Pause(); break;
                case View.Archive: Archive(); break;
                case View.Evidence: EvidenceFile(); break;
                case View.ServiceStarts: ServiceStartMenu(); break;
                case View.Settings: Settings(); break;
                case View.About: About(); break;
                case View.Licenses: Licenses(); break;
                case View.Ending: EndCard(); break;
                case View.TestRoom: TestRoomHud(); break;
                case View.TestPanel: TestPanel(); break;
            }
            if (drawing == view && Paint)
            {
                if (playing) ShowDisplayNotice();
                pointerSlot = nextPointerSlot;
                uiCount = uiOrder;
                if (uiFocus >= uiCount) uiFocus = -1;
                if (!playing && !automated && !reducedMotion && !radioMap)
                {
                    float fade = 1 - Mathf.Clamp01((Time.unscaledTime-pageBegan)/.18f);
                    if (fade > .001f) RectBox(R(0,0,width,height),new Color(.01f,.02f,.04f,fade*fade));
                }
            }
            GUI.matrix = original;
        }

        private void MakeStyles()
        {
            if (label != null) return;
            Font mono = Resources.Load<Font>("Vent/IBMPlexMono-Regular");
            Font heading = Resources.Load<Font>("Vent/BarlowCondensed-SemiBold");
            label = new GUIStyle(GUI.skin.label) { font = mono, padding = new RectOffset() };
            boldLabel = new GUIStyle(label) { fontStyle = FontStyle.Bold };
            title = new GUIStyle(label) { font = heading };
            if (controlAtlas == null) controlAtlas = Resources.Load<Texture2D>("Vent/ControlIcons");
        }

        private void HUD()
        {
            if (sceneTime != 0)
            {
                RectBox(new Rect(0, 0, width, height), new Color(.011f, .018f, .017f, displayFade));
                return;
            }
            if (radioMap)
            {
                Map();
                return;
            }
            if (Event.current.type != EventType.Repaint) return;
            if (openingMotion != OpeningMotion.None)
            {
                DrawOpening();
                return;
            }
            Dot(78,79,11,Alert);
            Print(R(97,55,224,47),"REC  /  CAM 01",21,Ice,Letter.Code);
            Sign(Mark.Timer,315,67,23,Silver);
            Print(R(352,55,144,47),Clock(elapsed),21,Ice,Letter.Code);
            Location(width-73,79);
            if(wasFan)Print(R(width-630,108,558,46),"AUTO EXTRACT / RUNNING",20,Alert,Letter.Code,TextAnchor.MiddleRight);
            Dot(width/2,height/2,7,Ice);
            if(!fanPull && pendingEnding<0)
            {
                DrawSurvivalStatus(R(width/2-544,height-310,1088,140));
                ShowAction();
            }
            if(!SurveyBlocked && !hiding && listenText!=null)DrawExitReadout();
            if(!fanPull)DrawNavigationHint();
            bool clue=!SurveyBlocked && elapsed<clueTime && clueNotification<EvidenceNames.Length;
            if(clue || noticeTime>0)
            {
                Kicker(73,121,clue?"EVIDENCE RECOVERED":notice==objective?"OBJECTIVE UPDATED":"FIELD NOTE",19);
                Paragraph(R(73,160,554,242),clue?EvidenceNames[clueNotification]:notice,26,Ice);
            }
            if(hiding)Legend(R(71,height-159,408,53),"LEAVE HIDING",ControlIcon.Q);
            else if(player.Stamina<.98f)
            {
                RectBox(R(72,height-121,181,3),Hairline);
                RectBox(R(72,height-121,181*player.Stamina,3),Silver);
            }
            if(showControlStrip && SurveyBlocked && !fanPull && pendingEnding<0)
                Print(R(71,height-93,553,42),"MAP LOCKED  /  TRIAL ACTIVE",20,Silver,Letter.Code);
            else if(showControlStrip && !SurveyBlocked && !player.Climbing)
            {
                float x=71;
                foreach(var hint in CrawlHints)
                {
                    float w=Measure(hint.Label,20,Letter.Code)+49;
                    if(campaign!=null && x+w>width-928)break;
                    Legend(R(x,height-93,w,42),hint.Label,hint.Icon,size:20,keySize:35);
                    x+=w+26;
                    if(laneHint!=null||hiding)break;
                }
            }
            if(campaign!=null && pendingEnding<0)TestFooter();
        }

        private void Prompt(string text,ControlIcon key=ControlIcon.None,float y=0)
        {
            float w=Mathf.Min(width-220,Measure(text,22,Letter.Code)+65);
            var area=R((width-w)/2,height-(y==0?219:y),w,55);
            if(key!=ControlIcon.None)Legend(area,text,key,active:true);
            else Print(area,text,23,Ice,Letter.Code,TextAnchor.MiddleCenter);
        }
        private void DrawNavigationHint()
        {
            if(pendingEnding>=0)
            {
                string finale=FinalePrompt();
                if(finale==null)return;
                if(pendingEnding==11)ControlStrip(R(width/2-535,height-168,1070,56),ArchiveChoiceHints,Ice,22,40,44,TextAnchor.MiddleCenter);
                else Prompt(finale,finaleProgress<1 && pendingEnding is 6 or 8?ControlIcon.E:ControlIcon.None);
                if(pendingEnding is 6 or 8)
                {
                    RectBox(R(width/2-196,height-153,392,3),Hairline);
                    RectBox(R(width/2-196,height-153,392*Mathf.Clamp01(finaleProgress),3),Alert);
                    string info=finaleProgress>=1?"HOLD COMPLETE":pendingEnding==8?
                        $"COPY WINDOW  /  {FinaleRemaining:0.0} s  /  FINISH TO SAVE EVIDENCE":
                        $"SLIT CLOSES IN  /  {FinaleRemaining:0.0} s";
                    Print(R(width/2-640,height-133,1280,41),info,22,FinaleRemaining<3?Alert:Ice,Letter.Code,TextAnchor.MiddleCenter);
                }
                return;
            }
            if(laneHint!=null)return;
            if(!player.Climbing && (campaign==null && run.Enrolled || ReplayPractice(ReplayTrial.LooseGrille)) &&
                (world.LooseGrillePosition-player.Transform.position).sqrMagnitude<3.5f)
            {
                if(grilleState==GrilleState.Secured)Prompt("Release secured grille",ControlIcon.E,360);
                else if(grilleState==GrilleState.Loose)ControlStrip(R(width/2-456,height-360,912,64),GrilleHints,Ice,21,39,36,TextAnchor.MiddleCenter);
                else Prompt("DECOY SET",y:360);
                return;
            }
            var (hint,icon)=NavigationHint();
            if(hint!=null)Prompt(hint,icon,360);
        }

        private (string, ControlIcon) NavigationHint()
        {
            if (listenText != null) return (listenText, ControlIcon.None);
            var nearby = ImprovementHint();
            if (nearby.Item1 != null) return nearby;
            else if (world.NearTightSection(player.Transform.position, 4.15f))
                return player.Low ? ("LOW CLEARANCE   STAY FLAT", ControlIcon.None) : ("Hold to flatten", ControlIcon.Ctrl);
            return (null, ControlIcon.None);
        }

        private void DrawExitReadout()
        {
            DuctPoint point = layout[position];
            if (point.Exits.Count < 3 || (point.Position - player.Transform.position).sqrMagnitude > 18) return;
            int heading = Mathf.RoundToInt(player.Camera.transform.eulerAngles.y / 90f) % 4;
            if (heading != previousHeading || position != previousJunction)
            {
                previousHeading = heading;
                previousJunction = position;
                Vector3 ahead = Quaternion.Euler(0, heading * 90f, 0) * Vector3.forward;
                Vector3 right = Vector3.Cross(Vector3.up, ahead);
                exitReadout = "";
                foreach (Point exit in point.Exits)
                {
                    Vector3 direction = layout.HorizontalDirection(point.Id, exit);
                    float sideways = Vector3.Dot(right, direction);
                    string bearing = sideways > .5f ? "RIGHT" : sideways < -.5f ? "LEFT" :
                        Vector3.Dot(ahead, direction) > 0 ? "AHEAD" : "BACK";
                    if (exitReadout.Length != 0) exitReadout += "   ";
                    exitReadout += bearing + " " + layout[exit].Mark.Substring(0, 3);
                }
            }
            if(listenText!=null)Print(R(73,358,940,46),exitReadout,20,Silver,Letter.Code);
        }

        private void ShowAction()
        {
            var (riser,upper)=player.NearbyRiser();
            float y=laneHint!=null||blackoutActive||coldLane||purgeLane?425:230;
            if(player.Climbing)
                ControlStrip(R(width/2-432,height-y,864,57),ClimbHints,Ice,21,37,33,TextAnchor.MiddleCenter);
            else if(riser!=null&&!hiding)Prompt(upper?"GRAB RUNGS TO DESCEND":"GRAB RUNGS TO ASCEND",ControlIcon.E,y);
            else if(action.Verb!=null)
            {
                Prompt("Hold to "+action.Verb,ControlIcon.E,y);
                if(useTime>0)
                {
                    RectBox(R(width/2-186,height-y+61,372,3),Hairline);
                    RectBox(R(width/2-186,height-y+61,372*Mathf.Clamp01(useTime/action.Hold),3),Alert);
                }
            }
            else if(CanInspectClue())Prompt("INSPECT EVIDENCE",ControlIcon.E,257);
            else if(action.Blocked!=null)
                Print(R(width/2-532,height-y,1064,78),action.Blocked,24,Silver,Letter.Body,TextAnchor.MiddleCenter,true);
        }

        private void EdgeLine(Vector2 a, Vector2 b, Color tint, float thickness = 2)
        {
            if ((b - a).sqrMagnitude < .01f) return;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(a, Quaternion.Euler(0, 0,
                Vector2.SignedAngle(Vector2.right, b - a)), Vector3.one);
            RectBox(new Rect(0, -thickness * .5f, Vector2.Distance(a, b), thickness), tint);
            GUI.matrix = previous;
        }

        private bool HasServiceStart()
        {
            for (int index = 0; index < ServiceStarts.Length; index++)
                if (ServiceStartAvailable(index)) return true;
            return false;
        }

        private void Open(View target)
        {
            if (target == View.Archive) WritePlaytest("ending_log_opened", view.ToString());
            returnView = view;
            cursor(target);
        }

        private void Text(Rect at, string content, int size, Color color, bool heading = false, bool wrap = false,
            TextAnchor align = TextAnchor.UpperLeft, bool bold = false)
        {
            GUIStyle style = heading ? title : bold ? boldLabel : label;
            style.fontSize = UiSize(size);
            style.normal.textColor = color;
            style.wordWrap = wrap;
            style.alignment = align;
            GUI.Label(at, content, style);
        }

        private static void RectBox(Rect area, Color color)
        {
            if (Event.current.type != EventType.Repaint) return;
            Color before = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = before;
        }

        private static string Clock(float seconds)
        {
            int whole = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (whole / 60).ToString("00") + ":" + (whole % 60).ToString("00");
        }
    }
}
