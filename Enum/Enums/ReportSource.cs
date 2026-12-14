namespace Enum.Enums;

/// <summary>
/// Откуда пришло фото бака
/// </summary>
public enum ReportSource
{
    /// <summary>
    /// Житель сфотографировал камерой телефона прямо сейчас, место — геолокация телефона
    /// </summary>
    Camera,
    /// <summary>
    /// Житель загрузил готовое фото и ссылку на место в 2ГИС
    /// </summary>
    Upload,
    /// <summary>
    /// Муниципальная камера наблюдения (демо: камера телефона)
    /// </summary>
    CityCamera
}
