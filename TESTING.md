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
| 7 | **Start & Stop Tracking** | `Start` disables Start button, enables Stop, samples every 5s without duplicate loops; `Stop` halts timer | **Verified on Samsung A55 (`cincinnati_03_five_samples_red_stopped.png`)** |
| 8 | **SQLite Insertion** | Each captured GPS fix increments `RecordedCountLabel` and persists to `locationtracker.db3` | **Verified (`locationtracker.db3`, `16 KB`, `cincinnati_02` / `cincinnati_03`)** |
| 9 | **Persistence Across Restart** | Force-closing and relaunching restores saved count and heat map circles | **Verified (`cincinnati_04_restored_five_samples.png`: `Restored 5 samples from local history.`)** |
| 10 | **Heat Map Generation & Refresh** | Blue/Orange/Red circles appear and update incrementally without recreating map | **Verified on Samsung A55 (`cincinnati_02_one_sample_blue.png`, `cincinnati_03_five_samples_red_stopped.png`)** |
| 11 | **Multiple Density Levels** | Moving across sparse and stationary/repeated zones renders Blue, Orange, and Red clusters | **Verified live on Samsung A55 (`cincinnati_05_multi_point_heatmap.png`: Red, Orange, and 5 Blue circles across 26 samples); 3-tier unit tests pass (`25/25`)** |
| 12 | **Empty History** | Fresh launch or cleared storage shows `0 samples`, `No location recorded yet`, and `Clear` disabled | **Verified on Samsung A55 (`cincinnati_01_zero_samples.png`)** |
| 13 | **Clear History** | Tapping `Clear` prompts confirmation; Cancel keeps data, Delete clears SQLite & map circles | **Verified confirmation dialog (`Cancel` & `Delete`) on Samsung A55** |
| 14 | **Missing Google Maps API Key Warning** | Placeholder key shows non-blocking configuration warning banner | **Verified on Samsung A55 prior to adding `LocalSecrets.props`** |
| 15 | **Background Lifecycle Transition** | Pressing Home (`Window.Stopped`) pauses active tracking safely | **Verified on Samsung A55 (`Tracking paused • 30 samples saved.`)** |

---

## 3. Simulated US GPS Location Testing (Cincinnati, OH)

> **Testing Disclosure:** The Cincinnati, Ohio test run below used **simulated GPS coordinates** via Android's Mock Location Developer Option (**Fake GPS**) on the connected **Samsung Galaxy A55 (`SM-A556E`, `RZCY8277SME`)** to verify application behavior at a US address while physically testing in India. No source code or heat map logic was modified for this test.

- **Simulated Street Address:** 3227 Bishop Street, Unit 2, Cincinnati, Ohio, ZIP 45220, United States
- **Simulated Coordinates:** `Latitude: 39.138269`, `Longitude: -84.514895` (verified via `adb shell dumpsys location`, `hAcc=1.0`, `mock`)
- **Build Verified:** `dotnet build .\LocationTracker.csproj -f net11.0-android -p:EmbedAssembliesIntoApk=true` (`0 Warning(s)`, `0 Error(s)`)
- **SQLite Storage Verified:** `files/locationtracker.db3` (`16K`) inside `com.companyname.locationtracker`

| Step | Screenshot File | Observed Screen & Test Verification |
| :-: | :--- | :--- |
| 1 | `screenshots/cincinnati_01_zero_samples.png` | Google Maps rendered Burnet Woods / Bishop St / University of Cincinnati with blue current-location dot, `+`/`-` zoom controls, `Ready. Tap Start to track location.`, `39.13827, -84.51489 • ±1 m`, **`0 samples`**. |
| 2 | `screenshots/cincinnati_02_one_sample_blue.png` | Tapped `Current`; saved 1 sample to SQLite (`Saved fix (39.13827, -84.51489)`, **`1 sample`**) and rendered a semi-transparent **Blue** low-density circle. |
| 3 | `screenshots/cincinnati_03_five_samples_red_stopped.png` | Tapped `Start` (5s sampling) then `Stop`; displayed `Tracking stopped. 5 samples saved.`, **`5 samples`**, and updated the circle to **Red** high-density. |
| 4 | `screenshots/cincinnati_04_restored_five_samples.png` | Force-stopped (`am force-stop`) and relaunched app; displayed `Restored 5 samples from local history.`, **`5 samples`**, and restored the **Red** heat map circle from SQLite. |
| 5 | `screenshots/cincinnati_05_multi_point_heatmap.png` | Moved Fake GPS across nearby Corryville / University of Cincinnati / Bishop St locations (`26 samples`); displayed **1 Red**, **1 Orange**, and **5 Blue** heat map circles simultaneously. |

---

## 4. Capturing Genuine Application Screenshots (Physical Android Device)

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

## 5. Final Submission Checklist

- [x] Complete `.NET MAUI` (`net11.0-*`) source code and XAML in `LocationTracker/`
- [x] `Platforms/Android/AndroidManifest.xml` configured with foreground permissions and `${MAPS_API_KEY}` placeholder
- [x] `Platforms/iOS/Info.plist` configured with `NSLocationWhenInUseUsageDescription`
- [x] `LocalSecrets.props.template` and `.gitignore` protecting API keys and `*.db3` files
- [x] Automated xUnit tests passing (`25/25`)
- [x] `README.md`, `TESTING.md`, and `PROJECT_REPORT_OUTLINE.md` prepared
- [x] Add restricted Google Maps Android API key in `LocalSecrets.props`
- [x] Deploy to physical Android device (`RZCY8277SME`), verify live Google Maps + heat map circles, and capture genuine screenshots
- [x] Initialize local Git repository and push to GitHub (`https://github.com/prem14381/LocationTracker-MSCS533`)
- [x] Export Word report (`LocationTracker_MSCS533_Report.docx`) with genuine Cincinnati screenshots and GitHub URL
