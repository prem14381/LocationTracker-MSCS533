namespace LocationTracker.Services;

/// <summary>
/// Displays native modal alerts and confirmations using the active MAUI Shell or Window page.
/// </summary>
public sealed class DialogService : IDialogService
{
    /// <inheritdoc />
    public Task<bool> ConfirmAsync(string title, string message, string acceptText, string cancelText)
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            Page? page = GetActivePage();
            if (page is null)
            {
                return false;
            }

            return await page.DisplayAlertAsync(title, message, acceptText, cancelText);
        });
    }

    /// <inheritdoc />
    public Task ShowAlertAsync(string title, string message, string cancelText = "OK")
    {
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            Page? page = GetActivePage();
            if (page is not null)
            {
                await page.DisplayAlertAsync(title, message, cancelText);
            }
        });
    }

    private static Page? GetActivePage()
    {
        if (Shell.Current is not null)
        {
            return Shell.Current;
        }

        return Application.Current?.Windows.FirstOrDefault()?.Page;
    }
}
