using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace DomainModel.Models.Entity;

/// <summary>
/// Присланное фото площадки, уменьшенное и без геометки: хранится в БД, чтобы его видели все, а не только компьютер с сайтом
/// </summary>
[Table("PhotoFile")]
public class PhotoFile
{
    /// <summary>
    /// Номер фото, он же часть ссылки /api/Photo/{id}
    /// </summary>
    [Key]
    public Guid PhotoId { get; set; }

    /// <summary>
    /// Байты картинки
    /// </summary>
    public byte[] Data { get; set; } = [];

    /// <summary>
    /// Тип картинки для браузера, например image/jpeg
    /// </summary>
    [MaxLength(32)]
    public string ContentType { get; set; } = string.Empty;

    /// <summary>
    /// Ширина, px
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Высота, px
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// Когда сохранено (UTC)
    /// </summary>
    public DateTime CreatedAt { get; set; }
}
