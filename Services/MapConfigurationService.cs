namespace LocationTracker.Services;

/// <summary>
/// Inspects runtime platform capabilities and Android Google Maps manifest metadata.
/// </summary>
public sealed class MapConfigurationService : IMapConfigurationService
{
    private const string PlaceholderApiKey = "YOUR_GOOGLE_MAPS_ANDROID_API_KEY";

    /// <inheritdoc />
    public bool IsNativeMapSupported =>
#if ANDROID || IOS || MACCATALYST
        true;
#else
        false;
#endif

    /// <inheritdoc />
    public string? GetConfigurationWarning()
    {
#if ANDROID
        try
        {
            var context = Android.App.Application.Context;
            var packageManager = context.PackageManager;
            string? packageName = context.PackageName;

            if (packageManager is null || string.IsNullOrWhiteSpace(packageName))
            {
                return null;
            }

#pragma warning disable CA1422 // SupportedOSPlatformVersion is 24.0; PackageInfoFlags.MetaData remains valid on API 24-32.
            var appInfo = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? packageManager.GetApplicationInfo(
                    packageName,
                    Android.Content.PM.PackageManager.ApplicationInfoFlags.Of((long)Android.Content.PM.PackageInfoFlags.MetaData))
                : packageManager.GetApplicationInfo(packageName, Android.Content.PM.PackageInfoFlags.MetaData);
#pragma warning restore CA1422

            string? apiKey = appInfo.MetaData?.GetString("com.google.android.geo.API_KEY");
            if (string.IsNullOrWhiteSpace(apiKey) ||
                string.Equals(apiKey, PlaceholderApiKey, StringComparison.Ordinal) ||
                apiKey.Contains("${", StringComparison.Ordinal))
            {
                return "Google Maps API key placeholder detected. Add your key in LocalSecrets.props to display Android map tiles.";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Failed to inspect Android Google Maps metadata: {ex.Message}");
            return "Unable to verify Google Maps API key configuration in AndroidManifest.xml.";
        }

        return null;
#elif WINDOWS
        return "Native MAUI Maps is not supported on Windows; map rendering is disabled on this platform while tracking logic remains active.";
#else
        return null;
#endif
    }
}
