using Enum.Enums;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Serialization;

namespace TrashTrack.Mvc;

/// <summary>
/// Глобальный API-контроллер для сервиса
/// </summary>
public abstract class TrashTrackController : ControllerBase
{
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
        Converters = { new StringEnumConverter() }
    };

    /// <summary>
    /// Максимальный размер фото
    /// </summary>
    protected const long MaxPhotoSize = 10 * 1024 * 1024;

    private static readonly string[] PhotoExtensions = [".jpg", ".jpeg", ".png", ".webp", ".bmp"];

    protected AppLogger _logger { get; }

    protected TrashTrackController(ILoggerFactory loggerFactory)
    {
        var baseLogger = loggerFactory.CreateLogger(GetType());
        _logger = new AppLogger(baseLogger);
    }

    /// <summary>
    /// Возвращает JSON на запросы
    /// </summary>
    /// <param name="value">Объект для сериализации в JSON</param>
    protected ContentResult JsonContent(object value)
    {
        var jsonString = JsonConvert.SerializeObject(value, JsonSettings);

        return new ContentResult
        {
            Content = jsonString,
            ContentType = "application/json"
        };
    }

    /// <summary>
    /// Проверка присланного фото: есть, не больше 10 МБ, картинка. Возвращает текст ошибки или null
    /// </summary>
    protected static string? CheckPhoto(IFormFile? photo, out string extension)
    {
        extension = Path.GetExtension(photo?.FileName ?? "").ToLowerInvariant();
        if (photo == null || photo.Length == 0)
            return "Фото не выбрано";
        if (photo.Length > MaxPhotoSize)
            return "Фото слишком большое (максимум 10 МБ)";

        if (extension == "" && photo.ContentType == "image/jpeg")
            extension = ".jpg";
        if (!PhotoExtensions.Contains(extension) || !photo.ContentType.StartsWith("image/"))
            return "Допустимые форматы: jpg, png, webp, bmp";
        return null;
    }
}

/// <summary>
/// Класс для создания логов
/// </summary>
public class AppLogger
{
    private readonly ILogger _logger;

    public AppLogger(ILogger logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// Логирует в зависимости от статуса
    /// </summary>
    /// <param name="message">Сообщение</param>
    /// <param name="state">Статус</param>
    public void Log(string message, ExecuteState state)
    {
        if (state == ExecuteState.Error)
            _logger.LogError(message);
        else
            _logger.LogInformation(message);
    }
}
