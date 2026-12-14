using DomainModel.Models.Model.Bins;
using Models.DefaultModels;

namespace Service.Common.Bins;

/// <summary>
/// Площадки на карте мусоровоза
/// </summary>
public interface IBinService
{
    /// <summary>
    /// Все площадки, сначала те, куда нужен мусоровоз
    /// </summary>
    Task<List<BinView>> GetAll(CancellationToken cancellationToken = default);

    /// <summary>
    /// Водитель вывез мусор: площадка снова пустая
    /// </summary>
    Task<DataExecuteResult<BinView>> MarkCollected(Guid binId, Guid userId, CancellationToken cancellationToken = default);
}
