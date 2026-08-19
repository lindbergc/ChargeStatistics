using System.IO;
using System.Windows;

namespace ChargerStatistics.Desktop
{
    public partial class App : Application
    {
        private string _logFilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ChargerStatistics",
            "logs");

        private void Application_Startup(object sender, StartupEventArgs e)
        {
            try
            {
                WriteTrace("Startup: enter");
                // Create logs directory if it doesn't exist
                Directory.CreateDirectory(_logFilePath);
                WriteTrace("Startup: log dir ensured");

                // Set up global exception handler
                AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
                this.DispatcherUnhandledException += App_DispatcherUnhandledException;
                WriteTrace("Startup: exception handlers registered");

                LogMessage("Application started");
                ShowMainWindowOrThrow();
            }
            catch (Exception ex)
            {
                WriteTrace($"Startup: exception {ex}");
                LogMessage($"STARTUP ERROR: {ex}");
                WriteFallbackStartupLog(ex);
                MessageBox.Show(
                    $"Desktop appen kunde inte starta inloggningsfönstret.\n\n{ex.Message}\n\nDetaljer har sparats i loggar.",
                    "Startup Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(-1);
            }
        }

        private void ShowMainWindowOrThrow()
        {
            WriteTrace("Startup: creating MainWindow");

            var win = new MainWindow();
            WriteTrace("Startup: MainWindow constructed");
            MainWindow = win;
            ShutdownMode = ShutdownMode.OnLastWindowClose;
            win.Topmost = true;
            win.Show();
            WriteTrace("Startup: MainWindow show called");
            win.Activate();
            win.Topmost = false;
            WriteTrace("Startup: MainWindow activated");
        }

        private void CurrentDomain_UnhandledException(object sender, System.UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            LogMessage($"FATAL ERROR: {ex?.ToString() ?? "Unknown error"}");
            MessageBox.Show(
                $"A fatal error occurred:\n\n{ex?.Message}\n\nPlease check the logs in:\n{_logFilePath}",
                "Fatal Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }

        private void App_DispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            LogMessage($"DISPATCHER ERROR: {e.Exception}");
            MessageBox.Show(
                $"An error occurred:\n\n{e.Exception.Message}\n\nPlease check the logs in:\n{_logFilePath}",
                "Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            e.Handled = true;
        }

        private void LogMessage(string message)
        {
            try
            {
                var logFile = Path.Combine(_logFilePath, $"charger-stats-{DateTime.Now:yyyy-MM-dd}.log");
                var logEntry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} - {message}{Environment.NewLine}";
                File.AppendAllText(logFile, logEntry);
            }
            catch
            {
                // Silently fail if logging doesn't work
            }
        }

        private static void WriteFallbackStartupLog(Exception ex)
        {
            try
            {
                var fallback = Path.Combine(Path.GetTempPath(), "chargerstatistics-desktop-startup.log");
                var entry = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} - {ex}{Environment.NewLine}";
                File.AppendAllText(fallback, entry);
            }
            catch
            {
                // Best-effort fallback logging
            }
        }

        private static void WriteTrace(string message)
        {
            try
            {
                var tracePath = Path.Combine(Path.GetTempPath(), "chargerstatistics-desktop-trace.log");
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} - {message}{Environment.NewLine}";
                File.AppendAllText(tracePath, line);
            }
            catch
            {
                // Ignore trace errors
            }
        }
    }
}
