using LocationTracker.Models;
using LocationTracker.Services;

namespace LocationTracker.ViewModels;

/// <summary>
/// Coordinates GPS location collection, SQLite history persistence, and heat map density generation
/// for the primary map screen.
/// </summary>
public sealed class MainViewModel : BaseViewModel, IDisposable
{
    private readonly IDatabaseService _databaseService;
    private readonly ILocationTrackingService _locationTrackingService;
    private readonly IHeatMapService _heatMapService;
    private readonly IMapConfigurationService _mapConfigurationService;
    private readonly IDialogService _dialogService;
    private readonly List<LocationRecord> _records = [];
    private readonly SemaphoreSlim _recordsLock = new(1, 1);

    private bool _isInitialized;
    private bool _isBusy;
    private bool _isTracking;
    private bool _hasLocationPermission;
    private int _recordedCount;
    private string _statusMessage = "Initializing location tracker...";
    private string? _warningMessage;
    private string _coordinatesSummary = "No location recorded yet";
    private IReadOnlyList<HeatMapCell> _heatMapCells = Array.Empty<HeatMapCell>();
    private LocationRecord? _currentLocation;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="MainViewModel"/> class.
    /// </summary>
    public MainViewModel(
        IDatabaseService databaseService,
        ILocationTrackingService locationTrackingService,
        IHeatMapService heatMapService,
        IMapConfigurationService mapConfigurationService,
        IDialogService dialogService)
    {
        _databaseService = databaseService ?? throw new ArgumentNullException(nameof(databaseService));
        _locationTrackingService = locationTrackingService ?? throw new ArgumentNullException(nameof(locationTrackingService));
        _heatMapService = heatMapService ?? throw new ArgumentNullException(nameof(heatMapService));
        _mapConfigurationService = mapConfigurationService ?? throw new ArgumentNullException(nameof(mapConfigurationService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

        _locationTrackingService.LocationSampleAcquired += OnLocationSampleAcquired;
        _locationTrackingService.TrackingStateChanged += OnTrackingStateChanged;

        StartTrackingCommand = new AsyncCommand(
            StartTrackingAsync,
            () => !IsTracking && !IsBusy,
            HandleCommandException);

        StopTrackingCommand = new AsyncCommand(
            StopTrackingAsync,
            () => IsTracking,
            HandleCommandException);

        CurrentLocationCommand = new AsyncCommand(
            CaptureCurrentLocationAsync,
            () => !IsBusy,
            HandleCommandException);

        ClearHistoryCommand = new AsyncCommand(
            ClearHistoryAsync,
            () => !IsBusy && RecordedCount > 0,
            HandleCommandException);
    }

    /// <summary>
    /// Raised when the native map should pan/zoom to center on a newly acquired or restored location.
    /// </summary>
    public event EventHandler<LocationRecord>? CenterMapRequested;

    /// <summary>
    /// Gets the page title matching the course specification (<c>MainView</c>).
    /// </summary>
    public string PageTitle => "MainView";

    /// <summary>
    /// Gets a value indicating whether foreground GPS tracking is currently running.
    /// </summary>
    public bool IsTracking
    {
        get => _isTracking;
        private set
        {
            if (SetProperty(ref _isTracking, value))
            {
                OnPropertyChanged(nameof(TrackingBadgeText));
                RefreshCommandStates();
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether a database or one-shot GPS operation is in progress.
    /// </summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RefreshCommandStates();
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether foreground location permission has been granted.
    /// </summary>
    public bool HasLocationPermission
    {
        get => _hasLocationPermission;
        private set => SetProperty(ref _hasLocationPermission, value);
    }

    /// <summary>
    /// Gets the total number of saved location samples in SQLite.
    /// </summary>
    public int RecordedCount
    {
        get => _recordedCount;
        private set
        {
            if (SetProperty(ref _recordedCount, value))
            {
                OnPropertyChanged(nameof(RecordedCountLabel));
                RefreshCommandStates();
            }
        }
    }

    /// <summary>
    /// Gets the formatted recorded count label for compact display.
    /// </summary>
    public string RecordedCountLabel => RecordedCount == 1 ? "1 sample" : $"{RecordedCount} samples";

    /// <summary>
    /// Gets the short tracking state label for the status badge.
    /// </summary>
    public string TrackingBadgeText => IsTracking ? "Tracking" : "Idle";

    /// <summary>
    /// Gets the primary status line describing tracking state or latest event.
    /// </summary>
    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    /// <summary>
    /// Gets an optional warning message when permissions, GPS, API key, or database errors occur.
    /// </summary>
    public string? WarningMessage
    {
        get => _warningMessage;
        private set
        {
            if (SetProperty(ref _warningMessage, value))
            {
                OnPropertyChanged(nameof(HasWarning));
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether <see cref="WarningMessage"/> should be displayed.
    /// </summary>
    public bool HasWarning => !string.IsNullOrWhiteSpace(WarningMessage);

    /// <summary>
    /// Gets a concise formatted string showing the latest coordinates and GPS accuracy.
    /// </summary>
    public string CoordinatesSummary
    {
        get => _coordinatesSummary;
        private set => SetProperty(ref _coordinatesSummary, value);
    }

    /// <summary>
    /// Gets the current heat map cells computed from persisted location records.
    /// </summary>
    public IReadOnlyList<HeatMapCell> HeatMapCells
    {
        get => _heatMapCells;
        private set => SetProperty(ref _heatMapCells, value);
    }

    /// <summary>
    /// Gets the latest known or restored location record.
    /// </summary>
    public LocationRecord? CurrentLocation
    {
        get => _currentLocation;
        private set => SetProperty(ref _currentLocation, value);
    }

    /// <summary>
    /// Gets a value indicating whether the current platform supports native MAUI Maps.
    /// </summary>
    public bool IsNativeMapSupported => _mapConfigurationService.IsNativeMapSupported;

    /// <summary>
    /// Command to start periodic foreground location tracking.
    /// </summary>
    public AsyncCommand StartTrackingCommand { get; }

    /// <summary>
    /// Command to stop periodic foreground location tracking.
    /// </summary>
    public AsyncCommand StopTrackingCommand { get; }

    /// <summary>
    /// Command to retrieve the current location once and recenter the map.
    /// </summary>
    public AsyncCommand CurrentLocationCommand { get; }

    /// <summary>
    /// Command to clear saved location history after user confirmation.
    /// </summary>
    public AsyncCommand ClearHistoryCommand { get; }

    /// <summary>
    /// Initializes SQLite storage, restores saved location history, checks map configuration,
    /// and requests foreground location permission.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (_isInitialized || _isDisposed)
        {
            return;
        }

        IsBusy = true;

        try
        {
            WarningMessage = _mapConfigurationService.GetConfigurationWarning();

            await _databaseService.InitializeAsync();
            IReadOnlyList<LocationRecord> persisted = await _databaseService.GetAllLocationsAsync();

            await _recordsLock.WaitAsync();
            try
            {
                _records.Clear();
                _records.AddRange(persisted);
            }
            finally
            {
                _recordsLock.Release();
            }

            RebuildHeatMapFromMemory();
            _isInitialized = true;

            if (_records.Count > 0)
            {
                LocationRecord latest = _records[^1];
                UpdateLatestLocationDisplay(latest);
                CenterMapRequested?.Invoke(this, latest);
                StatusMessage = $"Restored {RecordedCountLabel} from local history.";
            }
            else
            {
                StatusMessage = "Ready. Tap Start to track location.";
            }

            bool permissionGranted = await _locationTrackingService.EnsurePermissionAsync();
            HasLocationPermission = permissionGranted;

            if (!permissionGranted)
            {
                WarningMessage = "Location permission denied. Grant permission in Settings to record GPS locations.";
                StatusMessage = "Location permission required.";
            }
            else if (_records.Count == 0)
            {
                LocationAcquisitionResult initialFix = await _locationTrackingService.GetCurrentLocationAsync();
                if (initialFix.IsSuccess && initialFix.Record is not null)
                {
                    UpdateLatestLocationDisplay(initialFix.Record);
                    CenterMapRequested?.Invoke(this, initialFix.Record);
                }
                else if (initialFix.Status == LocationAcquisitionStatus.GpsDisabled)
                {
                    WarningMessage = initialFix.Message;
                }
            }
        }
        catch (DatabaseOperationException ex)
        {
            WarningMessage = ex.Message;
            StatusMessage = "Database unavailable.";
        }
        catch (Exception ex)
        {
            WarningMessage = $"Initialization error: {ex.Message}";
            StatusMessage = "Ready with warnings.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Starts foreground location tracking if permission is granted and no loop is already running.
    /// </summary>
    public async Task StartTrackingAsync()
    {
        if (IsTracking || _isDisposed)
        {
            return;
        }

        WarningMessage = _mapConfigurationService.GetConfigurationWarning();
        StatusMessage = "Starting location tracking...";

        bool started = await _locationTrackingService.StartTrackingAsync();
        if (started)
        {
            HasLocationPermission = true;
            IsTracking = true;
            StatusMessage = $"Tracking active (every {_locationTrackingService.SamplingInterval.TotalSeconds:0}s).";
        }
        else
        {
            IsTracking = _locationTrackingService.IsTracking;
        }
    }

    /// <summary>
    /// Safely stops active foreground location tracking.
    /// </summary>
    public async Task StopTrackingAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        await _locationTrackingService.StopTrackingAsync();
        IsTracking = false;
        StatusMessage = RecordedCount > 0
            ? $"Tracking stopped. {RecordedCountLabel} saved."
            : "Tracking stopped.";
    }

    /// <summary>
    /// Acquires a single current GPS fix, persists it to SQLite, refreshes the heat map,
    /// and recenters the map on the user's position.
    /// </summary>
    public async Task CaptureCurrentLocationAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Acquiring current GPS fix...";

        try
        {
            LocationAcquisitionResult result = await _locationTrackingService.GetCurrentLocationAsync();
            await ProcessLocationResultAsync(result, centerMap: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Prompts the user for confirmation before clearing all saved location records and heat map overlays.
    /// </summary>
    public async Task ClearHistoryAsync()
    {
        if (_isDisposed || RecordedCount == 0)
        {
            return;
        }

        bool confirmed = await _dialogService.ConfirmAsync(
            "Clear Location History",
            $"Delete all {RecordedCount} recorded locations from local storage? This cannot be undone.",
            "Delete",
            "Cancel");

        if (!confirmed)
        {
            return;
        }

        IsBusy = true;

        try
        {
            await _databaseService.ClearAllLocationsAsync();

            await _recordsLock.WaitAsync();
            try
            {
                _records.Clear();
            }
            finally
            {
                _recordsLock.Release();
            }

            HeatMapCells = Array.Empty<HeatMapCell>();
            RecordedCount = 0;
            CurrentLocation = null;
            CoordinatesSummary = "No location recorded yet";
            StatusMessage = "Location history cleared.";
        }
        catch (DatabaseOperationException ex)
        {
            WarningMessage = ex.Message;
            StatusMessage = "Failed to clear location history.";
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Stops active tracking safely when the application transitions into the background.
    /// </summary>
    public async Task HandleAppEnteringBackgroundAsync()
    {
        if (IsTracking)
        {
            await StopTrackingAsync();
            StatusMessage = "Tracking paused safely on background entry.";
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _locationTrackingService.LocationSampleAcquired -= OnLocationSampleAcquired;
        _locationTrackingService.TrackingStateChanged -= OnTrackingStateChanged;
        _recordsLock.Dispose();
    }

    private async void OnLocationSampleAcquired(object? sender, LocationAcquisitionResult result)
    {
        try
        {
            await ProcessLocationResultAsync(result, centerMap: _records.Count == 0);
        }
        catch (Exception ex)
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                WarningMessage = $"Unexpected tracking error: {ex.Message}";
            });
        }
    }

    private void OnTrackingStateChanged(object? sender, bool isTracking)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            IsTracking = isTracking;

            if (!isTracking &&
                (StatusMessage.StartsWith("Tracking active", StringComparison.Ordinal) ||
                 StatusMessage.StartsWith("Starting", StringComparison.Ordinal)))
            {
                StatusMessage = RecordedCount > 0
                    ? $"Tracking paused • {RecordedCountLabel} saved."
                    : "Tracking stopped.";
            }
        });
    }

    private async Task ProcessLocationResultAsync(LocationAcquisitionResult result, bool centerMap)
    {
        if (!result.IsSuccess || result.Record is null)
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                if (result.Status == LocationAcquisitionStatus.PermissionDenied)
                {
                    HasLocationPermission = false;
                }

                WarningMessage = result.Message;
                StatusMessage = result.Status switch
                {
                    LocationAcquisitionStatus.PermissionDenied => "Location permission denied.",
                    LocationAcquisitionStatus.GpsDisabled => "GPS is disabled.",
                    LocationAcquisitionStatus.LocationUnavailable => "Location currently unavailable.",
                    _ => "Unable to acquire location."
                };
            });
            return;
        }

        try
        {
            await _databaseService.InsertLocationAsync(result.Record);

            await _recordsLock.WaitAsync();
            try
            {
                _records.Add(result.Record);
            }
            finally
            {
                _recordsLock.Release();
            }

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                HasLocationPermission = true;
                WarningMessage = _mapConfigurationService.GetConfigurationWarning();
                UpdateLatestLocationDisplay(result.Record);
                RebuildHeatMapFromMemory();

                StatusMessage = IsTracking
                    ? $"Tracking active • {RecordedCountLabel}"
                    : $"Saved fix ({result.Record.Latitude:F5}, {result.Record.Longitude:F5})";

                if (centerMap)
                {
                    CenterMapRequested?.Invoke(this, result.Record);
                }
            });
        }
        catch (DatabaseOperationException ex)
        {
            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                WarningMessage = ex.Message;
                StatusMessage = "Database write failed.";
            });
        }
    }

    private void RebuildHeatMapFromMemory()
    {
        List<LocationRecord> snapshot;
        _recordsLock.Wait();
        try
        {
            snapshot = [.. _records];
        }
        finally
        {
            _recordsLock.Release();
        }

        RecordedCount = snapshot.Count;
        HeatMapCells = _heatMapService.BuildHeatMapCells(snapshot);
    }

    private void UpdateLatestLocationDisplay(LocationRecord record)
    {
        CurrentLocation = record;
        string accuracyPart = record.Accuracy.HasValue
            ? $" • ±{record.Accuracy.Value:F0} m"
            : string.Empty;

        CoordinatesSummary = $"{record.Latitude:F5}, {record.Longitude:F5}{accuracyPart}";
    }

    private void RefreshCommandStates()
    {
        StartTrackingCommand.RaiseCanExecuteChanged();
        StopTrackingCommand.RaiseCanExecuteChanged();
        CurrentLocationCommand.RaiseCanExecuteChanged();
        ClearHistoryCommand.RaiseCanExecuteChanged();
    }

    private void HandleCommandException(Exception ex)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            WarningMessage = ex.Message;
            StatusMessage = "Operation failed.";
        });
    }
}
