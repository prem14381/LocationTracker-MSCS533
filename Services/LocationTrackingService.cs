using LocationTracker.Models;

namespace LocationTracker.Services;

/// <summary>
/// Implements foreground-only GPS location collection using the .NET MAUI Geolocation API
/// with concurrency protection against duplicate tracking loops.
/// </summary>
public sealed class LocationTrackingService : ILocationTrackingService
{
    private static readonly TimeSpan DefaultSamplingInterval = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan GeolocationTimeout = TimeSpan.FromSeconds(10);

    private readonly SemaphoreSlim _stateLock = new(1, 1);
    private CancellationTokenSource? _trackingCts;
    private Task? _trackingLoopTask;
    private TimeSpan _samplingInterval = DefaultSamplingInterval;
    private bool _isDisposed;

    /// <inheritdoc />
    public event EventHandler<LocationAcquisitionResult>? LocationSampleAcquired;

    /// <inheritdoc />
    public event EventHandler<bool>? TrackingStateChanged;

    /// <inheritdoc />
    public bool IsTracking => _trackingLoopTask is { IsCompleted: false };

    /// <inheritdoc />
    public TimeSpan SamplingInterval
    {
        get => _samplingInterval;
        set
        {
            if (value < TimeSpan.FromSeconds(1))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(value),
                    "Sampling interval must be at least 1 second.");
            }

            _samplingInterval = value;
        }
    }

    /// <inheritdoc />
    public async Task<bool> EnsurePermissionAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        // Permission checks and OS prompts must execute on the UI main thread on Android and iOS.
        PermissionStatus status = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            PermissionStatus currentStatus = await Permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
            if (currentStatus == PermissionStatus.Granted)
            {
                return currentStatus;
            }

            return await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
        }).ConfigureAwait(false);

        return status == PermissionStatus.Granted;
    }

    /// <inheritdoc />
    public async Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        try
        {
            bool granted = await EnsurePermissionAsync(cancellationToken).ConfigureAwait(false);
            if (!granted)
            {
                return new LocationAcquisitionResult(
                    LocationAcquisitionStatus.PermissionDenied,
                    null,
                    "Location permission was denied. Enable foreground location access in device settings.");
            }

            GeolocationRequest request = new(GeolocationAccuracy.Best, GeolocationTimeout);
            Location? location = await MainThread.InvokeOnMainThreadAsync(
                () => Geolocation.Default.GetLocationAsync(request, cancellationToken))
                .ConfigureAwait(false);

            if (location is null)
            {
                return new LocationAcquisitionResult(
                    LocationAcquisitionStatus.LocationUnavailable,
                    null,
                    "Unable to acquire GPS fix. Move to an open area or verify location signal.");
            }

            LocationRecord record = new()
            {
                Latitude = location.Latitude,
                Longitude = location.Longitude,
                Accuracy = location.Accuracy,
                TimestampUtc = location.Timestamp.UtcDateTime
            };

            if (!record.IsValid())
            {
                return new LocationAcquisitionResult(
                    LocationAcquisitionStatus.LocationUnavailable,
                    null,
                    "Received an invalid coordinate reading from the location provider.");
            }

            return new LocationAcquisitionResult(
                LocationAcquisitionStatus.Success,
                record,
                $"Location acquired ({record.Latitude:F5}, {record.Longitude:F5}).");
        }
        catch (FeatureNotSupportedException)
        {
            return new LocationAcquisitionResult(
                LocationAcquisitionStatus.FeatureUnsupported,
                null,
                "Geolocation is not supported on this device.");
        }
        catch (FeatureNotEnabledException)
        {
            return new LocationAcquisitionResult(
                LocationAcquisitionStatus.GpsDisabled,
                null,
                "GPS / Location services are disabled. Please turn on device location.");
        }
        catch (PermissionException)
        {
            return new LocationAcquisitionResult(
                LocationAcquisitionStatus.PermissionDenied,
                null,
                "Location permission is required to track your position.");
        }
        catch (OperationCanceledException)
        {
            return new LocationAcquisitionResult(
                LocationAcquisitionStatus.Cancelled,
                null,
                "Location request was cancelled.");
        }
        catch (Exception ex)
        {
            return new LocationAcquisitionResult(
                LocationAcquisitionStatus.Error,
                null,
                $"Location error: {ex.Message}");
        }
    }

    /// <inheritdoc />
    public async Task<bool> StartTrackingAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();

        await _stateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Guard against launching duplicate concurrent tracking loops.
            if (IsTracking)
            {
                return false;
            }

            bool granted = await EnsurePermissionAsync(cancellationToken).ConfigureAwait(false);
            if (!granted)
            {
                LocationSampleAcquired?.Invoke(
                    this,
                    new LocationAcquisitionResult(
                        LocationAcquisitionStatus.PermissionDenied,
                        null,
                        "Location permission denied. Tracking could not start."));
                return false;
            }

            _trackingCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            CancellationToken loopToken = _trackingCts.Token;

            _trackingLoopTask = Task.Run(() => RunTrackingLoopAsync(loopToken), loopToken);
            TrackingStateChanged?.Invoke(this, true);
            return true;
        }
        finally
        {
            _stateLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task StopTrackingAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        Task? loopToAwait = null;

        await _stateLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_trackingCts is not null)
            {
                await _trackingCts.CancelAsync().ConfigureAwait(false);
            }

            loopToAwait = _trackingLoopTask;
            _trackingLoopTask = null;
        }
        finally
        {
            _stateLock.Release();
        }

        if (loopToAwait is not null)
        {
            try
            {
                await loopToAwait.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // Expected when stopping the tracking loop cleanly.
            }
        }

        _trackingCts?.Dispose();
        _trackingCts = null;
        TrackingStateChanged?.Invoke(this, false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;
        _trackingCts?.Cancel();
        _trackingCts?.Dispose();
        _trackingCts = null;
        _stateLock.Dispose();
    }

    private async Task RunTrackingLoopAsync(CancellationToken cancellationToken)
    {
        try
        {
            // Capture an immediate initial sample so the map updates without waiting a full interval.
            await SampleAndPublishAsync(cancellationToken).ConfigureAwait(false);

            using PeriodicTimer timer = new(_samplingInterval);
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                await SampleAndPublishAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown path when StopTrackingAsync or app backgrounding cancels the token.
        }
    }

    private async Task SampleAndPublishAsync(CancellationToken cancellationToken)
    {
        LocationAcquisitionResult result = await GetCurrentLocationAsync(cancellationToken).ConfigureAwait(false);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        LocationSampleAcquired?.Invoke(this, result);

        // Automatically stop loop if permissions were revoked or GPS was turned off mid-session.
        if (result.Status is LocationAcquisitionStatus.PermissionDenied
            or LocationAcquisitionStatus.GpsDisabled
            or LocationAcquisitionStatus.FeatureUnsupported)
        {
            _ = StopTrackingAsync();
        }
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }
}
