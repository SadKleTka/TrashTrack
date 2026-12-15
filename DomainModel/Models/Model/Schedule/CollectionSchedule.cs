namespace DomainModel.Models.Model.Schedule;

/// <summary>
/// График подворового вывоза Тазалыка для места
/// </summary>
public class CollectionSchedule
{
    /// <summary>
    /// Район города
    /// </summary>
    public string? District { get; set; }

    /// <summary>
    /// Жилмассив или микрорайон по 2ГИС
    /// </summary>
    public string? LivingArea { get; set; }

    /// <summary>
    /// Зоны из графика мэрии, куда попало место: «ж/м Көк-Жар». Пусто — места в графике нет
    /// </summary>
    public List<string> Areas { get; set; } = [];

    /// <summary>
    /// Дни вывоза по графику
    /// </summary>
    public List<DayOfWeek> Days { get; set; } = [];

    /// <summary>
    /// Часы работы машин: «9:00–21:00»
    /// </summary>
    public string Hours { get; set; } = string.Empty;

    /// <summary>
    /// Сегодня день вывоза по графику (null — места в графике нет)
    /// </summary>
    public bool? Today { get; set; }

    /// <summary>
    /// Ближайший день вывоза по графику (по Бишкеку)
    /// </summary>
    public DateOnly? Next { get; set; }

    /// <summary>
    /// Всё вместе для человека
    /// </summary>
    public string Text { get; set; } = string.Empty;

    /// <summary>
    /// Откуда график
    /// </summary>
    public string Source { get; set; } = string.Empty;
}
