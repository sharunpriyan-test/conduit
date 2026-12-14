using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private void EpisodeScreens()
        {
            if (view == View.Episodes)
            {
                Plate(15,15);
                Rect entry = R(137,431,518,133), back = R(125,952,166,68);
                if (homePointerKnown && uiMove)
                {
                    if (Hover(entry)) listSelection = HomeItem.Vents;
                    else if (Hover(back)) listSelection = HomeItem.Back;
                }
                if (Paint) homePointerKnown = true;
                bool active = listSelection == HomeItem.Vents;
                Print(entry, "1. vents",121,active?Ice:Ash,Letter.Display,glow:active);
                Sign(Mark.Arrow,184+Measure("1. vents",121,Letter.Display),470,53,active?Ice:Dim);
                ProgressCount(EndingCount,13,138,581,"",false);
                Print(back,"Back",29,active?Ash:Ice,active?Letter.Body:Letter.Strong,glow:!active);
                if (Hit(entry)) OpenHomeItem(HomeItem.Vents);
                else if (Hit(back)) OpenHomeItem(HomeItem.Back);
                return;
            }
            var items = MenuItems;
            if (homePointerKnown && uiMove)
                for (int j=0;j<items.Length;j++)
                    if (Hover(R(137,451+j*75,406,64))) episodeSelection = items[j].Item;
            if (Paint) homePointerKnown = true;
            bool hard=episodeSelection==HomeItem.Nightmare && EndingCount==13;
            Plate(hard?17:16);
            Photo(R(1600,48,256,100),"Wordmark");
            Photo(R(96,145,604,292),"Vents");
            for(int i=0;i<items.Length;i++)
            {
                var entry=items[i];
                Rect row=R(137,451+i*75,406,64);
                bool selected=episodeSelection==entry.Item;
                Print(row,entry.Label,36,selected?Ice:Ash,selected?Letter.Strong:Letter.Body,glow:selected);
                if(!Hit(row))continue;
                episodeSelection=entry.Item;
                OpenHomeItem(entry.Item);
                return;
            }
            ProgressCount(EndingCount,13,126,955,"",false);
            if(hard)
            {
                Print(R(994,918,800,37),"NIGHTMARE",21,Alert,Letter.Code,TextAnchor.MiddleRight);
                Print(R(898,960,896,53),"Shorter reaction times. More frequent hunts.",26,Silver,align:TextAnchor.MiddleRight);
            }
        }

        private void SetAbandon(bool check)
        {
            confirmAbandon=check;
            uiFocus=-1;uiCount=0;
            pauseItem=0;
            GradePause();
            pageBegan=Time.unscaledTime;
        }
        private void KeepPlaying()
        {
            confirmAbandon=false;
            cursor(View.Crawl);
        }

        private static readonly string[] PauseActions={"Resume crawl","Options","Controls","Ending log","Abandon run"};
        private void Pause()
        {
            if(Paint)
            {
                if(!pauseGrade || !pauseGrade.IsCreated())SnapshotPause();
                GUI.DrawTexture(R(0,0,1920,1080),pauseGrade,ScaleMode.StretchToFill,false);
            }
            if(confirmAbandon)
            {
                if(Paint)GUI.DrawTextureWithTexCoords(R(350,300,1220,234),Art("Confirm"),R(0,114f/348f,1,234f/348f),true);
                Print(R(339,544,1242,48),"You’ll lose your position, station progress and route markings.",27,Ice,align:TextAnchor.MiddleCenter);
                Print(R(339,592,1242,46),playtestMode?"Clues and endings stay in this playtest session.":"Recovered clues and endings stay in your log.",25,Silver,align:TextAnchor.MiddleCenter);
                Rect keep=R(720,667,229,68),leave=R(1010,667,233,68);
                if(Nav(keep,"Keep playing",uiFocus<0&&!Hover(leave)))
                {
                    KeepPlaying();
                }
                else if(Nav(leave,"Abandon run",tint:new Color(.93f,.62f,.59f)))
                {
                    ClosePlaytestLog("abandon");
                    cursor(View.Menu);
                }
                return;
            }
            Photo(R(88,96,660,300),"Paused");
            for(int i=0;i<PauseActions.Length;i++)
            {
                bool abandon=i==4;
                Rect row=R(140,408+i*71+(abandon?50:0),380,64);
                if(Hot(row))pauseItem=i;
                if(!Nav(row,PauseActions[i],uiFocus<0&&pauseItem==i,abandon?30:35,abandon?new Color(.76f,.59f,.59f):Ash))continue;
                switch(i)
                {
                    case 0:cursor(View.Crawl);break;
                    case 1:OpenSettings();break;
                    case 2:OpenSettings(SettingsPage.Controls);break;
                    case 3:Open(View.Archive);break;
                    case 4:SetAbandon(true);break;
                }
                return;
            }
            string mode = nightmare ? "NIGHTMARE" : "STANDARD";
            string challenge=TrialObjective;
            bool held = challenge==null && resumeHold && action.Verb!=null;
            Print(R(140,840,876,38),mode+"    /    "+(held?"INTERACTION PAUSED":challenge!=null?"ACTIVE TRIAL":"CURRENT OBJECTIVE"),21,Alert,Letter.Code);
            Paragraph(R(140,889,954,150),held ? $"Hold E to continue  ·  {action.Verb}  ({Mathf.FloorToInt(100*useTime/action.Hold)}%)" : (challenge??objective),26,Silver);
            Location(1600,977);
            RectBox(R(1634,963,1,28),Hairline);
            Sign(Mark.Timer,1666,964,26,Silver);
            Print(R(1706,953,150,48),Clock(elapsed),24,Silver,Letter.Code);
        }
        private void Location(float right,float y)
        {
            if(!Paint)return;
            string id=layout[position].Mark;
            string place=id.Substring(3).Trim();
            float w=Measure(place,23,Letter.Code);
            Print(R(right-w-91,y-21,70,42),id.Substring(0,3),23,Alert,Letter.Code);
            Print(R(right-w-1,y-21,w+2,42),place,23,Silver,Letter.Code);
        }
    }
}
