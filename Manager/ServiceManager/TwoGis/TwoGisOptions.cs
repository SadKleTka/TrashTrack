namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Настройки 2ГИС (карта MapGL, маршруты, поиск объектов) из секции "TwoGis" в appsettings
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

    /// <summary>
    /// Адрес Routing API (маршруты по дорогам)
    /// </summary>
    public string RoutingUrl { get; set; } = "https://routing.api.2gis.com/routing/7.0.0/global";

    /// <summary>
    /// Адрес Places API (поиск объектов)
    /// </summary>
    public string CatalogUrl { get; set; } = "https://catalog.api.2gis.com/3.0/items";

    /// <summary>
    /// Вид транспорта для маршрута: driving или truck (truck — если ключ его поддерживает)
    /// </summary>
    public string Transport { get; set; } = "driving";
}
