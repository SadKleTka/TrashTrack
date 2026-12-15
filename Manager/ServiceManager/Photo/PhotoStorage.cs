using Microsoft.Extensions.Options;

namespace Manager.ServiceManager.Photo;

/// <summary>
/// Складывает фото в папку на диске: uploads/2026/12/&lt;guid&gt;.jpg
/// </summary>
public class PhotoStorage : IPhotoStorage
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];
    private readonly PhotoStorageOptions _options;

    public PhotoStorage(IOptions<PhotoStorageOptions> options)
    {
        _options = options.Value;
    }

    /// <summary>
    /// Сохранить фото в uploads/год/месяц под случайным именем и вернуть ссылку
    /// </summary>
    public async Task<string> SaveAsync(byte[] photo, string extension, CancellationToken cancellationToken = default)
    {
        extension = extension.ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            extension = ".jpg";

        var now = DateTime.UtcNow;
        var folder = Path.Combine(now.Year.ToString(), now.Month.ToString("00"));
        var name = Guid.NewGuid().ToString("N") + extension;

        Directory.CreateDirectory(Path.Combine(_options.RootPath, folder));
        await File.WriteAllBytesAsync(Path.Combine(_options.RootPath, folder, name), photo, cancellationToken);

        return $"{_options.UrlPrefix.TrimEnd('/')}/{now.Year}/{now.Month:00}/{name}";
    }
}
