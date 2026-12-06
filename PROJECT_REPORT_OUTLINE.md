# MSCS 533 Project Report Outline (Microsoft Word Deliverable)

Use this structured outline to assemble your final Microsoft Word report (`.docx`).

## 1. Title Page
- **Course:** MSCS 533 — Software Engineering
- **Project Title:** Multiplatform Location Tracker App with .NET MAUI
- **Student Name & Date**
- **GitHub Repository URL:** `https://github.com/prem14381/LocationTracker-MSCS533`

## 2. Executive Summary & Project Objectives
- Objective: Build a multiplatform mobile app in C# / .NET MAUI (`net11.0-android`, `net11.0-ios`) that tracks foreground GPS coordinates, persists them in local SQLite (`locationtracker.db3`), and visualizes activity intensity as a density-based geographical heat map on native maps.
- Alignment with `Picture3.png` visual reference: purple `#512BD4` `MainView` navigation bar, full-screen native map, density circles (blue, orange, red), current location indicator, and compact controls.

## 3. Technology Stack & Environment Setup
- **IDE & SDK:** Visual Studio Community 2026 (`18.12.x`), .NET SDK `11.0.100`, .NET MAUI workloads (`android`, `ios`, `maccatalyst`, `maui-windows`), OpenJDK 21 (`21.0.8`), Android SDK (`android-36`, `android-37.0`).
- **Packages:** `Microsoft.Maui.Controls`, `Microsoft.Maui.Controls.Maps` (`11.0.10`), `sqlite-net-pcl` (`1.11.285`), `xunit` (`2.9.3`).

## 4. Software Architecture & Code Quality
- MVVM pattern with dependency injection (`MauiProgram.cs`):
  - `Models`: `LocationRecord`, `HeatMapCell`, `HeatMapDensityLevel`.
  - `Services`: `IDatabaseService` / `DatabaseService`, `ILocationTrackingService` / `LocationTrackingService`, `IHeatMapService` / `HeatMapService`, `IMapConfigurationService` / `MapConfigurationService`, `IDialogService` / `DialogService`.
  - `ViewModels`: `BaseViewModel`, `AsyncCommand`, `MainViewModel`.
  - `Views`: `MainView.xaml` / `MainView.xaml.cs`, `AppShell.xaml`, `App.xaml.cs`.
- Highlight C# best practices: Microsoft naming conventions, XML documentation, `async`/`await` with `CancellationToken`, `SemaphoreSlim` concurrency guards against duplicate loops, input validation, structured error states, and safe `Window.Stopped` background shutdown.

## 5. SQLite Database Implementation
- Local path: `Path.Combine(FileSystem.AppDataDirectory, "locationtracker.db3")`.
- Explain `LocationRecord` schema (`Id`, `Latitude`, `Longitude`, `Accuracy`, `TimestampUtc`) and asynchronous parameterized operations (`InitializeAsync`, `InsertLocationAsync`, `GetAllLocationsAsync`, `GetRecentLocationsAsync`, `GetLocationCountAsync`, `ClearAllLocationsAsync`).

## 6. Heat Map Density Algorithm
- Grid-based spatial clustering ($75\text{ m}$ cell size, latitude-band cosine adjustment $\Delta\lambda = \Delta\phi / \cos(\phi_{\text{band}})$).
- Centroid averaging per bucket, relative normalization with small-sample safeguards ($M \le 1$, $M = 2$, $M \ge 3$), color/opacity/radius tiers (Blue/Orange/Red), ascending render z-order, incremental `MapElements` synchronization, complexity ($O(N)$), and limitations.

## 7. Platform Configuration, Privacy & Security
- Include sanitized excerpts of `Platforms/Android/AndroidManifest.xml` (`ACCESS_COARSE_LOCATION`, `ACCESS_FINE_LOCATION`, `INTERNET`, `${MAPS_API_KEY}` placeholder) and `Platforms/iOS/Info.plist` (`NSLocationWhenInUseUsageDescription`).
- Explain local `LocalSecrets.props` / `MAPS_API_KEY` secret isolation, Google Cloud Console Android package + SHA-1 restriction, local-only data storage, and native map provider considerations.
- Note iOS compilation/testing requirements (macOS + Xcode) and Windows unsupported native map fallback.

## 8. Testing Results & Genuine Application Screenshots
- **Automated Unit Tests (`dotnet test`):** Include test execution summary (`25/25` passed covering `HeatMapService`, `DatabaseService`, and `LocationRecord`).
- **Build Results:** Include `net11.0-android` and `net11.0-windows10.0.19041.0` build summaries.
- **Physical Device Verification Screenshots:** Insert genuine screenshots captured via `adb exec-out screencap -p` covering:
  1. Initial launch & permission request (`MainView`)
  2. Active GPS tracking & coordinates status
  3. Heat map with Blue / Orange / Red density circles
  4. Clear History confirmation dialog
  5. Persistence verified after app restart

## 9. Known Limitations & Future Enhancements
- Foreground-only tracking, grid quantization boundary effects, optional future KDE smoothing or GPX export.
