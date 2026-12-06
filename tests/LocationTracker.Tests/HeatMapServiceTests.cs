using LocationTracker.Models;
using LocationTracker.Services;
using Xunit;

namespace LocationTracker.Tests;

public sealed class HeatMapServiceTests
{
    private readonly HeatMapService _sut = new();

    [Fact]
    public void BuildHeatMapCells_ReturnsEmpty_WhenNoRecordsProvided()
    {
        IReadOnlyList<HeatMapCell> cells = _sut.BuildHeatMapCells([]);

        Assert.Empty(cells);
    }

    [Fact]
    public void BuildHeatMapCells_ThrowsArgumentNullException_WhenRecordsIsNull()
    {
        Assert.Throws<ArgumentNullException>(() => _sut.BuildHeatMapCells(null!));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-50.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void BuildHeatMapCells_ThrowsArgumentOutOfRangeException_ForInvalidCellSize(double cellSizeMeters)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _sut.BuildHeatMapCells([], cellSizeMeters));
    }

    [Fact]
    public void BuildHeatMapCells_ClassifiesSingleSampleAsLowBlue()
    {
        LocationRecord sample = CreateRecord(37.3349, -122.0090);

        IReadOnlyList<HeatMapCell> cells = _sut.BuildHeatMapCells([sample]);

        HeatMapCell cell = Assert.Single(cells);
        Assert.Equal(1, cell.SampleCount);
        Assert.Equal(HeatMapDensityLevel.Low, cell.DensityLevel);
        Assert.Equal("#2196F3", cell.FillColorHex);
        Assert.Equal(sample.Latitude, cell.CentroidLatitude, precision: 6);
        Assert.Equal(sample.Longitude, cell.CentroidLongitude, precision: 6);
    }

    [Fact]
    public void BuildHeatMapCells_GroupsNearbyPointsIntoSingleCellWithCentroid()
    {
        List<LocationRecord> cluster =
        [
            CreateRecord(37.33490, -122.00900),
            CreateRecord(37.33492, -122.00902),
            CreateRecord(37.33494, -122.00904)
        ];

        IReadOnlyList<HeatMapCell> cells = _sut.BuildHeatMapCells(cluster, cellSizeMeters: 100.0);

        HeatMapCell cell = Assert.Single(cells);
        Assert.Equal(3, cell.SampleCount);
        Assert.Equal(37.33492, cell.CentroidLatitude, precision: 5);
        Assert.Equal(-122.00902, cell.CentroidLongitude, precision: 5);
    }

    [Fact]
    public void BuildHeatMapCells_AssignsLowMediumHighColorsAndAscendingRenderOrder()
    {
        List<LocationRecord> records = [];

        // Low-density cell (1 sample)
        records.Add(CreateRecord(37.3300, -122.0100));

        // Medium-density cell (3 samples, ~1 km away)
        for (int i = 0; i < 3; i++)
        {
            records.Add(CreateRecord(37.3400, -122.0100));
        }

        // High-density cell (6 samples, ~2 km away)
        for (int i = 0; i < 6; i++)
        {
            records.Add(CreateRecord(37.3500, -122.0100));
        }

        IReadOnlyList<HeatMapCell> cells = _sut.BuildHeatMapCells(records, cellSizeMeters: 75.0);

        Assert.Equal(3, cells.Count);

        // Ordered ascending so red renders on top of orange and blue.
        Assert.Equal(1, cells[0].SampleCount);
        Assert.Equal(HeatMapDensityLevel.Low, cells[0].DensityLevel);
        Assert.Equal("#2196F3", cells[0].FillColorHex);

        Assert.Equal(3, cells[1].SampleCount);
        Assert.Equal(HeatMapDensityLevel.Medium, cells[1].DensityLevel);
        Assert.Equal("#FF9800", cells[1].FillColorHex);

        Assert.Equal(6, cells[2].SampleCount);
        Assert.Equal(HeatMapDensityLevel.High, cells[2].DensityLevel);
        Assert.Equal("#E53935", cells[2].FillColorHex);

        Assert.True(cells[0].FillOpacity < cells[1].FillOpacity);
        Assert.True(cells[1].FillOpacity < cells[2].FillOpacity);
        Assert.True(cells[0].RadiusMeters < cells[1].RadiusMeters);
        Assert.True(cells[1].RadiusMeters < cells[2].RadiusMeters);
    }

    [Fact]
    public void BuildHeatMapCells_IgnoresInvalidRecordsGracefully()
    {
        List<LocationRecord> records =
        [
            CreateRecord(double.NaN, 0.0),
            CreateRecord(120.0, 0.0),
            CreateRecord(37.3349, -122.0090)
        ];

        IReadOnlyList<HeatMapCell> cells = _sut.BuildHeatMapCells(records);

        HeatMapCell cell = Assert.Single(cells);
        Assert.Equal(1, cell.SampleCount);
    }

    private static LocationRecord CreateRecord(double latitude, double longitude) =>
        new()
        {
            Latitude = latitude,
            Longitude = longitude,
            Accuracy = 5.0,
            TimestampUtc = DateTime.UtcNow
        };
}
