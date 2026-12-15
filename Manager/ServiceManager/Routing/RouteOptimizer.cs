using DomainModel.Models.Model.Geo;
using Manager.ServiceManager.Geo;

namespace Manager.ServiceManager.Routing;

/// <summary>
/// Задача коммивояжёра с приоритетами: жадный старт «к ближайшему» и улучшение 2-opt.
/// Цена маршрута = длина пути + UrgencyWeight × (сколько проехали до каждой срочной площадки).
/// Так переполненные баки попадают в начало, но машина не мечется через весь город ради них.
/// Расстояния — по прямой: для порядка объезда этого хватает, точную линию по дорогам строит 2ГИС.
/// </summary>
public class RouteOptimizer : IRouteOptimizer
{
    /// <summary>
    /// Насколько дорого заставлять срочную площадку ждать: 0.5 = каждый метр до неё стоит ещё полметра пути
    /// </summary>
    private const double UrgencyWeight = 0.5;

    /// <summary>
    /// Во сколько раз срочная площадка «ближе» при выборе следующей точки жадным алгоритмом
    /// </summary>
    private const double UrgencyAttraction = 2;

    /// <summary>
    /// Выбрать до maxStops площадок и найти короткий порядок объезда со срочными пораньше
    /// </summary>
    public List<RouteStop> Optimize(GeoPoint start, IReadOnlyList<RouteStop> stops, GeoPoint? finish, int maxStops)
    {
        // Машина не резиновая: если площадок много, берём срочные, потом ближайшие
        var selected = stops
            .OrderByDescending(s => s.Urgent)
            .ThenBy(s => GeoMath.DistanceMeters(start, s.Point))
            .Take(Math.Max(1, maxStops))
            .ToList();

        if (selected.Count <= 1)
            return selected;

        var order = Greedy(start, selected);
        return TwoOpt(start, order, finish);
    }

    /// <summary>
    /// Жадный порядок: каждый раз едем к ближайшей площадке, срочные притягивают сильнее
    /// </summary>
    private static List<RouteStop> Greedy(GeoPoint start, List<RouteStop> stops)
    {
        var left = new List<RouteStop>(stops);
        var order = new List<RouteStop>();
        var current = start;

        while (left.Count > 0)
        {
            var next = left.MinBy(s => GeoMath.DistanceMeters(current, s.Point) / (s.Urgent ? UrgencyAttraction : 1))!;
            order.Add(next);
            left.Remove(next);
            current = next.Point;
        }

        return order;
    }

    /// <summary>
    /// 2-opt: разворачиваем куски маршрута, пока это уменьшает цену
    /// </summary>
    private static List<RouteStop> TwoOpt(GeoPoint start, List<RouteStop> order, GeoPoint? finish)
    {
        var best = order;
        var bestCost = Cost(start, best, finish);
        var improved = true;
        var guard = 0;

        while (improved && guard++ < 100)
        {
            improved = false;
            for (var i = 0; i < best.Count - 1; i++)
            {
                for (var k = i + 1; k < best.Count; k++)
                {
                    var candidate = new List<RouteStop>(best);
                    candidate.Reverse(i, k - i + 1);
                    var cost = Cost(start, candidate, finish);
                    if (cost + 0.01 < bestCost)
                    {
                        best = candidate;
                        bestCost = cost;
                        improved = true;
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    /// Цена порядка: длина пути до полигона + штраф за ожидание срочных площадок
    /// </summary>
    private static double Cost(GeoPoint start, List<RouteStop> order, GeoPoint? finish)
    {
        double travelled = 0;
        double waiting = 0;
        var current = start;

        foreach (var stop in order)
        {
            travelled += GeoMath.DistanceMeters(current, stop.Point);
            if (stop.Urgent)
                waiting += travelled;
            current = stop.Point;
        }

        if (finish != null)
            travelled += GeoMath.DistanceMeters(current, finish);

        return travelled + UrgencyWeight * waiting;
    }
}
