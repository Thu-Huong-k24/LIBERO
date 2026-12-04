using System.Windows.Input;
using LIBERO.Models;
using LIBERO.ViewModels.Base;

namespace LIBERO.ViewModels.Pages;

/// <summary>
/// Cơ sở cho trang tải dữ liệu bất đồng bộ: trạng thái đang tải, lỗi (kèm nút thử lại) và hủy lần tải cũ
/// khi có lần tải mới. Lớp con gọi StartLoad() sau khi khởi tạo xong và cài đặt LoadCoreAsync.
/// </summary>
public abstract class AsyncPageViewModelBase : PageViewModelBase
{
    private CancellationTokenSource? _loadCancellation;
    private bool _isLoading;
    private string _errorMessage = string.Empty;

    protected AsyncPageViewModelBase()
    {
        RetryCommand = new RelayCommand(_ => StartLoad());
    }

    public ICommand RetryCommand { get; }

    public bool IsLoading
    {
        get => _isLoading;
        private set
        {
            if (SetProperty(ref _isLoading, value))
            {
                OnLoadingChanged();
            }
        }
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
                OnLoadingChanged();
            }
        }
    }

    public bool HasError => _errorMessage.Length > 0;

    /// <summary>Tải dữ liệu và gán vào thuộc tính của trang. Lỗi ném ra sẽ hiển thị ở trạng thái lỗi của trang.</summary>
    protected abstract Task LoadCoreAsync(CancellationToken cancellationToken);

    /// <summary>Gọi lại khi IsLoading hoặc HasError đổi, để lớp con báo đổi các thuộc tính như IsEmpty.</summary>
    protected virtual void OnLoadingChanged()
    {
    }

    protected void StartLoad() => _ = LoadAsync();

    protected async Task LoadAsync()
    {
        _loadCancellation?.Cancel();
        var cancellation = new CancellationTokenSource();
        _loadCancellation = cancellation;

        ErrorMessage = string.Empty;
        IsLoading = true;
        try
        {
            await LoadCoreAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            // Một lần tải mới thay thế lần tải này: bình thường
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_loadCancellation, cancellation))
            {
                // Lỗi do dịch vụ báo (ServiceResult thất bại) đã có thông báo tiếng Việt đúng ngữ cảnh: dùng nguyên văn.
                ErrorMessage = ex is ServiceFailureException
                    ? ex.Message
                    : "Không tải được dữ liệu. " + ex.Message;
            }
        }
        finally
        {
            if (ReferenceEquals(_loadCancellation, cancellation))
            {
                IsLoading = false;
            }
        }
    }
}
