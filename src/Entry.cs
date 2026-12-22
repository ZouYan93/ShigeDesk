// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Globalization;

namespace Shige
{
    public sealed class Entry
    {
        public string SourceId { get; set; }

        public string StartTime { get; set; }

        public string EndTime { get; set; }

        public string CreatedAt { get; set; }

        public string CompletedAt { get; set; }

        public string TimeLabel { get; set; }

        public string Id { get; set; }

        public string Day { get; set; }

        public string Body { get; set; }

        public bool Task { get; set; }

        public bool Done { get; set; }

        public long Created { get; set; }

        public Entry()
        {
            Id = Guid.NewGuid().ToString("N");
            Day = Today();
            Body = "";
            Created = DateTime.Now.Ticks;
        }

        public static string Key(DateTime d)
        {
            return d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        public static string Today()
        {
            return Key(DateTime.Today);
        }

        public DateTime Date()
        {
            DateTime result;
            if (!DateTime.TryParseExact(Day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out result))
            {
                return DateTime.Today;
            }
            return result;
        }

        public Entry Copy()
        {
            return (Entry)MemberwiseClone();
        }
    }
}
