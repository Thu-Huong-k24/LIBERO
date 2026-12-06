using LIBERO.Api.Data;
using LIBERO.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace LIBERO.Api.Persistence;

/// <summary>
/// Đơn vị công việc EF Core dùng chung cho các repository lưu thông (BR-38, D-30): bọc transaction,
/// rollback khi thất bại hoặc ngoại lệ, và đổi lỗi ràng buộc duy nhất PostgreSQL (23505) sang <see cref="RuleViolation"/>.
/// </summary>
public abstract class EfUnitOfWork(LiberoDbContext db) : IUnitOfWork
{
    protected LiberoDbContext Db => db;

    public async Task<Result<T>> InTransactionAsync<T>(Func<Task<Result<T>>> work, CancellationToken ct = default)
    {
        if (db.Database.CurrentTransaction is not null)
            return await work();

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await work();
            if (result.IsSuccess)
            {
                await tx.CommitAsync(ct);
            }
            else
            {
                await tx.RollbackAsync(ct);
                ResetTracking();
                db.ChangeTracker.Clear();
            }
            return result;
        }
        catch (DbUpdateException ex) when (TryMapUniqueViolation(ex, out var violation))
        {
            await tx.RollbackAsync(ct);
            ResetTracking();
            db.ChangeTracker.Clear();
            return Result<T>.Fail(violation);
        }
        catch
        {
            await tx.RollbackAsync(ct);
            ResetTracking();
            db.ChangeTracker.Clear();
            throw;
        }
        finally
        {
            ResetTracking();
        }
    }

    public virtual Task SaveChangesAsync(CancellationToken ct = default) => db.SaveChangesAsync(ct);

    protected virtual void ResetTracking() { }

    protected static bool TryMapUniqueViolation(DbUpdateException ex, out RuleViolation violation)
    {
        if (ex.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            switch (pg.ConstraintName)
            {
                case "uq_reservations_user_book_active":
                    violation = Violations.DuplicateReservation();
                    return true;
                case "uq_reservations_copy_active":
                case "uq_loans_active_copy":
                    violation = Violations.ConcurrencyConflict();
                    return true;
            }
        }

        violation = null!;
        return false;
    }
}

