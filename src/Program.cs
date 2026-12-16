using System;
using System.IO;
using System.Windows;
using System.Windows.Threading;

namespace LegionModeControl
{
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            string exportIconPath = GetArgValue(args, "--export-icon");
            if (!string.IsNullOrEmpty(exportIconPath))
            {
                try
                {
                    AppIconFactory.SaveIcoFile(exportIconPath);
                    return 0;
                }
                catch (Exception ex)
                {
                    AppLogger.Error("export-icon", ex);
                    return 1;
                }
            }

#if UI_PREVIEW
            return RunPreview(args);
#else
            AppLogger.Trace("Main enter");

            SingleInstanceGuard guard = new SingleInstanceGuard();
            if (!guard.IsPrimaryInstance)
            {
                AppLogger.Trace("secondary instance signaling wakeup");
                guard.SignalExistingInstance();
                guard.Dispose();
                return 0;
            }

            AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
            {
                AppLogger.Error("AppDomain unhandled", e.ExceptionObject as Exception);
            };

            try
            {
                Application app = new Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                app.DispatcherUnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e)
                {
                    AppLogger.Error("Dispatcher unhandled", e.Exception);
                    MessageBox.Show(
                        "界面发生异常：" + LegionWmiClient.UnwrapError(e.Exception),
                        "Legion 性能控制",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    e.Handled = true;
                };

                AppSettings settings = AppSettings.Load();
                MainWindow window = new MainWindow(settings, false);
                app.MainWindow = window;

                guard.StartListening(delegate()
                {
                    app.Dispatcher.BeginInvoke((Action)delegate()
                    {
                        window.ShowFromWakeup();
                    });
                });

#if GUI_SMOKE
                string smokeLog = GetArgValue(args, "--smoke-log");
                if (!string.IsNullOrEmpty(smokeLog))
                {
                    window.StartSmokeTest(smokeLog);
                }
#endif

                AppLogger.Trace("showing main window");
                window.Show();
                int exitCode = app.Run();
                AppLogger.Trace("message loop exit");
                guard.Dispose();
                return exitCode;
            }
            catch (Exception ex)
            {
                AppLogger.Error("Main startup", ex);
                MessageBox.Show(
                    "启动失败：" + LegionWmiClient.UnwrapError(ex),
                    "Legion 性能控制",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                guard.Dispose();
                return 1;
            }
#endif
        }

#if UI_PREVIEW
        private static int RunPreview(string[] args)
        {
            string stateName = GetArgValue(args, "--preview-state") ?? "extreme";
            string themeArg = GetArgValue(args, "--theme") ?? "dark";
            string screenshotPath = GetArgValue(args, "--screenshot");

            ThemePreference pref = ThemePreference.Dark;
            if (string.Equals(themeArg, "light", StringComparison.OrdinalIgnoreCase)) pref = ThemePreference.Light;
            else if (string.Equals(themeArg, "auto", StringComparison.OrdinalIgnoreCase)) pref = ThemePreference.Auto;

            Application app = new Application();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            ThemePalette palette = ThemeEngine.ResolvePalette(pref);

            if (string.Equals(stateName, "osd", StringComparison.OrdinalIgnoreCase))
            {
                OsdWindow osd = new OsdWindow();
                osd.ApplyContent(224, "硬件快捷键切换", "Fn+Q · 满血性能", palette);

                if (!string.IsNullOrEmpty(screenshotPath))
                {
                    osd.PreviewRoot.Effect = null;
                    osd.Left = -32000;
                    osd.Top = -32000;
                    osd.Opacity = 1.0;
                    osd.Show();
                    osd.UpdateLayout();
                    double w = osd.PreviewRoot.ActualWidth;
                    double h = osd.PreviewRoot.ActualHeight;
                    MainWindow.RenderPreviewElementToPng(osd.PreviewRoot, w, h, palette, true, screenshotPath);
                    osd.Close();
                    return 0;
                }

                osd.ShowMode(224, "硬件快捷键切换", "Fn+Q · 满血性能", palette);
                return app.Run();
            }

            AppSettings previewSettings = new AppSettings();
            previewSettings.ThemeMode = pref;
            MainWindow win = new MainWindow(previewSettings, true);
            win.ApplyPreviewScenario(stateName, pref);

            if (!string.IsNullOrEmpty(screenshotPath))
            {
                win.WindowStartupLocation = WindowStartupLocation.Manual;
                win.ShowInTaskbar = false;
                win.Left = -32000;
                win.Top = -32000;
                win.Show();
                win.UpdateLayout();

                FrameworkElement root = win.Content as FrameworkElement;
                double w = root.ActualWidth > 0 ? root.ActualWidth : win.Width;
                double h = root.ActualHeight > 0 ? root.ActualHeight : root.DesiredSize.Height;
                MainWindow.RenderPreviewElementToPng(root, w, h, palette, false, screenshotPath);
                win.Close();
                return 0;
            }

            win.Closed += delegate(object s, EventArgs e) { app.Shutdown(0); };
            win.Show();
            return app.Run();
        }
#endif

        private static string GetArgValue(string[] args, string flag)
        {
            if (args == null || args.Length == 0) return null;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], flag, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }
    }
}
