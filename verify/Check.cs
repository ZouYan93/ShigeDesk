// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using System.Text;
using System.Runtime.InteropServices;
namespace Shige {
internal sealed partial class Tile {
    internal void TestMonth(){
        const string leap="2024-02-29";
        var a=new Entry{Body="借书\n下午三点",Day=leap,Task=true,Created=2};
        var b=new Entry{Body="花开了",Day=leap,Task=false,Created=1};
        var c=new Entry{Body="复习",Day=leap,Task=true,Done=true,Created=3};
        var other=new Entry{Body="三月分享会",Day="2024-03-01",Task=true};
        Z.W=584;Z.H=898;Apply();
        App.Model.Entries.Clear();
        foreach(var item in new[]{a,b,c,other})App.Model.Put(item);
        App.Save();
        using(var bitmap=new Bitmap(Width,Height))
        using(var g=Graphics.FromImage(bitmap)){
            PickDate(leap);
            Render(g);
            Check.Yes("journal has a single search control",hits.Count(h=>h.Key.StartsWith("search"))==1);
            Check.Yes("view choices are distinct",hits.Count(h=>h.Key.StartsWith("view-"))==2 &&
                !hits.First(h=>h.Key=="view-month").Bounds.IntersectsWith(hits.First(h=>h.Key=="view-list").Bounds));
            Act("view-month");
            Render(g);
            Check.Yes("month switch follows date and clears list day filter",Z.MonthView && CreationDay==leap && onlyDay=="");
            Check.Yes("view preference saved",App.Data.Load(App.Work).Zones.Single(z=>z.Id==Z.Id).MonthView);
            var cells=hits.Where(h=>h.Key.StartsWith("cell:")).ToList();
            Check.Yes("Monday through Sunday calendar with leap day",cells.Count==35 &&
                cells[0].Key=="cell:2024-01-29" && cells[31].Key=="cell:"+leap &&
                cells[0].Bounds.Left==cells[7].Bounds.Left && cells.Select(h=>h.Bounds.Left).Distinct().Count()==7);
            Check.Yes("daily titles and priority",days[leap].SequenceEqual(new[]{a,b,c}) &&
                cells[31].Info.Contains("借书") && cells[31].Info.Contains("花开了") && !cells[31].Info.Contains("下午"));
            var text=Workspace.Markdown(ExportList());
            Check.Yes("month export scope and formatting",ExportList().Count==3 && text.Contains("- [ ] 借书") &&
                text.Contains("- [x] 复习") && !text.Contains(other.Body));
            var box=hits.Single(h=>h.Key=="month-tick:"+a.Id).Bounds;
            var click=KeyAt(new Point(box.Left+7,box.Top+7));
            Act(click);Render(g);
            Check.Yes("grid check changes only one task",a.Done && c.Done && !b.Done && !other.Done &&
                App.Data.Load(App.Work).Entries.First(e=>e.Id==a.Id).Done);
            Act("filter1");Render(g);
            Check.Yes("completed tasks leave the pending filter",ExportList().Count==0);
            Act("filter3");Render(g);
            Check.Yes("month completed filter",ExportList().Count==2);
            Act("filter2");Render(g);
            Check.Yes("month journal filter",ExportList().Single()==b);
            Act("filter0");Search="借书";Render(g);
            Check.Yes("month search and export agree",ExportList().Single()==a && days[leap].Single()==a);
            Act("clear");
            Act("cell:2024-03-01");Render(g);
            Check.Yes("neighboring date changes month and agenda",CreationDay==other.Day && ExportList().Single()==other &&
                hits.Any(h=>h.Key=="edit:"+other.Id));
            Act("month-back");Render(g);
            Check.Yes("go back one month",CreationDay=="2024-02-01" && ExportList().Count==3);
            PickDate("2024-12-31");Act("month-forward");
            Check.Yes("new year navigation",CreationDay=="2025-01-31");
            MonthKey(Keys.PageDown);
            Check.Yes("clamp month end",CreationDay=="2025-02-28");
            MonthKey(Keys.Right);
            Check.Yes("move across month boundary",CreationDay=="2025-03-01");
            PickDate("2026-08-20");Render(g);
            cells=hits.Where(h=>h.Key.StartsWith("cell:")).ToList();
            Check.Yes("six weeks for August 2026",cells.Count==42 && cells[35].Key=="cell:2026-08-31" && cells[41].Key=="cell:2026-09-06");
            Act("month-now");Render(g);
            Check.Yes("today shortcut",focusDay==DateTime.Today && scroll==0);
            Z.W=318;Z.H=335;Apply();
            PickDate(leap);Render(g);
            var small=hits.Single(h=>h.Key=="search").Bounds;
            using(var bar=new SearchWindow(this,PopupStyle.LogicalBounds(small))){
                Check.Yes("small search stays inside its field",bar.Width<=Ui.P(small.Width) &&
                    !small.IntersectsWith(hits.First(h=>h.Key=="note").Bounds));
            }
            Check.Yes("agenda scroll keeps navigation and header separate",
                scroll>0 && hits.Any(h=>h.Key=="month-forward" && h.Bounds.Bottom<=YBody) &&
                hits.Where(h=>h.Key.StartsWith("cell:") || h.Key.StartsWith("edit:")).All(h=>h.Bounds.Top>=YBody));
            ScrollBy(-10000);Render(g);
            Check.Yes("narrow month scroll returns to first week",scroll==0 && hits.Any(h=>h.Key=="cell:2024-02-01"));
            Act("view-list");Render(g);
            Check.Yes("return to all dates in list",!Z.MonthView && ExportList().Count==4 &&
                !App.Data.Load(App.Work).Zones.Single(z=>z.Id==Z.Id).MonthView);
        }
    }
    internal void Rubber(){
        using(var b=new Bitmap(Width,Height))using(var g=Graphics.FromImage(b)){
            Render(g);
            var icons=hits.Where(h=>h.Key.StartsWith("f:")).ToList();
            var first=icons[0].Bounds;var second=icons[1].Bounds;
            var gap=new Point((first.Right+second.Left)/2,first.Top+24);
            Check.Yes("empty space between icons",At(gap)==null);
            var middle=new Point(second.Left+second.Width/2,second.Top+12);
            dragOrigin=this;dragPaths=new[]{Z.Files[0]};
            Check.Yes("adjacent icon drop uses trailing edge",InsertAt(icons[1],middle)==2);
            dragOrigin=null;dragPaths=null;
            Check.Yes("system drag threshold",!OutsideDragThreshold(Point.Empty,Point.Empty)&&OutsideDragThreshold(Point.Empty,new Point(72,0)));
            StartSelection(new Point(6,YBody+1));
            UpdateBox(new Point(182,YBody+75));
            Render(g);
            Check.Yes("box drawing / multiple selection",drawingBox&&boxRect.Width>10&&Selected().Length>=2);
            drawingBox=false;chosen.Clear();
            Check.Yes("Ctrl+A",FileKeys(Keys.Control|Keys.A)&&Selected().Length==Z.Files.Count);
            Check.Yes("Esc",FileKeys(Keys.Escape)&&Selected().Length==0);
        }
    }
    internal void TestSelectionAndClose(Tile folder,Tile journal){
        using(var bitmap=new Bitmap(Width,Height))
        using(var g=Graphics.FromImage(bitmap)) Render(g);
        var icon=hits.First(h=>h.Key.StartsWith("f:")).Bounds;
        FileKeys(Keys.Control|Keys.A);
        BeginPointer(icon.Location,MouseButtons.Left,false);
        Check.Yes("press on selected icon keeps multi-drag",Selected().Length==Z.Files.Count);
        BeginPointer(new Point(4,YBody+4),MouseButtons.Left,true);
        Check.Yes("Ctrl on an empty cell keeps selection",HasSelection);
        BeginPointer(new Point(4,YBody+4),MouseButtons.Left,false);
        Check.Yes("blank space deselects",!HasSelection);
        FileKeys(Keys.Control|Keys.A);
        folder.BeginPointer(new Point(20,18),MouseButtons.Left,false);
        Check.Yes("click another tile clears file selection",!HasSelection);
        FileKeys(Keys.Control|Keys.A);
        journal.BeginPointer(new Point(50,21),MouseButtons.Left,false);
        Check.Yes("click journal clears file selection",!HasSelection);
        FileKeys(Keys.Control|Keys.A);
        App.ClearElsewhere(null);
        Check.Yes("external pointer dismissal clears anchors",!HasSelection && anchor==null);
        int entries=App.Model.Entries.Count;
        var files=Z.Files.ToList();
        var geometry=Desired();
        Check.Yes("close control has its own hit area",KeyAt(new Point(W-22,22))=="close");
        Act("close");
        var saved=App.Data.Load(App.Work);
        Check.Yes("hidden state persists",Z.Hidden && saved.Zones.Single(z=>z.Id==Z.Id).Hidden);
        Check.Yes("close preserves files, positions and notes",Z.Files.SequenceEqual(files) &&
            geometry==Desired() && saved.Entries.Count==entries);
        journal.Act("close");
        App.ReopenPanel(this);
        Check.Yes("individual restore leaves journal closed",!Z.Hidden && journal.Z.Hidden);
        App.RestoreAll();
        Check.Yes("show all clears hidden flags",!App.Model.Zones.Any(z=>z.Hidden));
        journal.PickDate("2026-01-18");
        journal.Act("undate");
        Check.Yes("clear date without losing records",journal.onlyDay=="" && entries==App.Model.Entries.Count);
    }
    internal void IntoSubfolder(string file,string child){
        using(var bitmap=new Bitmap(Width,Height))using(var g=Graphics.FromImage(bitmap))Render(g);
        var box=hits.First(x=>x.Key=="f:"+child).Bounds;
        var p=PointToScreen(new Point(Ui.P(box.Left+10),Ui.P(box.Top+10)));
        var d=new DataObject();d.SetData(DataFormats.FileDrop,new[]{file});
        var e=new DragEventArgs(d,0,p.X,p.Y,DragDropEffects.Move|DragDropEffects.Copy,DragDropEffects.None);
        OnDragEnter(e);OnDragOver(e);
        Check.Yes("subfolder copy destination",transferDir==child&&e.Effect==DragDropEffects.Copy);
        OnDragLeave(EventArgs.Empty);
        e=new DragEventArgs(d,4,p.X,p.Y,DragDropEffects.Move|DragDropEffects.Copy,DragDropEffects.None);
        OnDragEnter(e);
        Check.Yes("Shift move destination",transferDir==child&&e.Effect==DragDropEffects.Move);
        OnDragLeave(EventArgs.Empty);
        int old=version;
        for(int j=0;j<50;j++)FineRefresh();
        Check.Yes("50 refreshes share one pending scan",version==old+1);
    }
    internal void DropTest(string file){
        var data=new DataObject();
        data.SetData(DataFormats.FileDrop,new[]{file});
        var point=PointToScreen(new Point(2,2));
        var e=new DragEventArgs(data,0,point.X,point.Y,DragDropEffects.Move|DragDropEffects.Copy|DragDropEffects.Link,DragDropEffects.None);
        OnDragEnter(e);OnDragOver(e);
        Check.Yes("drop effect "+Z.Kind,e.Effect==(Pins?DragDropEffects.Link:DragDropEffects.Copy));
        OnDragDrop(e);
    }
}
internal static class Check {
    static int n;
    internal static void Yes(string title,bool ok){
        if(!ok)throw new InvalidOperationException(title);
        n++;Console.WriteLine("PASS "+title);
    }
    static void Pump(int ms){var sw=Stopwatch.StartNew();while(sw.ElapsedMilliseconds<ms){Application.DoEvents();Thread.Sleep(12);}}
    static void CalendarChecks(Tile owner){
        var zone=new Zone{PreferredOrder=new[]{"B","C"}};
        Yes("optional display order preserves unmatched items",zone.OrderPaths(
            new System.Collections.Generic.List<string>{"D","A","C","B"}).SequenceEqual(new[]{"B","C","D","A"}));
        string picked="untouched";
        var desk=new Rectangle(0,0,1920,1080);
        var button=new Rectangle(1840,975,72,40);
        var size=Ui.Size(322,364);
        var pos=CalendarFlyout.Place(button,size,desk);
        Yes("calendar stays within work area at 200 percent",desk.Contains(new Rectangle(pos,size)) && pos.Y<button.Top);
        using(var cal=new CalendarFlyout(owner,button,"2024-02-18",true,null,d=>picked=d)){
            Yes("Monday first and leap day",cal.StartDay==new DateTime(2024,1,29));
            cal.Choose(10+(new DateTime(2024,2,29)-cal.StartDay).Days);
            Yes("select leap day",picked=="2024-02-29");
        }
        using(var cal=new CalendarFlyout(owner,button,"2025-12-31",true,null,d=>picked=d)){
            cal.Choose(1);
            Yes("month navigation over new year",cal.StartDay==new DateTime(2025,12,29));
            cal.Choose(2);
            Yes("quick all dates action",picked=="");
        }
        using(var cal=new CalendarFlyout(owner,button,"",false,null,d=>picked=d)){
            cal.Choose(3);
            Yes("editor tomorrow shortcut",picked==Entry.Key(DateTime.Today.AddDays(1)));
        }
        var e=new Entry{Body="原文",Done=true,Task=true};
        using(var edit=new Editor("随手记","",e)){
            edit.Commit();
            Yes("empty editor stays open",edit.DialogResult==DialogResult.None && e.Body=="原文");
            edit.Body.Text="  记录一段文字  ";
            edit.Choose(false);
            edit.SetDay(new DateTime(2027,1,8));
            edit.Commit();
            Yes("switch type and date keeps text",!e.Done && !e.Task && e.Day=="2027-01-08" && e.Body=="记录一段文字");
        }
        using(var edit=new Editor("编辑记录",e.Body,e)){
            edit.Body.Text="尚未保存";edit.SetDay(DateTime.Today);edit.Choose(true);
        }
        Yes("cancel leaves record untouched",e.Day=="2027-01-08" && !e.Task && e.Body=="记录一段文字");
    }
    [STAThread]public static int Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Ui.Scale=2;
        string dir=Path.Combine(Path.GetTempPath(),"ShigeTest-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try{
            Point step;uint flags;
            var native=ShellFiles.Read(out step,out flags);
            Yes("native desktop read "+native.Count+" grid "+step,step.X>0&&step.Y>0);
            var fresh = new Store(dir).Load(new Size(1536,912));
            Yes("first launch uses local defaults", !fresh.Desktop && fresh.Entries.Count==0 &&
                fresh.Zones.Count==7 && fresh.Zones.Count(z=>z.Kind=="loose")==1 &&
                fresh.Zones.Where(z=>z.Kind=="pins").All(z=>z.Files.Count==0));
            Yes("known folder mapping", fresh.Zones.Single(z=>z.Kind=="folder").Folder==
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) ||
                fresh.Zones.Single(z=>z.Kind=="folder").Folder==Layout.Desktops[0]);
            fresh.Put(new Entry{Day="2025-02-01", Body="公园散步", Task=true, Done=false});
            fresh.Put(new Entry{Day="2025-02-01", Body="读书记录", Task=false});
            fresh.Put(new Entry{Day="2025-02-02", Body="整理照片", Task=true, Done=true});
            Yes("journal filter and task search",fresh.Find("散步",1,"2025-02-01").Count==1 &&
                fresh.Find("",2,"").Count==1 && fresh.Find("",3,"").Count==1);
            string md=Workspace.Markdown(fresh.Find("",0,""));
            Yes("Markdown groups dates and checkboxes",md.Contains("## 2025-02-01")&&
                md.Contains("- [x] 整理照片") && md.Contains("- [ ] 公园散步") && md.Contains("读书记录"));
            string A=Path.Combine(dir,"a"),B=Path.Combine(dir,"b");
            Directory.CreateDirectory(A);Directory.CreateDirectory(B);
            var files=Enumerable.Range(0,5).Select(i=>Path.Combine(A,"样例 "+i+".txt")).ToArray();
            foreach(string f in files)File.WriteAllText(f,"保留原内容");
            Yes("skip same folder",Tile.ForTransfer(files,A).Length==0);
            Yes("skip recursive child",Tile.ForTransfer(new[]{dir},B).Length==0);
            Yes("multiple copy",ShellFiles.transfer(IntPtr.Zero,2,files.Take(2).ToArray(),B,0)==0&&Directory.GetFiles(B).Length==2&&File.Exists(files[0]));
            Yes("duplicate preserved",ShellFiles.transfer(IntPtr.Zero,1,new[]{files[0]},B,0)==0&&Directory.GetFiles(B).Length==3);
            Yes("move explicit",ShellFiles.transfer(IntPtr.Zero,1,new[]{files[4]},B,1)==0&&!File.Exists(files[4])&&Directory.GetFiles(B).Length==4);
            var w=new Workspace();var a=w.Add("日常","pins",0);var b=w.Add("独立","pins",1);
            var dz=w.Add("映射","folder",0);dz.Folder=B;
            w.Add("日志","journal",0);w.Put(new Entry{Body="备忘"});
            using(var app=new DeskApp(true,dir,new Size(1536,912),w)){
                var t=app.Build(a);var into=app.Build(b);var folder=app.Build(dz);
                t.LinkBlock(files.Take(4).ToArray(),-1,null,false);t.Rubber();
                var actual=ShellFiles.startFileDrag(t.Handle,2,files.Take(2).ToArray(),-1);
                Console.WriteLine("Shell payload flags "+actual);
                Yes("Windows CF_HDROP and shell drag bitmap",actual==3);
                var slots=new System.Collections.Generic.Dictionary<Point,Rectangle>();
                slots[new Point(230,2)]=new Rectangle(200,0,100,100);
                slots[new Point(30,2)]=new Rectangle(0,0,100,100);
                Yes("desktop return near cursor",NativeDesk.Nearest(slots,new Point(220,25),1).Single()==new Point(230,2));
                t.LinkBlock(new[]{files[2]},0,t,false);
                Yes("reorder",a.Files[0]==files[2]&&a.Files.Count==4);
                into.LinkBlock(new[]{files[0],files[1]},-1,t,false);
                Yes("move icons only",a.Files.Count==2&&b.Files.Count==2&&File.Exists(files[0]));
                into.LinkBlock(new[]{files[2]},-1,t,true);
                Yes("Ctrl copy icon",a.Files.Count==2&&b.Files.Count==3);
                t.DropTest(files[0]);folder.DropTest(files[0]);
                Pump(280);
                Yes("folder list",folder.listing.Paths.Count==4);
                var old=folder.listing.Paths.ToList();
                folder.FineRefresh();Yes("no empty frame",folder.listing.Paths.SequenceEqual(old));Pump(180);
                var newName=Path.Combine(B,"new.txt");File.WriteAllText(newName,"test");Pump(1150);
                Yes("folder watcher",folder.listing.Paths.Contains(newName));
                var child=Directory.CreateDirectory(Path.Combine(B,"子文件夹")).FullName;
                folder.FineRefresh();Pump(500);folder.IntoSubfolder(files[0],child);Pump(700);
                Yes("mapping remains populated",folder.listing.Paths.Contains(child));
                Yes("save and reopen",app.Data.Load(app.Work).Entries.Single().Body=="备忘");
                var journal=app.Build(w.Zones.Single(z=>z.Kind=="journal"));
                t.TestSelectionAndClose(folder,journal);
                CalendarChecks(t);
                journal.TestMonth();
            }
            Console.WriteLine("Total "+n);return 0;
        }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        finally{
            if(Path.GetFullPath(dir).StartsWith(Path.GetFullPath(Path.GetTempPath())+"ShigeTest-",StringComparison.OrdinalIgnoreCase))
                Directory.Delete(dir,true);
        }
    }
}
}
