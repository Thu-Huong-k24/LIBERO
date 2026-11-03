namespace LIBERO.ViewModels.Reader;

/// <summary>Một lựa chọn trong ô lọc (tên hiển thị + giá trị; Value = null nghĩa là "Tất cả").</summary>
public sealed record FilterOption<T>(string Title, T Value);
