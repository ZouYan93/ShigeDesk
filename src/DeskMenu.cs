// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class DeskMenu : ToolStripRenderer
    {
        private static readonly Color Surface=Ui.C(0x1B323E);
        private static readonly Color Secondary=Ui.C(0xAED0D5);
        private static readonly Color Danger=Ui.C(0xFFB7AE);
        private static readonly DeskMenu Painter=new DeskMenu();

        internal static void Theme(ToolStripDropDown popup)
        {
            popup.BackColor=Surface;popup.ForeColor=Color.White;
            popup.Font=Ui.F(13);popup.Renderer=Painter;popup.ShowItemToolTips=false;
            popup.DropShadowEnabled=true;popup.AutoSize=true;
            var menu=popup as ToolStripDropDownMenu;
            if(menu!=null){menu.ShowCheckMargin=false;menu.ShowImageMargin=false;}
            popup.ImageScalingSize=Ui.Size(19,19);
            int width=popup.OwnerItem==null?192:126;
            foreach(ToolStripItem item in popup.Items){
                if(item is ToolStripSeparator){
                    item.Margin=new Padding(0,Ui.P(2),0,Ui.P(2));
                    continue;
                }
                item.Font=Ui.F(13);
                item.Padding=new Padding(Ui.P(4),Ui.P(6),Ui.P(4),Ui.P(6));
                item.Margin=Padding.Empty;
                int measured=Ui.D(TextRenderer.MeasureText((item.Text??"").TrimStart('✓',' '),popup.Font).Width);
                width=Math.Max(width,Math.Min(420,measured+84));
                var branch=item as ToolStripMenuItem;
                if(branch!=null && branch.HasDropDownItems)Theme(branch.DropDown);
            }
            popup.Padding=new Padding(0,Ui.P(5),0,Ui.P(5));
            popup.MinimumSize=Ui.Size(width,0);
            // Give the clickable row the same full width as the painted selection.
            foreach(ToolStripItem item in popup.Items){
                if(item is ToolStripSeparator)continue;
                item.AutoSize=false;
                item.Size=Ui.Size(width,34);
            }
            popup.Opened+=delegate {
                if(popup.Width>1 && popup.Height>1){
                    var area=new Rectangle(0,0,popup.Width,popup.Height);
                    using(var path=Ui.Rounded(area,13))popup.Region=new Region(path);
                    popup.Invalidate();
                }
            };
        }
        private static string IconFor(string t)
        {
            if(t.StartsWith("恢复"))return "\ue7a7";
            if(t.Contains("导出"))return "\ue896";
            if(t.Contains("文件夹") || t.Contains("目录") || t.Contains("映射"))return "\ue8b7";
            if(t.StartsWith("添加") || t.StartsWith("新建"))return "\ue710";
            if(t.StartsWith("刷新") || t.Contains("重新检查"))return "\ue72c";
            if(t.StartsWith("搜索"))return "\ue721";
            if(t.Contains("排列"))return "\ue8cb";
            if(t.Contains("色彩"))return "\ue790";
            if(t.Contains("命名") || t.Contains("编辑"))return "\ue70f";
            if(t.Contains("解锁"))return "\ue785";
            if(t.Contains("锁定"))return "\ue72e";
            if(t=="折叠")return "\ue70e";
            if(t=="展开")return "\ue70d";
            if(t.Contains("移除") || t.Contains("回收站"))return "\ue74d";
            if(t.StartsWith("关闭"))return "\ue711";
            if(t.Contains("设置"))return "\ue713";
            if(t.Contains("登录") || t.Contains("退出"))return "\ue7e8";
            if(t.Contains("复制"))return "\ue8c8";
            if(t.Contains("日记") || t.Contains("随手记"))return "\ue70b";
            if(t.Contains("待办"))return "\ue73a";
            if(t.Contains("月历"))return "\ue787";
            if(t.Contains("列表"))return "\ue8fd";
            if(t.Contains("帮助"))return "\ue897";
            if(t.Contains("清除"))return "\ue75c";
            if(t.Contains("隐藏"))return "\ued1a";
            if(t.Contains("桌面"))return "\ue7f4";
            if(t.Contains("面板") || t.Contains("分区"))return "\ue80a";
            if(t.Contains("透明度") || t.Contains("浓度"))return "\ue793";
            return "\ue8a5";
        }
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.Clear(Surface);
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            Ui.Border(e.Graphics,Ui.C(0x466470),0,0,Ui.D(e.ToolStrip.Width)-1,Ui.D(e.ToolStrip.Height)-1,13);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int w=Ui.D(e.Item.Width),h=Ui.D(e.Item.Height);
            Ui.Fill(e.Graphics,Ui.C(0x35515D),10,h/2,w-20,1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var item=e.Item;var g=e.Graphics;
            int w=Ui.D(Math.Min(item.Width,item.Owner.ClientSize.Width)),h=Ui.D(item.Height);
            string text=(item.Text??"").Trim();
            bool check=text.StartsWith("✓");
            text=text.TrimStart('✓',' ');
            bool danger=text.StartsWith("移除此分区") || text.Contains("移到回收站") || text.StartsWith("退出");
            int split=text.IndexOf("Ctrl +",StringComparison.Ordinal);
            if(split<0 && text.EndsWith("F5"))split=text.Length-2;
            string keys="";
            if(split>0){ keys=text.Substring(split).Replace(" + ","+");text=text.Substring(0,split).TrimEnd(); }
            var branch=item as ToolStripMenuItem;
            bool arrow=branch!=null && branch.HasDropDownItems;
            bool over=item.Selected || item.Pressed;
            var fg=!item.Enabled?Ui.C(0x8198A0):danger?Danger:check?PopupStyle.Mint:Ui.white;
            var accent=!item.Enabled?fg:danger?Danger:check||over?PopupStyle.Mint:Secondary;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
            using(var brush=new SolidBrush(Surface))g.FillRectangle(brush,0,0,item.Width,item.Height);
            if(over && item.Enabled){
                int top=item.Bounds.Top<=Ui.P(2)?4:1;
                int bottom=item.Bounds.Bottom>=item.Owner.Height-Ui.P(2)?4:1;
                Ui.Fill(g,danger?Ui.C(0x55404A):Ui.C(0x2B515B),5,top,w-10,h-top-bottom,8);
            }
            if(item.Tag is Color){
                Ui.Fill(g,(Color)item.Tag,13,(h-14)/2,14,14,7);
                if(check)Ui.Sym(g,"\ue73e",12,0,16,h,10,PopupStyle.PenInk);
            }else Ui.Sym(g,check?"\ue73e":IconFor(text),9,0,22,h,14,accent);
            int right=arrow?34:17;
            if(keys!=""){
                int hint=Math.Max(24,Ui.D(TextRenderer.MeasureText(keys,Ui.F(11)).Width)+3);
                Ui.T(g,keys,w-hint-17,0,hint,h,11,Secondary,false,2);
                right+=hint+9;
            }
            Ui.T(g,text,39,0,w-40-right,h,13,fg,check);
            if(arrow)Ui.Sym(g,"\ue76c",w-34,0,22,h,10,accent);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){}
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e){}
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){}
        protected override void OnRenderItemImage(ToolStripItemImageRenderEventArgs e){}
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e){}
    }
}
