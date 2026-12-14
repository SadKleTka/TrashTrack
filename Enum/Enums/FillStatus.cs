namespace Enum.Enums;

/// <summary>
/// Заполненность мусорного бака
/// </summary>
public enum FillStatus
{
    /// <summary>
    /// Бак на фото не найден
    /// </summary>
    Unknown,
    /// <summary>
    /// Пустой
    /// </summary>
    Empty,
    /// <summary>
    /// Заполнен наполовину
    /// </summary>
    Half,
    /// <summary>
    /// Полный, пора вывозить
    /// </summary>
    Full,
    /// <summary>
    /// Переполнен или мусор лежит рядом
    /// </summary>
    Overflow
}
