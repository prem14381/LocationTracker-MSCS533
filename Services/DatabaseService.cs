using LocationTracker.Models;
using SQLite;

namespace LocationTracker.Services;

/// <summary>
/// Provides thread-safe, asynchronous SQLite persistence for <see cref="LocationRecord"/> entries
/// using <c>sqlite-net-pcl</c>.
/// </summary>
public sealed class DatabaseService : IDatabaseService
{
    /// <summary>
    /// Standard SQLite database file name stored in the platform application data directory.
    /// </summary>
    public const string DatabaseFileName = "locationtracker.db3";

    private const SQLiteOpenFlags OpenFlags =
        SQLiteOpenFlags.ReadWrite |
        SQLiteOpenFlags.Create |
        SQLiteOpenFlags.SharedCache;

    private readonly string _databasePath;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private SQLiteAsyncConnection? _connection;
    private bool _isDisposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseService"/> class.
    /// </summary>
    /// <param name="databasePath">Full file path to the SQLite database file.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="databasePath"/> is null or whitespace.</exception>
    public DatabaseService(string databasePath)
    {
        if (string.IsNullOrWhiteSpace(databasePath))
        {
            throw new ArgumentException("Database path must be a non-empty file path.", nameof(databasePath));
        }

        _databasePath = databasePath;
    }

    /// <inheritdoc />
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        ThrowIfDisposed();
        cancellationToken.ThrowIfCancellationRequested();

        if (_connection is not null)
        {
            return;
        }

        await _initializationLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_connection is not null)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            string? directory = Path.GetDirectoryName(_databasePath);
            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            SQLiteAsyncConnection connection = new(_databasePath, OpenFlags);
            await connection.CreateTableAsync<LocationRecord>().ConfigureAwait(false);
            _connection = connection;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseOperationException(
                $"Failed to initialize SQLite database at '{_databasePath}'.",
                ex);
        }
        finally
        {
            _initializationLock.Release();
        }
    }

    /// <inheritdoc />
    public async Task<int> InsertLocationAsync(LocationRecord record, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(record);

        if (!record.IsValid())
        {
            throw new ArgumentException(
                "LocationRecord contains invalid coordinates, accuracy, or timestamp.",
                nameof(record));
        }

        SQLiteAsyncConnection connection = await GetInitializedConnectionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            // Normalize timestamps to UTC before persisting so cross-timezone queries remain consistent.
            record.TimestampUtc = record.TimestampUtc.Kind == DateTimeKind.Utc
                ? record.TimestampUtc
                : record.TimestampUtc.ToUniversalTime();

            return await connection.InsertAsync(record).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseOperationException("Failed to insert location record into SQLite.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LocationRecord>> GetAllLocationsAsync(CancellationToken cancellationToken = default)
    {
        SQLiteAsyncConnection connection = await GetInitializedConnectionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            List<LocationRecord> records = await connection
                .Table<LocationRecord>()
                .OrderBy(r => r.TimestampUtc)
                .ToListAsync()
                .ConfigureAwait(false);

            return records;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseOperationException("Failed to retrieve location records from SQLite.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<LocationRecord>> GetRecentLocationsAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be greater than zero.");
        }

        SQLiteAsyncConnection connection = await GetInitializedConnectionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            List<LocationRecord> records = await connection
                .Table<LocationRecord>()
                .OrderByDescending(r => r.TimestampUtc)
                .Take(limit)
                .ToListAsync()
                .ConfigureAwait(false);

            return records;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseOperationException("Failed to retrieve recent location records from SQLite.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<int> GetLocationCountAsync(CancellationToken cancellationToken = default)
    {
        SQLiteAsyncConnection connection = await GetInitializedConnectionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await connection.Table<LocationRecord>().CountAsync().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseOperationException("Failed to count saved location records in SQLite.", ex);
        }
    }

    /// <inheritdoc />
    public async Task<int> ClearAllLocationsAsync(CancellationToken cancellationToken = default)
    {
        SQLiteAsyncConnection connection = await GetInitializedConnectionAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await connection.DeleteAllAsync<LocationRecord>().ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new DatabaseOperationException("Failed to clear location history from SQLite.", ex);
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_isDisposed)
        {
            return;
        }

        _isDisposed = true;

        if (_connection is not null)
        {
            await _connection.CloseAsync().ConfigureAwait(false);
            _connection = null;
        }

        _initializationLock.Dispose();
    }

    private async Task<SQLiteAsyncConnection> GetInitializedConnectionAsync(CancellationToken cancellationToken)
    {
        await InitializeAsync(cancellationToken).ConfigureAwait(false);
        return _connection ?? throw new DatabaseOperationException("SQLite connection is unavailable after initialization.");
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_isDisposed, this);
    }
}
