namespace LIBERO.Services.Dialogs;

/// <summary>Hộp thoại chọn/lưu file của hệ điều hành (tách khỏi ViewModel để dễ thay thế khi kiểm thử).</summary>
public interface IFileDialogService
{
    /// <summary>Chọn ảnh bìa (JPG/PNG/WEBP, tối đa 5 MB). Trả về null nếu hủy hoặc file không hợp lệ (error có lý do).</summary>
    string? PickImage(out string? error);

    /// <summary>Chọn nơi lưu file CSV. Trả về null nếu hủy.</summary>
    string? PickSaveCsv(string suggestedFileName);
}
