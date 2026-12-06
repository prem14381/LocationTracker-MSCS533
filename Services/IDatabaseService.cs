using LocationTracker.Models;

namespace LocationTracker.Services;

/// <summary>
/// Defines asynchronous local persistence operations for recorded geographical locations.
/// </summary>
public interface IDatabaseService : IAsyncDisposable
{
    /// <summary>
    /// Ensures the SQLite connection is opened and required tables are created.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel initialization before completion.</param>
    Task InitializeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Inserts a validated location sample into the local database.
    /// </summary>
    /// <param name="record">The location sample to persist.</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The number of database rows inserted.</returns>
    Task<int> InsertLocationAsync(LocationRecord record, CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves all persisted location samples ordered from oldest to newest.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A read-only list of saved <see cref="LocationRecord"/> entries.</returns>
    Task<IReadOnlyList<LocationRecord>> GetAllLocationsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Retrieves the most recent location samples ordered from newest to oldest.
    /// </summary>
    /// <param name="limit">Maximum number of recent records to return (must be greater than zero).</param>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>A read-only list containing up to <paramref name="limit"/> recent records.</returns>
    Task<IReadOnlyList<LocationRecord>> GetRecentLocationsAsync(int limit, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the total number of persisted location samples.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The total row count in the location table.</returns>
    Task<int> GetLocationCountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Deletes all saved location records from the local database.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the operation.</param>
    /// <returns>The number of rows removed.</returns>
    Task<int> ClearAllLocationsAsync(CancellationToken cancellationToken = default);
}
