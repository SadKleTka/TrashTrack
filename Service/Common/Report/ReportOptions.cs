namespace Service.Common.Report;

/// <summary>
/// Правила приёма фото из секции "Reports"
/// </summary>
public class ReportOptions
{
    public const string Section = "Reports";

    /// <summary>
    /// Насколько геометка фото может отстоять от точки из ссылки 2ГИС, м
    /// </summary>
    public double MaxPhotoDistanceMeters { get; set; } = 150;

    /// <summary>
    /// Насколько старым может быть загружаемое фото, ч (заполненность — дело сегодняшнее)
    /// </summary>
    public double MaxPhotoAgeHours { get; set; } = 48;

    /// <summary>
    /// Загружаемое фото обязано иметь геометку. Без неё нельзя проверить, что снимали в этом месте
    /// </summary>
    public bool RequirePhotoLocation { get; set; } = true;

    /// <summary>
    /// Худшая допустимая точность геолокации телефона, м
    /// </summary>
    public double MaxGpsAccuracyMeters { get; set; } = 100;

    /// <summary>
    /// Фото ближе этого расстояния к существующей площадке считается фото той же площадки, м
    /// </summary>
    public double MergeRadiusMeters { get; set; } = 30;

    /// <summary>
    /// В каком радиусе искать мусорные контейнеры, отмеченные в 2ГИС, м
    /// </summary>
    public double TwoGisContainerRadiusMeters { get; set; } = 150;

    /// <summary>
    /// Юго-западный угол города: [долгота, широта]
    /// </summary>
    public double[] CitySouthWest { get; set; } = [74.45, 42.78];

    /// <summary>
    /// Северо-восточный угол города: [долгота, широта]
    /// </summary>
    public double[] CityNorthEast { get; set; } = [74.78, 42.98];
}
