// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Web.Script.Serialization;

namespace Shige {
internal static class ShellFiles {
    [UnmanagedFunctionPointer(CallingConvention.StdCall,CharSet=CharSet.Unicode)]
    public delegate void Receiver([MarshalAs(UnmanagedType.LPWStr)] string name,int kind,int x,int y);
    [DllImport("ShigeShell.dll")] public static extern int readView(Receiver cb,out Point step,out uint flags);
    [DllImport("ShigeShell.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    internal static extern int positionItems(int count,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] paths,Point[] points);
    [DllImport("ShigeShell.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    internal static extern int startFileDrag(IntPtr owner,int count,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] paths,int allowMove);
    [DllImport("ShigeShell.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    internal static extern int transfer(IntPtr owner,int count,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] paths,string dir,int move);
    internal static Dictionary<string,Point> Read(out Point gap,out uint flags){
        var all=new Dictionary<string,Point>(StringComparer.OrdinalIgnoreCase);
        int n=readView((p,k,x,y)=>all[p]=new Point(x,y),out gap,out flags);
        if(n<0||all.Count!=n||gap.X<=0||gap.Y<=0)throw new IOException("桌面图标读取失败 "+n);
        return all;
    }
}
internal sealed partial class NativeDesk {
    const string marker="Shige.ClipOwner";
    [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr h,out Bounds r);
    [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr h,IntPtr r);
    [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr h,IntPtr r,bool redraw);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr GetProp(IntPtr h,string name);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool SetProp(IntPtr h,string name,IntPtr value);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr RemoveProp(IntPtr h,string name);
    [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Point p);
    [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int x,int y,int right,int bottom);
    [DllImport("gdi32.dll")]static extern int CombineRgn(IntPtr to,IntPtr a,IntPtr b,int op);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [StructLayout(LayoutKind.Sequential)]struct Bounds{public int l,t,r,b;}
    readonly IntPtr id=new IntPtr(Process.GetCurrentProcess().Id);
    static readonly StringComparer Ignore=StringComparer.OrdinalIgnoreCase;
    readonly DeskApp app;
    IntPtr list;
    public bool Active{get;private set;}
    internal string Detail="";
    readonly Timer later=new Timer{Interval=275};
    string fingerprint="";
    internal NativeDesk(DeskApp app){
        this.app=app;
        later.Tick+=delegate{later.Stop();if(Active)Refresh();};
    }
    readonly HashSet<string> originals=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Point,Rectangle> vacancies=new Dictionary<Point,Rectangle>();
    internal bool CanReturn(string[] files){
        return Active && files.Length>0 && files.All(originals.Contains);
    }
    internal static Point[] Nearest(IEnumerable<KeyValuePair<Point,Rectangle>> slots, Point cursor, int count) {
        return slots.OrderBy(s=>{
            double dx=cursor.X-s.Value.Left-s.Value.Width/2,dy=cursor.Y-s.Value.Top-s.Value.Height/2;
            return dx*dx+dy*dy;
        }).Take(count).Select(s=>s.Key).ToArray();
    }
    internal bool PutBack(Tile from,string[] files,Point cursor){
        if(!CanReturn(files))return false;
        var selection=new HashSet<string>(files,Ignore);
        if(app.Model.Zones.Any(z=>z!=from.Z && (z.Kind=="pins"||z.Kind=="home") && z.Files.Any(selection.Contains))){
            Ui.Warn("所选图标还在其他分区中。请保留一个分区后拖回桌面。");return false;
        }
        Point step;uint flags;
        var all=ShellFiles.Read(out step,out flags);
        if((flags&1)!=0 || !files.All(all.ContainsKey))return false;
        var used=new HashSet<Point>(all.Where(v=>!selection.Contains(v.Key)).Select(v=>v.Value));
        var chosen=Nearest(vacancies.Where(v=>!used.Contains(v.Key)),cursor,files.Length);
        if(chosen.Length!=files.Length){Ui.Warn("桌面空位不足，请缩小分区后重试。");return false;}
        if(ShellFiles.positionItems(files.Length,files,chosen)!=files.Length){Schedule();return false;}
        var old=from.Z.Files.ToList();
        from.Z.Files.RemoveAll(selection.Contains);
        if(!app.Save()){from.Z.Files=old;Schedule();return false;}
        from.Invalidate();later.Stop();Refresh();return true;
    }
    internal void Schedule(){if(Active && blankList==IntPtr.Zero && !later.Enabled)later.Start();}
    internal void Refresh(){
        if(!Active || app.Exiting || blankList!=IntPtr.Zero)return;
        if(!Apply(list)){
            Unclip();
            foreach(var t in app.Tiles)if(t.Loose){t.RefreshLoose();t.Invalidate();}
        }
        app.NoteStatus();
    }
    internal void Unclip(){
        RestoreIcons();
        later.Stop();
        if(list!=IntPtr.Zero&&GetProp(list,marker)==id){
            SetWindowRgn(list,IntPtr.Zero,true);RemoveProp(list,marker);
        }
        list=IntPtr.Zero;Active=false;fingerprint="";
    }
    internal bool Apply(IntPtr h){
        try{
            if(h==IntPtr.Zero||!Shell.IsWindowVisible(h))return false;
            if(GetProp(h,marker)!=id){
                IntPtr current=CreateRectRgn(0,0,1,1);int existing=GetWindowRgn(h,current);DeleteObject(current);
                if(existing>0){Detail="Existing region preserved";return false;}
            }
            Bounds rect;if(!GetClientRect(h,out rect))return false;
            Point origin=new Point();ClientToScreen(h,ref origin);
            Point step;uint flags;
            var all=ShellFiles.Read(out step,out flags);
            if((flags&1)!=0){Detail="Windows automatic arrangement active";return false;}
            var pinned=new HashSet<string>(app.Model.Zones.Where(z=>!z.Hidden && (z.Kind=="pins"||z.Kind=="home")).SelectMany(z=>z.Files),Ignore);
            if(pinned.Contains("::Recycle"))pinned.Add("::{645FF040-5081-101B-9F08-00AA002F954E}");
            if(pinned.Contains("::Computer"))pinned.Add("::{20D04FE0-3AEA-1069-A2D8-08002B30309D}");
            if(pinned.Contains("::Control"))pinned.Add("::{26EE0668-A00A-44D7-9371-BEB064C98683}");
            var panes=app.Tiles.Where(t=>!t.Loose&&t.Visible).Select(t=>t.Desired()).ToArray();
            var center=app.Tiles.First(t=>t.Loose).Desired();
            int ax=all.Values.Select(p=>((p.X%step.X)+step.X)%step.X).GroupBy(v=>v).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();
            int ay=all.Values.Select(p=>((p.Y%step.Y)+step.Y)%step.Y).GroupBy(v=>v).OrderByDescending(g=>g.Count()).Select(g=>g.Key).FirstOrDefault();
            Func<Point,Rectangle> cell=pt=>new Rectangle(pt.X-ax+origin.X,pt.Y-ay+origin.Y,step.X,step.Y);
            var used=new HashSet<Point>(all.Values);
            var destinations=new List<Point>();
            Rectangle work=Screen.PrimaryScreen.WorkingArea;
            for(int x=ax;x<rect.r;x+=step.X)for(int y=ay;y<rect.b;y+=step.Y){
                var pt=new Point(x,y);var area=cell(pt);
                if(used.Contains(pt)||!work.Contains(area)||panes.Any(r=>r.IntersectsWith(area)))continue;
                destinations.Add(pt);
            }
            destinations=destinations.OrderBy(p=>center.Contains(cell(p))?0:1).ThenBy(p=>p.Y).ThenBy(p=>p.X).ToList();
            var candidates=all.Keys.Where(k=>!pinned.Contains(k)&&!k.StartsWith("::")&&panes.Any(r=>r.IntersectsWith(cell(all[k])))).ToList();
            if(candidates.Count>destinations.Count){Detail="Desktop has insufficient free cells";return false;}
            if(candidates.Count>0){
                string copy=Path.Combine(app.Data.Dir,"desktop-positions.json");
                if(!File.Exists(copy))File.WriteAllText(copy,new JavaScriptSerializer().Serialize(all.Select(a=>new{Path=a.Key,X=a.Value.X,Y=a.Value.Y})));
                int moved=ShellFiles.positionItems(candidates.Count,candidates.ToArray(),destinations.Take(candidates.Count).ToArray());
                if(moved!=candidates.Count){Detail="Explorer position call "+moved;return false;}
                all=ShellFiles.Read(out step,out flags);
                if(candidates.Any(k=>!all.ContainsKey(k)||panes.Any(r=>r.IntersectsWith(cell(all[k]))))){
                    Detail="Explorer kept its positions";return false;
                }
            }
            originals.Clear();
            originals.UnionWith(all.Keys.Where(k=>pinned.Contains(k)&&!k.StartsWith("::")));
            vacancies.Clear();
            used=new HashSet<Point>(all.Values);
            foreach(var p in destinations)if(!used.Contains(p))vacancies[p]=cell(p);
            var hidden=all.Where(a=>pinned.Contains(a.Key)||a.Key.StartsWith("::{2CC5CA98",StringComparison.OrdinalIgnoreCase)).Select(a=>cell(a.Value)).ToList();
            string signature=rect.r+"x"+rect.b+" "+String.Join(";",hidden.Select(a=>a.ToString()));
            if(Active&&fingerprint==signature&&list==h&&GetProp(h,marker)==id){
                Detail="Explorer active, grouped "+hidden.Count+", free "+(all.Count-hidden.Count)+", repositioned "+candidates.Count;
                return true;
            }
            IntPtr result=CreateRectRgn(0,0,rect.r,rect.b);
            try{
                foreach(var area in hidden){
                    var a=area;a.Offset(-origin.X,-origin.Y);
                    IntPtr slot=CreateRectRgn(a.Left,a.Top,a.Right,a.Bottom);
                    if(slot==IntPtr.Zero)return false;
                    int ok=CombineRgn(result,result,slot,4);
                    DeleteObject(slot);if(ok<2)return false;
                }
                if(!SetProp(h,marker,id))return false;
                if(SetWindowRgn(h,result,true)==0){RemoveProp(h,marker);return false;}
                result=IntPtr.Zero;
            }finally{if(result!=IntPtr.Zero)DeleteObject(result);}
            Active=true;list=h;fingerprint=signature;
            Detail="Explorer active, grouped "+hidden.Count+", free "+(all.Count-hidden.Count)+", repositioned "+candidates.Count;
            return true;
        }catch(Exception e){Detail=e.Message;return false;}
    }
}
}
