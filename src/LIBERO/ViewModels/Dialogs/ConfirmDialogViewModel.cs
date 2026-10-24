using System.Windows.Input;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Dialogs;

public sealed class ConfirmDialogViewModel : DialogViewModelBase
{
    public ConfirmDialogViewModel(string title, string message, string confirmText, string cancelText, bool isDanger)
        : base(title)
    {
        Message = message;
        ConfirmText = confirmText;
        CancelText = cancelText;
        IsDanger = isDanger;
        ConfirmCommand = new RelayCommand(_ => Close(true));
        CancelCommand = new RelayCommand(_ => Close(false));
    }

    public string Message { get; }
    public string ConfirmText { get; }
    public string CancelText { get; }
    public bool IsDanger { get; }
    public ICommand ConfirmCommand { get; }
    public ICommand CancelCommand { get; }
}
