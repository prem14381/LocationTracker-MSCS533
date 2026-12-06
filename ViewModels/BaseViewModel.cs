using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LocationTracker.ViewModels;

/// <summary>
/// Base class for ViewModels providing standard <see cref="INotifyPropertyChanged"/> support.
/// </summary>
public abstract class BaseViewModel : INotifyPropertyChanged
{
    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Updates a backing field and raises <see cref="PropertyChanged"/> if the value changed.
    /// </summary>
    protected bool SetProperty<T>(
        ref T backingStore,
        T value,
        [CallerMemberName] string propertyName = "")
    {
        if (EqualityComparer<T>.Default.Equals(backingStore, value))
        {
            return false;
        }

        backingStore = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    /// <summary>
    /// Raises <see cref="PropertyChanged"/> for the specified property name.
    /// </summary>
    protected void OnPropertyChanged([CallerMemberName] string propertyName = "")
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
