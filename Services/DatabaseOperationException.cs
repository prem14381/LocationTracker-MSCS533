namespace LocationTracker.Services;

/// <summary>
/// Represents an error that occurred while initializing or querying the local SQLite database.
/// </summary>
public sealed class DatabaseOperationException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DatabaseOperationException"/> class.
    /// </summary>
    /// <param name="message">A human-readable description of the database failure.</param>
    /// <param name="innerException">The underlying SQLite or I/O exception.</param>
    public DatabaseOperationException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
