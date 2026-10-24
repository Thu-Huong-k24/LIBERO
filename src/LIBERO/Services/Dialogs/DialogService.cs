using LIBERO.ViewModels.Base;
using LIBERO.ViewModels.Dialogs;

namespace LIBERO.Services.Dialogs;

public sealed class DialogService : ViewModelBase, IDialogService
{
    private DialogViewModelBase? _activeDialog;
    private TaskCompletionSource<bool>? _completion;

    public DialogViewModelBase? ActiveDialog
    {
        get => _activeDialog;
        private set => SetProperty(ref _activeDialog, value);
    }

    public Task<bool> ShowAsync(DialogViewModelBase dialog)
    {
        CancelActive();

        var completion = new TaskCompletionSource<bool>();
        _completion = completion;
        dialog.CloseRequested += OnCloseRequested;
        ActiveDialog = dialog;
        return completion.Task;
    }

    public Task<bool> ConfirmAsync(string title, string message, string confirmText = "Xác nhận", string cancelText = "Hủy", bool isDanger = false)
        => ShowAsync(new ConfirmDialogViewModel(title, message, confirmText, cancelText, isDanger));

    public Task ShowMessageAsync(string title, string message, string closeText = "Đóng")
        => ShowAsync(new MessageDialogViewModel(title, message, closeText));

    public void CancelActive()
    {
        if (_activeDialog != null)
        {
            OnCloseRequested(false);
        }
    }

    private void OnCloseRequested(bool result)
    {
        var dialog = _activeDialog;
        if (dialog != null)
        {
            dialog.CloseRequested -= OnCloseRequested;
        }

        var completion = _completion;
        _completion = null;
        ActiveDialog = null;
        completion?.TrySetResult(result);
    }
}
