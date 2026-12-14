using System.Globalization;
using System.Text.Json;
using DomainModel.Models.Model.Geo;
using Manager.ServiceManager.Geo;
using Microsoft.Extensions.Options;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Places API 2ГИС (catalog.api.2gis.com)
/// </summary>
public class TwoGisCatalog : ITwoGisCatalog
{
    private const string ContainerQuery = "мусорный контейнер";

    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly TwoGisOptions _options;

    public TwoGisCatalog(IOptions<TwoGisOptions> options)
    {
        _options = options.Value;
    }

    public async Task<GeoPoint?> GetPointByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var url = $"{_options.CatalogUrl}/byid?id={Uri.EscapeDataString(id)}&fields=items.point&key={_options.ApiKey}";
        using var json = await GetJson(url, cancellationToken);
        return ReadItems(json.RootElement).Select(i => i.Point).FirstOrDefault();
    }

    public async Task<(string Name, double DistanceMeters)?> FindNearestContainerAsync(GeoPoint point, double radiusMeters, CancellationToken cancellationToken = default)
    {
        var url = $"{_options.CatalogUrl}?q={Uri.EscapeDataString(ContainerQuery)}" +
                  $"&point={point.Longitude.ToString(CultureInfo.InvariantCulture)},{point.Latitude.ToString(CultureInfo.InvariantCulture)}" +
                  $"&radius={(int)radiusMeters}&sort=distance&fields=items.point&key={_options.ApiKey}";
        using var json = await GetJson(url, cancellationToken);

        // Поиск 2ГИС иногда отдаёт объекты чуть дальше радиуса — считаем расстояние сами
        return ReadItems(json.RootElement)
            .Select(i => (i.Name, DistanceMeters: GeoMath.DistanceMeters(point, i.Point)))
            .Where(i => i.DistanceMeters <= radiusMeters)
            .OrderBy(i => i.DistanceMeters)
            .Select(i => ((string Name, double DistanceMeters)?)i)
            .FirstOrDefault();
    }

    private async Task<JsonDocument> GetJson(string url, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey))
            throw new TwoGisException("Не задан ключ TwoGis:ApiKey");

        try
        {
            await using var stream = await _http.GetStreamAsync(url, cancellationToken);
            return await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            throw new TwoGisException("Поиск 2ГИС не ответил: " + ex.Message, ex);
        }
    }

    private static IEnumerable<(string Name, GeoPoint Point)> ReadItems(JsonElement root)
    {
        if (!root.TryGetProperty("result", out var result) || !result.TryGetProperty("items", out var items))
            yield break;

        foreach (var item in items.EnumerateArray())
        {
            if (!item.TryGetProperty("point", out var point))
                continue;
            var name = item.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            yield return (name, new GeoPoint(point.GetProperty("lat").GetDouble(), point.GetProperty("lon").GetDouble()));
        }
    }
}
