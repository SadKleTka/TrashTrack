using DomainModel.Models.Model.Analysis;

namespace Manager.ServiceManager.Ai;

/// <summary>
/// Детектор объектов на фото (YOLO, ONNX)
/// </summary>
public interface IYoloDetector
{
    /// <summary>
    /// Модель загружена и готова к работе
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    /// Почему модель не загрузилась (null, если всё хорошо)
    /// </summary>
    string? Error { get; }

    /// <summary>
    /// Полный путь к файлу модели
    /// </summary>
    string ModelPath { get; }

    /// <summary>
    /// Классы модели: номер → имя
    /// </summary>
    IReadOnlyDictionary<int, string> ClassNames { get; }

    /// <summary>
    /// Найти объекты на фото
    /// </summary>
    /// <param name="image">Поток с изображением (jpg, png, webp...)</param>
    /// <param name="cancellationToken">Токен отмены</param>
    Task<DetectionOutput> DetectAsync(Stream image, CancellationToken cancellationToken = default);
}
