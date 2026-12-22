// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Shige
{
    internal sealed class FileList
    {
        public List<string> Paths = new List<string>();

        public string Error = "";

        public bool Truncated;
        public readonly HashSet<string> Folders=new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static string Label(string p)
        {
            if (p.StartsWith("::"))
            {
                switch (p)
                {
                default:
                    return "关于系统";
                case "::Settings":
                    return "设置";
                case "::Control":
                    return "控制面板";
                case "::Recycle":
                    return "回收站";
                case "::Computer":
                    return "此电脑";
                }
            }
            string fileName = Path.GetFileName(p);
            if (string.IsNullOrEmpty(fileName))
            {
                return p;
            }
            if (!fileName.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && !fileName.EndsWith(".url", StringComparison.OrdinalIgnoreCase))
            {
                return fileName;
            }
            return Path.GetFileNameWithoutExtension(fileName);
        }

        public static FileList Scan(string folder)
        {
            FileList fileList = new FileList();
            try
            {
                DirectoryInfo directoryInfo = new DirectoryInfo(folder);
                FileSystemInfo[] array = (from f in directoryInfo.EnumerateFileSystemInfos()
                    where (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0
                    select f).Take(5001).ToArray();
                fileList.Truncated = array.Length > 5000;
                foreach(var item in array.Take(5000))if(item is DirectoryInfo)fileList.Folders.Add(item.FullName);
                fileList.Paths = (from f in (from f in array.Take(5000)
                        orderby f is DirectoryInfo descending
                        select f).ThenBy((FileSystemInfo f) => f.Name, StringComparer.CurrentCultureIgnoreCase)
                    select f.FullName).ToList();
            }
            catch (UnauthorizedAccessException)
            {
                fileList.Error = "目录访问受限";
            }
            catch (Exception)
            {
                fileList.Error = "目录暂时离线";
            }
            return fileList;
        }
    }
}
