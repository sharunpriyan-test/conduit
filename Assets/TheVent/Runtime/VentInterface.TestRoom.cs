using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private static readonly string[] TestCategories={"Ducts","Ladders","Chases & events","Horror","Practice","Replay","Ghost animations","Endings","Survival trials","Duct haunts"};
        private static readonly int[] HauntShots={67,66,68,52,70,72,71,69,71};
        private static readonly int[] OrdealShots={65,41,68,80,67,41};
        private static readonly string[] HauntNotes={
            "Look down as something pushes against the sheet metal.","Watch the walls move with each breath.",
            "Watch the ceiling as the creature rushes toward you along the duct.","Back away as the creature approaches.",
            "Watch your wrist as you cross the loose intake grille.","Watch the strip light when the power cuts out.",
            "Check the far edge of the bend.","Watch the body cross the junction.","Wait inside the hiding baffle."
        };
        private void TestRoomHud()
        {
            if(!Paint)return;
            Kicker(71,63,"SURVIVAL PRACTICE");
            if(currentTrial==Trial.GhostMotion)DrawGhostPreview();
            if(Vector3.Distance(DuctWorld.TestConsole,player.Transform.position)<2.2f)
                Legend(R(width/2-174,height*.7f,356,52),"OPEN TEST CONSOLE",ControlIcon.E,active:true);
            TestFooter();
        }

        private void TestFooter()
        {
            float x=width-903,y=height-105;
            Legend(R(x,y,136,52),"RESTART",ControlIcon.F1);
            Legend(R(x+154,y,107,52),"OR",ControlIcon.F2);
            Legend(R(x+254,y,184,52),"CONSOLE",ControlIcon.Esc);
            Legend(R(x+453,y,132,52),"EXIT",ControlIcon.F3);
            Legend(R(x+599,y,256,52),player.Filter.RendererName(player.Filter.Style).ToUpperInvariant(),ControlIcon.F4);
        }
        private bool revealTestEndings;
        private bool HideTestEndings => testTab==TestTab.Endings && !revealTestEndings && campaign!=null && campaign.EndingCount<RunStory.Endings.Length;

        private bool NeedsReveal(Trial trial,int variant)
        {
            if(campaign==null || revealTestEndings)return false;
            int result=trial switch
            {
                Trial.Ending=>variant,
                Trial.FanStartup or Trial.Interlock or Trial.FanStrike=>RunStory.TrueEnding,
                Trial.Replay=>(ReplayTrial)variant switch
                {
                    ReplayTrial.Archive=>11,ReplayTrial.Warning=>6,ReplayTrial.Relief=>4,_=>-1
                },
                _=>-1
            };
            return result>=0 && (campaign.unlocks&(1<<result))==0;
        }

        private int TrialCount => testTab switch
        {
            TestTab.Ladders=>layout.Risers.Count*2,
            TestTab.Ordeals=>Lanes.Length-1,
            TestTab.EncountersPlus=>HauntNames.Length-1,
            TestTab.Endings=>RunStory.Endings.Length,
            TestTab.Ghost=>0,
            _=>TestChoices().Length
        };

        private bool StartSelectedTrial()
        {
            if(HideTestEndings || TrialCount==0)return false;
            var selected=TrialRow(Mathf.Clamp(trialIndex,0,TrialCount-1));
            if(NeedsReveal(selected.trial,selected.variant))return false;
            StartTrial(selected.trial,selected.variant);
            return true;
        }

        private (string label,Trial trial,int variant)[] TestChoices() => testTab switch
        {
            TestTab.Ducts=>DuctTrials, TestTab.Horror=>HorrorTrials, TestTab.Practice=>PracticeTrials,
            TestTab.Replay=>ReplayTrials, _=>EncounterTrials
        };
        private (string caption, Trial trial,int variant,int picture) TrialRow(int i)
        {
            switch(testTab)
            {
                case TestTab.Ladders:
                    var shaft=layout.Risers[i/2];
                    return (shaft.Code+"  "+shaft.Title+(i%2==0?" / Up":" / Down"),Trial.Riser,i,i%2==0?32:16);
                case TestTab.Ordeals:
                    return (Lanes[i+1].label,Trial.Ordeal,i+1,OrdealShots[i]);
                case TestTab.EncountersPlus:return (HauntNames[i+1],Trial.Haunt,i+1,HauntShots[i]);
                case TestTab.Endings:return (RunStory.Endings[i].Title,Trial.Ending,i,i);
            }
            var entry=TestChoices()[i];
            int shot=entry.trial switch
            {
                Trial.Chase=>52, Trial.Straight=>65, Trial.Elbow=>12, Trial.Tee=>10,
                Trial.Cross=>9,Trial.Slope=>19,Trial.Opening=>74,Trial.GhostCross=>26,
                Trial.FanStrike or Trial.Interlock or Trial.FanStartup=>14,Trial.Gore=>3,
                Trial.Horror=>(HorrorTrial)entry.variant switch {HorrorTrial.JunctionCross=>26,HorrorTrial.Ladder=>32,HorrorTrial.FanBadge=>33,_=>65},
                Trial.Practice=>entry.variant switch {1=>41,2=>62,3=>52,4=>38,5=>65,6=>12,7=>13,8=>63,_=>37},
                Trial.Replay=>(ReplayTrial)entry.variant switch {ReplayTrial.LooseGrille=>70,ReplayTrial.Warning=>87,ReplayTrial.Relief=>86,_=>85},
                _=>37
            };
            return (entry.label,entry.trial,entry.variant,shot);
        }

        private void TestPanel()
        {
            Plate(22,22);
            if (Paint)
            {
                var filter = player.Filter;
                var size = filter.SceneResolution;
                var grid = filter.GlyphResolution;
                string resolution = size.x + "×" + size.y;
                if (grid.y > 0) resolution += "  /  " + grid.x + "×" + grid.y + " GLYPHS";
                bool changed = Time.unscaledTime < testStyleUntil;
                Legend(R(1168,174,251,53),filter.RendererName(filter.Style).ToUpperInvariant(),ControlIcon.F4,active:changed);
                Print(R(1395,175,422,52),resolution,20,Silver,Letter.Code);
                string notice = filter.Fallback(filter.Style);
                if (changed || notice != null)
                    Print(R(1168,229,630,38),notice ?? "TEST SESSION ONLY",19,Alert,Letter.Code);
            }
            for(int i=0;i<TestCategories.Length;i++)
            {
                if(!Nav(R(125,296+54*i,337,53),TestCategories[i],i==(int)testTab,28))continue;
                testTab=(TestTab)i;
                trialIndex=testTab==TestTab.EncountersPlus?2:0;
                uiFocus=-1;motionScroll=Vector2.zero;
                return;
            }
            if(HideTestEndings)
            {
                Print(R(545,325,1190,73),"Ending spoilers",56,Ice,Letter.Display);
                Paragraph(R(545,431,846,165),"Some endings are still undiscovered. Show all ending previews for this practice session? Your campaign log will stay unchanged.",28,Ash);
                if(Command(545,"SHOW ALL ENDINGS",400,active:true,forward:true,y:633))
                {revealTestEndings=true;uiFocus=-1;return;}
            }
            else if(testTab==TestTab.Ghost)GhostMotionPicker(R(543,292,1244,598));
            else
            {
                int count=TrialCount;
                float step=Mathf.Min(63,626f/count);
                trialIndex=Mathf.Clamp(trialIndex,0,count-1);
                for(int i=0;i<count;i++)
                {
                    var choice=TrialRow(i);
                    Rect r=R(543,303+i*step,529,step);
                    bool preview=Hot(r);
                    bool hidden=NeedsReveal(choice.trial,choice.variant);
                    bool sel=i==trialIndex;
                    Print(R(543,r.y,50,step),(i+1).ToString("00"),19,sel?Alert:Dim,Letter.Code);
                    Print(R(607,r.y,426,step),hidden?"Undiscovered ending":choice.caption,26,preview?Ice:sel?Silver:Ash,preview?Letter.Strong:Letter.Body,glow:preview);
                    if(sel)Sign(Mark.Arrow,1045,r.center.y-13,26,Alert);
                    if(Hit(r))trialIndex=i;
                }
                var active=TrialRow(trialIndex);
                var picture=R(1168,303,618,348);
                if(NeedsReveal(active.trial,active.variant))
                {
                    Photo(picture,"Sealed");
                    Sign(Mark.Lock,1452,436,58,Silver);
                    Print(R(1168,665,622,74),"Ending spoilers",55,Ice,Letter.Display);
                    Paragraph(R(1168,747,610,136),"This test reveals an undiscovered ending. Show all ending previews for this session, or choose another test.",24,Ash);
                    if(Command(1260,"SHOW ALL ENDINGS",540,forward:true)) {revealTestEndings=true;uiFocus=-1;return;}
                }
                else
                {
                    if(active.trial==Trial.Ending)Photo(picture,EndingArt(active.variant));
                    else Still(picture,active.picture);
                    Dot(1198,621,10,Alert);
                    Print(R(1212,601,531,41),TestCategories[(int)testTab].ToUpperInvariant()+"  /  "+(trialIndex+1).ToString("00"),19,Ice,Letter.Code);
                    Print(R(1168,665,622,74),active.caption,57,Ice,Letter.Display);
                    Paragraph(R(1168,747,610,136),testTab==TestTab.EncountersPlus?HauntNotes[trialIndex]:
                        "F1 starts the selected test here. During a test, F1 restarts it and F4 changes the display style.",24,Ash);
                    if(Command(1190,"START  /  "+active.caption.ToUpperInvariant(),619,ControlIcon.F1,forward:true))
                    {StartSelectedTrial();return;}
                }
            }
            if(Command(126,"CLOSE CONSOLE",253,ControlIcon.F2)){cursor(beforeTestPanel);return;}
            if(Command(514,"LEAVE TEST ROOM",300,ControlIcon.F3)){campaign.CloseTestSession();return;}
            if(beforeTestPanel!=View.TestRoom&&Command(827,"WALK THE TEST ROOM",330)){StartTrial(Trial.Room);return;}
            Print(R(380,963,51,58),"OR",18,Silver,Letter.Code);
            if(Command(425,"",56,ControlIcon.Esc))cursor(beforeTestPanel);
        }
    }
}
