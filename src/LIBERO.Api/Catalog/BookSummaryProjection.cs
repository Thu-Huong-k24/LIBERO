using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using LIBERO.Api.Data.Entities;
using LIBERO.Api.Domain;
using LIBERO.Api.Persistence;
using LIBERO.Contracts.Books;
using LIBERO.Contracts.Common;
using LIBERO.Contracts.Reservations;
using LIBERO.Contracts.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace LIBERO.Api.Catalog;

/// <summary>Chiếu <see cref="Book"/> thành <see cref="BookSummaryDto"/>, dùng chung cho tìm kiếm và danh sách yêu thích.</summary>
internal static class BookSummaryProjection
{
    internal static async Task<BookSummaryDto[]> ProjectBookSummariesAsync(IQueryable<Book> booksQuery, CancellationToken ct)
    {
        var items = await booksQuery
            .Select(b => new
            {
                b.BookId,
                b.Title,
                b.Isbn,
                AuthorName = b.BookAuthors
                    .OrderBy(ba => ba.AuthorOrder)
                    .Select(ba => ba.Author!.AuthorName)
                    .FirstOrDefault() ?? string.Empty,
                CategoryName = b.Category!.CategoryName,
                b.PublicationYear,
                b.CallNumber,
                b.CoverImageUrl,
                b.TotalCopies,
                b.AvailableCopies,
                b.RatingAverage
            })
            .ToListAsync(ct);

        return items
            .Select(b => new BookSummaryDto
            {
                BookId = IdConversion.ToContract(b.BookId),
                Title = b.Title,
                Isbn = b.Isbn,
                AuthorName = b.AuthorName,
                CategoryName = b.CategoryName,
                PublishYear = b.PublicationYear,
                CallNumber = b.CallNumber,
                CoverImageUrl = b.CoverImageUrl,
                TotalCopies = b.TotalCopies,
                AvailableCopies = b.AvailableCopies,
                AvailabilityStatus = BookAvailabilityRules.GetStatus(b.AvailableCopies),
                RatingAverage = b.RatingAverage
            })
            .ToArray();
    }
}
