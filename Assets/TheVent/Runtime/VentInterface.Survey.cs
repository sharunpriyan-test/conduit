using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum SurveyDrag { None, Pan, Orbit, Ink }

        private DuctSurveyMap surveyView;
        private const float SurveyDefaultYaw = 32, SurveyDefaultPitch = 48, SurveyPlanYaw = 0;
        private float surveyYaw = SurveyDefaultYaw, surveyPitch = SurveyDefaultPitch, surveyZoom = 1;
        private float displayedSurveyYaw = SurveyDefaultYaw, displayedSurveyPitch = SurveyDefaultPitch;
        private int surveyCameraFrame = -1;
        private Vector3 surveyPan;
        private Vector2 surveyLastPointer;
        private bool surveyPencilMode, surveyTop = true, surveyCentered;
        private SurveyDrag surveyDrag;
        private int surveyDragButton;
        private readonly SurveyPencil surveyPencil = new();
        private readonly List<Rect> surveyLabels = new(64);
        private Texture2D surveyCircle, surveyDiamond;
        private static readonly Color SurveyInk=Alert;
        private static readonly Color SurveyPlayer=Ice;
        private static readonly Color SurveySheet=new Color(.037f,.073f,.12f,.93f);
        private static readonly Color SurveyPrint=Silver;
        private static readonly Color SurveyDimPrint=new Color(.53f,.83f,.87f);
        private void ResetSurveyView()
        {
            surveyTop = true;
            surveyYaw = SurveyDefaultYaw;
            surveyPitch = SurveyDefaultPitch;
            displayedSurveyYaw = surveyYaw;
            displayedSurveyPitch = surveyPitch;
            FitSurvey();
        }

        private void FitSurvey()
        {
            EndSurveyDrag();
            surveyPan = Vector3.zero;
            surveyZoom = 1;
            surveyCentered = false;
        }

        private void CenterSurvey()
        {
            EndSurveyDrag();
            surveyPan = Vector3.zero;
            surveyZoom = Mathf.Max(surveyTop || surveyView==null ? 1.65f :
                surveyView.LocalZoom(surveyYaw, surveyPitch, 1210f/580f, 5.7f), surveyZoom);
            surveyCentered = true;
        }

        private void ShowCutaway()
        {
            if(!surveyTop)return;
            surveyTop=false;
            FitSurvey();
            if(layout.RiserBends.ContainsKey(position))
            {
                surveyYaw=displayedSurveyYaw=153;
                surveyPitch=displayedSurveyPitch=16;
            }
            CenterSurvey();
        }

        private void OpenSurveyMap()
        {
            if(SurveyBlocked)return;
            pointerSlot=uiFocus=-1;uiCount=0;
            if(useTime>0 && action.Verb!=null)resumeHold=true;
            radioMap = true;
            ApplyCursor();
        }

        private void CloseSurveyMap()
        {
            radioMap = false;
            SetSurveyPencil(false);
            ApplyCursor();
        }

        private bool SurveyBlocked => blackoutActive || ordeal!=Ordeal.None || coldLane || purgeLane || fanPull || pendingEnding>=0;

        private bool UpdateSurveyView()
        {
            if (SurveyBlocked)
            {
                if(radioMap)CloseSurveyMap();
                if(!fanPull && Input.GetKeyDown(KeyCode.Tab) && noticeTime<=0)
                    Note(TrialObjective ?? "Map locked until the trial ends.");
                return false;
            }
            if (Input.GetKeyDown(KeyCode.Tab))
            {
                if (radioMap) CloseSurveyMap();
                else OpenSurveyMap();
                return true;
            }
            if (!radioMap) return false;
            if (Input.GetKeyDown(KeyCode.Home)) ResetSurveyView();
            if (Input.GetKeyDown(KeyCode.P)) SetSurveyPencil(!surveyPencilMode);
            if (Input.GetKeyDown(KeyCode.Z)) UndoSurveyStroke();
            if (surveyDrag != SurveyDrag.None && !Input.GetMouseButton(surveyDragButton) &&
                !Input.GetMouseButtonUp(surveyDragButton)) EndSurveyDrag();
            return true;
        }

        private void SetSurveyPencil(bool active)
        {
            EndSurveyDrag();
            surveyPencilMode = active;
        }

        private void UndoSurveyStroke()
        {
            EndSurveyDrag();
            surveyPencil.Undo();
        }

        private void EndSurveyDrag()
        {
            surveyDrag = SurveyDrag.None;
            surveyPencil.Lift();
        }

        private void HandleSurveyPointer(Rect canvas, Vector2 pointer)
        {
            if (surveyView?.Texture == null) return;
            Event input = Event.current;
            if (input.type == EventType.ScrollWheel && canvas.Contains(pointer))
            {
                if (surveyDrag == SurveyDrag.Ink) EndSurveyDrag();
                float zoom = Mathf.Clamp(surveyZoom * Mathf.Exp(-input.delta.y * .11f), .72f, surveyTop ? 9 : 32);
                float scaleChange = 1 - surveyZoom / zoom;
                surveyPan += surveyView.ScreenOffset(pointer - canvas.center, canvas) * scaleChange;
                surveyZoom = zoom;
                input.Use();
            }
            else if (input.type == EventType.MouseDown && canvas.Contains(pointer))
            {
                EndSurveyDrag();
                surveyLastPointer = pointer;
                surveyDragButton = input.button;
                surveyDrag = input.button switch
                {
                    0 => surveyPencilMode ? SurveyDrag.Ink : SurveyDrag.Pan,
                    1 => SurveyDrag.Orbit,
                    2 => SurveyDrag.Pan,
                    _ => SurveyDrag.None
                };
                if (surveyDrag == SurveyDrag.Ink) PlotSurveyInk(canvas, pointer);
                input.Use();
            }
            else if (input.type == EventType.MouseDrag && surveyDrag != SurveyDrag.None && input.button == surveyDragButton)
            {
                Vector2 delta = pointer - surveyLastPointer;
                if (surveyDrag == SurveyDrag.Orbit && delta.sqrMagnitude > .01f)
                {
                    if(surveyTop)
                    {
                        ShowCutaway();
                        // FitSurvey releases any previous drag. Continue the initiating right-drag.
                        surveyDrag=SurveyDrag.Orbit;
                        surveyDragButton=1;
                    }
                    surveyYaw = Mathf.Repeat(surveyYaw + delta.x * .48f, 360);
                    surveyPitch = Mathf.Clamp(surveyPitch - delta.y * .38f, 16, 79);
                }
                else if (surveyDrag == SurveyDrag.Pan)
                    surveyPan -= surveyView.ScreenOffset(delta, canvas);
                else if (surveyDrag == SurveyDrag.Ink)
                    PlotSurveyInk(canvas, pointer);

                surveyLastPointer = pointer;
                input.Use();
            }
            else if (input.type == EventType.MouseUp && surveyDrag != SurveyDrag.None && input.button == surveyDragButton)
            {
                if (surveyDrag == SurveyDrag.Ink) PlotSurveyInk(canvas, pointer);
                EndSurveyDrag();
                input.Use();
            }
        }

        private void PlotSurveyInk(Rect canvas, Vector2 pointer)
        {
            surveyView.SnapInk(pointer, canvas, surveyPencil.Preferred, out var passage, out float progress);
            surveyPencil.Plot(passage, progress, 16 / surveyView.HorizontalScale(canvas));
        }

        private void Map()
        {
            Rect canvas=R(581,231,1210,580);
            Vector2 pointer=Event.current.mousePosition;
            HandleSurveyPointer(canvas,pointer);
            Plate(28,28);
            if(Nav(R(1420,138,172,61),"Floor plan",surveyTop,25))
            {
                if(!surveyTop)FitSurvey();
                surveyTop=true;
            }
            if(Nav(R(1642,138,180,61),"3D cutaway",!surveyTop,25))
            {
                ShowCutaway();
            }
            Print(R(128,247,442,38),activePursuit?"LIVE  /  PURSUIT IN PROGRESS":"LIVE  /  TIME IS RUNNING",21,Alert,Letter.Code);
            if(surveyTop)Print(R(595,148,594,44),"SCHEMATIC  /  NOT TO SCALE",20,Silver,Letter.Code);
            string place=layout[position].Mark;
            Print(R(128,311,435,41),place.Substring(0,3),22,Alert,Letter.Code);
            string name=CultureInfo.InvariantCulture.TextInfo.ToTitleCase(place.Substring(3).Trim().ToLowerInvariant());
            Print(R(128,350,431,74),name,52,Ice,Letter.Display);
            if(Command(128,"LOCATE ME",272,icon:Mark.Target,y:458)) CenterSurvey();
            if(Command(128,"FIT SURVEY",272,icon:Mark.Expand,y:526)) FitSurvey();
            if(Command(128,surveyPencilMode?"FINISH DRAWING":"DRAW ROUTE",354,ControlIcon.P,true,y:594))
                SetSurveyPencil(!surveyPencilMode);
            Kicker(128,709,surveyPencilMode?"PENCIL ACTIVE":"TRACE YOUR ROUTE");
            Paragraph(R(128,753,392,159),surveyPencilMode?"Drag along a mapped duct to mark your route. Press Z to undo the last stroke.":
                "Use the pencil to mark where you’ve been. Your trace lasts for this run.",24,Ash);
            if(Command(126,"CLOSE",160,ControlIcon.Tab)){CloseSurveyMap();return;}
            if(Command(318,"RESET PLAN",256,ControlIcon.Home)) ResetSurveyView();
            if(surveyPencilMode)
            {
                if(Command(1020,"UNDO",146,ControlIcon.Z))UndoSurveyStroke();
                Legend(R(1222,963,160,58),"DRAW",ControlIcon.MouseLeft);
                Legend(R(1420,963,152,58),"PAN",ControlIcon.MouseMiddle);
            }
            else
            {
                Legend(R(1251,963,150,58),"PAN",ControlIcon.MouseLeft);
                Legend(R(1420,963,164,58),"ORBIT",ControlIcon.MouseRight);
            }
            Legend(R(1622,963,172,58),"ZOOM",ControlIcon.MouseWheel);
            if(!Paint)return;
            DrawSurveyCanvas(canvas,player.Transform.position,pointer);
            Photo(R(583,841,48,48),"HeadingPin");
            MapKey(641,"YOU");
            RectBox(R(720,863,29,5),Silver);
            MapKey(762,"DUCT");
            RiserGlyph(new Vector2(874,865));
            MapKey(895,"RISER");
            Print(R(1010,845,58,40),"G01",19,Ice,Letter.Code);
            MapKey(1066,"SLOPE");
            DrawSurveyGlyph(new Vector2(1215,865),9,SurveyInk,true);
            MapKey(1238,"EXIT MARK");
            RectBox(R(1450,863,30,5),SurveyInk);
            MapKey(1496,"YOUR TRACE");
        }

        private void MapKey(float x,string caption) =>
            Print(R(x,845,178,40),caption,20,Ash,Letter.Code);

        private void RiserGlyph(Vector2 p)
        {
            RectBox(R(p.x-10,p.y-13,3,26),SurveyDimPrint);
            RectBox(R(p.x+7,p.y-13,3,26),SurveyDimPrint);
            for(int i=-1;i<=1;i++)RectBox(R(p.x-8,p.y+i*9-1,16,3),SurveyDimPrint);
        }

        private void DrawSurveyCanvas(Rect canvas, Vector3 at, Vector2 pointer)
        {
            surveyView ??= new DuctSurveyMap(transform, layout, world);
            int renderWidth = Mathf.RoundToInt(Mathf.Min(canvas.width * Screen.width / width, performanceMode ? 960 : 1440));
            int renderHeight = Mathf.Max(1, Mathf.RoundToInt(renderWidth * canvas.height / canvas.width));
            UpdateSurveyOrbit();
            surveyView.Draw(surveyed, at, surveyTop ? SurveyPlanYaw : displayedSurveyYaw, surveyTop ? 90 : displayedSurveyPitch,
                surveyZoom, Mathf.Max(1, renderWidth), renderHeight, surveyPan, surveyCentered, surveyPencil,
                samples: performanceMode ? 2 : 4, plan: surveyTop);
            Color previous = GUI.color;
            GUI.color = Color.white;
            if(surveyTop && surveyView.HorizontalScale(canvas)<12f)
                DrawFloorPlan(canvas);
            else
            {
                GUI.DrawTexture(canvas, surveyView.Texture, ScaleMode.StretchToFill, false);
                if(!surveyTop)Photo(canvas,"MapFade");
                DrawSurveyTrace(canvas);
            }
            GUI.color = previous;
            DrawSurveyOverlay(canvas, at);
            DrawSurveySnap(canvas, pointer);
        }

        // At overview scale the actual duct can be less than a pixel wide. Outline the same
        // surveyed centerlines and project the pencil strokes through the map camera.
        private void DrawFloorPlan(Rect canvas)
        {
            Rect sheet=canvas;
            for(int pass=0;pass<2;pass++)
            {
                foreach(DuctEdge edge in layout.Edges)
                {
                    if(!surveyed.Contains(edge))continue;
                    var route=surveyView.Route(edge);
                    Color color=pass==0?new Color32(117,143,168,255):new Color32(25,45,66,255);
                    PlanLine(sheet,route,0,route.Points.Length-1,color,pass==0?13:9);
                }
            }
            DrawSurveyTrace(sheet);
            foreach(var riser in layout.Risers)
            {
                if(!surveyed.Contains(new DuctEdge(riser.Low,riser.High)))continue;
                Vector2 p=surveyView.Project(riser.At(riser.Length*.5f),sheet);
                if(!SurveyContains(sheet,p,14)) continue;
                RiserGlyph(p);
            }
        }

        private void DrawSurveyTrace(Rect sheet)
        {
            foreach(var trace in surveyPencil.Visible)
                PlanLine(sheet,trace.Passage,trace.Start,trace.End,Alert,5.5f);
        }

        // A nested IMGUI group rotates its clip region with GUI.matrix. Clip the line
        // in sheet coordinates before rotation so it cannot spill over the navigation.
        private static bool TrimAxis(float from,float delta,float min,float max,ref float enter,ref float exit)
        {
            if(Mathf.Abs(delta)<.001f) return from>=min && from<=max;
            float t0=(min-from)/delta, t1=(max-from)/delta;
            enter=Mathf.Max(enter,Mathf.Min(t0,t1));
            exit=Mathf.Min(exit,Mathf.Max(t0,t1));
            return enter<=exit;
        }

        private void PlanLine(Rect sheet,DuctSurveyMap.Passage route,float start,float end,Color color,float stroke)
        {
            var a=surveyView.Project(route.At(start),sheet);
            float radius=stroke*.5f;
            if(SurveyContains(sheet,a,radius))DrawSurveyGlyph(a,radius,color);
            for(int i=Mathf.FloorToInt(start)+1;i<=Mathf.CeilToInt(end);i++)
            {
                var b=surveyView.Project(route.At(Mathf.Min(i,end)),sheet);
                if(i<end && (b-a).sqrMagnitude<36)continue;
                float enter=0,exit=1;
                Vector2 step=b-a;
                if(TrimAxis(a.x,step.x,sheet.x+radius,sheet.xMax-radius,ref enter,ref exit) &&
                    TrimAxis(a.y,step.y,sheet.y+radius,sheet.yMax-radius,ref enter,ref exit))
                    EdgeLine(a+step*enter,a+step*exit,color,stroke);
                if(SurveyContains(sheet,b,radius))DrawSurveyGlyph(b,radius,color);
                a=b;
            }
        }

        private void UpdateSurveyOrbit()
        {
            if (surveyCameraFrame == Time.frameCount) return;
            surveyCameraFrame = Time.frameCount;
            float response = reducedMotion ? 1 : 1 - Mathf.Exp(-23 * Time.unscaledDeltaTime);
            displayedSurveyYaw = Mathf.Abs(Mathf.DeltaAngle(displayedSurveyYaw, surveyYaw)) < .025f
                ? surveyYaw : Mathf.LerpAngle(displayedSurveyYaw, surveyYaw, response);
            displayedSurveyPitch = Mathf.Abs(displayedSurveyPitch - surveyPitch) < .025f
                ? surveyPitch : Mathf.Lerp(displayedSurveyPitch, surveyPitch, response);
        }

        private void DrawSurveySnap(Rect canvas, Vector2 pointer)
        {
            if (!surveyPencilMode || surveyDrag is not (SurveyDrag.None or SurveyDrag.Ink) ||
                !surveyView.SnapInk(pointer, canvas, surveyPencil.Preferred, out var passage, out float progress)) return;
            Vector2 at = surveyView.ProjectInk(passage, progress, canvas);
            if (!SurveyContains(canvas, at, 7)) return;
            DrawSurveyGlyph(at, 6, SurveyPrint);
            DrawSurveyGlyph(at, 4, SurveyInk);
        }

        private readonly List<(Vector2 start,Vector2 delta)> surveyLines = new(128);
        private void CollectSurveyLines(Rect canvas)
        {
            surveyLines.Clear();
            foreach(var edge in layout.Edges)
            {
                if(!surveyed.Contains(edge))continue;
                var path=surveyView.Route(edge).Points;
                var a=surveyView.Project(path[0],canvas);
                for(int i=1;i<path.Length;i++)
                {
                    var b=surveyView.Project(path[i],canvas);
                    if(i<path.Length-1 && (b-a).sqrMagnitude<100)continue;
                    surveyLines.Add((a,b-a));
                    a=b;
                }
            }
        }

        private void DrawSurveyOverlay(Rect canvas, Vector3 at)
        {
            surveyLabels.Clear();
            CollectSurveyLines(canvas);
            Vector2 here = surveyView.Project(at + Vector3.up * .14f, canvas);
            bool offscreen=!SurveyContains(canvas,here,36);
            Vector2 actual=here;
            here.x=Mathf.Clamp(here.x,canvas.x+36,canvas.xMax-36);
            here.y=Mathf.Clamp(here.y,canvas.y+36,canvas.yMax-36);
            surveyLabels.Add(new Rect(here.x - 36, here.y - 36, 72, 72));
            DrawSurveyStation(canvas, position, true);
            foreach(var id in layout.Points.Keys)
                if(id!=position && layout[id].Exits.Count!=2)DrawSurveyStation(canvas,id,false);
            if (layout.ClosedLink >= 0)
            {
                DuctEdge closed = DuctLayout.Switchable[layout.ClosedLink];
                for (int i = 0; i < 2; i++)
                {
                    Point end = i == 0 ? closed.A : closed.B;
                    if (visited.Contains(end))
                        SurveyLabel(canvas, layout[end].Position + layout.HorizontalDirection(end,
                            end == closed.A ? closed.B : closed.A) * 4, "SHUT", Alert);
                }
            }

            foreach (DuctEdge edge in layout.Edges)
            {
                if (!surveyed.Contains(edge)) continue;
                DuctSurveyMap.Passage route = surveyView.Route(edge);
                if (route.Code == null) continue;
                Color tint = route.Riser != null ? SurveyDimPrint : Ash;
                string title = surveyed.Count <= 13 || surveyZoom >= 1.55f
                    ? route.Code + (route.Riser != null ? "  LADDER" : "  SLOPE") : route.Code;
                SurveyLabel(canvas, route.LabelAt, title, tint);
                if (!surveyTop && route.Riser!=null && surveyZoom>=1.6f)
                {
                    SurveyLabel(canvas,route.Riser.Landing(true),"Upper landing",Silver);
                    SurveyLabel(canvas,route.Riser.Landing(false),"Lower landing",Silver);
                    continue;
                }
                if (surveyZoom < 1.6f) continue;
                SurveyHeight(canvas, route.Riser?.Landing(false) ?? route.Grade.FloorAt(route.Grade.Start), tint);
                SurveyHeight(canvas, route.Riser?.Landing(true) ?? route.Grade.FloorAt(route.Grade.End), tint);
            }
            foreach (DuctRiser riser in layout.Risers)
            {
                if (surveyed.Contains(new DuctEdge(riser.Low, riser.High))) continue;
                if (visited.Contains(riser.Low) || visited.Contains(riser.High))
                    SurveyLabel(canvas, riser.Landing(visited.Contains(riser.High)), riser.Code, SurveyDimPrint);
            }
            foreach (Point id in layout.Points.Keys)
                if (id != position && layout[id].Exits.Count==2) DrawSurveyStation(canvas, id, false);
            foreach (var (junction, mark) in routeMarks)
            {
                Vector3 atMark = layout[junction].Position + layout.HorizontalDirection(junction, mark.exit) * 4.9f;
                Vector2 spot = surveyView.Project(atMark + Vector3.up * .34f, canvas);
                if (SurveyContains(canvas, spot, 4)) DrawSurveyGlyph(spot, 6, SurveyInk, diamond: true);
            }
            Vector2 facing=offscreen?(actual-here).normalized:surveyView.Axis(player.Transform.forward).normalized;
            if(offscreen)
            {
                DrawSurveyGlyph(here,35,SurveyInk);
                DrawSurveyGlyph(here,31,SurveySheet);
                var label=R(here.x<canvas.center.x?here.x+45:here.x-282,here.y-20,237,40);
                RectBox(label,SurveySheet);
                Print(label,"YOU  /  OFF SCREEN",19,Ice,Letter.Code,TextAnchor.MiddleCenter);
            }
            if(facing.sqrMagnitude<.01f)facing=Vector2.down;
            Matrix4x4 prior=GUI.matrix;
            GUI.matrix=prior*Matrix4x4.TRS(here,Quaternion.Euler(0,0,
                Vector2.SignedAngle(Vector2.down,facing)),Vector3.one);
            Photo(R(-38,-38,76,76),"HeadingPin");
            GUI.matrix=prior;
        }

        private static bool SurveyContains(Rect canvas, Vector2 at, float radius) =>
            canvas.Contains(at - Vector2.one * radius) && canvas.Contains(at + Vector2.one * radius);

        private void DrawSurveyGlyph(Vector2 at, float radius, Color tint, bool diamond = false)
        {
            Texture2D glyph = diamond ? (surveyDiamond ??= CreateSurveyGlyph(true)) : (surveyCircle ??= CreateSurveyGlyph(false));
            Color previous = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(new Rect(at.x - radius, at.y - radius, radius * 2, radius * 2), glyph);
            GUI.color = previous;
        }

        private static Texture2D CreateSurveyGlyph(bool diamond)
        {
            const int size = 24;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - size / 2f, dy = y + .5f - size / 2f;
                float distance = diamond ? Mathf.Abs(dx) + Mathf.Abs(dy) : Mathf.Sqrt(dx * dx + dy * dy);
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(size / 2f - 1 - distance) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            var glyph = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = diamond ? "Survey diamond" : "Survey circle", wrapMode = TextureWrapMode.Clamp
            };
            glyph.SetPixels32(pixels);
            glyph.Apply(false, true);
            return glyph;
        }

        private void DrawSurveyStation(Rect canvas, Point id, bool current)
        {
            if (!visited.Contains(id) || layout.RiserBends.ContainsKey(id)) return;
            Vector3 at = DuctSurveyMap.StationPoint(layout, id);
            string mark = layout[id].Mark;
            Color tint = current ? SurveyPlayer : SurveyPrint;
            if ((surveyed.Count <= 7 || surveyZoom >= 1.55f) && SurveyLabel(canvas, at, mark, tint)) return;
            SurveyLabel(canvas, at, mark.Substring(0, 3), tint);
        }

        private void SurveyHeight(Rect canvas, Vector3 at, Color tint) =>
            SurveyLabel(canvas, at, at.y.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + " m", tint);

        private bool SurveyLabel(Rect canvas, Vector3 at, string caption, Color tint)
        {
            Vector2 anchor = surveyView.Project(at + Vector3.up * .09f, canvas);
            if (!SurveyContains(canvas, anchor, 3)) return false;
            int size=caption.EndsWith("landing")?23:20;
            float labelWidth=Mathf.Max(42,Measure(caption,size,Letter.Code)+14);
            var area=new Rect(0,0,labelWidth,UiSize(size)+10);
            bool fits=false;
            for(int i=0;i<12;i++)
            {
                float gap=i<4?13:i<8?32:55;
                area.x=(i&1)==0?anchor.x+14:anchor.x-14-area.width;
                area.y=(i&2)==0?anchor.y-gap-area.height:anchor.y+gap;
                if(FitsSurveyLabel(area,canvas)){fits=true;break;}
            }
            if(!fits)
            {
                if(caption.Length<=3)DrawSurveyGlyph(anchor,5,tint);
                return false;
            }
            surveyLabels.Add(area);
            float endX = area.center.x > anchor.x ? area.x : area.xMax;
            float endY = area.center.y;
            if(!surveyTop) RectBox(new Rect(anchor.x, Mathf.Min(anchor.y, endY), 1.5f, Mathf.Abs(anchor.y - endY)), tint);
            if(!surveyTop) RectBox(new Rect(Mathf.Min(anchor.x, endX), endY, Mathf.Abs(anchor.x - endX), 1.5f), tint);
            DrawSurveyGlyph(anchor,8,tint);
            DrawSurveyGlyph(anchor,5,SurveySheet);
            RectBox(area,SurveySheet);
            Print(R(area.x+5,area.y,area.width-10,area.height),caption,size,tint,Letter.Code);
            return true;
        }

        private bool FitsSurveyLabel(Rect area, Rect canvas)
        {
            if (!canvas.Contains(area.min) || !canvas.Contains(area.max)) return false;
            foreach(var (start,delta) in surveyLines)
            {
                float enter=0,exit=1;
                if(TrimAxis(start.x,delta.x,area.x-8,area.xMax+8,ref enter,ref exit) &&
                   TrimAxis(start.y,delta.y,area.y-8,area.yMax+8,ref enter,ref exit))return false;
            }
            foreach (Rect label in surveyLabels)
                if (label.Overlaps(area)) return false;
            return true;
        }
    }
}
