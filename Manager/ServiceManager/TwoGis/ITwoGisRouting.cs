using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Route;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Routing API 2ГИС: маршрут по дорогам через точки по порядку
/// </summary>
public interface ITwoGisRouting
{
    /// <summary>
    /// Построить маршрут через точки в заданном порядке. Бросает TwoGisException, если 2ГИС не смог
    /// </summary>
    Task<RoadRoute> BuildAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken = default);
}
