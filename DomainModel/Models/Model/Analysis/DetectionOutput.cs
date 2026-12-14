namespace DomainModel.Models.Model.Analysis;

/// <summary>
/// Сырой результат работы детектора по одному фото
/// </summary>
public class DetectionOutput
{
    /// <summary>
    /// Ширина фото после поворота по EXIF
    /// </summary>
    public int ImageWidth { get; set; }

    /// <summary>
    /// Высота фото после поворота по EXIF
    /// </summary>
    public int ImageHeight { get; set; }

    /// <summary>
    /// Найденные объекты, по убыванию уверенности
    /// </summary>
    public List<Detection> Detections { get; set; } = [];

    /// <summary>
    /// Время работы нейросети, мс
    /// </summary>
    public long ElapsedMs { get; set; }
}
