namespace LocationTracker.Services;

/// <summary>
/// Defines foreground GPS permission handling, single-shot location lookup,
/// and periodic location tracking operations.
/// </summary>
public interface ILocationTrackingService : IDisposable
{
    /// <summary>
    /// Occurs when a periodic tracking tick produces a location result (success or failure).
    /// </summary>
    event EventHandler<LocationAcquisitionResult>? LocationSampleAcquired;

    /// <summary>
    /// Occurs when tracking starts or stops.
    /// </summary>
    event EventHandler<bool>? TrackingStateChanged;

    /// <summary>
    /// Gets a value indicating whether the foreground tracking loop is currently active.
    /// </summary>
    bool IsTracking { get; }

    /// <summary>
    /// Gets or sets the interval between automatic GPS samples while tracking is active.
    /// </summary>
    TimeSpan SamplingInterval { get; set; }

    /// <summary>
    /// Checks and, if necessary, requests foreground location permission from the user.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns><c>true</c> if foreground location access is granted; otherwise <c>false</c>.</returns>
    Task<bool> EnsurePermissionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Captures a single current location sample after verifying foreground location permissions.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the geolocation request.</param>
    /// <returns>A <see cref="LocationAcquisitionResult"/> describing the sample or failure reason.</returns>
    Task<LocationAcquisitionResult> GetCurrentLocationAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts periodic foreground GPS sampling if it is not already running.
    /// </summary>
    /// <param name="cancellationToken">External cancellation token linked to the tracking session.</param>
    /// <returns><c>true</c> if tracking started cleanly; <c>false</c> if permission was denied or already running.</returns>
    Task<bool> StartTrackingAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Stops any active foreground GPS sampling loop safely.
    /// </summary>
    Task StopTrackingAsync();
}
