using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Достаёт координаты из ссылки 2ГИС
/// </summary>
public interface ITwoGisLinkResolver
{
    /// <summary>
    /// Ссылка 2ГИС (полная или go.2gis.com) или «широта, долгота» → точка; не подошла — TwoGisException
    /// </summary>
    Task<GeoPoint> ResolveAsync(string link, CancellationToken cancellationToken = default);
}
