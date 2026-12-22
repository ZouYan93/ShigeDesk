// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Shige
{
    internal static class SettingsEntry
    {
        internal const string PathName=@"Software\Classes\DesktopBackground\Shell\ShigeDesk.Settings";
        internal static string Command(string path){return "\""+path+"\" --settings";}
        internal static bool Set(RegistryKey root,string name,string path,bool enabled)
        {
            string command=Command(path);
            using(var existing=root.OpenSubKey(name)){
                if(existing!=null){
                    using(var child=existing.OpenSubKey("command")){
                        if(child==null || !String.Equals(child.GetValue("") as string,command,StringComparison.OrdinalIgnoreCase))
                            return false;
                        if(child.SubKeyCount!=0 || existing.SubKeyCount!=1)return false;
                    }
                }else if(!enabled)return true;
            }
            if(!enabled){
                root.DeleteSubKey(name+@"\command",false);
                root.DeleteSubKey(name,false);
                return true;
            }
            using(var entry=root.CreateSubKey(name)){
                entry.SetValue("MUIVerb","拾格设置");
                entry.SetValue("Icon","\""+path+"\",0");
                using(var child=entry.CreateSubKey("command")){
                    child.SetValue("",command);
                    return (child.GetValue("") as string)==command;
                }
            }
        }
        internal static bool Enable(bool value)
        {
            try{return Set(Registry.CurrentUser,PathName,Application.ExecutablePath,value);}
            catch(Exception){return false;}
        }
    }

    internal sealed partial class DeskApp
    {
        private bool settingsOnDesktop;
        private void SetTrayStartup()
        {
            settingsOnDesktop=Model.HideTray && SettingsEntry.Enable(true);
            tray.Visible=!settingsOnDesktop;
        }
        private void ToggleTray()
        {
            bool hide=!settingsOnDesktop;
            if(!SettingsEntry.Enable(hide)){
                tray.Visible=true;
                Ui.Warn("桌面右键菜单更改失败，通知图标已保留。");
                return;
            }
            settingsOnDesktop=Model.HideTray=hide;
            tray.Visible=!hide;
            Save();
        }
    }
}
