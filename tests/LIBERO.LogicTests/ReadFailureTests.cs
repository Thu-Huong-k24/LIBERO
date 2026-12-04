using System.Reflection;
using LIBERO.Controls;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.ViewModels.Admin;
using LIBERO.ViewModels.Librarian;
using LIBERO.ViewModels.Reader;
using static LIBERO.LogicTests.T;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>
/// Phương thức ĐỌC của dịch vụ trả <see cref="ServiceResult{T}"/> để giao diện phân biệt "không có dữ liệu" với "không tải được"
/// (mất mạng, 500, 403…). Lỗi tải phải hiện ở trạng thái lỗi kèm Thử lại, không được hiện như danh sách rỗng hay "không đủ điều kiện".
/// </summary>
public static class ReadFailureTests
{
    private const string Down = "Không kết nối được máy chủ.";

    /// <summary>Bọc một dịch vụ mock; khi <see cref="Failing"/> trả lỗi cho mọi phương thức đọc có tên khớp <see cref="FailMethods"/>.</summary>
    public class FlakyProxy : DispatchProxy
    {
        private object _inner = null!;

        public bool Failing { get; set; }

        public HashSet<string> FailMethods { get; } = new();

        public static TService Create<TService>(TService inner, out FlakyProxy control) where TService : class
        {
            var proxy = Create<TService, FlakyProxy>();
            control = (FlakyProxy)(object)proxy;
            control._inner = inner;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (Failing && FailMethods.Contains(method!.Name))
            {
                var resultType = method.ReturnType.GetGenericArguments()[0]; // ServiceResult<T>
                var valueType = resultType.GetGenericArguments()[0];
                var value = valueType.IsValueType ? Activator.CreateInstance(valueType) : null;
                var failed = Activator.CreateInstance(resultType, false, value, Down)!;
                resultType.GetProperty(nameof(ServiceResult.ErrorCode))!.SetValue(failed, "NETWORK");
                return typeof(Task).GetMethod(nameof(Task.FromResult))!.MakeGenericMethod(resultType).Invoke(null, new[] { failed });
            }

            try
            {
                return method!.Invoke(_inner, args);
            }
            catch (TargetInvocationException ex)
            {
                throw ex.InnerException!;
            }
        }
    }

    public static void RunAll()
    {
        ValueOrThrowSemantics();
        PageShowsErrorNotEmptyList();
        PartialFailureInParallelLoad();
        BorrowDeskEligibilityFailure();
        AddEditBookLookupFailure();
    }

    private static void ValueOrThrowSemantics()
    {
        Group("Đọc dữ liệu · ValueOrThrow phân biệt không tìm thấy với lỗi tải");
        Eq("x", ServiceResult<string?>.Ok("x").ValueOrThrow(), "thành công trả giá trị");
        Check(ServiceResult<Book?>.Ok(null).ValueOrThrow() == null, "thành công với null = không tìm thấy, không ném lỗi");

        var failed = new ServiceResult<string>(false, null, Down) { ErrorCode = "NETWORK" };
        ServiceFailureException? caught = null;
        try { failed.ValueOrThrow(); } catch (ServiceFailureException ex) { caught = ex; }
        Check(caught != null, "thất bại ném ServiceFailureException");
        Eq(Down, caught?.Message, "mang thông báo của dịch vụ");
        Eq("NETWORK", caught?.ErrorCode, "mang mã lỗi của máy chủ");

        // Mock vẫn trả đúng hai trạng thái
        MockDataSeed.Reset();
        var books = new MockBookService();
        Check(Await(books.GetBookAsync("khong-co")).Success && Await(books.GetBookAsync("khong-co")).Value == null, "mock: sách không tồn tại = thành công, Value null");
    }

    private static void PageShowsErrorNotEmptyList()
    {
        Group("Đọc dữ liệu · trang tải lỗi hiện trạng thái lỗi, Thử lại phục hồi");
        MockDataSeed.Reset();
        var books = FlakyProxy.Create<IBookService>(new MockBookService(), out var flaky);
        flaky.Failing = true;
        flaky.FailMethods.Add(nameof(IBookService.GetBooksAsync));

        var vm = new BrowseBooksViewModel(books, new V.FakeNav(), null);
        V.WaitFor(() => vm.HasError);
        Check(vm.HasError, "lỗi tải → HasError");
        Eq(Down, vm.ErrorMessage, "thông báo của dịch vụ hiện nguyên văn (không thêm tiền tố chung)");
        Check(!vm.IsEmpty, "lỗi tải KHÔNG bị hiện như 'không có kết quả'");
        Eq(0, vm.Books.Count, "không có dòng nào");

        flaky.Failing = false;
        vm.RetryCommand.Execute(null);
        V.WaitFor(() => !vm.HasError && vm.Books.Count > 0);
        Check(!vm.HasError && vm.Books.Count > 0, "Thử lại sau khi mạng phục hồi → có dữ liệu");

        // Lỗi ở lần tải sau không để lại dữ liệu cũ gây hiểu nhầm là mới
        flaky.Failing = true;
        vm.RetryCommand.Execute(null);
        V.WaitFor(() => vm.HasError);
        Check(vm.HasError, "lỗi ở lần tải lại cũng báo lỗi");
    }

    private static void PartialFailureInParallelLoad()
    {
        Group("Đọc dữ liệu · trang tải song song: một nguồn lỗi là cả trang lỗi");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "AD0001";
        var users = FlakyProxy.Create<IUserService>(new MockUserService(), out var flaky);
        flaky.Failing = true;
        flaky.FailMethods.Add(nameof(IUserService.GetSummaryAsync)); // chỉ phần tóm tắt lỗi, danh sách vẫn tải được

        var vm = new UserManagementViewModel(users, new V.FakeDialogs(), new V.FakeToasts(), new V.FakeSession());
        V.WaitFor(() => vm.HasError);
        Check(vm.HasError && vm.ErrorMessage == Down, "tóm tắt lỗi → trang báo lỗi, không hiện số liệu thiếu");
        Eq(0, vm.Rows.Count, "không hiện danh sách khi trang đang ở trạng thái lỗi");
    }

    private static void BorrowDeskEligibilityFailure()
    {
        Group("Đọc dữ liệu · quầy mượn: lỗi kiểm tra thẻ không phải 'không đủ điều kiện'");
        MockDataSeed.Reset();
        MockDataSeed.CurrentUserId = "NV0007";
        var loans = FlakyProxy.Create<ILoanService>(new MockLoanService(), out var flaky);
        var toasts = new V.FakeToasts();
        var vm = new BorrowDeskViewModel(loans, toasts, new V.FakeDialogs());

        vm.MemberCode = "22520212"; // độc giả sạch, đủ điều kiện
        vm.VerifyMemberCommand.Execute(null); V.WaitFor(() => vm.IsEligible);
        Check(vm.IsEligible, "bình thường: độc giả đủ điều kiện");

        flaky.Failing = true;
        flaky.FailMethods.Add(nameof(ILoanService.GetBorrowEligibilityAsync));
        toasts.Shown.Clear();
        vm.VerifyMemberCommand.Execute(null); V.WaitFor(() => toasts.Shown.Count > 0);
        Check(toasts.Shown.Any(t => t.Kind == ToastKind.Danger && t.Message == Down), "lỗi tải báo toast lỗi với thông báo của dịch vụ");
        Check(!vm.IsEligible, "lỗi tải: không để kết quả cũ 'đủ điều kiện' còn hiệu lực");
        Check(!vm.HasIneligibleReason, "lỗi tải không bị hiện như lý do 'không đủ điều kiện'");
        Check(!vm.HasMember, "lỗi tải: không hiện thông tin độc giả như đã xác minh");
    }

    private static void AddEditBookLookupFailure()
    {
        Group("Đọc dữ liệu · tra cứu ISBN lỗi không bị coi là 'sách chưa có'");
        MockDataSeed.Reset();
        var books = FlakyProxy.Create<IBookService>(new MockBookService(), out var flaky);
        var vm = new AddEditBookViewModel(books, new V.FakeFiles(), new V.FakeToasts(), new V.FakeNav(), null);
        V.WaitFor(() => !vm.IsLoading);

        vm.Isbn = "9780132350884"; // có trong dữ liệu mẫu hoặc không đều được; kiểm tra nhánh lỗi
        flaky.Failing = true;
        flaky.FailMethods.Add(nameof(IBookService.GetBookByCodeAsync));
        vm.LookupCommand.Execute(null);
        V.WaitFor(() => vm.HasLookupNote);
        Eq(Down, vm.LookupNote, "ghi chú tra cứu là thông báo lỗi của dịch vụ");
        Check(vm.LookupKind == BadgeKind.Danger, "mức độ hiển thị là lỗi");
        Check(!vm.LookupNote.Contains("chưa có"), "không nói 'sách chưa có trong hệ thống' khi chưa biết");
    }
}
