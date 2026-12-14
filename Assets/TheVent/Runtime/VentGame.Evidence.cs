using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum Clue { Ledger, Tape, Badge, BadgeMatch, Statement, Cut, Sent }
        private static readonly string[] EvidenceText =
        {
            "R05 ledger   Previous participants are listed by number. Every entry is crossed out.",
            "I08 record   The trial record is stamped 04.",
            "X05 badge   The number stamped into the badge is 04.",
            "Matching numbers   The badge at X05 belongs to the participant in record 04.",
            "Record copy   The trial file shows a space reserved for the current participant.",
            "Destroyed record   The archive went dark, but the trial kept running.",
            "Filed record   The archive placed the newest participant beneath the others.",
        };
        private static readonly string[] EndingEvidence =
        {
            "Someone climbed up the ladder from below.",
            "Breathing came from behind the blind return.",
            "The reflection moved on its own.",
            "The camera recorded movement after the participant stopped.",
            "The louver overlooks the next crawl route.",
            "Pressure was redirected into an occupied duct.",
            "The viewers crossed out a participant number.",
            "The false exit opened onto another occupied duct.",
            "Every victim escaped through the same breach.",
            "Something tapped from the far side of the sealed cold trap.",
            "Something stayed still inside the lined pocket longer than the participant.",
            "The archive listed no survivors.",
            "The gate sealed after the fan impact.",
        };
        private static readonly int[] RelatedEnding = { 2, 11, 8, 1, 11, 12, 8, 6, 11, 10, 9, 12, 11 };
        private readonly int[] endingRuns = new int[RunStory.Endings.Length];
        private int evidenceFlags;
        private float clueTime;
        private int clueNotification;
        private readonly System.Collections.Generic.Queue<int> pendingClues=new();
        private void TickNotifications(float dt)
        {
            if(radioMap || SurveyBlocked)
            {
                if(clueTime>elapsed-dt)clueTime+=dt;
                if(!radioMap)noticeTime-=dt;
                return;
            }
            if(elapsed>=clueTime && pendingClues.Count>0) ShowNextClue();
            if(elapsed>=clueTime)noticeTime-=dt;
        }

        private void ShowNextClue()
        {
            clueNotification=pendingClues.Dequeue();
            clueTime=elapsed+5;
        }

        // Keep original save slots so older badge matches and archive decisions retain their meaning.
        private static int ClueBit(Clue clue) => 1 << (clue switch
        {
            Clue.BadgeMatch => 5, Clue.Statement => 7, Clue.Cut => 8, Clue.Sent => 9,
            _ => (int)clue
        });
        private bool HasClue(Clue clue) => (evidenceFlags & ClueBit(clue)) != 0;

        private void LoadEvidence()
        {
            int saved = PlayerPrefs.GetInt(SaveKey + "caseEvidence");
            evidenceFlags = saved & (ClueBit(Clue.Ledger) | ClueBit(Clue.Tape) | ClueBit(Clue.Badge) |
                ClueBit(Clue.BadgeMatch) | ClueBit(Clue.Statement) | ClueBit(Clue.Cut) | ClueBit(Clue.Sent));
            if (saved != evidenceFlags && CanSaveMemory)
                PlayerPrefs.SetInt(SaveKey + "caseEvidence", evidenceFlags);
            string[] counts = PlayerPrefs.GetString(SaveKey + "endingRuns", "").Split(',');
            for (int i = 0; i < endingRuns.Length; i++)
            {
                int count = i < counts.Length && int.TryParse(counts[i], out int stored) ? stored : 0;
                endingRuns[i] = Mathf.Clamp(count, (unlocks & (1 << i)) != 0 ? 1 : 0, 9999);
            }
        }

        private void CollectClue(Clue clue)
        {
            if (campaign != null) return;
            RecordPlaytestClue(clue.ToString());
            if (HasClue(clue)) return;
            evidenceFlags |= ClueBit(clue);
            if(pendingEnding>=0)resultClue=(int)clue;
            pendingClues.Enqueue((int)clue);
            if(elapsed>=clueTime)ShowNextClue();
            if (!automated && !playtestMode)
            {
                PlayerPrefs.SetInt(SaveKey + "caseEvidence", evidenceFlags);
                PlayerPrefs.Save();
            }
        }

        private int SuggestedEnding(int current)
        {
            int preferred = RelatedEnding[current];
            if ((unlocks & (1 << preferred)) == 0) return preferred;
            for (int i = 0; i < endingRuns.Length; i++)
                if ((unlocks & (1 << i)) == 0) return i;
            return -1;
        }

        private bool reviewingInRun, reviewingEndingClue;
        private int resultClue=-1;

        private bool CanInspectClue()
        {
            return campaign==null && !SurveyBlocked && elapsed<clueTime && HasClue((Clue)clueNotification) &&
                pendingEnding<0 && !fanPull && !hiding && !player.Climbing && action.Verb==null &&
                laneHint==null && !blackoutActive && !coldLane && !purgeLane &&
                player.NearbyRiser().Item1==null &&
                (world.LooseGrillePosition-player.Transform.position).sqrMagnitude>=3.5f;
        }

        private void InspectClue()
        {
            reviewClue=clueNotification;
            clueTime=0;
            reviewingInRun=true;
            returnView=View.Crawl;
            cursor(View.Evidence);
        }

        private void LeaveClue()
        {
            if(reviewingEndingClue)
            {
                reviewingEndingClue=false;
                cursor(View.Ending);
                return;
            }
            if(!reviewingInRun && archiveSelection<0)archiveSelection=FirstReport();
            cursor(reviewingInRun?View.Crawl:View.Archive);
            reviewingInRun=false;
        }
    }
}
