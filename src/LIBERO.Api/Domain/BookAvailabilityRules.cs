using LIBERO.Contracts.Books;

namespace LIBERO.Api.Domain;

/// <summary>
/// Quy tắc phân loại trạng thái hiển thị của đầu sách theo số bản khả dụng N (FR-CAT-05, BR-08):
/// N &gt; 3 → Available; 1 ≤ N ≤ 3 → Limited; N = 0 → Unavailable.
/// </summary>
public static class BookAvailabilityRules
{
    public static BookAvailabilityStatus GetStatus(int availableCopies) => availableCopies switch
    {
        > 3 => BookAvailabilityStatus.Available,
        >= 1 => BookAvailabilityStatus.Limited,
        _ => BookAvailabilityStatus.Unavailable
    };
}
