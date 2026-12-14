using System.Collections;
using System.IO;
using UnityEngine;

namespace HolidayMaintenance
{
    // Optional matched-camera regression captures under -vent-verify -mode-audit <directory>.
    public sealed partial class VentGame
    {

        private IEnumerator AuditModes(string folder)
        {
            Directory.CreateDirectory(folder);
            Begin(true, announce:false);
            if (folder.EndsWith("Transition"))
            {
                hideTestUi=false;
                displayStyle=DisplayStyle.PixelArt;
                ApplySettings();
                TestPosition(layout[Point.Junction].Position,Vector3.forward);
                noticeTime=0;
                yield return FrameCapture(folder,"01-pixel");
                cursor(View.Pause);
                yield return FrameCapture(folder,"02-first-pause");
                OpenSettings(SettingsPage.Display);
                displayStyle=DisplayStyle.Ascii;
                SaveSettings();
                yield return FrameCapture(folder,"03-applied");
                LeaveOptions();
                yield return FrameCapture(folder,"04-returned");
                cursor(View.Crawl);
                yield return FrameCapture(folder,"05-ascii");
                cursor(View.Pause);
                yield return FrameCapture(folder,"06-second-pause");
                OpenSettings(SettingsPage.Display);
                renderScale=50;
                performanceMode=true;
                optionFocus=3;
                yield return FrameCapture(folder,"07-preview-low");
                renderScale=100;
                performanceMode=false;
                yield return FrameCapture(folder,"08-preview-high");
                displayStyle=DisplayStyle.PixelArt;
                renderScale=50;
                performanceMode=true;
                yield return FrameCapture(folder,"09-pixel-preview-low");
                renderScale=100;
                performanceMode=false;
                yield return FrameCapture(folder,"10-pixel-preview-high");
                Check(AudioListener.pause, "Display preview unpaused the run");
                LeaveOptions();
                cursor(View.Crawl);
                yield return FrameCapture(folder,"11-return-pixel");
                OpenTestSession();
                testSession.SwitchTestStyle();
                yield return FrameCapture(folder,"12-console-switch");
                Check(testSession.player.Filter.IsAscii && player.Filter.Style == DisplayStyle.PixelArt, "Test style escaped the test session");
                CloseTestSession();
                Debug.Log("AUDIT TRANSITIONS COMPLETE");
                Application.Quit(0);
                yield break;
            }
            hideTestUi=true;
            player.Filter.Stress=player.Filter.Mist=player.Filter.Damage=player.Filter.Cold=0;
            player.Filter.Fidelity=1;
            player.Camera.fieldOfView=DuctPlayer.DefaultFieldOfView;
            player.Filter.RenderScale=100;
            performanceMode=true;
            ApplyGraphicsSettings();
            Vector3 forward=Vector3.forward;
            IEnumerator Snap(string name,DisplayStyle s, bool record=false)
            {
                player.Filter.Style=s;
                world.StreamDucts(player.Camera.transform.position, performanceMode);
                for(int i=0;i<3;i++) yield return null;
                yield return new WaitForEndOfFrame();
                string file=name+"-"+s;
                Debug.Log("AUDIT "+file+" "+Screen.width+" x "+Screen.height+" | "+player.Filter.SceneResolution+" | "+ player.Filter.GlyphResolution);
                ScreenCapture.CaptureScreenshot(Path.Combine(folder,file+".png"));
                if(record && player.Filter.IsAscii) player.Filter.AuditCells(folder,file);
                yield return null;
                yield return new WaitForEndOfFrame();
            }
            IEnumerator Pair(string name,bool record=false)
            {
                yield return Snap(name,DisplayStyle.PixelArt);
                yield return Snap(name,DisplayStyle.Ascii,record);
            }
            yield return Pair("sign",true);
            yield return player.Filter.VerifyDisplayPaths();
            player.Filter.RenderScale=50;
            yield return Pair("sign-low");
            player.Filter.RenderScale=100;
            player.Warp(layout[Point.Junction].Position-forward*2.70f,0);
            yield return Pair("sign-far");
            Transform hatchStrip=world.Root.Find("ACCESS HATCH").Find(DuctWorld.CoveredStripName);
            Vector3 start=hatchStrip.position - hatchStrip.up * DuctWorld.CoveredStripMountHeight +
                 hatchStrip.right*2.05f+hatchStrip.forward*.16f;
            TestPosition(start, -hatchStrip.right);
            player.LookAt(hatchStrip.position - hatchStrip.up * .52f);
            yield return Pair("hatch",true);
            Quaternion r=player.Camera.transform.rotation;
            for(int i=0;i<6;i++)
            {
                player.AimEyes(r*Quaternion.Euler(i*1.7f,i*5,0));
                yield return Snap("turn"+i,DisplayStyle.Ascii,i==5);
            }
            player.AimEyes(r*Quaternion.Euler(19,35,0));
            yield return Pair("edge",true);
            player.Filter.Fidelity=0;
            yield return Snap("quiet-edge",DisplayStyle.Ascii,true);
            player.Filter.Fidelity=1;player.Filter.Stress=1;
            yield return Pair("shaken",true);
            player.Filter.Stress=0;
            player.AimEyes(r);
            foreach(bool perf in new[]{true,false})
            {
                performanceMode=perf;
                ApplyGraphicsSettings();
                foreach(int scale in new[]{100,90,80,70,60,50})
                {
                    player.Filter.RenderScale=scale;
                    yield return Snap((perf?"fast":"full")+scale,DisplayStyle.PixelArt);
                }
                player.Filter.RenderScale=100;
                yield return Snap(perf?"fast":"full",DisplayStyle.Ascii,true);
            }
            performanceMode=true;ApplyGraphicsSettings();
            for (int i=0;i<4;i++)
            {
                player.AimEyes(r*Quaternion.Euler(0,i*.25f,0));
                yield return Pair("pan"+i);
            }
            player.AimEyes(r);
            player.Filter.Fidelity=0;
            yield return Pair("silent");
            player.Filter.Fidelity=1;
            player.Filter.Mist=1;
            yield return Pair("mist");
            player.Filter.Mist=0;
            player.Filter.Cold=1;
            yield return Pair("cold");
            player.Filter.Cold=0;
            player.Filter.Damage=.9f;
            yield return Pair("damage");
            player.Filter.Damage=0;
            var (at,normal)=world.ReplayStation(Point.Interlock);
            TestPosition(at,-normal);
            yield return Pair("label",true);
            DuctBend bend=layout.Bends[Point.South];
            TestPosition(bend.At(0)-bend.Inward*1.45f,bend.Inward);
            player.LookAt(bend.At(.96f)+Vector3.up*.55f);
            yield return Pair("bend",true);
            TestPosition(world.LooseGrillePosition - Vector3.right * .68f, Vector3.right);
            player.LookAt(world.LooseGrillePosition);
            yield return Pair("intake",true);
            foreach (var (from, to) in new[] {
                (Point.Split, Point.Junction), (Point.ReturnSplit, Point.Ledger),
                (Point.ExhaustSplit, Point.Damper), (Point.IntakeSplit, Point.Backup),
                (Point.Junction, Point.West), (Point.Junction, Point.East), (Point.Ledger, Point.Sump),
                (Point.IntakeSplit, Point.Bypass), (Point.South, Point.ServiceSplit), (Point.North, Point.Audit) })
            {
                Transform section = world.Root.Find(from + " to " + to);
                float length = Vector3.Distance(layout[from].Position, layout[to].Position) - layout.PortInset(from) - layout.PortInset(to);
                Vector3 middle = section.TransformPoint(Vector3.forward * (length * .5f));
                TestPosition(middle - section.forward * .83f, section.forward);
                player.LookAt(middle + section.forward * .22f);
                yield return Pair("floor-" + from + "-" + to);
            }
            StartFanPreview();
            player.Filter.Stress=0;
            lighting.Refresh(player.Transform.position);
            yield return Pair("fan",true);
            Begin(false,announce:false);
            TickOpening(EscapeLength+.97f,false);
            yield return Pair("wake",true);
            TickOpening(2.19f,false);
            yield return Pair("look-back",true);
            Debug.Log("AUDIT COMPLETE");
            Application.Quit(0);
        }

    }

    internal sealed partial class GameplayDisplay
    {
        internal IEnumerator VerifyDisplayPaths()
        {
            foreach (int height in new[] { 540, 720, 768, 900, 1080, 1440, 2160 })
            foreach (bool perf in new[] { true, false })
            {
                int scale = 100;
                while (scale > 50)
                {
                    int next = NextScale(height, DisplayStyle.PixelArt, perf, scale, -1);
                    if (next == scale) break;
                    var a = SceneSize(1280, height, DisplayStyle.PixelArt, perf, scale, out _);
                    var b = SceneSize(1280, height, DisplayStyle.PixelArt, perf, next, out _);
                    if (next > scale || b.y < 144 || b.y >= a.y ||
                        NextScale(height, DisplayStyle.PixelArt, perf, next, 1) != scale)
                        throw new System.Exception("Invalid pixel step " + height + "p at " + scale);
                    scale = next;
                }
            }
            SampleRate(10, 60);
            if (scaleReduction == 0) throw new System.Exception("Adaptive reduction did not start");
            Style = DisplayStyle.PixelArt;
            if (scaleReduction != 0) throw new System.Exception("Stale adaptive scale");
            Style = DisplayStyle.Ascii;
            SampleRate(10, 60);
            PerformanceMode = !PerformanceMode;
            if (scaleReduction != 0) throw new System.Exception("Stale quality scale");
            PerformanceMode = !PerformanceMode;
            bool supported = cellPassSupported;
            var savedAtlas = glyphAtlas;
            var savedMaterial = pixelMaterial;
            try
            {
                cellPassSupported = false;
                activeRenderScale = -1;
                yield return null;
                yield return new WaitForEndOfFrame();
                if (cells != null || !IsAscii || Fallback(Style) == null) throw new System.Exception("Direct ASCII fallback failed");
                glyphAtlas = null;
                yield return null;
                yield return new WaitForEndOfFrame();
                if (IsAscii || Style != DisplayStyle.Ascii || Fallback(Style) == null) throw new System.Exception("Pixel fallback failed");
                glyphAtlas = savedAtlas;
                pixelMaterial = null;
                Style = DisplayStyle.PixelArt;
                yield return null;
                yield return new WaitForEndOfFrame();
                if (!IsAscii || Style != DisplayStyle.PixelArt || Fallback(Style) == null) throw new System.Exception("ASCII fallback failed");
            }
            finally
            {
                pixelMaterial = savedMaterial;
                cellPassSupported = supported;
                glyphAtlas = savedAtlas;
                activeRenderScale = -1;
                Style = DisplayStyle.Ascii;
            }
            Debug.Log("AUDIT verified step sizes, pacing reset, direct and alternate renderer fallbacks");
        }


        internal void AuditCells(string folder,string file)
        {
            if(cells==null) return;
            var before=RenderTexture.active;
            void Write(RenderTexture rt,string suffix,bool linear)
            {
                RenderTexture.active=rt;
                var readback=new Texture2D(rt.width,rt.height,TextureFormat.RGBA32,false,linear);
                readback.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,file+"-"+suffix+".png"),readback.EncodeToPNG());
                Destroy(readback);
            }
            Write(cells,"cells",true);
            var dest=RenderTexture.GetTemporary(Screen.width,Screen.height,0,RenderTextureFormat.ARGB32);
            var inkOff=new Texture2D(AtlasWidth,AtlasHeight,TextureFormat.R8,false,true);
            inkOff.LoadRawTextureData(new byte[AtlasWidth*AtlasHeight]);
            inkOff.Apply(false,true);
            asciiMaterial.SetTexture(AtlasId,inkOff);
            Graphics.Blit(cells,dest,asciiMaterial,DrawGlyphs);
            Write(dest,"no-ink",false);
            asciiMaterial.SetTexture(AtlasId,glyphAtlas);
            RenderTexture.active=before;
            RenderTexture.ReleaseTemporary(dest);
            Destroy(inkOff);
        }

    }
}
