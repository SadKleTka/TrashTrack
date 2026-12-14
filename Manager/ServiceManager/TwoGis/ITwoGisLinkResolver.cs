using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Достаёт координаты из ссылки 2ГИС
/// </summary>
public interface ITwoGisLinkResolver
{
    /// <summary>
    /// Ссылка 2ГИС (полная или короткая go.2gis.com) или координаты «широта, долгота» → точка.
    /// Бросает TwoGisException с понятным сообщением, если ссылка не подходит
    /// </summary>
    Task<GeoPoint> ResolveAsync(string link, CancellationToken cancellationToken = default);
}
