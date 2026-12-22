// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class SearchWindow : PopupStyle
    {
        private readonly TextBox input;
        private bool closing;

        internal SearchWindow(Tile parent,Rectangle anchor) : base(Math.Max(278,Math.Min(490,parent.W-30)),60)
        {
            Text=parent.Journal?"搜索日记和待办":"搜索分区";
            var work=Screen.FromRectangle(anchor).WorkingArea;
            Location=new Point(Math.Max(work.Left,Math.Min(work.Right-Width,anchor.Right-Width)),
                Math.Max(work.Top,Math.Min(work.Bottom-Height,anchor.Top-Ui.P(12))));
            input=new TextBox {
                AccessibleName=Text,Text=parent.Search,MaxLength=250,BorderStyle=BorderStyle.None,
                Font=Ui.F(15),ForeColor=Ui.white,BackColor=Well,Bounds=Ui.R(46,18,W-103,27)
            };
            input.TextChanged+=delegate{if(!parent.IsDisposed)parent.Search=input.Text;};
            input.KeyDown+=delegate(object sender,KeyEventArgs key) {
                if(key.KeyCode==Keys.Return || key.KeyCode==Keys.Escape){
                    key.SuppressKeyPress=true;
                    if(key.KeyCode==Keys.Escape)input.Clear();
                    Close();
                }
            };
            Controls.Add(input);
            var clear=new InkButton("","\ue711",new Rectangle(W-45,13,32,33),delegate{input.Clear();Close();});
            clear.Flat=true;clear.AccessibleName="清除搜索并关闭";Controls.Add(clear);
            Shown+=delegate{input.Focus();input.SelectAll();};
            FormClosing+=delegate{closing=true;};
            Deactivate+=delegate{if(!closing && Visible && !IsDisposed)Close();};
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            Ui.Fill(g,Well,8,8,W-16,44,12);
            Ui.Sym(g,"\ue721",14,9,30,42,15,Mint);
        }
    }
}
