using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private static readonly string[] Locations={"A00  /  TORN ENTRANCE","R04  /  BLIND RETURN","R06  /  MIRROR","CAM 01  /  LAST FRAME",
            "X06  /  RELIEF LOUVER","X07  /  PURGE","I04  /  INSPECTION SLIT","I06  /  FALSE EXIT","I07  /  READING BAY    ·    FOUND AT I08","S03  /  COLD RUN",
            "S06  /  QUIET POCKET","X09  /  ARCHIVE","X04  /  AUTOMATIC EXHAUST"};
        private static readonly string[] EvidenceNames={"Trial ledger","Trial record","Inspection badge",
            "Matching numbers","Record copy","Destroyed record","Filed record"};
        private static readonly string[] EvidenceLocations={"R05","I08","X05","X05  /  I08","I07  /  READING BAY","X09  /  ARCHIVE","X09  /  ARCHIVE"};
        private static readonly int[] EvidencePhotos={81,82,83,83,84,85,85};
        private bool ArchiveInRun => returnView is View.Pause or View.Crawl;
        private bool CanLaunchReplay(int index) => !ArchiveInRun && CanReplayEnding(index);
        private string ReportBody(int index)
        {
            if(index!=11)return RunStory.Endings[index].Report;
            bool cut=HasClue(Clue.Cut), filed=HasClue(Clue.Sent);
            if(cut && filed)return "Destroyed — The archive went dark. Another trial began.\nFiled — Your name appeared beneath those of the previous participants.";
            return cut ? CutReport : filed ? SendReport : RunStory.Endings[index].Report;
        }
        private int FirstReport()
        {
            if(view==View.Ending && ending>=0)return ending;
            for(int i=0;i<13;i++)if((unlocks&(1<<i))!=0)return i;
            return 0;
        }
        private bool FileRow(Rect r,string code,string name,bool selected,bool locked=false,bool evidence=false)
        {
            bool bright=selected;
            bool hover=Hot(r);
            Print(R(r.x,r.y,62,r.height),code,20,bright?Alert:Dim,Letter.Code);
            float start=r.x+(evidence?91:69);
            if(locked&&!bright&&!hover)Slice(R(start,r.center.y-7,140+code[1]%4*20,14),770,10,216,40,Color.white);
            else Print(R(start,r.y,380,r.height),locked?"Unrecovered":name,evidence?27:26,
                hover?Ice:bright?Silver:Ash,hover||bright?Letter.Strong:Letter.Body,glow:hover);
            Sign(bright?Mark.Arrow:locked?Mark.Lock:Mark.File,r.xMax-23,r.center.y-11,22,bright?Alert:Dim);
            return Hit(r);
        }
        private void ReportDetail(int picture,string stamp,string label,string number,string heading,string message,bool evidence)
        {
            var photo=R(802,260,988,361);
            if(!Paint)return;
            if(picture>=0)
            {
                if (evidence) Still(photo,picture);
                else GUI.DrawTextureWithTexCoords(photo,Art(EndingArt(picture)),
                    R(.21f,.245f,.79f,.52f),false);
                Photo(photo,evidence?"Evidence":"Classified");
                float w=Measure(stamp,20,Letter.Code)+36;
                RectBox(R(818,274,w,40),new Color(.02f,.04f,.065f,.92f));
                Print(R(834,274,w-24,40),stamp,20,Ice,Letter.Code);
            }
            else
            {
                Photo(photo,"Sealed");
                Sign(Mark.Lock,1271,390,50,Ash);
                Print(R(820,456,952,50),"REPORT UNAVAILABLE",22,Ash,Letter.Code,TextAnchor.MiddleCenter);
            }
            Print(R(802,647,520,36),label,21,Alert,Letter.Code);
            Print(R(1300,647,490,36),number,21,Ash,Letter.Code,TextAnchor.MiddleRight);
            Print(R(802,685,1002,79),heading,65,Ice,Letter.Display);
            Paragraph(R(802,772,986,173),message,message.Length>200?23:26);
        }
        private void Archive()
        {
            Plate(10,10);
            ProgressCount(EndingCount,13,1384,150,"RECOVERED");
            for(int i=0;i<RunStory.Endings.Length;i++)
            {
                bool known=(unlocks&(1<<i))!=0;
                Rect r=R(126,285+48*i,521,48);
                if(FileRow(r,(i+1).ToString("00"),RunStory.Endings[i].Title,archiveSelection==i,!known))
                {
                    archiveSelection=i;
                    WritePlaytest(known?"report_viewed":"hint_viewed",(i+1).ToString("00"));
                }
            }
            int current=Mathf.Clamp(archiveSelection,0,12);
            bool found=(unlocks&(1<<current))!=0;
            var item=RunStory.Endings[current];
            ReportDetail(found?current:-1,Locations[current],found?"RECOVERED REPORT":"ROUTE HINT",
                $"FILE   /   {current+1:00}",found?item.Title:$"Ending {current+1:00}",found?ReportBody(current):item.Hint,false);
            if(BackButton()){cursor(returnView);return;}
            if(Command(292,"EVIDENCE FILE",289,icon:Mark.Folder))
            {
                WritePlaytest("evidence_viewed","case file");
                reviewingInRun=false;
                reviewClue=0;
                while(reviewClue<EvidenceNames.Length-1&&!HasClue((Clue)reviewClue))reviewClue++;
                if(evidenceFlags==0)reviewClue=0;
                cursor(View.Evidence);
                return;
            }
            if(found && ArchiveInRun)
                Print(R(815,964,974,60),"REPLAY AVAILABLE FROM VENTS AFTER THIS RUN",20,Ash,Letter.Code,TextAnchor.MiddleRight);
            else if(found && CanLaunchReplay(current))
            {
                Print(R(784,964,484,60),"STANDARD DIFFICULTY",20,Ash,Letter.Code,TextAnchor.MiddleRight);
                if(Command(1330,"REPLAY  /  "+item.Title.ToUpperInvariant(),470,active:true,forward:true))
                    Begin(true,announce:false,endingReplay:current);
            }
            else if(!found)Print(R(1224,964,570,60),"TITLE HIDDEN UNTIL RECOVERED",20,Ash,Letter.Code,TextAnchor.MiddleRight);
        }

        private void EvidenceFile()
        {
            if(reviewingInRun || reviewingEndingClue)
            {
                Plate(12);
                Photo(R(1600,48,256,100),"Wordmark");
                Kicker(125,82,reviewingEndingClue?"EPISODE 01   /   RUN COMPLETE":"EPISODE 01   /   PAUSED");
                Print(R(120,113,956,127),"Evidence file",108,Ice,Letter.Display);
            }
            else Plate(12,12);
            int count=0;
            for(int i=0;i<EvidenceNames.Length;i++)
            {
                bool known=HasClue((Clue)i);
                if(known)count++;
                string code=(i+1).ToString("00");
                if(FileRow(R(126,313+76*i,521,76),code,EvidenceNames[i],reviewClue==i,!known,true))reviewClue=i;
            }
            ProgressCount(count,EvidenceNames.Length,1384,150,"CLUES");
            bool found=HasClue((Clue)reviewClue);
            string wording=EvidenceText[reviewClue];
            ReportDetail(found?EvidencePhotos[reviewClue]:-1,"CAM 01    /    "+EvidenceLocations[reviewClue],
                found?"OBSERVATION":"MISSING EVIDENCE",$"ENTRY   /   {reviewClue+1:00}",found?EvidenceNames[reviewClue]:"Unrecovered",
                found?wording.Substring(wording.IndexOf("   ",System.StringComparison.Ordinal)+3):
                    "Inspect the ledger, trial record, badge and archive during a run.",true);
            string back=reviewingEndingClue?"BACK TO RESULT":reviewingInRun?"RESUME CRAWL":"BACK TO ENDING LOG";
            if(Command(126,back,412,ControlIcon.Esc)) LeaveClue();
            else if(reviewingInRun && Command(1488,"ENDING LOG",302,forward:true))
            {
                reviewingInRun=false;
                if(archiveSelection<0)archiveSelection=FirstReport();
                cursor(View.Archive);
            }
        }
        private void OpenResultClue()
        {
            reviewClue=resultClue;
            reviewingEndingClue=true;
            reviewingInRun=false;
            Open(View.Evidence);
        }

        private static string EndingArt(int id) => id == 0 ? "Backdrop13" : "Final" + id;

        private void EndCard()
        {
            var item=RunStory.Endings[ending];
            var background = R(0,0,1920,1080);
            if (ending is 2 or 4 or 6 or 8 or 11)
            {
                if (Paint) GUI.DrawTextureWithTexCoords(background, Art(EndingArt(ending)), R(.005f,.14f,.72f,.72f), false);
                RectBox(background, new Color(.008f,.024f,.051f,.52f));
            }
            else
            {
                Photo(background,EndingArt(ending));
                if (ending == 3) RectBox(background, new Color(.009f,.022f,.045f,.27f));
            }
            bool test=campaign!=null;
            Kicker(134,209,$"ENDING {ending+1:00}   /   13"+(test?"    TEST PREVIEW":ending==RunStory.TrueEnding?"    TRUE ENDING":""));
            Print(R(128,254,986,165),item.Title,152,Ice,Letter.Display);
            string body=ending==11&&archiveChoiceMade?(archiveCut?CutReport:SendReport):item.Report;
            Paragraph(R(134,454,707,243),body,32);
            Sign(Mark.File,134,718,27,Alert);
            Print(R(181,710,891,41),test?"TEST PREVIEW":wasNewEnding?"NEW REPORT RECOVERED":"REPORT ALREADY RECOVERED",
                21,Alert,Letter.Code);
            if(test)
            {
                if(Command(126,"REPEAT TEST",290,ControlIcon.F1,true))StartTrial(currentTrial,trialVariant);
                else if(Command(463,"TEST CONSOLE",308,ControlIcon.F2))OpenTestPanel();
                else if(Command(1400,"WALK THE TEST ROOM",390,forward:true))StartTrial(Trial.Room);
                return;
            }
            Print(R(126,897,836,40),"REPLAYS AND NEW RUNS   /   STANDARD",19,Ash,Letter.Code);
            int next=SuggestedEnding(ending);
            if(resultClue>=0 && Command(134,"NEW EVIDENCE  /  "+EvidenceNames[resultClue].ToUpperInvariant(),790,active:true,icon:Mark.File,forward:true,y:785))
            {
                OpenResultClue();
                return;
            }
            if(resultClue<0 && !wasNewEnding && next>=0) Paragraph(R(134,769,887,122),"Next lead    "+RunStory.Endings[next].Hint,23,Ash);
            if(Command(126,HasServiceStart()?"CHOOSE A STARTING POINT":"RETURN TO JUNCTION",374,active:resultClue<0,forward:true))
            {
                if(HasServiceStart()) Open(View.ServiceStarts);else Begin(true);
            }
            else if(Command(524,"ENDING LOG",173))Open(View.Archive);
            else if(Command(717,"NEW RUN",153)) {nightmare=false;Begin(false);}
            else if(Command(1576,"MAIN MENU",230,ControlIcon.Esc))cursor(View.Menu);
        }
        private void ServiceStartMenu()
        {
            Plate(14,14);
            int lockedPreview=-1;
            Print(R(128,306,530,48),"STANDARD DIFFICULTY",21,Silver,Letter.Code);
            for(int i=-1;i<ServiceStarts.Length;i++)
            {
                var rect=R(128,395+(i+1)*72,401,62);
                string name=i<0?"Main junction":ServiceStarts[i].name.Split('/')[0].Trim();
                bool available=i<0||ServiceStartAvailable(i);
                if(!available)
                {
                    bool preview=Hot(rect);
                    if(Hit(rect)||preview)lockedPreview=i;
                    Print(rect,name,33,preview?Silver:Dim);
                    Sign(Mark.Lock,443,rect.y+18,24,Dim);
                    continue;
                }
                bool chosen=i==branchIndex;
                Print(rect,name,35,Hot(rect)?Ice:chosen?Silver:Ash,chosen||Hot(rect)?Letter.Strong:Letter.Body,glow:Hot(rect));
                if(chosen)Sign(Mark.Check,505,rect.y+18,25,Alert);
                if(Hit(rect))branchIndex=i;
            }
            string info=branchIndex<0?"Choose a route at A03.":ServiceStarts[branchIndex].objective;
            Print(R(1110,689,665,45),branchIndex<0?"A03   /   MAIN JUNCTION":layout[ServiceStarts[branchIndex].branch].Mark,22,Alert,Letter.Code);
            Paragraph(R(1110,746,680,180),info,30,Ice);
            string target=branchIndex<0?"MAIN JUNCTION":ServiceStarts[branchIndex].name.Split('/')[0].Trim().ToUpperInvariant();
            if(lockedPreview>=0)
            {
                string branch=ServiceStarts[lockedPreview].name.Split('/')[0].Trim();
                Paragraph(R(128,861,932,96),"Recover an ending on the "+branch+" route to unlock this start.",24,Silver);
            }
            if(BackButton())cursor(returnView);
            else if(Command(1410,"START  /  "+target,392,active:true,forward:true))
            {
                if(branchIndex<0||ServiceStartAvailable(branchIndex))Begin(true,serviceStart:branchIndex);
            }
        }
    }
}
