namespace LocationTracker.Services;

/// <summary>
/// Abstracts user confirmation and alert prompts away from ViewModels for testability.
/// </summary>
public interface IDialogService
{
    /// <summary>
    /// Displays a modal confirmation prompt and returns whether the user accepted.
    /// </summary>
    Task<bool> ConfirmAsync(string title, string message, string acceptText, string cancelText);

    /// <summary>
    /// Displays an informational alert dialog to the user.
    /// </summary>
    Task ShowAlertAsync(string title, string message, string cancelText = "OK");
}
