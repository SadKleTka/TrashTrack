using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Enum.Enums;

namespace DomainModel.Models.Entity;

/// <summary>
/// Контейнерная площадка: точка на карте, куда едет мусоровоз
/// </summary>
[Table("Bin")]
public class Bin
{
    /// <summary>
    /// Номер площадки
    /// </summary>
    [Key]
    [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public Guid BinId { get; set; }

    /// <summary>
    /// Широта
    /// </summary>
    public double Latitude { get; set; }

    /// <summary>
    /// Долгота
    /// </summary>
    public double Longitude { get; set; }

    /// <summary>
    /// Последний известный статус заполненности
    /// </summary>
    public FillStatus Status { get; set; }

    /// <summary>
    /// Последняя заполненность, 0..100
    /// </summary>
    public int? FillLevel { get; set; }

    /// <summary>
    /// Рядом с баками лежит мусор
    /// </summary>
    public bool HasGarbageNearby { get; set; }

    /// <summary>
    /// Короткое описание последнего фото от ИИ
    /// </summary>
    [MaxLength(512)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// Ссылка на последнее фото
    /// </summary>
    [MaxLength(512)]
    public string? LastPhotoUrl { get; set; }

    /// <summary>
    /// Сколько раз присылали фото этой площадки
    /// </summary>
    public int ReportsCount { get; set; }

    /// <summary>
    /// Когда площадку впервые отметили (UTC)
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Когда пришло последнее фото (UTC)
    /// </summary>
    public DateTime LastReportAt { get; set; }

    /// <summary>
    /// Когда мусор последний раз вывезли (UTC)
    /// </summary>
    public DateTime? CollectedAt { get; set; }

    /// <summary>
    /// Кто из сотрудников вывез мусор последним
    /// </summary>
    public Guid? CollectedByUserId { get; set; }

    /// <summary>
    /// Район города по 2ГИС (null — ещё не узнавали, "" — 2ГИС не знает)
    /// </summary>
    [MaxLength(128)]
    public string? District { get; set; }

    /// <summary>
    /// Жилмассив или микрорайон по 2ГИС — по нему ищется график подворового вывоза
    /// </summary>
    [MaxLength(128)]
    public string? LivingArea { get; set; }

    /// <summary>
    /// Улица по 2ГИС
    /// </summary>
    [MaxLength(128)]
    public string? Street { get; set; }

    public ICollection<BinReport> Reports { get; set; } = [];
}
