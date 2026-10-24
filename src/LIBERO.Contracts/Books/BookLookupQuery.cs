using System.ComponentModel.DataAnnotations;
using LIBERO.Contracts.Common;

namespace LIBERO.Contracts.Books;

/// <summary>
/// Tra cứu nhanh của thủ thư: theo ISBN (UC-13, BR-20) hoặc theo Barcode bản sao (UC-10 bước 4).
/// Phải cung cấp đúng một trong hai.
/// </summary>
public sealed class BookLookupQuery : IValidatableObject
{
    public string? Isbn { get; set; }

    public string? Barcode { get; set; }

    /// <summary>
    /// Chỉ dùng với <see cref="Isbn"/> tại màn hình Mượn (prototype cho quét "Barcode hoặc ISBN"). true = server chọn
    /// một bản sao có thể cho mượn và trả trong <c>BookLookupResultDto.Copy</c>. Ưu tiên bản đã giữ (Confirmed) cho
    /// chính <see cref="UserCode"/> (BR-07, BR-13); nếu không có thì bản Available có BookCopyId nhỏ nhất.
    /// Không có bản nào → 409 <c>BOOK_UNAVAILABLE</c>. Việc chọn không giữ chỗ: xung đột xử lý ở POST /api/loans (BR-39).
    /// </summary>
    public bool ForCheckout { get; set; }

    /// <summary>Mã thẻ độc giả đang được kiểm tra; chỉ có nghĩa khi <see cref="ForCheckout"/> = true.</summary>
    [StringLength(ValidationLimits.UserCodeMaxLength)]
    public string? UserCode { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hasIsbn = !string.IsNullOrWhiteSpace(Isbn);
        var hasBarcode = !string.IsNullOrWhiteSpace(Barcode);

        if (hasIsbn == hasBarcode)
        {
            yield return new ValidationResult(
                "Chỉ cung cấp một trong hai: Isbn hoặc Barcode.",
                new[] { nameof(Isbn), nameof(Barcode) });
        }

        if (ForCheckout && !hasIsbn)
        {
            yield return new ValidationResult(
                "ForCheckout chỉ dùng cùng Isbn.",
                new[] { nameof(ForCheckout) });
        }

        if (!ForCheckout && !string.IsNullOrWhiteSpace(UserCode))
        {
            yield return new ValidationResult(
                "UserCode chỉ dùng cùng ForCheckout.",
                new[] { nameof(UserCode) });
        }
    }
}
