// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;

namespace Shige
{
    internal sealed partial class DeskApp
    {
        private readonly System.Windows.Forms.Timer updateTimer=new System.Windows.Forms.Timer();
        private UpdatePackage available;
        private bool updating,checking,notice;
        internal bool HasUpdate {get{return available!=null && !updating;}}

        internal static int NextCheck(long last,long now)
        {
            long day=TimeSpan.TicksPerDay;
            if(last<1 || last>now || now-last>=day)return 60000;
            return (int)Math.Max(60000,(day-(now-last))/TimeSpan.TicksPerMillisecond);
        }
        private void ScheduleUpdate()
        {
            updateTimer.Stop();
            if(!Model.CheckUpdates || Exiting || Testing)return;
            updateTimer.Interval=NextCheck(Model.LastCheckUtc,DateTime.UtcNow.Ticks);
            updateTimer.Start();
        }
        private void StartUpdates()
        {
            updateTimer.Tick+=delegate{CheckRelease(false);};
            tray.BalloonTipClicked+=delegate{if(notice && HasUpdate)InstallUpdate();};
            ScheduleUpdate();
        }
        private void ReturnToUI(Action action)
        {
            if(Exiting || listener.IsDisposed)return;
            try{listener.BeginInvoke((Action)delegate{if(!Exiting)action();});}
            catch(InvalidOperationException){}
        }
        private void CheckRelease(bool manual)
        {
            if(checking || updating || Exiting || Testing)return;
            checking=true;updateTimer.Stop();
            ThreadPool.QueueUserWorkItem(delegate{
                UpdatePackage found=null;
                string error=null;
                try{found=UpdatePackage.Latest(UpdatePackage.Current);}
                catch(Exception e){error=e.Message;}
                ReturnToUI(delegate{
                    checking=false;
                    if(!manual && !Model.CheckUpdates)return;
                    Model.LastCheckUtc=DateTime.UtcNow.Ticks;
                    Save();ScheduleUpdate();
                    if(error!=null){
                        if(manual)Ui.Warn("检查更新失败。\r\n"+error);
                        return;
                    }
                    available=found;
                    foreach(var t in Tiles)if(t.Home)t.Invalidate();
                    if(found==null){
                        if(manual)Ui.Warn("当前已是最新版 "+UpdatePackage.Current.ToString(3));
                        return;
                    }
                    if(manual){
                        if(Ui.Ask("发现拾格 "+found.Version+"，现在下载并安装吗？\r\n安装完成后会重启拾格，保留原布局和记录。"))
                            InstallUpdate();
                    }else if(tray.Visible){
                        notice=true;
                        tray.ShowBalloonTip(12000,"拾格 "+found.Version+" 可用","点击下载并安装，完成后会重启拾格。",ToolTipIcon.Info);
                    }
                });
            });
        }
        private void UpdateOptions(ContextMenuStrip menu)
        {
            if(HasUpdate)Ui.Option(menu,"安装更新  "+available.Version,InstallUpdate);
            var item=new ToolStripMenuItem("版本与更新  "+UpdatePackage.Current.ToString(3));
            Ui.Option(item.DropDown,updating?"正在下载…":checking?"正在检查…":"检查更新",delegate{CheckRelease(true);})
                .Enabled=!checking && !updating;
            Ui.Option(item.DropDown,(Model.CheckUpdates?"✓  ":"")+"每日检查更新",delegate{
                Model.CheckUpdates=!Model.CheckUpdates;
                if(Model.CheckUpdates)Model.LastCheckUtc=0;
                ScheduleUpdate();Save();
            });
            Ui.Option(item.DropDown,"查看发行说明",delegate{
                System.Diagnostics.Process.Start("https://github.com/ZouYan93/ShigeDesk/releases/latest");
            });
            menu.Items.Add(item);
        }
        internal void InstallUpdate()
        {
            if(!HasUpdate || Exiting || Testing)return;
            var package=available;
            notice=false;updating=true;
            ThreadPool.QueueUserWorkItem(delegate{
                byte[] zip=null;string error=null;
                try{zip=package.Download();}catch(Exception e){error=e.Message;}
                ReturnToUI(delegate{
                    updating=false;
                    if(error!=null){Ui.Warn("更新下载失败。\r\n"+error);return;}
                    if(active!=null || Tile.IsDragging || Tiles.Any(t=>t.EditingSearch) || Application.OpenForms.OfType<Editor>().Any()){
                        Ui.Warn("请完成当前编辑或拖动后，从拾格设置点击安装更新。");return;
                    }
                    if(!Save())return;
                    try{package.Start(zip);ExitThread();}
                    catch(Exception e){Ui.Warn("更新启动失败。\r\n"+e.Message);}
                });
            });
        }
    }
}
