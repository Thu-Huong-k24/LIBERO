using LIBERO.Api.Persistence;
using LIBERO.Api.Domain;
using LIBERO.Api.Loans;
using LIBERO.Api.Reservations;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Xunit;

namespace LIBERO.Api.Tests.Reservations;

/// <summary>
/// Repository giả trong bộ nhớ, tuân cùng hợp đồng với bản PostgreSQL: transaction rollback khi thất bại,
/// khóa bản sao tăng dần rồi mới khóa đầu sách (ghi vào <see cref="LockLog"/>), sequence không rollback.
/// Cũng cài <see cref="ILoanRepository"/> (xem <c>InMemoryReservationRepository.Loans.cs</c>) trên cùng dữ liệu, để test chạy
/// được luồng đặt giữ → xác nhận → mượn. Không thay thế test đồng thời trên PostgreSQL thật (BE-311).
/// </summary>
public sealed partial class InMemoryReservationRepository : IReservationRepository, ILoanRepository
{
    public Dictionary<int, ReaderRecord> Readers { get; private set; } = [];
    public Dictionary<int, BookRecord> Books { get; private set; } = [];
    public Dictionary<int, CopyRecord> Copies { get; private set; } = [];
    public Dictionary<int, ReservationRecord> Reservations { get; private set; } = [];
    public Dictionary<int, LoanRecord> Loans { get; private set; } = [];
    public Dictionary<int, FineRecord> Fines { get; private set; } = [];

    public List<string> LockLog { get; } = [];
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }

    /// <summary>Mô phỏng giao dịch khác commit xen vào giữa lúc đọc tồn và lúc khóa bản sao.</summary>
    public Action<InMemoryReservationRepository, int>? BeforeLockCopies { get; set; }

    /// <summary>Mô phỏng giao dịch khác commit xen vào giữa lúc service đã đọc đơn và lúc khóa bản sao của đơn đó.</summary>
    public Action<InMemoryReservationRepository, int>? BeforeLockCopy { get; set; }

    /// <summary>Mô phỏng giao dịch khác commit xen vào giữa lúc service đọc đơn và lúc khóa dòng đơn.</summary>
    public Action<InMemoryReservationRepository, int>? BeforeLockReservation { get; set; }

    /// <summary>Gây lỗi hệ thống sau khi service đã đổi trạng thái bản sao, để kiểm tra rollback (BR-38).</summary>
    public bool ThrowOnAddReservation { get; set; }

    private int _nextNumber;
    private int _nextId;
    private Snapshot_? _inFlight;

    /// <summary>
    /// Một giao dịch khác đã commit xong (vd. trong lúc giao dịch hiện tại đang chờ khóa). Thay đổi được áp cả lên
    /// trạng thái sống lẫn snapshot của giao dịch đang chạy, nên không bị hoàn lại khi giao dịch đó rollback.
    /// </summary>
    public void ExternalCommit(Action<InMemoryReservationRepository> change)
    {
        if (_inFlight is not null)
        {
            var live = (Readers, Books, Copies, Reservations, Loans, Fines);
            Restore(_inFlight);
            change(this);
            (Readers, Books, Copies, Reservations, Loans, Fines) = live;
        }
        change(this);
    }

    // ---------- Dữ liệu mẫu ----------

    public ReaderRecord AddReader(int id, UserStatus status = UserStatus.Active, decimal fines = 0m)
        => Readers[id] = new ReaderRecord
        {
            UserId = id, UserCode = UserCodeOf(id), FullName = $"Độc giả {id}", Email = $"reader{id}@test.local", Status = status, UnpaidFineAmount = fines
        };

    public static string UserCodeOf(int id) => $"225{id:D5}";

    /// <summary>Tạo đầu sách với <paramref name="copyCount"/> bản sao Available/Good, id bản sao liên tiếp từ <paramref name="firstCopyId"/>.</summary>
    public BookRecord AddBook(int bookId, int copyCount, int firstCopyId = 1, decimal price = 100_000m)
    {
        var book = Books[bookId] = new BookRecord
        {
            BookId = bookId, Title = $"Sách {bookId}", Price = price, TotalCopies = copyCount, AvailableCopies = copyCount
        };
        for (var i = 0; i < copyCount; i++)
        {
            var id = firstCopyId + i;
            Copies[id] = new CopyRecord { BookCopyId = id, BookId = bookId, Barcode = $"LB-{id:D6}" };
        }
        return book;
    }

    // ---------- IReservationRepository ----------

    public async Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken ct = default)
    {
        var snapshot = _inFlight = Snapshot();
        Result<T> result;
        try
        {
            result = await work();
        }
        catch
        {
            Restore(snapshot);
            Rollbacks++;
            throw;
        }
        finally
        {
            _inFlight = null;
        }

        if (result.IsSuccess)
        {
            Commits++;
        }
        else
        {
            Restore(snapshot);
            Rollbacks++;
        }
        return result;
    }

    public Task<ReaderRecord?> FindReaderAsync(int userId, CancellationToken ct = default)
        => Task.FromResult(Readers.GetValueOrDefault(userId));

    public Task<BookRecord?> FindBookAsync(int bookId, CancellationToken ct = default)
        => Task.FromResult(Books.GetValueOrDefault(bookId));

    public Task<IReadOnlyList<CopyRecord>> LockCopiesOfBookAsync(int bookId, CancellationToken ct = default)
    {
        BeforeLockCopies?.Invoke(this, bookId);
        var copies = Copies.Values.Where(c => c.BookId == bookId).OrderBy(c => c.BookCopyId).ToList();
        LockLog.Add($"copies:{string.Join(',', copies.Select(c => c.BookCopyId))}");
        return Task.FromResult<IReadOnlyList<CopyRecord>>(copies);
    }

    public Task<CopyRecord?> LockCopyAsync(int bookCopyId, CancellationToken ct = default)
    {
        BeforeLockCopy?.Invoke(this, bookCopyId);
        LockLog.Add($"copy:{bookCopyId}");
        return Task.FromResult(Copies.GetValueOrDefault(bookCopyId));
    }

    public Task<BookRecord?> LockBookAsync(int bookId, CancellationToken ct = default)
    {
        LockLog.Add($"book:{bookId}");
        return Task.FromResult(Books.GetValueOrDefault(bookId));
    }

    public Task<bool> HasOpenReservationAsync(int readerId, int bookId, CancellationToken ct = default)
        => Task.FromResult(Reservations.Values.Any(r =>
            r.ReaderId == readerId && r.BookId == bookId && ReservationStateMachine.IsOpen(r.Status)));

    // Đọc không khóa trả bản chụp (như một truy vấn thường đọc dữ liệu có thể đã cũ); chỉ đọc có khóa mới trả bản sống.
    public Task<ReservationRecord?> FindReservationAsync(int reservationId, CancellationToken ct = default)
        => Task.FromResult(Reservations.TryGetValue(reservationId, out var r) ? Clone(r) : null);

    public Task<ReservationRecord?> LockReservationAsync(int reservationId, CancellationToken ct = default)
    {
        BeforeLockReservation?.Invoke(this, reservationId);
        LockLog.Add($"reservation:{reservationId}");
        return Task.FromResult(Reservations.GetValueOrDefault(reservationId));
    }

    public Task<IReadOnlyList<ReservationRecord>> FindOpenExpiredAsync(
        DateTimeOffset now, int afterReservationId, int limit, CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<ReservationRecord>>(
            Reservations.Values
                .Where(r => ReservationStateMachine.IsOpen(r.Status) && r.ExpiresAt < now && r.ReservationId > afterReservationId)
                .OrderBy(r => r.ReservationId)
                .Take(limit).Select(Clone).ToList());

    private static ReservationRecord Clone(ReservationRecord r) => new()
    {
        ReservationId = r.ReservationId, Code = r.Code, ReaderId = r.ReaderId, BookId = r.BookId,
        BookCopyId = r.BookCopyId, Status = r.Status, ReservedAt = r.ReservedAt, ExpiresAt = r.ExpiresAt,
        ConfirmedBy = r.ConfirmedBy, ProcessedAt = r.ProcessedAt
    };

    public Task<int> NextReservationNumberAsync(CancellationToken ct = default) => Task.FromResult(++_nextNumber);

    public Task AddReservationAsync(ReservationRecord reservation, CancellationToken ct = default)
    {
        if (ThrowOnAddReservation) throw new InvalidOperationException("Lỗi hệ thống giả lập khi ghi đơn.");
        reservation.ReservationId = ++_nextId;
        Reservations[reservation.ReservationId] = reservation;
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync(CancellationToken ct = default) => Task.CompletedTask;

    // ---------- Snapshot cho rollback (sequence _nextNumber/_nextId không rollback, như sequence của PostgreSQL) ----------

    private Snapshot_ Snapshot() => new(
        Readers.ToDictionary(p => p.Key, p => new ReaderRecord
        {
            UserId = p.Value.UserId, UserCode = p.Value.UserCode, FullName = p.Value.FullName, Email = p.Value.Email,
            Status = p.Value.Status, UnpaidFineAmount = p.Value.UnpaidFineAmount
        }),
        Books.ToDictionary(p => p.Key, p => new BookRecord
        {
            BookId = p.Value.BookId, Title = p.Value.Title, Price = p.Value.Price, IsActive = p.Value.IsActive,
            TotalCopies = p.Value.TotalCopies, AvailableCopies = p.Value.AvailableCopies
        }),
        Copies.ToDictionary(p => p.Key, p => new CopyRecord
        {
            BookCopyId = p.Value.BookCopyId, BookId = p.Value.BookId, Barcode = p.Value.Barcode,
            Status = p.Value.Status, Condition = p.Value.Condition
        }),
        Reservations.ToDictionary(p => p.Key, p => new ReservationRecord
        {
            ReservationId = p.Value.ReservationId, Code = p.Value.Code, ReaderId = p.Value.ReaderId,
            BookId = p.Value.BookId, BookCopyId = p.Value.BookCopyId, Status = p.Value.Status,
            ReservedAt = p.Value.ReservedAt, ExpiresAt = p.Value.ExpiresAt, ConfirmedBy = p.Value.ConfirmedBy, ProcessedAt = p.Value.ProcessedAt
        }),
        Loans.ToDictionary(p => p.Key, p => CloneLoan(p.Value)),
        Fines.ToDictionary(p => p.Key, p => CloneFine(p.Value)));

    private void Restore(Snapshot_ s)
    {
        Readers = s.Readers;
        Books = s.Books;
        Copies = s.Copies;
        Reservations = s.Reservations;
        Loans = s.Loans;
        Fines = s.Fines;
    }

    private sealed record Snapshot_(
        Dictionary<int, ReaderRecord> Readers,
        Dictionary<int, BookRecord> Books,
        Dictionary<int, CopyRecord> Copies,
        Dictionary<int, ReservationRecord> Reservations,
        Dictionary<int, LoanRecord> Loans,
        Dictionary<int, FineRecord> Fines);

    // ---------- Bất biến tồn kho (AC-04, BR-09, BR-40) ----------

    public void AssertConsistent()
    {
        foreach (var book in Books.Values)
        {
            var copies = Copies.Values.Where(c => c.BookId == book.BookId).ToList();
            Assert.InRange(book.AvailableCopies, 0, book.TotalCopies);
            Assert.Equal(copies.Count(c => c.Status == CopyStatus.Available), book.AvailableCopies);
        }

        // Mỗi đơn mở giữ đúng một bản sao đang Reserved, và không hai đơn mở nào cùng giữ một bản sao.
        var open = Reservations.Values.Where(r => ReservationStateMachine.IsOpen(r.Status)).ToList();
        Assert.Equal(open.Count, open.Select(r => r.BookCopyId).Distinct().Count());
        foreach (var r in open) Assert.Equal(CopyStatus.Reserved, Copies[r.BookCopyId].Status);

        // Mỗi bản sao Reserved đều thuộc về đúng một đơn mở.
        foreach (var copy in Copies.Values.Where(c => c.Status == CopyStatus.Reserved))
            Assert.Contains(open, r => r.BookCopyId == copy.BookCopyId);

        // Mỗi độc giả tối đa một đơn mở cho mỗi đầu sách (BR-15).
        Assert.All(open.GroupBy(r => (r.ReaderId, r.BookId)), g => Assert.Single(g));
    }
}

public sealed class FixedParametersProvider(BusinessParameters parameters) : IBusinessParametersProvider
{
    public BusinessParameters Current { get; set; } = parameters;

    public Task<BusinessParameters> GetAsync(CancellationToken ct = default) => Task.FromResult(Current);
}
