using Microsoft.AspNetCore.Mvc;
using Service.Common.Photo;

namespace TrashTrack.Mvc.Photo;

/// <summary>
/// Фото площадок из БД. Открыто без входа: тег img не умеет слать JWT, а номер фото случайный и не угадывается
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class PhotoController : TrashTrackController
{
    private readonly IPhotoService _photoService;

    public PhotoController(ILoggerFactory loggerFactory, IPhotoService photoService) : base(loggerFactory)
    {
        _photoService = photoService;
    }

    /// <summary>
    /// Картинка по номеру; браузер кэширует её на год, потому что фото под номером не меняется
    /// </summary>
    [HttpGet("{id:guid}")]
    [ResponseCache(Duration = 31536000, Location = ResponseCacheLocation.Any)]
    public async Task<ActionResult> Get(Guid id, CancellationToken cancellationToken)
    {
        var result = await _photoService.Get(id, cancellationToken);
        if (!result.IsOK || result.Data == null)
        {
            var notFound = JsonContent(new { state = false, message = result.Message });
            notFound.StatusCode = 404;
            return notFound;
        }
        return File(result.Data.Data, result.Data.ContentType);
    }
}
