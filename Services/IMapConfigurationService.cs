namespace LocationTracker.Services;

/// <summary>
/// Reports platform map availability and local API key configuration status.
/// </summary>
public interface IMapConfigurationService
{
    /// <summary>
    /// Gets a value indicating whether the current platform supports native <c>Microsoft.Maui.Controls.Maps</c>.
    /// </summary>
    bool IsNativeMapSupported { get; }

    /// <summary>
    /// Checks whether the Android Google Maps API key is configured (non-placeholder),
    /// returning an optional warning message if configuration is incomplete.
    /// </summary>
    string? GetConfigurationWarning();
}
