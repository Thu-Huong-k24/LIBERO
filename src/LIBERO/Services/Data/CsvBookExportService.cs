using System.Globalization;
using System.IO;
using System.Text;
using LIBERO.Models;

namespace LIBERO.Services.Data;

public sealed class CsvBookExportService : IBookExportService
{
    public async Task<ServiceResult> ExportCsvAsync(IReadOnlyList<Book> books, string path, CancellationToken cancellationToken = default)
    {
        try
        {
            var builder = new StringBuilder();
            builder.AppendLine("Tên sách,ISBN,Tác giả,Thể loại,Tổng bản,Khả dụng,Vị trí");
            foreach (var book in books)
            {
                builder.AppendLine(string.Join(',',
                    Escape(book.Title),
                    Escape(book.Isbn),
                    Escape(book.Author),
                    Escape(book.Category),
                    book.TotalCopies.ToString(CultureInfo.InvariantCulture),
                    book.AvailableCopies.ToString(CultureInfo.InvariantCulture),
                    Escape(book.Shelf)));
            }

            // BOM để Excel mở đúng tiếng Việt
            await File.WriteAllTextAsync(path, builder.ToString(), new UTF8Encoding(true), cancellationToken);
            return ServiceResult.Ok($"Đã xuất {books.Count} đầu sách ra file CSV.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ServiceResult.Fail("Không ghi được file: " + ex.Message);
        }
    }

    private static string Escape(string value)
        => value.Contains(',') || value.Contains('"') || value.Contains('\n') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
}
