using DomainModel.Models.Model.Schedule;
using Enum.Enums;

namespace DomainModel.Models.Model.Bins;

/// <summary>
/// Площадка для карты водителя
/// </summary>
public class BinView
{
    public Guid Id { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public FillStatus Status { get; set; }
    public int? FillLevel { get; set; }
    public bool HasGarbageNearby { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }
    public int ReportsCount { get; set; }
    public DateTime LastReportAt { get; set; }
    public DateTime? CollectedAt { get; set; }

    /// <summary>
    /// График подворового вывоза Тазалыка в этом месте
    /// </summary>
    public CollectionSchedule? Schedule { get; set; }

    /// <summary>
    /// Бак полный, а по графику сегодня машина сюда не едет — нужен внеплановый выезд
    /// </summary>
    public bool OffSchedule => NeedsPickup && Schedule?.Today == false;

    /// <summary>
    /// Мусоровоз нужен: бак полный или переполнен
    /// </summary>
    public bool NeedsPickup => Status is FillStatus.Full or FillStatus.Overflow;
}
