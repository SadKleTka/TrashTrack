using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Route;
using Models.DefaultModels;

namespace Service.Common.Route;

/// <summary>
/// Маршруты мусоровоза
/// </summary>
public interface IRouteService
{
    /// <summary>
    /// Маршрут от водителя до одной площадки
    /// </summary>
    /// <param name="binId">Площадка</param>
    /// <param name="from">Где водитель (null — от автобазы)</param>
    /// <param name="cancellationToken">Токен отмены</param>
    Task<DataExecuteResult<RouteResult>> ToBin(Guid binId, GeoPoint? from, CancellationToken cancellationToken = default);

    /// <summary>
    /// Объезд всех полных площадок в лучшем порядке и до полигона
    /// </summary>
    Task<DataExecuteResult<RouteResult>> Optimal(GeoPoint? from, CancellationToken cancellationToken = default);
}
