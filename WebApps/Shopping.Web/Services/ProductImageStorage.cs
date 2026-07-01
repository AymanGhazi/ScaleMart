using Microsoft.AspNetCore.Components.Forms;

namespace Shopping.Web.Services;

/// <summary>
/// Persists admin-uploaded product images under <c>wwwroot/images/product/</c>
/// (singular — matches the legacy convention used by every customer-facing page that
/// renders <c>images/product/{ImageFile}</c>; the seeded product assets live here too).
///
/// The original file name is intentionally discarded — we issue our own
/// <see cref="Guid.NewGuid"/>-based name to avoid path-traversal and collisions, and the
/// extension is derived from the content type so a renamed <c>.exe</c> can't sneak in.
/// </summary>
public sealed class ProductImageStorage(
    IWebHostEnvironment env,
    ILogger<ProductImageStorage> logger)
{
    /// <summary>Public URL prefix (relative to <c>wwwroot</c>) used by every page that
    /// renders a product image. Update both this constant and the move on disk if it ever
    /// changes — there is no other place in the codebase that derives this.</summary>
    public const string PublicFolder = "images/product";

    /// <summary>4 MB — enough for catalog photos, small enough to prevent accidental DOS.</summary>
    public const long MaxFileSizeBytes = 4L * 1024 * 1024;

    private static readonly IReadOnlyDictionary<string, string> AllowedTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image/png"]  = ".png",
            ["image/jpeg"] = ".jpg",
            ["image/jpg"]  = ".jpg",
            ["image/webp"] = ".webp",
            ["image/gif"]  = ".gif",
        };

    /// <summary>
    /// Streams <paramref name="file"/> to disk and returns the public filename to store on the
    /// catalog product (e.g. <c>"a1b2c3d4.png"</c>). Throws on validation failures.
    /// </summary>
    public async Task<string> SaveAsync(IBrowserFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);

        if (file.Size <= 0)
            throw new InvalidOperationException("Empty file.");
        if (file.Size > MaxFileSizeBytes)
            throw new InvalidOperationException($"File is larger than {MaxFileSizeBytes / (1024 * 1024)} MB.");
        if (!AllowedTypes.TryGetValue(file.ContentType ?? "", out var extension))
            throw new InvalidOperationException(
                $"Unsupported image type '{file.ContentType}'. Use PNG, JPEG, WEBP, or GIF.");

        var rootPath = env.WebRootPath;
        if (string.IsNullOrEmpty(rootPath))
            throw new InvalidOperationException("WebRootPath is not configured.");

        var targetDir = Path.Combine(rootPath, "images", "product");
        Directory.CreateDirectory(targetDir);

        // GUID-based filename: short, URL-safe, no chance of clobbering an existing product image.
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var absolutePath = Path.Combine(targetDir, fileName);

        // Belt-and-braces: never let the resolved path escape the products folder.
        var fullTarget = Path.GetFullPath(absolutePath);
        var fullRoot = Path.GetFullPath(targetDir) + Path.DirectorySeparatorChar;
        if (!fullTarget.StartsWith(fullRoot, StringComparison.Ordinal))
            throw new InvalidOperationException("Resolved upload path is outside the products folder.");

        await using (var read = file.OpenReadStream(MaxFileSizeBytes, cancellationToken))
        await using (var write = File.Create(absolutePath))
        {
            await read.CopyToAsync(write, cancellationToken).ConfigureAwait(false);
        }

        logger.LogInformation(
            "Saved product image '{Original}' ({Size} bytes, {Type}) as {FileName}.",
            file.Name, file.Size, file.ContentType, fileName);
        return fileName;
    }
}
