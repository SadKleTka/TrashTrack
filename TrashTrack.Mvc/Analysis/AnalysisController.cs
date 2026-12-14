using Microsoft.AspNetCore.Mvc;
using Service.Common.Analysis;

namespace TrashTrack.Mvc.Analysis;

/// <summary>
/// ИИ-анализ фото мусорных баков (YOLO)
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AnalysisController : TrashTrackController
{
    private const long MaxPhotoSize = 10 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];

    private readonly IAnalysisService _analysisService;

    public AnalysisController(ILoggerFactory loggerFactory, IAnalysisService analysisService) : base(loggerFactory)
    {
        _analysisService = analysisService;
    }

    /// <summary>
    /// Проанализировать фото: заполненность бака, мусор рядом, типы мусора
    /// </summary>
    /// <param name="photo">Фото (jpg, png, webp, bmp; до 10 МБ)</param>
    /// <param name="cancellationToken">Токен отмены</param>
    [HttpPost]
    [RequestSizeLimit(MaxPhotoSize + 64 * 1024)]
    public async Task<ActionResult> Analyze(IFormFile? photo, CancellationToken cancellationToken)
    {
        if (photo == null || photo.Length == 0)
            return BadRequest(new { state = false, message = "Файл не выбран" });

        if (photo.Length > MaxPhotoSize)
            return BadRequest(new { state = false, message = "Файл слишком большой (максимум 10 МБ)" });

        var extension = Path.GetExtension(photo.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension) || !photo.ContentType.StartsWith("image/"))
            return BadRequest(new { state = false, message = "Допустимые форматы: jpg, png, webp, bmp" });

        await using var stream = photo.OpenReadStream();
        var result = await _analysisService.AnalyzePhoto(stream, cancellationToken);
        _logger.Log(result.Message, result.State);

        if (result.IsError)
        {
            Response.StatusCode = result.MessageCode switch
            {
                "415" => StatusCodes.Status415UnsupportedMediaType,
                _ => StatusCodes.Status503ServiceUnavailable
            };
        }

        return JsonContent(new
        {
            state = result.IsOK,
            message = result.Message,
            result = result.Result
        });
    }

    /// <summary>
    /// Состояние нейросети: загружена ли модель и как настроены её классы
    /// </summary>
    [HttpGet]
    [Route("status")]
    public ActionResult Status()
    {
        var status = _analysisService.GetStatus();

        return JsonContent(new
        {
            state = status.IsReady,
            message = status.IsReady ? "Модель готова" : status.Error,
            status
        });
    }
}
