using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Service.Common.Bins;

namespace TrashTrack.Mvc.Bins;

/// <summary>
/// Площадки на карте мусоровоза. Только для сотрудников Тазалыка
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BinController : TrashTrackController
{
    private readonly IBinService _service;

    public BinController(ILoggerFactory loggerFactory, IBinService service) : base(loggerFactory)
    {
        _service = service;
    }

    /// <summary>
    /// Все площадки; сначала те, куда нужен мусоровоз
    /// </summary>
    [HttpGet]
    public async Task<ActionResult> GetAll(CancellationToken cancellationToken)
    {
        var bins = await _service.GetAll(cancellationToken);
        return JsonContent(new
        {
            state = true,
            message = $"Площадок: {bins.Count}, ждут мусоровоз: {bins.Count(b => b.NeedsPickup)}",
            bins
        });
    }

    /// <summary>
    /// Мусор вывезен
    /// </summary>
    /// <param name="id">Площадка</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpPost]
    [Route("{id:guid}/collected")]
    public async Task<ActionResult> Collected(Guid id, CancellationToken cancellationToken)
    {
        Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId);
        var result = await _service.MarkCollected(id, userId, cancellationToken);
        _logger.Log($"Площадка {id}: {result.Message}", result.State);

        if (result.MessageCode == "404")
            Response.StatusCode = StatusCodes.Status404NotFound;

        return JsonContent(new { state = result.IsOK, message = result.Message, bin = result.Data });
    }
}
