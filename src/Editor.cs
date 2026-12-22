// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class Editor : PopupStyle
    {
        internal readonly TextBox Body;
        internal readonly Entry Record;
        internal bool IsTask;
        internal DateTime Day { get; private set; }

        private readonly InkButton task,note,date,save,today,tomorrow;
        private readonly string heading;
        private readonly Rectangle paper;
        private bool emptyError;

        private sealed class WritingBox : TextBox
        {
            internal string Hint;
            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if(m.Msg==15 && TextLength==0 && !String.IsNullOrEmpty(Hint) && IsHandleCreated)
                    using (var g=Graphics.FromHwnd(Handle))
                        Ui.T(g,Hint,3,0,Ui.D(Width)-5,23,14,Ui.C(0x90ABB2));
            }
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                if(Multiline) SendMessage(Handle,0x00B6,IntPtr.Zero,new IntPtr(-3*Math.Sign(e.Delta)));
                else base.OnMouseWheel(e);
            }
        }

        internal Editor(string title,string contents,Entry record) : base(record==null?424:512,record==null?180:396)
        {
            Record=record;heading=title;
            Text="拾格 · "+title;
            ShowInTaskbar=true;
            StartPosition=FormStartPosition.CenterScreen;
            var quit=ButtonAt("","\ue711",W-52,12,34,32,Cancel);
            quit.AccessibleName="关闭";quit.Flat=true;
            if(record!=null){
                task=ButtonAt("待办","\ue73a",22,60,81,36,delegate{Choose(true);});
                note=ButtonAt("日记","\ue70b",108,60,81,36,delegate{Choose(false);});
                date=ButtonAt("日期","\ue787",202,60,170,36,OpenDate);
                today=ButtonAt("今天","",380,60,52,36,delegate{SetDay(DateTime.Today);});
                tomorrow=ButtonAt("明天","",438,60,52,36,delegate{SetDay(DateTime.Today.AddDays(1));});
                SetDay(record.Date());
            }
            paper=record==null?new Rectangle(22,60,W-44,48):new Rectangle(22,114,W-44,H-198);
            Body=new WritingBox {
                Font=Ui.F(15),AccessibleName=record==null?title:"记录内容",
                BorderStyle=BorderStyle.None,BackColor=Well,ForeColor=Ui.white,
                Multiline=record!=null,AcceptsReturn=record!=null,AcceptsTab=false,
                ScrollBars=ScrollBars.None,WordWrap=true,MaxLength=record==null?60:1000000,
                Bounds=Ui.R(paper.Left+15,paper.Top+13,paper.Width-30,paper.Height-26),
                Text=contents??"",TabIndex=0
            };
            Controls.Add(Body);
            Body.GotFocus+=delegate{Invalidate();};
            Body.LostFocus+=delegate{Invalidate();};
            Body.TextChanged+=delegate{emptyError=false;Invalidate();};
            var cancel=ButtonAt("取消","",W-204,H-58,74,36,Cancel);
            save=ButtonAt("保存","\ue73e",W-120,H-58,98,36,Commit);
            save.Filled=true;
            CancelButton=cancel;
            if(record==null)AcceptButton=save;else Choose(record.Task);
            Shown+=delegate {
                Body.Focus();
                if(record==null)Body.SelectAll();
                else Body.Select(Body.TextLength,0);
            };
            KeyDown+=delegate(object sender,KeyEventArgs k){
                if(k.KeyCode==Keys.Return && (k.Control || (Body.Focused && Record!=null && IsTask && !k.Shift && !k.Alt))){
                    k.SuppressKeyPress=true;Commit();
                }
            };
        }
        private InkButton ButtonAt(string text,string icon,int x,int y,int w,int h,Action invoke)
        {
            var button=new InkButton(text,icon,new Rectangle(x,y,w,h),invoke);
            Controls.Add(button);return button;
        }
        internal void SetDay(DateTime value)
        {
            Day=value.Date;
            date.Text=FriendlyDate(Day);
            date.AccessibleName="日期 "+date.Text;
            today.Picked=Day==DateTime.Today;
            tomorrow.Picked=Day==DateTime.Today.AddDays(1);
            date.Picked=!today.Picked && !tomorrow.Picked;
            date.Invalidate();today.Invalidate();tomorrow.Invalidate();
            if(Body!=null)Body.Focus();
        }
        private void OpenDate()
        {
            var rect=date.RectangleToScreen(date.ClientRectangle);
            CalendarFlyout.Toggle(this,rect,Entry.Key(Day),false,null,delegate(string day) {
                DateTime d;
                if(DateTime.TryParseExact(day,"yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.None,out d))SetDay(d);
            },null);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            var pt=Logical(e.Location);
            if(e.Button!=MouseButtons.Left)return;
            if(pt.Y<52 && pt.X<W-56 && IsHandleCreated){
                ReleaseCapture();
                SendMessage(Handle,0xA1,new IntPtr(2),IntPtr.Zero);
            }else if(paper.Contains(pt))Body.Focus();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            Ui.Fill(g,Color.FromArgb(34,105,233,207),22,15,29,29,9);
            Ui.Sym(g,Record==null?"\ue8ac":"\ue70b",22,15,29,29,16,Mint);
            Ui.T(g,heading,62,10,W-125,38,17,Ui.white,true);
            Ui.Fill(g,Well,paper.X,paper.Y,paper.Width,paper.Height,13);
            Ui.Border(g,emptyError?Ui.C(0xFFA993):Body.Focused?Color.FromArgb(160,123,225,205):Edge,
                paper.X,paper.Y,paper.Width,paper.Height,13);
            if(Record!=null){
                string hint=IsTask?"Enter 保存    ·    Shift + Enter 换行":"Ctrl + Enter 保存    ·    Esc 取消";
                Ui.T(g,emptyError?"请填写内容":hint,24,H-58,265,36,12,emptyError?Ui.C(0xFFA993):Subtle);
                string count=Body.TextLength+" 字";
                Ui.T(g,count,W-125,paper.Bottom+3,99,20,11,Subtle,false,2);
            }else if(emptyError)Ui.T(g,"请填写名称",23,H-58,170,36,12,Ui.C(0xFFA993));
        }
        internal void Choose(bool value)
        {
            IsTask=value;
            task.Picked=value;note.Picked=!value;
            task.Invalidate();note.Invalidate();
            ((WritingBox)Body).Hint=value?"想完成什么？":"写下今天的见闻和想法…";
            Body.Invalidate();Body.Focus();Invalidate();
        }
        internal void Commit()
        {
            if(String.IsNullOrWhiteSpace(Body.Text)){
                emptyError=true;Body.Focus();Invalidate();return;
            }
            if(Record!=null){
                Record.Body=Body.Text.Trim();
                Record.Day=Entry.Key(Day);
                Record.Task=IsTask;
                Record.Done=Record.Done && IsTask;
            }
            DialogResult=DialogResult.OK;Close();
        }
        private void Cancel(){DialogResult=DialogResult.Cancel;Close();}
        internal static string NameText(string title,string old)
        {
            using(var editor=new Editor(title,old,null))
                return editor.ShowDialog()==DialogResult.OK?editor.Body.Text.Trim():null;
        }
    }
}
