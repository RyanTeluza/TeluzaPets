using System;
using System.IO;
using System.Threading;
using System.Windows;
using TeluzaPets.Core;

namespace TeluzaPets
{
    public partial class App : Application
    {
        private Mutex? _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            bool created;
            _mutex = new Mutex(true, @"Local\TeluzaPets.SingleInstance", out created);
            if (!created)
            {
                // Another copy is already running: let it be.
                _mutex.Dispose();
                _mutex = new Mutex(true, @"Local\TeluzaPets.SingleInstance", out created);
                if (!created)
                {
                    Shutdown();
                    return;
                }
            }

            DispatcherUnhandledException += (_, ex) =>
            {
                try
                {
                    Directory.CreateDirectory(SaveManager.Dir);
                    File.AppendAllText(Path.Combine(SaveManager.Dir, "error.log"),
                        DateTime.Now.ToString("s") + "  " + ex.Exception + Environment.NewLine);
                }
                catch { }
                ex.Handled = true;
            };

            GameData.EnsureLoaded();
            ModLoader.ApplyAll();


            var win = new MainWindow();
            MainWindow = win;
            win.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _mutex?.Dispose();
            base.OnExit(e);
        }
    }
}