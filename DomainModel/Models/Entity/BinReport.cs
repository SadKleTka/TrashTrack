using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Enum.Enums;

namespace DomainModel.Models.Entity;

/// <summary>
/// Одно присланное фото площадки и то, что по нему решил ИИ
/// </summary>
[Table("BinReport")]
public class BinReport
{
    /// <summary>
    /// Номер отчёта
    /// </summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid ReportId { get; set; }

    /// <summary>
    /// Площадка
    /// </summary>
    public Guid BinId { get; set; }

    public Bin? Bin { get; set; }

    /// <summary>
    /// Откуда пришло фото
    /// </summary>
    public ReportSource Source { get; set; }

    /// <summary>
    /// Ссылка на фото
    /// </summary>
    [MaxLength(512)]
    public string PhotoUrl { get; set; } = string.Empty;

    /// <summary>
    /// SHA-256 фото: одно и то же фото дважды не принимаем
    /// </summary>
    [MaxLength(64)]
    public string PhotoHash { get; set; } = string.Empty;

    /// <summary>
    /// Широта места, которое указал отправитель (геолокация телефона или точка из 2ГИС)
    /// </summary>
    public double Latitude { get; set; }

    /// <summary>
    /// Долгота места, которое указал отправитель
    /// </summary>
    public double Longitude { get; set; }

    /// <summary>
    /// Точность геолокации телефона, м
    /// </summary>
    public double? GpsAccuracy { get; set; }

    /// <summary>
    /// Широта из геометки фото (EXIF)
    /// </summary>
    public double? PhotoLatitude { get; set; }

    /// <summary>
    /// Долгота из геометки фото (EXIF)
    /// </summary>
    public double? PhotoLongitude { get; set; }

    /// <summary>
    /// Расстояние между геометкой фото и указанным местом, м
    /// </summary>
    public double? DistanceMeters { get; set; }

    /// <summary>
    /// Когда сделано фото по EXIF (UTC)
    /// </summary>
    public DateTime? TakenAt { get; set; }

    /// <summary>
    /// Заполненность, 0..100
    /// </summary>
    public int? FillLevel { get; set; }

    /// <summary>
    /// Статус по мнению ИИ
    /// </summary>
    public FillStatus Status { get; set; }

    /// <summary>
    /// Рядом с баками лежит мусор
    /// </summary>
    public bool HasGarbageNearby { get; set; }

    /// <summary>
    /// Описание от ИИ
    /// </summary>
    [MaxLength(512)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// Когда фото пришло (UTC)
    /// </summary>
    public DateTime CreatedAt { get; set; }
}
