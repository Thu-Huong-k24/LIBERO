using System.Windows.Input;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Dialogs;

/// <summary>Hộp thoại nhập lý do khóa tài khoản (BR-30: bắt buộc có lý do).</summary>
public sealed class LockReasonDialogViewModel : DialogViewModelBase
{
    private string _reason = string.Empty;
    private string _reasonError = string.Empty;

    public LockReasonDialogViewModel(string userName) : base("Khóa tài khoản")
    {
        Message = $"Tài khoản của {userName} sẽ không thể đăng nhập, mượn hoặc đặt giữ sách cho tới khi được mở khóa.";
        ConfirmCommand = new RelayCommand(_ => Confirm());
        CancelCommand = new RelayCommand(_ => Close(false));
    }

    public string Message { get; }

    public ICommand ConfirmCommand { get; }

    public ICommand CancelCommand { get; }

    public string Reason
    {
        get => _reason;
        set
        {
            if (SetProperty(ref _reason, value) && _reasonError.Length > 0)
            {
                ReasonError = string.Empty;
            }
        }
    }

    public string ReasonError
    {
        get => _reasonError;
        private set => SetProperty(ref _reasonError, value);
    }

    private void Confirm()
    {
        if (string.IsNullOrWhiteSpace(_reason))
        {
            ReasonError = "Nhập lý do khóa tài khoản.";
            return;
        }

        Close(true);
    }
}
