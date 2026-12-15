using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Schedule;
using Models.DefaultModels;
using BinEntity = DomainModel.Models.Entity.Bin;

namespace Service.Common.Schedule;

/// <summary>
/// График подворового вывоза Тазалыка для точки или площадки
/// </summary>
public interface IScheduleService
{
    /// <summary>
    /// График для места, где стоит человек
    /// </summary>
    Task<DataExecuteResult<CollectionSchedule>> ForPoint(GeoPoint point, CancellationToken cancellationToken = default);

    /// <summary>
    /// Узнать у 2ГИС район, жилмассив и улицу площадки, если ещё не узнавали (в БД не сохраняет)
    /// </summary>
    Task FillArea(BinEntity bin, CancellationToken cancellationToken = default);

    /// <summary>
    /// График площадки по уже известным району и жилмассиву (null — их ещё не узнавали)
    /// </summary>
    CollectionSchedule? ForBin(BinEntity bin);
}
