using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Route;
using Microsoft.Extensions.Options;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Routing API 2ГИС (routing.api.2gis.com). Объезд строится по отрезкам между соседними точками
/// </summary>
public partial class TwoGisRouting : ITwoGisRouting
{
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly TwoGisOptions _options;

    public TwoGisRouting(IOptions<TwoGisOptions> options)
    {
        _options = options.Value;
    }

    /// <summary>
    /// Маршрут по дорогам через точки по порядку: отрезки строятся параллельно и склеиваются
    /// </summary>
    public async Task<RoadRoute> BuildAsync(IReadOnlyList<GeoPoint> points, CancellationToken cancellationToken = default)
    {
        if (points.Count < 2)
            throw new TwoGisException("Для маршрута нужно хотя бы две точки");
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new TwoGisException("Не задан ключ TwoGis:ApiKey");

        // Каждый отрезок «точка → следующая точка» — отдельным запросом, все параллельно:
        // на маршрут из нескольких остановок 2ГИС (по крайней мере с демо-ключом) отдаёт путь только до первой
        var legs = await Task.WhenAll(points.Zip(points.Skip(1),
            (from, to) => BuildPiece([from, to], cancellationToken)));

        var route = new RoadRoute();
        foreach (var leg in legs)
        {
            foreach (var point in leg.Geometry)
            {
                var last = route.Geometry.Count > 0 ? route.Geometry[^1] : null;
                if (last == null || last[0] != point[0] || last[1] != point[1])
                    route.Geometry.Add(point);
            }
            route.DistanceMeters += leg.DistanceMeters;
            route.DurationSeconds += leg.DurationSeconds;
        }

        return route;
    }

    /// <summary>
    /// Один запрос к Routing API: самый быстрый вариант с учётом пробок
    /// </summary>
    private async Task<RoadRoute> BuildPiece(List<GeoPoint> points, CancellationToken cancellationToken)
    {
        var body = new
        {
            points = points.Select(p => new { type = "stop", lon = p.Longitude, lat = p.Latitude }),
            locale = "ru",
            transport = _options.Transport,
            output = "detailed"
        };

        JsonDocument json;
        try
        {
            using var response = await _http.PostAsJsonAsync($"{_options.RoutingUrl}?key={_options.ApiKey}", body, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new TwoGisException($"Маршруты 2ГИС ответили {(int)response.StatusCode}: {Shorten(text)}");
            json = JsonDocument.Parse(text);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new TwoGisException("Маршруты 2ГИС не ответили: " + ex.Message, ex);
        }

        using (json)
        {
            var root = json.RootElement;
            if (!root.TryGetProperty("result", out var results) || results.ValueKind != JsonValueKind.Array || results.GetArrayLength() == 0)
            {
                var message = root.TryGetProperty("message", out var m) ? m.GetString() : null;
                throw new TwoGisException("2ГИС не нашёл маршрут" + (string.IsNullOrEmpty(message) ? "" : ": " + message));
            }

            // Первый вариант — самый быстрый с учётом пробок
            var best = results[0];
            var route = new RoadRoute
            {
                DistanceMeters = best.TryGetProperty("total_distance", out var d) ? d.GetDouble() : 0,
                DurationSeconds = best.TryGetProperty("total_duration", out var t) ? t.GetDouble() : 0
            };

            AddGeometry(route, best, "begin_pedestrian_path");
            if (best.TryGetProperty("maneuvers", out var maneuvers))
            {
                foreach (var maneuver in maneuvers.EnumerateArray())
                {
                    if (!maneuver.TryGetProperty("outcoming_path", out var path) || !path.TryGetProperty("geometry", out var geometry))
                        continue;
                    foreach (var segment in geometry.EnumerateArray())
                        AddLineString(route, segment);
                }
            }
            AddGeometry(route, best, "end_pedestrian_path");

            return route;
        }
    }

    /// <summary>
    /// Добавить к линии маршрута пешеходный кусок в начале или в конце
    /// </summary>
    private static void AddGeometry(RoadRoute route, JsonElement result, string property)
    {
        if (result.TryGetProperty(property, out var path) && path.TryGetProperty("geometry", out var geometry))
            AddLineString(route, geometry);
    }

    /// <summary>
    /// "LINESTRING(74.59 42.87, 74.60 42.88)" → точки [долгота, широта]
    /// </summary>
    private static void AddLineString(RoadRoute route, JsonElement segment)
    {
        if (!segment.TryGetProperty("selection", out var selection) || selection.GetString() is not { } wkt)
            return;

        foreach (Match match in PointRegex().Matches(wkt))
        {
            var lon = double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
            var lat = double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture);
            var last = route.Geometry.Count > 0 ? route.Geometry[^1] : null;
            if (last == null || last[0] != lon || last[1] != lat)
                route.Geometry.Add([lon, lat]);
        }
    }

    /// <summary>
    /// Обрезать ответ 2ГИС до 200 символов для сообщения об ошибке
    /// </summary>
    private static string Shorten(string text) => text.Length > 200 ? text[..200] + "…" : text;

    /// <summary>
    /// Пара «долгота широта» внутри LINESTRING
    /// </summary>
    [GeneratedRegex(@"(-?\d+(?:\.\d+)?)\s+(-?\d+(?:\.\d+)?)")]
    private static partial Regex PointRegex();
}
