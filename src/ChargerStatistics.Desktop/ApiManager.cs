using System.Diagnostics;
using System.IO;
using System.Net.Http;

namespace ChargerStatistics.Desktop
{
    public class ApiManager
    {
        private Process? _apiProcess;
        private Process? _webProcess;
        private readonly string _logFilePath;
        private readonly string _dataDir;
        private readonly bool _isInstalled;
        private readonly string _appDir;
        private readonly string? _apiProjectPath;
        private readonly string? _webProjectPath;

        public ApiManager()
        {
            _appDir = AppDomain.CurrentDomain.BaseDirectory;
            _logFilePath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ChargerStatistics",
                "logs");
            _dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "ChargerStatistics",
                "data");
            Directory.CreateDirectory(_logFilePath);
            Directory.CreateDirectory(_dataDir);

            _apiProjectPath = FindProjectDirectory("ChargerStatistics.Api");
            _webProjectPath = FindProjectDirectory("ChargerStatistics.Web");

            // Treat as installed only when we cannot resolve development project directories.
            _isInstalled = string.IsNullOrWhiteSpace(_apiProjectPath) || string.IsNullOrWhiteSpace(_webProjectPath);

            LogMessage($"App started. Installation mode: {(_isInstalled ? "Installed" : "Development")}. App dir: {_appDir}. ApiProjectPath: {_apiProjectPath ?? "<none>"}. WebProjectPath: {_webProjectPath ?? "<none>"}");
        }

        private string? FindProjectDirectory(string projectName)
        {
            var current = new DirectoryInfo(_appDir);

            // Walk upwards and try to locate src/<projectName>
            for (int i = 0; i < 10 && current is not null; i++)
            {
                var candidate = Path.Combine(current.FullName, "src", projectName);
                var csproj = Path.Combine(candidate, $"{projectName}.csproj");
                if (Directory.Exists(candidate) && File.Exists(csproj))
                {
                    return candidate;
                }

                current = current.Parent;
            }

            return null;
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

        public async Task StartAsync(string username, string password, string installationId, bool useMock, Action<string>? statusCallback = null)
        {
            void Status(string msg)
            {
                LogMessage(msg);
                statusCallback?.Invoke(msg);
            }

            try
            {
                Status("Stopping previous services...");
                Stop();
                KillByName("ChargerStatistics.Api");
                KillByName("ChargerStatistics.Web");

                if (_isInstalled)
                {
                    var dbPath = Path.Combine(_dataDir, "chargerstatistics.db");

                    Status("Starting API backend (installed mode)...");
                    _apiProcess = StartInstalledProcess("ChargerStatistics.Api.dll", new Dictionary<string, string>
                    {
                        ["ASPNETCORE_URLS"] = "http://localhost:5139",
                        ["ConnectionStrings__Default"] = $"Data Source={dbPath}",
                        ["Zaptec__UseMock"] = useMock.ToString().ToLower(),
                        ["Zaptec__Username"] = username ?? "",
                        ["Zaptec__Password"] = password ?? "",
                        ["Zaptec__InstallationId"] = installationId ?? "",
                        ["Zaptec__Scope"] = "openid"
                    });

                    Status("Starting web server (installed mode)...");
                    _webProcess = StartInstalledProcess("ChargerStatistics.Web.dll", new Dictionary<string, string>
                    {
                        ["ASPNETCORE_URLS"] = "http://localhost:5293"
                    });
                }
                else
                {
                    Status("Starting API backend (dev mode)...");
                    _apiProcess = StartDevProcess(_apiProjectPath!, new Dictionary<string, string>
                    {
                        ["ASPNETCORE_URLS"] = "http://localhost:5139",
                        ["Zaptec__UseMock"] = useMock.ToString().ToLower(),
                        ["Zaptec__Username"] = username ?? "",
                        ["Zaptec__Password"] = password ?? "",
                        ["Zaptec__InstallationId"] = installationId ?? "",
                        ["Zaptec__Scope"] = "openid"
                    });

                    Status("Starting web server (dev mode)...");
                    _webProcess = StartDevProcess(_webProjectPath!, new Dictionary<string, string>
                    {
                        ["ASPNETCORE_URLS"] = "http://localhost:5293"
                    });
                }

                // Wait up to 60s for both API and Web to be reachable
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
                var startTime = DateTime.UtcNow;
                bool apiReady = false, webReady = false;

                while (!cts.Token.IsCancellationRequested && (!apiReady || !webReady))
                {
                    if (_apiProcess?.HasExited is true)
                    {
                        var exitCode = _apiProcess.ExitCode;
                        Status($"ERROR: API process exited with code {exitCode}");
                        throw new InvalidOperationException($"API process exited during startup (code {exitCode}). Check {_logFilePath} for details.");
                    }

                    if (_webProcess?.HasExited is true)
                    {
                        var exitCode = _webProcess.ExitCode;
                        Status($"ERROR: Web process exited with code {exitCode}");
                        throw new InvalidOperationException($"Web process exited during startup (code {exitCode}). Check {_logFilePath} for details.");
                    }

                    var elapsed = (int)(DateTime.UtcNow - startTime).TotalSeconds;
                    var waiting = new List<string>();
                    if (!apiReady) waiting.Add("API");
                    if (!webReady) waiting.Add("Web");
                    Status($"Waiting for {string.Join(" & ", waiting)}... ({elapsed}s)");

                    using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
                    if (!apiReady)
                    {
                        try { var r = await client.GetAsync("http://localhost:5139/health", cts.Token); apiReady = r.IsSuccessStatusCode; } catch { }
                        // Also accept any response from API (even 404 means it's up)
                        if (!apiReady) { try { await client.GetAsync("http://localhost:5139", cts.Token); apiReady = true; } catch { } }
                    }
                    if (!webReady)
                    {
                        try { var r = await client.GetAsync("http://localhost:5293", cts.Token); webReady = r.IsSuccessStatusCode || (int)r.StatusCode < 500; } catch { }
                    }

                    if (!apiReady || !webReady)
                        await Task.Delay(1000);
                }

                if (!apiReady || !webReady)
                {
                    Status("ERROR: Timed out waiting for services to start");
                    throw new TimeoutException($"Timed out waiting for API/Web startup. Check {_logFilePath} for details.");
                }

                Status("Services ready!");
                await Task.Delay(500);
            }
            catch (Exception ex)
            {
                LogMessage($"ERROR in StartAsync: {ex}");
                throw;
            }
        }

        private static void KillByName(string processName)
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch { }
            }
        }

        private Process StartInstalledProcess(string dllName, Dictionary<string, string> envVars)
        {
            // With PublishSingleFile=true the output is a .exe, not a .dll
            string exeName = Path.ChangeExtension(dllName, ".exe");
            string subDir = dllName.Contains("Api") ? "api" : "web";
            var exePath = Path.Combine(_appDir, subDir, exeName);

            // Fallback to direct directory
            if (!File.Exists(exePath))
            {
                exePath = Path.Combine(_appDir, exeName);
            }

            if (!File.Exists(exePath))
            {
                throw new InvalidOperationException($"Executable not found: {exePath}. Searched in: {Path.Combine(_appDir, subDir)} and {_appDir}");
            }

            var psi = new ProcessStartInfo
            {
                FileName = exePath,
                WorkingDirectory = Path.GetDirectoryName(exePath),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (var kv in envVars)
                psi.EnvironmentVariables[kv.Key] = kv.Value;

            LogMessage($"Starting process: {psi.FileName}");
            var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start process for {exeName}");

            CaptureProcessOutput(process, Path.GetFileNameWithoutExtension(exeName));
            return process;
        }

        private Process StartDevProcess(string projectPath, Dictionary<string, string> envVars)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"run --project \"{projectPath}\"",
                WorkingDirectory = Path.GetDirectoryName(projectPath),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            foreach (var kv in envVars)
                psi.EnvironmentVariables[kv.Key] = kv.Value;

            LogMessage($"Starting process: {psi.FileName} {psi.Arguments}");
            var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start process for {projectPath}");

            CaptureProcessOutput(process, Path.GetFileName(projectPath));
            return process;
        }

        private void CaptureProcessOutput(Process process, string processName)
        {
            _ = Task.Run(() =>
            {
                try
                {
                    var output = process.StandardOutput.ReadToEnd();
                    if (!string.IsNullOrWhiteSpace(output))
                    {
                        LogMessage($"[{processName} STDOUT]\n{output}");
                    }
                }
                catch { }
            });

            _ = Task.Run(() =>
            {
                try
                {
                    var errors = process.StandardError.ReadToEnd();
                    if (!string.IsNullOrWhiteSpace(errors))
                    {
                        LogMessage($"[{processName} STDERR]\n{errors}");
                    }
                }
                catch { }
            });
        }

        public void Stop()
        {
            try { if (_apiProcess?.HasExited is false) _apiProcess.Kill(entireProcessTree: true); } catch { }
            try { if (_webProcess?.HasExited is false) _webProcess.Kill(entireProcessTree: true); } catch { }
        }

        public bool IsRunning => _apiProcess?.HasExited is false;
    }
}
