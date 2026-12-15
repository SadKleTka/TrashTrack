using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Places API 2ГИС: объекты и их координаты
/// </summary>
public interface ITwoGisCatalog
{
    /// <summary>
    /// Координаты объекта 2ГИС по его номеру (null — не найден)
    /// </summary>
    Task<GeoPoint?> GetPointByIdAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ближайший к точке объект «мусорный контейнер» в 2ГИС и расстояние до него, м (null — в радиусе нет)
    /// </summary>
    Task<(string Name, double DistanceMeters)?> FindNearestContainerAsync(GeoPoint point, double radiusMeters, CancellationToken cancellationToken = default);

    /// <summary>
    /// Район, жилмассив и улица точки (обратный геокодер 2ГИС)
    /// </summary>
    Task<PlaceArea> GetAreaAsync(GeoPoint point, CancellationToken cancellationToken = default);
}
