# Multiplatform Location Tracker App with .NET MAUI

**Course:** MSCS 533 — Graduate Software Engineering  
**Framework:** .NET 11 MAUI (`net11.0-android`, `net11.0-ios`, `net11.0-maccatalyst`, `net11.0-windows10.0.19041.0`)  
**Languages & Stack:** C#, XAML, `sqlite-net-pcl`, `Microsoft.Maui.Controls.Maps`, .NET MAUI Geolocation API

---

## Project Overview

LocationTracker is a cross-platform mobile application that collects foreground GPS location samples, persists them locally in a SQLite database (`locationtracker.db3`), and visualizes activity intensity as a native density-based geographical heat map on Google Maps (Android) and Apple Maps (iOS).

### Implemented Features
- Foreground location permission request (`Permissions.LocationWhenInUse`) and clear handling when denied.
- Periodic foreground GPS tracking at configurable intervals (default: 5 seconds) using `PeriodicTimer` and `CancellationToken`, guarded against simultaneous tracking loops.
- Single-tap **Current** location capture and map recentering, plus native current-location indicator (`IsShowingUser`).
- Local SQLite persistence of `Latitude`, `Longitude`, nullable `Accuracy`, and `TimestampUtc` via `sqlite-net-pcl`.
- Automatic restoration of saved location history and heat map overlays across application restarts.
- Confirmation-guarded **Clear** history action deleting all saved SQLite records and clearing map overlays.
- Safe shutdown of active tracking when the application enters the background (`Window.Stopped`).
- Graceful handling of disabled GPS, missing Google Maps API key placeholders, database exceptions, and unsupported Windows native map rendering.

---

## Architecture & Project Structure

The project follows MVVM separation of concerns with Microsoft Dependency Injection configured in `MauiProgram.cs`:

```text
LocationTracker/
├── Models/
│   ├── LocationRecord.cs            # SQLite entity (Id, Latitude, Longitude, Accuracy, TimestampUtc)
│   ├── HeatMapDensityLevel.cs       # Low / Medium / High density classification
│   └── HeatMapCell.cs               # Aggregated spatial cluster metadata for map circles
├── Services/
│   ├── DatabaseOperationException.cs
│   ├── IDatabaseService.cs
│   ├── DatabaseService.cs           # Thread-safe async sqlite-net-pcl persistence
│   ├── LocationAcquisitionStatus.cs
│   ├── LocationAcquisitionResult.cs
│   ├── ILocationTrackingService.cs
│   ├── LocationTrackingService.cs   # Foreground MAUI Geolocation + PeriodicTimer loop
│   ├── IHeatMapService.cs
│   ├── HeatMapService.cs            # Grid-based spatial clustering & normalization
│   ├── IMapConfigurationService.cs
│   ├── MapConfigurationService.cs   # Platform map check & Android API key placeholder check
│   ├── IDialogService.cs
│   └── DialogService.cs             # Native alert and confirmation dialog abstraction
├── ViewModels/
│   ├── BaseViewModel.cs
│   ├── AsyncCommand.cs
│   └── MainViewModel.cs             # Coordinates tracking, persistence, and heat map state
├── Views/
│   ├── MainView.xaml                # Purple header + full-screen map + compact floating controls
│   └── MainView.xaml.cs             # Incremental native MapElements circle synchronization
├── Platforms/
│   ├── Android/AndroidManifest.xml  # Foreground location permissions + ${MAPS_API_KEY} placeholder
│   └── iOS/Info.plist               # NSLocationWhenInUseUsageDescription for Apple Maps
├── tests/LocationTracker.Tests/     # xUnit tests for HeatMapService, DatabaseService, LocationRecord
├── LocalSecrets.props.template      # Template for local untracked API key configuration
├── MauiProgram.cs                   # DI container and conditional UseMauiMaps()
├── App.xaml.cs                      # Window lifecycle hooks (Stopped / Destroying)
├── AppShell.xaml                    # Purple (#512BD4) header styling and MainView route
├── TESTING.md                       # Functional checklist, unit tests, and screenshot guide
└── README.md
```

---

## SQLite Database Design

Database file: `<FileSystem.AppDataDirectory>/locationtracker.db3`

Table: `LocationRecords`

| Column | Type | Attributes | Description |
| :--- | :--- | :--- | :--- |
| `Id` | `INTEGER` | `PRIMARY KEY AUTOINCREMENT` | Unique row identifier |
| `Latitude` | `REAL` | — | WGS-84 latitude (`-90.0` to `90.0`) |
| `Longitude` | `REAL` | — | WGS-84 longitude (`-180.0` to `180.0`) |
| `Accuracy` | `REAL` | Nullable | Horizontal accuracy in meters (if available) |
| `TimestampUtc` | `TEXT` / `INTEGER` | Indexed | Sample capture timestamp normalized to UTC |

All database operations (`InitializeAsync`, `InsertLocationAsync`, `GetAllLocationsAsync`, `GetRecentLocationsAsync`, `GetLocationCountAsync`, `ClearAllLocationsAsync`) execute asynchronously via `SQLiteAsyncConnection`, use parameterized queries/LINQ expressions, validate input coordinates before insertion, and synchronize initialization with a `SemaphoreSlim`.

---

## Heat Map Algorithm Documentation

Implemented in `Services/HeatMapService.cs`:

1. **Geographical Grid Clustering:**
   - Each valid `LocationRecord` is mapped to a discrete grid bucket of width $d = 75\text{ m}$ (`DefaultCellSizeMeters`).
   - Latitude step in degrees: $\Delta\phi = d / 111{,}320$.
   - Latitude row index: $r = \lfloor \text{lat} / \Delta\phi \rfloor$.
   - Longitude step adjusted by $\cos(\text{bandCenterLat})$ (clamped at $\ge 0.15$) so cells remain roughly square away from the equator: $\Delta\lambda = \Delta\phi / \cos(\phi_{\text{band}})$.
   - Longitude column index: $c = \lfloor \text{lon} / \Delta\lambda \rfloor$.
   - Samples sharing key `"r:c"` are aggregated by count and mean coordinate (`CentroidLatitude`, `CentroidLongitude`).

2. **Density Normalization & Classification:**
   - Let $M = \max(\text{SampleCount})$ across all occupied cells:
     - If $M \le 1$: cells are classified as **Low** (`0.25`) so initial single-sample points appear blue rather than falsely red.
     - If $M = 2$: count `1` is **Low**, count `2` is **Medium**.
     - If $M \ge 3$: normalized density $n = \text{count} / M$:
       - $n < 0.34 \rightarrow$ **Low** (Blue `#2196F3`, opacity `0.32–0.46`, smaller radius)
       - $0.34 \le n < 0.67 \rightarrow$ **Medium** (Orange `#FF9800`, opacity `0.42–0.58`, medium radius)
       - $n \ge 0.67 \rightarrow$ **High** (Red `#E53935`, opacity `0.55–0.75`, larger radius)

3. **Incremental Rendering & Z-Order:**
   - Cells are sorted ascending by `SampleCount` so high-density red circles render above medium and low neighbors.
   - `MainView.xaml.cs` maintains a dictionary of existing `Circle` objects by `CellKey` and updates `MapElements` in place without recreating the native `Map` instance.

4. **Performance & Limitations:**
   - **Complexity:** $O(N)$ time and $O(C)$ memory for $N$ samples across $C \le N$ occupied cells.
   - **Grid quantization:** Points near a grid boundary can split across adjacent cells instead of smoothly blending as in continuous Kernel Density Estimation (KDE).
   - **Relative normalization:** Because normalization scales by $M$, adding many new samples in one hotspot can shift previously medium cells to low density.

---

## Google Maps API Key Configuration (Android)

Real API keys are **never committed** to source control. AndroidManifest.xml uses `${MAPS_API_KEY}`, which MSBuild populates via `AndroidManifestPlaceholders`.

### Step 1: Create & Restrict the API Key
1. Open the [Google Cloud Console](https://console.cloud.google.com/).
2. Create or select a project and enable **Maps SDK for Android**.
3. Navigate to **APIs & Services > Credentials > Create credentials > API key**.
4. Click the new key and configure **Application restrictions**:
   - Select **Android apps**.
   - Add package name: `com.companyname.locationtracker`.
   - Add your signing certificate **SHA-1** fingerprint. To print your local Android debug keystore SHA-1 on Windows:
     ```powershell
     & "C:\Program Files\Android\openjdk\jdk-21.0.8\bin\keytool.exe" -list -v -keystore "$env:LOCALAPPDATA\Xamarin\Mono for Android\debug.keystore" -alias androiddebugkey -storepass android -keypass android
     ```
5. Under **API restrictions**, restrict the key to **Maps SDK for Android**.

### Step 2: Configure Locally (Gitignored)
Copy `LocalSecrets.props.template` to `LocalSecrets.props` inside `LocationTracker/`:

```powershell
Copy-Item LocalSecrets.props.template LocalSecrets.props
```

Edit `LocalSecrets.props`:
```xml
<Project>
  <PropertyGroup>
    <GoogleMapsApiKey>YOUR_ACTUAL_RESTRICTED_API_KEY</GoogleMapsApiKey>
  </PropertyGroup>
</Project>
```

Alternatively, pass an environment variable during build without creating `LocalSecrets.props`:
```powershell
$env:MAPS_API_KEY = "YOUR_ACTUAL_RESTRICTED_API_KEY"
dotnet build LocationTracker.csproj -f net11.0-android
```

---

## Build and Run Instructions

### Prerequisites (Windows)
- Visual Studio Community 2026 (`18.x`) with the **.NET Multi-platform App UI development** workload
- .NET SDK `11.0.100`
- Android SDK & Microsoft OpenJDK 21 (installed by the MAUI workload)

### Build Commands (PowerShell)
```powershell
# Run automated unit tests
dotnet test .\tests\LocationTracker.Tests\LocationTracker.Tests.csproj

# Build Android target
dotnet build .\LocationTracker.csproj -f net11.0-android

# Build Windows target (map rendering displays an unsupported-platform notice without crashing)
dotnet build .\LocationTracker.csproj -f net11.0-windows10.0.19041.0
```

### Deploy to a Physical Android Phone (Recommended for 8 GB RAM Systems)
1. Enable **Developer options** and **USB debugging** on your Android phone.
2. Connect via USB and accept the **Allow USB debugging** prompt.
3. Verify ADB sees the device:
   ```powershell
   & "C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe" devices
   ```
4. Deploy and launch:
   ```powershell
   dotnet build .\LocationTracker.csproj -t:Run -f net11.0-android
   ```

### iOS Requirements (macOS + Xcode)
- `Platforms/iOS/Info.plist` is configured with `NSLocationWhenInUseUsageDescription` and uses native Apple Maps (no Google Maps API key required on iOS).
- Compiling and running `net11.0-ios` requires a **Mac with Xcode** (either building directly on macOS or pairing Visual Studio on Windows to a Mac build host).

---

## Verification Screenshots (Simulated US GPS Testing)

To demonstrate the application at a US street address (**3227 Bishop Street, Unit 2, Cincinnati, Ohio, ZIP 45220** — `39.138269, -84.514895`) and across nearby University of Cincinnati / Corryville streets, the five portrait screenshots in `screenshots/` were captured on a physical **Samsung Galaxy A55 (`SM-A556E`)** using Android's Mock Location Developer Option (**Fake GPS**). See `TESTING.md` for full test details.

- `screenshots/cincinnati_01_zero_samples.png` — Application ready with `0 samples`
- `screenshots/cincinnati_02_one_sample_blue.png` — Saved fix (`1 sample`) with **Blue** low-density circle
- `screenshots/cincinnati_03_five_samples_red_stopped.png` — Tracking stopped (`5 samples`) with **Red** high-density circle
- `screenshots/cincinnati_04_restored_five_samples.png` — Restored `5 samples` from SQLite after restart
- `screenshots/cincinnati_05_multi_point_heatmap.png` — Distributed multi-point heat map (`26 samples`) showing **Red**, **Orange**, and **multiple Blue** circles across Cincinnati streets

---

## Privacy & Security Considerations

- **Local-only storage:** All recorded coordinates stay strictly inside the app's private SQLite database (`locationtracker.db3`); no custom backend server is contacted.
- **Explicit permission & visual state:** Location collection starts only after runtime `LocationWhenInUse` approval, displays an active tracking indicator, and pauses automatically when entering the background.
- **User control:** Users can stop tracking at any time and permanently delete all saved coordinates via the confirmation-protected **Clear** action.
- **Third-party map tile providers:** While recorded location history is never sent to a custom server, displaying map tiles transmits viewport tile requests (and, when enabled, Google Play Services / Apple Maps SDK telemetry) to Google (Android) or Apple (iOS) under their respective privacy policies.
- **Repository hygiene:** `.gitignore` excludes `LocalSecrets.props`, `*.db3`, `*.keystore`, and `bin/`/`obj/` artifacts.

---

## Known Limitations

1. **Windows Map Control:** `Microsoft.Maui.Controls.Maps` does not provide a WinUI native map handler; on Windows, `MainView` presents an informational fallback while keeping SQLite and heat-map logic functional.
2. **Foreground-Only Tracking:** By design (to respect user privacy and avoid unnecessary background permissions), tracking stops safely when the app is backgrounded.
3. **Android Map Tiles:** Map tiles remain blank on Android until a valid Google Maps SDK for Android API key is supplied via `LocalSecrets.props` or `MAPS_API_KEY`.
4. **iOS Compilation:** Cannot be compiled or tested directly on Windows without a paired Mac and Xcode.
