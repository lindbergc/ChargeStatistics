using Microsoft.Web.WebView2.Core;
using System.Windows;
using System.IO;
using System.Net.Http;
using System.Windows.Media;

namespace ChargerStatistics.Desktop
{
    public partial class DashboardWindow : Window
    {
        private readonly ApiManager _apiManager;

        private enum RefreshState
        {
            Info,
            Success,
            Failure
        }

        private void SetRefreshInfo(string message, RefreshState state = RefreshState.Info)
        {
            RefreshInfoText.Text = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} - {message}";
            RefreshInfoText.Foreground = state switch
            {
                RefreshState.Success => new SolidColorBrush(Color.FromRgb(76, 175, 80)),
                RefreshState.Failure => new SolidColorBrush(Color.FromRgb(244, 67, 54)),
                _ => new SolidColorBrush(Color.FromRgb(208, 208, 208))
            };
        }

        public DashboardWindow(ApiManager apiManager)
        {
            InitializeComponent();
            _apiManager = apiManager;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            var workArea = SystemParameters.WorkArea;
            const double safeMargin = 16d;

            var maxWidth = Math.Max(MinWidth, workArea.Width - (safeMargin * 2));
            var maxHeight = Math.Max(MinHeight, workArea.Height - (safeMargin * 2));

            // Use an adaptive default size so dashboard columns fit without forcing near full-screen.
            var targetWidth = Math.Clamp(workArea.Width * 0.82, MinWidth, 1600d);
            var targetHeight = Math.Clamp(workArea.Height * 0.88, MinHeight, 1200d);

            Width = Math.Min(targetWidth, maxWidth);
            Height = Math.Min(targetHeight, maxHeight);

            Left = Math.Max(workArea.Left + safeMargin, workArea.Left + ((workArea.Width - Width) / 2));
            Top = Math.Max(workArea.Top + safeMargin, workArea.Top + ((workArea.Height - Height) / 2));
        }

        private async void WebView_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                StatusMessage.Text = "Initializing browser...";
                SetRefreshInfo("Dashboard loading", RefreshState.Info);

                var userDataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "ChargerStatistics", "WebView2"
                );
                var environment = await CoreWebView2Environment.CreateAsync(null, userDataFolder);
                await WebView.EnsureCoreWebView2Async(environment);

                StatusMessage.Text = "Loading dashboard...";
                WebView.CoreWebView2.Navigate("http://localhost:5293");
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                SetRefreshInfo("Dashboard load failed", RefreshState.Failure);
                MessageBox.Show($"Failed to initialize dashboard:\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Close();
            }
        }

        private void WebView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            LoadingOverlay.Visibility = Visibility.Collapsed;
            SetRefreshInfo("Dashboard ready", RefreshState.Success);
        }

        private async void ResetAndRefreshButton_Click(object sender, RoutedEventArgs e)
        {
            var confirm = MessageBox.Show(
                "This will clear the local database and fetch all data again. Continue?",
                "Confirm reset",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirm != MessageBoxResult.Yes)
            {
                return;
            }

            try
            {
                ResetAndRefreshButton.IsEnabled = false;
                LoadingOverlay.Visibility = Visibility.Visible;
                StatusMessage.Text = "Clearing database and re-syncing...";
                SetRefreshInfo("Reset and sync in progress", RefreshState.Info);

                using var client = new HttpClient { BaseAddress = new Uri("http://localhost:5139/") };
                using var response = await client.PostAsync("api/installations/reset-and-sync", null);
                response.EnsureSuccessStatusCode();

                StatusMessage.Text = "Reloading dashboard...";
                SetRefreshInfo("Reset and sync completed", RefreshState.Success);
                WebView.CoreWebView2?.Reload();
            }
            catch (Exception ex)
            {
                LoadingOverlay.Visibility = Visibility.Collapsed;
                SetRefreshInfo("Reset and sync failed", RefreshState.Failure);
                MessageBox.Show($"Failed to reset and refresh:\n{ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                ResetAndRefreshButton.IsEnabled = true;
            }
        }

        private void Window_Closed(object sender, System.EventArgs e)
        {
            _apiManager.Stop();
        }
    }
}
