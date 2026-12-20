using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ApexPost.Branch.Mvvm;

/// <summary>
/// Our own INotifyPropertyChanged base (no MVVM NuGet library, as the assignment asks). <see cref="SetProperty{T}"/> changes a
/// field only when the value is different and then tells the bindings; [CallerMemberName] fills in the property name.
/// </summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Sets the field and raises PropertyChanged. Returns false (and does nothing) when the value did not change.</summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
