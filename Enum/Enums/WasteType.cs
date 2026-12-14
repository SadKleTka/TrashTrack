namespace Enum.Enums;

/// <summary>
/// Тип мусора — от него зависит, какая техника нужна для вывоза
/// </summary>
public enum WasteType
{
    /// <summary>
    /// Бытовой (обычный мусоровоз)
    /// </summary>
    Household,
    /// <summary>
    /// Крупногабаритный: мебель, матрасы (нужен самосвал с погрузчиком)
    /// </summary>
    Bulky,
    /// <summary>
    /// Строительный
    /// </summary>
    Construction,
    /// <summary>
    /// Ветки, листья
    /// </summary>
    Green
}
