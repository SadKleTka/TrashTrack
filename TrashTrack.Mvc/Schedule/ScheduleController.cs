using DomainModel.Models.Model.Geo;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Common.Schedule;

namespace TrashTrack.Mvc.Schedule;

/// <summary>
/// График подворового вывоза Тазалыка (по посту мэрии). Только для сотрудников Тазалыка
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ScheduleController : TrashTrackController
{
    private readonly IScheduleService _service;

    public ScheduleController(ILoggerFactory loggerFactory, IScheduleService service) : base(loggerFactory)
    {
        _service = service;
    }

    /// <summary>
    /// Когда машина Тазалыка приезжает в это место по графику
    /// </summary>
    /// <param name="latitude">Широта</param>
    /// <param name="longitude">Долгота</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpGet]
    public async Task<ActionResult> ForPoint(double latitude, double longitude, CancellationToken cancellationToken)
    {
        var result = await _service.ForPoint(new GeoPoint(latitude, longitude), cancellationToken);
        _logger.Log($"График для {latitude}, {longitude}: {result.Message}", result.State);

        if (!result.IsOK)
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return JsonContent(new { state = result.IsOK, message = result.Message, schedule = result.Data });
    }
}
