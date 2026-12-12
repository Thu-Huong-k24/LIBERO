using System.Net.Http.Headers;
using LIBERO.Api.Middleware;
using LIBERO.Contracts.Common;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;

namespace LIBERO.Api.Catalog;

public sealed class CoverStorageOptions
{
    public const string SectionName = "Covers";
    public const string RequestPath = "/covers";

    /// <summary>
    /// Cho phép request multipart lớn hơn 5 MB lọt vào tầng nghiệp vụ để trả 400 "Ảnh vượt quá 5 MB" theo BR-22
    /// thay vì bị Kestrel cắt sớm bằng 413, đồng thời vẫn chặn thân request quá lớn.
    /// </summary>
    public const long MaxMultipartRequestBytes = 16L * 1024 * 1024;

    public string StoragePath { get; set; } = Path.Combine("storage", "covers");

    public string ResolveDirectory(IHostEnvironment environment)
    {
        var raw = string.IsNullOrWhiteSpace(StoragePath)
            ? Path.Combine("storage", "covers")
            : StoragePath.Trim();

        var combined = Path.IsPathRooted(raw)
            ? raw
            : Path.Combine(environment.ContentRootPath, raw);

        return Path.GetFullPath(combined);
    }
}

public enum CoverImageFormat
{
    Jpeg,
    Png,
    Webp
}

public sealed record ValidatedCoverImage(byte[] Content, CoverImageFormat Format, string CanonicalExtension);

public interface IBookCoverStorage
{
    Task<ValidatedCoverImage> ReadAndValidateAsync(IFormFile? file, CancellationToken ct = default);
    Task<string> SaveAsync(int bookId, ValidatedCoverImage image, CancellationToken ct = default);
    void TryDeleteByUrl(string? coverImageUrl);
}

/// <summary>
/// Kiểm tra định dạng/dung lượng ảnh bìa theo BR-22 (JPG/PNG/WEBP ≤ 5 MB) và lưu trữ cục bộ (D-08).
/// </summary>
public sealed class LocalBookCoverStorage(
    IOptions<CoverStorageOptions> options,
    IHostEnvironment environment,
    ILogger<LocalBookCoverStorage> logger) : IBookCoverStorage
{
    private const string FieldName = "File";
    private const string SizeExceededMessage = "Ảnh vượt quá 5 MB.";
    private const string InvalidFormatMessage = "Chỉ chấp nhận ảnh định dạng JPG, PNG hoặc WEBP.";

    private static readonly byte[] PngMagic = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private string RootDirectory => options.Value.ResolveDirectory(environment);

    public async Task<ValidatedCoverImage> ReadAndValidateAsync(IFormFile? file, CancellationToken ct = default)
    {
        if (file is null)
            throw ValidationError("Vui lòng chọn tệp ảnh bìa.");

        if (file.Length == 0)
            throw ValidationError("Tệp ảnh bìa rỗng.");

        if (file.Length > ValidationLimits.CoverImageMaxBytes)
            throw ValidationError(SizeExceededMessage, SizeExceededMessage);

        var claimedFormat = ParseExtensionFormat(file.FileName)
            ?? throw ValidationError(InvalidFormatMessage, InvalidFormatMessage);

        if (!IsAllowedContentType(file.ContentType, claimedFormat))
            throw ValidationError(InvalidFormatMessage, InvalidFormatMessage);

        var bytes = await ReadBoundedBytesAsync(file, ct);
        if (bytes.Length == 0)
            throw ValidationError("Tệp ảnh bìa rỗng.");

        if (bytes.Length > ValidationLimits.CoverImageMaxBytes)
            throw ValidationError(SizeExceededMessage, SizeExceededMessage);

        if (!MatchesMagicBytes(bytes, claimedFormat))
            throw ValidationError(InvalidFormatMessage, InvalidFormatMessage);

        return new ValidatedCoverImage(bytes, claimedFormat, CanonicalExtension(claimedFormat));
    }

    public async Task<string> SaveAsync(int bookId, ValidatedCoverImage image, CancellationToken ct = default)
    {
        var directory = RootDirectory;
        Directory.CreateDirectory(directory);

        var fileName = $"book-{bookId}-{Guid.NewGuid():N}{image.CanonicalExtension}";
        var fullPath = Path.Combine(directory, fileName);
        await File.WriteAllBytesAsync(fullPath, image.Content, ct);

        return $"{CoverStorageOptions.RequestPath}/{fileName}";
    }

    public void TryDeleteByUrl(string? coverImageUrl)
    {
        if (string.IsNullOrWhiteSpace(coverImageUrl))
            return;

        const string prefix = CoverStorageOptions.RequestPath + "/";
        if (!coverImageUrl.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return;

        var fileName = coverImageUrl[prefix.Length..];
        if (string.IsNullOrWhiteSpace(fileName) || Path.GetFileName(fileName) != fileName)
            return;

        var fullPath = Path.Combine(RootDirectory, fileName);
        try
        {
            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Không thể xóa ảnh bìa cũ tại {Path}.", fullPath);
        }
    }

    private static async Task<byte[]> ReadBoundedBytesAsync(IFormFile file, CancellationToken ct)
    {
        var limit = checked((int)ValidationLimits.CoverImageMaxBytes) + 1;
        using var buffer = new MemoryStream((int)Math.Min(file.Length, limit));
        await using var source = file.OpenReadStream();

        var chunk = new byte[Math.Min(81920, limit)];
        var total = 0;
        while (total < limit)
        {
            var read = await source.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, limit - total)), ct);
            if (read == 0)
                break;

            buffer.Write(chunk, 0, read);
            total += read;
        }

        return buffer.ToArray();
    }

    private static CoverImageFormat? ParseExtensionFormat(string? fileName)
    {
        var ext = Path.GetExtension(fileName ?? string.Empty);
        if (string.IsNullOrEmpty(ext))
            return null;

        return ext.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" => CoverImageFormat.Jpeg,
            ".png" => CoverImageFormat.Png,
            ".webp" => CoverImageFormat.Webp,
            _ => null
        };
    }

    private static bool IsAllowedContentType(string? rawContentType, CoverImageFormat claimedFormat)
    {
        if (string.IsNullOrWhiteSpace(rawContentType))
            return true;

        var mediaType = MediaTypeHeaderValue.TryParse(rawContentType, out var parsed)
            ? parsed.MediaType
            : rawContentType.Split(';', 2)[0].Trim();

        if (string.IsNullOrWhiteSpace(mediaType)
            || string.Equals(mediaType, "application/octet-stream", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return claimedFormat switch
        {
            CoverImageFormat.Jpeg => mediaType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
                || mediaType.Equals("image/jpg", StringComparison.OrdinalIgnoreCase)
                || mediaType.Equals("image/pjpeg", StringComparison.OrdinalIgnoreCase),
            CoverImageFormat.Png => mediaType.Equals("image/png", StringComparison.OrdinalIgnoreCase),
            CoverImageFormat.Webp => mediaType.Equals("image/webp", StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static bool MatchesMagicBytes(ReadOnlySpan<byte> bytes, CoverImageFormat format) => format switch
    {
        CoverImageFormat.Jpeg => bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF,
        CoverImageFormat.Png => bytes.Length >= PngMagic.Length && bytes[..PngMagic.Length].SequenceEqual(PngMagic),
        CoverImageFormat.Webp => bytes.Length >= 12
            && bytes[..4].SequenceEqual("RIFF"u8)
            && bytes.Slice(8, 4).SequenceEqual("WEBP"u8),
        _ => false
    };

    private static string CanonicalExtension(CoverImageFormat format) => format switch
    {
        CoverImageFormat.Jpeg => ".jpg",
        CoverImageFormat.Png => ".png",
        CoverImageFormat.Webp => ".webp",
        _ => throw new ArgumentOutOfRangeException(nameof(format), format, null)
    };

    private static ApiException ValidationError(string fieldMessage, string? topMessage = null)
        => ApiException.Validation(
            new Dictionary<string, string[]>(StringComparer.Ordinal) { [FieldName] = [fieldMessage] },
            topMessage ?? ApiMessages.ValidationFailed);
}

public static class CoverStorageApplicationExtensions
{
    /// <summary>Phục vụ ảnh bìa đã lưu qua đường dẫn <c>/covers/...</c>.</summary>
    public static IApplicationBuilder UseLiberoCoverStorage(this WebApplication app)
    {
        var options = app.Services.GetRequiredService<IOptions<CoverStorageOptions>>().Value;
        var directory = options.ResolveDirectory(app.Environment);
        Directory.CreateDirectory(directory);

        var contentTypes = new FileExtensionContentTypeProvider(
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [".jpg"] = "image/jpeg",
                [".png"] = "image/png",
                [".webp"] = "image/webp"
            });

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(directory),
            RequestPath = CoverStorageOptions.RequestPath,
            ContentTypeProvider = contentTypes
        });

        return app;
    }
}
