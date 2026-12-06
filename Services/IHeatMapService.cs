using LocationTracker.Models;

namespace LocationTracker.Services;

/// <summary>
/// Generates density-clustered geographical heat map cells from raw location history.
/// </summary>
public interface IHeatMapService
{
    /// <summary>
    /// Groups raw location samples into geographical grid cells and calculates relative density,
    /// color tiers, opacity, and circle radii.
    /// </summary>
    /// <param name="records">The recorded GPS samples to aggregate.</param>
    /// <param name="cellSizeMeters">Grid cell size in meters used for spatial clustering.</param>
    /// <returns>
    /// A read-only list of <see cref="HeatMapCell"/> instances ordered from lowest to highest density
    /// so high-density cells render above lower-density neighbors.
    /// </returns>
    IReadOnlyList<HeatMapCell> BuildHeatMapCells(
        IEnumerable<LocationRecord> records,
        double cellSizeMeters = HeatMapService.DefaultCellSizeMeters);
}
