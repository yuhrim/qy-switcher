using System;
using System.Threading;
using System.Windows.Forms;
using QYSwitcher.Services;

namespace QYSwitcher
{
    internal static class Program
    {
        private const string MutexName = @"Local\QYSwitcher.SingleInstance";
        private const string ShowEventName = @"Local\QYSwitcher.ShowSettings";

        [STAThread]
        private static void Main(string[] args)
        {
            bool autostart = args != null && Array.IndexOf(args, "--autostart") >= 0;

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    // A second manual launch brings up the settings of the running instance.
                    if (!autostart) SignalExistingInstance();
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using (var context = new TrayApplicationContext())
                {
                    if (context.StartupError != null)
                    {
                        MessageBox.Show(context.StartupError, "Q-Й", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }
                    Application.Run(context);
                }
                GC.KeepAlive(mutex);
            }
        }

        private static void SignalExistingInstance()
        {
            try
            {
                using (EventWaitHandle ev = EventWaitHandle.OpenExisting(ShowEventName))
                {
                    ev.Set();
                }
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // The first instance is not ready yet; nothing to show.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
