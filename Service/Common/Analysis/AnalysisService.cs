using DomainModel.Models.Model.Analysis;
using Enum.Enums;
using Manager.ServiceManager.Ai;
using Microsoft.Extensions.Options;
using Models.DefaultModels;

namespace Service.Common.Analysis;

/// <summary>
/// Превращает сырые рамки YOLO в понятный результат: насколько полон бак и нужен ли вывоз.
/// Смысл каждого класса модели берётся из appsettings → Ai:Classes
/// </summary>
public class AnalysisService : IAnalysisService
{
    private readonly IYoloDetector _detector;
    private readonly Dictionary<string, AiClassRule> _rules;

    public AnalysisService(IYoloDetector detector, IOptions<AiOptions> options)
    {
        _detector = detector;
        _rules = options.Value.Classes;
    }

    /// <summary>
    /// Прогнать фото через YOLO, отсеять неуверенные рамки и оценить заполненность
    /// </summary>
    public async Task<DataExecuteResult<AnalysisResult>> AnalyzePhoto(Stream image, CancellationToken cancellationToken = default)
    {
        if (!_detector.IsReady)
            return new(_detector.Error ?? "Модель не загружена", ExecuteState.Error, "503");

        DetectionOutput output;
        try
        {
            output = await _detector.DetectAsync(image, cancellationToken);
        }
        catch (InvalidImageException ex)
        {
            return new(ex.Message, ExecuteState.Error, "415");
        }

        var detections = new List<Detection>();
        foreach (var detection in output.Detections)
        {
            var rule = _rules.GetValueOrDefault(detection.Label);
            // У класса может быть свой порог: например, overfull без бака на фото — частая ложная тревога
            if (detection.Confidence < (rule?.MinConfidence ?? 0))
                continue;

            detection.Kind = rule?.Kind ?? DetectionKind.Unknown;
            detections.Add(detection);
        }

        var result = Interpret(detections);
        result.ImageWidth = output.ImageWidth;
        result.ImageHeight = output.ImageHeight;
        result.ElapsedMs = output.ElapsedMs;
        return new("Фото проанализировано", ExecuteState.OK, "200", result);
    }

    /// <summary>
    /// Загружена ли модель и как её классы описаны в Ai:Classes
    /// </summary>
    public AiStatus GetStatus()
    {
        var classes = _detector.ClassNames
            .OrderBy(c => c.Key)
            .Select(c =>
            {
                var rule = _rules.GetValueOrDefault(c.Value);
                return new AiClassStatus(c.Key, c.Value, rule != null, rule?.Kind.ToString(), rule?.FillLevel, rule?.WasteType?.ToString());
            })
            .ToList();

        return new AiStatus(_detector.IsReady, _detector.Error, _detector.ModelPath, classes);
    }

    /// <summary>
    /// Рамки → заполненность самого полного бака, мусор рядом, урны и статус
    /// </summary>
    private AnalysisResult Interpret(List<Detection> detections)
    {
        // Заполненность каждого бака на фото (у класса бака в настройках есть FillLevel)
        var binLevels = detections
            .Where(d => d.Kind == DetectionKind.Bin)
            .Select(d => _rules[d.Label].FillLevel)
            .OfType<int>()
            .ToList();

        // Типы мусора вне бака
        var wasteTypes = detections
            .Where(d => d.Kind == DetectionKind.Garbage)
            .Select(d => _rules[d.Label].WasteType ?? WasteType.Household)
            .Distinct()
            .ToList();

        // Урны выносят руками до ближайшего контейнера: мусоровозу они не интересны, в заполненность не идут
        var urnCount = detections.Count(d => d.Kind == DetectionKind.Urn);

        // Берём самый полный бак: вывозить надо, даже если полон только один из нескольких
        int? fillLevel = binLevels.Count > 0 ? binLevels.Max() : null;
        var hasGarbageNearby = wasteTypes.Count > 0;

        var status = fillLevel switch
        {
            _ when hasGarbageNearby => FillStatus.Overflow, // мусор рядом с баком — это переполнение
            null => FillStatus.Unknown,
            < 35 => FillStatus.Empty,
            < 70 => FillStatus.Half,
            < 95 => FillStatus.Full,
            _ => FillStatus.Overflow
        };

        return new AnalysisResult
        {
            FillLevel = fillLevel,
            Status = status,
            HasGarbageNearby = hasGarbageNearby,
            BinCount = binLevels.Count,
            UrnCount = urnCount,
            WasteTypes = wasteTypes,
            Summary = BuildSummary(status, fillLevel, wasteTypes, binLevels.Count, urnCount, detections.Count),
            Detections = detections
        };
    }

    /// <summary>
    /// Короткий текст для человека: насколько полон бак и что ещё видно на фото
    /// </summary>
    private static string BuildSummary(FillStatus status, int? fillLevel, List<WasteType> wasteTypes, int binCount, int urnCount, int detectionCount)
    {
        if (detectionCount == 0)
            return "На фото не найдено ни баков, ни мусора";

        if (status == FillStatus.Unknown && urnCount > 0)
            return "На фото только урна — её выносят вручную, мусоровоз не нужен";

        var text = status switch
        {
            FillStatus.Empty => $"Бак почти пустой (~{fillLevel}%)",
            FillStatus.Half => $"Бак заполнен наполовину (~{fillLevel}%)",
            FillStatus.Full => $"Бак полный (~{fillLevel}%), нужен вывоз",
            FillStatus.Overflow when fillLevel != null => $"Переполнено (~{fillLevel}%), срочный вывоз",
            FillStatus.Overflow => "Мусор вне бака, срочный вывоз",
            _ => "Бак на фото не найден"
        };

        if (binCount > 1)
            text += $"; баков на фото: {binCount}";
        if (wasteTypes.Contains(WasteType.Bulky))
            text += "; есть крупногабарит — нужен самосвал с погрузчиком";
        if (wasteTypes.Contains(WasteType.Construction))
            text += "; есть строительный мусор";
        if (wasteTypes.Contains(WasteType.Green))
            text += "; есть ветки/листья";

        return text;
    }
}
