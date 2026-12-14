namespace Enum.Enums;

/// <summary>
/// Итог одной проверки присланного фото
/// </summary>
public enum CheckState
{
    /// <summary>
    /// Проверка пройдена
    /// </summary>
    Passed,
    /// <summary>
    /// Проверка не пройдена — фото отклонено
    /// </summary>
    Failed,
    /// <summary>
    /// Справка: на решение не влияет
    /// </summary>
    Info
}
