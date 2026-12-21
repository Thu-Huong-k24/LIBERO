using System.IO;
using System.Text;
using LIBERO.Data.Mock;
using LIBERO.Models;
using LIBERO.Services.Data;
using LIBERO.ViewModels.Librarian;
using static LIBERO.LogicTests.T;
using V = LIBERO.LogicTests.Phase7VmTests;

namespace LIBERO.LogicTests;

/// <summary>FR-BOOK-07 (phần đã hiện thực): xuất kho sách ra CSV ở client, theo bộ lọc hiện tại, không phân trang.</summary>
public static class BookExportTests
{
    public static void RunAll()
    {
        FR_BOOK_07_ExportCsv_AllBooks_NotPaged_WithBomAndHeader();
        FR_BOOK_07_ExportCsv_FollowsCurrentFilter();
        FR_BOOK_07_CsvBookExportService_EscapesCommaAndQuote_AndReportsWriteError();
    }

    private static ManageBooksViewModel NewVm(V.FakeToasts toasts)
    {
        MockDataSeed.Reset();
        var vm = new ManageBooksViewModel(new MockBookService(), new CsvBookExportService(), new V.FakeFiles(), toasts, new V.FakeNav(), new V.FakeDialogs());
        V.WaitFor(() => !vm.IsLoading);
        return vm;
    }

    private static string Export(ManageBooksViewModel vm, V.FakeToasts toasts)
    {
        var before = toasts.Shown.Count;
        vm.ExportCommand.Execute(null);
        V.WaitFor(() => toasts.Shown.Count > before);
        return V.FakeFiles.LastPath!;
    }

    private static void FR_BOOK_07_ExportCsv_AllBooks_NotPaged_WithBomAndHeader()
    {
        Group("FR-BOOK-07 · Xuất CSV toàn bộ kho, không phân trang");
        var toasts = new V.FakeToasts();
        var vm = NewVm(toasts);
        var total = MockDataSeed.Books.Count;
        Check(vm.Books.Count < total, "màn hình chỉ hiện một trang", $"{vm.Books.Count}/{total}");

        var path = Export(vm, toasts);
        try
        {
            var bytes = File.ReadAllBytes(path);
            Check(bytes.Length > 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF, "CSV có BOM để Excel đọc đúng tiếng Việt");
            var lines = File.ReadAllLines(path, Encoding.UTF8).Where(l => l.Length > 0).ToArray();
            Eq("Tên sách,ISBN,Tác giả,Thể loại,Tổng bản,Khả dụng,Vị trí", lines[0], "dòng tiêu đề đủ cột");
            Eq(total, lines.Length - 1, "xuất đủ mọi đầu sách, không chỉ trang đang xem");
            Check(toasts.Shown.Last().Kind == ToastKind.Success && toasts.Shown.Last().Message.Contains(total.ToString()), "toast thành công kèm số đầu sách", toasts.Shown.Last().Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void FR_BOOK_07_ExportCsv_FollowsCurrentFilter()
    {
        Group("FR-BOOK-07 · Xuất CSV theo bộ lọc hiện tại");
        var toasts = new V.FakeToasts();
        var vm = NewVm(toasts);
        var target = MockDataSeed.Books[0];
        vm.Keyword = target.Isbn;
        V.WaitFor(() => !vm.IsLoading && vm.Books.Count == 1);

        var path = Export(vm, toasts);
        try
        {
            var lines = File.ReadAllLines(path, Encoding.UTF8).Where(l => l.Length > 0).ToArray();
            Eq(2, lines.Length, "chỉ có tiêu đề và 1 đầu sách khớp bộ lọc");
            Check(lines[1].Contains(target.Isbn), "dòng dữ liệu là đúng đầu sách đang lọc", lines[1]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void FR_BOOK_07_CsvBookExportService_EscapesCommaAndQuote_AndReportsWriteError()
    {
        Group("FR-BOOK-07 · CsvBookExportService thoát ký tự đặc biệt, báo lỗi khi không ghi được");
        var book = new Book { Id = "X1", Title = "Sách, có \"ngoặc\"", Author = "Tác giả", Isbn = "978-0-00-000000-0", Category = "Thử" };
        var path = Path.Combine(Path.GetTempPath(), "libero-book-export-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            var ok = Await(new CsvBookExportService().ExportCsvAsync(new[] { book }, path));
            Check(ok.Success, "ghi được file");
            Check(File.ReadAllText(path, Encoding.UTF8).Contains("\"Sách, có \"\"ngoặc\"\"\""), "tên có dấu phẩy và ngoặc kép được bọc và nhân đôi ngoặc");
        }
        finally
        {
            File.Delete(path);
        }

        var bad = Await(new CsvBookExportService().ExportCsvAsync(new[] { book }, Path.Combine(Path.GetTempPath(), "khong-co-thu-muc-" + Guid.NewGuid().ToString("N"), "x.csv")));
        Check(!bad.Success && (bad.Message ?? "").StartsWith("Không ghi được file"), "thư mục không tồn tại: báo lỗi, không ném ngoại lệ", bad.Message);
    }
}
