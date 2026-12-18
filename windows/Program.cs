using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace CctvTiler
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Win32.EnableDpiAwareness();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += delegate(object sender, ThreadExceptionEventArgs e)
            {
                MessageBox.Show(L.F("Error: %s", e.Exception.Message), L.T("CCTV Window Manager"),
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            };

            bool created;
            Mutex mutex = new Mutex(true, "Local\\CCTV-Tiler-Windows", out created);
            if (!created)
            {
                MessageBox.Show(L.T("CCTV Tiler is already running — look for its icon in the notification area."),
                    L.T("CCTV Window Manager"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            try
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                if (string.IsNullOrEmpty(appData))
                    appData = Environment.GetEnvironmentVariable("APPDATA") ?? "";
                string settingsPath = Path.Combine(Path.Combine(appData, "CCTV-Tiler"), "settings.json");
                Application.Run(new MainForm(settingsPath));
            }
            finally
            {
                try { mutex.ReleaseMutex(); }
                catch { }
                mutex.Close();
                GC.KeepAlive(mutex);
            }
            return 0;
        }
    }
}
