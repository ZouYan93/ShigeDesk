// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Shige
{
    internal partial class Bridge
    {
        // A desktop child and Explorer may share the foreground window.
        // Listen asynchronously for mouse button presses only while needed.
        [StructLayout(LayoutKind.Sequential)]
        private struct Device { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
        [StructLayout(LayoutKind.Explicit, Size=48)]
        private struct MousePacket
        {
            [FieldOffset(0)] public uint Type;
            [FieldOffset(28)] public ushort Buttons;
        }

        [DllImport("user32.dll")] private static extern bool RegisterRawInputDevices(ref Device device, uint count, uint size);
        [DllImport("user32.dll")] private static extern uint GetRawInputData(IntPtr handle, uint command, out MousePacket input, ref uint size, uint header);
        [DllImport("user32.dll")] private static extern int GetMessagePos();
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

        private bool listening;
        internal Action Outside;
        internal void WatchOutside(bool value)
        {
            if (value == listening || IsDisposed) return;
            var device = new Device {
                Page=1, Usage=2, Flags=value ? 0x100u : 1u, Target=value ? Handle : IntPtr.Zero
            };
            if (RegisterRawInputDevices(ref device, 1, (uint)Marshal.SizeOf(device))) listening=value;
        }
        private void ReadMouse(IntPtr raw)
        {
            if (!listening || Outside==null) return;
            uint size=48;
            MousePacket packet;
            if (GetRawInputData(raw,0x10000003,out packet,ref size,24)!=48 ||
                packet.Type!=0 || (packet.Buttons & 0x155)==0) return;
            int at=GetMessagePos();
            uint process;
            GetWindowThreadProcessId(WindowFromPoint(new Point((short)at,(short)(at>>16))),out process);
            if (process!=GetCurrentProcessId()) Outside();
        }
    }

    internal sealed partial class DeskApp
    {
        internal void TrackSelection()
        {
            if (!Testing && !Exiting)
                listener.WatchOutside(CalendarFlyout.Opened || Tiles.Any(t=>!t.IsDisposed && t.HasSelection));
        }

        internal void ClearElsewhere(Tile retain)
        {
            if (Tile.IsDragging) return;
            CalendarFlyout.Dismiss();
            foreach (var tile in Tiles)
                if (tile!=retain && !tile.IsDisposed) tile.ClearSelection();
            TrackSelection();
        }
    }

    internal sealed partial class Tile
    {
        internal static bool IsDragging { get { return dragOrigin!=null; } }
        internal bool HasSelection { get { return chosen.Count!=0; } }
        internal void ClearSelection()
        {
            bool wasSelected=HasSelection || drawingBox || hover.StartsWith("f:");
            chosen.Clear();
            anchor=null;
            keep=null;
            if (drawingBox || dragFile!="")
            {
                drawingBox=false;
                boxRect=Rectangle.Empty;
                dragFile=pressed="";
                if (Capture) Capture=false;
            }
            if (hover.StartsWith("f:")) hover="";
            if (wasSelected) Invalidate();
        }
        internal void BeginPointer(Point point, MouseButtons button, bool ctrl)
        {
            string key=KeyAt(point);
            bool keepHere=!Journal && (key.StartsWith("f:") || key=="thumb" ||
                (button==MouseButtons.Left && ctrl && key=="" && point.Y>=YBody));
            App.ClearElsewhere(keepHere ? this : null);
        }
    }
}
