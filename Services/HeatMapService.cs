using System.Globalization;
using LocationTracker.Models;

namespace LocationTracker.Services;

/// <summary>
/// Implements a grid-based spatial clustering and density normalization algorithm for
/// rendering geographical heat maps on native .NET MAUI Maps.
/// </summary>
public sealed class HeatMapService : IHeatMapService
{
    /// <summary>
    /// Default geographical grid bucket width in meters.
    /// </summary>
    public const double DefaultCellSizeMeters = 75.0;

    private const double MetersPerDegreeLatitude = 111_320.0;
    private const double MinCosineLatitude = 0.15;
    private const double MediumDensityThreshold = 0.34;
    private const double HighDensityThreshold = 0.67;

    /// <inheritdoc />
    public IReadOnlyList<HeatMapCell> BuildHeatMapCells(
        IEnumerable<LocationRecord> records,
        double cellSizeMeters = DefaultCellSizeMeters)
    {
        ArgumentNullException.ThrowIfNull(records);

        if (double.IsNaN(cellSizeMeters) || double.IsInfinity(cellSizeMeters) || cellSizeMeters <= 0.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cellSizeMeters),
                "Cell size in meters must be a positive finite number.");
        }

        double latStepDegrees = cellSizeMeters / MetersPerDegreeLatitude;
        Dictionary<string, GridAccumulator> buckets = new(StringComparer.Ordinal);

        foreach (LocationRecord record in records)
        {
            if (record is null || !record.IsValid())
            {
                continue;
            }

            // Compute latitude band index and adjust longitude step by cos(latitude)
            // so grid cells stay approximately square regardless of distance from the equator.
            int latIndex = (int)Math.Floor(record.Latitude / latStepDegrees);
            double bandCenterLat = (latIndex + 0.5) * latStepDegrees;
            double cosLat = Math.Max(MinCosineLatitude, Math.Cos(bandCenterLat * Math.PI / 180.0));
            double lonStepDegrees = latStepDegrees / cosLat;
            int lonIndex = (int)Math.Floor(record.Longitude / lonStepDegrees);

            string cellKey = string.Create(CultureInfo.InvariantCulture, $"{latIndex}:{lonIndex}");

            if (!buckets.TryGetValue(cellKey, out GridAccumulator? accumulator))
            {
                accumulator = new GridAccumulator(cellKey);
                buckets[cellKey] = accumulator;
            }

            accumulator.Add(record.Latitude, record.Longitude);
        }

        if (buckets.Count == 0)
        {
            return Array.Empty<HeatMapCell>();
        }

        int maxSampleCount = 0;
        foreach (GridAccumulator bucket in buckets.Values)
        {
            if (bucket.Count > maxSampleCount)
            {
                maxSampleCount = bucket.Count;
            }
        }

        List<HeatMapCell> cells = new(buckets.Count);
        double baseRadiusMeters = Math.Clamp(cellSizeMeters * 0.85, 35.0, 250.0);

        foreach (GridAccumulator bucket in buckets.Values)
        {
            (double normalizedDensity, HeatMapDensityLevel level) = ClassifyDensity(bucket.Count, maxSampleCount);
            (string fillHex, string strokeHex, double opacity, double radiusScale) = GetVisualStyling(level, normalizedDensity);

            cells.Add(new HeatMapCell
            {
                CellKey = bucket.CellKey,
                CentroidLatitude = bucket.SumLatitude / bucket.Count,
                CentroidLongitude = bucket.SumLongitude / bucket.Count,
                SampleCount = bucket.Count,
                NormalizedDensity = normalizedDensity,
                DensityLevel = level,
                RadiusMeters = baseRadiusMeters * radiusScale,
                FillColorHex = fillHex,
                StrokeColorHex = strokeHex,
                FillOpacity = opacity
            });
        }

        // Order ascending by density so high-density red circles render on top of overlapping neighbors.
        cells.Sort((left, right) => left.SampleCount.CompareTo(right.SampleCount));
        return cells;
    }

    private static (double NormalizedDensity, HeatMapDensityLevel Level) ClassifyDensity(int count, int maxCount)
    {
        if (maxCount <= 1)
        {
            // A lone sample or uniform 1-sample cells represent baseline low activity rather than a hot spot.
            return (0.25, HeatMapDensityLevel.Low);
        }

        if (maxCount == 2)
        {
            return count >= 2
                ? (0.55, HeatMapDensityLevel.Medium)
                : (0.25, HeatMapDensityLevel.Low);
        }

        double normalized = Math.Clamp((double)count / maxCount, 0.0, 1.0);

        if (normalized >= HighDensityThreshold)
        {
            return (normalized, HeatMapDensityLevel.High);
        }

        if (normalized >= MediumDensityThreshold)
        {
            return (normalized, HeatMapDensityLevel.Medium);
        }

        return (normalized, HeatMapDensityLevel.Low);
    }

    private static (string FillHex, string StrokeHex, double Opacity, double RadiusScale) GetVisualStyling(
        HeatMapDensityLevel level,
        double normalizedDensity)
    {
        return level switch
        {
            HeatMapDensityLevel.High => (
                "#E53935",
                "#B71C1C",
                Math.Clamp(0.55 + (normalizedDensity * 0.20), 0.55, 0.75),
                1.35),
            HeatMapDensityLevel.Medium => (
                "#FF9800",
                "#E65100",
                Math.Clamp(0.42 + (normalizedDensity * 0.16), 0.42, 0.58),
                1.12),
            _ => (
                "#2196F3",
                "#1565C0",
                Math.Clamp(0.32 + (normalizedDensity * 0.14), 0.32, 0.46),
                0.90)
        };
    }

    private sealed class GridAccumulator
    {
        public GridAccumulator(string cellKey)
        {
            CellKey = cellKey;
        }

        public string CellKey { get; }
        public int Count { get; private set; }
        public double SumLatitude { get; private set; }
        public double SumLongitude { get; private set; }

        public void Add(double latitude, double longitude)
        {
            Count++;
            SumLatitude += latitude;
            SumLongitude += longitude;
        }
    }
}
