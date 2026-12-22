// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace Shige
{
    // The layered panel owns every visible pixel. Its child edit retains Windows
    // text editing, clipboard and IME behavior without an additional top-level form.
    internal sealed class InlineSearch : TextBox
    {
        private readonly Tile owner;
        internal bool Composing;
        internal InlineSearch(Tile tile)
        {
            owner=tile;
            Font=Ui.F(13);
            AccessibleName=tile.Journal?"搜索日记和待办":"搜索本区文件";
            BorderStyle=BorderStyle.None;
            MaxLength=250;
            TabStop=false;
            Visible=false;
            Region=new Region(Rectangle.Empty);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Composing=false;
            base.OnLostFocus(e);
            if(!owner.EditingSearch || owner.IsDisposed || owner.Disposing)return;
            owner.BeginInvoke((Action)delegate {
                if(!owner.IsDisposed && owner.EditingSearch && !Focused)owner.HideSearch();
            });
        }

        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x10D)Composing=true; // WM_IME_STARTCOMPOSITION
            if(m.Msg==0x10E)Composing=false; // WM_IME_ENDCOMPOSITION
            base.WndProc(ref m);
            // Arrow keys, selections and IME changes may move the caret without a text change.
            if(owner!=null && owner.EditingSearch &&
                (m.Msg==0x100 || m.Msg==0x101 || m.Msg==0x10F || m.Msg==0xB1))
                owner.Invalidate();
        }
    }

    internal sealed partial class Tile
    {
        internal bool EditingSearch { get; private set; }
        internal bool ComposingSearch { get { return EditingSearch && query.Composing && query.Focused; } }
        private int searchAnchor=-1, searchOffset;

        internal Rectangle SearchField {
            get {
                int x=Journal?31+2*(W>=420?91:67):15;
                return new Rectangle(x,Journal?56:54,W-x-(Journal?16:15),33);
            }
        }
        internal Rectangle SearchTextBounds {
            get {
                var r=SearchField;
                int x=r.Left+(r.Width<90?4:33);
                return Ui.R(x,r.Top+5,Math.Max(4,r.Right-x-33),23);
            }
        }

        internal void HideSearch()
        {
            EditingSearch=false;
            if(searchAnchor>=0){searchAnchor=-1;Capture=false;}
            searchOffset=0;
            if(ActiveControl==query)ActiveControl=null;
            query.Visible=false;
            queryOpen=Search.Length!=0;
            App.TrackSelection();
            Invalidate();
        }

        private void FindText()
        {
            ClearTip();
            App.ClearElsewhere(null,this);
            if(Z.Fold){Z.Fold=false;Apply();App.Save();}
            queryOpen=true;
            EditingSearch=true;
            var area=SearchTextBounds;
            query.Bounds=new Rectangle(area.X,area.Top+(area.Height-query.PreferredHeight)/2,
                area.Width,query.PreferredHeight);
            query.Visible=true;
            query.Focus();
            query.SelectAll();
            App.TrackSelection();
            Invalidate();
        }

        private bool SearchKey(Keys keys)
        {
            if(keys==(Keys.Control|Keys.F)){query.SelectAll();Invalidate();return true;}
            if(keys!=Keys.Return && keys!=Keys.Escape)return false;
            if(keys==Keys.Escape)query.Clear();
            HideSearch();
            return true;
        }

        private int SearchWidth(Graphics g,int length)
        {
            length=Math.Min(length,Search.Length);
            if(length<=0)return 0;
            using(var format=new StringFormat(StringFormat.GenericTypographic)){
                format.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap;
                return (int)Math.Round(g.MeasureString(Search.Substring(0,length),query.Font,65535,format).Width);
            }
        }

        private int SearchIndex(int x)
        {
            int at=x-SearchTextBounds.Left+searchOffset;
            if(at<=0 || Search.Length==0)return 0;
            int[] stops=StringInfo.ParseCombiningCharacters(Search);
            using(var g=CreateGraphics()){
                int low=0,high=stops.Length;
                while(low<high){
                    int mid=(low+high)/2;
                    int end=mid+1<stops.Length?stops[mid+1]:Search.Length;
                    if(at*2<SearchWidth(g,stops[mid])+SearchWidth(g,end))high=mid;
                    else low=mid+1;
                }
                return low<stops.Length?stops[low]:Search.Length;
            }
        }

        private void StartSearchSelection(int x)
        {
            if(!EditingSearch || !query.Focused)FindText();
            searchAnchor=SearchIndex(x);
            query.Select(searchAnchor,0);
            Capture=true;
            Invalidate();
        }

        private void ExtendSearchSelection(int x)
        {
            int index=SearchIndex(x);
            query.Select(Math.Min(index,searchAnchor),Math.Abs(index-searchAnchor));
            Invalidate();
        }

        private void DrawSearch(Graphics g)
        {
            var r=SearchField;
            bool clear=Search.Length>0 || !Journal;
            bool active=EditingSearch;
            Ui.Fill(g,active?Color.FromArgb(84,12,43,55):hover=="search"?Ui.hover:
                Color.FromArgb(55,14,40,53),r.X,r.Y,r.Width,r.Height,11);
            Ui.Border(g,active?Color.FromArgb(183,135,238,215):Ui.line,r.X,r.Y,r.Width,r.Height,11);
            if(r.Width>=90)Ui.Sym(g,"\ue721",r.X+4,r.Y,26,r.Height,13,active?PopupStyle.Mint:Ui.lite);
            Add("search",r.X,r.Y,r.Width,r.Height);
            if(clear)Glyph(g,"clear","\ue711",r.Right-31,r.Y+1,"清除搜索");
            if(!active){
                string label=Search!=""?Search:!Journal?"搜索本区文件":W>410?"搜索文字或日期":"搜索";
                int pad=r.Width<90?4:33;
                Ui.T(g,label,r.X+pad,r.Y,r.Width-pad-(clear?33:6),r.Height,13,Search==""?Ui.lite:Ui.white);
                return;
            }

            var rect=SearchTextBounds;
            var state=g.Save();
            g.SetClip(rect);
            int start=SearchWidth(g,query.SelectionStart);
            int end=query.SelectionLength==0?start:SearchWidth(g,query.SelectionStart+query.SelectionLength);
            int caret=searchAnchor>=0 && query.SelectionStart<searchAnchor?start:end;
            int stroke=Math.Max(1,Ui.P(1));
            searchOffset=Math.Max(0,Math.Min(searchOffset,SearchWidth(g,Search.Length)-rect.Width+stroke));
            searchOffset=Math.Min(caret,Math.Max(searchOffset,caret-rect.Width+stroke));
            int left=rect.Left-searchOffset;
            if(end>start){
                using(var b=new SolidBrush(Color.FromArgb(140,37,149,148)))
                    g.FillRectangle(b,left+start,rect.Y,end-start,rect.Height);
            }
            using(var brush=new SolidBrush(Ui.white))
            using(var format=new StringFormat(StringFormat.GenericTypographic)){
                format.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
                format.LineAlignment=StringAlignment.Center;
                g.DrawString(Search,query.Font,brush,new RectangleF(left,rect.Top,65535,rect.Height),format);
            }
            if(start==end){
                using(var brush=new SolidBrush(PopupStyle.Mint))
                    g.FillRectangle(brush,left+start,rect.Top+Ui.P(2),stroke,rect.Height-Ui.P(4));
            }
            g.Restore(state);
        }
    }
}
