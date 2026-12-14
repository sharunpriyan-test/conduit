using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private static readonly (string Title, string File)[] NoticeDocuments =
        {
            ("Asset credits", "Third-Party-Credits"),
            ("Barlow Condensed", "Barlow-OFL"),
            ("IBM Plex Mono", "IBM-Plex-Mono-OFL")
        };

        private View informationReturn, licensesReturn;
        private Vector2 noticeScroll;
        private int noticeDocument;
        private string noticeBody;

        private void OpenAbout()
        {
            informationReturn = view;
            cursor(View.About);
        }

        private void OpenLicenses()
        {
            licensesReturn = view;
            SelectNotice(0);
            cursor(View.Licenses);
        }

        private void SelectNotice(int index)
        {
            noticeDocument = index;
            noticeScroll = Vector2.zero;
            noticeBody = Resources.Load<TextAsset>("Vent/Notices/" + NoticeDocuments[index].File)?.text;
        }

        private void About()
        {
            Plate(19); Photo(R(0,48,1920,208),"HeadingAbout");
            Print(R(126,351,770,35),"EPISODE 01   /   VENTS",21,Alert,Letter.Code);
            Print(R(126,392,791,79),"Waking in the duct",64,Ice,Letter.Display);
            Paragraph(R(126,489,775,218),"She climbed into a damaged vent to escape her pursuer. A blow knocked her unconscious. When she wakes, something is still moving below the torn opening.",30,Ice);
            Paragraph(R(126,693,847,83),"Chart the ducts and uncover 13 possible endings.",25);
            Print(R(126,815,660,36),"CONTENT NOTICE",21,Ash,Letter.Code);
            Paragraph(R(126,856,918,72),"Fictional gore, jumpscares, loud audio and claustrophobic spaces.",23,Ash);
            Print(R(1180,963,614,58),"WINDOWS X64   /   v"+Application.version,20,Ash,Letter.Code,TextAnchor.MiddleRight);
            if(BackButton())cursor(informationReturn);
            else if(Command(307,"CREDITS",211,active:true,forward:true))OpenLicenses();
        }
        private static readonly (string task,string author)[] CreditsList={
            ("Modular Airduct Rectangular 01","James Ray Cock"),("Modular Pipes","Kuutti Siitonen"),
            ("Mounted Fluorescent Lights","Ulan Cabanilla"),("Input Prompts","Kenney"),
            ("Ducting kit","Vitaly Y. Panov"),("Supplied player FBX","First-person body and textures"),("Classic Female Ghost","RamsterZ Animations · poses and motion"),
            ("Enemy / Enemy Run","Supplied Mimic model, textures and crawl"),
            ("Barlow Condensed","The Barlow Project Authors"),("IBM Plex Mono","IBM Corp.")
        };
        private void BackFromLicense()
        {
            if(creditsOverview)cursor(licensesReturn);
            else {creditsOverview=true;uiFocus=-1;pageBegan=Time.unscaledTime;}
        }
        private void Licenses()
        {
            if(creditsOverview)
            {
                Plate(18,18);
                Print(R(126,284,884,38),"ENVIRONMENT & INTERFACE",21,Alert,Letter.Code);
                Print(R(126,577,884,38),"PLAYER & ANIMATION",21,Alert,Letter.Code);
                Print(R(1275,284,510,38),"TYPEFACES",21,Alert,Letter.Code);
                for(int i=0;i<8;i++)
                {
                    float y=i<5?332+45*i:622+45*(i-5);
                    Print(R(126,y,440,43),CreditsList[i].task,24,Ash);
                    Print(R(596,y,650,43),CreditsList[i].author,26,Ice);
                }
                for(int i=8;i<CreditsList.Length;i++)
                {
                    float y=332+120*(i-8);
                    Print(R(1275,y,510,43),CreditsList[i].task,24,Ash);
                    Print(R(1275,y+45,510,43),CreditsList[i].author,26,Ice);
                }
                if(BackButton())BackFromLicense();
                else if(Command(1400,"FULL CREDITS & LICENSES",401,active:true,forward:true))
                {
                    creditsOverview=false;SelectNotice(0);uiFocus=-1;pageBegan=Time.unscaledTime;
                }
                return;
            }
            Plate(20,20);
            for(int i=0;i<NoticeDocuments.Length;i++)
                if(Nav(R(126,308+i*66,490,59),NoticeDocuments[i].Title,i==noticeDocument,28))SelectNotice(i);
            Print(R(660,306,1100,36),NoticeDocuments[noticeDocument].Title.ToUpperInvariant(),21,Alert,Letter.Code);
            Print(R(660,347,1110,73),noticeDocument==0?"Third-party credits":"SIL Open Font License 1.1",57,Ice,Letter.Display);
            var area=R(659,437,1136,461);
            bodyText.fontSize=UiSize(26);bodyText.wordWrap=true;
            uiContent.text=noticeBody;
            float h=Mathf.Max(461,bodyText.CalcHeight(uiContent,1060)+40);
            if(Event.current.type==EventType.KeyDown && Event.current.keyCode is KeyCode.PageDown or KeyCode.PageUp)
                noticeScroll.y+=Event.current.keyCode==KeyCode.PageDown?399:-399;
            noticeScroll.y=Mathf.Clamp(noticeScroll.y,0,h-461);
            noticeScroll=GUI.BeginScrollView(area,noticeScroll,R(0,0,1060,h));
            Paragraph(R(0,0,1060,h),noticeBody,26);
            GUI.EndScrollView();
            if(BackButton())BackFromLicense();
            Legend(R(1400,963,406,58),"SCROLL  /  PGUP  PGDN",ControlIcon.MouseWheel);
        }
    }
}
