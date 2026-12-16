using DomainModel.Models.Model.Photo;
using Models.DefaultModels;

namespace Service.Common.Photo;

/// <summary>
/// Выдача сохранённых фото площадок
/// </summary>
public interface IPhotoService
{
    /// <summary>
    /// Фото по номеру из ссылки /api/Photo/{id}
    /// </summary>
    Task<DataExecuteResult<StoredPhoto>> Get(Guid photoId, CancellationToken cancellationToken = default);
}
