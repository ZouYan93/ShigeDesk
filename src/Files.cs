// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Threading;
using OleData=System.Runtime.InteropServices.ComTypes.IDataObject;
namespace Shige {
[ComImport,Guid("4657278A-411B-11D2-839A-00C04FD918D0")]
internal class ShellDropHelper {}
[ComImport,Guid("4657278B-411B-11D2-839A-00C04FD918D0"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface DropPreview {
    [PreserveSig]int DragEnter(IntPtr hwnd,OleData data,ref Point p,int effect);
    [PreserveSig]int DragLeave();
    [PreserveSig]int DragOver(ref Point p,int effect);
    [PreserveSig]int Drop(OleData data,ref Point p,int effect);
    [PreserveSig]int Show([MarshalAs(UnmanagedType.Bool)]bool visible);
}
internal sealed partial class Tile {
    readonly HashSet<string> chosen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    string anchor;
    string transferDir="";
    internal static bool OutsideDragThreshold(Point origin,Point current){
        var size=SystemInformation.DragSize;
        return !new Rectangle(origin.X-size.Width/2,origin.Y-size.Height/2,size.Width,size.Height).Contains(current);
    }
    int InsertAt(Hit hit, Point point) {
        if(hit==null||!hit.Key.StartsWith("f:"))return -1;
        var index=Z.Files.IndexOf(hit.Key.Substring(2));
        if(index<0)return -1;
        int mid=hit.Bounds.Left+hit.Bounds.Width/2;
        bool forward=dragOrigin==this && dragPaths!=null && dragPaths.Length>0 && Z.Files.IndexOf(dragPaths[0])<index;
        return index+((point.X>mid+4 || (forward && point.X>=mid-4))?1:0);
    }
    Point boxStart;
    Rectangle boxRect;
    bool drawingBox;
    HashSet<string> keep;
    DropPreview helper;
    static Tile dragOrigin;
    static Tile returningToDesktop;
    static string[] dragPaths;
    static bool internallyHandled;
    string dropLabel="";
    int dropIndex=-1;
    static bool IsPath(string f){return !String.IsNullOrWhiteSpace(f)&&!f.StartsWith("::")&&Path.IsPathRooted(f);}
    internal string[] Selected(){return VisibleFiles().Where(f=>chosen.Contains(f)).ToArray();}
    void StartSelection(Point p){
        if(moving||sizing||scrolling)return;
        bool ctrl=(ModifierKeys&Keys.Control)!=0;
        if(dragFile!=""){
            if((ModifierKeys&Keys.Shift)!=0&&anchor!=null){
                List<string> all=VisibleFiles();int left=all.IndexOf(anchor),right=all.IndexOf(dragFile);
                if(left>=0&&right>=0){
                    if(!ctrl)chosen.Clear();
                    foreach(string f in all.GetRange(Math.Min(left,right),Math.Abs(left-right)+1))chosen.Add(f);
                }
            }else if(ctrl){if(!chosen.Add(dragFile))chosen.Remove(dragFile);anchor=dragFile;}
            else if(!chosen.Contains(dragFile)){chosen.Clear();chosen.Add(dragFile);anchor=dragFile;}
            Invalidate();return;
        }
        if(p.Y<YBody||pressed!=""||Z.Fold)return;
        if(!ctrl)chosen.Clear();
        keep=new HashSet<string>(chosen,StringComparer.OrdinalIgnoreCase);
        drawingBox=true;boxStart=p;boxRect=Rectangle.Empty;Invalidate();
    }
    void UpdateBox(Point p){
        var r=Rectangle.FromLTRB(Math.Min(p.X,boxStart.X),Math.Min(p.Y,boxStart.Y),Math.Max(p.X,boxStart.X),Math.Max(p.Y,boxStart.Y));
        r.Intersect(new Rectangle(1,YBody,W-2,H-YBody-1));if(r==boxRect)return;
        boxRect=r;chosen.Clear();chosen.UnionWith(keep);
        foreach(var item in hits){
            if(!item.Key.StartsWith("f:"))continue;
            var test=item.Bounds;test.Inflate(-5,-3);
            if(test.IntersectsWith(r))chosen.Add(item.Key.Substring(2));
        }
        Invalidate();
    }
    void PaintSelection(Graphics g){
        if(drawingBox&&!boxRect.IsEmpty){
            var r=Ui.R(boxRect.X,boxRect.Y,boxRect.Width,boxRect.Height);
            using(var b=new SolidBrush(Color.FromArgb(66,32,141,249)))g.FillRectangle(b,r);
            using(var p=new Pen(Color.FromArgb(227,106,195,255),Math.Max(1,Ui.P(1))))g.DrawRectangle(p,r);
        }
        if(dropLabel=="")return;
        Ui.Border(g,Ui.hues[0],2,2,W-5,H-5,14);
        int w=Math.Min(215,W-22);
        Ui.Fill(g,Color.FromArgb(233,19,47,60),(W-w)/2,H-39,w,30,9);
        Ui.T(g,dropLabel,(W-w)/2+4,H-39,w-8,30,13,Ui.white,true,1);
        if(dropIndex>=0){
            var hit=dropIndex<Z.Files.Count?hits.FirstOrDefault(t=>t.Key=="f:"+Z.Files[dropIndex]):null;
            bool trailing=hit==null;
            if(trailing && dropIndex>0 && dropIndex<=Z.Files.Count)hit=hits.FirstOrDefault(t=>t.Key=="f:"+Z.Files[dropIndex-1]);
            if(hit!=null)Ui.Fill(g,Ui.hues[0],trailing?hit.Bounds.Right+2:hit.Bounds.Left-4,hit.Bounds.Top+5,3,hit.Bounds.Height-9,1);
        }
    }
    void MoveOnly(){
        var bounds=App.Work;Z.X=Math.Max(0,Math.Min(bounds.Width-W,Z.X));Z.Y=Math.Max(0,Math.Min(bounds.Height-H,Z.Y));
        if(host!=IntPtr.Zero)Shell.Move(Handle,host,Desired());else Location=Desired().Location;
    }
    void BeginFileDrag(string start){
        if(!chosen.Contains(start)){chosen.Clear();chosen.Add(start);}
        string[] files=Selected();if(files.Length==0)return;
        dragOrigin=this;dragPaths=files;internallyHandled=false;Capture=false;
        try{
            bool real=files.All(IsPath);
            if(real){
                if(Pins&&App.Native.CanReturn(files)){
                    returningToDesktop=App.Tiles.FirstOrDefault(t=>t.Loose && t.Visible);
                    if(returningToDesktop!=null)returningToDesktop.ShowFrame();
                }
                int result=ShellFiles.startFileDrag(Handle,files.Length,files,(Mapping||Loose||(ModifierKeys&Keys.Shift)!=0)?1:0);
                if(result>=0){
                    if(result==2&&!internallyHandled&&!Mapping&&!Loose){
                        Z.Files.RemoveAll(x=>files.Contains(x)&&!File.Exists(x)&&!Directory.Exists(x));App.Save();
                    }
                    return;
                }
            }
            var data=new DataObject();data.SetData("Shige.Items",Z.Id);
            if(real)data.SetData(DataFormats.FileDrop,files);
            DoDragDrop(data,DragDropEffects.Copy|DragDropEffects.Link);
        }catch(Exception ex){Ui.Warn("拖动失败，"+ex.Message);}
        finally{
            Tile lane=returningToDesktop;
            returningToDesktop=null;dragOrigin=null;dragPaths=null;
            if(lane!=null&&!lane.IsDisposed){lane.ClearDrop();lane.ShowFrame();}
            if(internallyHandled && App.Tiles.Any(t=>t!=this && t.HasSelection))ClearSelection();
            hover="";ClearDrop();App.TrackSelection();Invalidate();
        }
    }
    bool Pins{get{return !Mapping&&!Loose&&!Journal;}}
    void ClearDrop(){transferDir="";if(dropLabel!=""||dropIndex!=-1){dropLabel="";dropIndex=-1;Invalidate();}}
    void SetEffect(DragEventArgs e){
        if(!AllowDrop||e.Data==null||(dragPaths==null&&!e.Data.GetDataPresent(DataFormats.FileDrop))){e.Effect=DragDropEffects.None;return;}
        bool ctrl=(e.KeyState&8)!=0,move=(e.KeyState&4)!=0&&!ctrl;
        if(!Pins&&dragPaths!=null&&dragPaths.Any(f=>!IsPath(f))){e.Effect=DragDropEffects.None;return;}
        bool canMove=(e.AllowedEffect&DragDropEffects.Move)!=0;
        e.Effect=Pins?((e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy):
            (move&&canMove?DragDropEffects.Move:e.AllowedEffect&DragDropEffects.Copy);
        var pt=Logical(PointToClient(new Point(e.X,e.Y)));
        Hit hit=At(pt);
        int at=Pins?InsertAt(hit,pt):-1;
        transferDir=Loose?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):Z.Folder;
        string title=Loose?"桌面":Z.Title;
        if(Mapping && hit!=null && hit.Key.StartsWith("f:")){
            string target=hit.Key.Substring(2);
            if(listing.Folders.Contains(target)){transferDir=target;title=FileList.Label(target);}
        }
        if(returningToDesktop==this){
            e.Effect=(e.AllowedEffect&DragDropEffects.Link)!=0?DragDropEffects.Link:e.AllowedEffect&DragDropEffects.Copy;
            if(dropLabel!="放回桌面"){dropLabel="放回桌面";dropIndex=-1;Invalidate();}
            return;
        }
        string label=Pins?(dragOrigin==this?"调整图标顺序":dragOrigin!=null&&dragOrigin.Pins&&!ctrl?"移入此分区":"添加图标"):
            (e.Effect==DragDropEffects.Move?"移动到 ":"复制到 ")+title;
        if(dropLabel!=label||dropIndex!=at){dropLabel=label;dropIndex=at;Invalidate();}
    }
    protected override void OnDragEnter(DragEventArgs e){
        SetEffect(e);
        if(App.Testing)return;
        try{
            if(helper==null)helper=(DropPreview)new ShellDropHelper();
            var pt=new Point(e.X,e.Y);
            var com=e.Data as OleData;
            if(com!=null)helper.DragEnter(Handle,com,ref pt,(int)e.Effect);
        }catch(COMException){}
    }
    protected override void OnDragOver(DragEventArgs e){
        SetEffect(e);var pt=new Point(e.X,e.Y);
        if(helper!=null)helper.DragOver(ref pt,(int)e.Effect);
    }
    protected override void OnDragLeave(EventArgs e){if(helper!=null)helper.DragLeave();ClearDrop();}
    protected override void OnDragDrop(DragEventArgs e){
        SetEffect(e);
        try{
            if(e.Effect==DragDropEffects.None)return;
            string[] files=dragPaths??(e.Data.GetData(DataFormats.FileDrop) as string[]);
            if(files==null||files.Length==0)return;
            var pt=new Point(e.X,e.Y);
            if(helper!=null&&e.Data is OleData)helper.Drop((OleData)e.Data,ref pt,(int)e.Effect);
            if(returningToDesktop==this && dragOrigin!=null){
                try{
                    if(App.Native.PutBack(dragOrigin,files,pt))dragOrigin.chosen.Clear();
                    else e.Effect=DragDropEffects.None;
                }catch(Exception ex){e.Effect=DragDropEffects.None;Ui.Warn("放回桌面未完成，"+ex.Message);}
            }else if(Pins){
                LinkBlock(files,dropIndex,dragOrigin,(e.KeyState&8)!=0);
            }else{
                string dest=transferDir;
                bool move=e.Effect==DragDropEffects.Move;
                string[] transfer=ForTransfer(files,dest);
                if(transfer.Length==0){e.Effect=DragDropEffects.None;return;}
                Transfer(transfer,dest,move);
                // The shell operation owns the source on a move; the data provider must not delete it a second time.
                if(move)e.Effect=DragDropEffects.None;
            }
            internallyHandled=true;
        }finally{ClearDrop();}
    }
    internal void LinkBlock(string[] files,int at,Tile from,bool copy){
        if(!Pins)return;
        if(from==this && at>=0 && at<Z.Files.Count && files.Contains(Z.Files[at],StringComparer.OrdinalIgnoreCase))return;
        var list=files.Where(f=>IsPath(f)||(from!=null&&f.StartsWith("::"))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if(list.Count==0)return;
        var set=new HashSet<string>(list,StringComparer.OrdinalIgnoreCase);
        if(from!=this&&at<0)list.RemoveAll(f=>Z.Files.Any(v=>String.Equals(f,v,StringComparison.OrdinalIgnoreCase)));
        if(list.Count>0){
            if(at<0)at=Z.Files.Count;
            var adding=new HashSet<string>(list,StringComparer.OrdinalIgnoreCase);
            at-=Z.Files.Take(at).Count(f=>adding.Contains(f));
            Z.Files.RemoveAll(f=>adding.Contains(f));
            Z.Files.InsertRange(Math.Max(0,Math.Min(at,Z.Files.Count)),list);
        }
        if(!copy&&from!=null&&from!=this&&from.Pins){
            from.Z.Files.RemoveAll(f=>set.Contains(f));from.chosen.Clear();from.Invalidate();
        }
        App.ClearElsewhere(this);
        chosen.Clear();chosen.UnionWith(set);App.TrackSelection();
        if(Z.Fold){Z.Fold=false;Apply();}else Invalidate();
        App.Save();
    }
    internal static string[] ForTransfer(string[] files,string folder){
        string dest=Path.GetFullPath(folder).TrimEnd('\\');
        return files.Where(IsPath).Where(p=>{
            string f=Path.GetFullPath(p).TrimEnd('\\');
            return !String.Equals(f,dest,StringComparison.OrdinalIgnoreCase)
                &&!String.Equals(Path.GetDirectoryName(f),dest,StringComparison.OrdinalIgnoreCase)
                &&!dest.StartsWith(f+"\\",StringComparison.OrdinalIgnoreCase);
        }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    void Transfer(string[] files,string dest,bool move){
        if(files.Length==0||App.Testing)return;
        var t=new Thread(new ThreadStart(delegate{
            string error=null;
            try{
                int rc=ShellFiles.transfer(IntPtr.Zero,files.Length,files,dest,move?1:0);
                if(rc<0&&rc!=unchecked((int)0x800704c7))error=Marshal.GetExceptionForHR(rc).Message;
            }catch(Exception ex){error=ex.Message;}
            try{if(!IsDisposed)BeginInvoke((Action)delegate{
                if(error!=null)Ui.Warn("文件操作未完成，"+error);
                if(!IsDisposed)FineRefresh();
            });}catch(InvalidOperationException){}
        })){IsBackground=false,Name="Shige shell operations"};
        t.SetApartmentState(ApartmentState.STA);t.Start();
    }
    void CopyChosen(){
        var items=Selected().Where(IsPath).ToArray();if(items.Length==0)return;
        try{var paths=new StringCollection();paths.AddRange(items);Clipboard.SetFileDropList(paths);}catch(Exception e){Ui.Warn(e.Message);}
    }
    void PasteFiles(){
        try{
            if(!Clipboard.ContainsFileDropList())return;
            string[] files=Clipboard.GetFileDropList().Cast<string>().ToArray();
            if(Pins)LinkBlock(files,-1,null,true);
            else{var dest=Loose?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):Z.Folder;Transfer(ForTransfer(files,dest),dest,false);}
        }catch(Exception e){Ui.Warn(e.Message);}
    }
    void AddFileMenu(ContextMenuStrip m,string path){
        if(!chosen.Contains(path)){chosen.Clear();chosen.Add(path);Invalidate();}
        App.TrackSelection();
        if(IsPath(path))Ui.Option(m,"复制所选文件   Ctrl + C",CopyChosen);
        if(chosen.Count>1&&Pins)Ui.Option(m,"从分区移除 "+chosen.Count+" 个图标",RemoveChosen);
    }
    void RemoveChosen(){if(!Pins)return;Z.Files.RemoveAll(s=>chosen.Contains(s));chosen.Clear();App.TrackSelection();App.Save();Invalidate();}
    bool FileKeys(Keys key){
        if(key==(Keys.Control|Keys.A)){App.ClearElsewhere(this);chosen.Clear();chosen.UnionWith(VisibleFiles());App.TrackSelection();Invalidate();return true;}
        if(key==(Keys.Control|Keys.C)){CopyChosen();return true;}
        if(key==(Keys.Control|Keys.V)){PasteFiles();return true;}
        if(key==Keys.Escape){ClearSelection();App.TrackSelection();return true;}
        if(key==Keys.Enter&&chosen.Count==1){Shell.Open(chosen.First());return true;}
        if(key==Keys.Delete&&Pins&&chosen.Count!=0){RemoveChosen();return true;}
        return false;
    }
    internal void FineRefresh(){
        if(Mapping){debounce.Stop();RefreshMap(false);}
        else if(Loose)RefreshLoose();
        else Invalidate();
    }
    void DisposeInput(){if(helper!=null){Marshal.ReleaseComObject(helper);helper=null;}}
}
}
