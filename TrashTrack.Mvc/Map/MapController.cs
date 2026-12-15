using Enum.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Manager.ServiceManager.TwoGis;

namespace TrashTrack.Mvc.Map;

/// <summary>
/// Контроллер настроек карты 2ГИС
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
    /// Ключ MapGL, центр, зум и границы фрагмента карты
    /// </summary>
    [HttpGet]
    [Route("config")]
    public ActionResult GetConfig()
    {
        var hasKey = !string.IsNullOrWhiteSpace(_options.ApiKey);
        _logger.Log("Выданы настройки карты", hasKey ? ExecuteState.OK : ExecuteState.Error);

        return JsonContent(new
        {
            state = hasKey,
            message = hasKey ? "Настройки карты получены" : "Не задан ключ TwoGis:ApiKey в appsettings",
            key = _options.ApiKey,
            center = _options.Center,
            zoom = _options.Zoom,
            minZoom = _options.MinZoom,
            maxBounds = new { southWest = _options.SouthWest, northEast = _options.NorthEast }
        });
    }
}
