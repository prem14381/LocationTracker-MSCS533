using LocationTracker.Services;

namespace LocationTracker;

/// <summary>
/// Root MAUI application managing the main window lifecycle and safe background tracking shutdown.
/// </summary>
public partial class App : Application
{
    private readonly ILocationTrackingService _locationTrackingService;

    /// <summary>
    /// Initializes a new instance of the <see cref="App"/> class.
    /// </summary>
    /// <param name="locationTrackingService">Tracking service stopped safely on background transitions.</param>
    public App(ILocationTrackingService locationTrackingService)
    {
        InitializeComponent();
        _locationTrackingService = locationTrackingService ?? throw new ArgumentNullException(nameof(locationTrackingService));
    }

    /// <inheritdoc />
    protected override Window CreateWindow(IActivationState? activationState)
    {
        Window window = new(new AppShell());

        // Stop foreground GPS tracking safely when the app moves to the background (not on permission dialogs).
        window.Stopped += OnWindowStopped;
        window.Destroying += OnWindowDestroying;

        return window;
    }

    private async void OnWindowStopped(object? sender, EventArgs e)
    {
        try
        {
            await _locationTrackingService.StopTrackingAsync();
        }
        catch (Exception ex)
        {
            // Ensure lifecycle shutdown does not crash the host process.
            System.Diagnostics.Debug.WriteLine($"Error stopping tracking on background transition: {ex.Message}");
        }
    }

    private void OnWindowDestroying(object? sender, EventArgs e)
    {
        if (sender is Window window)
        {
            window.Stopped -= OnWindowStopped;
            window.Destroying -= OnWindowDestroying;
        }

        _ = _locationTrackingService.StopTrackingAsync();
    }
}
