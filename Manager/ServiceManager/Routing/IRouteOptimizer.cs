using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.Routing;

/// <summary>
/// Подбирает порядок объезда площадок
/// </summary>
public interface IRouteOptimizer
{
    /// <summary>
    /// Порядок объезда от start через самые срочные и близкие maxStops площадок к finish (полигону)
    /// </summary>
    List<RouteStop> Optimize(GeoPoint start, IReadOnlyList<RouteStop> stops, GeoPoint? finish, int maxStops);
}
