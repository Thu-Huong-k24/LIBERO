using System.Windows.Input;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Dialogs;

/// <summary>
/// Lớp cơ sở của mọi hộp thoại. Nút quay lại ở góc trên bên trái (BackCommand) luôn đóng với kết quả false,
/// giống prototype (người dùng click nhầm có thể thoát ra).
/// </summary>
public abstract class DialogViewModelBase : ViewModelBase
{
    protected DialogViewModelBase(string title)
    {
        Title = title;
        BackCommand = new RelayCommand(_ => Close(false));
    }

    public string Title { get; }

    public ICommand BackCommand { get; }

    /// <summary>DialogService lắng nghe để gỡ hộp thoại và trả kết quả.</summary>
    public event Action<bool>? CloseRequested;

    protected void Close(bool result) => CloseRequested?.Invoke(result);
}
