# Charger Statistics Desktop Application

A Windows desktop application that provides an integrated launcher and dashboard for monitoring charger statistics with real-time Zaptec API integration.

## Features

- **Modern Dark UI**: Clean, professional interface with dark theme
- **Flexible Connection Modes**:
  - **Real Zaptec Mode**: Connect to your actual Zaptec installation with live data
  - **Mock/Demo Mode**: Use sample data without credentials
- **Automatic API Backend**: The app automatically starts and manages the backend API
- **Embedded Dashboard**: Web dashboard integrated directly into the desktop app via WebView2
- **Credential Security**: 
  - Non-sensitive settings (username, installation ID) saved between sessions
  - Password requested each time (never saved to disk)
- **Settings Persistence**: Configuration saved to `%APPDATA%\ChargerStatistics\settings.json`

## Getting Started

### Option 1: Run in Mock Mode (Easiest - No Credentials)

1. Run the desktop application:
   ```powershell
   dotnet run --project src/ChargerStatistics.Desktop/ChargerStatistics.Desktop.csproj
   ```

2. In the configuration window:
   - Select **"Mock/Demo Mode"**
   - Click **"Start Dashboard"**

3. The dashboard will open with sample data

### Option 2: Run with Real Zaptec Connection

1. Gather your Zaptec credentials:
   - Email address (Zaptec account)
   - Password
   - Installation ID (from Zaptec portal)

2. Run the desktop application:
   ```powershell
   dotnet run --project src/ChargerStatistics.Desktop/ChargerStatistics.Desktop.csproj
   ```

3. In the configuration window:
   - Keep **"Real Zaptec Connection"** selected (default)
   - Enter your **Email address**
   - Enter your **Installation ID**
   - Enter your **Password** (only requested, never stored)
   - Click **"Start Dashboard"**

4. The app will:
   - Start the API backend in the background
   - Sync your real installation data from Zaptec
   - Display the dashboard with your charger data

## How It Works

### Architecture

```
┌─────────────────────────────────┐
│  Desktop App (WPF)              │
│  - Configuration UI             │
│  - API Manager                  │
│  - WebView2 Browser             │
└──────────┬──────────────────────┘
           │
           ├─ Launches → API Backend (dotnet process)
           │              - Zaptec OAuth
           │              - Data sync
           │              - REST endpoints
           │
           └─ Embeds → Web Dashboard (WebView2)
                        - Data visualization
                        - Browser-based UI
```

### Data Flow

1. **User configures credentials** in Desktop UI
2. **API Manager starts** the .NET API backend process with environment variables
3. **API connects to Zaptec** using provided credentials (password flow OAuth)
4. **Data is synced** and stored in local SQLite database
5. **Web dashboard opens** in embedded WebView2, connects to API on `https://localhost:7193`
6. **Live charger data** displayed in the web UI

## Technical Details

### Configuration

Settings are stored in: `%APPDATA%\ChargerStatistics\settings.json`

```json
{
  "Username": "your.email@example.com",
  "InstallationId": "YOUR-INSTALLATION-ID",
  "UseMock": false,
  "BaseUrl": "https://api.zaptec.com",
  "TokenUrl": "https://api.zaptec.com/oauth/token"
}
```

### Ports

- **API**: `https://localhost:7193` (backend REST API)
- **Web**: `https://localhost:7071` (embedded web dashboard)

### Components

| Component | Purpose |
|-----------|---------|
| `MainWindow.xaml` | Configuration/Login dialog |
| `DashboardWindow.xaml` | Main window with embedded WebView2 |
| `ApiManager.cs` | Manages starting/stopping API process |
| `AppSettings.cs` | Persists non-sensitive configuration |
| `App.xaml` | Dark theme styling & resource definitions |

## Security Notes

- **Passwords are never stored** - only requested at startup
- **Username and Installation ID saved locally** for convenience
- **Environment variables are used** to pass secure data to the API process
- **Settings file contains no secrets** - stored in `%APPDATA%` with normal file permissions

## Troubleshooting

### "localhost refused to connect"
- The API didn't start successfully
- Check that ports 7193 and 7071 are available
- Verify .NET 10 is installed: `dotnet --version`

### "Missing username and/or password"
- Real Zaptec mode requires valid credentials
- Try Mock mode first to confirm the app runs

### "Failed to initialize dashboard"
- WebView2 runtime may not be installed
- Download from: https://developer.microsoft.com/en-us/microsoft-edge/webview2/

## Next Steps

After the dashboard opens:
1. Navigate to the **Dashboard** view to see charger statistics
2. Check **Trends** for historical consumption data
3. Export data as **Excel** if needed
4. Adjust settings by restarting the application

---

For more information about the API or web dashboard, see the respective README files in:
- `src/ChargerStatistics.Api/README.md`
- `src/ChargerStatistics.Web/README.md`
