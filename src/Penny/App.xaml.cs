using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace Penny
{
    public partial class App : Application
    {
        private const string MutexName = "Penny.SingleInstance.6F1C2B7E";
        private const string ShowEventName = "Penny.ShowToolbar.6F1C2B7E";

        private Mutex _mutex;
        private EventWaitHandle _showEvent;
        private PennyController _controller;

        public static string DataFolder
        {
            get
            {
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Penny");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            _mutex = new Mutex(true, MutexName, out bool isFirst);
            if (!isFirst)
            {
                // Penny is already running: ask it to show its toolbar, then quit.
                try
                {
                    using var ev = EventWaitHandle.OpenExisting(ShowEventName);
                    ev.Set();
                }
                catch { }
                Shutdown();
                return;
            }

            DispatcherUnhandledException += OnDispatcherUnhandledException;
            AppDomain.CurrentDomain.UnhandledException += (s, a) => LogCrash(a.ExceptionObject as Exception);
            TaskScheduler.UnobservedTaskException += (s, a) => { LogCrash(a.Exception); a.SetObserved(); };

            bool launchedAtLogin = Array.Exists(e.Args, a => a.Equals("--startup", StringComparison.OrdinalIgnoreCase));

            _controller = new PennyController();
            _controller.Start(launchedAtLogin);

            _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
            var listener = new Thread(() =>
            {
                while (true)
                {
                    try
                    {
                        _showEvent.WaitOne();
                        Dispatcher.BeginInvoke(new Action(() => _controller?.ShowToolbarFromOutside()));
                    }
                    catch { return; }
                }
            }) { IsBackground = true, Name = "Penny single-instance listener" };
            listener.Start();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            try { _controller?.Dispose(); } catch { }
            try { _mutex?.ReleaseMutex(); } catch { }
            base.OnExit(e);
        }

        private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            LogCrash(e.Exception);
            e.Handled = true;
            MessageBox.Show(
                "Penny ran into a problem and recovered:\n\n" + e.Exception.Message +
                "\n\nDetails were written to " + Path.Combine(DataFolder, "penny-errors.log"),
                "Penny", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        public static void LogCrash(Exception ex)
        {
            if (ex == null) return;
            try
            {
                File.AppendAllText(Path.Combine(DataFolder, "penny-errors.log"),
                    $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}\r\n\r\n");
            }
            catch { }
        }
    }
}
