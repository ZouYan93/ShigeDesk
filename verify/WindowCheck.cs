// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Linq;
namespace Shige {
internal partial class Bridge {
    internal bool ConfirmMouse(){
        WatchOutside(true);
        bool ok=listening;
        WatchOutside(false);
        return ok && !listening;
    }
}
internal sealed partial class DeskApp {
    [DllImport("user32.dll")]static extern IntPtr GetDesktopWindow();
    internal void OutsideTest(){ listener.RoutePress(GetDesktopWindow()); }
    internal void InsideMenuTest(IntPtr handle){listener.RoutePress(handle);}
}
internal static class ClickTest {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int m, IntPtr w,IntPtr l);
    static void Pump(int delay=65) {var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<delay){Application.DoEvents();Thread.Sleep(5);}}
    static void Test(string what,bool ok){if(!ok)throw new Exception(what);Console.WriteLine("PASS "+what);}
    static void ShowHidden(Form f){
        f.StartPosition=FormStartPosition.Manual;
        f.Location=new Point(-18000,-17000);f.Opacity=0;f.Show();Pump();
    }
    static void Click(Control c,int x,int y){
        var lp=new IntPtr(x+(y<<16));
        SendMessage(c.Handle,0x201,new IntPtr(1),lp);
        SendMessage(c.Handle,0x202,IntPtr.Zero,lp);
        Pump();
    }

    // Model the reusable WinForms back buffer containing pixels from a previous control.
    sealed class PaintHost:Control {
        internal Bitmap PaintOver(Control c,Color previous){
            var bitmap=new Bitmap(c.Width,c.Height);
            using(var graphics=Graphics.FromImage(bitmap)){
                graphics.Clear(previous);
                using(var e=new PaintEventArgs(graphics,c.ClientRectangle))
                    InvokePaint(c,e);
            }
            return bitmap;
        }
    }
    static bool OwnPixels(Control button) {
        using(var host=new PaintHost())
        using(var a=host.PaintOver(button,Color.Magenta))
        using(var b=host.PaintOver(button,Color.Cyan)){
            for(int x=0;x<a.Width;x+=2)
            for(int y=0;y<a.Height;y+=2)
                if(a.GetPixel(x,y)!=b.GetPixel(x,y))return false;
        }
        return true;
    }
    static void ButtonTests(){
        foreach(float dpi in new[]{1f,1.25f,1.5f,2f}){
            Ui.Scale=dpi;
            using(var f=new Editor("随手记","",new Entry{Task=true})){
                var controls=f.Controls.OfType<InkButton>().ToList();
                Test("independent editor button buffers "+dpi, controls.Count>=8 &&
                    controls.All(b=>OwnPixels(b)));
                f.Choose(false);
                f.SetDay(DateTime.Today.AddDays(1));
                Test("repaint after switching "+dpi,controls.All(b=>OwnPixels(b)) &&
                    controls.Single(b=>b.Picked).Text=="日记");
            }
            using(var app=new DeskApp(true,System.IO.Path.GetTempPath(),new Size(1400,900),new Workspace())){
                var zone=app.Model.Add("日记与待办","journal",0);
                zone.W=584;
                var tile=app.Build(zone);
                using(var menu=tile.BuildMenu("")){
                    DeskMenu.Theme(menu);
                    var rows=menu.Items.OfType<ToolStripMenuItem>().ToList();
                    var colors=rows.Single(i=>i.Text=="分区色彩").DropDown;
                    Test("menu hit area and submenu style "+dpi,rows.Count>5 &&
                        rows.All(i=>i.Width==menu.MinimumSize.Width && i.Height>=Ui.P(32)) &&
                        !menu.ShowItemToolTips && rows.Where(i=>i.HasDropDownItems).All(i=>!i.DropDown.ShowItemToolTips) &&
                        colors.Renderer==menu.Renderer && colors.Items.Count==5 &&
                        colors.Items.OfType<ToolStripItem>().All(i=>i.Tag is Color));
                }
                Test("inline search bounds "+dpi,PopupStyle.LogicalBounds(tile.SearchField).Contains(tile.SearchTextBounds)
                    && tile.Controls.OfType<InlineSearch>().Single().Parent==tile);
            }
        }
        Ui.Scale=2;
    }
    static bool Key(Control c,Keys k){
        var msg=Message.Create(c.Handle,0x100,new IntPtr((int)k),IntPtr.Zero);
        return c.PreProcessMessage(ref msg);
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr CreateWindowEx(int ex,string cls,string title,int style,int x,int y,int w,int h,IntPtr parent,IntPtr menu,IntPtr instance,IntPtr param);
    [DllImport("user32.dll")]static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int command);
    [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr h,IntPtr r);
    [DllImport("gdi32.dll")]static extern bool PtInRegion(IntPtr region,int x,int y);
    [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int x,int y,int r,int b);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    static void ShellWindowTests(){
        using(var app=new DeskApp(true,System.IO.Path.GetTempPath(),new Size(1440,900),new Workspace()))
        using(var host=new Form()){
            host.ShowInTaskbar=false;host.ClientSize=new Size(600,500);ShowHidden(host);
            var tile=app.Build(app.Model.Add("分区","pins",0));
            tile.StartPosition=FormStartPosition.Manual;tile.Location=host.Location;tile.Show();
            var rect=new Rectangle(host.PointToScreen(Point.Empty),new Size(280,200));
            Test("attach panel to test desktop host",Shell.Attach(tile.Handle,host.Handle,rect));
            tile.host=host.Handle;
            var icons=CreateWindowEx(0,"SysListView32","",0x50000000,0,0,580,480,host.Handle,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            var region=CreateRectRgn(0,0,1,1);
            try{
                Test("native test list created",icons!=IntPtr.Zero && Shell.ListOn(host.Handle)==icons);
                Shell.Move(icons,host.Handle,rect,true);
                Test("simulate icon list raised above panel",GetWindow(tile.Handle,3)==icons);
                Test("show desktop repairs sibling order",Shell.RestoreLayer(tile.Handle,host.Handle,rect) &&
                    GetWindow(tile.Handle,3)==IntPtr.Zero && Shell.HasParent(tile.Handle,host.Handle));
                Test("unchanged desktop needs no further repair",!Shell.RestoreLayer(tile.Handle,host.Handle,rect));
                Test("hide only test icon cells",app.Native.CoverCells(icons,new[]{new Rectangle(0,0,80,80)}) &&
                    GetWindowRgn(icons,region)>0 && !PtInRegion(region,10,10) && PtInRegion(region,155,10));
                app.Native.RestoreIcons();
                Test("restore native list region",GetWindowRgn(icons,region)==0);
            }finally{
                app.Native.RestoreIcons();DeleteObject(region);DestroyWindow(icons);
                tile.Hide();Shell.Attach(tile.Handle,IntPtr.Zero,rect);tile.host=IntPtr.Zero;
            }
        }
    }
    static void SearchTests(){
        using(var app=new DeskApp(true,System.IO.Path.GetTempPath(),new Size(1440,900),new Workspace())){
            var zone=app.Model.Add("日记与待办","journal",0);
            zone.W=584;zone.H=630;zone.MonthView=true;
            var tile=app.Build(zone);
            var other=app.Build(app.Model.Add("文件","pins",1));
            tile.Location=new Point(-18000,-17000);tile.Show();tile.ShowFrame();Pump();
            var field=tile.SearchField;
            int x=Ui.P(field.Left+46),y=Ui.P(field.Top+16);
            int forms=Application.OpenForms.Count;
            var input=tile.Controls.OfType<InlineSearch>().Single();
            Click(tile,x,y);
            Test("click edits original field without another form",tile.EditingSearch && input.Focused &&
                Application.OpenForms.Count==forms && app.NeedsOutside &&
                PopupStyle.LogicalBounds(field).Contains(input.Bounds));
            foreach(char c in "摄影12月份") SendMessage(input.Handle,0x102,new IntPtr(c),IntPtr.Zero);
            Pump();
            Test("Unicode input keeps original layout",tile.Search=="摄影12月份" && tile.SearchField==field);
            input.Select(1,0);
            SendMessage(input.Handle,0x100,new IntPtr((int)Keys.Right),IntPtr.Zero);
            Test("arrow moves search caret",input.SelectionStart==2);
            Test("enter ends editing and preserves filter",Key(input,Keys.Return) && !tile.EditingSearch &&
                !input.Focused && !app.NeedsOutside && tile.Search=="摄影12月份");
            Click(tile,x,y);
            other.BeginPointer(new Point(1,1),MouseButtons.Left,false);
            Test("click another tile ends search",!tile.EditingSearch && tile.Search=="摄影12月份");
            Click(tile,x,y);
            input.Composing=true;
            app.OutsideTest();
            Test("IME candidate click retains search input",tile.EditingSearch && input.Focused);
            input.Composing=false;
            app.OutsideTest();
            Test("outside click ends search without clearing",!tile.EditingSearch && tile.Search=="摄影12月份");
            Click(tile,x,y);
            Test("escape clears and releases focus",Key(input,Keys.Escape) && !tile.EditingSearch &&
                !input.Focused && tile.Search=="" && !app.NeedsOutside);
            Click(tile,x,y);
            tile.Search="文字";Pump();
            Click(tile,Ui.P(field.Right-16),y);
            Test("clear button resets search",!tile.EditingSearch && tile.Search=="");
            using(var menu=tile.BuildMenu("")){
                menu.Opacity=0;
                app.Popup(menu,new Point(40,40),"more-button");Pump();
                Test("open menu watches outside presses",app.MenuVisible && app.NeedsOutside);
                app.OutsideTest();
                Test("outside click closes menu and stops watching",!menu.Visible && !app.MenuVisible && !app.NeedsOutside);
                Test("same trigger consumes dismissal once",app.ConsumeMenuDismissal("more-button") && !app.ConsumeMenuDismissal("more-button"));
                Pump();
            }
            using(var menu=other.BuildMenu("")){
                menu.Opacity=0;
                app.Popup(menu,new Point(40,40));Pump();
                var item=menu.Items.OfType<ToolStripMenuItem>().First(i=>i.HasDropDownItems);
                item.DropDown.Opacity=0;item.ShowDropDown();Pump();
                app.InsideMenuTest(item.DropDown.Handle);
                Test("submenu keeps parent active",item.DropDown.Visible && menu.Visible && app.NeedsOutside);
                tile.BeginPointer(new Point(3,3),MouseButtons.Left,false);
                Test("panel click closes both menu levels",!menu.Visible && !item.DropDown.Visible && !app.NeedsOutside);
                Pump();
            }
            using(var menu=tile.BuildMenu("")){
                menu.Opacity=0;
                app.Popup(menu,new Point(40,40));Pump();
                menu.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text.StartsWith("搜索")).PerformClick();Pump();
                Test("menu search uses original field",!app.MenuVisible && input.Focused &&
                    tile.EditingSearch && Application.OpenForms.Count==forms);
                app.OutsideTest();Pump();
            }
            tile.Hide();Pump();
        }
    }
    [STAThread]static int Main(){
        Application.EnableVisualStyles();Ui.Scale=2;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        // Run menu commands within a normal message loop, including teardown
        // of WinForms' modal menu filter, just as the desktop process does.
        int result=1;
        using(var dispatcher=new Bridge())
        using(var context=new ApplicationContext()){
            dispatcher.BeginInvoke((Action)delegate {
                try { RunTests();result=0; }
                catch(Exception ex){Console.WriteLine(ex.ToString());}
                finally { context.ExitThread(); }
            });
            Application.Run(context);
        }
        return result;
    }
    static void RunTests(){
        ButtonTests();
        SearchTests();
        ShellWindowTests();
        using(var bridge=new Bridge()) Test("temporary outside-click registration",bridge.ConfirmMouse());
        var e=new Entry{Task=true,Body="saved"};
        using(var edit=new Editor("随手记",e.Body,e)){
            ShowHidden(edit);
            bool changed=false;
            using(var fly=new CalendarFlyout(edit,new Rectangle(400,300,50,30),e.Day,true,null,d=>changed=true)){
                ShowHidden(fly);
                SendMessage(fly.Handle,6,new IntPtr(1),IntPtr.Zero);Pump();
                SendMessage(fly.Handle,6,IntPtr.Zero,edit.Handle);Pump();
                Test("calendar loses activation and closes",!fly.Visible && !changed);
            }
            string result="";
            using(var fly=new CalendarFlyout(edit,new Rectangle(400,300,50,30),"2026-12-22",true,null,d=>result=d)){
                ShowHidden(fly);
                var cell=fly.Box(10+(new DateTime(2026,12,23)-fly.StartDay).Days);
                Click(fly,Ui.P(cell.X+18),Ui.P(cell.Y+17));
                Test("one calendar click closes and selects",!fly.Visible && result=="2026-12-23");
            }
            var choice=edit.Controls.OfType<InkButton>().Single(a=>a.Text=="日记");
            choice.PerformClick();Pump();
            Test("journal switch preserves draft", !edit.IsTask && edit.Body.Text=="saved");
            edit.Controls.OfType<InkButton>().Single(a=>a.Text=="明天").PerformClick();Pump();
            Test("tomorrow date updates",edit.Day==DateTime.Today.AddDays(1));
            edit.Controls.OfType<InkButton>().Single(a=>a.AccessibleName=="关闭").PerformClick();
            Pump();
            Test("editor close cancels draft",!edit.Visible && e.Task && e.Day==Entry.Today());
        }
    }
}
}
