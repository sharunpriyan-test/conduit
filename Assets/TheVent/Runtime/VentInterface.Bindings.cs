using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private static readonly string[] BindingTabs={"Movement","Survival","Map","Test room"};
        private static readonly int[] FirstBinding={6,4,0,1};
        private static readonly (string action,string keys,int shot,string help)[][] Bindings={
            new (string,string,int,string)[]{
                ("Crawl","W A S D | Up Left Down Right",9,"Use WASD or the arrow keys to crawl forward, backward or sideways."),
                ("Skip wake-up","Space",74,"Press Space during the opening to start crawling immediately."),
                ("Look around","MouseMove",12,"Move the mouse to look around the duct."),
                ("Look over your shoulder","C | MouseRight",56,"Look behind you while moving. Set your preferred hold or toggle mode in Input."),
                ("Hurry forward","Shift",37,"Hold while moving forward. Moving quickly makes more noise and uses stamina."),
                ("Flatten under low panels","Ctrl",41,"Hold to lower your body until you clear the obstruction."),
                ("Grab the rungs","E",16,"At a marked riser, face the rungs and take hold. Use W to continue and S to reverse."),
                ("Climb up or down","W S",32,"Continue along the shaft or reverse to the previous landing.")
            },
            new (string,string,int,string)[]{
                ("Enter or leave a hiding baffle","Q",13,"Hide inside a blue-lit baffle. Press again to come out."),
                ("Quiet your breathing","Space",65,"Hold while motionless in darkness."),
                ("Listen toward a branch","L",9,"Stop at a junction, face a branch and hold L. Both display styles show the exit directions and route codes while you listen."),
                ("Mark a branch","G",37,"Face a passage at a junction to place or remove a route mark."),
                ("Inspect recovered clue","E",83,"Press E while the evidence prompt is visible. Each discovery is saved in the evidence file."),
                ("Use a station","E",41,"Hold E at a station until the progress bar fills. Pausing preserves your progress."),
                ("Archive decision","Y | N",85,"When the choice appears, press Y to destroy the record or N to file it."),
                ("Secure or release the grille","E",70,"Press E to secure or release a loose grille."),
                ("Set a delayed decoy","X",70,"Trigger a delayed rattle at a loose grille."),
                ("Pause","Esc",9,"Pause your run or return to the previous page.")
            },
            new (string,string,int,string)[]{
                ("Open or close map","Tab",0,"Time keeps running on the map. Pursuers can still reach you. Timed trials lock the map."),
                ("Pan","MouseLeft | MouseMiddle",0,"Drag to pan. Use the middle button with the route pencil active."),
                ("Orbit in 3D","MouseRight",0,"Right-drag on the floor plan to switch to the 3D cutaway and orbit the ducts."),
                ("Zoom","MouseWheel",0,"Scroll to zoom near the pointer."),
                ("Toggle route pencil","P",0,"Enable or disable drawing on the map."),
                ("Draw a route","MouseLeft",0,"Drag along surveyed ducts with the pencil active."),
                ("Undo last stroke","Z",0,"Remove your most recent pencil stroke."),
                ("Reset to floor plan","Home",0,"Fit the entire route and return to the floor plan."),
                ("Close map","Esc",0,"Put the survey away.")
            },
            new (string,string,int,string)[]{
                ("Enter or leave test room","F3",21,"Pause your run to test a passage or scene. Press again to return."),
                ("Start or restart test","F1",68,"In the console F1 starts the selected test. During a test it restarts that test. Use Enter to play a highlighted ghost animation."),
                ("Open or close console","F2 | Esc",21,"In practice, F2 or Esc opens and closes the test console. F3 returns to your paused run."),
                ("Use a nearby console","E",21,"Approach the test console and press the interact key."),
                ("Display style","F4",11,"Switch between Pixel Art and ASCII while testing. Your campaign keeps its own setting.")
            }
        };
        private void SelectControlGroup(int group)
        {
            controlsIndex=group;optionFocus=FirstBinding[group];
        }
        private void ControlSettings()
        {
            Plate(controlsIndex==3?9:6,6);
            for(int i=0;i<(playtestMode?3:4);i++)
                if(Nav(R(125,294+i*65,309,57),BindingTabs[i],i==controlsIndex,29)) SelectControlGroup(i);
            var rows=Bindings[controlsIndex];
            if(optionFocus>=rows.Length)optionFocus=FirstBinding[controlsIndex];
            for(int i=0;i<rows.Length;i++)
            {
                float step=Mathf.Min(68,616f/rows.Length);
                Rect at=R(529,284+step*i,692,step);
                if(Hot(at))optionFocus=i;
                if(i==0)RectBox(R(at.x,at.y,692,1),Hairline);
                RectBox(R(at.x,at.yMax-1,692,1.3f),Hairline);
                bool selected=Hot(at)||(i==optionFocus && uiFocus<0 && pointerSlot<0);
                int keyCount=1;
                foreach(char c in rows[i].keys)if(c==' ')keyCount++;
                Print(R(at.x,at.y,at.width-48*keyCount-13,step),rows[i].action,26,selected?Ice:Silver,
                    selected?Letter.Strong:Letter.Body,glow:selected);
                if(Paint)
                {
                    string[] keys=rows[i].keys.Split(' ');
                    float x=at.xMax;
                    for(int k=keys.Length-1;k>=0;k--)
                    {
                        x-=48;
                        if(keys[k]=="|")Print(R(x,at.y,48,step),"OR",17,Dim,Letter.Code,TextAnchor.MiddleCenter);
                        else DrawControlIcon(R(x+5,at.center.y-20,40,40),System.Enum.Parse<ControlIcon>(keys[k]),Ice);
                    }
                }
                if(Hit(at))optionFocus=i;
            }
            var item=rows[optionFocus];
            var still=R(1307,284,483,272);
            if(item.shot!=0)Still(still,item.shot);
            else if(optionFocus==2)Photo(still,"Orbit");
            else Photo(still,"SurveyHelp"+(optionFocus is 4 or 5 or 6?2:optionFocus is 1 or 3?1:0));
            Print(R(1307,580,488,62),item.action,43,Ice,Letter.Display);
            Paragraph(R(1307,649,483,235),item.help,24,Ash);
            if(BackButton())LeaveOptions();
        }
    }
}
