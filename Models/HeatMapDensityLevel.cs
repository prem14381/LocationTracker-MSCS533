namespace LocationTracker.Models;

/// <summary>
/// Categorizes relative geographical activity density for heat map color mapping.
/// </summary>
public enum HeatMapDensityLevel
{
    /// <summary>
    /// Low location density (rendered in blue).
    /// </summary>
    Low = 0,

    /// <summary>
    /// Medium location density (rendered in orange).
    /// </summary>
    Medium = 1,

    /// <summary>
    /// High location density (rendered in red).
    /// </summary>
    High = 2
}
