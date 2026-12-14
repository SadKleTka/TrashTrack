namespace Service.Common.Map;

/// <summary>
/// Настройки карты 2ГИС (MapGL JS API) из секции "TwoGis" в appsettings
/// </summary>
public class TwoGisOptions
{
    public const string Section = "TwoGis";

    /// <summary>
    /// Ключ MapGL (демо-ключ из platform.2gis.ru)
    /// </summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>
    /// Центр карты при открытии: [долгота, широта]
    /// </summary>
    public double[] Center { get; set; } = [];

    /// <summary>
    /// Начальный зум
    /// </summary>
    public double Zoom { get; set; } = 15;

    /// <summary>
    /// Минимальный зум, дальше которого карту отдалить нельзя
    /// </summary>
    public double MinZoom { get; set; } = 14;

    /// <summary>
    /// Юго-западный угол разрешённой области: [долгота, широта]
    /// </summary>
    public double[] SouthWest { get; set; } = [];

    /// <summary>
    /// Северо-восточный угол разрешённой области: [долгота, широта]
    /// </summary>
    public double[] NorthEast { get; set; } = [];
}
