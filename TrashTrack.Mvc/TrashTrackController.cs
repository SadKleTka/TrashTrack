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
    // camelCase и enum строками: в JS удобнее result.status === "Full", чем 3
    private static readonly JsonSerializerSettings JsonSettings = new()
    {
        ContractResolver = new CamelCasePropertyNamesContractResolver(),
        Converters = { new StringEnumConverter() }
    };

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
