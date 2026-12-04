using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LIBERO.Api.Data.Configurations;

internal static class ConfigurationHelpers
{
    /// <summary>
    /// Cột <c>timestamptz … DEFAULT CURRENT_TIMESTAMP</c>. Giá trị CLR mặc định (<c>default</c>) nghĩa là
    /// "để DB gán"; mã nghiệp vụ nên gán thời điểm tường minh khi cần (hạn trả, hết hạn…).
    /// </summary>
    public static PropertyBuilder<DateTimeOffset> DefaultNow(this PropertyBuilder<DateTimeOffset> property) =>
        property.HasDefaultValueSql("CURRENT_TIMESTAMP");

    /// <summary>
    /// Giữ default của schema trong DDL nhưng luôn ghi giá trị của entity. Không dùng cho cột mà giá trị CLR
    /// mặc định trùng sentinel của EF (bool true, enum…): nếu để EF coi "false" là chưa gán thì nó sẽ bỏ qua
    /// giá trị và DB điền <c>TRUE</c>, một lỗi âm thầm.
    /// </summary>
    public static PropertyBuilder<T> DefaultSql<T>(this PropertyBuilder<T> property, string sql) =>
        property.HasDefaultValueSql(sql).ValueGeneratedNever();
}
