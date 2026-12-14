using DomainModel.Models.Model.Report;
using Enum.Enums;
using Microsoft.AspNetCore.Mvc;
using Service.Common.Report;

namespace TrashTrack.Mvc.Report;

/// <summary>
/// Фото контейнерных площадок от жителей и городских камер
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class ReportController : TrashTrackController
{
    private const long MaxPhotoSize = 10 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];

    private readonly IReportService _service;

    public ReportController(ILoggerFactory loggerFactory, IReportService service) : base(loggerFactory)
    {
        _service = service;
    }

    /// <summary>
    /// Фото, сделанное камерой прямо сейчас. Место бака — геолокация телефона (или место городской камеры)
    /// </summary>
    /// <param name="photo">Кадр с камеры</param>
    /// <param name="latitude">Широта</param>
    /// <param name="longitude">Долгота</param>
    /// <param name="accuracy">Точность геолокации, м</param>
    /// <param name="cityCamera">true — кадр с муниципальной камеры</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpPost]
    [Route("camera")]
    [RequestSizeLimit(MaxPhotoSize + 64 * 1024)]
    public async Task<ActionResult> Camera(IFormFile? photo, [FromForm] double? latitude, [FromForm] double? longitude,
        [FromForm] double? accuracy, [FromForm] bool cityCamera, CancellationToken cancellationToken)
    {
        return await Submit(photo, new ReportSubmission
        {
            Source = cityCamera ? ReportSource.CityCamera : ReportSource.Camera,
            Latitude = latitude,
            Longitude = longitude,
            Accuracy = accuracy
        }, cancellationToken);
    }

    /// <summary>
    /// Готовое фото и ссылка на место в 2ГИС. Геометка фото должна совпасть с местом из ссылки
    /// </summary>
    /// <param name="photo">Оригинал фото с геометкой</param>
    /// <param name="twoGisLink">Ссылка на место в 2ГИС или координаты «широта, долгота»</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpPost]
    [Route("upload")]
    [RequestSizeLimit(MaxPhotoSize + 64 * 1024)]
    public async Task<ActionResult> Upload(IFormFile? photo, [FromForm] string? twoGisLink, CancellationToken cancellationToken)
    {
        return await Submit(photo, new ReportSubmission
        {
            Source = ReportSource.Upload,
            TwoGisLink = twoGisLink
        }, cancellationToken);
    }

    private async Task<ActionResult> Submit(IFormFile? photo, ReportSubmission submission, CancellationToken cancellationToken)
    {
        if (photo == null || photo.Length == 0)
            return BadRequest(new { state = false, message = "Фото не выбрано" });

        if (photo.Length > MaxPhotoSize)
            return BadRequest(new { state = false, message = "Фото слишком большое (максимум 10 МБ)" });

        var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(extension) && photo.ContentType == "image/jpeg")
            extension = ".jpg";
        if (!AllowedExtensions.Contains(extension) || !photo.ContentType.StartsWith("image/"))
            return BadRequest(new { state = false, message = "Допустимые форматы: jpg, png, webp, bmp" });

        using (var memory = new MemoryStream())
        {
            await photo.CopyToAsync(memory, cancellationToken);
            submission.Photo = memory.ToArray();
        }
        submission.Extension = extension;

        var result = await _service.Submit(submission, cancellationToken);
        _logger.Log($"Фото площадки ({submission.Source}): {result.Message}", result.State);

        // Отказ по проверкам — не ошибка сервера: отвечаем 200, а причину кладём в state/message/checks.
        // Так страница покажет все проверки, а не только текст ошибки
        if (result.IsError && result.MessageCode is "503")
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;

        return JsonContent(new
        {
            state = result.IsOK,
            message = result.Message,
            result = result.Data
        });
    }
}
