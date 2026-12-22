// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace Shige
{
    internal sealed class IconBank : IDisposable
    {
        private readonly Dictionary<string, Bitmap> icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private readonly Queue<string> order = new Queue<string>();

        private readonly Queue<string> requests = new Queue<string>();

        private readonly Control dispatcher;

        private bool closed;

        public event Action<string> Changed;

        public IconBank(Control target)
        {
            dispatcher = target;
            Thread thread = new Thread(Loop)
            {
                IsBackground = true,
                Name = "Shige Icons"
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        public Bitmap Get(string file, bool request)
        {
            Bitmap value;
            if (icons.TryGetValue(file, out value))
            {
                return value;
            }
            if (request)
            {
                lock (requests)
                {
                    if (!closed && pending.Count < 180 && pending.Add(file))
                    {
                        requests.Enqueue(file);
                        Monitor.Pulse(requests);
                    }
                }
            }
            return null;
        }

        private void Loop()
        {
            while (true)
            {
                string path;
                lock (requests)
                {
                    while (requests.Count == 0 && !closed)
                    {
                        Monitor.Wait(requests);
                    }
                    if (closed)
                    {
                        break;
                    }
                    path = requests.Dequeue();
                }
                Bitmap image = Shell.Extract(path);
                try
                {
                    dispatcher.BeginInvoke((Action)delegate
                    {
                        if (closed)
                        {
                            if (image != null)
                            {
                                image.Dispose();
                            }
                        }
                        else
                        {
                            pending.Remove(path);
                            if (icons.Count >= 160)
                            {
                                string key = order.Dequeue();
                                if (icons[key] != null)
                                {
                                    icons[key].Dispose();
                                }
                                icons.Remove(key);
                            }
                            icons[path] = image;
                            order.Enqueue(path);
                            if (this.Changed != null)
                            {
                                this.Changed(path);
                            }
                        }
                    });
                }
                catch
                {
                    if (image != null)
                    {
                        image.Dispose();
                    }
                    break;
                }
            }
        }

        public void Dispose()
        {
            lock (requests)
            {
                closed = true;
                Monitor.Pulse(requests);
            }
            foreach (Bitmap value in icons.Values)
            {
                if (value != null)
                {
                    value.Dispose();
                }
            }
            icons.Clear();
        }
    }
}
