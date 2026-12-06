namespace LocationTracker.Models;

/// <summary>
/// Represents an aggregated geographical grid cell used to render a density circle on the map.
/// </summary>
public sealed class HeatMapCell
{
    /// <summary>
    /// Gets or sets the deterministic grid key identifying the latitude/longitude bucket.
    /// </summary>
    public string CellKey { get; init; } = string.Empty;

    /// <summary>
    /// Gets or sets the centroid latitude (in decimal degrees) of all samples in this cell.
    /// </summary>
    public double CentroidLatitude { get; init; }

    /// <summary>
    /// Gets or sets the centroid longitude (in decimal degrees) of all samples in this cell.
    /// </summary>
    public double CentroidLongitude { get; init; }

    /// <summary>
    /// Gets or sets the total number of location samples grouped into this cell.
    /// </summary>
    public int SampleCount { get; init; }

    /// <summary>
    /// Gets or sets the normalized relative density in the range [0.0, 1.0].
    /// </summary>
    public double NormalizedDensity { get; init; }

    /// <summary>
    /// Gets or sets the discrete density classification for color styling.
    /// </summary>
    public HeatMapDensityLevel DensityLevel { get; init; }

    /// <summary>
    /// Gets or sets the circle radius in meters for map visualization.
    /// </summary>
    public double RadiusMeters { get; init; }

    /// <summary>
    /// Gets or sets the fill color as a 6-digit RGB hex string (for example, <c>#2196F3</c>).
    /// </summary>
    public string FillColorHex { get; init; } = "#2196F3";

    /// <summary>
    /// Gets or sets the stroke color as a 6-digit RGB hex string.
    /// </summary>
    public string StrokeColorHex { get; init; } = "#1565C0";

    /// <summary>
    /// Gets or sets the fill opacity in the range [0.0, 1.0].
    /// </summary>
    public double FillOpacity { get; init; }
}
