using LIBERO.Api.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace LIBERO.Api.Notifications;

/// <summary>
/// Xếp email vào bảng <c>email_outbox</c> (D-29). Ghi <b>ngay</b> bằng một câu <c>INSERT … ON CONFLICT DO NOTHING</c> trong giao dịch đang mở của
/// người gọi (không đợi <c>SaveChanges</c>): trùng <c>dedupe_key</c> chỉ làm câu lệnh bỏ qua dòng, không ném lỗi và không làm hỏng
/// giao dịch nghiệp vụ như một vi phạm unique lúc lưu sẽ làm. Giao dịch rollback thì dòng email cũng mất.
/// Phải gọi trong transaction: ngoài transaction, dòng email sẽ commit riêng dù nghiệp vụ sau đó thất bại, nên bị từ chối.
/// </summary>
public sealed class OutboxEmailSender(LiberoDbContext db) : IEmailSender
{
    private const string InsertSql = """
        INSERT INTO email_outbox (user_id, to_address, subject, body, dedupe_key)
        VALUES (@user_id, @to_address, @subject, @body, @dedupe_key)
        ON CONFLICT (dedupe_key) WHERE dedupe_key IS NOT NULL DO NOTHING
        """;

    public async Task<bool> QueueAsync(EmailMessage message, CancellationToken ct = default)
    {
        message.Validate();
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("OutboxEmailSender phải được gọi trong transaction đang mở của giao dịch nghiệp vụ.");

        var inserted = await db.Database.ExecuteSqlRawAsync(InsertSql,
        [
            new NpgsqlParameter("user_id", NpgsqlDbType.Bigint) { Value = message.UserId is { } id ? (long)id : DBNull.Value },
            new NpgsqlParameter("to_address", NpgsqlDbType.Varchar) { Value = message.To.Trim() },
            new NpgsqlParameter("subject", NpgsqlDbType.Varchar) { Value = message.Subject },
            new NpgsqlParameter("body", NpgsqlDbType.Text) { Value = message.Body },
            new NpgsqlParameter("dedupe_key", NpgsqlDbType.Varchar) { Value = (object?)message.DedupeKey ?? DBNull.Value }
        ], ct);
        return inserted == 1;
    }
}
