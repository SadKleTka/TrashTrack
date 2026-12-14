namespace Service.Common.Route;

/// <summary>
/// Откуда и куда ездит мусоровоз, секция "Routing"
/// </summary>
public class RouteOptions
{
    public const string Section = "Routing";

    /// <summary>
    /// Автобаза Тазалыка: старт, если телефон водителя не дал геолокацию. [долгота, широта]
    /// </summary>
    public double[] Depot { get; set; } = [];

    /// <summary>
    /// Полигон ТБО: куда везти мусор в конце объезда. [долгота, широта]; пусто — маршрут кончается на последней площадке
    /// </summary>
    public double[] Landfill { get; set; } = [];

    /// <summary>
    /// Сколько площадок мусоровоз объезжает за один рейс
    /// </summary>
    public int MaxStops { get; set; } = 12;
}
