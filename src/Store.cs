// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Shige
{
    internal sealed class Store
    {
        public readonly string Dir;

        public readonly string FilePath;

        public bool Recovered;

        private readonly JavaScriptSerializer serializer = new JavaScriptSerializer
        {
            MaxJsonLength = int.MaxValue
        };

        public Store(string dir)
        {
            Dir = dir;
            FilePath = Path.Combine(Dir, "desk.json");
        }

        private Workspace Read(string path)
        {
            Workspace workspace = serializer.Deserialize<Workspace>(File.ReadAllText(path, Encoding.UTF8));
            if (workspace == null || workspace.Version != 1 || workspace.Zones == null || workspace.Entries == null || workspace.Trash == null || workspace.Zones.Any((Zone z) => z == null || z.Files == null) || workspace.Entries.Any((Entry e) => e == null || e.Body == null || e.Day == null))
            {
                throw new InvalidDataException("数据格式有误");
            }
            if (!workspace.Zones.Any((Zone z) => z.Kind == "journal"))
            {
                workspace.Add("日记与待办", "journal", 0);
            }
            return workspace;
        }

        public Workspace Load(Size s)
        {
            if (!File.Exists(FilePath) && !File.Exists(FilePath + ".bak"))
            {
                return Workspace.Default(s);
            }
            try
            {
                return Read(FilePath);
            }
            catch
            {
                Workspace result = Read(FilePath + ".bak");
                Recovered = true;
                return result;
            }
        }

        public void Save(Workspace w)
        {
            Directory.CreateDirectory(Dir);
            string text = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(text, serializer.Serialize(w), new UTF8Encoding(false));
                if (File.Exists(FilePath))
                {
                    File.Replace(text, FilePath, Recovered ? (FilePath + ".damaged-" + DateTime.Now.Ticks) : (FilePath + ".bak"), true);
                }
                else
                {
                    File.Move(text, FilePath);
                }
                Recovered = false;
            }
            finally
            {
                if (File.Exists(text))
                {
                    File.Delete(text);
                }
            }
        }
    }
}
