using System.ComponentModel;
using LocationTracker.Models;
using LocationTracker.ViewModels;
#if ANDROID || IOS || MACCATALYST
using Microsoft.Maui.Controls.Maps;
using Microsoft.Maui.Maps;
using MauiMap = Microsoft.Maui.Controls.Maps.Map;
#endif

namespace LocationTracker.Views;

/// <summary>
/// Displays the full-screen native map with density-based heat map circles and compact tracking controls.
/// </summary>
public partial class MainView : ContentPage
{
    private const double DefaultMapRadiusMeters = 600.0;

    private readonly MainViewModel _viewModel;
    private LocationRecord? _lastCenteredLocation;

#if ANDROID || IOS || MACCATALYST
    private readonly MauiMap _nativeMap;
    private readonly Dictionary<string, (Circle Circle, HeatMapCell Cell)> _renderedCircles = new(StringComparer.Ordinal);
#if ANDROID
    private bool _isAndroidMapReady;
#endif
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="MainView"/> class.
    /// </summary>
    /// <param name="viewModel">Injected ViewModel managing GPS, SQLite, and heat map state.</param>
    public MainView(MainViewModel viewModel)
    {
        InitializeComponent();

        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        BindingContext = _viewModel;

#if ANDROID || IOS || MACCATALYST
        _nativeMap = new MauiMap
        {
            MapType = MapType.Street,
            IsZoomEnabled = true,
            IsScrollEnabled = true,
            // Wait until location permission is verified before enabling native blue dot on Android.
            IsShowingUser = false
        };
        _nativeMap.HandlerChanged += OnNativeMapHandlerChanged;
        MapHost.Content = _nativeMap;
#else
        MapHost.Content = CreateUnsupportedMapFallbackView();
#endif

        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _viewModel.CenterMapRequested += OnCenterMapRequested;
    }

    /// <inheritdoc />
    protected override async void OnAppearing()
    {
        base.OnAppearing();

        try
        {
            await _viewModel.InitializeAsync();
            SyncUserLocationIndicator();
            SyncHeatMapCircles(forceRebuild: false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"MainView initialization error: {ex.Message}");
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HeatMapCells))
        {
            MainThread.BeginInvokeOnMainThread(() => SyncHeatMapCircles(forceRebuild: false));
        }
        else if (e.PropertyName == nameof(MainViewModel.HasLocationPermission))
        {
            MainThread.BeginInvokeOnMainThread(SyncUserLocationIndicator);
        }
    }

    private void OnCenterMapRequested(object? sender, LocationRecord record)
    {
        MainThread.BeginInvokeOnMainThread(() => CenterMapOnRecord(record));
    }

    private void SyncUserLocationIndicator()
    {
#if ANDROID || IOS || MACCATALYST
        if (_nativeMap.IsShowingUser != _viewModel.HasLocationPermission)
        {
            _nativeMap.IsShowingUser = _viewModel.HasLocationPermission;
        }
#endif
    }

    private void CenterMapOnRecord(LocationRecord record)
    {
        _lastCenteredLocation = record;

#if ANDROID || IOS || MACCATALYST
        if (_nativeMap.Handler is null)
        {
            return;
        }
#if ANDROID
        if (!_isAndroidMapReady)
        {
            return;
        }
#endif
        Location target = new(record.Latitude, record.Longitude);
        MapSpan span = MapSpan.FromCenterAndRadius(target, Distance.FromMeters(DefaultMapRadiusMeters));
        _nativeMap.MoveToRegion(span);
#endif
    }

#if ANDROID || IOS || MACCATALYST
    private void OnNativeMapHandlerChanged(object? sender, EventArgs e)
    {
#if ANDROID
        _isAndroidMapReady = false;
        if (_nativeMap.Handler?.PlatformView is Android.Gms.Maps.MapView mapView)
        {
            // Defer camera centering and heat circle sync until GoogleMap completes OnMapReady.
            mapView.GetMapAsync(new AndroidMapReadyCallback(OnAndroidMapReady));
        }
#else
        if (_nativeMap.Handler is not null && _lastCenteredLocation is not null)
        {
            CenterMapOnRecord(_lastCenteredLocation);
        }
#endif
    }

#if ANDROID
    private void OnAndroidMapReady(Android.Gms.Maps.GoogleMap googleMap)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            // Keep Google attribution and native +/- zoom buttons visible above the bottom control card.
            googleMap.UiSettings.ZoomControlsEnabled = true;
            float density = (float)DeviceDisplay.Current.MainDisplayInfo.Density;
            int bottomPaddingPx = (int)Math.Round(148.0f * density);
            googleMap.SetPadding(0, 0, 0, bottomPaddingPx);

            _isAndroidMapReady = true;
            SyncUserLocationIndicator();
            SyncHeatMapCircles(forceRebuild: true);

            if (_lastCenteredLocation is not null)
            {
                CenterMapOnRecord(_lastCenteredLocation);
            }
        });
    }

    private sealed class AndroidMapReadyCallback : Java.Lang.Object, Android.Gms.Maps.IOnMapReadyCallback
    {
        private readonly Action<Android.Gms.Maps.GoogleMap> _onReady;

        public AndroidMapReadyCallback(Action<Android.Gms.Maps.GoogleMap> onReady)
        {
            _onReady = onReady;
        }

        public void OnMapReady(Android.Gms.Maps.GoogleMap googleMap)
        {
            _onReady(googleMap);
        }
    }
#endif

    /// <summary>
    /// Updates heat map circles on the existing native map instance without recreating the map.
    /// Changed circles are replaced rather than mutated in place to ensure native Android sync.
    /// </summary>
    private void SyncHeatMapCircles(bool forceRebuild)
    {
#if ANDROID
        if (!_isAndroidMapReady)
        {
            return;
        }
#endif
        IReadOnlyList<HeatMapCell> cells = _viewModel.HeatMapCells;

        if (cells.Count == 0 || forceRebuild)
        {
            if (_nativeMap.MapElements.Count > 0)
            {
                _nativeMap.MapElements.Clear();
            }

            _renderedCircles.Clear();

            if (cells.Count == 0)
            {
                return;
            }
        }

        HashSet<string> activeKeys = new(cells.Count, StringComparer.Ordinal);
        foreach (HeatMapCell cell in cells)
        {
            activeKeys.Add(cell.CellKey);
        }

        List<string> staleKeys = [];
        foreach (string key in _renderedCircles.Keys)
        {
            if (!activeKeys.Contains(key))
            {
                staleKeys.Add(key);
            }
        }

        foreach (string staleKey in staleKeys)
        {
            if (_renderedCircles.TryGetValue(staleKey, out var entry))
            {
                _nativeMap.MapElements.Remove(entry.Circle);
                _renderedCircles.Remove(staleKey);
            }
        }

        foreach (HeatMapCell cell in cells)
        {
            if (_renderedCircles.TryGetValue(cell.CellKey, out var existing))
            {
                if (HasVisualChange(existing.Cell, cell))
                {
                    _nativeMap.MapElements.Remove(existing.Circle);
                    Circle updated = CreateCircle(cell);
                    _renderedCircles[cell.CellKey] = (updated, cell);
                    _nativeMap.MapElements.Add(updated);
                }
            }
            else
            {
                Circle circle = CreateCircle(cell);
                _renderedCircles[cell.CellKey] = (circle, cell);
                _nativeMap.MapElements.Add(circle);
            }
        }
    }

    private static bool HasVisualChange(HeatMapCell previous, HeatMapCell current)
    {
        return previous.SampleCount != current.SampleCount ||
               previous.DensityLevel != current.DensityLevel ||
               Math.Abs(previous.CentroidLatitude - current.CentroidLatitude) > 1e-6 ||
               Math.Abs(previous.CentroidLongitude - current.CentroidLongitude) > 1e-6;
    }

    private static Circle CreateCircle(HeatMapCell cell)
    {
        Color fillColor = Color.FromArgb(cell.FillColorHex).WithAlpha((float)cell.FillOpacity);
        Color strokeColor = Color.FromArgb(cell.StrokeColorHex)
            .WithAlpha((float)Math.Min(1.0, cell.FillOpacity + 0.20));

        return new Circle
        {
            Center = new Location(cell.CentroidLatitude, cell.CentroidLongitude),
            Radius = Distance.FromMeters(cell.RadiusMeters),
            StrokeWidth = 2f,
            StrokeColor = strokeColor,
            FillColor = fillColor
        };
    }
#else
    private void SyncHeatMapCircles(bool forceRebuild)
    {
        // Native Map control is unavailable on Windows; ViewModel state and SQLite remain active.
    }

    private static View CreateUnsupportedMapFallbackView()
    {
        return new Grid
        {
            BackgroundColor = Color.FromArgb("#F3F1FA"),
            Padding = new Thickness(24),
            Children =
            {
                new VerticalStackLayout
                {
                    VerticalOptions = LayoutOptions.Center,
                    HorizontalOptions = LayoutOptions.Center,
                    Spacing = 10,
                    MaximumWidthRequest = 420,
                    Children =
                    {
                        new Label
                        {
                            Text = "Native Map Preview Unavailable on Windows",
                            FontSize = 18,
                            FontAttributes = FontAttributes.Bold,
                            TextColor = Color.FromArgb("#512BD4"),
                            HorizontalTextAlignment = TextAlignment.Center
                        },
                        new Label
                        {
                            Text = "Microsoft.Maui.Controls.Maps renders Google Maps on Android and Apple Maps on iOS. SQLite persistence, GPS simulation/collection, and heat map calculations remain operational.",
                            FontSize = 13,
                            TextColor = Color.FromArgb("#4A4A4A"),
                            HorizontalTextAlignment = TextAlignment.Center
                        }
                    }
                }
            }
        };
    }
#endif
}
