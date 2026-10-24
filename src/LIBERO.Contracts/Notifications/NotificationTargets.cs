namespace LIBERO.Contracts.Notifications;

/// <summary>
/// Giá trị cho <see cref="NotificationDto.TargetScreen"/> và <see cref="NotificationDto.TargetTab"/>, lấy từ các
/// điều hướng <c>go:[màn hình, id, tab]</c> trong prototype. PROVISIONAL (quyết định D-17).
/// </summary>
public static class NotificationTargets
{
    // Màn hình
    public const string Dashboard = "dash";
    public const string BookDetail = "detail";   // TargetRefId = BookId
    public const string Reservations = "res";
    public const string Loans = "loans";
    public const string Desk = "desk";
    public const string Books = "books";
    public const string Users = "users";
    public const string Reports = "rep";
    public const string Config = "cfg";

    // Tab: Loans
    public const string LoansActive = "active";
    public const string LoansHistory = "history";
    public const string LoansFines = "fines";

    // Tab: Desk
    public const string DeskBorrow = "borrow";
    public const string DeskReturn = "return";
    public const string DeskReservations = "reservations";

    // Tab: Config
    public const string ConfigBusiness = "business";
    public const string ConfigSmtp = "smtp";
    public const string ConfigAudit = "audit";
}
