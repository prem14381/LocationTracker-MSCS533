namespace LocationTracker.Services;

/// <summary>
/// Represents the outcome of a location permission check or GPS sample request.
/// </summary>
public enum LocationAcquisitionStatus
{
    /// <summary>
    /// Location permission is granted and a valid GPS sample was acquired.
    /// </summary>
    Success = 0,

    /// <summary>
    /// The user denied foreground location permission.
    /// </summary>
    PermissionDenied = 1,

    /// <summary>
    /// Device GPS or location services are disabled.
    /// </summary>
    GpsDisabled = 2,

    /// <summary>
    /// Geolocation is not supported on the current device or platform.
    /// </summary>
    FeatureUnsupported = 3,

    /// <summary>
    /// The platform could not determine a location fix within the timeout window.
    /// </summary>
    LocationUnavailable = 4,

    /// <summary>
    /// The location operation was cancelled.
    /// </summary>
    Cancelled = 5,

    /// <summary>
    /// An unexpected platform error occurred while acquiring the location.
    /// </summary>
    Error = 6
}
