// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Windows.Forms;

namespace Shige
{
    internal partial class Bridge : Form
    {
        internal Action<int> Signal;

        internal static readonly int Restore = Shell.RegisterWindowMessage("ShigeDesk.Restore.5526a7e5");

        internal static readonly int Stop = Shell.RegisterWindowMessage("ShigeDesk.Stop.5526a7e5");

        internal static readonly int Settings = Shell.RegisterWindowMessage("ShigeDesk.Settings.5526a7e5");

        private static readonly int Explorer = Shell.RegisterWindowMessage("TaskbarCreated");

        internal Bridge()
        {
            Text = "ShigeDesk.Listener";
            base.ShowInTaskbar = false;
            base.FormBorderStyle = FormBorderStyle.None;
            IntPtr handle = base.Handle;
        }

        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x00FF) ReadMouse(m.LParam);
            if (Signal != null)
            {
                int action = ((m.Msg == 786) ? m.WParam.ToInt32() : ((m.Msg == Restore) ? 2 : ((m.Msg == Explorer) ? 3 : ((m.Msg == 126) ? 4 : ((m.Msg == Stop) ? 5 : 0)))));
                if(m.Msg==Settings)action=6;
                if (action != 0)
                {
                    BeginInvoke((Action)delegate
                    {
                        if (Signal != null)
                        {
                            Signal(action);
                        }
                    });
                }
            }
            base.WndProc(ref m);
        }
    }
}
