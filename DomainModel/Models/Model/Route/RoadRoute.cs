namespace DomainModel.Models.Model.Route;

/// <summary>
/// Ответ сервиса маршрутов: линия по дорогам, длина и время
/// </summary>
public class RoadRoute
{
    /// <summary>
    /// Точки [долгота, широта]
    /// </summary>
    public List<double[]> Geometry { get; set; } = [];

    public double DistanceMeters { get; set; }

    public double DurationSeconds { get; set; }
}
