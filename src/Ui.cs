// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Shige
{
    internal static class Ui
    {
        public static float Scale = 1f;

        public static Color bg = C(2306364);

        public static Color top = Color.FromArgb(17, 255, 255, 255);

        public static Color hover = Color.FromArgb(39, 255, 255, 255);

        public static Color line = Color.FromArgb(61, 255, 255, 255);

        public static Color white = Color.White;

        public static Color lite = C(16054526);

        public static Color dim = C(14674418);

        public static Color ink = C(2439238);

        public static Color[] hues = new Color[5]
        {
            C(14286836),
            C(16769709),
            C(13954303),
            C(16768711),
            C(15786751)
        };

        private static Dictionary<int, Font> fonts = new Dictionary<int, Font>();

        public static int P(float n)
        {
            return (int)Math.Round(n * Scale);
        }

        public static int D(int n)
        {
            return (int)Math.Round((float)n / Scale);
        }

        public static Rectangle R(int x, int y, int w, int h)
        {
            return new Rectangle(P(x), P(y), Math.Max(0, P(x + w) - P(x)), Math.Max(0, P(y + h) - P(y)));
        }

        public static Size Size(int w, int h)
        {
            return new Size(P(w), P(h));
        }

        public static Color C(int hex)
        {
            return Color.FromArgb((hex >> 16) & 0xFF, (hex >> 8) & 0xFF, hex & 0xFF);
        }

        public static Font F(int size, bool bold = false, bool symbol = false)
        {
            int key = P(size) * 10 + (bold ? 1 : 0) + (symbol ? 2 : 0);
            if (!fonts.ContainsKey(key))
            {
                fonts[key] = new Font(symbol ? "Segoe MDL2 Assets" : "Microsoft YaHei UI", P(size), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            }
            return fonts[key];
        }

        public static GraphicsPath Rounded(Rectangle rect, int radius)
        {
            GraphicsPath graphicsPath = new GraphicsPath();
            int num = Math.Min(Math.Min(rect.Width, rect.Height), P(radius * 2));
            if (num < 2)
            {
                graphicsPath.AddRectangle(rect);
                return graphicsPath;
            }
            graphicsPath.AddArc(rect.Left, rect.Top, num, num, 180f, 90f);
            graphicsPath.AddArc(rect.Right - num, rect.Top, num, num, 270f, 90f);
            graphicsPath.AddArc(rect.Right - num, rect.Bottom - num, num, num, 0f, 90f);
            graphicsPath.AddArc(rect.Left, rect.Bottom - num, num, num, 90f, 90f);
            graphicsPath.CloseFigure();
            return graphicsPath;
        }

        public static void Fill(Graphics g, Color color, int x, int y, int w, int h, int radius = 0)
        {
            if (w <= 0 || h <= 0)
            {
                return;
            }
            using (SolidBrush brush = new SolidBrush(color))
            {
                if (radius == 0)
                {
                    g.FillRectangle(brush, R(x, y, w, h));
                    return;
                }
                using (GraphicsPath path = Rounded(R(x, y, w, h), radius))
                {
                    g.FillPath(brush, path);
                }
            }
        }

        public static void Border(Graphics g, Color c, int x, int y, int w, int h, int r)
        {
            using (Pen pen = new Pen(c, Math.Max(1, P(1f))))
            {
                using (GraphicsPath path = Rounded(R(x, y, w, h), r))
                {
                    g.DrawPath(pen, path);
                }
            }
        }

        public static void T(Graphics g, string s, int x, int y, int w, int h, int size, Color c, bool bold = false, int align = 0, bool symbol = false, bool multi = false)
        {
            if (string.IsNullOrEmpty(s) || w <= 0 || h <= 0)
            {
                return;
            }
            RectangleF rectangleF = R(x, y, w, h);
            using (StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic))
            {
                int alignment;
                switch (align)
                {
                default:
                    alignment = 0;
                    break;
                case 2:
                    alignment = 2;
                    break;
                case 1:
                    alignment = 1;
                    break;
                }
                stringFormat.Alignment = (StringAlignment)alignment;
                stringFormat.LineAlignment = ((!multi) ? StringAlignment.Center : StringAlignment.Near);
                stringFormat.Trimming = StringTrimming.EllipsisCharacter;
                stringFormat.FormatFlags = (multi ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap);
                Font font = F(size, bold, symbol);
                if ((double)c.GetBrightness() > 0.55)
                {
                    RectangleF layoutRectangle = rectangleF;
                    layoutRectangle.Offset(0f, Math.Max(1, P(0.8f)));
                    using (SolidBrush brush = new SolidBrush(Color.FromArgb(110, 12, 21, 34)))
                    {
                        g.DrawString(s, font, brush, layoutRectangle, stringFormat);
                    }
                }
                using (SolidBrush brush2 = new SolidBrush(c))
                {
                    g.DrawString(s, font, brush2, rectangleF, stringFormat);
                }
            }
        }

        public static void Sym(Graphics g, string s, int x, int y, int w, int h, int sz, Color c)
        {
            T(g, s, x, y, w, h, sz, c, false, 1, true);
        }

        public static void Warn(string s)
        {
            MessageBox.Show(s, "拾格", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
        }

        public static bool Ask(string s)
        {
            return MessageBox.Show(s, "拾格", MessageBoxButtons.OKCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.OK;
        }

        public static ToolStripItem Option(ToolStripDropDown menu, string text, Action a)
        {
            return menu.Items.Add(text, null, delegate
            {
                a();
            });
        }

        public static ContextMenuStrip Menu()
        {
            ContextMenuStrip contextMenuStrip = new ContextMenuStrip();
            contextMenuStrip.Font = F(13);
            contextMenuStrip.ShowImageMargin = false;
            contextMenuStrip.Padding = new Padding(P(4f));
            contextMenuStrip.AutoSize = true;
            return contextMenuStrip;
        }

        private static int menus;
        internal static bool MenuVisible { get { return menus>0; } }

        public static void Popup(ContextMenuStrip menu, Point point)
        {
            DeskMenu.Theme(menu);
            menu.Opened+=delegate{menus++;};
            menu.Closed += delegate
            {
                menus=Math.Max(0,menus-1);
                if (!menu.IsDisposed)
                {
                    menu.BeginInvoke((Action)delegate
                    {
                        menu.Dispose();
                    });
                }
            };
            menu.Show(point);
        }
    }
}
