using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Slml.Examples.TestLab.Models;

internal abstract class ObservableModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        Notify(property);
    }

    protected void Notify(string? property) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
