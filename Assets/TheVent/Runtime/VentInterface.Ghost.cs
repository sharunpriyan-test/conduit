using System;
using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private AdaMotionLibrary.Clip ghostPreview;
        private float ghostPreviewTime;
        private string motionFilter = string.Empty;
        private Vector2 motionScroll;

        private void StartGhostPreview(int index)
        {
            ghostPreview = adaMotion.Clips[index];
            ghostPreviewTime = 0;
            TestPosition(DuctWorld.TestRoomSpawn - Vector3.forward * .58f, Vector3.forward);
            ghost.Root.SetPositionAndRotation(DuctWorld.TestRoomOrigin + Vector3.forward * .4f, Quaternion.Euler(0, 196, 0));
            SampleAda(ghostPreview, 0, 2.65f, 3.35f);
            ghost.Root.gameObject.SetActive(true);
            cursor(View.TestRoom);
        }

        private void TickGhostPreview(float dt)
        {
            ghostPreviewTime = Mathf.Repeat(ghostPreviewTime + dt, ghostPreview.Duration + .52f);
            SampleAda(ghostPreview, ghostPreviewTime / ghostPreview.Duration, 2.65f, 3.35f);
        }

        private void DrawGhostPreview()
        {
            var panel = new Rect(71, 118, 740, 93);
            Text(new Rect(72, 120, 720, 39), ghostPreview.DisplayName, 24, paper);
            Text(new Rect(72, 163, 720, 36), $"{Mathf.Min(ghostPreviewTime, ghostPreview.Duration):F1} / {ghostPreview.Duration:F1} s", 21, Ash);
            RectBox(new Rect(71, panel.yMax - 3, (panel.width - 2) * Mathf.Clamp01(ghostPreviewTime / ghostPreview.Duration), 2), Alert);
        }

        private int motionMatches;
        private int MotionFirst => TestCategories.Length+1;
        private bool HandleMotionNavigation(Event e)
        {
            int first=MotionFirst, last=first+motionMatches-1;
            if(GUI.GetNameOfFocusedControl()=="MotionFilter")
            {
                if(e.keyCode is not (KeyCode.Tab or KeyCode.DownArrow or KeyCode.UpArrow or KeyCode.Return or KeyCode.KeypadEnter))return true;
                GUI.FocusControl(null);
                uiFocus=e.keyCode==KeyCode.UpArrow || e.shift?(int)TestTab.Ghost:first;
            }
            else if(uiFocus>=first && uiFocus<=last)
            {
                int next=e.keyCode switch
                {
                    KeyCode.LeftArrow=>uiFocus-1,
                    KeyCode.RightArrow=>uiFocus+1,
                    KeyCode.DownArrow=>uiFocus+2,
                    KeyCode.UpArrow=>uiFocus-2,
                    KeyCode.Home=>first, KeyCode.End=>last,
                    KeyCode.PageDown=>Mathf.Min(last,uiFocus+16),
                    KeyCode.PageUp=>Mathf.Max(first,uiFocus-16),
                    _=>-2
                };
                if(next==-2)return false;
                uiFocus=Mathf.Clamp(next,first-1,last+1);
            }
            else return false;
            e.Use();
            return true;
        }

        private static float ScrollToMotion(int match,float scroll,float height)
        {
            float row=match/2*57;
            return Mathf.Max(0,Mathf.Clamp(scroll,row+49-height,row));
        }

        private void GhostMotionPicker(Rect area)
        {
            Print(R(area.x,area.y,263,51),"Find animation",26,Silver);
            bool focusFilter=uiFocus==uiOrder++;
            searchText.fontSize=UiSize(24);
            if(focusFilter && Paint)Dot(area.x-13,area.y+25,7,Alert);
            GUI.SetNextControlName("MotionFilter");
            string filter = GUI.TextField(R(area.x+262,area.y,610,51),motionFilter,48,searchText);
            if(focusFilter && uiActivate)
            {
                GUI.FocusControl("MotionFilter");
                uiActivate=false;
            }
            RectBox(R(area.x+262,area.y+50,610,2),focusFilter||GUI.GetNameOfFocusedControl()=="MotionFilter"?Alert:Hairline);
            if (filter != motionFilter)
            {
                motionFilter = filter;
                motionScroll = Vector2.zero;
            }
            string search = motionFilter.Replace('_', ' ').Trim();
            int matches = 0;
            foreach (var clip in adaMotion.Clips)
                if (clip.DisplayName.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0) matches++;
            motionMatches=matches;
            Print(R(area.xMax - 300, area.y, 300, 48), matches + " animations", 21, Ash, Letter.Code, TextAnchor.MiddleRight);
            const float rowHeight = 57;
            var list = new Rect(area.x, area.y + 74, area.width, area.height - 74);
            float contentHeight = Mathf.Max(list.height, ((matches + 1) / 2) * rowHeight);
            float cell = (list.width - 21) * .5f;
            if(Event.current.type==EventType.ScrollWheel && list.Contains(Event.current.mousePosition))uiFocus=-1;
            if(uiFocus>=MotionFirst && uiFocus<MotionFirst+matches)
                motionScroll.y=ScrollToMotion(uiFocus-MotionFirst,motionScroll.y,list.height);
            bool inside=list.Contains(Event.current.mousePosition);
            motionScroll = GUI.BeginScrollView(list, motionScroll, new Rect(0, 0, list.width - 20, contentHeight));
            int visibleIndex = 0;
            for (int index = 0; index < adaMotion.Clips.Length; index++)
            {
                string name = adaMotion.Clips[index].DisplayName;
                if (name.IndexOf(search, StringComparison.OrdinalIgnoreCase) < 0) continue;
                float row = visibleIndex / 2 * rowHeight;
                var button = new Rect(visibleIndex % 2 * cell, row, cell - 7, 34);
                visibleIndex++;
                if (row + rowHeight < motionScroll.y || row > motionScroll.y + list.height)
                {
                    uiOrder++;
                    continue;
                }
                if(!inside && uiFocus<0)
                {
                    Print(button,name,23,Ash);
                    uiOrder++;
                    continue;
                }
                if (!Nav(button, name, size: 23)) continue;
                GUI.EndScrollView();
                GUI.FocusControl(null);
                StartTrial(Trial.GhostMotion, index);
                return;
            }
            if (matches == 0) Text(new Rect(6, 6, list.width - 24, 29), "No matching animations.", 22, instrument);
            GUI.EndScrollView();
            Print(R(area.x,area.yMax+7,area.width,34),"ARROWS  /  BROWSE     PGUP  PGDN  /  SCROLL     ENTER  /  PLAY",18,Silver,Letter.Code);
        }
    }
}
