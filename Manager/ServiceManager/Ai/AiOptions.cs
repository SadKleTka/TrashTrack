using Enum.Enums;

namespace Manager.ServiceManager.Ai;

/// <summary>
/// Настройки нейросети из секции "Ai" в appsettings
/// </summary>
public class AiOptions
{
    public const string Section = "Ai";

    /// <summary>
    /// Путь к ONNX-модели. Относительный путь считается от папки запуска приложения
    /// </summary>
    public string ModelPath { get; set; } = "AiModels/bins.onnx";

    /// <summary>
    /// Минимальная уверенность, ниже которой объект отбрасывается
    /// </summary>
    public float ConfidenceThreshold { get; set; } = 0.35f;

    /// <summary>
    /// Порог перекрытия рамок для подавления дублей (NMS)
    /// </summary>
    public float IouThreshold { get; set; } = 0.45f;

    /// <summary>
    /// Что означает каждый класс модели. Ключ — имя класса из датасета
    /// </summary>
    public Dictionary<string, AiClassRule> Classes { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Смысл одного класса модели
/// </summary>
public class AiClassRule
{
    /// <summary>
    /// Бак или мусор вне бака
    /// </summary>
    public DetectionKind Kind { get; set; }

    /// <summary>
    /// Для бака: заполненность 0..100, которую означает класс
    /// </summary>
    public int? FillLevel { get; set; }

    /// <summary>
    /// Для мусора вне бака: его тип
    /// </summary>
    public WasteType? WasteType { get; set; }

    /// <summary>
    /// Своя минимальная уверенность для класса (например, повыше для overfull, чтобы не было ложных тревог).
    /// Null — общий ConfidenceThreshold
    /// </summary>
    public float? MinConfidence { get; set; }
}
