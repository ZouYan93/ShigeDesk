// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Shige
{
    internal abstract class PopupStyle : Form
    {
        internal static readonly Color Mint=Ui.C(0x88EBD1);
        internal static readonly Color PenInk=Ui.C(0x123A3C);
        internal static readonly Color Subtle=Ui.C(0xB5CFD4);
        internal static readonly Color Well=Ui.C(0x132831);
        internal static readonly Color Edge=Ui.C(0x50717A);
        internal readonly int W,H;
        [DllImport("user32.dll")] protected static extern bool ReleaseCapture();
        [DllImport("user32.dll")] protected static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);

        protected PopupStyle(int w,int h)
        {
            W=w;H=h;
            AutoScaleMode=AutoScaleMode.None;
            Font=Ui.F(14);
            FormBorderStyle=FormBorderStyle.None;
            StartPosition=FormStartPosition.Manual;
            ShowInTaskbar=false;
            DoubleBuffered=true;
            KeyPreview=true;
            BackColor=Ui.C(0x1C3540);
            ForeColor=Color.White;
            ClientSize=Ui.Size(w,h);
            // Text-bearing popups must mask the desktop beneath their native controls.
            Opacity=1.0;
            using (var path=Ui.Rounded(ClientRectangle,18)) Region=new Region(path);
        }

        protected override CreateParams CreateParams
        {
            get { var p=base.CreateParams; p.ClassStyle|=0x20000; return p; }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            PaintSurface(g,ClientRectangle,ClientRectangle);
            Ui.Border(g,Color.FromArgb(115,166,217,216),0,0,W-1,H-1,18);
        }
        internal static void PaintSurface(Graphics g, Rectangle surface, Rectangle area)
        {
            using(var brush=new LinearGradientBrush(surface,Ui.C(0x264956),Ui.C(0x12232E),65f))
                g.FillRectangle(brush,area);
        }
        internal static Rectangle LogicalBounds(Rectangle r)
        {
            return Ui.R(r.X,r.Y,r.Width,r.Height);
        }
        internal static Point Logical(Point p) {return new Point(Ui.D(p.X),Ui.D(p.Y));}
        internal static string DayName(DateTime d) {return "周"+"日一二三四五六"[(int)d.DayOfWeek];}
        internal static string FriendlyDate(DateTime d)
        {
            return d.ToString(d.Year==DateTime.Today.Year?"M 月 d 日":"yyyy 年 M 月 d 日")+"  "+DayName(d);
        }
    }

    // Keep native button focus, keyboard and accessibility semantics.
    internal sealed class InkButton : Button
    {
        internal bool Filled, Picked, Flat;
        internal string Glyph;
        internal Color BaseFill=Color.Empty;
        private bool over;
        internal InkButton(string text,string glyph,Rectangle bounds,Action choose)
        {
            Text=text;Glyph=glyph;
            AccessibleName=text;
            Font=Ui.F(13,true);
            Bounds=PopupStyle.LogicalBounds(bounds);
            FlatStyle=FlatStyle.Flat;
            BackColor=PopupStyle.Well;
            SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|
                ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque,true);
            FlatAppearance.BorderSize=0;
            Cursor=Cursors.Hand;
            Click+=delegate {choose();};
        }
        protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;int w=Ui.D(Width),h=Ui.D(Height);
            // ButtonBase may skip background painting. Cover all reused buffer pixels,
            // including the corners, before drawing translucent hover and focus states.
            g.Clear(BaseFill.IsEmpty?BackColor:BaseFill);
            var popup=Parent as PopupStyle;
            if(BaseFill.IsEmpty && popup!=null) {
                var surface=popup.ClientRectangle;
                surface.Offset(-Left,-Top);
                PopupStyle.PaintSurface(g,surface,ClientRectangle);
            }
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            var fg=Filled?PopupStyle.PenInk:(Picked?PopupStyle.Mint:Ui.white);
            var bg=Filled?(over?Ui.C(0xB1F8E4):PopupStyle.Mint):
                Picked?Color.FromArgb(over?90:58,89,232,201):
                Color.FromArgb(over?42:Flat?0:20,255,255,255);
            Ui.Fill(g,bg,0,0,w,h,10);
            if (Picked || (Focused && ShowFocusCues))
                Ui.Border(g,Focused && ShowFocusCues?Color.White:Color.FromArgb(130,128,236,207),1,1,w-2,h-2,10);
            if (Text.Length==0) Ui.Sym(g,Glyph,0,0,w,h,14,fg);
            else {
                int gw=String.IsNullOrEmpty(Glyph)?0:21;
                int tw=Ui.D((int)Math.Ceiling(g.MeasureString(Text,Font,1000,StringFormat.GenericTypographic).Width));
                int start=Math.Max(2,(w-tw-gw)/2);
                if(gw>0)Ui.Sym(g,Glyph,start,0,16,h,14,fg);
                Ui.T(g,Text,start+gw,0,w-start-gw,h,13,fg,true);
            }
        }
    }
}
