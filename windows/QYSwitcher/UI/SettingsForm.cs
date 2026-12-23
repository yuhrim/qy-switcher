using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;
using QYSwitcher.Core;

namespace QYSwitcher.UI
{
    internal sealed class SettingsForm : Form
    {
        private const string CaptureHintDefault = "Нажмите новое сочетание клавиш (нужен Ctrl, Alt, Shift или Win).";

        private readonly CheckBox _enabledBox;
        private readonly TextBox _hotkeyBox;
        private readonly Button _captureButton;
        private readonly Label _captureHint;
        private readonly ComboBox _processCombo;
        private readonly ListBox _exclusionsList;
        private readonly CheckBox _autostartBox;

        private Hotkey _hotkey;
        private bool _capturing;

        public Settings ResultSettings { get; private set; }
        public bool ResultAutostart { get; private set; }

        public SettingsForm(Settings current, bool autostartEnabled)
        {
            _hotkey = current.Hotkey;

            Text = "Q-Й — настройки";
            Font = new Font("Segoe UI", 9f);
            AutoScaleDimensions = new SizeF(7f, 15f);
            AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            ClientSize = new Size(520, 438);

            _enabledBox = new CheckBox
            {
                AutoSize = true,
                Location = new Point(16, 14),
                Text = "Включено (горячая клавиша работает)",
                Checked = current.Enabled
            };

            var hotkeyGroup = new GroupBox
            {
                Location = new Point(16, 46),
                Size = new Size(488, 90),
                Text = "Горячая клавиша"
            };
            hotkeyGroup.Controls.Add(new Label { AutoSize = true, Location = new Point(12, 29), Text = "Сочетание:" });
            _hotkeyBox = new TextBox
            {
                Location = new Point(110, 25),
                Size = new Size(180, 24),
                ReadOnly = true,
                TabStop = false,
                TextAlign = HorizontalAlignment.Center,
                BackColor = SystemColors.Window,
                Text = _hotkey.ToString()
            };
            _captureButton = new Button
            {
                Location = new Point(300, 23),
                Size = new Size(172, 28),
                Text = "Изменить…"
            };
            _captureButton.Click += OnCaptureButtonClick;
            _captureHint = new Label
            {
                AutoSize = true,
                Location = new Point(12, 60),
                ForeColor = SystemColors.GrayText,
                Text = CaptureHintDefault
            };
            hotkeyGroup.Controls.Add(_hotkeyBox);
            hotkeyGroup.Controls.Add(_captureButton);
            hotkeyGroup.Controls.Add(_captureHint);

            var exclusionsGroup = new GroupBox
            {
                Location = new Point(16, 146),
                Size = new Size(488, 206),
                Text = "Исключения: приложения, где переключение не работает"
            };
            exclusionsGroup.Controls.Add(new Label { AutoSize = true, Location = new Point(12, 28), Text = "Процесс:" });
            _processCombo = new ComboBox
            {
                Location = new Point(82, 24),
                Size = new Size(260, 24),
                DropDownStyle = ComboBoxStyle.DropDown
            };
            _processCombo.KeyDown += OnProcessComboKeyDown;
            var addButton = new Button { Location = new Point(352, 22), Size = new Size(120, 28), Text = "Добавить" };
            addButton.Click += (s, e) => AddProcess(_processCombo.Text);
            _exclusionsList = new ListBox
            {
                Location = new Point(12, 58),
                Size = new Size(380, 134),
                IntegralHeight = false
            };
            foreach (string exe in current.Exclusions) _exclusionsList.Items.Add(exe);
            var browseButton = new Button { Location = new Point(400, 58), Size = new Size(74, 28), Text = "Обзор…" };
            browseButton.Click += OnBrowseClick;
            var removeButton = new Button { Location = new Point(400, 92), Size = new Size(74, 28), Text = "Удалить" };
            removeButton.Click += (s, e) => { if (_exclusionsList.SelectedIndex >= 0) _exclusionsList.Items.RemoveAt(_exclusionsList.SelectedIndex); };
            exclusionsGroup.Controls.Add(_processCombo);
            exclusionsGroup.Controls.Add(addButton);
            exclusionsGroup.Controls.Add(_exclusionsList);
            exclusionsGroup.Controls.Add(browseButton);
            exclusionsGroup.Controls.Add(removeButton);

            _autostartBox = new CheckBox
            {
                AutoSize = true,
                Location = new Point(16, 364),
                Text = "Запускать при входе в Windows (без окна, значок в трее)",
                Checked = autostartEnabled
            };

            var saveButton = new Button { Location = new Point(318, 398), Size = new Size(94, 28), Text = "Сохранить" };
            saveButton.Click += OnSaveClick;
            var cancelButton = new Button { Location = new Point(418, 398), Size = new Size(86, 28), Text = "Отмена", DialogResult = DialogResult.Cancel };
            // The form is shown modeless (Show), so setting DialogResult alone does not close it.
            cancelButton.Click += (s, e) => Close();
            AcceptButton = saveButton;
            CancelButton = cancelButton;

            Controls.Add(_enabledBox);
            Controls.Add(hotkeyGroup);
            Controls.Add(exclusionsGroup);
            Controls.Add(_autostartBox);
            Controls.Add(saveButton);
            Controls.Add(cancelButton);

            Deactivate += (s, e) => { if (_capturing) EndCapture(false); };
            LoadRunningProcesses();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (_capturing)
            {
                Keys keyCode = keyData & Keys.KeyCode;
                if (keyCode == Keys.Escape)
                {
                    EndCapture(false);
                    return true;
                }
                if (IsPureModifier(keyCode)) return true;

                HotkeyModifiers modifiers = HotkeyModifiers.None;
                if ((keyData & Keys.Control) == Keys.Control) modifiers |= HotkeyModifiers.Control;
                if ((keyData & Keys.Alt) == Keys.Alt) modifiers |= HotkeyModifiers.Alt;
                if ((keyData & Keys.Shift) == Keys.Shift) modifiers |= HotkeyModifiers.Shift;
                if ((NativeMethods.GetAsyncKeyState(NativeMethods.VK_LWIN) & 0x8000) != 0 ||
                    (NativeMethods.GetAsyncKeyState(NativeMethods.VK_RWIN) & 0x8000) != 0)
                    modifiers |= HotkeyModifiers.Win;

                var candidate = new Hotkey(modifiers, (int)keyCode);
                if (candidate.IsValid)
                {
                    _hotkey = candidate;
                    EndCapture(true);
                }
                else
                {
                    _captureHint.Text = "Нужно сочетание с Ctrl, Alt, Shift или Win.";
                }
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private static bool IsPureModifier(Keys key)
        {
            return key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu ||
                   key == Keys.LWin || key == Keys.RWin || key == Keys.LControlKey ||
                   key == Keys.RControlKey || key == Keys.LShiftKey || key == Keys.RShiftKey ||
                   key == Keys.LMenu || key == Keys.RMenu;
        }

        private void OnCaptureButtonClick(object sender, EventArgs e)
        {
            if (_capturing) EndCapture(false);
            else StartCapture();
        }

        private void StartCapture()
        {
            _capturing = true;
            _captureButton.Text = "Отмена";
            _hotkeyBox.Text = "Нажмите клавиши…";
            _captureHint.Text = "Нажмите новое сочетание клавиш (Esc — отмена).";
        }

        private void EndCapture(bool applied)
        {
            _capturing = false;
            _captureButton.Text = "Изменить…";
            _hotkeyBox.Text = _hotkey.ToString();
            _captureHint.Text = applied ? "Новое сочетание: " + _hotkey : CaptureHintDefault;
        }

        private void LoadRunningProcesses()
        {
            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            Process[] processes;
            try
            {
                processes = Process.GetProcesses();
            }
            catch
            {
                return;
            }
            foreach (Process process in processes)
            {
                try
                {
                    string name = process.ProcessName;
                    if (string.IsNullOrEmpty(name)) continue;
                    if (name.Equals("System", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Idle", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Registry", StringComparison.OrdinalIgnoreCase))
                        continue;
                    names.Add(name + ".exe");
                }
                catch
                {
                    // Some system processes refuse access to their name.
                }
                finally
                {
                    process.Dispose();
                }
            }
            _processCombo.Items.Clear();
            foreach (string name in names) _processCombo.Items.Add(name);
        }

        private void OnProcessComboKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.Handled = true;
            e.SuppressKeyPress = true;
            AddProcess(_processCombo.Text);
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Title = "Выберите программу";
                dialog.Filter = "Программы (*.exe)|*.exe";
                dialog.CheckFileExists = true;
                if (dialog.ShowDialog(this) == DialogResult.OK) AddProcess(dialog.FileName);
            }
        }

        private void AddProcess(string rawName)
        {
            string normalized = Settings.NormalizeExeName(rawName);
            if (normalized.Length == 0) return;
            foreach (object item in _exclusionsList.Items)
            {
                if (string.Equals(item.ToString(), normalized, StringComparison.OrdinalIgnoreCase))
                {
                    _processCombo.Text = string.Empty;
                    return;
                }
            }
            _exclusionsList.Items.Add(normalized);
            _exclusionsList.TopIndex = _exclusionsList.Items.Count - 1;
            _processCombo.Text = string.Empty;
        }

        private void OnSaveClick(object sender, EventArgs e)
        {
            if (_capturing) EndCapture(false);
            if (!_hotkey.IsValid) return;

            var result = new Settings { Enabled = _enabledBox.Checked, Hotkey = _hotkey };
            foreach (object item in _exclusionsList.Items) result.AddExclusion(item.ToString());
            ResultSettings = result;
            ResultAutostart = _autostartBox.Checked;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
