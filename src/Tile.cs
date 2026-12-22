// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Shige
{
    internal sealed partial class Tile : Form
    {
        internal sealed class Hit
        {
            public Rectangle Bounds;

            public string Key;

            public string Info;

            public Hit(string k, Rectangle r, string t)
            {
                Key = k;
                Bounds = r;
                Info = t;
            }
        }

        private readonly List<FileSystemWatcher> deskWatch = new List<FileSystemWatcher>();

        private readonly System.Windows.Forms.Timer deskTimer = new System.Windows.Forms.Timer
        {
            Interval = 420
        };

        internal readonly Glass surface = new Glass();

        private bool paintQueued;
        private bool frameReady;

        private string cacheQuery;

        private string cacheDay;

        private int cacheFilter = -1;

        private int cacheRevision = -1;

        private List<Entry> cached;

        private readonly HashSet<string> drawnIcons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        internal readonly DeskApp App;

        internal Zone Z;

        private readonly TextBox query;

        private readonly ToolTip tips = new ToolTip
        {
            InitialDelay = 650,
            ShowAlways = true,
            ReshowDelay = 200
        };

        private readonly System.Windows.Forms.Timer debounce = new System.Windows.Forms.Timer
        {
            Interval = 370
        };

        private FileSystemWatcher watcher;

        private int updateQueued;

        internal FileList listing = new FileList();

        private int version;
        private bool scanning, scanAgain;

        internal bool queryOpen;

        internal int filter;

        internal string onlyDay = "";

        private int scroll;

        private int maximum;

        private int thumbTrack;

        private int thumbHeight;

        private string hover = "";

        private string tip = "";

        private string pressed = "";

        private string dragFile = "";

        private Point down;

        private Point origin;

        private int oldW;

        private int oldH;

        private int oldScroll;

        private bool moving;

        private bool sizing;

        private bool scrolling;

        internal IntPtr host;

        private readonly List<Hit> hits = new List<Hit>();

        private readonly HashSet<string> visibleIcons = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private bool iconUpdate;

        internal bool Loose
        {
            get
            {
                return Z.Kind == "loose";
            }
        }

        internal bool Home
        {
            get
            {
                return Z.Kind == "home";
            }
        }

        internal bool Journal
        {
            get
            {
                return Z.Kind == "journal";
            }
        }

        internal bool Mapping
        {
            get
            {
                return Z.Kind == "folder";
            }
        }

        internal Color Hue
        {
            get
            {
                return Ui.hues[Z.Accent % Ui.hues.Length];
            }
        }

        internal int W
        {
            get
            {
                return Z.W;
            }
        }

        internal int H
        {
            get
            {
                if (!Z.Fold)
                {
                    return Z.H;
                }
                return 48;
            }
        }

        internal int YBody
        {
            get
            {
                if (!Loose)
                {
                    if (!Journal)
                    {
                        if (!queryOpen)
                        {
                            if (!Home)
                            {
                                if (!Mapping)
                                {
                                    return 48;
                                }
                                return 72;
                            }
                            return 166;
                        }
                        return 94;
                    }
                    return 133;
                }
                return 4;
            }
        }

        internal string Search
        {
            get
            {
                return query.Text;
            }
            set
            {
                query.Text = value;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams createParams = base.CreateParams;
                createParams.ExStyle |= 524416;
                return createParams;
            }
        }

        protected override bool ShowWithoutActivation
        {
            get
            {
                return true;
            }
        }

        private void Flip()
        {
            Z.Fold = !Z.Fold;
            Apply();
            App.Save();
        }

        private void Rename()
        {
            string text = Editor.NameText("分区名称", Z.Title);
            if (text != null)
            {
                Z.Title = text;
                Text = "拾格 · " + text;
                App.Save();
                Invalidate();
            }
        }

        private void FilesDialog()
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Multiselect = true;
            openFileDialog.Title = "添加到「" + Z.Title + "」";
            openFileDialog.DereferenceLinks = false;
            openFileDialog.Filter = "所有文件|*.*";
            using (OpenFileDialog openFileDialog2 = openFileDialog)
            {
                if (openFileDialog2.ShowDialog() == DialogResult.OK)
                {
                    string[] fileNames = openFileDialog2.FileNames;
                    foreach (string s in fileNames)
                    {
                        Z.Link(s, -1);
                    }
                    Z.Fold = false;
                    Apply();
                    App.Save();
                }
            }
        }

        private void AddFolder()
        {
            string text = Shell.ChooseFolder("");
            if (text != null)
            {
                Z.Link(text, -1);
                App.Save();
                Invalidate();
            }
        }

        private void Remap()
        {
            string text = Shell.ChooseFolder(Z.Folder);
            if (text != null)
            {
                if (Z.Title == new DirectoryInfo(Z.Folder).Name)
                {
                    Z.Title = new DirectoryInfo(text).Name;
                }
                Z.Folder = text;
                RefreshMap(true);
                App.Save();
            }
        }

        private void ExportChoices(ContextMenuStrip m)
        {
            Ui.Option(m, "导出当前筛选  ·  " + CurrentEntries().Count + " 条", delegate
            {
                Export(false);
            }).Enabled = CurrentEntries().Count > 0;
            Ui.Option(m, "导出全部记录  ·  " + App.Model.Entries.Count + " 条", delegate
            {
                Export(true);
            }).Enabled = App.Model.Entries.Count > 0;
        }

        private void Act(string key)
        {
            switch (key)
            {
            case "home-task":
                App.Journal.NewEntry(true, Entry.Today());
                return;
            case "home-note":
                App.Journal.NewEntry(false, Entry.Today());
                return;
            case "pending":
                App.Journal.ResetFilters();
                App.Journal.filter = 1;
                App.Journal.Z.Fold = false;
                App.Journal.Apply();
                App.Journal.Show();
                App.Journal.BringToFront();
                return;
            case "menu":
                Context("");
                return;
            case "open":
            case "path":
                Shell.Open(Z.Folder);
                return;
            case "add":
                FilesDialog();
                return;
            case "fold":
                Flip();
                return;
            case "lock":
                Z.Locked = !Z.Locked;
                App.Save();
                Invalidate();
                return;
            case "refresh":
                FineRefresh();
                return;
            case "search":
                FindText();
                return;
            case "clear":
                Search = "";
                HideSearch();
                ResetScroll();
                return;
            case "reset":
                ResetFilters();
                return;
            case "task":
                NewEntry(true);
                return;
            case "note":
                NewEntry(false);
                return;
            case "export":
            {
                ContextMenuStrip contextMenuStrip = Ui.Menu();
                ExportChoices(contextMenuStrip);
                Ui.Popup(contextMenuStrip, Cursor.Position);
                return;
            }
            case "date":
                DateMenu();
                return;
            }
            if (!Journal)
            {
                return;
            }
            if (key.StartsWith("filter"))
            {
                filter = int.Parse(key.Substring(6));
                ResetScroll();
                return;
            }
            if (key.StartsWith("day:"))
            {
                NewEntry(App.Model.PreferTask, key.Substring(4));
                return;
            }
            if (key.StartsWith("more:"))
            {
                Context(key);
                return;
            }
            if (!key.StartsWith("edit:") && !key.StartsWith("tick:"))
            {
                return;
            }
            Entry entry = App.Model.Entries.FirstOrDefault((Entry a) => a.Id == key.Substring(5));
            if (entry != null)
            {
                if (key.StartsWith("tick:"))
                {
                    entry.Done = !entry.Done;
                    App.Save();
                    Invalidate();
                }
                else
                {
                    EditEntry(entry, false);
                }
            }
        }

        private void Context(string key)
        {
            ContextMenuStrip contextMenuStrip = Ui.Menu();
            if (key.StartsWith("f:"))
            {
                string path = key.Substring(2);
                AddFileMenu(contextMenuStrip,path);
                Ui.Option(contextMenuStrip, "打开", delegate
                {
                    Shell.Open(path);
                });
                if (!path.StartsWith("::"))
                {
                    Ui.Option(contextMenuStrip, "在文件夹中显示", delegate
                    {
                        Shell.Reveal(path);
                    });
                    Ui.Option(contextMenuStrip, "复制路径", delegate
                    {
                        App.CopyText(path);
                    });
                }
                Tile[] array = App.Tiles.Where((Tile t) => !t.Journal && !t.Mapping && !t.Loose && t != this).ToArray();
                if (array.Length > 0)
                {
                    ToolStripMenuItem toolStripMenuItem = new ToolStripMenuItem("添加到其他分区");
                    contextMenuStrip.Items.Add(toolStripMenuItem);
                    Tile[] array2 = array;
                    foreach (Tile dest in array2)
                    {
                        Ui.Option(toolStripMenuItem.DropDown, dest.Z.Title, delegate
                        {
                            dest.Z.Link(path, -1);
                            App.Save();
                            dest.Invalidate();
                        });
                    }
                }
                if (!path.StartsWith("::")&&Directory.Exists(path))
                {
                    Ui.Option(contextMenuStrip, "映射为独立分区", delegate
                    {
                        App.AddZone(true, path);
                    });
                }
                if (!Mapping && !Loose)
                {
                    contextMenuStrip.Items.Add(new ToolStripSeparator());
                    Ui.Option(contextMenuStrip, "从分区移除，保留原文件", delegate
                    {
                        Z.Files.Remove(path);
                        App.Save();
                        Invalidate();
                    });
                }
            }
            else if (Journal && (key.StartsWith("more:") || key.StartsWith("tick:") || key.StartsWith("edit:")))
            {
                Entry e = App.Model.Entries.FirstOrDefault((Entry a) => a.Id == key.Substring(5));
                if (e == null)
                {
                    contextMenuStrip.Dispose();
                    return;
                }
                Ui.Option(contextMenuStrip, "编辑记录", delegate
                {
                    EditEntry(e, false);
                });
                if (e.Task)
                {
                    Ui.Option(contextMenuStrip, e.Done ? "恢复待办" : "标为完成", delegate
                    {
                        Act("tick:" + e.Id);
                    });
                }
                Ui.Option(contextMenuStrip, e.Task ? "转为日记" : "转为待办", delegate
                {
                    e.Task = !e.Task;
                    e.Done = false;
                    App.Save();
                    Invalidate();
                });
                Ui.Option(contextMenuStrip, "复制文字", delegate
                {
                    App.CopyText(e.Body);
                });
                Ui.Option(contextMenuStrip, "移到明天", delegate
                {
                    e.Day = Entry.Key(DateTime.Today.AddDays(1.0));
                    App.Save();
                    ResetFilters();
                });
                contextMenuStrip.Items.Add(new ToolStripSeparator());
                Ui.Option(contextMenuStrip, "移到回收站", delegate
                {
                    App.Model.Remove(e);
                    App.Save();
                    Invalidate();
                });
            }
            else
            {
                if (Journal)
                {
                    Ui.Option(contextMenuStrip, "添加待办", delegate
                    {
                        NewEntry(true);
                    });
                    Ui.Option(contextMenuStrip, "写日记", delegate
                    {
                        NewEntry(false);
                    });
                    Ui.Option(contextMenuStrip, "清除筛选", ResetFilters);
                    ExportChoices(contextMenuStrip);
                    Ui.Option(contextMenuStrip, "恢复上一条删除的记录", delegate
                    {
                        App.Model.Undo();
                        App.Save();
                        ResetFilters();
                    }).Enabled = App.Model.Trash.Count > 0;
                }
                else if (Mapping)
                {
                    Ui.Option(contextMenuStrip, "打开文件夹", delegate
                    {
                        Shell.Open(Z.Folder);
                    });
                    Ui.Option(contextMenuStrip, "更换映射目录", Remap);
                    Ui.Option(contextMenuStrip, "刷新    F5", delegate
                    {
                        FineRefresh();
                    });
                }
                else
                {
                    Ui.Option(contextMenuStrip, "添加文件或快捷方式", FilesDialog);
                    Ui.Option(contextMenuStrip, "添加文件夹图标", AddFolder);
                    Ui.Option(contextMenuStrip, "刷新    F5", FineRefresh);
                    Ui.Option(contextMenuStrip, "按名称排列", delegate
                    {
                        Z.Files.Sort((string a, string b) => StringComparer.CurrentCultureIgnoreCase.Compare(FileList.Label(a), FileList.Label(b)));
                        App.Save();
                        Invalidate();
                    });
                }
                Ui.Option(contextMenuStrip, "搜索    Ctrl + F", FindText);
                contextMenuStrip.Items.Add(new ToolStripSeparator());
                Ui.Option(contextMenuStrip, "新建分区", delegate
                {
                    App.AddZone(false, null);
                });
                Ui.Option(contextMenuStrip, "映射文件夹", delegate
                {
                    App.AddZone(true, null);
                });
                Ui.Option(contextMenuStrip, "重命名", Rename);
                ToolStripMenuItem toolStripMenuItem2 = new ToolStripMenuItem("分区色彩");
                contextMenuStrip.Items.Add(toolStripMenuItem2);
                string[] array3 = new string[5] { "薄荷", "琥珀", "天蓝", "珊瑚", "丁香" };
                for (int num2 = 0; num2 < array3.Length; num2++)
                {
                    int v = num2;
                    Ui.Option(toolStripMenuItem2.DropDown, ((Z.Accent == v) ? "✓  " : "    ") + array3[v], delegate
                    {
                        Z.Accent = v;
                        App.Save();
                        Invalidate();
                    });
                }
                Ui.Option(contextMenuStrip, Z.Locked ? "解锁布局" : "锁定布局", delegate
                {
                    Act("lock");
                });
                Ui.Option(contextMenuStrip, Z.Fold ? "展开" : "折叠", Flip);
                if (!Journal && !Loose)
                {
                    Ui.Option(contextMenuStrip, "移除此分区", delegate
                    {
                        App.Remove(this);
                    });
                }
                contextMenuStrip.Items.Add(new ToolStripSeparator());
                Ui.Option(contextMenuStrip, "拾格设置与退出", delegate
                {
                    App.ShowMenu();
                });
            }
            Ui.Popup(contextMenuStrip, Cursor.Position);
        }

        internal void StopWatchingDesktop()
        {
            deskTimer.Stop();
            foreach(var w in deskWatch) w.Dispose();
            deskWatch.Clear();
            deskTimer.Tick -= ReadAfterChange;
        }
        private void ReadAfterChange(object sender, EventArgs args)
        {
            deskTimer.Stop();
            RefreshLoose();
        }

        internal void RefreshLoose()
        {
            if (Loose && !base.IsDisposed && (App.Model.Desktop || Visible))
            {
                if(App.Native.Active){App.Native.Schedule();return;}
                listing.Paths = Shige.Layout.Loose(App.Model);
                Invalidate();
            }
        }

        internal void WatchDesktop()
        {
            RefreshLoose();
            if (deskWatch.Count != 0) return;
            deskTimer.Tick -= ReadAfterChange;
            deskTimer.Tick += ReadAfterChange;
            string[] desktops = Shige.Layout.Desktops;
            foreach (string path in desktops)
            {
                if(String.IsNullOrEmpty(path)) continue;
                try
                {
                    FileSystemWatcher fileSystemWatcher = new FileSystemWatcher(path);
                    deskWatch.Add(fileSystemWatcher);
                    fileSystemWatcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName;
                    FileSystemEventHandler changed = delegate
                    {
                        if (base.IsDisposed || !base.IsHandleCreated)
                        {
                            return;
                        }
                        try
                        {
                            BeginInvoke((Action)delegate
                            {
                                if (!base.IsDisposed)
                                {
                                    deskTimer.Stop();
                                    deskTimer.Start();
                                }
                            });
                        }
                        catch (InvalidOperationException)
                        {
                        }
                    };
                    fileSystemWatcher.Created += changed;
                    fileSystemWatcher.Deleted += changed;
                    fileSystemWatcher.Renamed += delegate(object s, RenamedEventArgs e)
                    {
                        changed(s, e);
                    };
                    fileSystemWatcher.EnableRaisingEvents = true;
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        internal void ShowFrame()
        {
            if (!base.IsDisposed && base.IsHandleCreated && App != null && Z != null)
            {
                surface.Paint(this);frameReady=true;
            }
        }

        protected override void OnInvalidated(InvalidateEventArgs e)
        {
            base.OnInvalidated(e);
            frameReady=false;
            if (paintQueued || App == null || Z == null || !base.Visible || !base.IsHandleCreated || base.IsDisposed)
            {
                return;
            }
            paintQueued = true;
            BeginInvoke((Action)delegate
            {
                paintQueued = false;
                if (!base.IsDisposed && base.Visible)
                {
                    ShowFrame();
                }
            });
        }

        private void Canvas(Graphics g)
        {
            g.Clear(Color.Transparent);
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            if (Loose)
            {
                return;
            }
            int num = Math.Max(48, Math.Min(235, (int)((double)App.Model.Opacity * 2.55))) + (Journal ? 9 : 0);
            Rectangle rect = Ui.R(0, 0, W, H);
            using (GraphicsPath path = Ui.Rounded(rect, 15))
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(rect, Color.FromArgb(num + 5, 33, 53, 65), Color.FromArgb(num, 13, 29, 43), 80f))
                {
                    g.FillPath(brush, path);
                }
                using (LinearGradientBrush brush2 = new LinearGradientBrush(rect, Color.FromArgb(25, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 55f))
                {
                    g.FillPath(brush2, path);
                }
            }
        }

        private void HomeHeading(Graphics g)
        {
            DateTime now = DateTime.Now;
            int num = 0;
            foreach (Entry entry in App.Model.Entries)
            {
                if (entry.Task && !entry.Done)
                {
                    num++;
                }
            }
            Ui.T(g, now.ToString("MM / dd"), 20, 51, 145, 40, 29, Ui.white, true);
            Ui.T(g, "星期" + "日一二三四五六"[(int)now.DayOfWeek], 22, 92, 120, 23, 13, Ui.lite);
            Ui.T(g, num.ToString(), W - 120, 51, 96, 40, 29, Ui.white, true, 2);
            Ui.T(g, "待办事项", W - 125, 92, 101, 23, 13, Ui.lite, false, 2);
            Add("pending", W - 122, 48, 106, 68, "查看待办");
            Ui.Fill(g, Ui.hover, 17, 126, (W - 43) / 2, 33, 12);
            Ui.T(g, "＋  待办", 17, 126, (W - 43) / 2, 33, 13, Ui.white, true, 1);
            Add("home-task", 17, 126, (W - 43) / 2, 33);
            Ui.Fill(g, Ui.hover, (W + 9) / 2, 126, (W - 43) / 2, 33, 12);
            Ui.T(g, "＋  日记", (W + 9) / 2, 126, (W - 43) / 2, 33, 13, Ui.white, true, 1);
            Add("home-note", (W + 9) / 2, 126, (W - 43) / 2, 33);
        }

        private List<Entry> CurrentEntries()
        {
            if (cached == null || cacheRevision != App.Revision || cacheQuery != Search || cacheDay != onlyDay || cacheFilter != filter)
            {
                cached = App.Model.Find(Search, filter, onlyDay);
                if (App.Model.Chronological)
                {
                    cached.Reverse();
                }
                cacheRevision = App.Revision;
                cacheQuery = Search;
                cacheDay = onlyDay;
                cacheFilter = filter;
            }
            return cached;
        }

        private string DateLabel(Entry record)
        {
            DateTime dateTime = record.Date();
            string text = "周" + "日一二三四五六"[(int)dateTime.DayOfWeek];
            string text2 = ((dateTime == DateTime.Today) ? "今天   " : ((dateTime == DateTime.Today.AddDays(1.0)) ? "明天   " : ((dateTime == DateTime.Today.AddDays(-1.0)) ? "昨天   " : "")));
            return text2 + dateTime.ToString((dateTime.Year == DateTime.Today.Year) ? "M 月 d 日" : "yyyy 年 M 月 d 日") + "   " + text;
        }

        private void DrawJournal(Graphics g)
        {
            int num = ((W > 410) ? 92 : 78);
            ActionPill(g, "task", "＋ 待办", 15, 56, num, 30, false);
            ActionPill(g, "note", "＋ 日记", 23 + num, 56, num, 30, false);
            int num2 = 32 + 2 * num;
            Ui.Fill(g, Ui.hover, num2, 56, W - num2 - 16, 30, 10);
            Ui.Sym(g, "\ue721", num2 + 3, 56, 28, 30, 13, Ui.white);
            Ui.T(g, (!(Search == "")) ? Search : ((W > 410) ? "搜索文字或日期" : "搜索"), num2 + 32, 56, W - num2 - 78, 30, 12, Ui.lite);
            Add("search", num2, 56, W - num2 - 16, 30);
            if (Search != "")
            {
                Glyph(g, "clear", "\ue711", W - 47, 56, "清除搜索");
            }
            string[] array = new string[4] { "全部", "待办", "日记", "已完成" };
            int num3 = 15;
            for (int i = 0; i < array.Length; i++)
            {
                int num4 = ((i == 3) ? 57 : 45);
                if (filter == i)
                {
                    Ui.Fill(g, Hue, num3 + 12, 122, num4 - 24, 2, 1);
                }
                Ui.T(g, array[i], num3, 94, num4, 28, 13, (filter == i) ? Hue : Ui.lite, filter == i, 1);
                Add("filter" + i, num3, 94, num4, 28);
                num3 += num4 + 2;
            }
            bool flag = onlyDay != "";
            int num5 = (flag ? Math.Min(W - num3 - 15, 93) : Math.Min(75, W - num3 - 15));
            if (flag || hover == "date")
            {
                Ui.Fill(g, Ui.hover, W - num5 - 15, 94, num5, 28, 8);
            }
            Ui.Sym(g, "\ue787", W - num5 - 14, 94, 24, 28, 13, flag ? Hue : Ui.dim);
            Ui.T(g, flag ? onlyDay.Substring(5).Replace('-', '/') : "日期", W - num5 + 9, 94, num5 - 26, 28, 12, flag ? Hue : Ui.lite, true, 1);
            Add("date", W - num5 - 15, 94, num5, 28, flag ? onlyDay : "选择日期");
            Ui.Fill(g, Ui.line, 16, 129, W - 32, 1);
            List<Entry> list = CurrentEntries();
            if (list.Count == 0)
            {
                ScrollRange(0);
                if (App.Model.Entries.Count == 0)
                {
                    Empty(g, "\ue70b", "记下今天的第一件事", "Ctrl + Alt + J   随手记", "note");
                }
                else
                {
                    Empty(g, "\ue721", "这里暂无记录", "点此查看全部", "reset");
                }
                return;
            }
            string text = "";
            int num6 = 0;
            foreach (Entry item in list)
            {
                if (text != item.Day)
                {
                    num6 += 38;
                    text = item.Day;
                }
                num6 += RowHeight(item);
            }
            ScrollRange(num6 + 6);
            GraphicsState gstate = g.Save();
            g.SetClip(Ui.R(1, YBody, W - 2, H - YBody - 10));
            int num7 = YBody - scroll;
            text = "";
            if (scroll > 0 && scroll == maximum && App.Model.Chronological)
            {
                int num8 = 0;
                string text2 = "";
                foreach (IGrouping<string, Entry> item2 in from item in list.AsEnumerable().Reverse()
                    group item by item.Day)
                {
                    int num9 = 38 + item2.Sum((Entry item) => RowHeight(item));
                    if (num8 + num9 > H - YBody - 9)
                    {
                        text2 = item2.Key;
                        break;
                    }
                    num8 += num9;
                }
                int num10 = H - YBody - 10 - num8;
                if (text2 != "" && num10 > 0 && num10 < 112)
                {
                    num7 -= num10;
                }
            }
            foreach (Entry item3 in list)
            {
                if (num7 >= H - 9)
                {
                    break;
                }
                if (text != item3.Day)
                {
                    if (num7 + 38 > YBody)
                    {
                        bool flag2 = item3.Day == Entry.Today();
                        Ui.T(g, DateLabel(item3), 20, num7, W - 60, 38, 13, flag2 ? Hue : Ui.lite, true);
                        string text3 = "day:" + item3.Day;
                        Ui.Sym(g, "\ue710", W - 49, num7, 29, 38, 13, (hover == text3) ? Hue : Ui.dim);
                        RowHit(text3, W - 49, num7 + 4, 29, 30, "在这天添加记录");
                    }
                    text = item3.Day;
                    num7 += 38;
                }
                int num11 = RowHeight(item3);
                if (num7 + num11 > YBody)
                {
                    DrawEntry(g, item3, num7, num11);
                }
                num7 += num11;
            }
            g.Restore(gstate);
        }

        private static int RowHeight(Entry e)
        {
            if (e.Task)
            {
                if (!e.Body.Contains("\n") && string.IsNullOrEmpty(e.TimeLabel))
                {
                    return 39;
                }
                return 59;
            }
            return 66;
        }

        private void DrawEntry(Graphics g, Entry e, int y, int h)
        {
            string text = "edit:" + e.Id;
            string text2 = "tick:" + e.Id;
            string text3 = "more:" + e.Id;
            if (hover == text || hover == text2 || hover == text3)
            {
                Ui.Fill(g, Ui.hover, 14, y, W - 30, h - 4, 9);
            }
            string text4 = e.Body.Replace("\r", " ").Replace("\n", " ").Trim();
            if (text4.Length > 300)
            {
                text4 = text4.Substring(0, 300);
            }
            RowHit(text, 14, y, W - 30, h - 4, (e.Body.Length > 180) ? (e.Body.Substring(0, 180) + "…") : e.Body);
            if (e.Task)
            {
                if (e.Done)
                {
                    Ui.Fill(g, Hue, 26, y + 11, 17, 17, 6);
                    Ui.Sym(g, "\ue73e", 26, y + 11, 17, 17, 11, Ui.ink);
                }
                else
                {
                    Ui.Border(g, (hover == text2) ? Hue : Ui.dim, 26, y + 11, 16, 16, 5);
                }
                RowHit(text2, 15, y, 36, h - 4, e.Done ? "恢复待办" : "标为完成");
                string[] array = e.Body.Split(new char[1] { '\n' }, 2);
                text4 = array[0].Trim();
                Ui.T(g, text4, 54, y, W - 105, 38, 15, e.Done ? Ui.dim : Ui.white);
                if (h > 45)
                {
                    string s = ((e.TimeLabel ?? "") + "   " + ((array.Length > 1) ? array[1].Replace("\r", " ").Replace("\n", " ") : "")).Trim();
                    Ui.T(g, s, 54, y + 33, W - 105, 20, 12, Ui.lite);
                }
                if (e.Done)
                {
                    int w = Math.Min(W - 105, Ui.D(TextRenderer.MeasureText(g, text4, Ui.F(14), Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width));
                    Ui.Fill(g, Ui.dim, 54, y + 20, w, 1);
                }
            }
            else
            {
                Ui.Sym(g, "\ue70b", 20, y + 9, 28, 21, 15, Ui.hues[1]);
                Ui.T(g, text4, 54, y + 10, W - 105, 43, 14, Ui.white, false, 0, false, true);
            }
            Ui.Sym(g, "\ue712", W - 48, y, 29, h - 4, 13, (hover == text3) ? Hue : Ui.dim);
            RowHit(text3, W - 49, y, 33, h - 4, "记录选项");
        }

        private void DateMenu()
        {
            ContextMenuStrip menu = Ui.Menu();
            Ui.Option(menu, "所有日期", delegate
            {
                PickDate("");
            });
            Ui.Option(menu, "今天", delegate
            {
                PickDate(Entry.Today());
            });
            Ui.Option(menu, "明天", delegate
            {
                PickDate(Entry.Key(DateTime.Today.AddDays(1.0)));
            });
            MonthCalendar monthCalendar = new MonthCalendar();
            monthCalendar.MaxSelectionCount = 1;
            monthCalendar.ShowToday = false;
            MonthCalendar monthCalendar2 = monthCalendar;
            DateTime result;
            if (DateTime.TryParse(onlyDay, out result))
            {
                monthCalendar2.SetDate(result);
            }
            DateTime[] boldedDates = App.Model.Entries.Select((Entry e) => e.Date()).Distinct().ToArray();
            monthCalendar2.BoldedDates = boldedDates;
            monthCalendar2.DateSelected += delegate(object s, DateRangeEventArgs e)
            {
                PickDate(Entry.Key(e.Start));
                menu.Close();
            };
            menu.Items.Add(new ToolStripControlHost(monthCalendar2));
            Ui.Popup(menu, Cursor.Position);
        }

        internal void PickDate(string date)
        {
            onlyDay = date;
            ResetScroll();
        }

        internal void ResetFilters()
        {
            filter = 0;
            onlyDay = "";
            Search = "";
            HideSearch();
            ResetScroll();
        }

        internal void NewEntry(bool task)
        {
            NewEntry(task, (onlyDay == "") ? Entry.Today() : onlyDay);
        }

        internal void NewEntry(bool task, string day)
        {
            EditEntry(new Entry
            {
                Task = task,
                Day = day
            }, true);
        }

        private void EditEntry(Entry item, bool adding)
        {
            Entry copy = item.Copy();
            using (Editor e = new Editor(adding ? "随手记" : "编辑记录", item.Body, copy))
            {
                if (!App.Edit(e))
                {
                    return;
                }
            }
            App.Model.PreferTask = copy.Task;
            App.Model.Put(copy);
            Z.Fold = false;
            App.Save();
            if (adding)
            {
                ResetFilters();
                onlyDay = (App.Model.Entries.Any((Entry entry) => string.CompareOrdinal(entry.Day, copy.Day) > 0) ? copy.Day : "");
            }
            Apply();
            if (!base.Visible && !App.Testing)
            {
                Show();
            }
            Invalidate();
        }

        internal void Export(bool everything)
        {
            List<Entry> list = (everything ? App.Model.Find("", 0, "") : CurrentEntries());
            if (list.Count == 0)
            {
                Ui.Warn("当前范围里还没有记录。");
                return;
            }
            SaveFileDialog saveFileDialog = new SaveFileDialog();
            saveFileDialog.Title = "导出日记与待办";
            saveFileDialog.Filter = "Markdown 文档 (*.md)|*.md";
            saveFileDialog.FileName = "拾格-" + ((onlyDay != "" && !everything) ? onlyDay : Entry.Today()) + ".md";
            saveFileDialog.OverwritePrompt = true;
            saveFileDialog.AddExtension = true;
            using (SaveFileDialog saveFileDialog2 = saveFileDialog)
            {
                if (saveFileDialog2.ShowDialog() != DialogResult.OK)
                {
                    return;
                }
                try
                {
                    File.WriteAllText(saveFileDialog2.FileName, Workspace.Markdown(list), new UTF8Encoding(true));
                }
                catch (Exception ex)
                {
                    Ui.Warn("导出失败，" + ex.Message);
                }
            }
        }

        private void Glyph(Graphics g, string key, string symbol, int x, int y, string tipText, Color? color = null)
        {
            if (hover == key)
            {
                Ui.Fill(g, Ui.hover, x, y, 30, 30, 8);
            }
            Ui.Sym(g, symbol, x, y, 30, 30, 15, color ?? ((hover == key) ? Ui.white : Ui.lite));
            Add(key, x, y, 30, 30, tipText);
        }

        private void ActionPill(Graphics g, string key, string text, int x, int y, int w, int h, bool active)
        {
            Color color = (active ? Hue : ((hover == key) ? Ui.line : Ui.hover));
            Ui.Fill(g, color, x, y, w, h, 9);
            Ui.T(g, text, x + 2, y, w - 4, h, 13, active ? Ui.ink : Ui.white, true, 1);
            Add(key, x, y, w, h);
        }

        private void DrawHeader(Graphics g)
        {
            if (!Z.Fold)
            {
                Ui.Fill(g, Ui.line, 17, 46, W - 34, 1);
            }
            Add("drag", 0, 0, W, 48, Z.Locked ? "布局已锁定" : "拖动调整位置，双击折叠");
            int num = W - 39;
            Glyph(g, "menu", "\ue712", num, 9, "更多操作");
            num -= 32;
            if (Journal)
            {
                Glyph(g, "export", "\ue896", num, 9, "导出 Markdown");
            }
            else if (Mapping)
            {
                Glyph(g, "open", "\ue8de", num, 9, "打开文件夹");
            }
            else
            {
                Glyph(g, "add", "\ue710", num, 9, "添加文件或快捷方式");
            }
            if (W >= 270 && !Journal)
            {
                num -= 32;
                Glyph(g, "search", "\ue721", num, 9, "搜索本区   Ctrl + F");
            }
            if (W >= 310)
            {
                num -= 32;
                Glyph(g, "lock", Z.Locked ? "\ue72e" : "\ue785", num, 9, Z.Locked ? "解锁布局" : "锁定布局", Z.Locked ? Hue : Ui.dim);
            }
            if (Journal)
            {
                num -= 32;
                Glyph(g, "search", "\ue721", num, 9, "搜索日记与待办");
            }
            if (hover == "fold")
            {
                Ui.Fill(g, Ui.hover, 9, 8, 32, 32, 8);
            }
            if (Z.Fold || hover == "fold")
            {
                Ui.Sym(g, Z.Fold ? "\ue76c" : "\ue70e", 9, 8, 32, 32, 14, Hue);
            }
            else if (Journal || Mapping)
            {
                Ui.Sym(g, Journal ? "\ue70b" : "\ue8b7", 9, 8, 32, 32, 19, Hue);
            }
            else
            {
                Ui.Fill(g, Hue, 16, 15, 8, 10, 2);
                Ui.Fill(g, Hue, 26, 15, 8, 6, 2);
                Ui.Fill(g, Hue, 16, 27, 8, 6, 2);
                Ui.Fill(g, Hue, 26, 23, 8, 10, 2);
            }
            Add("fold", 8, 7, 34, 34, Z.Fold ? "展开" : "折叠");
            int num2 = num - 49;
            int num3 = Ui.D(TextRenderer.MeasureText(g, Z.Title, Ui.F(15, true), Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width);
            Ui.T(g, Z.Title, 46, 0, num2, 48, 15, Ui.white, true);
            if (num2 > num3 + 52 && !Home)
            {
                string text = (Journal ? App.Model.Entries.Count.ToString() : (Mapping ? (listing.Paths.Count + (listing.Truncated ? "+" : "")) : Z.Files.Count.ToString()));
                int w = Math.Max(22, 12 + 8 * text.Length);
                Ui.Fill(g, Ui.hover, 55 + num3, 14, w, 20, 8);
                Ui.T(g, text, 55 + num3, 14, w, 20, 11, Ui.lite, true, 1);
            }
        }

        private void DrawSearch(Graphics g, int y)
        {
            Ui.Fill(g, Ui.hover, 15, y, W - 30, 33, 9);
            Ui.Sym(g, "\ue721", 19, y, 27, 33, 14, Ui.lite);
            if (!query.Visible)
            {
                Ui.T(g, (Search.Length != 0) ? Search : (Journal ? "搜索文字或日期" : "搜索本区文件"), 46, y, W - 102, 33, 13, (Search.Length == 0) ? Ui.lite : Ui.white);
            }
            Add("search", 15, y, W - 30, 33);
            if (queryOpen || Search.Length > 0)
            {
                Glyph(g, "clear", "\ue711", W - 47, y + 1, "清除搜索");
            }
        }

        private void ScrollRange(int content)
        {
            thumbTrack = Math.Max(0, H - YBody - 15);
            maximum = Math.Max(0, content - Math.Max(0, H - YBody - 10));
            scroll = Math.Max(0, Math.Min(scroll, maximum));
            thumbHeight = ((maximum != 0) ? Math.Min(thumbTrack, Math.Max(24, (int)((double)thumbTrack * (double)thumbTrack / (double)Math.Max(content, 1)))) : 0);
        }

        private void DrawScroll(Graphics g)
        {
            if (maximum > 0 && thumbHeight > 0)
            {
                int num = YBody + 2 + (int)((double)scroll * (double)(thumbTrack - thumbHeight) / (double)maximum);
                Ui.Fill(g, Ui.line, W - 8, YBody + 2, 3, thumbTrack, 2);
                Ui.Fill(g, (hover == "thumb") ? Hue : Ui.dim, W - 9, num, 5, thumbHeight, 3);
                Add("thumb", W - 12, num, 12, thumbHeight);
            }
            if (Z.Locked || Loose)
            {
                return;
            }
            using (Pen pen = new Pen((hover == "resize") ? Hue : Ui.dim, Math.Max(1, Ui.P(1f))))
            {
                for (int i = 0; i < 2; i++)
                {
                    g.DrawLine(pen, Ui.P(W - 16 + i * 5), Ui.P(H - 5), Ui.P(W - 5), Ui.P(H - 16 + i * 5));
                }
            }
            Add("resize", W - 21, H - 19, 21, 19, "拖动调整大小");
        }

        internal List<string> VisibleFiles()
        {
            List<string> list = ((Mapping || Loose) ? listing.Paths : Z.Files);
            string s = Search.Trim();
            if (!(s == ""))
            {
                return list.Where((string f) => FileList.Label(f).IndexOf(s, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            }
            return list;
        }

        private void Empty(Graphics g, string symbol, string label, string sub, string action)
        {
            int num = H - YBody - 8;
            int num2 = YBody + num / 2;
            if (num >= 112)
            {
                Ui.Sym(g, symbol, 0, num2 - 48, W, 34, 25, Hue);
            }
            Ui.T(g, label, 8, num2 - 11, W - 16, 24, 14, Ui.white, true, 1);
            if (num >= 67)
            {
                Ui.T(g, sub, 8, num2 + 15, W - 16, 22, 12, Ui.lite, false, 1);
            }
            if (action != "")
            {
                Add(action, 8, YBody, W - 16, num);
            }
        }

        private void DrawFiles(Graphics g)
        {
            if (queryOpen)
            {
                DrawSearch(g, 54);
            }
            else if (Home)
            {
                HomeHeading(g);
            }
            else if (Mapping)
            {
                string s = (listing.Truncated ? ("前 5000 项    /    " + Z.Folder) : Z.Folder);
                Ui.T(g, s, 18, 50, W - 70, 26, 12, (hover == "path") ? Hue : Ui.lite);
                Add("path", 15, 48, W - 70, 29, "打开 " + Z.Folder);
                Glyph(g, "refresh", "\ue72c", W - 40, 48, "刷新目录   F5");
            }
            List<string> list = VisibleFiles();
            int num = Math.Max(1, (W - 12) / 78);
            int num2 = (Loose ? 99 : (Home ? 94 : (Mapping ? 98 : ((Z.Title == "常用") ? 78 : 91))));
            int num3 = (W - 14) / num;
            if (Loose)
            {
                num = ((W < 170) ? 1 : 2);
                num3 = Math.Min(98, W / num);
            }
            int num4 = (list.Count + num - 1) / num;
            ScrollRange(num4 * num2 + ((Z.Title == "常用") ? 1 : 4));
            if (list.Count == 0)
            {
                if (!Loose)
                {
                    if (Search != "")
                    {
                        Empty(g, "\ue721", "没有符合的文件", "点此清除搜索", "clear");
                    }
                    else if (Mapping)
                    {
                        Empty(g, "\ue8b7", (listing.Error == "") ? "文件夹为空" : listing.Error, "点此刷新", "refresh");
                    }
                    else
                    {
                        Empty(g, "\ue710", "拖入快捷方式或文件", "也可以点此添加", "add");
                    }
                }
                return;
            }
            GraphicsState gstate = g.Save();
            g.SetClip(Ui.R(0, YBody, W, H - YBody - (Home ? 21 : 10)));
            int num5 = ((!Mapping && !Home && !Loose && num4 == 1) ? 6 : 0);
            int num6 = scroll / num2 * num;
            for (int i = num6; i < list.Count; i++)
            {
                int num7 = 8 + i % num * num3;
                int num8 = YBody + num5 + 3 + i / num * num2 - scroll;
                if (Loose && num == 2 && list.Count <= 10)
                {
                    num7 = 8 + ((i != 0 && i < 7) ? num3 : 0);
                    num8 = YBody + 3 + ((i != 0) ? ((i >= 7) ? (i - 5) : (i - 1)) : 0) * num2 - scroll;
                }
                if (num8 >= H - 9)
                {
                    break;
                }
                string text = list[i];
                string text2 = "f:" + text;
                string text3 = FileList.Label(text);
                if (chosen.Contains(text))Ui.Fill(g,Color.FromArgb(103,62,159,244),num7+1,num8,num3-3,num2-2,10);
                if (hover == text2)
                {
                    Ui.Fill(g, Ui.hover, num7 + 1, num8, num3 - 3, num2 - 2, 10);
                }
                int num9 = (Home ? 34 : (Mapping ? 40 : ((Z.Title == "常用") ? 36 : 44)));
                bool flag = !visibleIcons.Contains(text);
                drawnIcons.Add(text);
                Bitmap bitmap = ((App.Bank == null) ? null : App.Bank.Get(text, flag || !iconUpdate));
                if (bitmap == null)
                {
                    Ui.Sym(g, "\ue8a5", num7, num8 + 6, num3, num9, 31, Hue);
                }
                else
                {
                    g.DrawImage(bitmap, Ui.R(num7 + (num3 - num9) / 2, num8 + 6, num9, num9));
                }
                int num10 = num9 + 10;
                Ui.T(g, text3, num7 + 2, num8 + num10, num3 - 5, num2 - num10 + 1, 12, Ui.white, false, 1, false, true);
                RowHit(text2, num7 + 7, num8 + 3, num3 - 14, num2 - 8, text.StartsWith("::") ? text3 : text);
            }
            g.Restore(gstate);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (!paintQueued && !frameReady) ShowFrame();
        }

        internal void Render(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Canvas(g);
            hits.Clear();
            if(Loose && App.Native.Active){
                // This surface is fully transparent except during a drag of desktop pins.
                if(returningToDesktop==this){
                    using(var brush=new SolidBrush(Color.FromArgb(2,50,140,245)))g.FillRectangle(brush,Ui.R(0,0,W,H));
                    PaintSelection(g);
                }
                return;
            }
            drawnIcons.Clear();
            if (!Loose)
            {
                DrawHeader(g);
            }
            if (!Z.Fold)
            {
                if (Journal)
                {
                    DrawJournal(g);
                }
                else
                {
                    DrawFiles(g);
                }
                DrawScroll(g);
                PaintSelection(g);
            }
            visibleIcons.Clear();
            visibleIcons.UnionWith(drawnIcons);
            iconUpdate = false;
            if (!Loose)
            {
                Ui.Border(g, Color.FromArgb(89, 255, 255, 255), 0, 0, W - 1, H - 1, 15);
            }
        }

        private void Add(string key, int x, int y, int w, int h, string text = "")
        {
            hits.Add(new Hit(key, new Rectangle(x, y, w, h), text));
        }

        private void RowHit(string key, int x, int y, int w, int h, string text = "")
        {
            Rectangle r = Rectangle.Intersect(new Rectangle(x, y, w, h), new Rectangle(0, YBody, W - 10, H - YBody - 10));
            if (!r.IsEmpty)
            {
                hits.Add(new Hit(key, r, text));
            }
        }

        internal Hit At(Point q)
        {
            for (int num = hits.Count - 1; num >= 0; num--)
            {
                if (hits[num].Bounds.Contains(q))
                {
                    return hits[num];
                }
            }
            return null;
        }

        private string KeyAt(Point pt)
        {
            Hit hit = At(pt);
            if (hit != null)
            {
                return hit.Key;
            }
            return "";
        }

        private static Point Logical(Point p)
        {
            return new Point(Ui.D(p.X), Ui.D(p.Y));
        }

        public Tile(DeskApp app, Zone z)
        {
            App = app;
            Z = z;
            base.AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint, true);
            base.FormBorderStyle = FormBorderStyle.None;
            base.StartPosition = FormStartPosition.Manual;
            BackColor = Ui.bg;
            base.ShowInTaskbar = false;
            Text = "拾格 · " + z.Title;
            base.KeyPreview = true;
            AllowDrop = !Journal;
            query = new TextBox
            {
                Font = Ui.F(13),
                ForeColor = Ui.white,
                BackColor = Ui.bg,
                Visible = false,
                BorderStyle = BorderStyle.None,
                MaxLength = 250
            };
            query.TextChanged += delegate
            {
                ResetScroll();
            };
            base.Controls.Add(query);
            debounce.Tick += delegate
            {
                debounce.Stop();
                RefreshMap(false);
            };
            Apply();
        }

        internal Rectangle Desired()
        {
            Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
            return new Rectangle(workingArea.X + Ui.P(Z.X), workingArea.Y + Ui.P(Z.Y), Ui.P(W), Ui.P(H));
        }

        internal void Apply()
        {
            Size work = App.Work;
            Z.W = Math.Min(work.Width, Math.Max(Journal ? 318 : (Loose ? 72 : 208), Z.W));
            Z.H = Math.Min(work.Height, Math.Max(Journal ? 335 : (Home ? 208 : 139), Z.H));
            Z.X = Math.Max(0, Math.Min(work.Width - W, Z.X));
            Z.Y = Math.Max(0, Math.Min(work.Height - H, Z.Y));
            Rectangle rectangle = Desired();
            if (host == IntPtr.Zero)
            {
                base.Bounds = rectangle;
            }
            else
            {
                Shell.Move(base.Handle, host, rectangle);
            }
            Invalidate();
        }

        public void Start()
        {
            if (Journal && App.Model.Chronological)
            {
                scroll = int.MaxValue;
            }
            if (Mapping)
            {
                RefreshMap(true);
            }

            IconBank bank = App.Bank;
            if (bank != null)
            {
                bank.Changed += IconsChanged;
            }
        }

        private void IconsChanged(string path)
        {
            if (!Journal && !Z.Fold && !base.IsDisposed && visibleIcons.Contains(path))
            {
                iconUpdate = true;
                Invalidate();
            }
        }

        private void OnChanged(object sender, FileSystemEventArgs e)
        {
            ScheduleMap();
        }

        private void ScheduleMap()
        {
            if (base.IsDisposed || !base.IsHandleCreated || Interlocked.Exchange(ref updateQueued, 1) != 0)
            {
                return;
            }
            try
            {
                BeginInvoke((Action)delegate
                {
                    Interlocked.Exchange(ref updateQueued, 0);
                    if (!base.IsDisposed)
                    {
                        debounce.Stop();
                        debounce.Start();
                    }
                });
            }
            catch (InvalidOperationException)
            {
                Interlocked.Exchange(ref updateQueued, 0);
            }
        }

        private void StopWatch()
        {
            if (watcher != null)
            {
                watcher.Dispose();
                watcher = null;
            }
        }

        internal void RefreshMap(bool reopen)
        {
            if (!Mapping || base.IsDisposed)
            {
                return;
            }
            string path = Z.Folder;
            if(scanning && !reopen){scanAgain=true;return;}
            scanning=true;
            scanAgain=false;
            int token = ++version;
            if (reopen && (watcher==null || !String.Equals(watcher.Path,path,StringComparison.OrdinalIgnoreCase)))
            {
                StopWatch();
                listing = new FileList
                {
                    Error = "正在读取…"
                };
                ResetScroll();
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                FileList result = FileList.Scan(path);
                try
                {
                    if (!base.IsDisposed)
                    {
                        BeginInvoke((Action)delegate
                        {
                            if (!base.IsDisposed && version == token)
                            {
                                scanning=false;
                                if(scanAgain){scanAgain=false;debounce.Stop();debounce.Start();}
                                bool same=listing.Error==result.Error && listing.Truncated==result.Truncated
                                    && listing.Paths.SequenceEqual(result.Paths) && listing.Folders.SetEquals(result.Folders);
                                if(same && watcher!=null)return;
                                listing=result;
                                if(chosen.Count!=0)chosen.IntersectWith(result.Paths);
                                if (watcher == null && result.Error == "")
                                {
                                    try
                                    {
                                        watcher = new FileSystemWatcher(path);
                                        watcher.NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Attributes;
                                        watcher.Created += OnChanged;
                                        watcher.Deleted += OnChanged;
                                        watcher.Renamed += OnChanged;
                                        watcher.Changed += OnChanged;
                                        watcher.Error += delegate
                                        {
                                            ScheduleMap();
                                        };
                                        watcher.EnableRaisingEvents = true;
                                    }
                                    catch
                                    {
                                        StopWatch();
                                    }
                                }
                                Invalidate();
                            }
                        });
                    }
                }
                catch (InvalidOperationException)
                {
                }
            });
        }

        internal void ResetScroll()
        {
            scroll = 0;
            Invalidate();
        }

        private void ScrollBy(int diff)
        {
            scroll = Math.Max(0, Math.Min(maximum, scroll + diff));
            Invalidate();
        }

        private void HideSearch()
        {
            query.Visible = false;
            if (query.TextLength == 0)
            {
                queryOpen = false;
            }
            Invalidate();
        }

        private void FindText()
        {
            Z.Fold = false;
            queryOpen = true;
            Apply();
            Form box = new Form
            {
                StartPosition = FormStartPosition.Manual,
                FormBorderStyle = FormBorderStyle.FixedToolWindow,
                ShowInTaskbar = false,
                Text = (Journal ? "搜索日记和待办" : "搜索分区"),
                BackColor = Color.White,
                ClientSize = Ui.Size(Math.Max(244, W - 40), 42)
            };
            try
            {
                Point location = Desired().Location;
                box.Location = new Point(location.X + Ui.P(15f), location.Y + Ui.P(Journal ? 54 : 46));
                TextBox input = new TextBox
                {
                    Font = Ui.F(15),
                    Text = Search,
                    MaxLength = 250,
                    BorderStyle = BorderStyle.None,
                    Bounds = Ui.R(12, 10, Math.Max(220, W - 64), 24)
                };
                input.TextChanged += delegate
                {
                    Search = input.Text;
                };
                input.KeyDown += delegate(object s, KeyEventArgs k)
                {
                    if (k.KeyCode == Keys.Return || k.KeyCode == Keys.Escape)
                    {
                        if (k.KeyCode == Keys.Escape)
                        {
                            Search = "";
                        }
                        k.SuppressKeyPress = true;
                        box.Close();
                    }
                };
                box.Controls.Add(input);
                box.Shown += delegate
                {
                    input.Focus();
                    input.SelectAll();
                };
                box.Deactivate += delegate
                {
                    if (!box.IsDisposed)
                    {
                        box.Close();
                    }
                };
                box.ShowDialog();
            }
            finally
            {
                if (box != null)
                {
                    ((IDisposable)box).Dispose();
                }
            }
            HideSearch();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            ScrollBy(-Math.Sign(e.Delta) * (Journal ? 105 : 92));
            base.OnMouseWheel(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                Point pt = Logical(e.Location);
                pressed = KeyAt(pt);
                down = Cursor.Position;
                origin = new Point(Z.X, Z.Y);
                oldW = W;
                oldH = Z.H;
                oldScroll = scroll;
                moving = pressed == "drag" && !Z.Locked;
                sizing = pressed == "resize" && !Z.Locked;
                scrolling = pressed == "thumb";
                dragFile = (pressed.StartsWith("f:") ? pressed.Substring(2) : "");
                if(!Journal)StartSelection(pt);
                if (moving || sizing || scrolling || drawingBox || dragFile!="")
                {
                    base.Capture = true;
                }
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point q = Logical(e.Location);
            if (e.Button == MouseButtons.Left)
            {
                int num = Ui.D(Cursor.Position.X - down.X);
                int num2 = Ui.D(Cursor.Position.Y - down.Y);
                if(drawingBox){UpdateBox(q);return;}
                if (moving || sizing)
                {
                    if (moving)
                    {
                        Z.X = origin.X + num;
                        Z.Y = origin.Y + num2;
                    }
                    else
                    {
                        Z.W = oldW + num;
                        Z.H = oldH + num2;
                    }
                    if(moving){MoveOnly();}else{Apply();}
                    return;
                }
                if (scrolling)
                {
                    ScrollBy(oldScroll - scroll + (int)((double)num2 * (double)maximum / (double)Math.Max(1, thumbTrack - thumbHeight)));
                    return;
                }
                if (dragFile != "" && OutsideDragThreshold(down, Cursor.Position))
                {
                    string text = dragFile;
                    dragFile = "";
                    pressed = "";
                    BeginFileDrag(text);
                    return;
                }
            }
            Hit hit = At(q);
            string text2 = ((hit == null) ? "" : hit.Key);
            if (!(text2 == hover))
            {
                App.DesktopExposed();
                hover = text2;
                Cursor = ((text2 == "resize") ? Cursors.SizeNWSE : ((text2 == "drag" && !Z.Locked) ? Cursors.SizeAll : ((text2 == "" || text2 == "drag" || text2.StartsWith("f:")) ? Cursors.Default : Cursors.Hand)));
                string text3 = ((hit == null) ? "" : hit.Info);
                if (text3 != tip)
                {
                    tip = text3;
                    tips.SetToolTip(this, tip);
                }
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = "";
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            Point pt = Logical(e.Location);
            string text = KeyAt(pt);
            if(drawingBox&&e.Button==MouseButtons.Left){drawingBox=false;boxRect=Rectangle.Empty;Capture=false;Invalidate();return;}
            if(dragFile!=""&&e.Button==MouseButtons.Left&&ModifierKeys==Keys.None&&chosen.Count>1){
                chosen.Clear();chosen.Add(dragFile);Invalidate();
            }
            bool flag = moving || sizing;
            bool flag2 = scrolling;
            moving = (sizing = (scrolling = false));
            base.Capture = false;
            dragFile = "";
            if (flag)
            {
                if (origin.X != Z.X || origin.Y != Z.Y || oldW != Z.W || oldH != Z.H)
                {
                    App.Save();
                }
            }
            else if (!flag2)
            {
                if (e.Button == MouseButtons.Right)
                {
                    Context(text);
                }
                else if (e.Button == MouseButtons.Left && text == pressed)
                {
                    pressed = "";
                    Act(text);
                }
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (e.Button == MouseButtons.Left)
            {
                string text = KeyAt(Logical(e.Location));
                if (text.StartsWith("f:"))
                {
                    Shell.Open(text.Substring(2));
                }
                else if (text == "drag")
                {
                    moving = false;
                    Flip();
                }
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if(!Journal&&!query.Focused&&FileKeys(keyData))return true;
            if (keyData == (Keys.F | Keys.Control))
            {
                FindText();
                return true;
            }
            if (Journal && keyData == (Keys.N | Keys.Control))
            {
                NewEntry(App.Model.PreferTask);
                return true;
            }
            if (keyData == Keys.F5 && !Journal)
            {
                FineRefresh();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && !App.Exiting && !App.Testing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                version++;
                StopWatch();
                foreach (FileSystemWatcher item in deskWatch)
                {
                    item.Dispose();
                }
                deskTimer.Dispose();
                DisposeInput();
                surface.Dispose();
                debounce.Dispose();
                tips.Dispose();
                if (App.Bank != null)
                {
                    App.Bank.Changed -= IconsChanged;
                }
            }
            base.Dispose(disposing);
        }
    }
}
