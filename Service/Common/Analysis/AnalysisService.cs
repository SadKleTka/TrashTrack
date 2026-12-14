using DomainModel.Models.Model.Analysis;
using Enum.Enums;
using Manager.ServiceManager.Ai;
using Microsoft.Extensions.Options;

namespace Service.Common.Analysis;

/// <summary>
/// Превращает сырые рамки YOLO в понятный результат: насколько полон бак и нужен ли вывоз
/// </summary>
public class AnalysisService : IAnalysisService
{
    private readonly IYoloDetector _detector;
    private readonly AiOptions _options;

    public AnalysisService(IYoloDetector detector, IOptions<AiOptions> options)
    {
        _detector = detector;
        _options = options.Value;
    }

    public async Task<AnalysisExecuteResult> AnalyzePhoto(Stream image, CancellationToken cancellationToken = default)
    {
        if (!_detector.IsReady)
            return new AnalysisExecuteResult { State = ExecuteState.Error, Message = _detector.Error ?? "Модель не загружена", MessageCode = "503" };

        DetectionOutput output;
        try
        {
            output = await _detector.DetectAsync(image, cancellationToken);
        }
        catch (InvalidImageException ex)
        {
            return new AnalysisExecuteResult { State = ExecuteState.Error, Message = ex.Message, MessageCode = "415" };
        }

        var detections = output.Detections
            // У класса может быть свой порог: например, overfull без бака на фото — частая ложная тревога
            .Where(d => d.Confidence >= (FindRule(d.Label)?.MinConfidence ?? 0))
            .Select(d => new AnalysisDetection
            {
                ClassId = d.ClassId,
                Label = d.Label,
                Confidence = d.Confidence,
                X = d.X,
                Y = d.Y,
                Width = d.Width,
                Height = d.Height,
                Kind = FindRule(d.Label)?.Kind ?? DetectionKind.Unknown
            })
            .ToList();

        var result = Interpret(detections);
        result.ImageWidth = output.ImageWidth;
        result.ImageHeight = output.ImageHeight;
        result.ElapsedMs = output.ElapsedMs;

        return new AnalysisExecuteResult { State = ExecuteState.OK, Message = "Фото проанализировано", MessageCode = "200", Result = result };
    }

    public AiStatus GetStatus()
    {
        var classes = _detector.ClassNames
            .OrderBy(c => c.Key)
            .Select(c =>
            {
                var rule = FindRule(c.Value);
                return new AiClassStatus(c.Key, c.Value, rule != null, rule?.Kind.ToString(), rule?.FillLevel, rule?.WasteType?.ToString());
            })
            .ToList();

        return new AiStatus(_detector.IsReady, _detector.Error, _detector.ModelPath, classes);
    }

    private AnalysisResult Interpret(List<AnalysisDetection> detections)
    {
        var bins = detections
            .Select(d => (Detection: d, Rule: FindRule(d.Label)))
            .Where(x => x.Rule is { Kind: DetectionKind.Bin, FillLevel: not null })
            .ToList();

        var garbage = detections
            .Select(d => (Detection: d, Rule: FindRule(d.Label)))
            .Where(x => x.Rule is { Kind: DetectionKind.Garbage })
            .ToList();

        // Урны выносят руками до ближайшего контейнера: мусоровозу они не интересны, в заполненность не идут
        var urnCount = detections.Count(d => d.Kind == DetectionKind.Urn);

        // Берём самый полный бак: вывозить надо, даже если полон только один из нескольких
        int? fillLevel = bins.Count > 0 ? bins.Max(x => x.Rule!.FillLevel!.Value) : null;
        var hasGarbageNearby = garbage.Count > 0;
        var wasteTypes = garbage
            .Select(x => x.Rule!.WasteType ?? WasteType.Household)
            .Distinct()
            .ToList();

        var status = fillLevel switch
        {
            null => FillStatus.Unknown,
            < 35 => FillStatus.Empty,
            < 70 => FillStatus.Half,
            < 95 => FillStatus.Full,
            _ => FillStatus.Overflow
        };

        // Мусор рядом с баком — это переполнение, даже если сам бак модель сочла неполным
        if (hasGarbageNearby)
            status = FillStatus.Overflow;

        return new AnalysisResult
        {
            FillLevel = fillLevel,
            Status = status,
            HasGarbageNearby = hasGarbageNearby,
            BinCount = bins.Count,
            UrnCount = urnCount,
            WasteTypes = wasteTypes,
            Summary = BuildSummary(status, fillLevel, wasteTypes, bins.Count, urnCount, detections.Count),
            Detections = detections
        };
    }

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

    private AiClassRule? FindRule(string label)
    {
        return _options.Classes.GetValueOrDefault(label);
    }
}
