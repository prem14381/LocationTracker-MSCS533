using LocationTracker.Models;
using Xunit;

namespace LocationTracker.Tests;

public sealed class LocationRecordTests
{
    [Fact]
    public void IsValid_ReturnsTrue_ForValidCoordinatesAndNullAccuracy()
    {
        LocationRecord record = new()
        {
            Latitude = 37.3349,
            Longitude = -122.0090,
            Accuracy = null,
            TimestampUtc = DateTime.UtcNow
        };

        Assert.True(record.IsValid());
    }

    [Theory]
    [InlineData(-90.1, 0.0)]
    [InlineData(90.1, 0.0)]
    [InlineData(0.0, -180.1)]
    [InlineData(0.0, 180.1)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(0.0, double.PositiveInfinity)]
    public void IsValid_ReturnsFalse_ForOutOfRangeOrNonFiniteCoordinates(double latitude, double longitude)
    {
        LocationRecord record = new()
        {
            Latitude = latitude,
            Longitude = longitude,
            Accuracy = 5.0,
            TimestampUtc = DateTime.UtcNow
        };

        Assert.False(record.IsValid());
    }

    [Fact]
    public void IsValid_ReturnsFalse_ForNegativeAccuracyOrDefaultTimestamp()
    {
        LocationRecord negativeAccuracy = new()
        {
            Latitude = 10.0,
            Longitude = 20.0,
            Accuracy = -1.0,
            TimestampUtc = DateTime.UtcNow
        };

        LocationRecord missingTimestamp = new()
        {
            Latitude = 10.0,
            Longitude = 20.0,
            Accuracy = 3.0,
            TimestampUtc = default
        };

        Assert.False(negativeAccuracy.IsValid());
        Assert.False(missingTimestamp.IsValid());
    }
}
