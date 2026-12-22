// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;

namespace Shige
{
    internal static class Layout
    {
        internal static readonly string[] Desktops = new string[2]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory)
        };

        // Build a self-contained layout on first run. Desktop embedding is opt-in.
        public static Workspace Create(Size size)
        {
            var workspace = new Workspace {
                OriginalLayout = true, Chronological = true, Glass = true,
                Opacity = 44, Desktop = false
            };
            var home = workspace.Add("拾格", "home", 0);
            home.Files.AddRange(new[] { "::Computer", "::Recycle", "::Settings", "::Control" });
            var docs = workspace.Add("文档", "folder", 1);
            docs.Folder = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (String.IsNullOrEmpty(docs.Folder)) docs.Folder = Desktops[0];
            workspace.Add("常用", "pins", 0);
            workspace.Add("个人", "pins", 3);
            workspace.Add("工作", "pins", 2);
            workspace.Add("日记与待办", "journal", 0);
            workspace.Add("桌面", "loose", 0);
            Original(workspace, size);
            return workspace;
        }

        public static void Original(Workspace w, Size s)
        {
            int num = 10;
            int num2 = 9;
            int num3 = 7;
            int num4 = Math.Max(430, (int)Math.Round((double)s.Width * 0.438));
            int num5 = (num4 - num2) / 2;
            int num6 = Math.Max(320, (int)Math.Round((double)s.Width * 0.38));
            int num7 = s.Height - num3 - 7;
            int num8 = (int)((double)num7 * 0.315);
            int num9 = (int)((double)num7 * 0.242);
            int num10 = num7 - num8 - num9 - num2 * 2;
            int num11 = num3 + num8 + num2;
            int num12 = num11 + num9 + num2;
            int num13 = num + num4 + num2;
            int[,] array = new int[7, 4]
            {
                { num, num3, num5, num8 },
                {
                    num + num5 + num2,
                    num3,
                    num4 - num5 - num2,
                    num8
                },
                { num, num11, num4, num9 },
                { num, num12, num5, num10 },
                {
                    num + num5 + num2,
                    num12,
                    num4 - num5 - num2,
                    num10
                },
                {
                    s.Width - num6 - 6,
                    num3,
                    num6,
                    num7
                },
                {
                    num13,
                    num3,
                    s.Width - num6 - 6 - num13 - num2,
                    num7
                }
            };
            for (int i = 0; i < w.Zones.Count; i++)
            {
                Zone zone = w.Zones[i];
                if (i >= 7)
                {
                    zone.X = num4 / 4 + 12 * (i - 7);
                    zone.Y = 60 + 12 * (i - 7);
                    continue;
                }
                int num14 = ((zone.Kind == "loose") ? 6 : ((zone.Kind == "journal") ? 5 : ((!(zone.Kind == "home")) ? i : 0)));
                zone.X = array[num14, 0];
                zone.Y = array[num14, 1];
                zone.W = array[num14, 2];
                zone.H = array[num14, 3];
            }
        }

        internal static List<string> Loose(Workspace m)
        {
            HashSet<string> used = new HashSet<string>(m.Zones.Where((Zone t) => t.Kind != "loose" && !t.Hidden).SelectMany((Zone t) => t.Files), StringComparer.OrdinalIgnoreCase);
            return Desktops.Where(d => !String.IsNullOrEmpty(d))
                .SelectMany(d => FileList.Scan(d).Paths)
                .Where(p => !used.Contains(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => FileList.Label(p), StringComparer.CurrentCultureIgnoreCase)
                .ToList();
        }
    }
}
