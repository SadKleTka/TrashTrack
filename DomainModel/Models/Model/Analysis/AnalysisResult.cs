using Enum.Enums;

namespace DomainModel.Models.Model.Analysis;

/// <summary>
/// Итог анализа фото: что видит ИИ и что из этого следует для вывоза
/// </summary>
public class AnalysisResult
{
    /// <summary>
    /// Заполненность самого полного бака на фото, 0..100. Null — бак не найден
    /// </summary>
    public int? FillLevel { get; set; }

    /// <summary>
    /// Итоговый статус
    /// </summary>
    public FillStatus Status { get; set; }

    /// <summary>
    /// Рядом с баками лежит мусор
    /// </summary>
    public bool HasGarbageNearby { get; set; }

    /// <summary>
    /// Сколько найдено контейнеров, которые вывозит мусоровоз
    /// </summary>
    public int BinCount { get; set; }

    /// <summary>
    /// Сколько найдено маленьких урн (их выносят руками, мусоровоз не нужен)
    /// </summary>
    public int UrnCount { get; set; }

    /// <summary>
    /// Мусоровозу есть что вывозить: на фото контейнер или куча мусора
    /// </summary>
    public bool NeedsTruck => BinCount > 0 || HasGarbageNearby;

    /// <summary>
    /// Типы мусора вне бака (крупногабарит, строймусор и т.д.)
    /// </summary>
    public List<WasteType> WasteTypes { get; set; } = [];

    /// <summary>
    /// Короткое описание для человека
    /// </summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// Ширина фото, в координатах которого даны рамки
    /// </summary>
    public int ImageWidth { get; set; }

    /// <summary>
    /// Высота фото, в координатах которого даны рамки
    /// </summary>
    public int ImageHeight { get; set; }

    /// <summary>
    /// Все найденные объекты
    /// </summary>
    public List<AnalysisDetection> Detections { get; set; } = [];

    /// <summary>
    /// Время работы нейросети, мс
    /// </summary>
    public long ElapsedMs { get; set; }
}

/// <summary>
/// Найденный объект вместе с его смыслом из настроек
/// </summary>
public class AnalysisDetection : Detection
{
    /// <summary>
    /// Бак или мусор вне бака
    /// </summary>
    public DetectionKind Kind { get; set; }
}
