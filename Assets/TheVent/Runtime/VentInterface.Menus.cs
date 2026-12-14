using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum SettingsPage { Audio, Display, Input, Accessibility, Controls }

        private SettingsPage settingsPage;
        private string detailTitle, detailText;
        private static readonly string[] OptionPages={"Audio","Display","Input","Accessibility","Controls","About"};
        private static readonly int[] OptionPlates={3,2,4,5};
        private AudioSource samplePlayer;

        private void PreviewMix()
        {
            AudioListener.volume=volume;
            audioBed.SetMix(ambienceLevel,effectsLevel,scareVolume);
            if(menuHum)menuHum.volume=ambienceLevel;
            if(samplePlayer)samplePlayer.volume=scareVolume;
        }

        private void DiscardOptions()
        {
            (volume,ambienceLevel,effectsLevel,scareVolume)=savedSound;
            (displayStyle,borderless,performanceMode,renderScale,fpsCap,verticalSync)=savedDisplay;
            (sensitivity,fieldOfView,invertY,toggleLookBack)=savedInput;
            (reducedMotion,headMotion,signalEffects,showControlStrip,largeText)=savedAccess;
            ApplyFramePacing(Application.isFocused);
            PreviewMix();
            cursor(returnView);
        }

        private RenderTexture stylePreview;
        private (Vector2Int scene, Vector2Int grid) previewKey;
        private DisplayStyle PreviewStyle => player.Filter.Effective(displayStyle);
        private Vector2Int PreviewSize => GameplayDisplay.SceneSize(Screen.width, Screen.height,
            PreviewStyle, performanceMode, renderScale, out _);

        // Prepare the render in LateUpdate. IMGUI changes the sRGB write state during repaint.
        private void PrepareStylePreview()
        {
            Vector2Int size = PreviewSize;
            Vector2Int grid = PreviewStyle == DisplayStyle.Ascii
                ? GameplayDisplay.GlyphGrid(Screen.width, Screen.height, performanceMode) : Vector2Int.zero;
            if (!stylePreview || !stylePreview.IsCreated() || previewKey != (size, grid))
            {
                if (stylePreview) Destroy(stylePreview);
                var output = grid.y == 0 ? size : new Vector2Int(grid.x * 5, grid.y * 8);
                stylePreview = new RenderTexture(output.x, output.y, 0)
                {
                    name = "Display settings sample",
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                player.Filter.RenderPreview(Art("PreviewSource"), stylePreview, size, grid);
                previewKey = (size, grid);
            }
        }

        private void StyleIllustration(Rect at, float crop = 1f)
        {
            if (!stylePreview || !stylePreview.IsCreated()) return;
            float aspect = (float)stylePreview.width / stylePreview.height;
            float w = crop * Mathf.Min(1, at.width / at.height / aspect);
            float h = crop * Mathf.Min(1, at.height / at.width * aspect);
            GUI.DrawTextureWithTexCoords(at, stylePreview, R((1-w)*.5f, (1-h)*.62f, w, h), false);
        }

        private void OptionIllustration()
        {
            if(!Paint)return;
            Rect at=R(1307,311,483,272);
            string tag;
            switch(settingsPage)
            {
                case SettingsPage.Audio:
                    Still(at, 14);
                    tag="LIVE AUDIO PREVIEW";
                    break;
                case SettingsPage.Display:
                    StyleIllustration(at, .56f);
                    var grid = previewKey.grid;
                    var size = previewKey.scene;
                    tag = player.Filter.RendererName(displayStyle).ToUpperInvariant() + "  /  " + size.x + "×" + size.y;
                    if (grid.y > 0) tag += "  /  " + grid.x + "×" + grid.y + " GLYPHS";
                    else
                    {
                        GameplayDisplay.SceneSize(Screen.width, Screen.height, PreviewStyle, performanceMode, renderScale, out int block);
                        tag += "  /  " + block + " PX BLOCKS";
                    }
                    break;
                case SettingsPage.Input:
                    if(optionFocus==1)
                    {
                        float framing=Mathf.Tan(fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Tan(75*Mathf.Deg2Rad*.5f);
                        StyleIllustration(at, framing);
                        RectBox(R(at.x+153,at.y+14,177,2),Silver);
                        RectBox(R(at.x+153,at.yMax-64,177,2),Silver);
                    }
                    else Still(at,optionFocus switch {0=>12,2=>16,_=>56});
                    tag=optionFocus switch {0=>"SENSITIVITY  /  "+sensitivity.ToString("0.00"),2=>invertY?"Y AXIS  /  INVERTED":"Y AXIS  /  NORMAL",
                        3=>toggleLookBack?"LOOK BACK  /  TOGGLE":"LOOK BACK  /  HOLD",_=>"FOV EXAMPLE  /  "+fieldOfView+"°"};
                    break;
                default:
                    if(optionFocus>=3)
                    {
                        StyleIllustration(at);
                        RectBox(at,new Color(.01f,.02f,.04f,.54f));
                        Kicker(at.x+18,at.y+26,"CURRENT OBJECTIVE");
                        Print(R(at.x+18,at.y+68,445,52),"Reach the main junction.",27,Ice);
                        if(showControlStrip)
                        {
                            Legend(R(at.x+18,at.y+146,163,52),"MAP",ControlIcon.Tab);
                            Legend(R(at.x+200,at.y+146,260,52),"LOOK BACK",ControlIcon.C);
                        }
                        tag=optionFocus==4?(largeText?"LARGER TEXT":"STANDARD TEXT"):(showControlStrip?"HUD GUIDE  /  ON":"HUD GUIDE  /  OFF");
                        break;
                    }
                    Photo(at,"Motion");
                    tag="EFFECTIVE SIGNAL  /  "+Mathf.RoundToInt(100*signalEffects*(reducedMotion?.25f:1))+"%";
                    break;
            }
            RectBox(R(at.x,at.yMax-49,at.width,49),new Color(.012f,.021f,.032f,.9f));
            Print(R(at.x+17,at.yMax-48,at.width-34,46),tag,19,Ice,Letter.Code);
        }

        private void OpenSettings(SettingsPage page=SettingsPage.Display)
        {
            appliedTime=-5;
            RememberSettings();
            fromSettings=false;
            SelectPage(page);
            Open(View.Settings);
        }

        private void SelectPage(SettingsPage page)
        {
            if(samplePlayer)samplePlayer.Stop();
            settingsPage=page;
            optionFocus=page==SettingsPage.Input || page==SettingsPage.Audio?1:0;
            if(page==SettingsPage.Controls)SelectControlGroup(0);
            uiFocus=-1;uiCount=0;
            pageBegan=Time.unscaledTime;
        }

        private void LeaveOptions()
        {
            if(settingsPage==SettingsPage.Controls && fromSettings)
            {
                SelectPage(priorOptions);
                fromSettings=false;
                return;
            }
            SaveSettings();
            cursor(returnView);
        }

        private SettingsPage priorOptions;
        private void Settings()
        {
            if(settingsPage==SettingsPage.Controls){ControlSettings();return;}
            int page=(int)settingsPage;
            Plate(OptionPlates[page],2);
            for(int i=0;i<OptionPages.Length;i++)
            {
                if(i<4 && TabDirty((SettingsPage)i))Dot(426,351+i*70,8,Alert);
                if(!Nav(R(125,320+i*70+(i==5?20:0),300,62),OptionPages[i],i==page,i==5?26:31))continue;
                if(i==5)OpenAbout();
                else
                {
                    if(i==4){fromSettings=true;priorOptions=settingsPage;}
                    SelectPage((SettingsPage)i);
                }
                return;
            }
            detailTitle=detailText=null;
            switch(settingsPage)
            {
                case SettingsPage.Audio:AudioSettings(529,311);break;
                case SettingsPage.Display:DisplaySettings(529,311);break;
                case SettingsPage.Input:InputSettings(529,311);break;
                case SettingsPage.Accessibility:AccessibilitySettings(529,311);break;
            }
            OptionIllustration();
            if (settingsPage == SettingsPage.Display && optionFocus != 0 && player.Filter.Fallback(displayStyle) is string fallback)
                detailText += " " + fallback;
            Detail(detailTitle,detailText);
            if(Command(126,"SAVE & BACK",258,ControlIcon.Esc)){LeaveOptions();return;}
            if(Command(431,"DISCARD ALL CHANGES",335)){DiscardOptions();return;}
            if(Command(1248,"RESET THIS TAB",221))
            {
                ResetSettingsPage(settingsPage);
                if(settingsPage==SettingsPage.Audio)PreviewMix();
            }
            if(Command(1517,"APPLY CHANGES",286,active:true,forward:true))
            {
                SaveSettings();
                appliedTime=Time.unscaledTime;
            }
            if(OptionsDirty)
            {
                appliedTime=-5;
                Print(R(821,962,355,63),"UNSAVED CHANGES",20,Alert,Letter.Code);
            }
            else if(Time.unscaledTime-appliedTime<1.8f)
                Print(R(821,962,355,63),playtestMode?"SESSION UPDATED":"CHANGES SAVED",20,Silver,Letter.Code);
        }

        private void Detail(string heading,string description)
        {
            Print(R(1307,605,483,62),heading,43,Ice,Letter.Display);
            Paragraph(R(1307,677,483,239),description,24,Ash);
        }

        private static Rect SettingBounds(float x,float y,int row)=>R(x,y+row*89,692,89);

        private void AudioSettings(float x, float y)
        {
            var before=(volume,ambienceLevel,effectsLevel,scareVolume);
            volume = SettingSlider(SettingBounds(x, y, 0), "Master volume", "Sets the overall mix.", volume);
            ambienceLevel = SettingSlider(SettingBounds(x, y, 1), "Ambience", "Controls the sound of airflow, distant machinery and the extraction fan.", ambienceLevel);
            effectsLevel = SettingSlider(SettingBounds(x, y, 2), "Sound effects", "Footsteps, equipment and duct noises.", effectsLevel);
            scareVolume = SettingSlider(SettingBounds(x, y, 3), "Jumpscare volume", "The sharp stings and impacts in scare sequences. Play a sample below to check the level.", scareVolume);
            if(before!=(volume,ambienceLevel,effectsLevel,scareVolume))
            {
                PreviewMix();
                if(before.effectsLevel!=effectsLevel)ClickTone(false);
            }
            if(Command(529,samplePlayer && samplePlayer.isPlaying?"STOP SAMPLE":"PREVIEW JUMPSCARE AUDIO",490,y:703) && !automated)
            {
                if(!samplePlayer)
                {
                    samplePlayer=gameObject.AddComponent<AudioSource>();
                    samplePlayer.playOnAwake=false;
                    samplePlayer.ignoreListenerPause=true;
                    samplePlayer.clip=audioBed.StingSample;
                }
                if(samplePlayer.isPlaying)samplePlayer.Stop();
                else {samplePlayer.volume=scareVolume;samplePlayer.Play();}
            }
        }

        private void DisplaySettings(float x, float y)
        {
            if (SettingChoice(SettingBounds(x, y, 0), "Display style",
                player.Filter.Fallback(displayStyle) ?? "Switch between Pixel Art and ASCII. Menus, route signs and HUD text stay sharp.", GameplayDisplay.NameOf(displayStyle)))
                displayStyle = GameplayDisplay.Toggle(displayStyle);
            if (SettingChoice(SettingBounds(x, y, 1), "Window mode", "Borderless fills the current display.", borderless ? "Borderless" : "Windowed"))
                borderless = !borderless;
            if (SettingChoice(SettingBounds(x, y, 2), "Graphics quality",
                "Performance reduces scene detail and lighting cost.", performanceMode ? "Performance" : "Standard"))
                performanceMode = !performanceMode;
            bool pixel = PreviewStyle == DisplayStyle.PixelArt;
            Vector2Int size = PreviewSize;
            bool fixedSize = pixel && GameplayDisplay.SceneSize(Screen.width, Screen.height, PreviewStyle, performanceMode, 50, out _) ==
                GameplayDisplay.SceneSize(Screen.width, Screen.height, PreviewStyle, performanceMode, 100, out _);
            if (fixedSize)
            {
                var at = SettingBounds(x, y, 3);
                SettingRow(at, "Pixel resolution", "Only one pixel size fits this window. A taller window allows more sizes.");
                Print(R(at.xMax-243, at.y, 208, at.height), size.x + " × " + size.y, 23, Silver, Letter.Code, TextAnchor.MiddleRight);
            }
            else
            {
                int scaleStep = SettingStepper(SettingBounds(x, y, 3), pixel ? "Pixel resolution" : "3D render scale",
                    pixel ? "Choose the scene resolution. Larger blocks reduce detail and GPU load. Only distinct sizes are listed."
                          : "Adjust the scene detail inside the glyphs. Graphics quality controls the size of the character grid.",
                    pixel ? size.x + " × " + size.y : renderScale + "%");
                renderScale = GameplayDisplay.NextScale(Screen.height, PreviewStyle, performanceMode, renderScale, scaleStep);
            }
            int frameStep = SettingStepper(SettingBounds(x, y, 4), "Frame rate limit", verticalSync ? "VSync takes priority when it is on." :
                "A lower cap reduces graphics load.", fpsCap == -1 ? "Unlimited" : fpsCap + " FPS");
            fpsCap = StepSetting(FrameCaps, fpsCap, frameStep);
            verticalSync = SettingToggle(SettingBounds(x, y, 5), "VSync", "Match your display refresh to reduce tearing.", verticalSync);
        }

        private void InputSettings(float x, float y)
        {
            sensitivity = SettingSlider(SettingBounds(x, y, 0), "Mouse sensitivity",
                "Controls how quickly you turn when you move the mouse.", sensitivity, .15f, 3.2f, "0.00");
            fieldOfView = Mathf.Round(SettingSlider(SettingBounds(x, y, 1), "Vertical field of view",
                "A wider view shows more of the duct around you. A narrower view makes distant details easier to see.", fieldOfView, 45, 75, "0'°'"));
            invertY = SettingToggle(SettingBounds(x, y, 2), "Invert vertical look", "Reverse up and down mouse movement.", invertY);
            if (SettingChoice(SettingBounds(x, y, 3), "Shoulder check", "Hold the look-back control or press once to toggle.", toggleLookBack ? "Toggle" : "Hold"))
                toggleLookBack = !toggleLookBack;
        }

        private void AccessibilitySettings(float x, float y)
        {
            reducedMotion = SettingToggle(SettingBounds(x, y, 0), "Reduced motion", "Softens camera movement, disables fixture flashes and limits signal effects to 25% of the chosen value.", reducedMotion);
            headMotion = SettingSlider(SettingBounds(x, y, 1), "Head motion", "Control crawl and climb bob and roll.", headMotion);
            signalEffects = SettingSlider(SettingBounds(x, y, 2), "Signal effects", reducedMotion?"Reduced motion limits the signal to 25% of this setting and disables fixture flashes.":"Control visual distortion and fixture flicker.", signalEffects);
            showControlStrip = SettingToggle(SettingBounds(x, y, 3), "HUD control strip", "Show the key guide along the bottom of the crawl view.", showControlStrip);
            largeText = SettingToggle(SettingBounds(x, y, 4), "Larger text", "Enlarge menu text, HUD labels and map annotations without changing 3D render scale.", largeText);
        }


        private bool SettingRow(Rect at,string name,string explanation)
        {
            int row=Mathf.RoundToInt((at.y-311)/89);
            if(Hot(at))optionFocus=row;
            bool selected=optionFocus==row;
            if(selected){detailTitle=name;detailText=explanation;}
            selected=Hot(at) || (selected && uiFocus<0 && pointerSlot<0);
            if(row==0)RectBox(R(at.x,at.y,at.width,1.25f),Hairline);
            RectBox(R(at.x,at.yMax-1,at.width,1.25f),Hairline);
            Print(R(at.x,at.y,333,at.height),name,27,selected?Color.white:Silver,selected?Letter.Strong:Letter.Body,glow:selected);
            return selected;
        }
        private bool SettingChoice(Rect at,string name,string help,string value) => SettingStepper(at,name,help,value)!=0;
        private bool SettingToggle(Rect at,string name,string help,bool value) =>
            SettingChoice(at,name,help,value?"On":"Off")?!value:value;
        private int SettingStepper(Rect at,string name,string help,string value)
        {
            bool sel=SettingRow(at,name,help);
            float valueWidth=Measure(value,23,Letter.Code)+8;
            Color arrows=sel?Alert:Dim;
            float start=at.xMax-valueWidth-45;
            Print(R(start-42,at.y,34,at.height),"‹",28,arrows,Letter.Body);
            Print(R(start,at.y,valueWidth,at.height),value,23,sel?Ice:Silver,Letter.Code,glow:sel);
            Print(R(at.xMax-18,at.y,22,at.height),"›",28,arrows,Letter.Body);
            int step=Hot(at)?uiStep:0;
            bool keyboard=uiActivate;
            if(Hit(at))
            {
                step=keyboard?1:ValueStep(Event.current.mousePosition.x,start);
                if(step==0)uiFocus=uiOrder-1;
            }
            return step;
        }
        private static int ValueStep(float x,float valueStart) =>
            x<valueStart-45 ? 0 : x<valueStart ? -1 : 1;

        private static int StepSetting(int[] options, int value, int direction)
        {
            if (direction == 0) return value;
            int index = System.Array.IndexOf(options, value);
            return options[Mathf.Clamp(index + direction, 0, options.Length - 1)];
        }


        private float SettingSlider(Rect at,string name,string help,float value,float min=0,float max=1,string format="P0")
        {
            bool sel=SettingRow(at,name,help);
            var track=R(at.xMax-310,at.center.y-20,213,40);
            int id=GUIUtility.GetControlID(FocusType.Passive);
            var e=Event.current;
            if(e.type==EventType.MouseDown && track.Contains(e.mousePosition)&&e.button==0)
            {
                GUIUtility.hotControl=id;ClickTone(true);uiFocus=-1;
            }
            if(GUIUtility.hotControl==id && e.type is EventType.MouseDown or EventType.MouseDrag or EventType.MouseUp)
            {
                value=Mathf.Lerp(min,max,Mathf.InverseLerp(track.x,track.xMax,e.mousePosition.x));
                if(e.type==EventType.MouseUp)GUIUtility.hotControl=0;
                e.Use();
            }
            if(Hot(at)&&uiStep!=0)value=Mathf.Clamp(value+uiStep*(format=="P0"?.01f:format=="0.00"?.05f:1),min,max);
            if(Hit(at))uiFocus=uiOrder-1;
            float length=track.width*Mathf.InverseLerp(min,max,value);
            RectBox(R(track.x,at.center.y-1,track.width,3),Hairline);
            RectBox(R(track.x,at.center.y-1,length,3),sel?Alert:Ash);
            RectBox(R(track.x+length-2,at.center.y-8,4,16),sel?Alert:Ice);
            Print(R(at.xMax-85,at.y,85,at.height),format=="P0"?Mathf.RoundToInt(100*value)+"%":value.ToString(format),
                24,sel?Ice:Silver,Letter.Code,TextAnchor.MiddleRight,glow:sel);
            return value;
        }
    }
}
