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
    internal sealed partial class Tile
    {
        private DateTime focusDay=DateTime.Today;
        private List<Entry> monthSource;
        private string monthKey="";
        private List<Entry> monthItems=new List<Entry>();
        private Dictionary<string,List<Entry>> days=new Dictionary<string,List<Entry>>();
        private static readonly Color TodoColor=Ui.C(0xFFCB85);
        private static readonly Color MemoColor=Ui.C(0xA9DEFF);
        private bool revealAgenda;
        private string lastCell="";

        private string CreationDay {
            get { return Z.MonthView?Entry.Key(focusDay):(onlyDay==""?Entry.Today():onlyDay); }
        }
        private void SwitchView(bool month)
        {
            if (!Journal) return;
            DateTime d;
            if(month==Z.MonthView && !Z.Fold)return;
            if (month && DateTime.TryParseExact(onlyDay,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                DateTimeStyles.None,out d) && d.Year>1 && d.Year<9999) focusDay=d;
            Z.MonthView=month;
            onlyDay="";
            revealAgenda=false;
            if(Z.Fold){Z.Fold=false;Apply();}
            ResetScroll();
            App.Save();
        }
        private void GoToDay(DateTime day,bool showDetails)
        {
            if(day.Year<2 || day.Year>9998)return;
            bool same=day.Month==focusDay.Month && day.Year==focusDay.Year;
            focusDay=day.Date;
            revealAgenda=showDetails;
            if(same && showDetails)Invalidate();else ResetScroll();
        }
        private void StepMonth(int step)
        {
            DateTime first=new DateTime(focusDay.Year,focusDay.Month,1).AddMonths(step);
            int day=Math.Min(focusDay.Day,DateTime.DaysInMonth(first.Year,first.Month));
            GoToDay(new DateTime(first.Year,first.Month,day),false);
        }
        private bool MonthAction(string key)
        {
            if (!Journal) return false;
            if(key=="view-list" || key=="view-month"){SwitchView(key=="view-month");return true;}
            if(!Z.MonthView)return false;
            switch(key){
                case "month-back":StepMonth(-1);return true;
                case "month-forward":StepMonth(1);return true;
                case "month-now":GoToDay(DateTime.Today,false);return true;
                case "month-new":NewEntry(true,CreationDay);return true;
            }
            if(key.StartsWith("month-tick:")){
                string id=key.Substring(11);
                var item=monthItems.FirstOrDefault(e=>e.Id==id && e.Task);
                if(item!=null){focusDay=item.Date();Act("tick:"+id);}
                return true;
            }
            if (!key.StartsWith("cell:"))return false;
            DateTime value;
            if(DateTime.TryParseExact(key.Substring(5),"yyyy-MM-dd",CultureInfo.InvariantCulture,
                DateTimeStyles.None,out value))GoToDay(value,true);
            return true;
        }
        private bool MonthKey(Keys keys)
        {
            if(!Journal || !Z.MonthView || Z.Fold)return false;
            switch(keys){
                case Keys.PageUp: StepMonth(-1); break;
                case Keys.PageDown: StepMonth(1); break;
                case Keys.Home: GoToDay(DateTime.Today,false); break;
                case Keys.Left: GoToDay(focusDay.AddDays(-1),true); break;
                case Keys.Right: GoToDay(focusDay.AddDays(1),true); break;
                case Keys.Up: GoToDay(focusDay.AddDays(-7),true); break;
                case Keys.Down: GoToDay(focusDay.AddDays(7),true); break;
                case Keys.Return: NewEntry(true,CreationDay);break;
                default:return false;
            }
            return true;
        }
        private List<Entry> ExportList()
        {
            if(!Z.MonthView)return CurrentEntries();
            UpdateMonth(CurrentEntries());
            return monthItems;
        }
        private void UpdateMonth(List<Entry> entries)
        {
            string ym=Entry.Key(focusDay).Substring(0,7);
            if(ReferenceEquals(entries,monthSource) && monthKey==ym)return;
            monthSource=entries;monthKey=ym;
            string prefix=ym+"-";
            monthItems=entries.Where(e=>e.Day.StartsWith(prefix,StringComparison.Ordinal)).ToList();
            days=monthItems.GroupBy(e=>e.Day).ToDictionary(g=>g.Key,g=>g.OrderBy(e=>!e.Task?1:e.Done?2:0).ToList());
        }
        private int ViewToggle(Graphics g,int right)
        {
            bool shortMode=W<400;
            int width=shortMode?86:116,x=right-width-7;
            Ui.Fill(g,Color.FromArgb(71,10,31,42),x,9,width,30,10);
            for(int i=0;i<2;i++){
                var key=i==0?"view-list":"view-month";
                bool active=Z.MonthView==(i==1);
                int left=x+2+i*(width/2-1);
                int bw=width/2-2;
                if(active || hover==key)Ui.Fill(g,active?PopupStyle.Mint:Ui.hover,left,11,bw,26,8);
                var fg=active?PopupStyle.PenInk:Ui.white;
                if(!shortMode) Ui.Sym(g,i==0?"\ue8fd":"\ue787",left+4,11,16,26,12,fg);
                int shift=shortMode?0:15;
                Ui.T(g,i==0?"列表":"月历",left+shift,11,bw-shift,26,12,fg,true,1);
                Add(key,left,9,bw,30);
            }
            return x;
        }
        private void MonthControl(Graphics g,string key,string text,int x,int y,int w,bool symbol){
            Ui.Fill(g,hover==key?Ui.hover:Color.FromArgb(52,12,31,43),x,y,w,28,9);
            if(symbol)Ui.Sym(g,text,x,y,w,28,12,Ui.white);
            else Ui.T(g,text,x,y,w,28,12,Ui.white,true,1);
            if(key=="month-new")RowHit(key,x,y,w,28);
            else Add(key,x,y,w,28);
        }
        private void DrawMonth(Graphics g,List<Entry> entries)
        {
            UpdateMonth(entries);
            var first=new DateTime(focusDay.Year,focusDay.Month,1);
            int skip=((int)first.DayOfWeek+6)%7;
            var start=first.AddDays(-skip);
            int rows=Math.Max(5,(skip+DateTime.DaysInMonth(first.Year,first.Month)+6)/7);
            int usable=H-YBody-10;
            int cellH=Math.Max(70,Math.Min(124,(usable-129)/rows));
            int gridH=rows*cellH;
            List<Entry> agenda;
            if(!days.TryGetValue(Entry.Key(focusDay),out agenda))agenda=new List<Entry>();
            int agendaH=agenda.Count==0?56:agenda.Sum(e=>RowHeight(e));
            ScrollRange(gridH+54+agendaH);
            if(revealAgenda) {
                scroll=Math.Min(maximum,Math.Max(scroll,gridH+50+Math.Min(82,agendaH)-usable));
                revealAgenda=false;
            }
            // Keep month navigation and weekdays visible when the agenda scrolls.
            int y=YBody-72;
            Ui.T(g,first.ToString("yyyy 年 M 月"),19,y+4,141,38,18,Ui.white,true);
            if(W>=480){
                string[] legend={"待办","完成","日记"};
                Color[] colors={TodoColor,PopupStyle.Mint,MemoColor};
                for(int i=0;i<3;i++){
                    int lx=155+i*53;
                    Ui.Fill(g,colors[i],lx,y+20,6,6,3);
                    Ui.T(g,legend[i],lx+10,y+7,39,32,11,Ui.lite);
                }
            }
            MonthControl(g,"month-back","\ue76b",W-139,y+9,30,true);
            MonthControl(g,"month-now","今天",W-105,y+9,52,false);
            MonthControl(g,"month-forward","\ue76c",W-49,y+9,30,true);
            const int left=15;
            int area=W-30;
            for(int i=0;i<7;i++) Ui.T(g,"一二三四五六日"[i].ToString(),
                left+i*area/7,y+43,area/7,26,12,i>4?PopupStyle.Mint:Ui.lite,true,1);
            var state=g.Save();
            g.SetClip(Ui.R(1,YBody,W-2,usable));
            y=YBody-scroll;
            for(int i=0;i<rows*7;i++){
                int col=i%7,top=y+i/7*cellH;
                if(top>=H-10 || top+cellH<=YBody)continue;
                int x=left+col*area/7,w=left+(col+1)*area/7-x-3;
                DrawDay(g,start.AddDays(i),x,top,w,cellH-3);
            }
            int baseY=y+gridH+6;
            Ui.Fill(g,Ui.line,17,baseY,W-34,1);
            Ui.T(g,PopupStyle.FriendlyDate(focusDay),20,baseY+4,W-122,35,14,Ui.white,true);
            MonthControl(g,"month-new","＋ 待办",W-92,baseY+9,72,false);
            int rowY=baseY+45;
            if(agenda.Count==0){
                Ui.T(g,Search=="" && filter==0?"这一天还没有记录":"这一天没有符合筛选的记录",
                    22,rowY,W-44,36,13,Ui.lite);
            }
            foreach(var record in agenda){
                if(rowY>=H-10)break;
                int h=RowHeight(record);
                if(rowY+h>YBody)DrawEntry(g,record,rowY,h);
                rowY+=h;
            }
            g.Restore(state);
        }

        private static Color KindColor(Entry e){return !e.Task?MemoColor:e.Done?PopupStyle.Mint:TodoColor;}
        private void DrawDay(Graphics g,DateTime day,int x,int y,int w,int h)
        {
            bool selected=day==focusDay,today=day==DateTime.Today,inMonth=day.Month==focusDay.Month;
            string date=Entry.Key(day),key="cell:"+date;
            List<Entry> items;
            int count=days.TryGetValue(date,out items)?items.Count:0;
            Ui.Fill(g,selected?Color.FromArgb(112,15,91,90):hover==key?Color.FromArgb(82,218,248,251):
                Color.FromArgb(inMonth?(count>0?92:56):22,9,30,44),x,y,w,h,9);
            if(selected)Ui.Border(g,PopupStyle.Mint,x,y,w-1,h-1,9);
            bool compact=w<58;
            int show=Math.Min(count,Math.Min(5,(h-28)/19));
            int extra=count-show;
            int dX=compact?(extra>0?x+1:x+(w-23)/2):x+5;
            int dw=compact && extra>0?20:23;
            if(today)Ui.Fill(g,PopupStyle.Mint,dX,y+4,dw,22,8);
            Ui.T(g,day.Day.ToString(),dX,y+4,dw,22,13,today?PopupStyle.PenInk:
                (inMonth?Ui.white:Color.FromArgb(127,215,227,233)),inMonth,1);
            string hint=count>0?String.Join("\n",items.Take(4).Select(e=>(e.Task?(e.Done?"✓ ":"○ "):"日记 · ")+
                LineOf(e,35))):"";
            RowHit(key,x,y,w,h,hint);
            if(count==0)return;
            if(extra>0){
                int room=x+w-dX-dw-2;
                string more=extra>99 || (room<19 && extra>9)?"+":"+"+extra;
                Ui.T(g,more,dX+dw,y+4,room,21,room<18?9:10,Ui.white,true,2);
            }
            int r=y+27, spare=h-28-show*19;
            for(int m=0;m<show;m++){
                var e=items[m];
                Color color=KindColor(e);
                bool strike=e.Task && e.Done;
                int tx=x+(compact?7:19);
                int tw=x+w-tx-(compact?3:5);
                string title=LineOf(e,42);
                string eventKey=e.Task?"month-tick:"+e.Id:"";
                bool due=eventKey!="" && hover==eventKey;
                bool wrap=spare>=18 && g.MeasureString(title,Ui.F(11),1000,StringFormat.GenericTypographic).Width>Ui.P(tw);
                if(wrap)spare-=18;
                int bh=wrap?35:17;
                Ui.Fill(g,Color.FromArgb(due?93:41,color),x+3,r,w-6,bh,5);
                if(compact)Ui.Fill(g,color,x+4,r+2,2,bh-4,1);
                else if(e.Task) {
                    if(strike){
                        Ui.Fill(g,color,x+6,r+3,11,11,3);
                        Ui.Sym(g,"\ue73e",x+6,r+2,11,13,8,PopupStyle.PenInk);
                    }else Ui.Border(g,color,x+6,r+3,10,10,3);
                    RowHit(eventKey,x+3,r,16,17,strike?"恢复待办":"标为完成");
                }else Ui.Sym(g,"\ue70b",x+4,r,14,17,10,color);
                Ui.T(g,title,tx,r+(wrap?2:0),tw,bh,11,strike?Ui.dim:Ui.white,false,0,false,wrap);
                if(strike && !wrap){
                    int len=Math.Min(tw,Ui.D((int)Math.Ceiling(g.MeasureString(title,Ui.F(11),1000,StringFormat.GenericTypographic).Width)));
                    Ui.Fill(g,Color.FromArgb(155,205,224,225),tx,r+9,len,1);
                }
                r+=bh+2;
            }
        }
        private static string LineOf(Entry item,int limit)
        {
            string body=item.Body??"";
            int end=body.IndexOf('\n',0,Math.Min(body.Length,limit+1));
            int length=end<0?Math.Min(limit,body.Length):Math.Min(end,limit);
            if(length>0 && Char.IsHighSurrogate(body[length-1]))length--;
            return body.Substring(0,length).Trim()+(length<Math.Min(body.Length,end<0?body.Length:end)?"…":"");
        }
    }
}
