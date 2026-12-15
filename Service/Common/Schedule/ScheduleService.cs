using DomainModel.Models.Model.Geo;
using DomainModel.Models.Model.Schedule;
using Enum.Enums;
using Manager.ServiceManager.Schedule;
using Manager.ServiceManager.TwoGis;
using Models.DefaultModels;
using BinEntity = DomainModel.Models.Entity.Bin;

namespace Service.Common.Schedule;

/// <summary>
/// Место → район и жилмассив по 2ГИС → дни вывоза по графику мэрии
/// </summary>
public class ScheduleService : IScheduleService
{
    private readonly ITwoGisCatalog _catalog;
    private readonly ITazalykSchedule _schedule;

    public ScheduleService(ITwoGisCatalog catalog, ITazalykSchedule schedule)
    {
        _catalog = catalog;
        _schedule = schedule;
    }

    public async Task<DataExecuteResult<CollectionSchedule>> ForPoint(GeoPoint point, CancellationToken cancellationToken = default)
    {
        try
        {
            var schedule = _schedule.Find(await _catalog.GetAreaAsync(point, cancellationToken));
            return new(schedule.Text, ExecuteState.OK, "200", schedule);
        }
        catch (TwoGisException ex)
        {
            return new(ex.Message, ExecuteState.Error, "503");
        }
    }

    public async Task FillArea(BinEntity bin, CancellationToken cancellationToken = default)
    {
        if (bin.District != null)
            return;

        try
        {
            var area = await _catalog.GetAreaAsync(new GeoPoint(bin.Latitude, bin.Longitude), cancellationToken);
            bin.District = area.District ?? string.Empty;
            bin.LivingArea = area.LivingArea;
            bin.Street = area.Street;
        }
        catch (TwoGisException)
        {
            // 2ГИС не ответил — «не знаем», чтобы не спрашивать его заново при каждом обновлении карты
            bin.District = string.Empty;
        }
    }

    public CollectionSchedule? ForBin(BinEntity bin) =>
        bin.District == null ? null : _schedule.Find(new PlaceArea(bin.District, bin.LivingArea, bin.Street));
}
