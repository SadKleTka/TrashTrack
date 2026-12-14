namespace Enum.Enums;

/// <summary>
/// Что означает класс, найденный нейросетью
/// </summary>
public enum DetectionKind
{
    /// <summary>
    /// Класс не описан в настройках Ai:Classes
    /// </summary>
    Unknown,
    /// <summary>
    /// Мусорный бак (класс несёт уровень заполненности)
    /// </summary>
    Bin,
    /// <summary>
    /// Мусор вне бака: куча, мешки, крупногабарит, строймусор
    /// </summary>
    Garbage
}
