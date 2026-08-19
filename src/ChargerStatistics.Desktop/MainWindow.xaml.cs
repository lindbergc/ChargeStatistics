using System.IO;
using System.Reflection;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ChargerStatistics.Desktop
{
    public partial class MainWindow : Window
    {
        private static readonly Brush DefaultInputBorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#007ACC"));
        private static readonly Brush ErrorInputBorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF6B6B"));

        private readonly AppSettings _settings;
        private readonly ApiManager _apiManager;
        private bool _isSyncingPassword;

        public MainWindow()
        {
            InitializeComponent();
            _settings = AppSettings.Load();
            _apiManager = new ApiManager();
            PasswordBox.PasswordChanged += PasswordBox_PasswordChanged;
            PasswordVisibleTextBox.TextChanged += PasswordVisibleTextBox_TextChanged;
            Loaded += MainWindow_Loaded;
            SetVersionLabel();
            LoadSettings();
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Activate();
            Focus();
        }

        private void SetVersionLabel()
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version;
            var versionText = version is null
                ? "unknown"
                : $"{version.Major}.{version.Minor}.{version.Build}";
            VersionTextBlock.Text = $"Version {versionText}";
        }

        private void LoadSettings()
        {
            UsernameTextBox.Text = _settings.Username ?? "";
            InstallationIdTextBox.Text = _settings.InstallationId ?? "";
            MockModeRadio.IsChecked = _settings.UseMock;
            RealModeRadio.IsChecked = !_settings.UseMock;
            UpdateRealConfigVisibility();
        }

        private void RealModeRadio_Checked(object sender, RoutedEventArgs e)
        {
            UpdateRealConfigVisibility();
        }

        private void MockModeRadio_Checked(object sender, RoutedEventArgs e)
        {
            UpdateRealConfigVisibility();
        }

        private void UpdateRealConfigVisibility()
        {
            if (RealConfigBorder == null || PasswordBox == null)
                return; // Controls not initialized yet

            bool isRealMode = RealModeRadio.IsChecked is true;
            RealConfigBorder.Visibility = isRealMode ? Visibility.Visible : Visibility.Collapsed;

            if (!isRealMode)
            {
                PasswordVisibilityToggle.IsChecked = false;
                PasswordBox.Clear();
                PasswordVisibleTextBox.Clear();
                ClearPasswordError();
            }
        }

        private void PasswordVisibilityToggle_Checked(object sender, RoutedEventArgs e)
        {
            PasswordVisibleTextBox.Visibility = Visibility.Visible;
            PasswordVisibleTextBox.Text = PasswordBox.Password;
            PasswordBox.Visibility = Visibility.Collapsed;
            PasswordVisibilityToggle.Content = "\uE70F";
        }

        private void PasswordVisibilityToggle_Unchecked(object sender, RoutedEventArgs e)
        {
            PasswordBox.Visibility = Visibility.Visible;
            PasswordBox.Password = PasswordVisibleTextBox.Text;
            PasswordVisibleTextBox.Visibility = Visibility.Collapsed;
            PasswordVisibilityToggle.Content = "\uE722";
        }

        private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_isSyncingPassword)
            {
                return;
            }

            _isSyncingPassword = true;
            PasswordVisibleTextBox.Text = PasswordBox.Password;
            _isSyncingPassword = false;
            ClearPasswordError();
        }

        private void PasswordVisibleTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isSyncingPassword)
            {
                return;
            }

            _isSyncingPassword = true;
            PasswordBox.Password = PasswordVisibleTextBox.Text;
            _isSyncingPassword = false;
            ClearPasswordError();
        }

        private void ShowPasswordError(string message)
        {
            PasswordBox.BorderBrush = ErrorInputBorderBrush;
            PasswordVisibleTextBox.BorderBrush = ErrorInputBorderBrush;
            PasswordErrorText.Text = message;
            PasswordErrorText.Visibility = Visibility.Visible;
        }

        private void ClearPasswordError()
        {
            PasswordBox.BorderBrush = DefaultInputBorderBrush;
            PasswordVisibleTextBox.BorderBrush = DefaultInputBorderBrush;
            PasswordErrorText.Text = "";
            PasswordErrorText.Visibility = Visibility.Collapsed;
        }

        private void ShakePasswordInput()
        {
            if (PasswordInputContainer.RenderTransform is not TranslateTransform transform)
            {
                return;
            }

            var animation = new DoubleAnimationUsingKeyFrames
            {
                Duration = TimeSpan.FromMilliseconds(320)
            };

            animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(0))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(-8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(40))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(8, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(90))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(-6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(140))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(6, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(190))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(-3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(240))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(3, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(280))));
            animation.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(320))));

            transform.BeginAnimation(TranslateTransform.XProperty, animation);
        }

        private string GetPassword()
        {
            return PasswordVisibilityToggle.IsChecked is true
                ? PasswordVisibleTextBox.Text
                : PasswordBox.Password;
        }

        private async void StartButton_Click(object sender, RoutedEventArgs e)
        {
            bool useMock = MockModeRadio.IsChecked is true;

            StartButton.IsEnabled = false;

            if (!useMock)
            {
                // Validate real mode inputs
                if (string.IsNullOrWhiteSpace(UsernameTextBox.Text))
                {
                    MessageBox.Show("Please enter your email address", "Missing Information",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    StartButton.IsEnabled = true;
                    return;
                }

                if (string.IsNullOrWhiteSpace(InstallationIdTextBox.Text))
                {
                    MessageBox.Show("Please enter your Installation ID", "Missing Information",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    StartButton.IsEnabled = true;
                    return;
                }

                if (string.IsNullOrWhiteSpace(GetPassword()))
                {
                    MessageBox.Show("Please enter your password", "Missing Information",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    StartButton.IsEnabled = true;
                    return;
                }
            }

            // Save settings (but not password)
            _settings.Username = UsernameTextBox.Text;
            _settings.InstallationId = InstallationIdTextBox.Text;
            _settings.UseMock = useMock;
            _settings.Save();

            try
            {
                StartButton.IsEnabled = false;
                ClearPasswordError();
                StatusMessage.Text = "Starting API...";

                await _apiManager.StartAsync(
                    UsernameTextBox.Text,
                    GetPassword(),
                    InstallationIdTextBox.Text,
                    useMock,
                    msg => Dispatcher.Invoke(() => StatusMessage.Text = msg)
                );

                StatusMessage.Text = "Opening dashboard...";

                // Open the dashboard window
                DashboardWindow dashboardWindow = new(_apiManager);
                Application.Current.MainWindow = dashboardWindow;
                dashboardWindow.Show();

                // Close this configuration window
                Close();
            }
            catch (Exception ex)
            {
                StatusMessage.Text = $"Error: {ex.Message}";
                StartButton.IsEnabled = true;

                if (IsInvalidCredentialsError(ex))
                {
                    ShowPasswordError("Invalid password. Please check and try again.");
                    ShakePasswordInput();
                    StatusMessage.Text = "Login failed. Please update your password and try again.";
                    PasswordBox.Clear();
                    PasswordVisibleTextBox.Clear();

                    if (PasswordVisibilityToggle.IsChecked is true)
                    {
                        PasswordVisibleTextBox.Focus();
                    }
                    else
                    {
                        PasswordBox.Focus();
                    }

                    return;
                }

                var logPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ChargerStatistics",
                    "logs");
                var errorMessage = $"Failed to start services. Error:\n\n{ex.Message}\n\nFor more details, check the logs at:\n{logPath}";
                MessageBox.Show(errorMessage, "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static bool IsInvalidCredentialsError(Exception ex)
        {
            var message = ex.ToString().ToLowerInvariant();

            var directMatch = message.Contains("invalid_grant")
                || message.Contains("invalid password")
                || message.Contains("invalid credentials")
                || message.Contains("unauthorized")
                || message.Contains("token request failed (401)")
                || message.Contains("token request failed (400)");

            if (directMatch)
            {
                return true;
            }

            // In dev mode the API process can crash after oauth/token 400, and the desktop only sees
            // "API process exited during startup". Detect that path via recent app logs.
            if (message.Contains("api process exited during startup") && HasRecentZaptecAuthFailure())
            {
                return true;
            }

            return false;
        }

        private static bool HasRecentZaptecAuthFailure()
        {
            try
            {
                var logDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ChargerStatistics",
                    "logs");

                if (!Directory.Exists(logDir))
                {
                    return false;
                }

                var latestLog = new DirectoryInfo(logDir)
                    .GetFiles("charger-stats-*.log")
                    .OrderByDescending(f => f.LastWriteTimeUtc)
                    .FirstOrDefault();

                if (latestLog is null)
                {
                    return false;
                }

                var tail = ReadLogTail(latestLog.FullName, 128 * 1024).ToLowerInvariant();

                var hasOauthTokenCall = tail.Contains("post https://api.zaptec.com/oauth/token");
                var hasOauthBadRequest = tail.Contains("response headers after") && tail.Contains("- 400");
                var hasProcessExit = tail.Contains("error: api process exited with code");

                return hasOauthTokenCall && hasOauthBadRequest && hasProcessExit;
            }
            catch
            {
                return false;
            }
        }

        private static string ReadLogTail(string path, int maxBytes)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var bytesToRead = (int)Math.Min(maxBytes, stream.Length);
            stream.Seek(-bytesToRead, SeekOrigin.End);

            var buffer = new byte[bytesToRead];
            _ = stream.Read(buffer, 0, bytesToRead);

            return Encoding.UTF8.GetString(buffer);
        }
    }
}
