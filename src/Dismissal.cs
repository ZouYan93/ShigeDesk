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
        internal Action<Point,IntPtr,int> DesktopPress;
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
            var point=new Point((short)at,(short)(at>>16));
            IntPtr target=WindowFromPoint(point);
            if(DesktopPress!=null && (packet.Buttons & 1)!=0)
                DesktopPress(point,target,Environment.TickCount);
            RoutePress(target);
        }
        internal void RoutePress(IntPtr target)
        {
            uint process;
            GetWindowThreadProcessId(target,out process);
            // All levels of the app's own menus belong to this process.
            if(process!=GetCurrentProcessId() && Outside!=null)Outside();
        }
    }

    internal sealed partial class DeskApp
    {
        private ContextMenuStrip openMenu;
        private string dismissedButton;
        private int dismissedAt;
        internal bool ConsumeMenuDismissal(string button)
        {
            bool recent=dismissedButton==button && unchecked((uint)(Environment.TickCount-dismissedAt))<400;
            dismissedButton=null;
            return recent;
        }
        internal bool MenuVisible { get { return openMenu!=null && !openMenu.IsDisposed && openMenu.Visible; } }

        internal void Popup(ContextMenuStrip menu,Point location,string button=null)
        {
            DismissMenu();
            CalendarFlyout.Dismiss();
            foreach(var t in Tiles)if(!t.IsDisposed && t.EditingSearch)t.HideSearch();
            DeskMenu.Theme(menu);
            menu.AutoClose=true;
            openMenu=menu;
            dismissedButton=null;
            menu.Opened+=delegate { TrackSelection(); };
            menu.Closed+=delegate(object sender,ToolStripDropDownClosedEventArgs e) {
                if(openMenu==menu){
                    openMenu=null;
                    if(e.CloseReason==ToolStripDropDownCloseReason.AppClicked && button!=null){
                        dismissedButton=button;
                        dismissedAt=Environment.TickCount;
                    }
                }
                TrackSelection();
                // A clicked command can still be running, or can open a different menu.
                if(!Exiting && !listener.IsDisposed)
                    listener.BeginInvoke((Action)delegate{if(!menu.IsDisposed)menu.Dispose();});
                else menu.Dispose();
            };
            try { menu.Show(location); }
            finally {
                if(!menu.Visible && openMenu==menu){
                    openMenu=null;
                    menu.Dispose();
                    TrackSelection();
                }
            }
        }

        internal void DismissMenu()
        {
            var menu=openMenu;
            if(menu!=null && !menu.IsDisposed && menu.Visible)
                menu.Close(ToolStripDropDownCloseReason.AppClicked);
        }

        internal bool NeedsOutside {
            get { return MenuVisible || CalendarFlyout.Opened ||
                Tiles.Any(t=>!t.IsDisposed && (t.HasSelection || t.EditingSearch)); }
        }

        internal void TrackSelection()
        {
            if (!Testing && !Exiting)
                listener.WatchOutside(NeedsOutside || WatchDesktopPress);
        }

        private void ExternalPress()
        {
            // Clicking the IME candidate window can look like an external click.
            // A real focus loss still ends editing through InlineSearch.OnLostFocus.
            ClearElsewhere(null,Tiles.FirstOrDefault(t=>!t.IsDisposed && t.ComposingSearch));
        }

        internal void ClearElsewhere(Tile retain,Tile retainSearch=null)
        {
            if (Tile.IsDragging) return;
            DismissMenu();
            CalendarFlyout.Dismiss();
            foreach (var tile in Tiles){
                if(tile.IsDisposed)continue;
                if(tile!=retain)tile.ClearSelection();
                if(tile!=retainSearch && tile.EditingSearch)tile.HideSearch();
            }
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
            App.ClearElsewhere(keepHere ? this : null,key=="search" && button==MouseButtons.Left ? this : null);
        }
    }
}
