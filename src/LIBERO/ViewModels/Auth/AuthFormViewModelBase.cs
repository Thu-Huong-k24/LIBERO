using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Auth;

/// <summary>Cơ sở cho các biểu mẫu xác thực: trạng thái "đang xử lý" và lỗi chung từ dịch vụ.</summary>
public abstract class AuthFormViewModelBase : ViewModelBase
{
    private bool _isBusy;
    private string _generalError = string.Empty;

    public bool IsBusy
    {
        get => _isBusy;
        protected set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsNotBusy));
                OnBusyChanged();
            }
        }
    }

    /// <summary>Dùng để khóa nút gửi khi đang xử lý.</summary>
    public bool IsNotBusy => !_isBusy;

    /// <summary>Lỗi không gắn với một ô cụ thể (vd. phản hồi của dịch vụ).</summary>
    public string GeneralError
    {
        get => _generalError;
        protected set
        {
            if (SetProperty(ref _generalError, value))
            {
                OnPropertyChanged(nameof(HasGeneralError));
            }
        }
    }

    public bool HasGeneralError => !string.IsNullOrEmpty(_generalError);

    protected virtual void OnBusyChanged()
    {
    }
}
