using DomainModel.Models.Model.Geo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Common.Route;

namespace TrashTrack.Mvc.Routes;

/// <summary>
/// Маршруты мусоровоза. Только для сотрудников Тазалыка
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class RouteController : TrashTrackController
{
    private readonly IRouteService _service;

    public RouteController(ILoggerFactory loggerFactory, IRouteService service) : base(loggerFactory)
    {
        _service = service;
    }

    /// <summary>
    /// Маршрут от водителя до площадки
    /// </summary>
    /// <param name="binId">Площадка</param>
    /// <param name="latitude">Где водитель (пусто — от автобазы)</param>
    /// <param name="longitude">Где водитель</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpGet]
    [Route("to/{binId:guid}")]
    public async Task<ActionResult> ToBin(Guid binId, double? latitude, double? longitude, CancellationToken cancellationToken)
    {
        var result = await _service.ToBin(binId, Point(latitude, longitude), cancellationToken);
        _logger.Log($"Маршрут до {binId}: {result.Message}", result.State);
        return Answer(result.IsOK, result.Message, result.MessageCode, result.Data);
    }

    /// <summary>
    /// Объезд всех полных площадок в лучшем порядке и до полигона ТБО
    /// </summary>
    /// <param name="latitude">Где водитель (пусто — от автобазы)</param>
    /// <param name="longitude">Где водитель</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpGet]
    [Route("optimal")]
    public async Task<ActionResult> Optimal(double? latitude, double? longitude, CancellationToken cancellationToken)
    {
        var result = await _service.Optimal(Point(latitude, longitude), cancellationToken);
        _logger.Log($"Оптимальный маршрут: {result.Message}", result.State);
        return Answer(result.IsOK, result.Message, result.MessageCode, result.Data);
    }

    private ActionResult Answer(bool ok, string message, string code, object? route)
    {
        if (!ok)
            Response.StatusCode = code == "404" ? StatusCodes.Status404NotFound : StatusCodes.Status400BadRequest;
        return JsonContent(new { state = ok, message, route });
    }

    private static GeoPoint? Point(double? latitude, double? longitude) =>
        latitude is { } lat && longitude is { } lon ? new GeoPoint(lat, lon) : null;
}
