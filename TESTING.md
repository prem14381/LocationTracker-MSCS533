# Testing Guide & Functional Verification Checklist

## 1. Automated Unit Tests

Platform-independent logic (`HeatMapService`, `DatabaseService`, and `LocationRecord`) is verified using xUnit in `tests/LocationTracker.Tests/`.

### Run Command
```powershell
dotnet test .\tests\LocationTracker.Tests\LocationTracker.Tests.csproj --verbosity normal
```

### Coverage Summary
- **`HeatMapServiceTests`**: empty input, null/invalid parameter guards, single-sample Blue (`Low`) classification, spatial grid clustering & centroid calculation, 3-tier (`Low` Blue / `Medium` Orange / `High` Red) normalization, opacity/radius scaling, ascending render order, and invalid record filtering.
- **`DatabaseServiceTests`**: constructor path validation, idempotent concurrent `InitializeAsync`, UTC timestamp normalization, nullable accuracy storage, chronological `GetAllLocationsAsync`, newest-first `GetRecentLocationsAsync`, `GetLocationCountAsync`, `ClearAllLocationsAsync`, and persistence across reopened `DatabaseService` instances.
- **`LocationRecordTests`**: coordinate bounds (`-90..90`, `-180..180`), `NaN`/`Infinity` rejection, negative accuracy rejection, and default timestamp rejection.

### Observed Automated Test Run
- Command: `dotnet test .\tests\LocationTracker.Tests\LocationTracker.Tests.csproj --verbosity normal`
- Result: **25 passed, 0 failed, 0 skipped** (`0 Warning(s)`, `0 Error(s)`, `5.88s` test execution).

---

## 2. Functional Testing Checklist (Device / Emulator)

| # | Test Scenario | Expected Behavior | Status |
| :-: | :--- | :--- | :--- |
| 1 | **Application Build (`net11.0-android`)** | Compiles cleanly with 0 errors and resolves `${MAPS_API_KEY}` placeholder | **Verified (`0 Warnings, 0 Errors`)** |
| 2 | **Windows Build (`net11.0-windows10.0.19041.0`)** | Compiles cleanly; unsupported map fallback prevents crashes | **Verified (`0 Warnings, 0 Errors`)** |
| 3 | **Application Launch** | Opens `MainView` with purple `#512BD4` header and full-screen map | **Verified on Samsung A55 (`RZCY8277SME`)** |
| 4 | **Location Permission Granted** | Prompt accepted; foreground `LocationWhenInUse` enabled (`±18–43 m` fixes) | **Verified on Samsung A55 (`RZCY8277SME`)** |
| 5 | **Location Permission Denied** | Displays non-crashing warning banner; tracking remains stopped | Pending user toggle in Settings |
| 6 | **GPS Disabled** | Disabling device Location surfaces `GPS / Location services are disabled` warning | Pending user Quick Settings toggle |
| 7 | **Start & Stop Tracking** | `Start` disables Start button, enables Stop, samples every 5s without duplicate loops; `Stop` halts timer | **Verified on Samsung A55 (`02_tracking_active.png`, `06_tracking_stopped.png`)** |
| 8 | **SQLite Insertion** | Each captured GPS fix increments `RecordedCountLabel` and persists to `locationtracker.db3` | **Verified (`locationtracker.db3`, `16 KB`, up to 81 samples)** |
| 9 | **Persistence Across Restart** | Force-closing and relaunching restores saved count and heat map circles | **Verified (`Restored 78 samples from local history.`)** |
| 10 | **Heat Map Generation & Refresh** | Blue/Orange/Red circles appear and update incrementally without recreating map | **Verified on Samsung A55 (`09_heatmap_low_blue.png`, `10_heatmap_high_red.png`)** |
| 11 | **Multiple Density Levels** | Moving across sparse and stationary/repeated zones renders Blue, Orange, and Red clusters | **Low (Blue) & High (Red) verified live on Samsung A55; 3-tier unit tests pass (`25/25`)** |
| 12 | **Empty History** | Fresh launch or cleared storage shows `0 samples`, `No location recorded yet`, and `Clear` disabled | **Verified on Samsung A55 (`07_empty_history.png`)** |
| 13 | **Clear History** | Tapping `Clear` prompts confirmation; Cancel keeps data, Delete clears SQLite & map circles | **Verified confirmation dialog, `Cancel` (`05_clear_confirmation.png`), and `Delete` (`07_empty_history.png`)** |
| 14 | **Missing Google Maps API Key Warning** | Placeholder key shows non-blocking configuration warning banner | **Verified on Samsung A55 (`01_restored_history.png`)** |
| 15 | **Background Lifecycle Transition** | Pressing Home (`Window.Stopped`) pauses active tracking safely | **Verified on Samsung A55 (`Tracking paused • 30 samples saved.`)** |

---

## 3. Capturing Genuine Application Screenshots (Physical Android Device)

1. Connect your Android phone with **USB Debugging** enabled and run the app:
   ```powershell
   dotnet build .\LocationTracker.csproj -t:Run -f net11.0-android
   ```
2. Walk or test at multiple locations (or use Android Studio / Emulator `Extended Controls > Location` if running an emulator) so SQLite accumulates low-, medium-, and high-density clusters.
3. Capture genuine screenshots directly from the connected device using ADB (replace `<output-name>.png` with each scenario name):
   ```powershell
   & "C:\Program Files (x86)\Android\android-sdk\platform-tools\adb.exe" exec-out screencap -p > screenshot_mainview.png
   ```
4. Recommended screenshots for your MSCS 533 Word report:
   - Permission prompt / initial launch (`MainView`)
   - Active tracking with status indicator and coordinates
   - Heat map showing Blue, Orange, and Red density clusters
   - Clear History confirmation dialog
   - Restored heat map after closing and reopening the app

---

## 4. Final Submission Checklist

- [x] Complete `.NET MAUI` (`net11.0-*`) source code and XAML in `LocationTracker/`
- [x] `Platforms/Android/AndroidManifest.xml` configured with foreground permissions and `${MAPS_API_KEY}` placeholder
- [x] `Platforms/iOS/Info.plist` configured with `NSLocationWhenInUseUsageDescription`
- [x] `LocalSecrets.props.template` and `.gitignore` protecting API keys and `*.db3` files
- [x] Automated xUnit tests passing (`25/25`)
- [x] `README.md`, `TESTING.md`, and `PROJECT_REPORT_OUTLINE.md` prepared
- [x] Add restricted Google Maps Android API key in `LocalSecrets.props`
- [x] Deploy to physical Android device (`RZCY8277SME`), verify live Google Maps + heat map circles, and capture genuine screenshots
- [ ] Initialize local Git repository and push to your chosen GitHub repository when ready
- [ ] Export Word report using `PROJECT_REPORT_OUTLINE.md`, screenshots, and GitHub URL
