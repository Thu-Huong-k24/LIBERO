using System.Globalization;
using System.Text;
using System.Text.Json;
using LIBERO.Contracts.Admin;
using LIBERO.Helpers;
using LIBERO.Models;
using LIBERO.Services.Data;
using ContractPagedAudit = LIBERO.Contracts.Common.PagedResult<LIBERO.Contracts.Admin.AuditLogDto>;

namespace LIBERO.Services.Api;

/// <summary>
/// BE-108 (nối UI): tab Audit log của màn Cấu hình hệ thống đọc <c>GET /api/admin/audit-logs</c> (CONTRACT_MAPPING #45, UC-15, BR-36).
/// Bật cùng cờ <c>Api:UseConfig</c> với phần cấu hình; tắt cờ thì dùng <see cref="MockAuditLogService"/>.
/// <list type="bullet">
/// <item>Máy chủ chỉ phân trang, không lọc (D-16). Không đặt bộ lọc: phân trang thẳng trên máy chủ. Có bộ lọc (từ khóa, nhóm, kết quả):
/// tải hết các trang (tối đa <see cref="ApiPaging.MaxItems"/> dòng) rồi lọc và phân trang phía máy khách.</item>
/// <item>Hợp đồng không có "nhóm" và "thành công/thất bại": suy ra từ <c>TargetType</c> và tên hành động
/// (<see cref="CategoryOf"/>, <see cref="IsFailure"/>).</item>
/// <item><c>Detail</c> là JSON <c>{ before, after, note }</c>: đổi thành câu dễ đọc (<see cref="FormatDetail"/>).</item>
/// </list>
/// </summary>
public sealed class ApiAuditLogService(ApiClient api) : IAuditLogService
{
    public const string Path = "api/admin/audit-logs";
    public const string SystemActorName = "Hệ thống";
    public const string InvalidResponseMessage = "Máy chủ trả về nhật ký không hợp lệ. Vui lòng thử lại.";

    public async Task<ServiceResult<PagedResult<AuditLogEntry>>> GetEntriesAsync(AuditQuery query, CancellationToken cancellationToken = default)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, ApiPaging.PageSize);
        var page = Math.Max(1, query.Page);
        var hasFilter = !string.IsNullOrWhiteSpace(query.Keyword) || query.Category is not null || query.SuccessOnly is not null;

        if (!hasFilter)
        {
            var result = await api.GetAsync<ContractPagedAudit>(
                $"{Path}?page={page.ToString(CultureInfo.InvariantCulture)}&pageSize={pageSize.ToString(CultureInfo.InvariantCulture)}", cancellationToken);
            if (!result.IsSuccess)
                return result.Failure!.ToServiceResult<PagedResult<AuditLogEntry>>();
            if (result.Value?.Items is null)
                return ServiceResult<PagedResult<AuditLogEntry>>.Fail(InvalidResponseMessage);

            var dto = result.Value;
            // Trang vượt quá tổng (vd. sau khi đổi cỡ trang): kéo về trang cuối như mock.
            var lastPage = Math.Max(1, (int)Math.Ceiling(dto.TotalCount / (double)pageSize));
            if (dto.Items.Count == 0 && dto.TotalCount > 0 && page > lastPage)
                return await GetEntriesAsync(query with { Page = lastPage }, cancellationToken);

            return ServiceResult<PagedResult<AuditLogEntry>>.Ok(
                new PagedResult<AuditLogEntry>(dto.Items.Select(Map).ToList(), dto.TotalCount, page, pageSize));
        }

        var fetched = await ApiPaging.FetchAllAsync<AuditLogDto>(
            api,
            p => $"{Path}?page={p.ToString(CultureInfo.InvariantCulture)}&pageSize={ApiPaging.PageSize}",
            dto => checked((int)dto.AuditId),
            $"Nhật ký quá dài để lọc (hơn {ApiPaging.MaxItems} dòng). Bỏ bộ lọc để xem theo trang.",
            cancellationToken);
        if (!fetched.IsSuccess)
            return fetched.Failure!.ToServiceResult<PagedResult<AuditLogEntry>>();

        var filtered = fetched.Value!
            .Select(Map)
            .Where(e => TextSearch.MatchesAny(query.Keyword, e.ActorId, e.ActorName, e.Action, e.Target, e.Detail))
            .Where(e => query.Category is null || e.Category == query.Category)
            .Where(e => query.SuccessOnly is null || e.Success == query.SuccessOnly)
            .ToList(); // máy chủ đã trả mới nhất trước

        var pageCount = Math.Max(1, (int)Math.Ceiling(filtered.Count / (double)pageSize));
        var clamped = Math.Clamp(page, 1, pageCount);
        return ServiceResult<PagedResult<AuditLogEntry>>.Ok(new PagedResult<AuditLogEntry>(
            filtered.Skip((clamped - 1) * pageSize).Take(pageSize).ToList(), filtered.Count, clamped, pageSize));
    }

    /// <summary>DTO của Contracts → model UI. Hành động của hệ thống (không có người thực hiện) hiện là "Hệ thống".</summary>
    public static AuditLogEntry Map(AuditLogDto dto) => new(
        Id: dto.AuditId.ToString(CultureInfo.InvariantCulture),
        Time: dto.CreatedAt.LocalDateTime,
        ActorId: dto.UserCode ?? "—",
        ActorName: dto.UserName ?? SystemActorName,
        Category: CategoryOf(dto.TargetType, dto.Action),
        Action: dto.Action,
        Target: string.Join(" ", new[] { dto.TargetType, dto.TargetId }.Where(x => !string.IsNullOrWhiteSpace(x))),
        Detail: FormatDetail(dto.Detail),
        Success: !IsFailure(dto.Action, dto.Detail));

    /// <summary>Nhóm hiển thị: đổi mật khẩu thuộc "Bảo mật"; còn lại theo loại đối tượng.</summary>
    public static AuditCategory CategoryOf(string? targetType, string action)
    {
        if (action.Contains("mật khẩu", StringComparison.OrdinalIgnoreCase) || action.Contains("đăng nhập", StringComparison.OrdinalIgnoreCase))
            return AuditCategory.Security;
        return targetType switch
        {
            "User" => AuditCategory.Account,
            "SystemConfig" => AuditCategory.Config,
            "Loan" or "Fine" => AuditCategory.Borrowing,
            "Reservation" => AuditCategory.Reservation,
            "Book" or "BookCopy" => AuditCategory.Inventory,
            _ => AuditCategory.Security
        };
    }

    /// <summary>Thất bại khi tên hành động chứa "thất bại" (vd. "Đổi mật khẩu thất bại") hoặc chi tiết ghi <c>result: "Thất bại"</c> (gửi email thử).</summary>
    public static bool IsFailure(string action, string? detail)
    {
        if (action.Contains("thất bại", StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.IsNullOrWhiteSpace(detail))
            return false;
        try
        {
            using var doc = JsonDocument.Parse(detail);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                   && doc.RootElement.TryGetProperty("result", out var r)
                   && r.ValueKind == JsonValueKind.String
                   && string.Equals(r.GetString(), "Thất bại", StringComparison.OrdinalIgnoreCase);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    /// <summary>
    /// <c>{ before: {a: 1}, after: {a: 2}, note: "..." }</c> → <c>a: 1 → 2; ...</c>. Chỉ liệt kê trường đổi giá trị.
    /// Không đọc được JSON thì trả nguyên văn.
    /// </summary>
    public static string FormatDetail(string? detail)
    {
        if (string.IsNullOrWhiteSpace(detail))
            return string.Empty;
        try
        {
            using var doc = JsonDocument.Parse(detail);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return detail;

            var parts = new List<string>();
            if (root.TryGetProperty("before", out var before) && root.TryGetProperty("after", out var after)
                && before.ValueKind == JsonValueKind.Object && after.ValueKind == JsonValueKind.Object)
            {
                foreach (var field in after.EnumerateObject())
                {
                    var old = before.TryGetProperty(field.Name, out var b) ? Text(b) : "—";
                    var now = Text(field.Value);
                    if (old != now)
                        parts.Add($"{field.Name}: {old} → {now}");
                }
            }
            else if (root.TryGetProperty("after", out var onlyAfter) && onlyAfter.ValueKind == JsonValueKind.Object)
            {
                parts.AddRange(onlyAfter.EnumerateObject().Select(f => $"{f.Name}: {Text(f.Value)}"));
            }

            foreach (var field in root.EnumerateObject())
            {
                if (field.Name is "before" or "after" or "note")
                    continue;
                if (field.Value.ValueKind is JsonValueKind.Null)
                    continue;
                parts.Add($"{field.Name}: {Text(field.Value)}");
            }

            if (root.TryGetProperty("note", out var note) && note.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(note.GetString()))
                parts.Add(note.GetString()!);

            return parts.Count == 0 ? string.Empty : string.Join("; ", parts);
        }
        catch (JsonException)
        {
            return detail;
        }
    }

    private static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? string.Empty,
        JsonValueKind.Null => "—",
        JsonValueKind.Object or JsonValueKind.Array => value.GetRawText(),
        _ => value.GetRawText()
    };
}
