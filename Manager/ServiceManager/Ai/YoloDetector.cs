using System.Diagnostics;
using System.Text.RegularExpressions;
using DomainModel.Models.Model.Analysis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Manager.ServiceManager.Ai;

/// <summary>
/// YOLO-детектор на OnnxRuntime. Три шага: фото → квадрат 640×640 → модель → рамки на исходном фото.
/// Выход модели (YOLOv8 / YOLO11): [1, 4 + классы, 8400] — для каждой из 8400 рамок cx, cy, w, h и оценки по классам.
/// </summary>
public sealed partial class YoloDetector : IYoloDetector, IDisposable
{
    private const int Size = 640;               // модель обучена на квадрате 640×640
    private const float Gray = 114f / 255f;     // цвет полей вокруг фото, как при обучении

    private readonly AiOptions _options;
    private readonly InferenceSession? _session;

    public YoloDetector(IOptions<AiOptions> options, ILogger<YoloDetector> logger)
    {
        _options = options.Value;
        ModelPath = Path.Combine(AppContext.BaseDirectory, _options.ModelPath); // абсолютный путь Combine оставит как есть

        // Без модели сайт всё равно запускается: страница ИИ покажет Error
        if (!File.Exists(ModelPath))
        {
            Error = $"Файл модели не найден: {ModelPath}. Обучите модель (Training/train_bins_colab.ipynb) и положите bins.onnx в TrashTrack.Mvc/AiModels.";
            logger.LogWarning(Error);
            return;
        }

        try
        {
            _session = new InferenceSession(ModelPath);
            ClassNames = ReadClassNames(_session.ModelMetadata.CustomMetadataMap);
            logger.LogInformation("YOLO-модель загружена: {Path}, классов {Count}", ModelPath, ClassNames.Count);
        }
        catch (Exception ex)
        {
            Error = $"Не удалось загрузить модель {ModelPath}: {ex.Message}";
            logger.LogError(ex, "Не удалось загрузить YOLO-модель");
        }
    }

    public string ModelPath { get; }
    public string? Error { get; }
    public bool IsReady => _session != null;
    public IReadOnlyDictionary<int, string> ClassNames { get; } = new Dictionary<int, string>();

    /// <summary>
    /// Найти на фото баки, урны и мусор: рамки в пикселях исходного фото
    /// </summary>
    public async Task<DetectionOutput> DetectAsync(Stream image, CancellationToken cancellationToken = default)
    {
        if (_session == null)
            throw new InvalidOperationException(Error);

        var stopwatch = Stopwatch.StartNew();
        using var picture = await ImageLoader.LoadAsync(image, cancellationToken);
        picture.Mutate(x => x.AutoOrient()); // фото с телефона бывает повёрнуто через EXIF

        // 1. Вписываем фото в квадрат 640×640 с серыми полями (без искажения пропорций)
        var scale = Math.Min((float)Size / picture.Width, (float)Size / picture.Height);
        var width = Math.Max(1, (int)Math.Round(picture.Width * scale));
        var height = Math.Max(1, (int)Math.Round(picture.Height * scale));
        var padX = (Size - width) / 2;
        var padY = (Size - height) / 2;
        var input = ToTensor(picture, width, height, padX, padY);

        // 2. Прогоняем через модель
        var inputName = _session.InputMetadata.Keys.First();
        using var results = _session.Run([NamedOnnxValue.CreateFromTensor(inputName, input)]);
        var output = results[0].AsTensor<float>();

        // 3. Рамки из квадрата 640×640 переводим обратно в пиксели исходного фото
        var candidates = new List<Detection>();
        var anchors = output.Dimensions[2];
        var classCount = output.Dimensions[1] - 4;
        for (var i = 0; i < anchors; i++)
        {
            var classId = 0;
            for (var c = 1; c < classCount; c++)
                if (output[0, 4 + c, i] > output[0, 4 + classId, i])
                    classId = c;

            var confidence = output[0, 4 + classId, i];
            if (confidence < _options.ConfidenceThreshold)
                continue;

            float cx = output[0, 0, i], cy = output[0, 1, i], w = output[0, 2, i], h = output[0, 3, i];
            var left = Math.Clamp((cx - w / 2 - padX) / scale, 0, picture.Width);
            var top = Math.Clamp((cy - h / 2 - padY) / scale, 0, picture.Height);
            var right = Math.Clamp((cx + w / 2 - padX) / scale, 0, picture.Width);
            var bottom = Math.Clamp((cy + h / 2 - padY) / scale, 0, picture.Height);

            candidates.Add(new Detection
            {
                ClassId = classId,
                Label = ClassNames.GetValueOrDefault(classId, $"class_{classId}"),
                Confidence = confidence,
                X = left,
                Y = top,
                Width = right - left,
                Height = bottom - top
            });
        }

        return new DetectionOutput
        {
            ImageWidth = picture.Width,
            ImageHeight = picture.Height,
            Detections = RemoveDuplicates(candidates),
            ElapsedMs = stopwatch.ElapsedMilliseconds
        };
    }

    /// <summary>
    /// Пиксели → тензор [1, 3, 640, 640]: три плоскости R, G, B со значениями 0..1
    /// </summary>
    private static DenseTensor<float> ToTensor(Image<Rgb24> picture, int width, int height, int padX, int padY)
    {
        var tensor = new DenseTensor<float>([1, 3, Size, Size]);
        tensor.Fill(Gray);

        using var resized = picture.Clone(x => x.Resize(width, height));
        resized.ProcessPixelRows(rows =>
        {
            for (var y = 0; y < rows.Height; y++)
            {
                var row = rows.GetRowSpan(y);
                for (var x = 0; x < row.Length; x++)
                {
                    tensor[0, 0, padY + y, padX + x] = row[x].R / 255f;
                    tensor[0, 1, padY + y, padX + x] = row[x].G / 255f;
                    tensor[0, 2, padY + y, padX + x] = row[x].B / 255f;
                }
            }
        });
        return tensor;
    }

    /// <summary>
    /// NMS: модель видит один бак несколькими похожими рамками — из пересекающихся рамок одного класса оставляем самую уверенную
    /// </summary>
    private List<Detection> RemoveDuplicates(List<Detection> candidates)
    {
        var result = new List<Detection>();
        foreach (var detection in candidates.OrderByDescending(d => d.Confidence))
        {
            var duplicate = result.Any(kept => kept.ClassId == detection.ClassId && Overlap(kept, detection) > _options.IouThreshold);
            if (!duplicate)
                result.Add(detection);
        }
        return result;
    }

    /// <summary>
    /// IoU: площадь пересечения рамок / площадь их объединения (0 — не касаются, 1 — совпадают)
    /// </summary>
    private static float Overlap(Detection a, Detection b)
    {
        var width = Math.Max(0, Math.Min(a.X + a.Width, b.X + b.Width) - Math.Max(a.X, b.X));
        var height = Math.Max(0, Math.Min(a.Y + a.Height, b.Y + b.Height) - Math.Max(a.Y, b.Y));
        var intersection = width * height;
        var union = a.Width * a.Height + b.Width * b.Height - intersection;
        return union <= 0 ? 0 : intersection / union;
    }

    /// <summary>
    /// ultralytics кладёт имена классов в метаданные ONNX строкой вида "{0: 'empty', 1: 'full'}"
    /// </summary>
    private static Dictionary<int, string> ReadClassNames(IReadOnlyDictionary<string, string> metadata)
    {
        return ClassNameRegex().Matches(metadata.GetValueOrDefault("names", ""))
            .ToDictionary(m => int.Parse(m.Groups[1].Value), m => m.Groups[2].Value);
    }

    /// <summary>
    /// Пара «номер: 'имя'» в строке классов из метаданных ONNX
    /// </summary>
    [GeneratedRegex(@"(\d+)\s*:\s*['""]([^'""]*)['""]")]
    private static partial Regex ClassNameRegex();

    /// <summary>
    /// Освободить сессию OnnxRuntime
    /// </summary>
    public void Dispose() => _session?.Dispose();
}
