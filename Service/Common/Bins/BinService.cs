using DataManager.DataContract;
using DomainModel.Models.Model.Bins;
using DomainModel.Models.Model.Schedule;
using Enum.Enums;
using Microsoft.EntityFrameworkCore;
using Models.DefaultModels;
using Service.Common.Schedule;
using BinEntity = DomainModel.Models.Entity.Bin;

namespace Service.Common.Bins;

/// <summary>
/// Площадки на карте мусоровоза
/// </summary>
public class BinService : IBinService
{
    // Сколько старых площадок без района узнавать у 2ГИС за одно обновление карты
    private const int AreasPerRefresh = 5;

    private readonly AppDbContext _context;
    private readonly IScheduleService _schedule;

    public BinService(AppDbContext context, IScheduleService schedule)
    {
        _context = context;
        _schedule = schedule;
    }

    /// <summary>
    /// Все площадки с графиком вывоза; заодно узнаёт район у нескольких старых
    /// </summary>
    public async Task<List<BinView>> GetAll(CancellationToken cancellationToken = default)
    {
        var bins = await _context.Bins
            .OrderByDescending(b => b.Status)
            .ThenByDescending(b => b.LastReportAt)
            .ToListAsync(cancellationToken);

        // Площадки, отмеченные до появления графика: узнаём их район понемногу
        var unknown = bins.Where(b => b.District == null).Take(AreasPerRefresh).ToList();
        foreach (var bin in unknown)
            await _schedule.FillArea(bin, cancellationToken);
        if (unknown.Count > 0)
            await _context.SaveChangesAsync(cancellationToken);

        return bins.Select(b => ToView(b, _schedule.ForBin(b))).ToList();
    }

    /// <summary>
    /// Отметить вывоз: площадка пустая, запомнить кто и когда вывез
    /// </summary>
    public async Task<DataExecuteResult<BinView>> MarkCollected(Guid binId, Guid userId, CancellationToken cancellationToken = default)
    {
        var bin = await _context.Bins.FirstOrDefaultAsync(b => b.BinId == binId, cancellationToken);
        if (bin == null)
            return new DataExecuteResult<BinView>("Площадка не найдена", ExecuteState.Error, "404");

        bin.Status = FillStatus.Empty;
        bin.FillLevel = 0;
        bin.HasGarbageNearby = false;
        bin.Summary = "Мусор вывезен";
        bin.CollectedAt = DateTime.UtcNow;
        bin.CollectedByUserId = userId;
        await _context.SaveChangesAsync(cancellationToken);

        return new DataExecuteResult<BinView>("Отмечено: мусор вывезен", ExecuteState.OK, "200", ToView(bin, _schedule.ForBin(bin)));
    }

    /// <summary>
    /// Площадка из БД → модель для карты
    /// </summary>
    public static BinView ToView(BinEntity bin, CollectionSchedule? schedule) => new()
    {
        Id = bin.BinId,
        Latitude = bin.Latitude,
        Longitude = bin.Longitude,
        Status = bin.Status,
        FillLevel = bin.FillLevel,
        HasGarbageNearby = bin.HasGarbageNearby,
        Summary = bin.Summary,
        PhotoUrl = bin.LastPhotoUrl,
        ReportsCount = bin.ReportsCount,
        LastReportAt = DateTime.SpecifyKind(bin.LastReportAt, DateTimeKind.Utc),
        CollectedAt = bin.CollectedAt.HasValue ? DateTime.SpecifyKind(bin.CollectedAt.Value, DateTimeKind.Utc) : null,
        Schedule = schedule
    };
}
