using DomainModel.Models.Model.Analysis;
using Models.DefaultModels;

namespace Service.Common.Analysis;

/// <summary>
/// Сервис ИИ-анализа фото мусорных баков
/// </summary>
public interface IAnalysisService
{
    /// <summary>
    /// Проанализировать фото: заполненность, мусор рядом, типы мусора
    /// </summary>
    /// <param name="image">Поток с изображением</param>
    /// <param name="cancellationToken">Токен отмены</param>
    Task<DataExecuteResult<AnalysisResult>> AnalyzePhoto(Stream image, CancellationToken cancellationToken = default);

    /// <summary>
    /// Состояние нейросети: загружена ли модель, какие у неё классы и как они настроены
    /// </summary>
    AiStatus GetStatus();
}

/// <summary>
/// Состояние нейросети
/// </summary>
public record AiStatus(bool IsReady, string? Error, string ModelPath, List<AiClassStatus> Classes);

/// <summary>
/// Класс модели и его смысл из настроек (Configured = false — класс не описан в Ai:Classes)
/// </summary>
public record AiClassStatus(int Id, string Name, bool Configured, string? Kind, int? FillLevel, string? WasteType);
