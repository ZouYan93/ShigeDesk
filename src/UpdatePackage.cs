// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class UpdatePackage
    {
        private const string LatestChecksum="https://github.com/ZouYan93/ShigeDesk/releases/latest/download/SHA256SUMS.txt";
        private const string Downloads="https://github.com/ZouYan93/ShigeDesk/releases/download/";
        private const int MaxZip=16*1024*1024;
        private const string Prefix=".shige-update-";
        private static readonly string[] Files={"ShigeShell.dll","ShigeIconRestore.exe","拾格.exe"};
        internal static readonly Version Current=typeof(UpdatePackage).Assembly.GetName().Version;
        internal Version Version;
        internal string Digest,Url;
        // GitHub's latest release alias selects published stable releases. The
        // checksum file contains only a SHA-256 value and a versioned filename.
        internal static UpdatePackage Parse(string checksum,Version current)
        {
            var match=Regex.Match(checksum??"", @"\A([0-9a-f]{64})  (ShigeDesk-v([0-9]+\.[0-9]+\.[0-9]+)-windows-x64\.zip)\r?\n?\z");
            Version version;
            if(!match.Success || !Version.TryParse(match.Groups[3].Value,out version) ||
                version.ToString(3)!=match.Groups[3].Value)throw new InvalidDataException("发行版校验文件格式异常。");
            if(version<=current)return null;
            return new UpdatePackage { Version=version,Digest=match.Groups[1].Value,
                Url=Downloads+"v"+version+"/"+match.Groups[2].Value };
        }
        private static byte[] ReadBounded(Stream source,int maximum)
        {
            using(var buffer=new MemoryStream()){
                var chunk=new byte[32768];int count;
                while((count=source.Read(chunk,0,chunk.Length))>0){
                    if(buffer.Length+count>maximum)throw new InvalidDataException("更新文件超出大小限制。");
                    buffer.Write(chunk,0,count);
                }
                return buffer.ToArray();
            }
        }
        private static byte[] Fetch(string address,int maximum)
        {
            // csc builds can inherit legacy protocol defaults. Require TLS 1.2 and normal certificate checks.
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var uri=new Uri(address);
            for(int i=0;i<4;i++){
                if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo!="" ||
                    !(new[]{"github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"}).Contains(uri.Host))
                    throw new InvalidDataException("下载地址校验失败。");
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.UserAgent="ShigeDesk/"+Current.ToString(3);
                request.AllowAutoRedirect=false;
                request.Timeout=15000;request.ReadWriteTimeout=25000;
                using(var response=(HttpWebResponse)request.GetResponse()){
                    int code=(int)response.StatusCode;
                    if(code==301 || code==302 || code==303 || code==307 || code==308){
                        uri=new Uri(uri,response.Headers["Location"]);continue;
                    }
                    if(code!=200 || response.ContentLength>maximum)throw new InvalidDataException("下载响应异常。");
                    using(var data=response.GetResponseStream())return ReadBounded(data,maximum);
                }
            }
            throw new InvalidDataException("下载跳转次数过多。");
        }
        internal static UpdatePackage Latest(Version current)
        {
            return Parse(Encoding.ASCII.GetString(Fetch(LatestChecksum,1024)),current);
        }
        internal static string Hash(byte[] data)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }
        internal static void Extract(byte[] data,string digest,Version expected,string stage)
        {
            if(data.Length>MaxZip || Hash(data)!=digest)throw new InvalidDataException("更新包校验失败。");
            using(var archive=new ZipArchive(new MemoryStream(data,false),ZipArchiveMode.Read)){
                if(archive.Entries.Count>16)throw new InvalidDataException("更新包内容异常。");
                // Never use a path supplied by the archive as the output filename.
                foreach(string file in Files){
                    var entry=archive.Entries.Single(e=>e.FullName=="ShigeDesk/"+file);
                    if(entry.Length<1 || entry.Length>MaxZip)throw new InvalidDataException("程序文件大小异常。");
                    using(var stream=entry.Open())
                    using(var target=new FileStream(Path.Combine(stage,file),FileMode.CreateNew,FileAccess.Write)){
                        var bytes=ReadBounded(stream,MaxZip);
                        if(bytes.Length!=entry.Length)throw new InvalidDataException("更新包内容残缺。");
                        target.Write(bytes,0,bytes.Length);
                    }
                }
            }
            var identity=AssemblyName.GetAssemblyName(Path.Combine(stage,"拾格.exe"));
            if(identity.Name!="拾格" || identity.Version.ToString(3)!=expected.ToString(3))
                throw new InvalidDataException("版本与发行说明不符。");
        }
        private static string Folder(string root,Guid id){return Path.Combine(root,Prefix+id.ToString("N"));}
        private static void Cleanup(string root,Guid id)
        {
            string dir=Folder(root,id);
            if(!Directory.Exists(dir) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
            foreach(var file in Files.Concat(Files.Select(f=>"old-"+f)).Concat(new[]{"Apply.exe","package.zip"}))
                File.Delete(Path.Combine(dir,file));
            Directory.Delete(dir,false);
        }
        internal static void CleanupLater(string[] args)
        {
            Guid id;
            if(args.Length!=3 || args[1]!="--updated" || !Guid.TryParseExact(args[2],"N",out id))return;
            string root=Application.StartupPath;
            ThreadPool.QueueUserWorkItem(delegate{
                for(int tries=0;tries<10;tries++){
                    Thread.Sleep(600);
                    try{Cleanup(root,id);return;}catch(IOException){}catch(UnauthorizedAccessException){return;}
                }
            });
        }

        internal byte[] Download()
        {
            byte[] data=Fetch(Url,MaxZip);
            if(Hash(data)!=Digest)throw new InvalidDataException("下载内容未通过 SHA-256 校验。");
            return data;
        }
        internal void Start(byte[] data)
        {
            string root=Application.StartupPath;
            Guid id=Guid.NewGuid();
            string stage=Folder(root,id);
            Directory.CreateDirectory(stage);
            try{
                File.WriteAllBytes(Path.Combine(stage,"package.zip"),data);
                string helper=Path.Combine(stage,"Apply.exe");
                // Run a private copy of the current version to replace locked files after exit.
                File.Copy(Application.ExecutablePath,helper);
                string args="--finish-update "+Process.GetCurrentProcess().Id+" "+Version+" "+Digest;
                using(var child=Process.Start(new ProcessStartInfo(helper,args){
                    UseShellExecute=false,WorkingDirectory=stage,WindowStyle=ProcessWindowStyle.Hidden
                })){if(child==null)throw new IOException("更新助手启动失败。");}
            }catch{
                try{Cleanup(root,id);}catch(IOException){}catch(UnauthorizedAccessException){}
                throw;
            }
        }

        internal static void ReplaceFiles(string stage,string root,Action restart)
        {
            int installed=0;
            try{
                foreach(string file in Files){
                    File.Replace(Path.Combine(stage,file),Path.Combine(root,file),Path.Combine(stage,"old-"+file),true);
                    installed++;
                }
                restart();
            }catch{
                for(int i=installed-1;i>=0;i--)
                    File.Replace(Path.Combine(stage,"old-"+Files[i]),Path.Combine(root,Files[i]),null,true);
                throw;
            }
        }
        internal static void Finish(string[] args)
        {
            string dir=Application.StartupPath;
            string name=Path.GetFileName(dir);
            string root=Path.GetDirectoryName(dir);
            int pid;Version version;Guid id;
            if(args.Length!=5 || !name.StartsWith(Prefix,StringComparison.Ordinal) ||
                !Guid.TryParseExact(name.Substring(Prefix.Length),"N",out id) ||
                !int.TryParse(args[2],out pid) || !Version.TryParse(args[3],out version) || version<=Current ||
                !Regex.IsMatch(args[4],"\\A[0-9a-f]{64}\\z") || root==null)return;
            string exe=Path.Combine(root,"拾格.exe");
            Action restart=delegate{
                using(var child=Process.Start(new ProcessStartInfo(exe,"--updated "+id.ToString("N")){
                    UseShellExecute=false,WorkingDirectory=root
                })){if(child==null)throw new IOException("启动失败。");}
            };
            try{
                if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0 ||
                    Hash(File.ReadAllBytes(exe))!=Hash(File.ReadAllBytes(Application.ExecutablePath)))return;
                try{
                    using(var parent=Process.GetProcessById(pid)){
                        if(!parent.WaitForExit(45000))return;
                    }
                }catch(ArgumentException){}
                using(var input=File.OpenRead(Path.Combine(dir,"package.zip")))
                    Extract(ReadBounded(input,MaxZip),args[4],version,dir);
                for(int retry=0;;retry++){
                    try{ReplaceFiles(dir,root,restart);break;}
                    catch(IOException){if(retry>=6)throw;Thread.Sleep(350);}
                }
            }catch(Exception e){
                Ui.Warn("更新未完成，个人数据目录已保留。\r\n"+e.Message);
                if(File.Exists(exe) && Files.All(f=>!File.Exists(Path.Combine(dir,"old-"+f))))
                    try{restart();}catch(Exception){}
            }
        }
    }
}
