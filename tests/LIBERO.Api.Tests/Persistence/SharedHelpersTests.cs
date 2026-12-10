using LIBERO.Api.Domain;
using LIBERO.Api.Notifications;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Common;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace LIBERO.Api.Tests.Persistence;

/// <summary>
/// Refactor coupling/cohesion: các helper dùng chung thay cho mã chép ở nhiều module (phân trang, kiểm email, đầu ngày giờ VN,
/// cắt thông báo, xếp email an toàn). Vì nhiều module phụ thuộc vào chúng nên kiểm riêng ở đây.
/// </summary>
public class SharedHelpersTests
{
    // ---------- Paging (BR-45) ----------

    [Theory]
    [InlineData(1, 1, false, false)]
    [InlineData(1, 100, false, false)]
    [InlineData(0, 10, true, false)]
    [InlineData(1, 0, false, true)]
    [InlineData(1, 101, false, true)]
    [InlineData(-1, -1, true, true)]
    public void BR_45_Paging_CollectErrors_PageFrom1_PageSize1To100(int page, int pageSize, bool pageError, bool pageSizeError)
    {
        var errors = new Dictionary<string, string[]>();

        Paging.CollectErrors(page, pageSize, errors);

        Assert.Equal(pageError, errors.ContainsKey(nameof(PagedQuery.Page)));
        Assert.Equal(pageSizeError, errors.ContainsKey(nameof(PagedQuery.PageSize)));
        if (pageSizeError)
            Assert.Equal(Paging.PageSizeMessage, errors[nameof(PagedQuery.PageSize)].Single());
    }

    [Theory]
    [InlineData(1, 10, 25, true, 0)]
    [InlineData(3, 10, 25, true, 20)]
    [InlineData(4, 10, 25, false, 0)]
    [InlineData(1, 10, 0, false, 0)]
    [InlineData(int.MaxValue, 100, 5, false, 0)]
    public void BR_45_Paging_TryGetOffset_OutOfRangePage_IsEmpty(int page, int pageSize, int total, bool hasPage, int offset)
    {
        Assert.Equal(hasPage, Paging.TryGetOffset(page, pageSize, total, out var actual));
        Assert.Equal(offset, actual);
    }

    [Fact]
    public void BR_45_Paging_Empty_KeepsRealTotalCount()
    {
        var empty = Paging.Empty<int>(4, 10, 25);

        Assert.Empty(empty.Items);
        Assert.Equal((4, 10, 25), (empty.Page, empty.PageSize, empty.TotalCount));
    }

    // ---------- EmailAddressRules (BR-26) ----------

    [Theory]
    [InlineData("doc.gia@example.com", true)]
    [InlineData("  doc.gia@example.com  ", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    [InlineData("khong-phai-email", false)]
    [InlineData("Tên <a@example.com>", false)]
    public void BR_26_EmailAddressRules_IsValid(string? email, bool expected)
        => Assert.Equal(expected, EmailAddressRules.IsValid(email));

    [Fact]
    public void BR_26_EmailAddressRules_RespectsMaxLength()
    {
        var local = new string('a', 30);
        Assert.True(EmailAddressRules.IsValid($"{local}@example.com"));
        Assert.False(EmailAddressRules.IsValid($"{local}@example.com", maxLength: 20));
    }

    // ---------- VietnamCalendar (D-05) ----------

    [Fact]
    public void D_05_StartOfDayUtc_Is17hUtcOfPreviousDay()
    {
        var start = VietnamCalendar.StartOfDayUtc(new DateOnly(2026, 12, 11));

        Assert.Equal(new DateTimeOffset(2026, 12, 10, 17, 0, 0, TimeSpan.Zero), start);
        Assert.Equal(new DateOnly(2026, 12, 11), VietnamCalendar.ToLocalDate(start));
        Assert.Equal(new DateOnly(2026, 12, 10), VietnamCalendar.ToLocalDate(start.AddTicks(-1)));
    }

    // ---------- NotificationContent.FitMessage ----------

    [Fact]
    public void FitMessage_ShortMessage_Unchanged_LongMessage_CutTo500WithEllipsis()
    {
        Assert.Equal("ngắn", NotificationContent.FitMessage("ngắn"));

        var fitted = NotificationContent.FitMessage(new string('x', 600));
        Assert.Equal(500, fitted.Length);
        Assert.EndsWith("...", fitted);
        Assert.Equal(500, NotificationContent.FitMessage(new string('y', 500)).Length);
    }

    // ---------- EmailSenderExtensions.TryQueueAsync (D-29) ----------

    private sealed class RecordingSender(Exception? throwOnQueue = null) : IEmailSender
    {
        public List<EmailMessage> Queued { get; } = [];

        public Task<bool> QueueAsync(EmailMessage message, CancellationToken ct = default)
        {
            if (throwOnQueue is not null) throw throwOnQueue;
            Queued.Add(message);
            return Task.FromResult(true);
        }
    }

    private static EmailMessage Build(string to) => new(to, "Chủ đề", "Nội dung", DedupeKey: "k1");

    [Fact]
    public async Task D_29_TryQueue_ValidAddress_QueuesTrimmed()
    {
        var sender = new RecordingSender();

        Assert.True(await sender.TryQueueAsync("  a@example.com ", Build, NullLogger.Instance, default));
        Assert.Equal("a@example.com", Assert.Single(sender.Queued).To);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("sai")]
    public async Task D_29_TryQueue_InvalidAddress_SkipsWithoutBuilding(string? to)
    {
        var sender = new RecordingSender();
        var built = false;

        Assert.False(await sender.TryQueueAsync(to, a => { built = true; return Build(a); }, NullLogger.Instance, default));
        Assert.False(built);
        Assert.Empty(sender.Queued);
    }

    [Fact]
    public async Task D_29_TryQueue_QueueFailure_IsSwallowed_ButCancellationIsNot()
    {
        Assert.False(await new RecordingSender(new InvalidOperationException("outbox lỗi"))
            .TryQueueAsync("a@example.com", Build, NullLogger.Instance, default));

        await Assert.ThrowsAsync<OperationCanceledException>(() => new RecordingSender(new OperationCanceledException())
            .TryQueueAsync("a@example.com", Build, NullLogger.Instance, default));
    }
}
