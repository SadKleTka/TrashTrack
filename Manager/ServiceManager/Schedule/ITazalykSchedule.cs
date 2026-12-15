using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Schedule;

namespace Manager.ServiceManager.Schedule;

/// <summary>
/// График подворового вывоза мусора Тазалыка (из поста мэрии, файл Schedule/tazalyk-schedule.json)
/// </summary>
public interface ITazalykSchedule
{
    /// <summary>
    /// Дни вывоза для места: ищет жилмассив или улицу места в графике его района
    /// </summary>
    CollectionSchedule Find(PlaceArea place);

    /// <summary>
    /// Сегодняшняя дата в Бишкеке
    /// </summary>
    DateOnly Today { get; }
}
