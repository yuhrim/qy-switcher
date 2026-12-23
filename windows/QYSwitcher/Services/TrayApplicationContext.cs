using System;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using QYSwitcher.Core;
using QYSwitcher.UI;

namespace QYSwitcher.Services
{
    internal sealed class TrayApplicationContext : ApplicationContext
    {
        private readonly string _settingsPath;
        private readonly Settings _settings;
        private readonly NotifyIcon _tray;
        private readonly Icon _trayIcon;
        private readonly ContextMenuStrip _menu;
        private readonly ToolStripMenuItem _enabledItem;
        private readonly ToolStripMenuItem _autostartItem;
        private readonly Control _invoker;
        private readonly KeyboardHookService _hooks;
        private readonly EventWaitHandle _showEvent;
        private readonly Thread _showThread;
        private bool _disposed;
        private SettingsForm _form;

        public string StartupError { get; private set; }

        public TrayApplicationContext()
        {
            _settingsPath = Settings.DefaultPath;
            try
            {
                _settings = Settings.Load(_settingsPath);
            }
            catch
            {
                _settings = new Settings();
            }

            _invoker = new Control();
            IntPtr unused = _invoker.Handle; // creates the handle on the UI thread so BeginInvoke works

            string ownExe = Settings.NormalizeExeName(Application.ExecutablePath);

            _enabledItem = new ToolStripMenuItem("Включено")
            {
                Checked = _settings.Enabled,
                CheckOnClick = true
            };
            _enabledItem.Click += OnToggleEnabled;

            _autostartItem = new ToolStripMenuItem("Запускать при входе в Windows")
            {
                Checked = Autostart.IsEnabled(),
                CheckOnClick = true
            };
            _autostartItem.Click += OnToggleAutostart;

            var settingsItem = new ToolStripMenuItem("Настройки…");
            settingsItem.Font = new Font(settingsItem.Font, FontStyle.Bold);
            settingsItem.Click += (s, e) => ShowSettings();

            var exitItem = new ToolStripMenuItem("Выход");
            exitItem.Click += (s, e) => ExitApp();

            _menu = new ContextMenuStrip();
            _menu.Items.Add(settingsItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_enabledItem);
            _menu.Items.Add(_autostartItem);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(exitItem);

            _trayIcon = LoadTrayIcon();
            _tray = new NotifyIcon
            {
                Icon = _trayIcon,
                ContextMenuStrip = _menu,
                Visible = true,
                Text = BuildTooltip()
            };
            _tray.DoubleClick += (s, e) => ShowSettings();

            _hooks = new KeyboardHookService(
                () => _settings,
                action =>
                {
                    if (!_invoker.IsDisposed) _invoker.BeginInvoke(action);
                },
                ownExe);
            string error;
            if (!_hooks.Install(out error)) StartupError = error;

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\QYSwitcher.ShowSettings");
            _showThread = new Thread(ShowEventLoop) { IsBackground = true, Name = "QYSwitcher.ShowSettings" };
            _showThread.Start();
        }

        private static Icon LoadTrayIcon()
        {
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null) return icon;
            }
            catch
            {
                // Fall back to a stock icon if the executable icon cannot be read.
            }
            return SystemIcons.Application;
        }

        private string BuildTooltip()
        {
            return "Q-Й — переключатель раскладки (" + _settings.Hotkey + ")";
        }

        private void UpdateTooltip()
        {
            _tray.Text = BuildTooltip();
        }

        private void ShowEventLoop()
        {
            while (true)
            {
                try
                {
                    if (!_showEvent.WaitOne(500))
                    {
                        if (_disposed) return;
                        continue;
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                if (_disposed) return;
                try
                {
                    _invoker.BeginInvoke((Action)ShowSettings);
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (InvalidOperationException)
                {
                    return;
                }
            }
        }

        private void ShowSettings()
        {
            if (_disposed) return;
            if (_form != null && !_form.IsDisposed)
            {
                _form.Activate();
                return;
            }

            var form = new SettingsForm(_settings, Autostart.IsEnabled());
            form.FormClosed += (s, e) =>
            {
                if (ReferenceEquals(_form, form)) _form = null;
                if (!_disposed && form.DialogResult == DialogResult.OK && form.ResultSettings != null)
                    ApplySettings(form.ResultSettings, form.ResultAutostart);
            };
            _form = form;
            form.Show();
            form.Activate();
        }

        private void ApplySettings(Settings updated, bool autostart)
        {
            _settings.Enabled = updated.Enabled;
            _settings.Hotkey = updated.Hotkey;
            _settings.Exclusions.Clear();
            foreach (string exe in updated.Exclusions) _settings.AddExclusion(exe);
            _hooks.ResetTracker();
            SaveSettings();

            try
            {
                if (Autostart.IsEnabled() != autostart) Autostart.Set(autostart);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось изменить автозапуск: " + ex.Message, "Q-Й",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            SyncMenuChecks();
            UpdateTooltip();
        }

        private void SyncMenuChecks()
        {
            _enabledItem.Checked = _settings.Enabled;
            bool autostart;
            try
            {
                autostart = Autostart.IsEnabled();
            }
            catch
            {
                autostart = _autostartItem.Checked;
            }
            _autostartItem.Checked = autostart;
        }

        private void SaveSettings()
        {
            try
            {
                _settings.Save(_settingsPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось сохранить настройки: " + ex.Message, "Q-Й",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnToggleEnabled(object sender, EventArgs e)
        {
            _settings.Enabled = _enabledItem.Checked;
            _hooks.ResetTracker();
            SaveSettings();
            UpdateTooltip();
        }

        private void OnToggleAutostart(object sender, EventArgs e)
        {
            bool want = _autostartItem.Checked;
            try
            {
                Autostart.Set(want);
            }
            catch (Exception ex)
            {
                _autostartItem.Checked = !want;
                MessageBox.Show("Не удалось изменить автозапуск: " + ex.Message, "Q-Й",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void ExitApp()
        {
            if (_disposed) return;
            _tray.Visible = false;
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_disposed)
            {
                _disposed = true;
                if (_form != null && !_form.IsDisposed) _form.Close();
                _hooks.Dispose();
                try { _showEvent.Set(); } catch (ObjectDisposedException) { }
                _showEvent.Dispose();
                _tray.Visible = false;
                _tray.Dispose();
                _menu.Dispose();
                if (!ReferenceEquals(_trayIcon, SystemIcons.Application)) _trayIcon.Dispose();
                _invoker.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
