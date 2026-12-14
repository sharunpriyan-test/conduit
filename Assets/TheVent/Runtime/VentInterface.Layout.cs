using System.Collections.Generic;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        // UI coordinates are in the original 1920 by 1080 design space.
        private static readonly Color Ice = new Color32(241,245,250,255), Ash = new Color32(164,179,195,255),
            Silver = new Color32(203,213,223,255), Alert = new Color32(255,110,97,255),
            Dim = new Color32(130,149,170,255), Hairline = new Color32(173,204,229,57);
        private readonly Dictionary<string,Texture2D> interfaceArt = new();
        private GUIStyle bodyText, strongText, codeText, displayText, searchText;
        private Font systemFace;
        private enum Letter { Body, Strong, Display, Code, HeavyCode }
        private enum Mark { Timer, Arrow, Lock, File, Folder, Expand, Target, Back, Pin, Check }
        private bool Paint => Event.current.type == EventType.Repaint;
        private bool Hover(Rect box) => !automated && box.Contains(Event.current.mousePosition);
        private static Rect R(float x,float y,float w,float h) => new Rect(x,y,w,h);
        private int uiOrder, uiCount, uiFocus = -1, uiStep, hoveredLast = -1;
        private bool uiActivate, uiMove;
        private int pointerSlot = -1, nextPointerSlot = -1;
        private int DefaultSlot => view switch
        {
            View.Pause => pauseItem,
            View.Settings => settingsPage==SettingsPage.Controls ? controlsIndex : (int)settingsPage,
            View.Archive => Mathf.Max(0,archiveSelection),
            View.Evidence => reviewClue,
            View.ServiceStarts => branchIndex+1,
            View.TestPanel => (int)testTab,
            View.Licenses when !creditsOverview => noticeDocument,
            View.Crawl when radioMap => surveyTop ? 0 : 1,
            _ => 0
        };
        private Vector2 uiPointer;
        private float pageBegan, lastTick;
        private AudioSource uiSound, menuHum;
        private AudioClip tickClip, humClip;
        private Material pauseMaterial;
        private RenderTexture pauseFrame, pauseGrade;
        private bool confirmAbandon, creditsOverview, wasNewEnding;
        private int pauseItem, branchIndex, reviewClue, trialIndex, controlsIndex, optionFocus;
        private bool fromSettings;
        private float appliedTime = -5;
        private readonly GUIContent uiContent = new GUIContent();

        private void BuildInterface()
        {
            if (bodyText != null) return;
            systemFace = Font.CreateDynamicFontFromOSFont(new []{"Segoe UI","Arial"},32);
            bodyText = new GUIStyle(label) { font=systemFace, clipping=TextClipping.Clip, richText=false };
            strongText = new GUIStyle(bodyText) { fontStyle = FontStyle.Bold };
            codeText = new GUIStyle(label) { richText=false };
            displayText = new GUIStyle(title) { richText=false };
            searchText = new GUIStyle(bodyText) { fontSize=24, alignment=TextAnchor.MiddleLeft };
            searchText.normal.textColor = searchText.focused.textColor = Ice;
        }

        private Texture2D Art(string name)
        {
            if (interfaceArt.TryGetValue(name, out var t)) return t;
            t = Resources.Load<Texture2D>("Vent/Interface/"+name);
            if (!t) Debug.LogError("Missing interface art "+name);
            return interfaceArt[name] = t;
        }
        private void Photo(Rect at,string asset)
        {
            if (Paint) GUI.DrawTexture(at,Art(asset),ScaleMode.StretchToFill,true);
        }
        private void Plate(int image,int heading=0)
        {
            if (!Paint) return;
            Photo(R(0,0,1920,1080),"Backdrop"+(image switch {3=>4,12=>6,20=>2,_=>image}));
            if (heading>0) Photo(R(0,48,1920,208),"Heading"+heading);
        }
        private void Still(Rect at,int shot,float crop=1f)
        {
            if (!Paint) return;
            float h = Mathf.Min(1,16f/9*at.height/at.width) * crop;
            float w = Mathf.Min(1,9f/16*at.width/at.height) * crop;
            int tile = shot switch {3=>0,4=>1,9=>2,10=>3,11=>4,12=>5,13=>6,14=>7,16=>8,_=>-1};
            if (tile >= 0)
            {
                var uv = R((tile%3+(1-w)*.5f)/3,(2-tile/3+(1-h)*.5f)/3,w/3,h/3);
                GUI.DrawTextureWithTexCoords(at,Art("Stills0"),uv,false);
            }
            else GUI.DrawTextureWithTexCoords(at,Art("Shots/"+shot),R((1-w)*.5f,(1-h)*.5f,w,h),false);
        }
        private void Slice(Rect dest,float x,float y,float w,float h, Color tint)
        {
            if (!Paint) return;
            Color old=GUI.color;
            GUI.color=tint;
            GUI.DrawTextureWithTexCoords(dest,Art("Symbols"),R(x/1024,1-(y+h)/176,w/1024,h/176),true);
            GUI.color=old;
        }
        private void Sign(Mark icon,float x,float y,float size,Color? color=null) =>
            Slice(R(x,y,size,size),(int)icon*64,0,64,64,color??Color.white);
        private void Dot(float x,float y,float size,Color color) => Slice(R(x-size/2,y-size/2,size,size),710,10,32,32,color);
        private void Glow(Rect box,float w)
        {
            Slice(R(box.x-30,box.center.y-box.height*.72f,w+60,box.height*1.44f),0,64,640,100,new Color(1,1,1,.44f));
        }
        private int UiSize(int size) => largeText && size<=40?Mathf.RoundToInt(size*(size<=32?1.18f:1.13f)):size;
        private GUIStyle Type(Letter font,int size)
        {
            GUIStyle f=font switch {Letter.Strong=>strongText,Letter.Display=>displayText,Letter.Code=>codeText,Letter.HeavyCode=>boldLabel,_=>bodyText};
            f.fontSize=UiSize(size);
            return f;
        }
        private float Measure(string s,int size, Letter font=Letter.Body)
        {
            uiContent.text=s;
            var f=Type(font,size);
            f.wordWrap=false;
            return f.CalcSize(uiContent).x;
        }
        private void Print(Rect at,string s,int size,Color color, Letter face=Letter.Body,
            TextAnchor align=TextAnchor.MiddleLeft,bool wrap=false,bool glow=false)
        {
            if(!Paint || string.IsNullOrEmpty(s))return;
            var style=Type(face,size);
            if(!wrap)
            {
                float sz=Measure(s,size,face);
                if(sz>at.width+1)style.fontSize=Mathf.Max(12,Mathf.FloorToInt(UiSize(size)*at.width/sz));
                if(glow)
                {
                    var r=at;
                    if(align==TextAnchor.MiddleCenter)r.x=at.center.x-Mathf.Min(at.width,sz)/2;
                    if(align==TextAnchor.MiddleRight)r.x=at.xMax-Mathf.Min(at.width,sz);
                    Glow(r,Mathf.Min(sz,at.width));
                }
            }
            style.alignment=align;
            style.wordWrap=wrap;
            uiContent.text=s;
            if(wrap && largeText)
                while(style.fontSize>size && style.CalcHeight(uiContent,at.width)>at.height)style.fontSize--;
            if(view==View.Crawl && !radioMap || view==View.TestRoom)
            {
                style.normal.textColor=new Color(0,0,0,.85f);
                var shadow=at;shadow.x+=1;shadow.y+=2;
                GUI.Label(shadow,uiContent,style);
            }
            // IMGUI font tint is linear in this project. The review palette is sRGB.
            style.normal.textColor=QualitySettings.activeColorSpace==ColorSpace.Linear ? color.gamma : color;
            GUI.Label(at,uiContent,style);
        }
        private void Paragraph(Rect box,string message,int size, Color? tint=null) =>
            Print(box,message,size,tint??Silver,Letter.Body,TextAnchor.UpperLeft,true);

        private void Kicker(float x,float y,string message,int size=20)
        {
            Slice(R(x-2,y-6,57,49),638,10,60,49,Color.white);
            Print(R(x+61,y,745,32),message,size,Silver,Letter.Code);
        }
        private void ProgressCount(int value,int count,float x,float top,string suffix,bool numbered=true)
        {
            string text=numbered?$"{value:00} / {count}  {suffix}":$"{value} OF {count} ENDINGS RECOVERED";
            Print(R(x,top,410,30),text,21,Silver,Letter.Code,numbered?TextAnchor.MiddleRight:TextAnchor.MiddleLeft);
            for(int i=0;i<count;i++)RectBox(R((numbered?x+417-32*count:x)+32*i,top+47,25,4),i<value?Alert:Hairline);
        }
        private void StartInput()
        {
            uiOrder=0;
            if(Paint) nextPointerSlot=-1;
            uiActivate=false;uiStep=0;
            var e=Event.current;
            uiMove=Paint && !automated && uiPointer!=e.mousePosition;
            if(uiMove) {uiPointer=e.mousePosition; uiFocus=-1;}
            if(view is View.Menu or View.Episode or View.Episodes || e.type!=EventType.KeyDown ||
                uiCount==0)return;
            if(view==View.TestPanel && testTab==TestTab.Ghost && HandleMotionNavigation(e))return;
            int direction=e.keyCode switch {KeyCode.UpArrow or KeyCode.W=>-1,
                KeyCode.DownArrow or KeyCode.S=>1,KeyCode.Tab=>e.shift?-1:1,_=>0};
            if(view==View.Pause && confirmAbandon)
            {
                if(e.keyCode==KeyCode.LeftArrow || e.keyCode==KeyCode.A) direction=-1;
                if(e.keyCode==KeyCode.RightArrow || e.keyCode==KeyCode.D) direction=1;
            }
            if(direction!=0)
            {
                if(uiFocus<0)uiFocus=DefaultSlot;
                uiFocus=uiFocus<0?(direction>0?0:uiCount-1):(uiFocus+uiCount+direction)%uiCount;
                e.Use();ClickTone(false);
            }
            else if(e.keyCode==KeyCode.Return || e.keyCode==KeyCode.KeypadEnter)
            { if(uiFocus<0)uiFocus=pointerSlot>=0?pointerSlot:DefaultSlot;uiActivate=true;e.Use(); }
            else if(e.keyCode==KeyCode.LeftArrow||e.keyCode==KeyCode.RightArrow)
            {uiStep=e.keyCode==KeyCode.RightArrow?1:-1;e.Use();}
        }
        private bool Hot(Rect r) => uiFocus>=0 ? uiOrder==uiFocus : Hover(r);
        private bool Hit(Rect at)
        {
            int slot=uiOrder++;
            if(Paint && Hover(at)) nextPointerSlot=slot;
            if(Paint && uiFocus==slot && view is not (View.Menu or View.Episode or View.Episodes))
                Dot(at.x-13,at.center.y,7,Alert);
            if(uiMove && Hover(at) && hoveredLast!=slot){hoveredLast=slot;ClickTone(false);}
            bool click=GUI.Button(at,GUIContent.none,GUIStyle.none);
            if(!click && (!uiActivate || slot!=uiFocus))return false;
            uiActivate=false;
            if(click)uiFocus=-1;
            GUI.FocusControl(null);
            ClickTone(true);
            return true;
        }
        private void NavLabel(Rect at,string text,bool selected=false,int size=31, Color? tint=null)
        {
            bool tab=view is View.Settings or View.TestPanel or View.Licenses || radioMap;
            if(selected && tab)RectBox(R(at.x-27,at.center.y-10,3,20),Alert);
            bool on=Hot(at)||selected && !tab && uiFocus<0 && pointerSlot<0;
            if(tab && selected && !on)tint=Ice;
            Print(at,text,size,on?Color.white:tint??Ash,on?Letter.Strong:Letter.Body,glow:on);
        }
        private bool Nav(Rect at,string text,bool selected=false,int size=31,Color? tint=null)
        {
            NavLabel(at,text,selected,size,tint);
            return Hit(at);
        }
        private void Legend(Rect at,string s,ControlIcon key=ControlIcon.None,Mark? icon=null,bool active=false,
            int size=21,bool forward=false,int keySize=40)
        {
            if(!Paint)return;
            int inset=key!=ControlIcon.None?keySize+11:icon!=null?41:0;
            Color c=active?Color.white:Silver;
            if(key!=ControlIcon.None) DrawControlIcon(R(at.x,at.center.y-keySize/2f,keySize,keySize),key,c);
            else if(icon!=null) Sign(icon.Value,at.x,at.center.y-14,28,c);
            var style=active?Letter.HeavyCode:Letter.Code;
            float w=at.width-inset-(forward?37:0);
            Print(R(at.x+inset,at.y,w,at.height),s,size,c,style,glow:active);
            if(forward)Sign(Mark.Arrow,at.x+inset+Mathf.Min(w,Measure(s,size,style))+10,at.center.y-14,28,c);
        }
        private bool Command(float x,string caption,float w,ControlIcon key=ControlIcon.None,bool active=false,
            Mark? icon=null,bool forward=false,float y=963)
        {
            Rect r=R(x,y,w,58);
            bool defaultAction=active && view!=View.Settings && !radioMap && uiFocus<0 && pointerSlot<0;
            Legend(r,caption,key,icon,Hot(r)||defaultAction,forward:forward);
            return Hit(r);
        }
        private bool BackButton() => Command(126,"BACK",145,ControlIcon.Esc);

        private void StartTransition(View next)
        {
            if(next!=view)
            {
                uiFocus=-1;uiCount=0;hoveredLast=-1;pointerSlot=-1;
                pageBegan=Time.unscaledTime;
                if(next==View.Pause)
                {
                    confirmAbandon=false;
                    pauseItem=0;
                    if(view==View.Crawl || !pauseGrade || !pauseGrade.IsCreated()) SnapshotPause();
                }
                if(next==View.Archive && view!=View.Evidence)
                    archiveSelection=FirstReport();
                if(next==View.ServiceStarts)branchIndex=-1;
                if(next==View.Episodes) listSelection=HomeItem.Vents;
                if(next==View.Licenses)creditsOverview=true;
            }
            bool hum=next is not (View.Crawl or View.TestRoom);
            if(!automated && hum)EnsureMenuSound();
            if(menuHum && menuHum.isPlaying!=hum)
            {
                if(hum)menuHum.Play();
                else menuHum.Stop();
            }
        }
        private void SnapshotPause(bool redraw = false)
        {
            if(!pauseMaterial)
            {
                pauseMaterial=new Material(Resources.Load<Shader>("Vent/Paused"));
                pauseFrame=new RenderTexture(1280,720,0){filterMode=FilterMode.Bilinear};
                pauseGrade=new RenderTexture(1280,720,0);
            }
            var previous=RenderTexture.active;
            try
            {
                if (redraw) player.Filter.RenderCapture(pauseFrame);
                else player.Filter.CopyLastScene(pauseFrame);
            }
            finally { RenderTexture.active=previous; }
            GradePause();
        }
        private void GradePause()
        {
            pauseMaterial.SetFloat("_Confirm",confirmAbandon?1:0);
            var previous=RenderTexture.active;
            try { Graphics.Blit(pauseFrame,pauseGrade,pauseMaterial); }
            finally { RenderTexture.active=previous; }
        }
        private void EnsureMenuSound()
        {
            if(uiSound)return;
            uiSound=gameObject.AddComponent<AudioSource>();
            menuHum=gameObject.AddComponent<AudioSource>();
            uiSound.ignoreListenerPause=menuHum.ignoreListenerPause=true;
            uiSound.playOnAwake=menuHum.playOnAwake=false;
            menuHum.loop=true;
            int rate=22050;
            float[] data=new float[rate*2];
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;
                data[i]=.044f*Mathf.Sin(t*Mathf.PI*107)+.012f*Mathf.Sin(t*Mathf.PI*215)+.008f*Mathf.Sin(t*Mathf.PI*108);
            }
            humClip=AudioClip.Create("Idle duct resonance",data.Length,1,rate,false);humClip.SetData(data,0);
            menuHum.clip=humClip;
            menuHum.volume=campaign==null?ambienceLevel:campaign.ambienceLevel;
            data=new float[1420];
            var noise=new System.Random(88);
            for(int i=0;i<data.Length;i++)
            {
                float t=i/(float)rate;
                data[i]=((float)noise.NextDouble()-.5f)*Mathf.Exp(-250*t)*.45f+
                    .14f*Mathf.Sin(2700*t)*Mathf.Exp(-120*t)+.05f*Mathf.Sin(4910*t)*Mathf.Exp(-87*t);
            }
            tickClip=AudioClip.Create("Latch click",data.Length,1,rate,false);tickClip.SetData(data,0);
        }
        private void ClickTone(bool activate)
        {
            if(!uiSound||automated||!activate&&Time.unscaledTime-lastTick<.085f)return;
            lastTick=Time.unscaledTime;uiSound.pitch=activate?.91f:1.23f;
            uiSound.PlayOneShot(tickClip,(activate?.7f:.31f)*(campaign==null?effectsLevel:campaign.effectsLevel));
        }
        private void ReleaseInterface()
        {
            if(systemFace)Destroy(systemFace);
            if(stylePreview)Destroy(stylePreview);
            if(pauseFrame)Destroy(pauseFrame);
            if(pauseGrade)Destroy(pauseGrade);
            if(pauseMaterial)Destroy(pauseMaterial);
            if(tickClip)Destroy(tickClip);
            if(humClip)Destroy(humClip);
        }
    }
}
