// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class CalendarFlyout : PopupStyle
    {
        private static CalendarFlyout current;
        private static WeakReference dismissOwner;
        private bool closing;
        private static int dismissTime;
        private readonly Control caller;
        private readonly Rectangle anchor;
        private readonly Action<string> pick;
        private readonly HashSet<string> marked;
        private readonly bool filter;
        private readonly string selected;
        private DateTime cursorDate;
        private int hover=-1,pressed=-1;
        private bool keyboard;
        private const int First=10;
        internal static bool Opened { get { return current!=null && !current.IsDisposed; } }
        internal static void Dismiss()
        {
            var box=current;
            if (box!=null && !box.IsDisposed) box.Close();
        }
        internal static void Toggle(Control caller,Rectangle anchor,string selected,bool filter,
            IEnumerable<string> marked,Action<string> choose,Action finished)
        {
            if (Opened && current.caller==caller) { Dismiss();return; }
            Dismiss();
            if (dismissOwner!=null && dismissOwner.Target==caller && unchecked((uint)(Environment.TickCount-dismissTime))<420) {
                dismissOwner=null;return;
            }
            var fly=new CalendarFlyout(caller,anchor,selected,filter,marked,choose);
            current=fly;
            fly.FormClosed+=delegate {
                if (current==fly) current=null;
                if (finished!=null) finished();
            };
            var owner=caller as Editor;
            if(owner!=null)fly.Show(owner);
            else fly.Show();
            fly.Activate();
        }
        internal CalendarFlyout(Control caller,Rectangle anchor,string selected,bool filter,
            IEnumerable<string> marked,Action<string> pick) : base(322,364)
        {
            this.caller=caller;this.anchor=anchor;this.pick=pick;
            this.filter=filter;this.selected=selected;
            this.marked=new HashSet<string>(marked??Enumerable.Empty<string>());
            if(!DateTime.TryParseExact(selected,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                DateTimeStyles.None,out cursorDate) || cursorDate.Year<=1 || cursorDate.Year>=9999)cursorDate=DateTime.Today;
            Text=AccessibleName=filter?"筛选日期":"选择日期";
            Location=Place(anchor,Size,Screen.FromRectangle(anchor).WorkingArea);
        }

        internal static Point Place(Rectangle button,Size size,Rectangle work)
        {
            int gap=Ui.P(7),x=button.Right-size.Width,y=button.Bottom+gap;
            if (y+size.Height>work.Bottom-gap) y=button.Top-size.Height-gap;
            return new Point(Math.Max(work.Left+gap,Math.Min(x,work.Right-size.Width-gap)),
                Math.Max(work.Top+gap,Math.Min(y,work.Bottom-size.Height-gap)));
        }
        internal DateTime StartDay
        {
            get {
                DateTime month=new DateTime(cursorDate.Year,cursorDate.Month,1);
                return month.AddDays(-(((int)month.DayOfWeek+6)%7));
            }
        }
        private DateTime Day(int id) {return StartDay.AddDays(id-First);}
        internal Rectangle Box(int id)
        {
            if(id==0||id==1)return new Rectangle(id==0?232:270,12,34,32);
            if(id==2)return new Rectangle(16,314,filter?98:141,34);
            if(id==3)return new Rectangle(filter?122:165,314,filter?88:141,34);
            if(id==4)return new Rectangle(218,314,88,34);
            int i=id-First;
            return new Rectangle(14+42*(i%7),85+35*(i/7),42,35);
        }
        private int Target(Point p)
        {
            for(int id=0;id<(filter?5:4);id++)if(Box(id).Contains(p))return id;
            for(int id=First;id<First+42;id++)if(Box(id).Contains(p))return id;
            return -1;
        }
        private void Change(int months,int days)
        {
            try {
                var d=cursorDate.AddMonths(months).AddDays(days);
                if(d.Year>1 && d.Year<9999)cursorDate=d;
            }catch(ArgumentOutOfRangeException){}
            Invalidate();
        }
        internal void Choose(int id)
        {
            if(id<0)return;
            if(id<2){Change(id==0?-1:1,0);return;}
            string day;
            if(id==2 && filter)day="";
            else if(id<First)day=Entry.Key(DateTime.Today.AddDays(id-(filter?3:2)));
            else day=Entry.Key(Day(id));
            Accept(day);
        }
        private void Accept(string day)
        {
            if (!IsDisposed) Close();
            if (!caller.IsDisposed) pick(day);
        }
        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if(!closing && Visible && !IsDisposed && !Disposing) Close();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            closing=true;
            if((Control.MouseButtons&MouseButtons.Left)!=0 && anchor.Contains(Cursor.Position)){
                dismissOwner=new WeakReference(caller);dismissTime=Environment.TickCount;
            }
            base.OnFormClosing(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            hover=-1;Invalidate();base.OnMouseLeave(e);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            int id=Target(Logical(e.Location));
            if(id!=hover){hover=id;keyboard=false;Cursor=id<0?Cursors.Default:Cursors.Hand;Invalidate();}
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if(e.Button==MouseButtons.Left)pressed=Target(Logical(e.Location));
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            int id=Target(Logical(e.Location));
            if(e.Button==MouseButtons.Left && id==pressed)Choose(id);
            pressed=-1;
        }
        protected override void OnMouseWheel(MouseEventArgs e){Change(-Math.Sign(e.Delta),0);}
        protected override bool ProcessCmdKey(ref Message msg,Keys keys)
        {
            keyboard=true;
            switch(keys){
                case Keys.Escape:Close();break;
                case Keys.Enter:case Keys.Space:Accept(Entry.Key(cursorDate));break;
                case Keys.Left:Change(0,-1);break;
                case Keys.Right:Change(0,1);break;
                case Keys.Up:Change(0,-7);break;
                case Keys.Down:Change(0,7);break;
                case Keys.PageUp:Change(-1,0);break;
                case Keys.PageDown:Change(1,0);break;
                case Keys.Home:cursorDate=DateTime.Today;Invalidate();break;
                default:return base.ProcessCmdKey(ref msg,keys);
            }
            return true;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            Ui.T(g,cursorDate.ToString("yyyy 年 M 月"),21,8,196,40,17,Ui.white,true);
            for(int id=0;id<2;id++){
                var r=Box(id);
                Ui.Fill(g,hover==id?Ui.hover:Color.FromArgb(14,255,255,255),r.X,r.Y,r.Width,r.Height,9);
                Ui.Sym(g,id==0?"\ue76b":"\ue76c",r.X,r.Y,r.Width,r.Height,13,Ui.white);
            }
            for(int col=0;col<7;col++)
                Ui.T(g,"一二三四五六日"[col].ToString(),14+col*42,52,42,26,12,
                    col>=5?Mint:Subtle,true,1);
            for(int id=First;id<First+42;id++){
                var r=Box(id);var day=Day(id);var key=Entry.Key(day);
                bool active=selected==key,today=day==DateTime.Today;
                bool focus=keyboard && day==cursorDate;
                if(active || hover==id)
                    Ui.Fill(g,active?Mint:Ui.hover,r.X+4,r.Y,34,33,11);
                if((today && !active)||focus)
                    Ui.Border(g,focus?Ui.white:Mint,r.X+4,r.Y,34,33,11);
                Color fg=active?PenInk:today?Mint:day.Month==cursorDate.Month?Ui.white:Ui.C(0x86A0AC);
                bool dot=marked.Contains(key);
                Ui.T(g,day.Day.ToString(),r.X,r.Y,r.Width,dot?28:33,14,fg,active||today,1);
                if(dot)Ui.Fill(g,active?PenInk:Mint,r.X+19,r.Y+25,4,4,2);
            }
            Ui.Fill(g,Ui.line,16,303,W-32,1);
            string[] labels=filter?new[]{"全部日期","今天","明天"}:new[]{"今天","明天"};
            for(int i=0;i<labels.Length;i++){
                int id=i+2;var r=Box(id);
                bool chosen=selected==(filter && id==2?"":Entry.Key(DateTime.Today.AddDays(id-(filter?3:2))));
                Ui.Fill(g,hover==id?Ui.hover:chosen?Color.FromArgb(45,106,243,209):Color.FromArgb(20,255,255,255),r.X,r.Y,r.Width,r.Height,10);
                Ui.T(g,labels[i],r.X,r.Y,r.Width,r.Height,13,chosen?Mint:Ui.white,true,1);
            }
        }
    }
}
