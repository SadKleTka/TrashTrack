using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using DomainModel.Models.Model.Geo;

namespace Manager.ServiceManager.TwoGis;

/// <summary>
/// Понимает ссылки 2ГИС:
/// https://2gis.kg/bishkek/geo/74.6036,42.8746 — точка (долгота, широта);
/// https://2gis.kg/bishkek/firm/70000001019330409 и /geo/70030076160040748 — объект, координаты берём из Places API;
/// ...?m=74.6036%2C42.8746%2F17 — центр карты;
/// https://go.2gis.com/xxxx — короткая ссылка, сначала раскрываем редирект.
/// Ходим только на домены 2ГИС, чтобы ссылкой нельзя было заставить сервер стучаться куда угодно.
/// </summary>
public partial class TwoGisLinkResolver : ITwoGisLinkResolver
{
    private const int MaxRedirects = 5;

    private readonly HttpClient _http;
    private readonly ITwoGisCatalog _catalog;

    public TwoGisLinkResolver(ITwoGisCatalog catalog)
    {
        _catalog = catalog;
        // Редиректы раскрываем сами: так проверяем домен на каждом шаге
        _http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(10) };
    }

    /// <summary>
    /// Ссылка 2ГИС или координаты «широта, долгота» → точка на карте
    /// </summary>
    public async Task<GeoPoint> ResolveAsync(string link, CancellationToken cancellationToken = default)
    {
        link = (link ?? string.Empty).Trim();
        if (link.Length == 0)
            throw new TwoGisException("Вставьте ссылку на место в 2ГИС");

        // Координаты, скопированные из 2ГИС: «42.874600, 74.603600»
        var raw = RawCoordinatesRegex().Match(link);
        if (raw.Success)
            return CheckRange(new GeoPoint(Parse(raw.Groups[1].Value), Parse(raw.Groups[2].Value)));

        if (!Uri.TryCreate(link, UriKind.Absolute, out var uri) || !IsTwoGisHost(uri))
            throw new TwoGisException("Нужна ссылка 2ГИС (2gis.kg, 2gis.ru, go.2gis.com) или координаты «широта, долгота»");

        for (var i = 0; i <= MaxRedirects; i++)
        {
            var point = await TryParseUri(uri, cancellationToken);
            if (point != null)
                return CheckRange(point);

            var next = await FollowRedirect(uri, cancellationToken);
            if (next == null)
                break;
            uri = next;
        }

        throw new TwoGisException("В ссылке 2ГИС не нашлось места. Откройте точку в 2ГИС, нажмите «Поделиться» и скопируйте ссылку");
    }

    /// <summary>
    /// Достать точку из адреса: /geo/координаты, /firm/номер или центр карты ?m=
    /// </summary>
    private async Task<GeoPoint?> TryParseUri(Uri uri, CancellationToken cancellationToken)
    {
        var path = WebUtility.UrlDecode(uri.AbsolutePath);

        // /geo/74.6036,42.8746 — сама точка
        var geo = GeoPointRegex().Match(path);
        if (geo.Success)
            return new GeoPoint(Parse(geo.Groups[2].Value), Parse(geo.Groups[1].Value));

        // /firm/<id> или /geo/<id> — объект 2ГИС: здание, площадка, организация
        var objectId = ObjectIdRegex().Match(path);
        if (objectId.Success)
        {
            var point = await _catalog.GetPointByIdAsync(objectId.Groups[1].Value, cancellationToken);
            if (point != null)
                return point;
        }

        // ?m=74.6036,42.8746/17 — центр карты (менее точно, поэтому в последнюю очередь)
        var query = WebUtility.UrlDecode(uri.Query);
        var center = MapCenterRegex().Match(query);
        if (center.Success)
            return new GeoPoint(Parse(center.Groups[2].Value), Parse(center.Groups[1].Value));

        return null;
    }

    /// <summary>
    /// Следующий адрес редиректа (только на домены 2ГИС), null — редиректа нет
    /// </summary>
    private async Task<Uri?> FollowRedirect(Uri uri, CancellationToken cancellationToken)
    {
        HttpResponseMessage response;
        try
        {
            response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new TwoGisException("Не удалось открыть ссылку 2ГИС: " + ex.Message, ex);
        }

        using (response)
        {
            var status = (int)response.StatusCode;
            if (status is < 300 or >= 400 || response.Headers.Location == null)
                return null;

            var next = response.Headers.Location.IsAbsoluteUri
                ? response.Headers.Location
                : new Uri(uri, response.Headers.Location);

            if (!IsTwoGisHost(next))
                throw new TwoGisException("Ссылка ведёт не на 2ГИС");

            return next;
        }
    }

    /// <summary>
    /// Ссылка ведёт на домен 2ГИС по http(s)
    /// </summary>
    private static bool IsTwoGisHost(Uri uri)
    {
        if (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return false;

        var host = uri.Host.ToLowerInvariant();
        return TwoGisHostRegex().IsMatch(host);
    }

    /// <summary>
    /// Проверить, что широта и долгота в допустимых пределах
    /// </summary>
    private static GeoPoint CheckRange(GeoPoint point)
    {
        if (point.Latitude is < -90 or > 90 || point.Longitude is < -180 or > 180)
            throw new TwoGisException("Координаты вне допустимого диапазона");
        return point;
    }

    /// <summary>
    /// Число с точкой независимо от языка системы
    /// </summary>
    private static double Parse(string value) => double.Parse(value, CultureInfo.InvariantCulture);

    /// <summary>
    /// Координаты текстом: «42.8746, 74.6036»
    /// </summary>
    [GeneratedRegex(@"^\s*(-?\d{1,2}\.\d+)\s*[,;\s]\s*(-?\d{1,3}\.\d+)\s*$")]
    private static partial Regex RawCoordinatesRegex();

    /// <summary>
    /// Точка в пути ссылки: /geo/долгота,широта
    /// </summary>
    [GeneratedRegex(@"/geo/(-?\d{1,3}\.\d+),(-?\d{1,2}\.\d+)")]
    private static partial Regex GeoPointRegex();

    /// <summary>
    /// Номер объекта в пути ссылки: /firm/номер или /geo/номер
    /// </summary>
    [GeneratedRegex(@"/(?:firm|geo)/(\d{10,})")]
    private static partial Regex ObjectIdRegex();

    /// <summary>
    /// Центр карты в параметре m=долгота,широта
    /// </summary>
    [GeneratedRegex(@"[?&]m=(-?\d{1,3}\.\d+),(-?\d{1,2}\.\d+)")]
    private static partial Regex MapCenterRegex();

    /// <summary>
    /// Домены 2ГИС: 2gis.kg, 2gis.ru, go.2gis.com и других стран
    /// </summary>
    [GeneratedRegex(@"^(?:[a-z0-9-]+\.)*2gis\.(?:kg|ru|kz|com|ae|uz|az|am|ge|by|cl|cz|it|ua)$")]
    private static partial Regex TwoGisHostRegex();
}
