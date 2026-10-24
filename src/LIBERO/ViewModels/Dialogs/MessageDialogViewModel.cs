using System.Windows.Input;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Dialogs;

public sealed class MessageDialogViewModel : DialogViewModelBase
{
    public MessageDialogViewModel(string title, string message, string closeText)
        : base(title)
    {
        Message = message;
        CloseText = closeText;
        CloseCommand = new RelayCommand(_ => Close(true));
    }

    public string Message { get; }
    public string CloseText { get; }
    public ICommand CloseCommand { get; }
}
