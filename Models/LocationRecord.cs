using SQLite;

namespace LocationTracker.Models;

/// <summary>
/// Represents a single geographical location sample persisted in the local SQLite database.
/// </summary>
[Table("LocationRecords")]
public class LocationRecord
{
    /// <summary>
    /// Gets or sets the unique auto-incremented primary key.
    /// </summary>
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    /// <summary>
    /// Gets or sets the WGS-84 latitude in decimal degrees (-90.0 to 90.0).
    /// </summary>
    public double Latitude { get; set; }

    /// <summary>
    /// Gets or sets the WGS-84 longitude in decimal degrees (-180.0 to 180.0).
    /// </summary>
    public double Longitude { get; set; }

    /// <summary>
    /// Gets or sets the horizontal accuracy radius in meters, if reported by the platform provider.
    /// </summary>
    public double? Accuracy { get; set; }

    /// <summary>
    /// Gets or sets the UTC timestamp when this location sample was captured.
    /// </summary>
    [Indexed]
    public DateTime TimestampUtc { get; set; }

    /// <summary>
    /// Validates whether the coordinates and timestamp represent a valid geographical sample.
    /// </summary>
    /// <returns><c>true</c> if latitude, longitude, accuracy, and timestamp are valid; otherwise <c>false</c>.</returns>
    public bool IsValid()
    {
        if (double.IsNaN(Latitude) || double.IsInfinity(Latitude) || Latitude < -90.0 || Latitude > 90.0)
        {
            return false;
        }

        if (double.IsNaN(Longitude) || double.IsInfinity(Longitude) || Longitude < -180.0 || Longitude > 180.0)
        {
            return false;
        }

        if (Accuracy.HasValue && (double.IsNaN(Accuracy.Value) || double.IsInfinity(Accuracy.Value) || Accuracy.Value < 0.0))
        {
            return false;
        }

        return TimestampUtc != default;
    }
}
