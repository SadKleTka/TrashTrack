using Enum.Enums;

namespace DomainModel.Models.Model.Report;

/// <summary>
/// Присланное фото площадки вместе с местом
/// </summary>
public class ReportSubmission
{
    /// <summary>
    /// Откуда пришло фото
    /// </summary>
    public ReportSource Source { get; set; }

    /// <summary>
    /// Содержимое фото
    /// </summary>
    public byte[] Photo { get; set; } = [];

    /// <summary>
    /// Расширение файла (.jpg, .png...)
    /// </summary>
    public string Extension { get; set; } = ".jpg";

    /// <summary>
    /// Широта по геолокации телефона (для камеры)
    /// </summary>
    public double? Latitude { get; set; }

    /// <summary>
    /// Долгота по геолокации телефона (для камеры)
    /// </summary>
    public double? Longitude { get; set; }

    /// <summary>
    /// Точность геолокации телефона, м
    /// </summary>
    public double? Accuracy { get; set; }

    /// <summary>
    /// Ссылка на место в 2ГИС (для загрузки готового фото)
    /// </summary>
    public string? TwoGisLink { get; set; }
}
