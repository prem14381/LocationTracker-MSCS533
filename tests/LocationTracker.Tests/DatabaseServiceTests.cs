using LocationTracker.Models;
using LocationTracker.Services;
using Xunit;

namespace LocationTracker.Tests;

public sealed class DatabaseServiceTests : IAsyncLifetime
{
    private readonly string _tempDirectory;
    private readonly string _databasePath;
    private DatabaseService _databaseService = null!;

    public DatabaseServiceTests()
    {
        _tempDirectory = Path.Combine(
            Path.GetTempPath(),
            "LocationTrackerTests",
            Guid.NewGuid().ToString("N"));
        _databasePath = Path.Combine(_tempDirectory, DatabaseService.DatabaseFileName);
    }

    public async Task InitializeAsync()
    {
        _databaseService = new DatabaseService(_databasePath);
        await _databaseService.InitializeAsync();
    }

    public async Task DisposeAsync()
    {
        await _databaseService.DisposeAsync();

        if (Directory.Exists(_tempDirectory))
        {
            Directory.Delete(_tempDirectory, recursive: true);
        }
    }

    [Fact]
    public void Constructor_ThrowsArgumentException_ForBlankPath()
    {
        Assert.Throws<ArgumentException>(() => new DatabaseService(" "));
    }

    [Fact]
    public async Task InitializeAsync_CreatesDatabaseFileAndIsIdempotent()
    {
        await Task.WhenAll(
            _databaseService.InitializeAsync(),
            _databaseService.InitializeAsync());

        Assert.True(File.Exists(_databasePath));
        Assert.Equal(0, await _databaseService.GetLocationCountAsync());
    }

    [Fact]
    public async Task InsertAndRetrieve_PersistsCoordinatesAccuracyAndUtcTimestamp()
    {
        DateTime localTime = new(2026, 12, 5, 10, 0, 0, DateTimeKind.Local);
        LocationRecord record = new()
        {
            Latitude = 37.3349,
            Longitude = -122.0090,
            Accuracy = 6.5,
            TimestampUtc = localTime
        };

        int rows = await _databaseService.InsertLocationAsync(record);
        IReadOnlyList<LocationRecord> all = await _databaseService.GetAllLocationsAsync();

        Assert.Equal(1, rows);
        Assert.True(record.Id > 0);
        LocationRecord stored = Assert.Single(all);
        Assert.Equal(37.3349, stored.Latitude, precision: 6);
        Assert.Equal(-122.0090, stored.Longitude, precision: 6);
        Assert.Equal(6.5, stored.Accuracy);
        Assert.Equal(localTime.ToUniversalTime(), stored.TimestampUtc);
    }

    [Fact]
    public async Task GetRecentLocationsAsync_ReturnsNewestFirstUpToLimit()
    {
        DateTime baseTime = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);
        for (int i = 0; i < 5; i++)
        {
            await _databaseService.InsertLocationAsync(new LocationRecord
            {
                Latitude = 37.30 + (i * 0.01),
                Longitude = -122.00,
                Accuracy = null,
                TimestampUtc = baseTime.AddMinutes(i)
            });
        }

        IReadOnlyList<LocationRecord> recent = await _databaseService.GetRecentLocationsAsync(2);

        Assert.Equal(2, recent.Count);
        Assert.Equal(37.34, recent[0].Latitude, precision: 4);
        Assert.Equal(37.33, recent[1].Latitude, precision: 4);
    }

    [Fact]
    public async Task ClearAllLocationsAsync_DeletesAllPersistedRecords()
    {
        await _databaseService.InsertLocationAsync(new LocationRecord
        {
            Latitude = 40.7128,
            Longitude = -74.0060,
            Accuracy = 8.0,
            TimestampUtc = DateTime.UtcNow
        });

        Assert.Equal(1, await _databaseService.GetLocationCountAsync());

        await _databaseService.ClearAllLocationsAsync();

        Assert.Equal(0, await _databaseService.GetLocationCountAsync());
        Assert.Empty(await _databaseService.GetAllLocationsAsync());
    }

    [Fact]
    public async Task RecordsPersist_AcrossDatabaseServiceRestarts()
    {
        await _databaseService.InsertLocationAsync(new LocationRecord
        {
            Latitude = 51.5074,
            Longitude = -0.1278,
            Accuracy = 12.0,
            TimestampUtc = DateTime.UtcNow
        });

        await _databaseService.DisposeAsync();

        await using DatabaseService reopenedService = new(_databasePath);
        IReadOnlyList<LocationRecord> restored = await reopenedService.GetAllLocationsAsync();

        LocationRecord record = Assert.Single(restored);
        Assert.Equal(51.5074, record.Latitude, precision: 4);
        Assert.Equal(-0.1278, record.Longitude, precision: 4);
    }

    [Fact]
    public async Task InsertLocationAsync_RejectsInvalidRecord()
    {
        LocationRecord invalid = new()
        {
            Latitude = 99.0,
            Longitude = 0.0,
            TimestampUtc = DateTime.UtcNow
        };

        await Assert.ThrowsAsync<ArgumentException>(() => _databaseService.InsertLocationAsync(invalid));
    }
}
