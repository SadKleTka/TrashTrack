using Enum.Enums;

namespace DomainModel.Models.Model.Analysis;

/// <summary>
/// Один объект, найденный нейросетью на фото
/// </summary>
public class Detection
{
    /// <summary>
    /// Номер класса в модели
    /// </summary>
    public int ClassId { get; set; }

    /// <summary>
    /// Название класса из модели (например, bin_full)
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Уверенность модели, 0..1
    /// </summary>
    public float Confidence { get; set; }

    /// <summary>
    /// Левый край рамки в пикселях исходного фото
    /// </summary>
    public float X { get; set; }

    /// <summary>
    /// Верхний край рамки в пикселях исходного фото
    /// </summary>
    public float Y { get; set; }

    /// <summary>
    /// Ширина рамки в пикселях
    /// </summary>
    public float Width { get; set; }

    /// <summary>
    /// Высота рамки в пикселях
    /// </summary>
    public float Height { get; set; }

    /// <summary>
    /// Что это по настройкам Ai:Classes: бак, урна или мусор вне бака. Заполняет AnalysisService
    /// </summary>
    public DetectionKind Kind { get; set; }
}
