using System.Windows.Input;
using LIBERO.Models;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Shell;

public sealed class ToastViewModel : ViewModelBase
{
    public ToastViewModel(ToastKind kind, string title, string message, Action dismiss)
    {
        Kind = kind;
        Title = title;
        Message = message;
        CloseCommand = new RelayCommand(_ => dismiss());
    }

    public ToastKind Kind { get; }
    public string Title { get; }
    public string Message { get; }
    public ICommand CloseCommand { get; }
}
