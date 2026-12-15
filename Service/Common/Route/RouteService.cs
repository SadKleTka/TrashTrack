using DataManager.DataContract;
using DomainModel.Models.Model.Bins;
using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Route;
using Enum.Enums;
using Manager.ServiceManager.Geo;
using Manager.ServiceManager.Routing;
using Manager.ServiceManager.TwoGis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Models.DefaultModels;
using Service.Common.Bins;
using Service.Common.Schedule;

namespace Service.Common.Route;

/// <summary>
/// Маршруты мусоровоза: порядок объезда считает оптимизатор, линию по дорогам — 2ГИС
/// </summary>
public class RouteService : IRouteService
{
    // Если 2ГИС не ответил, время в пути считаем по средней скорости мусоровоза в городе
    private const double FallbackSpeedMetersPerSecond = 25 / 3.6;

    private readonly AppDbContext _context;
    private readonly IRouteOptimizer _optimizer;
    private readonly ITwoGisRouting _routing;
    private readonly RouteOptions _options;
    private readonly ILogger<RouteService> _logger;
    private readonly IScheduleService _schedule;

    public RouteService(AppDbContext context, IRouteOptimizer optimizer, ITwoGisRouting routing,
        IOptions<RouteOptions> options, ILogger<RouteService> logger, IScheduleService schedule)
    {
        _context = context;
        _optimizer = optimizer;
        _routing = routing;
        _options = options.Value;
        _logger = logger;
        _schedule = schedule;
    }

    /// <summary>
    /// Маршрут от водителя (или автобазы) до одной площадки
    /// </summary>
    public async Task<DataExecuteResult<RouteResult>> ToBin(Guid binId, GeoPoint? from, CancellationToken cancellationToken = default)
    {
        var bin = await _context.Bins.AsNoTracking().FirstOrDefaultAsync(b => b.BinId == binId, cancellationToken);
        if (bin == null)
            return new DataExecuteResult<RouteResult>("Площадка не найдена", ExecuteState.Error, "404");

        var start = from ?? Depot();
        if (start == null)
            return new DataExecuteResult<RouteResult>("Нет геолокации водителя и не задана автобаза Routing:Depot", ExecuteState.Error, "400");

        var route = new RouteResult { Start = start, Stops = [BinService.ToView(bin, _schedule.ForBin(bin))] };
        var message = await Draw(route);
        return new DataExecuteResult<RouteResult>(message, ExecuteState.OK, "200", route);
    }

    /// <summary>
    /// Объезд полных площадок в лучшем порядке, срочные пораньше, и до полигона
    /// </summary>
    public async Task<DataExecuteResult<RouteResult>> Optimal(GeoPoint? from, CancellationToken cancellationToken = default)
    {
        var start = from ?? Depot();
        if (start == null)
            return new DataExecuteResult<RouteResult>("Нет геолокации водителя и не задана автобаза Routing:Depot", ExecuteState.Error, "400");

        var bins = (await _context.Bins.AsNoTracking()
                .Where(b => b.Status == FillStatus.Full || b.Status == FillStatus.Overflow)
                .ToListAsync(cancellationToken))
            .Select(b => BinService.ToView(b, _schedule.ForBin(b)))
            .ToDictionary(b => b.Id);

        if (bins.Count == 0)
            return new DataExecuteResult<RouteResult>("Полных баков нет — ехать некуда", ExecuteState.OK, "204",
                new RouteResult { Start = start });

        var finish = Landfill();
        var order = _optimizer.Optimize(
            start,
            bins.Values.Select(b => new RouteStop(b.Id, new GeoPoint(b.Latitude, b.Longitude), IsUrgent(b))).ToList(),
            finish,
            _options.MaxStops);

        var route = new RouteResult
        {
            Start = start,
            Stops = order.Select(s => bins[s.Id]).ToList(),
            Finish = finish
        };

        var message = await Draw(route);
        if (bins.Count > route.Stops.Count)
            message += $". В рейс взято {route.Stops.Count} из {bins.Count} площадок, остальные — следующим рейсом";
        return new DataExecuteResult<RouteResult>(message, ExecuteState.OK, "200", route);
    }

    /// <summary>
    /// Линия маршрута по дорогам 2ГИС, а если 2ГИС не ответил — по прямой, чтобы водитель всё равно видел порядок
    /// </summary>
    private async Task<string> Draw(RouteResult route)
    {
        var points = new List<GeoPoint> { route.Start };
        points.AddRange(route.Stops.Select(s => new GeoPoint(s.Latitude, s.Longitude)));
        if (route.Finish != null)
            points.Add(route.Finish);

        try
        {
            var road = await _routing.BuildAsync(points);
            route.Geometry = road.Geometry;
            route.DistanceMeters = road.DistanceMeters;
            route.DurationSeconds = road.DurationSeconds;
            route.ByRoads = true;
            return "Маршрут построен по дорогам 2ГИС";
        }
        catch (TwoGisException ex)
        {
            _logger.LogWarning("Маршрут по прямой: {Message}", ex.Message);
            route.Geometry = points.Select(p => new[] { p.Longitude, p.Latitude }).ToList();
            route.DistanceMeters = points.Zip(points.Skip(1), GeoMath.DistanceMeters).Sum();
            route.DurationSeconds = route.DistanceMeters / FallbackSpeedMetersPerSecond;
            route.ByRoads = false;
            return "2ГИС не построил маршрут (" + ex.Message + "), показан по прямой";
        }
    }

    /// <summary>
    /// Срочно: переполнен, мусор вокруг или по графику машина сюда сегодня не едет
    /// </summary>
    private static bool IsUrgent(BinView bin) => bin.Status == FillStatus.Overflow || bin.HasGarbageNearby || bin.OffSchedule;

    /// <summary>
    /// Точка автобазы из настроек
    /// </summary>
    private GeoPoint? Depot() => ToPoint(_options.Depot);

    /// <summary>
    /// Точка полигона из настроек
    /// </summary>
    private GeoPoint? Landfill() => ToPoint(_options.Landfill);

    /// <summary>
    /// Массив [долгота, широта] из настроек → точка (null — не задана)
    /// </summary>
    private static GeoPoint? ToPoint(double[] lonLat) =>
        lonLat.Length >= 2 ? new GeoPoint(lonLat[1], lonLat[0]) : null;
}
