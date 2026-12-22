// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace Shige
{
    internal sealed partial class DeskApp : ApplicationContext
    {
        private delegate void EventProc(IntPtr h, uint ev, IntPtr window, int obj, int index, uint thread, uint time);

        internal readonly bool Testing;

        internal bool Exiting;

        // Avoid painting panels over the current app before attaching to Explorer.
        internal bool DeferFrames;

        internal readonly Workspace Model;

        internal readonly Store Data;
        internal readonly NativeDesk Native;
        private string fileState="";

        internal readonly List<Tile> Tiles = new List<Tile>();

        internal readonly IconBank Bank;

        internal Size Work;

        internal int Revision;

        private readonly Bridge listener;

        private NotifyIcon tray;

        private Icon trayIcon;

        private bool hot;

        private bool showHot;

        private bool dirty;

        private Editor active;

        private System.Windows.Forms.Timer newDay;

        private bool disposed;

        private readonly System.Windows.Forms.Timer probe = new System.Windows.Forms.Timer();

        private EventProc callback;

        private IntPtr hook;

        private int retries;

        private int attempt;

        private string lastMatches = "";

        private bool verified;

        private IntPtr iconList;

        private bool masked;

        private EventWaitHandle release;

        internal Tile Journal
        {
            get
            {
                return Tiles.First((Tile t) => t.Journal);
            }
        }

        internal DeskApp(bool testing, string root, Size bounds, Workspace model)
        {
            Testing = testing;
            Work = bounds;
            Data = new Store(root);
            Native = new NativeDesk(this);
            Model = model ?? Data.Load(Work);
            Model.Opacity = Math.Min(92, Math.Max(21, Model.Opacity));
            listener = new Bridge();
            listener.Outside = ExternalPress;
            Bank = new IconBank(listener);
            if (!Testing)
            {
                listener.BeginInvoke(new Action(Launch));
            }
        }

        private void Launch()
        {
            listener.Signal = OnSignal;
            bool recovered = Data.Recovered;
            hot = Shell.RegisterHotKey(listener.Handle, 1, 16387, 74);
            showHot = Shell.RegisterHotKey(listener.Handle, 2, 16387, 32);
            trayIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray = new NotifyIcon
            {
                Icon = trayIcon,
                Text = "拾格  ·  双击显示面板，右键打开菜单",
                Visible = false
            };
            SetTrayStartup();
            tray.MouseDoubleClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    RestoreAll();
                }
            };
            tray.MouseClick += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Right)
                {
                    ShowMenu();
                }
            };
            DeferFrames=Model.Desktop;
            foreach (Zone z in Model.Zones.ToArray())
            {
                Build(z);
            }
            DeferFrames=false;
            if (Model.Desktop)
            {
                SetDesktop(true);
            }
            if (!File.Exists(Data.FilePath) || recovered)
            {
                Save();
            }
            if (recovered)
            {
                Ui.Warn("已从上次保存的备份恢复。原始文件保存在数据目录。");
            }
            StartDesktopEvents();
            StartUpdates();
            newDay = new System.Windows.Forms.Timer();
            newDay.Tick += delegate
            {
                foreach (Tile tile in Tiles)
                {
                    if (tile.Journal)
                    {
                        tile.Invalidate();
                    }
                }
                NextDay();
            };
            NextDay();
            System.Windows.Forms.Timer ready = new System.Windows.Forms.Timer
            {
                Interval = 2200
            };
            ready.Tick += delegate
            {
                ready.Stop();
                ready.Dispose();
                if (!Exiting)
                {
                    NoteStatus();
                }
            };
            ready.Start();
            if(Environment.GetCommandLineArgs().Contains("--settings"))ShowMenu();
            if ((!hot || !showHot) && tray.Visible)
            {
                tray.ShowBalloonTip(3500, "拾格", "部分快捷键已被占用，可从托盘打开。", ToolTipIcon.Info);
            }
        }

        private void NextDay()
        {
            newDay.Stop();
            newDay.Interval = (int)(DateTime.Today.AddDays(1.0).AddSeconds(1.0) - DateTime.Now).TotalMilliseconds + 1;
            newDay.Start();
        }

        internal Tile Build(Zone z)
        {
            Tile tile = new Tile(this, z);
            Tiles.Add(tile);
            if (!Testing && !z.Hidden && (!tile.Loose || Model.Desktop))
            {
                tile.Show();
                tile.ShowFrame();
            }
            else
            {
                IntPtr handle = tile.Handle;
            }
            tile.Start();
            return tile;
        }

        internal bool Save()
        {
            Revision++;
            dirty = true;
            try
            {
                Data.Save(Model);
                dirty = false;
                UpdateTiles();
                return true;
            }
            catch (Exception ex)
            {
                if (Testing)
                {
                    throw;
                }
                Ui.Warn("保存失败，当前数据仍保留在窗口中。请检查目录权限或磁盘空间。\r\n" + ex.Message);
                return false;
            }
        }

        internal bool Edit(Editor e)
        {
            if (active != null)
            {
                active.Activate();
                return false;
            }
            try
            {
                ClearElsewhere(null);
                active = e;
                return e.ShowDialog() == DialogResult.OK;
            }
            finally
            {
                active = null;
            }
        }

        internal void CopyText(string value)
        {
            try
            {
                Clipboard.SetText(value);
            }
            catch (Exception ex)
            {
                Ui.Warn(ex.Message);
            }
        }

        private void OnSignal(int id)
        {
            if (Exiting)
            {
                return;
            }
            if (active != null)
            {
                active.Activate();
                return;
            }
            if(id==6){ShowMenu();return;}
            if(id==3 || id==4)EndTemporaryHide();
            if (id == 1)
            {
                Journal.NewEntry(Model.PreferTask, Entry.Today());
            }
            if (id == 2)
            {
                RestoreAll();
            }
            if (id == 3)
            {
                Tile[] array = Tiles.ToArray();
                foreach (Tile tile in array)
                {
                    if (tile.IsDisposed || !tile.IsHandleCreated)
                    {
                        Zone z = tile.Z;
                        Tiles.Remove(tile);
                        tile.Dispose();
                        Build(z);
                    }
                }
                if (Model.Desktop)
                {
                    SetDesktop(true);
                }
            }
            if (id == 4)
            {
                Work = Measure();
                foreach (Tile tile2 in Tiles)
                {
                    tile2.Apply();
                    tile2.ShowFrame();
                }
                if (Model.Desktop)
                {
                    StartProbe();
                }
            }
            if (id == 5)
            {
                ExitThread();
            }
        }

        internal void AddZone(bool map, string path)
        {
            EndTemporaryHide();panelsHidden=false;
            string text;
            if (map)
            {
                if (string.IsNullOrEmpty(path))
                {
                    path = Shell.ChooseFolder("");
                }
                if (string.IsNullOrEmpty(path))
                {
                    return;
                }
                text = new DirectoryInfo(path).Name;
            }
            else
            {
                text = Editor.NameText("新建分区", "新分区");
                if (text == null)
                {
                    return;
                }
            }
            Zone zone = Model.Add(text, map ? "folder" : "pins", Tiles.Count % Ui.hues.Length);
            if (map)
            {
                zone.Folder = path;
            }
            int num = Tiles.Count % 6 * 22;
            zone.W = (map ? 390 : 330);
            zone.H = 265;
            zone.X = (Work.Width - zone.W) / 2 + num;
            zone.Y = 35 + num;
            Tile tile = Build(zone);
            tile.BringToFront();
            if (Model.Desktop)
            {
                SetDesktop(true);
            }
            Save();
        }

        internal void Remove(Tile t)
        {
            if (!t.Journal && Ui.Ask("移除「" + t.Z.Title + "」分区？\r\n所有原文件都会保留。"))
            {
                Tiles.Remove(t);
                Model.Zones.Remove(t.Z);
                if (t.host != IntPtr.Zero)
                {
                    Shell.Attach(t.Handle, IntPtr.Zero, t.Desired());
                }
                t.Dispose();
                Save();
            }
        }

        internal void ClosePanel(Tile tile)
        {
            if (tile.Loose || tile.IsDisposed || tile.Z.Hidden) return;
            ClearElsewhere(null);
            tile.Z.Hidden=true;
            tile.Hide();
            Save();
            if (!Tiles.Any(t=>!t.Loose && !t.Z.Hidden)) HideAll();
            else if (Model.Desktop && !Native.Active) StartProbe();
        }

        internal void ReopenPanel(Tile tile)
        {
            if (tile.Loose || tile.IsDisposed) return;
            EndTemporaryHide();panelsHidden=false;
            tile.Z.Hidden=false;
            if(!Testing){
                if(Model.Desktop && Tiles.Any(t=>t.Loose && !t.Visible)){
                    SetDesktop(true);
                    return;
                }
                tile.Apply();
                tile.Show();
                tile.BringToFront();
                tile.ShowFrame();
                if (Model.Desktop && !Native.Active) StartProbe();
            }
            Save();
        }

        internal void RestoreAll()
        {
            EndTemporaryHide();panelsHidden=false;
            if (Tiles.Any(t=>t.Z.Hidden)) {
                foreach(var t in Tiles)t.Z.Hidden=false;
                Save();
            }
            if (Testing) return;
            if (Model.Desktop)
            {
                foreach (Tile tile in Tiles)
                {
                    if (!tile.Visible)
                    {
                        tile.Show();
                    }
                    tile.ShowFrame();
                }
                if (!masked || !Native.Active)
                {
                    StartProbe();
                }
                Type typeFromProgID = Type.GetTypeFromProgID("Shell.Application");
                if (typeFromProgID != null)
                {
                    object obj = Activator.CreateInstance(typeFromProgID);
                    try
                    {
                        typeFromProgID.InvokeMember("MinimizeAll", BindingFlags.InvokeMethod, null, obj, null);
                        return;
                    }
                    finally
                    {
                        Marshal.ReleaseComObject(obj);
                    }
                }
                return;
            }
            foreach (Tile tile2 in Tiles)
            {
                if (tile2.Loose)
                {
                    tile2.Hide();
                    continue;
                }
                if (!tile2.Visible)
                {
                    tile2.Show();
                }
                tile2.BringToFront();
                tile2.ShowFrame();
            }
            Journal.Activate();
        }

        private void SetDesktop(bool value)
        {
            EndTemporaryHide();panelsHidden=false;
            StopProbe();
            Mask(false);
            IntPtr intPtr = (value ? Shell.Desk() : IntPtr.Zero);
            bool flag = value && intPtr == IntPtr.Zero;
            foreach (Tile tile in Tiles)
            {
                if (flag)
                {
                    break;
                }
                if (!tile.Visible && !tile.Z.Hidden)
                {
                    tile.Show();
                }
                if (tile.host == intPtr && Shell.HasParent(tile.Handle,intPtr))
                {
                    tile.Apply();
                    Shell.FreshLayer(tile.Handle);
                    tile.ShowFrame();
                    continue;
                }
                if (!Shell.Attach(tile.Handle, intPtr, tile.Desired()))
                {
                    flag = true;
                    break;
                }
                tile.host = intPtr;
                tile.ShowFrame();
                if (tile.surface.Error == 0)
                {
                    continue;
                }
                flag = true;
                break;
            }
            if (flag)
            {
                foreach (Tile tile2 in Tiles)
                {
                    if (tile2.host != IntPtr.Zero)
                    {
                        Shell.Attach(tile2.Handle, IntPtr.Zero, tile2.Desired());
                        tile2.host = IntPtr.Zero;
                    }
                    if(tile2.Visible)tile2.ShowFrame();
                }
                Ui.Warn("当前桌面环境无法固定面板，已切回独立窗口。");
            }
            Model.Desktop = value && !flag;
            if (!Model.Desktop)
            {
                foreach (Tile item in Tiles.Where((Tile t) => t.Loose))
                {
                    item.Hide();
                    item.StopWatchingDesktop();
                }
            }
            if (Model.Desktop)
            {
                foreach (var lane in Tiles.Where(t=>t.Loose)) lane.WatchDesktop();
                if (Tiles.Any(t=>!t.Loose && !t.Z.Hidden)) StartProbe(); else HideAll();
            }
            Save();
            NoteStatus();
        }

        private void Arrange()
        {
            EndTemporaryHide();
            if (!Ui.Ask("按屏幕尺寸重新排列全部分区？这会重设各区的位置和大小。"))
            {
                return;
            }
            Work = Measure();
            Model.Arrange(Work);
            foreach (Tile tile in Tiles)
            {
                tile.Z.Fold = false;
                tile.Apply();
                if (!tile.Visible && !tile.Z.Hidden && (!tile.Loose || Model.Desktop))
                {
                    tile.Show();
                }
            }
            Save();
        }

        private const string LoginPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

        private static bool LoginEnabled()
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(LoginPath))
                return key != null && String.Equals((key.GetValue("ShigeDesk") as string ?? "").Trim('"'),
                    Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }

        private static void ToggleLogin()
        {
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(LoginPath))
                {
                    if (LoginEnabled()) key.DeleteValue("ShigeDesk", false);
                    else
                    {
                        if (key.GetValue("ShigeDesk") != null &&
                            !Ui.Ask("已有另一份拾格设置为登录启动。改用当前程序吗？")) return;
                        key.SetValue("ShigeDesk", "\"" + Application.ExecutablePath + "\"");
                    }
                }
            }
            catch (Exception e) { Ui.Warn("启动项更改失败。" + e.Message); }
        }

        internal void ShowMenu()
        {
            ContextMenuStrip contextMenuStrip = Ui.Menu();
            Ui.Option(contextMenuStrip, hot ? "随手记     Ctrl + Alt + J" : "随手记", delegate
            {
                OnSignal(1);
            });
            Ui.Option(contextMenuStrip, showHot ? "唤出面板     Ctrl + Alt + 空格" : "唤出面板", RestoreAll);
            var closed=Tiles.Where(t=>!t.Loose && t.Z.Hidden).ToArray();
            if(closed.Length>0){
                var reopen=new ToolStripMenuItem("已关闭的面板 ("+closed.Length+")");
                foreach(var tile in closed){
                    var restore=tile;
                    Ui.Option(reopen.DropDown,restore.Z.Title,delegate{ReopenPanel(restore);});
                }
                contextMenuStrip.Items.Add(reopen);
            }
            if(panelsHidden)Ui.Option(contextMenuStrip,"恢复面板",RestoreAll);
            else Ui.Option(contextMenuStrip, "暂时隐藏面板", HideAll);
            VisibilityMenu(contextMenuStrip);
            Ui.Option(contextMenuStrip,settingsOnDesktop?"恢复通知图标":"隐藏通知图标，改用桌面右键",ToggleTray);
            Ui.Option(contextMenuStrip, (LoginEnabled() ? "✓  " : "    ") + "登录后启动拾格", ToggleLogin);
            contextMenuStrip.Items.Add(new ToolStripSeparator());
            Ui.Option(contextMenuStrip, "新建分区", delegate
            {
                AddZone(false, null);
            });
            Ui.Option(contextMenuStrip, "映射文件夹", delegate
            {
                AddZone(true, null);
            });
            Ui.Option(contextMenuStrip, Model.Desktop ? "解除固定并显示原图标" : "贴到桌面", delegate
            {
                if (Model.Desktop || Ui.Ask("贴到桌面后，拾格会调整被分区挡住的图标位置，并隐藏已分组的原图标。\r\n原文件保留在桌面目录。使用 Windows 全选时，隐藏图标也可能被选中。\r\n\r\n启用桌面模式？")) SetDesktop(!Model.Desktop);
            });
            if (Model.Desktop)
            {
                Ui.Option(contextMenuStrip, "重新检查桌面图标", StartProbe);
            }
            Ui.Option(contextMenuStrip, "重新排列布局", Arrange);
            ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("面板透明度");
            contextMenuStrip.Items.Add(toolStripMenuItem);
            int[] array = new int[6] { 25, 34, 44, 55, 72, 90 };
            foreach (int num2 in array)
            {
                int val = num2;
                Ui.Option(toolStripMenuItem.DropDown, ((num2 == Model.Opacity) ? "✓  " : "    ") + "底色浓度 " + num2 + "%", delegate
                {
                    Model.Opacity = val;
                    foreach (Tile tile in Tiles)
                    {
                        tile.Invalidate();
                    }
                    Save();
                });
            }
            contextMenuStrip.Items.Add(new ToolStripSeparator());
            Ui.Option(contextMenuStrip, "导出全部日记与待办", delegate
            {
                Journal.Export(true);
            });
            Ui.Option(contextMenuStrip, "打开数据目录", delegate
            {
                Shell.Open(Data.Dir);
            });
            UpdateOptions(contextMenuStrip);
            Ui.Option(contextMenuStrip, "使用帮助", delegate
            {
                Ui.Warn("拾格  1.6.0  ·  GPL-3.0-only\r\nCopyright (C) 2026 ZouYan93\r\nhttps://github.com/ZouYan93/ShigeDesk\r\n\r\n双击标题折叠，右上角 × 关闭当前面板。\r\n托盘菜单可恢复已关闭的面板，Ctrl + Alt + 空格全部唤回。\r\n从图标间隙拖出蓝框多选，Ctrl 加选，拖到另一分区可调整分组。\r\n拖入映射文件夹默认复制，按 Shift 移动。F5 刷新。\r\n日记标题栏切换列表或月历，月历按天展示待办。\r\n用 ‹ › 或 PageUp / PageDown 翻月，点日期查看，双击添加。\r\n双击桌面空白处临时隐藏或恢复图标。\r\n隐藏通知图标后，从桌面右键菜单打开拾格设置。\r\n点击文字编辑记录，勾选方框完成待办。\r\nCtrl + F 搜索，Ctrl + Enter 保存。\r\n\r\n数据目录\r\n" + Data.Dir);
            });
            Ui.Option(contextMenuStrip, "退出拾格", delegate
            {
                ExitThread();
            });
            Popup(contextMenuStrip, Cursor.Position);
        }

        protected override void ExitThreadCore()
        {
            if (active != null)
            {
                active.Activate();
            }
            else if (!dirty || Save())
            {
                Exiting = true;
                base.ExitThreadCore();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                disposed = true;
                Exiting = true;
                updateTimer.Dispose();
                StopDesktopEvents();
                EndTemporaryHide();
                StopProbe();
                Mask(false);
                if (newDay != null)
                {
                    newDay.Dispose();
                }
                DismissMenu();
                CalendarFlyout.Dismiss();
                listener.WatchOutside(false);
                listener.Outside=null;
                listener.Signal = null;
                if (hot)
                {
                    Shell.UnregisterHotKey(listener.Handle, 1);
                }
                if (showHot)
                {
                    Shell.UnregisterHotKey(listener.Handle, 2);
                }
                if(settingsOnDesktop)SettingsEntry.Enable(false);
                if (tray != null)
                {
                    tray.Visible = false;
                    tray.Dispose();
                }
                if (trayIcon != null)
                {
                    trayIcon.Dispose();
                }
                Tile[] array = Tiles.ToArray();
                foreach (Tile tile in array)
                {
                    if (tile.host != IntPtr.Zero && tile.IsHandleCreated)
                    {
                        Shell.Attach(tile.Handle, IntPtr.Zero, tile.Desired());
                    }
                    tile.Dispose();
                }
                Tiles.Clear();
                Bank.Dispose();
                listener.Dispose();
            }
            base.Dispose(disposing);
        }

        internal static Size Measure()
        {
            Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
            return new Size(Ui.D(workingArea.Width), Ui.D(workingArea.Height));
        }

        [STAThread]
        private static void Main()
        {
            var args=Environment.GetCommandLineArgs();
            if(args.Length>1 && args[1]=="--finish-update"){UpdatePackage.Finish(args);return;}
            if (args.Contains("--shutdown"))
            {
                Shell.Notify(Bridge.Stop);
                return;
            }
            bool createdNew;
            using (new Mutex(true, "Local\\ShigeDesk.b2309c95", out createdNew))
            {
                if (!createdNew)
                {
                    Shell.Notify(Environment.GetCommandLineArgs().Contains("--settings")?Bridge.Settings:Bridge.Restore);
                    return;
                }
                UpdatePackage.CleanupLater(args);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
                {
                    Ui.Scale = Math.Max(1f, graphics.DpiX / 96f);
                }
                string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ShigeDesk");
                try
                {
                    Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                    {
                        Ui.Warn("操作未完成。\r\n" + e.Exception.Message);
                    };
                    using (DeskApp context = new DeskApp(false, text, Measure(), null))
                    {
                        Application.Run(context);
                    }
                }
                catch (Exception ex)
                {
                    Ui.Warn("拾格启动失败，已有配置仍保存在原处。\r\n" + text + "\r\n" + ex.Message);
                }
            }
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr lib, EventProc callback, uint proc, uint thread, uint flags);

        [DllImport("user32.dll")]
        private static extern bool UnhookWinEvent(IntPtr hook);

        private void StopProbe()
        {
            verified = false;
            probe.Stop();
            probe.Tick -= CheckScreen;
            if (hook != IntPtr.Zero)
            {
                UnhookWinEvent(hook);
            }
            hook = IntPtr.Zero;
            callback = null;
        }

        private void StartProbe()
        {
            if (Testing || Exiting || temporarilyHidden || panelsHidden)
            {
                return;
            }
            StopProbe();
            Mask(false);
            retries = 0;
            attempt = 0;
            probe.Tick += CheckScreen;
            callback = delegate
            {
                if (!Exiting && !temporarilyHidden && !panelsHidden && Model.Desktop && !probe.Enabled && !verified && Tiles.Any((Tile t) => t.Visible))
                {
                    attempt = 0;
                    probe.Interval = 360;
                    probe.Start();
                }
            };
            hook = SetWinEventHook(3u, 3u, IntPtr.Zero, callback, 0u, 0u, 0u);
            probe.Interval = 340;
            probe.Start();
        }

        internal void DesktopExposed()
        {
            if (!Testing && !Exiting && Model.Desktop && !verified && !probe.Enabled)
            {
                attempt = 0;
                probe.Interval = 140;
                probe.Start();
            }
        }

        private void CheckScreen(object sender, EventArgs e)
        {
            probe.Stop();
            if (Exiting || !Model.Desktop || Tiles.Any((Tile t) => !t.Z.Hidden && (t.IsDisposed || !t.Visible)))
            {
                return;
            }
            int[] array = Tiles.Where(t=>!t.Z.Hidden).Select((Tile t) => (!t.Loose || t.listing.Paths.Count != 0) ? t.surface.ScreenMatch(t) : 100).ToArray();
            string text = string.Join(",", array);
            if (array.All((int i) => i >= 65))
            {
                StopProbe();
                verified = true;
                Mask(true);
                lastMatches = text;
                NoteStatus();
                return;
            }
            if (array.All((int i) => i >= 0) && array.Any((int i) => i < 65))
            {
                if (++retries > 2)
                {
                    // Do not persist a switch to floating mode during a shell animation.
                    Mask(false);
                    lastMatches=text;
                    NoteStatus();
                    return;
                }
                foreach (Tile tile in Tiles)
                {
                    Shell.FreshLayer(tile.Handle);
                    tile.ShowFrame();
                }
                probe.Interval = 500;
                probe.Start();
            }
            else if (attempt++ < 3)
            {
                probe.Interval = 350 + attempt * 200;
                probe.Start();
            }
            if (text != lastMatches)
            {
                lastMatches = text;
                NoteStatus();
            }
        }

        internal void Mask(bool enable)
        {
            if(Testing)return;
            if(enable&&verified&&Tiles.Any(t=>t.Loose)&&Tiles.All(t=>t.Z.Hidden || (t.IsHandleCreated&&t.Visible&&t.surface.Error==0))){
                var list=Shell.ListOn(Shell.Desk());
                if(list==IntPtr.Zero||!Shell.IsWindowVisible(list))return;
                if(masked&&Native.Active&&list==iconList)return;
                if(!BeginRecovery(list))return;
                iconList=list;
                masked=Native.Apply(list);
                if(!masked){Native.Unclip();EndRecovery();}
                foreach(var tile in Tiles)if(tile.Loose)tile.ShowFrame();
            }else{
                Native.Unclip();iconList=IntPtr.Zero;masked=false;EndRecovery();
            }
        }

        internal void HideAll()
        {
            panelsHidden=true;EndTemporaryHide();
            ClearElsewhere(null);
            StopProbe();
            Mask(false);
            foreach (Tile tile in Tiles)
            {
                tile.Hide();
            }
        }

        private void UpdateTiles()
        {
            string state=String.Join("|",Model.Zones.Select(z=>z.Id+"/"+z.X+","+z.Y+","+z.W+","+z.H+","+z.Fold+","+z.Hidden+"/"+String.Join(";",z.Files)));
            bool changed=state!=fileState;fileState=state;
            if(changed&&Native.Active)Native.Schedule();
            foreach(var t in Tiles)if(!t.IsDisposed){
                if(changed&&t.Loose&&!Native.Active)t.RefreshLoose();
                if(t.Home)t.Invalidate();
            }
        }

        internal void NoteStatus()
        {
            if (Testing)
            {
                return;
            }
            try
            {
                IEnumerable<string> second = from t in Tiles
                    where !t.IsDisposed
                    select t.Z.Kind + " " + t.Z.Title + " " + t.W + "x" + t.H + " @" + t.Z.X + "," + t.Z.Y + " attached=" + (t.host != IntPtr.Zero) + " visible=" + (t.IsHandleCreated && Shell.IsWindowVisible(t.Handle)) + " frameError=" + t.surface.Error + " count=" + (t.Journal ? Model.Entries.Count : t.VisibleFiles().Count);
                string path = Path.Combine(Data.Dir, "last-start.txt");
                File.WriteAllLines(path, new string[3]
                {
                    DateTime.Now.ToString("s") + "  Desktop=" + Model.Desktop + "  hotkeys=" + hot + "," + showHot + "  duplicateCellsClipped=" + masked,
                    "Matching visible pixels % (-1 means covered): " + lastMatches,
                    "Native desktop="+Native.Active+" "+Native.Detail
                }.Concat(second));
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private bool BeginRecovery(IntPtr list)
        {
            if (release != null)
            {
                return true;
            }
            string text = Path.Combine(Application.StartupPath, "ShigeIconRestore.exe");
            if (!File.Exists(text))
            {
                return false;
            }
            string text2 = "Local\\ShigeDesk." + Guid.NewGuid().ToString("N");
            try
            {
                release = new EventWaitHandle(false, EventResetMode.ManualReset, text2 + ".release");
                using (EventWaitHandle eventWaitHandle = new EventWaitHandle(false, EventResetMode.ManualReset, text2 + ".ready"))
                {
                    using (Process process = Process.GetCurrentProcess())
                    {
                        string arguments = process.Id + " " + listener.Handle.ToInt64() + " " + list.ToInt64() + " " + text2 + ".release " + text2 + ".ready";
                        ProcessStartInfo processStartInfo = new ProcessStartInfo(text, arguments);
                        processStartInfo.UseShellExecute = false;
                        processStartInfo.CreateNoWindow = true;
                        processStartInfo.WindowStyle = ProcessWindowStyle.Hidden;
                        ProcessStartInfo startInfo = processStartInfo;
                        using (Process process2 = Process.Start(startInfo))
                        {
                            if (eventWaitHandle.WaitOne(1400) && !process2.HasExited)
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            EndRecovery();
            return false;
        }

        private void EndRecovery()
        {
            if (release != null)
            {
                release.Set();
                release.Dispose();
                release = null;
            }
        }
    }
}
