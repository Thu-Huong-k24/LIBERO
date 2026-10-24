using System.Text.Json.Serialization;

namespace LIBERO.Contracts.Books;

/// <summary>Định dạng export kho sách (UC-13 [A4]: Excel/CSV).</summary>
[JsonConverter(typeof(JsonStringEnumConverter))]
public enum BookExportFormat
{
    Excel,
    Csv
}
