using DataManager.DataContract;
using DomainModel.Models.Model.Bins;
using Enum.Enums;
using Microsoft.EntityFrameworkCore;
using Models.DefaultModels;
using BinEntity = DomainModel.Models.Entity.Bin;

namespace Service.Common.Bins;

/// <summary>
/// Площадки на карте мусоровоза
/// </summary>
public class BinService : IBinService
{
    private readonly AppDbContext _context;

    public BinService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<BinView>> GetAll(CancellationToken cancellationToken = default)
    {
        var bins = await _context.Bins.AsNoTracking()
            .OrderByDescending(b => b.Status)
            .ThenByDescending(b => b.LastReportAt)
            .ToListAsync(cancellationToken);

        return bins.Select(ToView).ToList();
    }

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

        return new DataExecuteResult<BinView>("Отмечено: мусор вывезен", ExecuteState.OK, "200", ToView(bin));
    }

    public static BinView ToView(BinEntity bin) => new()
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
        CollectedAt = bin.CollectedAt.HasValue ? DateTime.SpecifyKind(bin.CollectedAt.Value, DateTimeKind.Utc) : null
    };
}
