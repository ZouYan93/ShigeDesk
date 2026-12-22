// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace Shige
{
    public sealed class Workspace
    {
        public bool Glass { get; set; }

        public bool Chronological { get; set; }

        public bool OriginalLayout { get; set; }

        public int Version { get; set; }

        public int Opacity { get; set; }

        public bool Desktop { get; set; }

        public int BlankClickMode { get; set; }

        public bool HideTray { get; set; }

        public long LastCheckUtc { get; set; }

        public bool CheckUpdates { get; set; }

        public bool PreferTask { get; set; }

        public List<Zone> Zones { get; set; }

        public List<Entry> Entries { get; set; }

        public List<Entry> Trash { get; set; }

        public Workspace()
        {
            Version = 1;
            BlankClickMode=1;
            CheckUpdates=true;
            Opacity = 45;
            Glass = true;
            PreferTask = true;
            Zones = new List<Zone>();
            Entries = new List<Entry>();
            Trash = new List<Entry>();
        }

        public Zone Add(string title, string kind, int accent)
        {
            Zone zone = new Zone();
            zone.Title = title;
            zone.Kind = kind;
            zone.Accent = accent;
            Zone zone2 = zone;
            Zones.Add(zone2);
            return zone2;
        }

        public static Workspace Default(Size s)
        {
            return Layout.Create(s);
        }

        private static void Place(Zone z, int x, int y, int w, int h)
        {
            z.X = x;
            z.Y = y;
            z.W = w;
            z.H = h;
        }

        public void Arrange(Size s)
        {
            if (OriginalLayout)
            {
                Layout.Original(this, s);
                return;
            }
            int num = 12;
            int num2 = 16;
            int num3 = s.Height - 2 * num2;
            int num4 = Math.Min(448, Math.Max(320, (int)((double)s.Width * 0.305)));
            int num5 = Math.Min(s.Width - num4 - 3 * num2, Math.Max(572, (int)((double)s.Width * 0.47)));
            Zone zone = Zones.FirstOrDefault((Zone z) => z.Kind == "journal");
            if (zone != null)
            {
                Place(zone, s.Width - num4 - num2, num2, num4, num3);
            }
            Zone[] array = Zones.Where((Zone z) => z.Kind != "journal").ToArray();
            if (array.Length != 0)
            {
                int num6 = ((array.Length == 1) ? 1 : ((array.Length == 2) ? 2 : (2 + (array.Length - 1) / 2)));
                int num7 = ((num6 == 1) ? num3 : Math.Min(212, Math.Max(142, (int)((double)num3 * 0.225))));
                int num8 = ((num6 == 2) ? (num3 - num - num7) : Math.Max(142, (int)((double)(num3 - num7 - num) * ((num6 == 3) ? 0.54 : (1.0 / (double)(num6 - 1))))));
                int num9 = (num3 - num7 - num8 - 2 * num + num) / Math.Max(1, num6 - 2) - num;
                Place(array[0], num2, num2, num5, num7);
                if (array.Length > 1)
                {
                    Place(array[1], num2, num2 + num7 + num, num5, num8);
                }
                for (int num10 = 2; num10 < array.Length; num10++)
                {
                    bool flag = num10 % 2 != 0;
                    bool flag2 = num10 == array.Length - 1 && !flag;
                    int val = ((num6 == 3) ? Math.Max(232, num5 * 2 / 3) : ((num5 - num) / 2));
                    val = Math.Max(210, Math.Min(val, num5 - num - 210));
                    int y = num2 + num7 + num8 + 2 * num + (num10 - 2) / 2 * (num9 + num);
                    Place(array[num10], num2 + (flag ? (val + num) : 0), y, flag2 ? num5 : (flag ? (num5 - val - num) : val), Math.Max(num9, 130));
                }
            }
        }

        public List<Entry> Find(string search, int filter, string date)
        {
            string[] words = (search ?? "").Trim().Split(new char[3] { ' ', '\t', '\u3000' }, StringSplitOptions.RemoveEmptyEntries);
            return Entries.Where((Entry e) => (string.IsNullOrEmpty(date) || e.Day == date) && (filter != 1 || (e.Task && !e.Done)) && (filter != 2 || !e.Task) && (filter != 3 || (e.Task && e.Done)) && words.All((string q) => (e.Day + " " + e.Day.Replace('-', '/') + " " + e.Body).IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)).OrderByDescending((Entry e) => e.Day, StringComparer.Ordinal).ThenByDescending((Entry e) => e.Created)
                .ToList();
        }

        public void Put(Entry e)
        {
            int num = Entries.FindIndex((Entry x) => x.Id == e.Id);
            if (num >= 0)
            {
                Entries[num] = e;
            }
            else
            {
                Entries.Add(e);
            }
        }

        public void Remove(Entry e)
        {
            if (Entries.Remove(e))
            {
                Trash.Add(e);
                if (Trash.Count > 50)
                {
                    Trash.RemoveAt(0);
                }
            }
        }

        public void Undo()
        {
            if (Trash.Count > 0)
            {
                Entry e = Trash.Last();
                Trash.RemoveAt(Trash.Count - 1);
                Put(e);
            }
        }

        public static string Markdown(IEnumerable<Entry> entries)
        {
            StringBuilder stringBuilder = new StringBuilder("# 拾格 · 日记与待办\r\n");
            string text = "";
            foreach (Entry entry in entries)
            {
                if (text != entry.Day)
                {
                    text = entry.Day;
                    stringBuilder.AppendLine().AppendLine("## " + text).AppendLine();
                }
                string value = (entry.Task ? (entry.Done ? "- [x] " : "- [ ] ") : "- **日记** ");
                stringBuilder.Append(value).Append(string.IsNullOrEmpty(entry.TimeLabel) ? "" : (entry.TimeLabel + "  ")).AppendLine(entry.Body.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n    "));
            }
            return stringBuilder.ToString();
        }
    }
}
