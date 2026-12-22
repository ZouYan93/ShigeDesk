// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 ZouYan93

using System;
using System.Drawing;
using System.Windows.Forms;

namespace Shige
{
    internal class Editor : Form
    {
        internal readonly TextBox Body;

        private readonly DateTimePicker date;

        private readonly Button task;

        private readonly Button note;

        internal readonly Entry Record;

        internal bool IsTask;

        private readonly Color paper = Ui.C(16119537);

        private readonly Color quiet = Ui.C(14543076);

        public Editor(string title, string contents, Entry e)
        {
            Editor editor = this;
            Record = e;
            int num = 474;
            int num2 = ((e == null) ? 180 : 370);
            base.AutoScaleMode = AutoScaleMode.None;
            BackColor = paper;
            ForeColor = Ui.ink;
            Text = "拾格   /   " + title;
            base.FormBorderStyle = FormBorderStyle.FixedDialog;
            base.StartPosition = FormStartPosition.CenterScreen;
            base.ClientSize = Ui.Size(num, num2);
            base.MinimizeBox = false;
            base.MaximizeBox = false;
            base.ShowInTaskbar = true;
            base.ShowIcon = false;
            Font = Ui.F(14);
            base.KeyPreview = true;
            if (e != null)
            {
                task = Btn("待办", 22, 18, 75, 34, delegate
                {
                    Choose(true);
                });
                note = Btn("日记", 100, 18, 75, 34, delegate
                {
                    Choose(false);
                });
                date = new DateTimePicker
                {
                    Format = DateTimePickerFormat.Custom,
                    CustomFormat = "yyyy / MM / dd",
                    Value = e.Date(),
                    Bounds = Ui.R(200, 22, 145, 30),
                    Font = Ui.F(14)
                };
                base.Controls.Add(date);
                Btn("今天", 351, 18, 48, 34, delegate
                {
                    date.Value = DateTime.Today;
                });
                Btn("明天", 403, 18, 48, 34, delegate
                {
                    date.Value = DateTime.Today.AddDays(1.0);
                });
            }
            else
            {
                base.Controls.Add(new Label
                {
                    Text = title,
                    Bounds = Ui.R(22, 16, 420, 30),
                    Font = Ui.F(16, true),
                    TextAlign = ContentAlignment.MiddleLeft
                });
            }
            Panel panel = new Panel
            {
                BackColor = Color.White,
                Bounds = Ui.R(22, (e == null) ? 55 : 68, num - 44, (e == null) ? 44 : 230)
            };
            Body = new TextBox
            {
                BorderStyle = BorderStyle.None,
                ForeColor = Ui.ink,
                Font = Ui.F(15),
                BackColor = Color.White,
                Multiline = (e != null),
                MaxLength = ((e == null) ? 60 : 1000000),
                ScrollBars = ((e != null) ? ScrollBars.Vertical : ScrollBars.None),
                Text = contents,
                Bounds = Ui.R(12, 10, num - 68, (e == null) ? 25 : 210),
                AcceptsReturn = (e != null)
            };
            panel.Controls.Add(Body);
            base.Controls.Add(panel);
            Button cancelButton = Btn("取消", num - 203, num2 - 54, 74, 34, delegate
            {
                base.DialogResult = DialogResult.Cancel;
                Close();
            });
            base.CancelButton = cancelButton;
            Button button = Btn("保存", num - 119, num2 - 54, 97, 34, Commit);
            button.BackColor = Ui.ink;
            button.ForeColor = Color.White;
            if (e != null)
            {
                Choose(e.Task);
                base.Controls.Add(new Label
                {
                    Text = "Ctrl + Enter  保存    ·    Esc  取消",
                    Font = Ui.F(12),
                    ForeColor = Ui.C(5796459),
                    Bounds = Ui.R(22, num2 - 53, 236, 34),
                    TextAlign = ContentAlignment.MiddleLeft
                });
            }
            else
            {
                base.AcceptButton = button;
            }
            base.Shown += delegate
            {
                editor.Body.Focus();
                if (e == null)
                {
                    editor.Body.SelectAll();
                }
                else
                {
                    editor.Body.SelectionStart = editor.Body.TextLength;
                }
            };
            base.KeyDown += delegate(object s, KeyEventArgs k)
            {
                if (k.KeyCode == Keys.Return && (k.Control || (e != null && editor.IsTask && !k.Shift && !k.Alt)))
                {
                    k.SuppressKeyPress = true;
                    editor.Commit();
                }
            };
        }

        private Button Btn(string name, int x, int y, int w, int h, Action fn)
        {
            Button button = new Button();
            button.Bounds = Ui.R(x, y, w, h);
            button.Text = name;
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = quiet;
            button.ForeColor = Ui.ink;
            button.Cursor = Cursors.Hand;
            button.Font = Ui.F(13, true);
            button.UseVisualStyleBackColor = false;
            Button button2 = button;
            button2.FlatAppearance.BorderSize = 0;
            button2.Click += delegate
            {
                fn();
            };
            base.Controls.Add(button2);
            return button2;
        }

        internal void Choose(bool value)
        {
            IsTask = value;
            task.BackColor = (value ? Ui.ink : quiet);
            note.BackColor = (value ? quiet : Ui.ink);
            task.ForeColor = (value ? Color.White : Ui.ink);
            note.ForeColor = (value ? Ui.ink : Color.White);
            if (Body != null)
            {
                Body.Focus();
            }
        }

        internal void Commit()
        {
            if (string.IsNullOrWhiteSpace(Body.Text))
            {
                Body.Focus();
                return;
            }
            if (Record != null)
            {
                Record.Body = Body.Text.Trim();
                Record.Day = Entry.Key(date.Value);
                Record.Task = IsTask;
                Record.Done = Record.Done && IsTask;
            }
            base.DialogResult = DialogResult.OK;
            Close();
        }

        internal static string NameText(string title, string old)
        {
            using (Editor editor = new Editor(title, old, null))
            {
                return (editor.ShowDialog() == DialogResult.OK) ? editor.Body.Text.Trim() : null;
            }
        }
    }
}
