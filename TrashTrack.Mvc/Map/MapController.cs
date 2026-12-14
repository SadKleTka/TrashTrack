using Enum.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Manager.ServiceManager.TwoGis;

namespace TrashTrack.Mvc.Map;

/// <summary>
/// РљРѕРЅС‚СЂРѕР»Р»РµСЂ РЅР°СЃС‚СЂРѕРµРє РєР°СЂС‚С‹ 2Р“РРЎ
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class MapController : TrashTrackController
{
    private readonly TwoGisOptions _options;

    public MapController(ILoggerFactory loggerFactory, IOptions<TwoGisOptions> options) : base(loggerFactory)
    {
        _options = options.Value;
    }

    /// <summary>
    /// РљР»СЋС‡ MapGL, С†РµРЅС‚СЂ, Р·СѓРј Рё РіСЂР°РЅРёС†С‹ С„СЂР°РіРјРµРЅС‚Р° РєР°СЂС‚С‹
    /// </summary>
    [HttpGet]
    [Route("config")]
    public ActionResult GetConfig()
    {
        var hasKey = !string.IsNullOrWhiteSpace(_options.ApiKey);
        _logger.Log("Р’С‹РґР°РЅС‹ РЅР°СЃС‚СЂРѕР№РєРё РєР°СЂС‚С‹", hasKey ? ExecuteState.OK : ExecuteState.Error);

        return JsonContent(new
        {
            state = hasKey,
            message = hasKey ? "РќР°СЃС‚СЂРѕР№РєРё РєР°СЂС‚С‹ РїРѕР»СѓС‡РµРЅС‹" : "РќРµ Р·Р°РґР°РЅ РєР»СЋС‡ TwoGis:ApiKey РІ appsettings",
            key = _options.ApiKey,
            center = _options.Center,
            zoom = _options.Zoom,
            minZoom = _options.MinZoom,
            maxBounds = new { southWest = _options.SouthWest, northEast = _options.NorthEast }
        });
    }
}
