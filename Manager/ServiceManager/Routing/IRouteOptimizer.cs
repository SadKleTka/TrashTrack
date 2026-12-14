using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.Routing;

/// <summary>
/// Подбирает порядок объезда площадок
/// </summary>
public interface IRouteOptimizer
{
    /// <summary>
    /// Порядок объезда: от start через площадки к finish (полигону), короче и со срочными пораньше.
    /// Если площадок больше maxStops — берутся самые срочные и близкие
    /// </summary>
    List<RouteStop> Optimize(GeoPoint start, IReadOnlyList<RouteStop> stops, GeoPoint? finish, int maxStops);
}
