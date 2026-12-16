using DataManager.DataContract;
using DomainModel.Models.Entity;
using DomainModel.Models.Model.Photo;
using Manager.ServiceManager.Ai;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Processing;

namespace Manager.ServiceManager.Photo;

/// <summary>
/// Хранит фото в БД: уменьшает до 1600 px и сжимает в JPEG, чтобы влезало в бесплатную базу,
/// и стирает EXIF (геометку и модель телефона), потому что фото открыто по ссылке
/// </summary>
public class PhotoStorage : IPhotoStorage
{
    /// <summary>
    /// Самая длинная сторона сохранённого фото, px
    /// </summary>
    private const int MaxSide = 1600;

    /// <summary>
    /// Качество JPEG: 80 — на глаз как оригинал, а весит в разы меньше
    /// </summary>
    private const int JpegQuality = 80;

    private readonly AppDbContext _context;

    public PhotoStorage(AppDbContext context)
    {
        _context = context;
    }

    /// <summary>
    /// Повернуть по EXIF, уменьшить, сжать в JPEG без метаданных, сохранить в БД и вернуть ссылку /api/Photo/{id}
    /// </summary>
    public async Task<string> SaveAsync(byte[] photo, CancellationToken cancellationToken = default)
    {
        using var input = new MemoryStream(photo, writable: false);
        using var image = await ImageLoader.LoadAsync(input, cancellationToken);

        // Телефон пишет поворот в EXIF, а не в пиксели: поворачиваем сами, иначе после удаления EXIF фото ляжет набок
        image.Mutate(x => x.AutoOrient());
        if (image.Width > MaxSide || image.Height > MaxSide)
            image.Mutate(x => x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(MaxSide, MaxSide) }));
        image.Metadata.ExifProfile = null;
        image.Metadata.XmpProfile = null;
        image.Metadata.IptcProfile = null;

        using var output = new MemoryStream();
        await image.SaveAsJpegAsync(output, new JpegEncoder { Quality = JpegQuality }, cancellationToken);

        var file = new PhotoFile
        {
            PhotoId = Guid.NewGuid(),
            Data = output.ToArray(),
            ContentType = "image/jpeg",
            Width = image.Width,
            Height = image.Height,
            CreatedAt = DateTime.UtcNow
        };
        _context.Photos.Add(file);
        await _context.SaveChangesAsync(cancellationToken);

        return $"/api/Photo/{file.PhotoId:N}";
    }

    /// <summary>
    /// Достать байты фото из БД по номеру
    /// </summary>
    public async Task<StoredPhoto?> GetAsync(Guid photoId, CancellationToken cancellationToken = default)
    {
        var file = await _context.Photos.AsNoTracking().FirstOrDefaultAsync(p => p.PhotoId == photoId, cancellationToken);
        if (file == null)
            return null;
        return new StoredPhoto(file.Data, file.ContentType);
    }
}
