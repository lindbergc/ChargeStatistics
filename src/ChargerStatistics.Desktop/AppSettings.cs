using System.IO;
using System.Text.Json;

namespace ChargerStatistics.Desktop
{
    public class AppSettings
    {
        private static readonly string SettingsDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "ChargerStatistics"
        );
        private static readonly string SettingsFile = Path.Combine(SettingsDir, "settings.json");

        public string? Username { get; set; }
        public string? InstallationId { get; set; }
        public bool UseMock { get; set; } = false;
        public string BaseUrl { get; set; } = "https://api.zaptec.com";
        public string TokenUrl { get; set; } = "https://api.zaptec.com/oauth/token";

        public static AppSettings Load()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    var json = File.ReadAllText(SettingsFile);
                    return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
                }
            }
            catch
            {
                // If loading fails, start fresh
            }
            return new AppSettings();
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(SettingsDir);
                var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(SettingsFile, json);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"Failed to save settings: {ex.Message}", "Error", 
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }
    }
}
