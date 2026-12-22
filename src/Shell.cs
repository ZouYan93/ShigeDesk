// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Shige
{
    internal static class Shell
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Info
        {
            public IntPtr icon;

            public int index;

            public uint attrib;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
            public string name;

            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
            public string type;
        }

        private static readonly Dictionary<string, string> commands = new Dictionary<string, string>
        {
            { "::Computer", "shell:MyComputerFolder" },
            { "::Recycle", "shell:RecycleBinFolder" },
            { "::Control", "shell:ControlPanelFolder" },
            { "::Settings", "ms-settings:" },
            { "::About", "ms-settings:about" }
        };

        [DllImport("user32.dll")]
        private static extern IntPtr FindWindowEx(IntPtr p, IntPtr prev, string cls, string name);

        [DllImport("user32.dll")]
        private static extern IntPtr SetParent(IntPtr w, IntPtr parent);

        [DllImport("user32.dll")]
        private static extern IntPtr GetParent(IntPtr w);

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr w);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);

        internal static bool Notify(int msg)
        {
            IntPtr intPtr = FindWindow(null, "ShigeDesk.Listener");
            if (intPtr != IntPtr.Zero)
            {
                return PostMessage(intPtr, msg, IntPtr.Zero, IntPtr.Zero);
            }
            return false;
        }

        internal static bool FreshLayer(IntPtr h)
        {
            int windowLong = GetWindowLong(h, -20);
            SetWindowLong(h, -20, windowLong & -524289);
            SetWindowLong(h, -20, windowLong | 0x80000);
            return (GetWindowLong(h, -20) & 0x80000) != 0;
        }

        [DllImport("user32.dll")]
        internal static extern bool IsWindowVisible(IntPtr h);

        [DllImport("user32.dll")]
        internal static extern bool ShowWindowAsync(IntPtr h, int show);

        internal static IntPtr ListOn(IntPtr view)
        {
            if (!(view == IntPtr.Zero))
            {
                return FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
            }
            return IntPtr.Zero;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint ExtractIconEx(string lib, int index, out IntPtr large, IntPtr small, uint count);

        private static Bitmap SystemIcon(string path)
        {
            int num;
            switch (path)
            {
            default:
                num = 221;
                break;
            case "::Settings":
                num = 316;
                break;
            case "::Control":
                num = 21;
                break;
            case "::Recycle":
                num = 31;
                break;
            case "::Computer":
                num = 15;
                break;
            }
            int index = num;
            IntPtr large;
            ExtractIconEx(Path.Combine(Environment.SystemDirectory, "shell32.dll"), index, out large, IntPtr.Zero, 1u);
            if (large == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                using (Icon icon = Icon.FromHandle(large))
                {
                    return icon.ToBitmap();
                }
            }
            finally
            {
                DestroyIcon(large);
            }
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr w, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr w, int index, int bits);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr w, ref Point pt);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, int flags);

        [DllImport("user32.dll")]
        internal static extern bool RegisterHotKey(IntPtr h, int id, int mods, int key);

        [DllImport("user32.dll")]
        internal static extern bool UnregisterHotKey(IntPtr h, int id);

        [DllImport("user32.dll")]
        internal static extern int RegisterWindowMessage(string msg);

        [DllImport("user32.dll")]
        internal static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        internal static extern bool DestroyIcon(IntPtr h);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SHGetFileInfo(string path, uint attrs, ref Info info, uint size, uint flags);

        public static Bitmap Extract(string path)
        {
            Info info = default(Info);
            try
            {
                if (commands.ContainsKey(path))
                {
                    return SystemIcon(path);
                }
                if (SHGetFileInfo(path, 0u, ref info, (uint)Marshal.SizeOf(info), 256u) == IntPtr.Zero || info.icon == IntPtr.Zero)
                {
                    return null;
                }
                using (Icon icon = Icon.FromHandle(info.icon))
                {
                    return icon.ToBitmap();
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                if (info.icon != IntPtr.Zero)
                {
                    DestroyIcon(info.icon);
                }
            }
        }

        public static IntPtr Desk()
        {
            string[] array = new string[2] { "Progman", "WorkerW" };
            foreach (string cls in array)
            {
                IntPtr intPtr = IntPtr.Zero;
                while ((intPtr = FindWindowEx(IntPtr.Zero, intPtr, cls, null)) != IntPtr.Zero)
                {
                    IntPtr intPtr2 = FindWindowEx(intPtr, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (intPtr2 != IntPtr.Zero && FindWindowEx(intPtr2, IntPtr.Zero, "SysListView32", null) != IntPtr.Zero)
                    {
                        return intPtr2;
                    }
                }
            }
            return IntPtr.Zero;
        }

        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h,int show);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h,int cmd);

        internal static bool HasParent(IntPtr h,IntPtr parent){return GetParent(h)==parent;}
        internal static bool RestoreLayer(IntPtr h,IntPtr parent,Rectangle rect)
        {
            if(h==IntPtr.Zero || !IsWindow(h))return false;
            bool hidden=IsIconic(h) || !IsWindowVisible(h);
            if(hidden)ShowWindow(h,4); // SW_SHOWNOACTIVATE
            if(parent==IntPtr.Zero){
                // Independent windows can be sent behind the shell on Win+D.
                SetWindowPos(h,IntPtr.Zero,0,0,0,0,0x13);
                return hidden;
            }
            // Only change the order among siblings in Explorer. Leave other apps alone.
            bool behind=false;
            var list=ListOn(parent);
            int guard=0;
            for(var above=GetWindow(h,3);above!=IntPtr.Zero && guard++<256;above=GetWindow(above,3)){
                if(above==list){behind=true;break;}
            }
            if(hidden || behind)Move(h,parent,rect,true);
            return hidden || behind;
        }

        public static bool Attach(IntPtr h, IntPtr dest, Rectangle rect)
        {
            int windowLong = GetWindowLong(h, -16);
            if (dest != IntPtr.Zero)
            {
                if (!IsWindow(dest))
                {
                    return false;
                }
                SetWindowLong(h, -16, (windowLong & 0x7FFFFFFF) | 0x40000000);
                SetParent(h, dest);
                if (GetParent(h) != dest)
                {
                    SetWindowLong(h, -16, windowLong);
                    return false;
                }
            }
            else
            {
                if (GetParent(h) != IntPtr.Zero)
                {
                    SetParent(h, IntPtr.Zero);
                }
                SetWindowLong(h, -16, (windowLong & -1073741825) | int.MinValue);
            }
            Move(h, dest, rect, true);
            FreshLayer(h);
            return true;
        }

        public static void Move(IntPtr h, IntPtr dest, Rectangle r, bool raise = false)
        {
            Point pt = r.Location;
            if (dest != IntPtr.Zero)
            {
                ScreenToClient(dest, ref pt);
            }
            SetWindowPos(h, IntPtr.Zero, pt.X, pt.Y, r.Width, r.Height, 0x10 | (raise ? 32 : 4));
        }

        public static void Open(string path)
        {
            try
            {
                if (commands.ContainsKey(path))
                {
                    Process.Start("explorer.exe", commands[path]);
                    return;
                }
                if (!Path.IsPathRooted(path) || (!Directory.Exists(path) && !File.Exists(path)))
                {
                    throw new FileNotFoundException("路径已失效，请检查文件位置。");
                }
                ProcessStartInfo processStartInfo = new ProcessStartInfo(path);
                processStartInfo.UseShellExecute = true;
                Process.Start(processStartInfo);
            }
            catch (Exception ex)
            {
                Ui.Warn(ex.Message);
            }
        }

        public static void Reveal(string path)
        {
            try
            {
                Process.Start("explorer.exe", "/select,\"" + path.Replace("\"", "") + "\"");
            }
            catch (Exception ex)
            {
                Ui.Warn(ex.Message);
            }
        }

        public static string ChooseFolder(string path)
        {
            FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog();
            folderBrowserDialog.Description = "选择要展示的文件夹";
            folderBrowserDialog.SelectedPath = path;
            folderBrowserDialog.ShowNewFolderButton = true;
            using (FolderBrowserDialog folderBrowserDialog2 = folderBrowserDialog)
            {
                return (folderBrowserDialog2.ShowDialog() == DialogResult.OK) ? folderBrowserDialog2.SelectedPath : null;
            }
        }
    }
}
