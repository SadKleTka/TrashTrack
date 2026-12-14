using DomainModel.Models.Model.Bins;
using DomainModel.Models.Model.Geo;

namespace DomainModel.Models.Model.Route;

/// <summary>
/// Маршрут мусоровоза
/// </summary>
public class RouteResult
{
    /// <summary>
    /// Откуда едем
    /// </summary>
    public GeoPoint Start { get; set; } = new(0, 0);

    /// <summary>
    /// Площадки в порядке объезда
    /// </summary>
    public List<BinView> Stops { get; set; } = [];

    /// <summary>
    /// Куда везём мусор в конце (полигон), если задан
    /// </summary>
    public GeoPoint? Finish { get; set; }

    /// <summary>
    /// Линия маршрута: точки [долгота, широта] — так их ждёт 2ГИС MapGL
    /// </summary>
    public List<double[]> Geometry { get; set; } = [];

    /// <summary>
    /// Длина, м
    /// </summary>
    public double DistanceMeters { get; set; }

    /// <summary>
    /// Время в пути, с
    /// </summary>
    public double DurationSeconds { get; set; }

    /// <summary>
    /// Линия построена по дорогам 2ГИС (false — по прямой, 2ГИС не ответил)
    /// </summary>
    public bool ByRoads { get; set; }
}
