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
/// YOLO-детектор на OnnxRuntime. Понимает два формата выхода ultralytics:
/// [1, 4 + классы, N] (YOLOv8 / YOLO11, без NMS) и [1, N, 6] (end-to-end, с NMS внутри модели).
/// Модель загружается при первом обращении, поэтому сайт стартует и без файла модели.
/// </summary>
public sealed partial class YoloDetector : IYoloDetector, IDisposable
{
    private const int DefaultInputSize = 640;
    private const float PadValue = 114f / 255f;

    private readonly AiOptions _options;
    private readonly ILogger<YoloDetector> _logger;
    private readonly object _loadLock = new();

    private InferenceSession? _session;
    private string _inputName = "images";
    private int _inputSize = DefaultInputSize;
    private Dictionary<int, string> _classNames = new();
    private bool _loadAttempted;
    private string? _error;

    public YoloDetector(IOptions<AiOptions> options, ILogger<YoloDetector> logger)
    {
        _options = options.Value;
        _logger = logger;
        ModelPath = Path.IsPathRooted(_options.ModelPath)
            ? _options.ModelPath
            : Path.Combine(AppContext.BaseDirectory, _options.ModelPath);
    }

    public string ModelPath { get; }

    public bool IsReady => EnsureLoaded();

    public string? Error
    {
        get
        {
            EnsureLoaded();
            return _error;
        }
    }

    public IReadOnlyDictionary<int, string> ClassNames
    {
        get
        {
            EnsureLoaded();
            return _classNames;
        }
    }

    public async Task<DetectionOutput> DetectAsync(Stream image, CancellationToken cancellationToken = default)
    {
        if (!EnsureLoaded())
            throw new InvalidOperationException(_error ?? "Модель не загружена");

        var stopwatch = Stopwatch.StartNew();

        using var picture = await LoadImage(image, cancellationToken);
        // Фото с телефона часто повёрнуто через EXIF: приводим к тому виду, который видит человек
        picture.Mutate(x => x.AutoOrient());

        var (tensor, scale, padX, padY) = Preprocess(picture);

        using var results = _session!.Run(new[] { NamedOnnxValue.CreateFromTensor(_inputName, tensor) });
        var output = results[0].AsTensor<float>();

        var detections = Postprocess(output, scale, padX, padY, picture.Width, picture.Height);
        stopwatch.Stop();

        return new DetectionOutput
        {
            ImageWidth = picture.Width,
            ImageHeight = picture.Height,
            Detections = detections,
            ElapsedMs = stopwatch.ElapsedMilliseconds
        };
    }

    /// <summary>
    /// Читаем картинку; ошибки ImageSharp превращаем в свои, чтобы сервисы не зависели от этой библиотеки
    /// </summary>
    private static async Task<Image<Rgb24>> LoadImage(Stream image, CancellationToken cancellationToken)
    {
        try
        {
            return await Image.LoadAsync<Rgb24>(image, cancellationToken);
        }
        catch (UnknownImageFormatException ex)
        {
            throw new InvalidImageException("Файл не похож на изображение", ex);
        }
        catch (InvalidImageContentException ex)
        {
            throw new InvalidImageException("Изображение повреждено", ex);
        }
    }

    /// <summary>
    /// Letterbox: вписываем фото в квадрат с серыми полями, без искажения пропорций
    /// </summary>
    private (DenseTensor<float> Tensor, float Scale, int PadX, int PadY) Preprocess(Image<Rgb24> picture)
    {
        var size = _inputSize;
        var scale = Math.Min((float)size / picture.Width, (float)size / picture.Height);
        var width = Math.Max(1, (int)Math.Round(picture.Width * scale));
        var height = Math.Max(1, (int)Math.Round(picture.Height * scale));
        var padX = (size - width) / 2;
        var padY = (size - height) / 2;

        var plane = size * size;
        var buffer = new float[3 * plane];
        Array.Fill(buffer, PadValue);

        using var resized = picture.Clone(x => x.Resize(width, height));
        resized.ProcessPixelRows(accessor =>
        {
            for (var y = 0; y < accessor.Height; y++)
            {
                var row = accessor.GetRowSpan(y);
                var offset = (y + padY) * size + padX;
                for (var x = 0; x < row.Length; x++)
                {
                    var pixel = row[x];
                    buffer[offset + x] = pixel.R / 255f;
                    buffer[plane + offset + x] = pixel.G / 255f;
                    buffer[2 * plane + offset + x] = pixel.B / 255f;
                }
            }
        });

        return (new DenseTensor<float>(buffer, new[] { 1, 3, size, size }), scale, padX, padY);
    }

    private List<Detection> Postprocess(Tensor<float> output, float scale, int padX, int padY, int imageWidth, int imageHeight)
    {
        var dims = output.Dimensions.ToArray();
        var data = output.ToArray();
        var candidates = new List<Detection>();

        if (dims.Length != 3)
            throw new InvalidOperationException($"Неожиданная форма выхода модели: [{string.Join(", ", dims)}]");

        if (dims[2] == 6 && dims[1] != 6)
        {
            // End-to-end формат: [1, N, 6] = x1, y1, x2, y2, уверенность, класс. NMS уже сделан моделью
            var count = dims[1];
            for (var i = 0; i < count; i++)
            {
                var row = i * 6;
                var confidence = data[row + 4];
                if (confidence < _options.ConfidenceThreshold)
                    continue;

                candidates.Add(CreateDetection((int)data[row + 5], confidence,
                    data[row], data[row + 1], data[row + 2], data[row + 3],
                    scale, padX, padY, imageWidth, imageHeight));
            }

            return candidates.OrderByDescending(d => d.Confidence).ToList();
        }

        // Классический формат: [1, 4 + классы, N] = cx, cy, w, h, затем оценки по каждому классу
        var channels = dims[1];
        var anchors = dims[2];
        var classCount = channels - 4;
        if (classCount <= 0)
            throw new InvalidOperationException($"Неожиданная форма выхода модели: [{string.Join(", ", dims)}]");

        for (var i = 0; i < anchors; i++)
        {
            var bestClass = 0;
            var bestScore = 0f;
            for (var c = 0; c < classCount; c++)
            {
                var score = data[(4 + c) * anchors + i];
                if (score > bestScore)
                {
                    bestScore = score;
                    bestClass = c;
                }
            }

            if (bestScore < _options.ConfidenceThreshold)
                continue;

            var cx = data[i];
            var cy = data[anchors + i];
            var w = data[2 * anchors + i];
            var h = data[3 * anchors + i];

            candidates.Add(CreateDetection(bestClass, bestScore,
                cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2,
                scale, padX, padY, imageWidth, imageHeight));
        }

        return NonMaxSuppression(candidates, _options.IouThreshold);
    }

    /// <summary>
    /// Переводим рамку из координат квадрата 640×640 обратно в координаты исходного фото
    /// </summary>
    private Detection CreateDetection(int classId, float confidence, float x1, float y1, float x2, float y2,
        float scale, int padX, int padY, int imageWidth, int imageHeight)
    {
        var left = Math.Clamp((x1 - padX) / scale, 0, imageWidth);
        var top = Math.Clamp((y1 - padY) / scale, 0, imageHeight);
        var right = Math.Clamp((x2 - padX) / scale, 0, imageWidth);
        var bottom = Math.Clamp((y2 - padY) / scale, 0, imageHeight);

        return new Detection
        {
            ClassId = classId,
            Label = _classNames.TryGetValue(classId, out var name) ? name : $"class_{classId}",
            Confidence = confidence,
            X = left,
            Y = top,
            Width = right - left,
            Height = bottom - top
        };
    }

    /// <summary>
    /// Убираем дубли: из пересекающихся рамок одного класса оставляем самую уверенную
    /// </summary>
    private static List<Detection> NonMaxSuppression(List<Detection> candidates, float iouThreshold)
    {
        var result = new List<Detection>();
        foreach (var group in candidates.GroupBy(d => d.ClassId))
        {
            var sorted = group.OrderByDescending(d => d.Confidence).ToList();
            while (sorted.Count > 0)
            {
                var best = sorted[0];
                result.Add(best);
                sorted.RemoveAt(0);
                sorted.RemoveAll(other => IoU(best, other) > iouThreshold);
            }
        }

        return result.OrderByDescending(d => d.Confidence).ToList();
    }

    private static float IoU(Detection a, Detection b)
    {
        var left = Math.Max(a.X, b.X);
        var top = Math.Max(a.Y, b.Y);
        var right = Math.Min(a.X + a.Width, b.X + b.Width);
        var bottom = Math.Min(a.Y + a.Height, b.Y + b.Height);

        var intersection = Math.Max(0, right - left) * Math.Max(0, bottom - top);
        var union = a.Width * a.Height + b.Width * b.Height - intersection;
        return union <= 0 ? 0 : intersection / union;
    }

    private bool EnsureLoaded()
    {
        if (_session != null)
            return true;

        lock (_loadLock)
        {
            if (_session != null)
                return true;

            // Файл могли положить после старта: пробуем снова, пока его нет
            if (_loadAttempted && File.Exists(ModelPath) == false)
                return false;

            _loadAttempted = true;

            if (!File.Exists(ModelPath))
            {
                _error = $"Файл модели не найден: {ModelPath}. Обучите модель (Training/train_bins_colab.ipynb) и положите bins.onnx в TrashTrack.Mvc/AiModels.";
                _logger.LogWarning(_error);
                return false;
            }

            try
            {
                var session = new InferenceSession(ModelPath);
                var input = session.InputMetadata.First();
                _inputName = input.Key;

                var dims = input.Value.Dimensions;
                _inputSize = dims.Length == 4 && dims[2] > 0 ? dims[2] : DefaultInputSize;
                _classNames = ReadClassNames(session.ModelMetadata.CustomMetadataMap);

                _session = session;
                _error = null;
                _logger.LogInformation("YOLO-модель загружена: {Path}, вход {Size}×{Size}, классов {Count}",
                    ModelPath, _inputSize, _inputSize, _classNames.Count);
                return true;
            }
            catch (Exception ex)
            {
                _error = $"Не удалось загрузить модель {ModelPath}: {ex.Message}";
                _logger.LogError(ex, "Не удалось загрузить YOLO-модель");
                return false;
            }
        }
    }

    /// <summary>
    /// ultralytics кладёт имена классов в метаданные ONNX строкой вида "{0: 'bin_empty', 1: 'bin_full'}"
    /// </summary>
    private static Dictionary<int, string> ReadClassNames(IReadOnlyDictionary<string, string> metadata)
    {
        var names = new Dictionary<int, string>();
        if (!metadata.TryGetValue("names", out var raw))
            return names;

        foreach (Match match in ClassNameRegex().Matches(raw))
            names[int.Parse(match.Groups[1].Value)] = match.Groups[2].Value;

        return names;
    }

    [GeneratedRegex(@"(\d+)\s*:\s*['""]([^'""]*)['""]")]
    private static partial Regex ClassNameRegex();

    public void Dispose()
    {
        _session?.Dispose();
    }
}
