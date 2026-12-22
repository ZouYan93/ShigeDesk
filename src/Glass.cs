// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Shige
{
    internal sealed class Glass : IDisposable
    {
        private struct Bmi
        {
            public int size;

            public int w;

            public int h;

            public ushort planes;

            public ushort bits;

            public int compression;

            public int bytes;

            public int horizontal;

            public int vertical;

            public int colors;

            public int important;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        private struct Blend
        {
            public byte op;

            public byte flags;

            public byte alpha;

            public byte fmt;
        }

        private IntPtr dc;

        private IntPtr dib;

        private IntPtr old;

        private IntPtr pixels;

        private Bitmap buffer;

        private Size size;

        internal int Error;

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr screen);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr h, IntPtr o);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr o);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr h, ref Bmi info, uint usage, out IntPtr pixels, IntPtr section, uint offset);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr desk, IntPtr dest, ref Size size, IntPtr source, ref Point origin, uint key, ref Blend blend, int flags);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(Point pt);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr h);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr h, IntPtr dc);

        [DllImport("gdi32.dll")]
        private static extern uint GetPixel(IntPtr h, int x, int y);

        internal int ScreenMatch(Tile t)
        {
            if (pixels == IntPtr.Zero || !t.IsHandleCreated || !Shell.IsWindowVisible(t.Handle))
            {
                return -1;
            }
            IntPtr dC = GetDC(IntPtr.Zero);
            if (dC == IntPtr.Zero)
            {
                return -1;
            }
            int num = 0;
            int num2 = 0;
            int num3 = 0;
            int num4 = 0;
            try
            {
                int num5 = ((!t.Loose) ? Ui.P(8f) : 0);
                int num6 = (t.Loose ? Math.Min(size.Height, Ui.P(160f)) : Math.Min(size.Height, Ui.P(42f)));
                Point point = t.PointToScreen(Point.Empty);
                int num7 = Math.Max(2, Ui.P(2f));
                for (int i = num5; i < num6; i += num7)
                {
                    if (num2 >= 14)
                    {
                        break;
                    }
                    for (int j = Ui.P(10f); j < size.Width - Ui.P(10f); j += num7)
                    {
                        if (num2 >= 14)
                        {
                            break;
                        }
                        uint num8 = (uint)Marshal.ReadInt32(pixels, (i * size.Width + j) * 4);
                        if (num8 >> 24 < 249)
                        {
                            continue;
                        }
                        Point pt = new Point(point.X + j, point.Y + i);
                        if (WindowFromPoint(pt) != t.Handle)
                        {
                            if (++num4 >= 12 && num == 0)
                            {
                                return -1;
                            }
                            continue;
                        }
                        num++;
                        uint pixel = GetPixel(dC, pt.X, pt.Y);
                        if (pixel != uint.MaxValue)
                        {
                            num2++;
                            int num9 = Math.Abs((int)((pixel & 0xFF) - ((num8 >> 16) & 0xFF))) + Math.Abs((int)(((pixel >> 8) & 0xFF) - ((num8 >> 8) & 0xFF))) + Math.Abs((int)(((pixel >> 16) & 0xFF) - (num8 & 0xFF)));
                            if (num9 <= 54)
                            {
                                num3++;
                            }
                        }
                    }
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, dC);
            }
            if (num < 4 || num2 < 4)
            {
                return -1;
            }
            return (int)(100.0 * (double)num3 / (double)num2);
        }

        internal void Paint(Tile tile)
        {
            Size size = Ui.Size(tile.W, tile.H);
            if (dc == IntPtr.Zero || this.size != size)
            {
                Dispose();
                this.size = size;
                Bmi info = new Bmi
                {
                    size = 40,
                    w = size.Width,
                    h = -size.Height,
                    bits = 32,
                    planes = 1
                };
                dc = CreateCompatibleDC(IntPtr.Zero);
                dib = CreateDIBSection(dc, ref info, 0u, out pixels, IntPtr.Zero, 0u);
                if (dib == IntPtr.Zero || dc == IntPtr.Zero)
                {
                    throw new Win32Exception();
                }
                old = SelectObject(dc, dib);
                buffer = new Bitmap(size.Width, size.Height, size.Width * 4, PixelFormat.Format32bppPArgb, pixels);
            }
            using (Graphics g = Graphics.FromImage(buffer))
            {
                tile.Render(g);
            }
            Blend blend = new Blend
            {
                alpha = byte.MaxValue,
                fmt = 1
            };
            Point origin = Point.Empty;
            Error = ((!UpdateLayeredWindow(tile.Handle, IntPtr.Zero, IntPtr.Zero, ref this.size, dc, ref origin, 0u, ref blend, 2)) ? Math.Max(1, Marshal.GetLastWin32Error()) : 0);
        }

        public void Dispose()
        {
            if (buffer != null)
            {
                buffer.Dispose();
                buffer = null;
            }
            if (old != IntPtr.Zero)
            {
                SelectObject(dc, old);
            }
            if (dib != IntPtr.Zero)
            {
                DeleteObject(dib);
            }
            if (dc != IntPtr.Zero)
            {
                DeleteDC(dc);
            }
            pixels = (old = (dib = (dc = IntPtr.Zero)));
        }
    }
}
