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
internal static class ClickTest {
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int m, IntPtr w,IntPtr l);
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
                var anchor=Ui.R(300,94,355,33);
                using(var bar=new SearchWindow(tile,anchor)){
                    Test("independent search close buffer "+dpi,OwnPixels(bar.Controls.OfType<InkButton>().Single()));
                }
            }
        }
        Ui.Scale=2;
    }
    [STAThread]static int Main(){
        Application.EnableVisualStyles();Ui.Scale=2;
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        try {
            ButtonTests();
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
            return 0;
        }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
    }
}
}
