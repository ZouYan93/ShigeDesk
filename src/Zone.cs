// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;

namespace Shige
{
    public sealed class Zone
    {
        public string Id { get; set; }

        public string Kind { get; set; }

        public string Title { get; set; }

        public string Folder { get; set; }

        public List<string> Files { get; set; }

        public int X { get; set; }

        public int Y { get; set; }

        public int W { get; set; }

        public int H { get; set; }

        public bool Hidden { get; set; }
        public bool MonthView { get; set; }

        // Optional display order. The rest retain their normal folder sorting.
        public string[] PreferredOrder { get; set; }

        internal List<string> OrderPaths(List<string> paths)
        {
            var order=PreferredOrder;
            if (order==null || order.Length==0) return paths;
            var rank=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<order.Length;i++)
                if(!String.IsNullOrEmpty(order[i]))rank[order[i]]=i;
            return System.Linq.Enumerable.ToList(System.Linq.Enumerable.OrderBy(paths,delegate(string path) {
                int position;
                return rank.TryGetValue(FileList.Label(path),out position)?position:Int32.MaxValue;
            }));
        }

        public bool Fold { get; set; }

        public bool Locked { get; set; }

        public int Accent { get; set; }

        public Zone()
        {
            Id = Guid.NewGuid().ToString("N");
            Files = new List<string>();
            Folder = "";
            Title = "分区";
            Kind = "pins";
            W = 350;
            H = 270;
        }

        public bool Link(string s, int at)
        {
            if ((Kind != "pins" && Kind != "home") || string.IsNullOrWhiteSpace(s))
            {
                return false;
            }
            int num = Files.FindIndex((string t) => string.Equals(t, s, StringComparison.OrdinalIgnoreCase));
            if (num >= 0)
            {
                if (at < 0)
                {
                    return false;
                }
                Files.RemoveAt(num);
                if (at > num)
                {
                    at--;
                }
            }
            Files.Insert((at < 0) ? Files.Count : Math.Min(at, Files.Count), s);
            return true;
        }
    }
}
