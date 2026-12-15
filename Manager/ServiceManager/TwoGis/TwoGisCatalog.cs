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

    /// <summary>
    /// Координаты объекта 2ГИС по его номеру
    /// </summary>
    public async Task<GeoPoint?> GetPointByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var url = $"{_options.CatalogUrl}/byid?id={Uri.EscapeDataString(id)}&fields=items.point&key={_options.ApiKey}";
        using var json = await GetJson(url, cancellationToken);
        return ReadItems(json.RootElement).Select(i => i.Point).FirstOrDefault();
    }

    /// <summary>
    /// Ближайший «мусорный контейнер» в 2ГИС в радиусе от точки
    /// </summary>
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

    /// <summary>
    /// Район, жилмассив и улица точки через обратный геокодер 2ГИС
    /// </summary>
    public async Task<PlaceArea> GetAreaAsync(GeoPoint point, CancellationToken cancellationToken = default)
    {
        var url = $"{_options.CatalogUrl}/geocode?lat={point.Latitude.ToString(CultureInfo.InvariantCulture)}" +
                  $"&lon={point.Longitude.ToString(CultureInfo.InvariantCulture)}&fields=items.adm_div&key={_options.ApiKey}";
        using var json = await GetJson(url, cancellationToken);
        if (!json.RootElement.TryGetProperty("result", out var result) || !result.TryGetProperty("items", out var items))
            return new PlaceArea(null, null, null);

        string? district = null, livingArea = null, street = null;
        foreach (var item in items.EnumerateArray())
        {
            var type = Text(item, "type");
            var name = Text(item, "name");

            // Первый объект — то, что прямо в точке: улица или дом («проспект Чуй, 304»)
            if (street == null && type is "street" or "building" && name != null)
                street = type == "street" ? name : name.Split(',')[0];

            if (type == "adm_div" && Text(item, "subtype") == "district")
                district ??= name;
            if (type == "adm_div" && Text(item, "subtype") == "living_area")
                livingArea ??= name;

            // У дома и улицы район и жилмассив лежат внутри: «Свердловский район», «Ак-Орго ж/м»
            if (item.TryGetProperty("adm_div", out var parents))
                foreach (var parent in parents.EnumerateArray())
                {
                    if (Text(parent, "type") == "district") district ??= Text(parent, "name");
                    if (Text(parent, "type") == "living_area") livingArea ??= Text(parent, "name");
                }
        }
        return new PlaceArea(district, livingArea, street);
    }

    /// <summary>
    /// Строковое свойство JSON-объекта (null — нет или не строка)
    /// </summary>
    private static string? Text(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary>
    /// GET-запрос к Places API; сетевые ошибки → TwoGisException
    /// </summary>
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

    /// <summary>
    /// Названия и координаты объектов из ответа Places API
    /// </summary>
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
