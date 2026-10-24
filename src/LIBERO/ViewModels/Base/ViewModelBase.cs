using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace LIBERO.ViewModels.Base;

/// <summary>
/// Lớp cơ sở cho mọi ViewModel: hỗ trợ INotifyPropertyChanged.
/// </summary>
public abstract class ViewModelBase : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    /// <summary>
    /// Gán giá trị cho trường và báo thay đổi nếu giá trị khác. Trả về true nếu có thay đổi.
    /// </summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
