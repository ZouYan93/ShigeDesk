// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class DoublePress
    {
        private Point previous;
        private int previousTime;
        private bool armed;

        internal bool Press(Point at,int when)
        {
            var area=SystemInformation.DoubleClickSize;
            bool hit=armed && unchecked((uint)(when-previousTime))<=SystemInformation.DoubleClickTime &&
                Math.Abs(previous.X-at.X)<=area.Width/2 && Math.Abs(previous.Y-at.Y)<=area.Height/2;
            previous=at;
            previousTime=when;
            armed=!hit;
            return hit;
        }
        internal void Reset(){armed=false;}
    }

    internal sealed partial class DeskApp
    {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd,int flags);

        private readonly Timer desktopDelay=new Timer {Interval=210};
        private readonly DoublePress presses=new DoublePress();
        private EventProc desktopCall;
        private IntPtr desktopHook;
        private bool onDesktop,temporarilyHidden,panelsHidden;
        private int returnPass;

        private static bool IsDesktop(IntPtr foreground)
        {
            if(foreground==IntPtr.Zero)return false;
            if(foreground==GetShellWindow())return true;
            var view=Shell.Desk();
            return view!=IntPtr.Zero && (foreground==view || foreground==GetAncestor(view,2));
        }
        private void StartDesktopEvents()
        {
            desktopDelay.Tick+=OnDesktopTimer;
            desktopCall=delegate(IntPtr h,uint evt,IntPtr window,int obj,int index,uint thread,uint time){
                if(!Exiting)ForegroundChanged(window);
            };
            // EVENT_SYSTEM_FOREGROUND, out of context. No shell injection or polling.
            desktopHook=SetWinEventHook(3,3,IntPtr.Zero,desktopCall,0,0,0);
            listener.DesktopPress=DesktopPress;
            ForegroundChanged(GetForegroundWindow());
        }
        private void StopDesktopEvents()
        {
            desktopDelay.Dispose();
            if(desktopHook!=IntPtr.Zero)UnhookWinEvent(desktopHook);
            desktopHook=IntPtr.Zero;desktopCall=null;listener.DesktopPress=null;
        }
        private void ForegroundChanged(IntPtr window)
        {
            onDesktop=IsDesktop(window);
            presses.Reset();
            TrackSelection();
            desktopDelay.Stop();
            if(onDesktop && !panelsHidden && !temporarilyHidden){
                returnPass=0;desktopDelay.Interval=210;desktopDelay.Start();
            }
        }
        private void OnDesktopTimer(object sender,EventArgs e)
        {
            desktopDelay.Stop();
            if(Exiting || temporarilyHidden || panelsHidden || active!=null ||
                Tile.IsDragging || MenuVisible || !IsDesktop(GetForegroundWindow()))return;
            var host=Shell.Desk();
            if(host==IntPtr.Zero)return;
            // Explorer can put its list above the panels again at the end of the animation.
            if(returnPass++==0){desktopDelay.Interval=650;desktopDelay.Start();}
            if(Tiles.Any(t=>t.IsDisposed || !t.IsHandleCreated)){
                OnSignal(3);
                return;
            }
            if(Model.Desktop && Tiles.Any(t=>!Shell.HasParent(t.Handle,host))){
                SetDesktop(true);
                return;
            }
            foreach(var tile in Tiles){
                if(!ShouldRestore(tile.Z,Model.Desktop,panelsHidden,temporarilyHidden))continue;
                if(!tile.Visible)tile.Show();
                bool repaired=Shell.RestoreLayer(tile.Handle,Model.Desktop?host:IntPtr.Zero,tile.Desired());
                if(repaired || (Model.Desktop && returnPass==1))tile.ShowFrame();
            }
            if(Model.Desktop && !verified)DesktopExposed();
        }
        internal static bool ShouldRestore(Zone zone,bool attached,bool hidden,bool blank)
        {
            return !hidden && !blank && !zone.Hidden && (attached || zone.Kind!="loose");
        }
        private bool WatchDesktopPress {
            get {return Model.BlankClickMode!=0 && (onDesktop || temporarilyHidden);}
        }
        private void DesktopPress(Point p,IntPtr target,int time)
        {
            if(!WatchDesktopPress || MenuVisible || CalendarFlyout.Opened || active!=null || Tile.IsDragging ||
                Tiles.Any(t=>t.EditingSearch)){presses.Reset();return;}
            if(!presses.Press(p,time))return;
            IntPtr view=Shell.Desk(),list=Shell.ListOn(view);
            if(view==IntPtr.Zero || list==IntPtr.Zero)return;
            if(target!=list && target!=view && target!=GetAncestor(view,2))return;
            if(!temporarilyHidden && target==list && !NativeDesk.BlankAt(list,p))return;
            ToggleDesktopIcons();
        }
        internal void ToggleDesktopIcons()
        {
            presses.Reset();
            if(temporarilyHidden){EndTemporaryHide();return;}
            if(Testing || Exiting || panelsHidden || Model.BlankClickMode==0 || active!=null)return;
            var list=Shell.ListOn(Shell.Desk());
            if(list==IntPtr.Zero || !Shell.IsWindowVisible(list))return;
            ClearElsewhere(null);
            if(!BeginRecovery(list))return;
            if(!Native.HideIcons(list)){
                if(!Native.Active)EndRecovery();
                return;
            }
            temporarilyHidden=true;
            probe.Stop();
            foreach(var tile in Tiles)
                if(Model.BlankClickMode==1 || tile.Loose)tile.Hide();
            TrackSelection();
        }
        private void EndTemporaryHide()
        {
            if(!temporarilyHidden)return;
            temporarilyHidden=false;
            Native.RestoreIcons();
            if(!Native.Active)EndRecovery();
            if(Exiting)return;
            foreach(var tile in Tiles){
                if(tile.IsDisposed || !ShouldRestore(tile.Z,Model.Desktop,panelsHidden,false))continue;
                if(!tile.Visible)tile.Show();
                tile.ShowFrame();
            }
            if(Model.Desktop && !panelsHidden){
                if(Native.Active)Native.Schedule();
                else StartProbe();
            }
            TrackSelection();
        }
        private void VisibilityMenu(ContextMenuStrip menu)
        {
            if(temporarilyHidden)Ui.Option(menu,"恢复桌面图标",EndTemporaryHide);
            var modes=new ToolStripMenuItem("双击桌面空白处");
            string[] labels={"关闭此功能","隐藏图标和面板","仅隐藏散放图标"};
            for(int i=0;i<labels.Length;i++){
                int choice=i;
                Ui.Option(modes.DropDown,(Model.BlankClickMode==choice?"✓  ":"")+labels[i],delegate{
                    EndTemporaryHide();
                    Model.BlankClickMode=choice;
                    presses.Reset();TrackSelection();Save();
                });
            }
            menu.Items.Add(modes);
        }
    }

    internal sealed partial class NativeDesk
    {
        private IntPtr blankList,priorRegion;
        private bool priorOwner;

        // Read only on a potential double-click. Avoid treating an icon's label
        // or the space between the graphic and its label as desktop wallpaper.
        internal static Rectangle[] IconCells(Point[] points,Point step)
        {
            if(step.X<=0 || step.Y<=0)throw new ArgumentOutOfRangeException("step");
            int dx=points.Select(p=>((p.X%step.X)+step.X)%step.X)
                .GroupBy(v=>v).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();
            int dy=points.Select(p=>((p.Y%step.Y)+step.Y)%step.Y)
                .GroupBy(v=>v).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();
            return points.Select(p=>new Rectangle(p.X-dx,p.Y-dy,step.X,step.Y)).ToArray();
        }
        private static Rectangle[] IconCells()
        {
            Point step;uint flags;
            var items=ShellFiles.Read(out step,out flags);
            return IconCells(items.Values.ToArray(),step);
        }
        internal static bool BlankAt(IntPtr h,Point point)
        {
            try {
                Point origin=Point.Empty;
                if(!ClientToScreen(h,ref origin))return false;
                point.Offset(-origin.X,-origin.Y);
                return !IconCells().Any(r=>r.Contains(point));
            } catch(Exception){return false;}
        }
        internal bool HideIcons(IntPtr h)
        {
            try{return CoverCells(h,IconCells());}
            catch(Exception){return false;}
        }
        internal bool CoverCells(IntPtr h,Rectangle[] cells)
        {
            if(h==IntPtr.Zero || blankList!=IntPtr.Zero || (Active && list!=h))return false;
            IntPtr owner=GetProp(h,marker);
            if(owner!=IntPtr.Zero && owner!=id)return false;
            Bounds rect;if(!GetClientRect(h,out rect))return false;
            IntPtr previous=CreateRectRgn(0,0,1,1);
            IntPtr result=CreateRectRgn(0,0,rect.r,rect.b);
            try{
                if(previous==IntPtr.Zero || result==IntPtr.Zero)return false;
                bool hadRegion=GetWindowRgn(h,previous)>0;
                if(hadRegion && owner!=id)return false;
                foreach(var r in cells){
                    IntPtr slot=CreateRectRgn(r.Left,r.Top,r.Right,r.Bottom);
                    if(slot==IntPtr.Zero)return false;
                    try{if(CombineRgn(result,result,slot,4)==0)return false;}
                    finally{DeleteObject(slot);}
                }
                if(!SetProp(h,marker,id))return false;
                if(SetWindowRgn(h,result,true)==0){
                    if(owner!=id)RemoveProp(h,marker);
                    return false;
                }
                result=IntPtr.Zero;
                if(hadRegion){priorRegion=previous;previous=IntPtr.Zero;}
                priorOwner=owner==id;
                blankList=h;later.Stop();
                return true;
            }finally{
                if(previous!=IntPtr.Zero)DeleteObject(previous);
                if(result!=IntPtr.Zero)DeleteObject(result);
            }
        }
        internal void RestoreIcons()
        {
            if(blankList==IntPtr.Zero)return;
            if(GetProp(blankList,marker)==id){
                if(SetWindowRgn(blankList,priorRegion,true)!=0)priorRegion=IntPtr.Zero;
                else SetWindowRgn(blankList,IntPtr.Zero,true);
                if(!priorOwner)RemoveProp(blankList,marker);
            }
            if(priorRegion!=IntPtr.Zero)DeleteObject(priorRegion);
            priorRegion=blankList=IntPtr.Zero;
            fingerprint="";
        }
    }
}
