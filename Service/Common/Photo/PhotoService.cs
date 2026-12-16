using DomainModel.Models.Model.Photo;
using Enum.Enums;
using Manager.ServiceManager.Photo;
using Models.DefaultModels;

namespace Service.Common.Photo;

/// <summary>
/// Выдача сохранённых фото площадок из хранилища
/// </summary>
public class PhotoService : IPhotoService
{
    private readonly IPhotoStorage _storage;

    public PhotoService(IPhotoStorage storage)
    {
        _storage = storage;
    }

    /// <summary>
    /// Достать фото из хранилища; нет такого — ошибка 404
    /// </summary>
    public async Task<DataExecuteResult<StoredPhoto>> Get(Guid photoId, CancellationToken cancellationToken = default)
    {
        var photo = await _storage.GetAsync(photoId, cancellationToken);
        if (photo == null)
            return new DataExecuteResult<StoredPhoto>("Фото не найдено", ExecuteState.Error, "404");
        return new DataExecuteResult<StoredPhoto>("Фото найдено", ExecuteState.OK, "200", photo);
    }
}
