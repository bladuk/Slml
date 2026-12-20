using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Slml.Core.Binding;

/// <summary>
/// A base class for binding models that publish property change notifications.
/// </summary>
public abstract class ObservableModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// Updates a backing field and raises a notification when its value changes.
    /// Returns true if the field changed.
    /// </summary>
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        Notify(propertyName);
        return true;
    }

    /// <summary>
    /// Raises a notification for a property, using the caller's member name by default.
    /// Pass null or an empty name to notify listeners of all properties.
    /// </summary>
    protected void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
