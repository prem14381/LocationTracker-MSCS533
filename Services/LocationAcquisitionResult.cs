using LocationTracker.Models;

namespace LocationTracker.Services;

/// <summary>
/// Encapsulates the result of requesting a location sample, including structured failure details.
/// </summary>
public sealed record LocationAcquisitionResult(
    LocationAcquisitionStatus Status,
    LocationRecord? Record,
    string Message)
{
    /// <summary>
    /// Gets a value indicating whether a valid location sample was obtained.
    /// </summary>
    public bool IsSuccess => Status == LocationAcquisitionStatus.Success && Record is not null;
}
